using MongoDB.Driver;
using SalonApp.Data;

namespace SalonApp.Services;

public class TelegramPollingService : BackgroundService
{
    private readonly TelegramApi _api;
    private readonly MongoDbContext _db;
    private readonly ILogger<TelegramPollingService> _log;

    public TelegramPollingService(TelegramApi api, MongoDbContext db, ILogger<TelegramPollingService> log)
    {
        _api = api;
        _db = db;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!_api.IsConfigured)
        {
            _log.LogWarning("Telegram-бот не настроен (Telegram:BotToken пуст) — привязка клиентов и напоминания отключены");
            return;
        }

        try
        {
            await _api.DeleteWebhookAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning("Не удалось отключить webhook: {Message}", ex.Message);
        }

        _log.LogInformation("Telegram-бот слушает сообщения");
        long offset = 0;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var updates = await _api.GetUpdatesAsync(offset, ct);
                foreach (var update in updates)
                {
                    offset = update.UpdateId + 1;
                    await HandleAsync(update, ct);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogWarning("Ошибка опроса Telegram: {Message}", ex.Message);
                try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task HandleAsync(TelegramUpdate update, CancellationToken ct)
    {
        if (!update.HasMessage || string.IsNullOrWhiteSpace(update.Text)) return;
        var text = update.Text.Trim();

        if (text.StartsWith("/start"))
        {
            var token = text.Length > 6 ? text[6..].Trim() : "";
            if (token.Length == 0)
            {
                await _api.SendMessageAsync(update.ChatId,
                    "Здравствуйте! Чтобы получать напоминания о записи, перейдите по персональной ссылке, " +
                    "которую вам передал администратор салона.", ct);
                return;
            }

            var client = await _db.Clients.Find(c => c.LinkToken == token).FirstOrDefaultAsync(ct);
            if (client == null)
            {
                await _api.SendMessageAsync(update.ChatId,
                    "Ссылка недействительна. Попросите администратора салона выдать новую.", ct);
                return;
            }

            await _db.Clients.UpdateOneAsync(c => c.Id == client.Id,
                Builders<Models.Client>.Update.Set(c => c.TelegramChatId, update.ChatId), cancellationToken: ct);

            await _api.SendMessageAsync(update.ChatId,
                $"Здравствуйте, {client.FirstName}! Вы подключили напоминания о записях в салон. " +
                "Чтобы отключить их, отправьте /stop.", ct);
            return;
        }

        if (text.StartsWith("/stop"))
        {
            await _db.Clients.UpdateManyAsync(c => c.TelegramChatId == update.ChatId,
                Builders<Models.Client>.Update.Unset(c => c.TelegramChatId), cancellationToken: ct);
            await _api.SendMessageAsync(update.ChatId, "Напоминания отключены.", ct);
            return;
        }

        await _api.SendMessageAsync(update.ChatId,
            "Я отправляю напоминания о записях в салон. Команды: /stop — отключить напоминания.", ct);
    }
}

using SalonApp.Models;

namespace SalonApp.Services;

public interface INotificationChannel
{
    string Name { get; }
    string ContactMissingMessage { get; }
    bool HasContact(Client client);
    Task<SendResult> SendAsync(Client client, string text, CancellationToken ct);
}

public class TelegramChannel : INotificationChannel
{
    private readonly TelegramApi _api;

    public TelegramChannel(TelegramApi api) => _api = api;

    public string Name => "Telegram";

    public string ContactMissingMessage =>
        "У клиента не привязан Telegram: он ещё не нажал «Старт» в боте по своей персональной ссылке";

    public bool HasContact(Client client) => client.TelegramChatId.HasValue;

    public Task<SendResult> SendAsync(Client client, string text, CancellationToken ct)
    {
        if (!client.TelegramChatId.HasValue)
            return Task.FromResult(new SendResult(false, ContactMissingMessage));

        return _api.SendMessageAsync(client.TelegramChatId.Value, text, ct);
    }
}

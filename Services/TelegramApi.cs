using System.Text.Json;
using Microsoft.Extensions.Options;

namespace SalonApp.Services;

public class TelegramSettings
{
    public string BotToken { get; set; } = "";
    public string BotUsername { get; set; } = "";
}

public record SendResult(bool Success, string Error = null);

public class TelegramUpdate
{
    public long UpdateId { get; set; }
    public bool HasMessage { get; set; }
    public long ChatId { get; set; }
    public string Text { get; set; }
    public string FirstName { get; set; }
}

public class TelegramApi
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly TelegramSettings _settings;
    private readonly ILogger<TelegramApi> _log;

    public TelegramApi(IHttpClientFactory httpFactory, IOptions<TelegramSettings> settings, ILogger<TelegramApi> log)
    {
        _httpFactory = httpFactory;
        _settings = settings.Value;
        _log = log;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.BotToken);
    public string BotUsername => (_settings.BotUsername ?? "").Trim().TrimStart('@');

    private string Url(string method) => $"https://api.telegram.org/bot{_settings.BotToken}/{method}";

    public async Task<SendResult> SendMessageAsync(long chatId, string text, CancellationToken ct = default)
    {
        if (!IsConfigured)
            return new SendResult(false, "Не задан токен Telegram-бота (параметр Telegram:BotToken)");

        try
        {
            var http = _httpFactory.CreateClient();
            var response = await http.PostAsJsonAsync(Url("sendMessage"), new { chat_id = chatId, text }, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (response.IsSuccessStatusCode) return new SendResult(true);
            return new SendResult(false, ParseError(body, (int)response.StatusCode));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.LogWarning("Ошибка запроса к Telegram: {Message}", ex.Message);
            return new SendResult(false, "Не удалось связаться с Telegram: " + ex.Message);
        }
    }

    public async Task DeleteWebhookAsync(CancellationToken ct)
    {
        var http = _httpFactory.CreateClient();
        await http.GetAsync(Url("deleteWebhook"), ct);
    }

    public async Task<List<TelegramUpdate>> GetUpdatesAsync(long offset, CancellationToken ct)
    {
        var http = _httpFactory.CreateClient();
        http.Timeout = TimeSpan.FromSeconds(60);

        var json = await http.GetStringAsync(Url($"getUpdates?offset={offset}&timeout=25"), ct);
        var result = new List<TelegramUpdate>();

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.GetProperty("ok").GetBoolean()) return result;

        foreach (var item in doc.RootElement.GetProperty("result").EnumerateArray())
        {
            var update = new TelegramUpdate { UpdateId = item.GetProperty("update_id").GetInt64() };

            if (item.TryGetProperty("message", out var msg))
            {
                update.HasMessage = true;
                update.ChatId = msg.GetProperty("chat").GetProperty("id").GetInt64();
                if (msg.TryGetProperty("text", out var text)) update.Text = text.GetString();
                if (msg.TryGetProperty("from", out var from) && from.TryGetProperty("first_name", out var fn))
                    update.FirstName = fn.GetString();
            }

            result.Add(update);
        }

        return result;
    }

    private static string ParseError(string body, int statusCode)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("description", out var d))
                return $"Telegram ответил ошибкой {statusCode}: {d.GetString()}";
        }
        catch (JsonException) { }

        return $"Telegram ответил ошибкой {statusCode}";
    }
}

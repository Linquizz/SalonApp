using MongoDB.Driver;
using SalonApp.Data;
using SalonApp.Models;

namespace SalonApp.Services;

public class ReminderBackgroundService : BackgroundService
{
    private const int MaxSendAttempts = 10;

    private readonly MongoDbContext _db;
    private readonly IEnumerable<INotificationChannel> _channels;
    private readonly ILogger<ReminderBackgroundService> _log;

    public ReminderBackgroundService(MongoDbContext db, IEnumerable<INotificationChannel> channels,
        ILogger<ReminderBackgroundService> log)
    {
        _db = db;
        _channels = channels;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("Фоновая проверка расписания запущена (период — 1 минута)");
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

        try
        {
            do
            {
                try
                {
                    await CheckAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _log.LogError(ex, "Ошибка при проверке расписания");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {

        }
    }

    private async Task CheckAsync(CancellationToken ct)
    {
        var settings = await _db.Settings.Find(s => s.Id == AppSettings.MainId).FirstOrDefaultAsync(ct) ?? new AppSettings();
        var channel = _channels.FirstOrDefault(c => c.Name == settings.Channel);
        if (channel == null)
        {
            _log.LogWarning("Канал уведомлений «{Channel}» не найден", settings.Channel);
            return;
        }

        var now = DateTime.Now;
        var until = now.AddMinutes(settings.RemindBeforeMinutes);
        var cancelledIds = await _db.Statuses.Find(s => s.IsCancelled).Project(s => s.Id).ToListAsync(ct);

        var fb = Builders<Appointment>.Filter;
        var filter = fb.Gt(a => a.Start, now) & fb.Lte(a => a.Start, until);
        if (cancelledIds.Count > 0) filter &= fb.Nin(a => a.StatusId, cancelledIds);

        var upcoming = await _db.Appointments.Find(filter).ToListAsync(ct);

        foreach (var appointment in upcoming)
        {
            ct.ThrowIfCancellationRequested();

            var log = await _db.Notifications.Find(n => n.AppointmentId == appointment.Id).FirstOrDefaultAsync(ct);
            if (log is { IsSent: true }) continue;
            if (log != null && log.Attempts >= MaxSendAttempts) continue;

            var client = await _db.Clients.Find(c => c.Id == appointment.ClientId).FirstOrDefaultAsync(ct);
            if (client == null) continue;

            if (!channel.HasContact(client))
            {
                await SaveAsync(appointment, client, channel, success: false, text: null,
                    error: channel.ContactMissingMessage, countAttempt: false, ct);
                continue;
            }

            var master = await _db.Masters.Find(m => m.Id == appointment.MasterId).FirstOrDefaultAsync(ct);
            var work = await _db.WorkTypes.Find(w => w.Id == appointment.WorkTypeId).FirstOrDefaultAsync(ct);
            var text = TextHelpers.BuildReminder(client, appointment, master?.FullName ?? "—", work?.Name ?? "—");

            var result = await channel.SendAsync(client, text, ct);

            await SaveAsync(appointment, client, channel, result.Success, text, result.Error, countAttempt: true, ct);

            if (result.Success)
                _log.LogInformation("Напоминание отправлено: {Client}, запись на {Start:g}", client.FullName, appointment.Start);
            else
                _log.LogWarning("Напоминание не отправлено ({Client}): {Error}", client.FullName, result.Error);
        }
    }

    private async Task SaveAsync(Appointment a, Client client, INotificationChannel channel, bool success,
        string text, string error, bool countAttempt, CancellationToken ct)
    {
        var ub = Builders<ReminderNotification>.Update;
        var updates = new List<UpdateDefinition<ReminderNotification>>
        {
            ub.Set(n => n.ClientId, client.Id),
            ub.Set(n => n.Channel, channel.Name),
            ub.Set(n => n.IsSent, success),
            ub.Set(n => n.LastAttemptAt, DateTime.Now),
            ub.Set(n => n.LastError, success ? null : error)
        };

        if (text != null) updates.Add(ub.Set(n => n.Text, text));
        if (success) updates.Add(ub.Set(n => n.SentAt, DateTime.Now));
        if (countAttempt) updates.Add(ub.Inc(n => n.Attempts, 1));

        await _db.Notifications.UpdateOneAsync(
            n => n.AppointmentId == a.Id,
            ub.Combine(updates),
            new UpdateOptions { IsUpsert = true },
            ct);
    }
}

using MongoDB.Driver;
using SalonApp.Data;
using SalonApp.Models;
using SalonApp.ViewModels;

namespace SalonApp.Services;

public class AppointmentService
{
    private readonly MongoDbContext _db;
    private readonly IEnumerable<INotificationChannel> _channels;

    public AppointmentService(MongoDbContext db, IEnumerable<INotificationChannel> channels)
    {
        _db = db;
        _channels = channels;
    }

    public async Task<AppSettings> GetSettingsAsync()
    {
        return await _db.Settings.Find(s => s.Id == AppSettings.MainId).FirstOrDefaultAsync() ?? new AppSettings();
    }

    public async Task<Appointment> FindConflictAsync(string masterId, DateTime start, DateTime end, string excludeId)
    {
        var cancelledIds = await _db.Statuses.Find(s => s.IsCancelled).Project(s => s.Id).ToListAsync();

        var fb = Builders<Appointment>.Filter;
        var filter = fb.Eq(a => a.MasterId, masterId)
                     & fb.Lt(a => a.Start, end)
                     & fb.Gt(a => a.End, start);

        if (cancelledIds.Count > 0) filter &= fb.Nin(a => a.StatusId, cancelledIds);
        if (!string.IsNullOrEmpty(excludeId)) filter &= fb.Ne(a => a.Id, excludeId);

        return await _db.Appointments.Find(filter).FirstOrDefaultAsync();
    }

    public async Task<long> DeleteAppointmentsAsync(FilterDefinition<Appointment> filter)
    {
        var ids = await _db.Appointments.Find(filter).Project(a => a.Id).ToListAsync();
        if (ids.Count == 0) return 0;

        await _db.Notifications.DeleteManyAsync(Builders<ReminderNotification>.Filter.In(n => n.AppointmentId, ids));
        var result = await _db.Appointments.DeleteManyAsync(Builders<Appointment>.Filter.In(a => a.Id, ids));
        return result.DeletedCount;
    }

    public async Task<string> GetContactWarningAsync(Client client)
    {
        if (client == null) return null;
        var settings = await GetSettingsAsync();
        var channel = _channels.FirstOrDefault(c => c.Name == settings.Channel);
        if (channel == null) return $"Канал уведомлений «{settings.Channel}» недоступен — напоминание не будет отправлено.";
        if (!channel.HasContact(client))
            return $"Запись сохранена, но напоминание не придёт: {channel.ContactMissingMessage}. " +
                   "Откройте карточку клиента и передайте ему ссылку или QR-код бота.";
        return null;
    }

    public async Task<List<AppointmentRowVm>> BuildRowsAsync(List<Appointment> list)
    {
        var clientIds = list.Select(a => a.ClientId).Distinct().ToList();
        var masterIds = list.Select(a => a.MasterId).Distinct().ToList();
        var workIds = list.Select(a => a.WorkTypeId).Distinct().ToList();
        var appointmentIds = list.Select(a => a.Id).ToList();

        var clients = (await _db.Clients.Find(Builders<Client>.Filter.In(c => c.Id, clientIds)).ToListAsync())
            .ToDictionary(c => c.Id);
        var masters = (await _db.Masters.Find(Builders<Master>.Filter.In(m => m.Id, masterIds)).ToListAsync())
            .ToDictionary(m => m.Id);
        var works = (await _db.WorkTypes.Find(Builders<WorkType>.Filter.In(w => w.Id, workIds)).ToListAsync())
            .ToDictionary(w => w.Id);
        var notifications = (await _db.Notifications
                .Find(Builders<ReminderNotification>.Filter.In(n => n.AppointmentId, appointmentIds)).ToListAsync())
            .ToDictionary(n => n.AppointmentId);
        var statuses = await _db.Statuses.Find(Builders<Status>.Filter.Empty).ToListAsync();
        var statusMap = statuses.ToDictionary(s => s.Id);

        return list.Select(a =>
        {
            clients.TryGetValue(a.ClientId, out var client);
            masters.TryGetValue(a.MasterId, out var master);
            works.TryGetValue(a.WorkTypeId, out var work);
            statusMap.TryGetValue(a.StatusId, out var status);
            notifications.TryGetValue(a.Id, out var notification);

            var isCancelled = status?.IsCancelled ?? false;

            return new AppointmentRowVm
            {
                Appointment = a,
                ClientName = client?.FullName ?? "(клиент удалён)",
                ClientShortName = client?.ShortName ?? "—",
                ClientPhone = client?.Phone,
                MasterName = master?.FullName ?? "—",
                WorkName = work?.Name ?? "—",
                StatusName = status?.Name ?? "—",
                IsCancelled = isCancelled,
                Statuses = statuses,
                HasTelegram = client?.TelegramChatId.HasValue ?? false,
                CanNotify = !isCancelled && a.End > DateTime.Now,
                NotificationInfo = DescribeNotification(notification)
            };
        }).ToList();
    }

    private static string DescribeNotification(ReminderNotification n)
    {
        if (n == null) return null;

        var parts = new List<string>();
        if (n.IsSent && n.SentAt.HasValue)
            parts.Add("напоминание отправлено " + n.SentAt.Value.ToString("dd.MM HH:mm"));
        if (n.ManualSentAt.HasValue)
            parts.Add("вручную: " + n.ManualSentAt.Value.ToString("dd.MM HH:mm"));

        return parts.Count == 0 ? null : string.Join("; ", parts);
    }
}

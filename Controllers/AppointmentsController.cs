using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using SalonApp.Data;
using SalonApp.Models;
using SalonApp.Services;
using SalonApp.ViewModels;

namespace SalonApp.Controllers;

public class AppointmentsController : Controller
{
    private readonly MongoDbContext _db;
    private readonly AppointmentService _svc;
    private readonly IEnumerable<INotificationChannel> _channels;

    public AppointmentsController(MongoDbContext db, AppointmentService svc, IEnumerable<INotificationChannel> channels)
    {
        _db = db;
        _svc = svc;
        _channels = channels;
    }

    [HttpGet]
    public async Task<IActionResult> Create(DateTime? date, string clientId)
    {
        var day = (date ?? DateTime.Today).Date;
        var defaultStatus = await _db.Statuses.Find(s => s.IsDefault).FirstOrDefaultAsync();

        DateTime start;
        if (day == DateTime.Today)
        {
            var n = DateTime.Now;
            start = new DateTime(n.Year, n.Month, n.Day, n.Hour, 0, 0).AddHours(1);
        }
        else
        {
            start = day.AddHours(9);
        }

        var vm = new AppointmentFormVm { ClientId = clientId, StatusId = defaultStatus?.Id, Start = start };
        await FillListsAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Create(AppointmentFormVm vm)
    {
        if (!await ValidateAsync(vm))
        {
            await FillListsAsync(vm);
            return View("Form", vm);
        }

        var appointment = new Appointment
        {
            ClientId = vm.ClientId,
            MasterId = vm.MasterId,
            WorkTypeId = vm.WorkTypeId,
            StatusId = vm.StatusId,
            Start = vm.Start.Value,
            End = vm.End.Value
        };
        await _db.Appointments.InsertOneAsync(appointment);

        await SetResultMessageAsync(vm.ClientId, "Запись создана");
        return RedirectToAction("Day", "Home", new { date = appointment.Start.ToString("yyyy-MM-dd") });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var a = await _db.Appointments.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (a == null) return NotFound();

        var vm = new AppointmentFormVm
        {
            Id = a.Id,
            ClientId = a.ClientId,
            MasterId = a.MasterId,
            WorkTypeId = a.WorkTypeId,
            StatusId = a.StatusId,
            Start = a.Start,
            End = a.End
        };
        await FillListsAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(AppointmentFormVm vm)
    {
        var existing = await _db.Appointments.Find(x => x.Id == vm.Id).FirstOrDefaultAsync();
        if (existing == null) return NotFound();

        if (!await ValidateAsync(vm))
        {
            await FillListsAsync(vm);
            return View("Form", vm);
        }

        var update = Builders<Appointment>.Update
            .Set(a => a.ClientId, vm.ClientId)
            .Set(a => a.MasterId, vm.MasterId)
            .Set(a => a.WorkTypeId, vm.WorkTypeId)
            .Set(a => a.StatusId, vm.StatusId)
            .Set(a => a.Start, vm.Start.Value)
            .Set(a => a.End, vm.End.Value);
        await _db.Appointments.UpdateOneAsync(a => a.Id == vm.Id, update);

        if (existing.Start != vm.Start.Value || existing.ClientId != vm.ClientId)
            await _db.Notifications.DeleteOneAsync(n => n.AppointmentId == vm.Id);

        await SetResultMessageAsync(vm.ClientId, "Изменения сохранены");
        return RedirectToAction("Day", "Home", new { date = vm.Start.Value.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(string id, string statusId, DateTime? date)
    {
        var a = await _db.Appointments.Find(x => x.Id == id).FirstOrDefaultAsync();
        var newStatus = await _db.Statuses.Find(s => s.Id == statusId).FirstOrDefaultAsync();
        if (a == null || newStatus == null) return NotFound();

        var oldStatus = await _db.Statuses.Find(s => s.Id == a.StatusId).FirstOrDefaultAsync();
        var back = RedirectToAction("Day", "Home", new { date = (date ?? a.Start).ToString("yyyy-MM-dd") });

        if ((oldStatus?.IsCancelled ?? false) && !newStatus.IsCancelled)
        {
            var conflict = await _svc.FindConflictAsync(a.MasterId, a.Start, a.End, a.Id);
            if (conflict != null)
            {
                TempData["Error"] = "Нельзя восстановить запись: время мастера уже занято другой записью.";
                return back;
            }
        }

        await _db.Appointments.UpdateOneAsync(x => x.Id == id, Builders<Appointment>.Update.Set(x => x.StatusId, statusId));
        TempData["Success"] = $"Статус изменён на «{newStatus.Name}»";
        return back;
    }

    [HttpPost]
    public async Task<IActionResult> SendNotification(string id, DateTime? date)
    {
        var a = await _db.Appointments.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (a == null) return NotFound();

        var back = RedirectToAction("Day", "Home", new { date = (date ?? a.Start).ToString("yyyy-MM-dd") });

        var client = await _db.Clients.Find(c => c.Id == a.ClientId).FirstOrDefaultAsync();
        var master = await _db.Masters.Find(m => m.Id == a.MasterId).FirstOrDefaultAsync();
        var work = await _db.WorkTypes.Find(w => w.Id == a.WorkTypeId).FirstOrDefaultAsync();
        if (client == null)
        {
            TempData["Error"] = "Клиент этой записи не найден";
            return back;
        }

        var channel = _channels.FirstOrDefault(c => c.Name == "Telegram");
        if (channel == null)
        {
            TempData["Error"] = "Канал Telegram недоступен";
            return back;
        }
        if (!channel.HasContact(client))
        {
            TempData["Error"] = $"Не отправлено: {channel.ContactMissingMessage}.";
            return back;
        }

        var text = TextHelpers.BuildReminder(client, a, master?.FullName ?? "—", work?.Name ?? "—");
        var result = await channel.SendAsync(client, text, HttpContext.RequestAborted);

        if (!result.Success)
        {
            TempData["Error"] = "Не удалось отправить уведомление: " + result.Error;
            return back;
        }

        var ub = Builders<ReminderNotification>.Update;
        await _db.Notifications.UpdateOneAsync(
            n => n.AppointmentId == id,
            ub.Set(n => n.ClientId, client.Id)
              .Set(n => n.Channel, channel.Name)
              .Set(n => n.ManualSentAt, DateTime.Now)
              .Inc(n => n.ManualSentCount, 1),
            new UpdateOptions { IsUpsert = true });

        TempData["Success"] = $"Уведомление отправлено клиенту {client.ShortName} в Telegram";
        return back;
    }

    [HttpGet]
    public async Task<IActionResult> Delete(string id, string returnDate)
    {
        var a = await _db.Appointments.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (a == null) return NotFound();

        var row = (await _svc.BuildRowsAsync(new List<Appointment> { a })).First();
        var date = returnDate ?? a.Start.ToString("yyyy-MM-dd");

        var vm = new ConfirmDeleteVm
        {
            Title = "Удаление записи",
            ObjectName = $"{a.Start:dd.MM.yyyy HH:mm} — {row.ClientName}, {row.WorkName}, мастер {row.MasterName}",
            PostController = "Appointments",
            PostAction = "Delete",
            Id = id,
            ReturnDate = date,
            CancelUrl = Url.Action("Day", "Home", new { date })
        };

        if (await _db.Notifications.Find(n => n.AppointmentId == id).AnyAsync())
            vm.Warnings.Add("Будет удалён журнал уведомлений по этой записи.");

        return View("ConfirmDelete", vm);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(string id, string returnDate)
    {
        var a = await _db.Appointments.Find(x => x.Id == id).FirstOrDefaultAsync();
        var date = returnDate ?? a?.Start.ToString("yyyy-MM-dd");

        await _svc.DeleteAppointmentsAsync(Builders<Appointment>.Filter.Eq(x => x.Id, id));

        TempData["Success"] = "Запись удалена";
        return RedirectToAction("Day", "Home", new { date });
    }

    private async Task<bool> ValidateAsync(AppointmentFormVm vm)
    {
        var isNew = string.IsNullOrEmpty(vm.Id);

        Client client = null;
        if (!string.IsNullOrEmpty(vm.ClientId))
        {
            client = await _db.Clients.Find(c => c.Id == vm.ClientId).FirstOrDefaultAsync();
            if (client == null) ModelState.AddModelError(nameof(vm.ClientId), "Выбранный клиент не найден");
        }

        Master master = null;
        if (!string.IsNullOrEmpty(vm.MasterId))
        {
            master = await _db.Masters.Find(m => m.Id == vm.MasterId).FirstOrDefaultAsync();
            if (master == null) ModelState.AddModelError(nameof(vm.MasterId), "Выбранный мастер не найден");
        }

        WorkType work = null;
        if (!string.IsNullOrEmpty(vm.WorkTypeId))
        {
            work = await _db.WorkTypes.Find(w => w.Id == vm.WorkTypeId).FirstOrDefaultAsync();
            if (work == null)
                ModelState.AddModelError(nameof(vm.WorkTypeId), "Выбранный вид работы не найден");
            else if (work.DurationMinutes <= 0)
                ModelState.AddModelError(nameof(vm.WorkTypeId),
                    "У вида работы не указана продолжительность — задайте её в разделе «Работы»");
        }

        if (master != null && work != null && (master.SpecialtyIds == null || !master.SpecialtyIds.Contains(work.SpecialtyId)))
        {
            var specialty = await _db.Specialties.Find(s => s.Id == work.SpecialtyId).FirstOrDefaultAsync();
            ModelState.AddModelError(nameof(vm.MasterId),
                $"Мастер {master.ShortName} не выполняет этот вид работ (нужна специальность: {specialty?.Name ?? "?"})");
        }

        if (vm.Start.HasValue)
        {
            vm.Start = DateTime.SpecifyKind(vm.Start.Value, DateTimeKind.Local);
            if (vm.Start.Value.Year < 2000 || vm.Start.Value.Year > 2100)
                ModelState.AddModelError(nameof(vm.Start), "Дата и время указаны неверно");
            else if (isNew && vm.Start.Value < DateTime.Today)
                ModelState.AddModelError(nameof(vm.Start), "Нельзя создать запись на прошедшую дату");
        }

        if (work != null && work.DurationMinutes > 0 && vm.Start.HasValue)
            vm.End = vm.Start.Value.AddMinutes(work.DurationMinutes);

        Status status = null;
        if (!string.IsNullOrEmpty(vm.StatusId))
            status = await _db.Statuses.Find(s => s.Id == vm.StatusId).FirstOrDefaultAsync();
        if (status == null)
        {
            status = await _db.Statuses.Find(s => s.IsDefault).FirstOrDefaultAsync();
            vm.StatusId = status?.Id;
        }
        if (status == null)
            ModelState.AddModelError(string.Empty, "Не настроен статус по умолчанию (Настройки → Статусы)");

        if (!ModelState.IsValid) return false;

        if (!status.IsCancelled)
        {
            var conflict = await _svc.FindConflictAsync(vm.MasterId, vm.Start.Value, vm.End.Value, vm.Id);
            if (conflict != null)
            {
                var other = await _db.Clients.Find(c => c.Id == conflict.ClientId).FirstOrDefaultAsync();
                ModelState.AddModelError(string.Empty,
                    $"Мастер «{master.FullName}» уже занят в это время: запись с {conflict.Start:HH:mm} до {conflict.End:HH:mm} " +
                    $"({other?.FullName ?? "клиент"}). Выберите другое время или другого мастера.");
                return false;
            }
        }

        return true;
    }

    private async Task SetResultMessageAsync(string clientId, string successText)
    {
        TempData["Success"] = successText;
        var client = await _db.Clients.Find(c => c.Id == clientId).FirstOrDefaultAsync();
        var warning = await _svc.GetContactWarningAsync(client);
        if (warning != null) TempData["Warning"] = warning;
    }

    private async Task FillListsAsync(AppointmentFormVm vm)
    {
        vm.Clients = await _db.Clients.Find(Builders<Client>.Filter.Empty).SortBy(c => c.LastName).ThenBy(c => c.FirstName).ToListAsync();
        vm.Works = await _db.WorkTypes.Find(Builders<WorkType>.Filter.Empty).SortBy(w => w.Name).ToListAsync();
        vm.Statuses = await _db.Statuses.Find(Builders<Status>.Filter.Empty).ToListAsync();
        vm.Specialties = await _db.Specialties.Find(Builders<Specialty>.Filter.Empty).SortBy(s => s.Name).ToListAsync();

        var specialtyNames = vm.Specialties.ToDictionary(s => s.Id, s => s.Name);
        var masters = await _db.Masters.Find(Builders<Master>.Filter.Empty).SortBy(m => m.LastName).ThenBy(m => m.FirstName).ToListAsync();
        vm.Masters = masters.Select(m =>
        {
            var ids = m.SpecialtyIds ?? new List<string>();
            var names = ids.Where(specialtyNames.ContainsKey).Select(id => specialtyNames[id]).ToList();
            var text = names.Count == 0 ? m.FullName : $"{m.FullName} ({string.Join(", ", names)})";
            return new MasterOption(m.Id, text, string.Join(",", ids));
        }).ToList();
    }
}

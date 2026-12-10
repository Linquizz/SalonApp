using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using SalonApp.Data;
using SalonApp.Models;
using SalonApp.Services;
using SalonApp.ViewModels;

namespace SalonApp.Controllers;

public class SettingsController : Controller
{
    private readonly MongoDbContext _db;
    private readonly PasswordService _passwords;
    private readonly IEnumerable<INotificationChannel> _channels;
    private readonly TelegramApi _telegram;

    public SettingsController(MongoDbContext db, PasswordService passwords,
        IEnumerable<INotificationChannel> channels, TelegramApi telegram)
    {
        _db = db;
        _passwords = passwords;
        _channels = channels;
        _telegram = telegram;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var settings = await _db.Settings.Find(s => s.Id == AppSettings.MainId).FirstOrDefaultAsync() ?? new AppSettings();
        return View(BuildPage(settings));
    }

    [HttpPost]
    public async Task<IActionResult> Index([Bind("RemindBeforeMinutes,Channel")] AppSettings model)
    {
        if (!_channels.Any(c => c.Name == model.Channel))
            ModelState.AddModelError(nameof(AppSettings.Channel), "Выбран недоступный канал уведомлений");

        if (!ModelState.IsValid) return View(BuildPage(model));

        model.Id = AppSettings.MainId;
        await _db.Settings.ReplaceOneAsync(s => s.Id == AppSettings.MainId, model, new ReplaceOptions { IsUpsert = true });

        TempData["Success"] = "Настройки уведомлений сохранены";
        return RedirectToAction(nameof(Index));
    }

    private SettingsPageVm BuildPage(AppSettings settings) => new()
    {
        Settings = settings,
        Channels = _channels.Select(c => c.Name).ToList(),
        TelegramConfigured = _telegram.IsConfigured,
        BotUsername = _telegram.BotUsername
    };

    [HttpGet]
    public async Task<IActionResult> Statuses()
    {
        return View(await _db.Statuses.Find(Builders<Status>.Filter.Empty).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> AddStatus(string name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name))
            TempData["Error"] = "Введите название статуса";
        else
        {
            await _db.Statuses.InsertOneAsync(new Status { Name = name });
            TempData["Success"] = "Статус добавлен";
        }
        return RedirectToAction(nameof(Statuses));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateStatus(string id, string name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            TempData["Error"] = "Название статуса не может быть пустым";
            return RedirectToAction(nameof(Statuses));
        }

        var result = await _db.Statuses.UpdateOneAsync(s => s.Id == id, Builders<Status>.Update.Set(s => s.Name, name));
        if (result.MatchedCount == 0) return NotFound();

        TempData["Success"] = "Статус сохранён";
        return RedirectToAction(nameof(Statuses));
    }

    [HttpPost]
    public async Task<IActionResult> SetDefaultStatus(string id)
    {
        var status = await _db.Statuses.Find(s => s.Id == id).FirstOrDefaultAsync();
        if (status == null) return NotFound();

        if (status.IsCancelled)
        {
            TempData["Error"] = "Этот статус нельзя назначить статусом по умолчанию";
            return RedirectToAction(nameof(Statuses));
        }

        await _db.Statuses.UpdateManyAsync(Builders<Status>.Filter.Empty, Builders<Status>.Update.Set(s => s.IsDefault, false));
        await _db.Statuses.UpdateOneAsync(s => s.Id == id, Builders<Status>.Update.Set(s => s.IsDefault, true));

        TempData["Success"] = $"Новые записи теперь получают статус «{status.Name}»";
        return RedirectToAction(nameof(Statuses));
    }

    [HttpGet]
    public async Task<IActionResult> DeleteStatus(string id)
    {
        var status = await _db.Statuses.Find(s => s.Id == id).FirstOrDefaultAsync();
        if (status == null) return NotFound();

        var vm = new ConfirmDeleteVm
        {
            Title = "Удаление статуса",
            ObjectName = status.Name,
            PostController = "Settings",
            PostAction = "DeleteStatus",
            Id = id,
            CancelUrl = Url.Action(nameof(Statuses))
        };

        var used = await _db.Appointments.CountDocumentsAsync(a => a.StatusId == id);
        if (status.IsDefault)
            vm.BlockReason = "Это статус по умолчанию — его получают все новые записи. Сначала назначьте статусом по умолчанию другой.";
        else if (status.IsCancelled)
            vm.BlockReason = "Этот статус используется системой: записи с ним освобождают время мастера и не получают напоминаний. " +
                             "Удалить его нельзя, но можно переименовать.";
        else if (used > 0)
            vm.BlockReason = $"Статус используется в записях: {used}. Сначала измените статус у этих записей.";

        return View("ConfirmDelete", vm);
    }

    [HttpPost, ActionName("DeleteStatus")]
    public async Task<IActionResult> DeleteStatusConfirmed(string id)
    {
        var status = await _db.Statuses.Find(s => s.Id == id).FirstOrDefaultAsync();
        if (status == null) return RedirectToAction(nameof(Statuses));

        if (status.IsDefault || status.IsCancelled || await _db.Appointments.Find(a => a.StatusId == id).AnyAsync())
        {
            TempData["Error"] = "Этот статус сейчас удалить нельзя";
            return RedirectToAction(nameof(Statuses));
        }

        await _db.Statuses.DeleteOneAsync(s => s.Id == id);
        TempData["Success"] = "Статус удалён";
        return RedirectToAction(nameof(Statuses));
    }

    [HttpGet]
    public async Task<IActionResult> Specialties()
    {
        return View(await _db.Specialties.Find(Builders<Specialty>.Filter.Empty).SortBy(s => s.Name).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> AddSpecialty(string name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name))
            TempData["Error"] = "Введите название специальности";
        else
        {
            await _db.Specialties.InsertOneAsync(new Specialty { Name = name });
            TempData["Success"] = "Специальность добавлена";
        }
        return RedirectToAction(nameof(Specialties));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateSpecialty(string id, string name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name))
            TempData["Error"] = "Название специальности не может быть пустым";
        else
        {
            await _db.Specialties.UpdateOneAsync(s => s.Id == id, Builders<Specialty>.Update.Set(s => s.Name, name));
            TempData["Success"] = "Специальность сохранена";
        }
        return RedirectToAction(nameof(Specialties));
    }

    [HttpGet]
    public async Task<IActionResult> DeleteSpecialty(string id)
    {
        var specialty = await _db.Specialties.Find(s => s.Id == id).FirstOrDefaultAsync();
        if (specialty == null) return NotFound();

        var vm = new ConfirmDeleteVm
        {
            Title = "Удаление специальности",
            ObjectName = specialty.Name,
            PostController = "Settings",
            PostAction = "DeleteSpecialty",
            Id = id,
            CancelUrl = Url.Action(nameof(Specialties))
        };

        var works = await _db.WorkTypes.Find(w => w.SpecialtyId == id).ToListAsync();
        if (works.Count > 0)
        {
            vm.BlockReason = "Специальность привязана к видам работ: " + string.Join(", ", works.Select(w => w.Name)) +
                             ". Сначала измените специальность у этих видов работ или удалите их.";
        }
        else
        {
            var masters = await _db.Masters.Find(Builders<Master>.Filter.AnyEq(m => m.SpecialtyIds, id)).ToListAsync();
            if (masters.Count > 0)
            {
                vm.Warnings.Add("Специальность будет снята у мастеров: " +
                                string.Join(", ", masters.Select(m => m.ShortName)) + ".");
                var only = masters.Where(m => m.SpecialtyIds.Count == 1).ToList();
                if (only.Count > 0)
                    vm.Warnings.Add("Для этих мастеров она единственная, без специальности их нельзя будет выбрать в записи: " +
                                    string.Join(", ", only.Select(m => m.ShortName)) + ".");
            }
        }

        return View("ConfirmDelete", vm);
    }

    [HttpPost, ActionName("DeleteSpecialty")]
    public async Task<IActionResult> DeleteSpecialtyConfirmed(string id)
    {
        if (await _db.WorkTypes.Find(w => w.SpecialtyId == id).AnyAsync())
        {
            TempData["Error"] = "Специальность привязана к видам работ — удалить нельзя";
            return RedirectToAction(nameof(Specialties));
        }

        await _db.Masters.UpdateManyAsync(
            Builders<Master>.Filter.AnyEq(m => m.SpecialtyIds, id),
            Builders<Master>.Update.Pull(m => m.SpecialtyIds, id));
        await _db.Specialties.DeleteOneAsync(s => s.Id == id);

        TempData["Success"] = "Специальность удалена";
        return RedirectToAction(nameof(Specialties));
    }

    [HttpGet]
    public async Task<IActionResult> Users()
    {
        ViewBag.CurrentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return View(await _db.Users.Find(Builders<User>.Filter.Empty).SortBy(u => u.Email).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> AddUser(string fullName, string email, string password)
    {
        email = email?.Trim().ToLowerInvariant();
        fullName = fullName?.Trim();

        if (string.IsNullOrEmpty(fullName) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            TempData["Error"] = "Заполните ФИО, электронную почту и пароль";
        else if (!new EmailAddressAttribute().IsValid(email))
            TempData["Error"] = "Некорректный адрес электронной почты";
        else if (password.Length < 6)
            TempData["Error"] = "Пароль должен быть не короче 6 символов";
        else if (await _db.Users.Find(u => u.Email == email).AnyAsync())
            TempData["Error"] = "Пользователь с такой почтой уже существует";
        else
        {
            await _db.Users.InsertOneAsync(new User
            {
                FullName = fullName,
                Email = email,
                PasswordHash = _passwords.Hash(password)
            });
            TempData["Success"] = "Пользователь добавлен";
        }
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(string id, string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 6)
        {
            TempData["Error"] = "Пароль должен быть не короче 6 символов";
            return RedirectToAction(nameof(Users));
        }

        await _db.Users.UpdateOneAsync(u => u.Id == id, Builders<User>.Update.Set(u => u.PasswordHash, _passwords.Hash(password)));
        TempData["Success"] = "Пароль изменён";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleUser(string id)
    {
        var user = await _db.Users.Find(u => u.Id == id).FirstOrDefaultAsync();
        if (user == null) return NotFound();

        if (id == User.FindFirstValue(ClaimTypes.NameIdentifier))
        {
            TempData["Error"] = "Нельзя заблокировать свою учётную запись";
            return RedirectToAction(nameof(Users));
        }

        await _db.Users.UpdateOneAsync(u => u.Id == id, Builders<User>.Update.Set(u => u.IsActive, !user.IsActive));
        TempData["Success"] = user.IsActive ? "Пользователь заблокирован" : "Пользователь разблокирован";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteUser(string id)
    {
        if (id == User.FindFirstValue(ClaimTypes.NameIdentifier))
        {
            TempData["Error"] = "Нельзя удалить свою учётную запись";
            return RedirectToAction(nameof(Users));
        }

        await _db.Users.DeleteOneAsync(u => u.Id == id);
        TempData["Success"] = "Пользователь удалён";
        return RedirectToAction(nameof(Users));
    }
}

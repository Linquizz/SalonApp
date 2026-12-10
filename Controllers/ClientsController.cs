using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using SalonApp.Data;
using SalonApp.Models;
using SalonApp.Services;
using SalonApp.ViewModels;

namespace SalonApp.Controllers;

public class ClientsController : Controller
{
    private const string EditableFields = "FirstName,LastName,MiddleName,BirthDate,Phone,Email,Comment";

    private readonly MongoDbContext _db;
    private readonly AppointmentService _svc;
    private readonly TelegramApi _telegram;
    private readonly QrCodeService _qr;

    public ClientsController(MongoDbContext db, AppointmentService svc, TelegramApi telegram, QrCodeService qr)
    {
        _db = db;
        _svc = svc;
        _telegram = telegram;
        _qr = qr;
    }

    public async Task<IActionResult> Index(string q)
    {
        var fb = Builders<Client>.Filter;
        var filter = fb.Empty;

        if (!string.IsNullOrWhiteSpace(q))
        {
            foreach (var word in q.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var regex = new BsonRegularExpression(Regex.Escape(word), "i");
                filter &= fb.Or(
                    fb.Regex(c => c.LastName, regex),
                    fb.Regex(c => c.FirstName, regex),
                    fb.Regex(c => c.MiddleName, regex),
                    fb.Regex(c => c.Phone, regex));
            }
        }

        var clients = await _db.Clients.Find(filter).SortBy(c => c.LastName).ThenBy(c => c.FirstName).ToListAsync();
        ViewBag.Query = q;
        return View(clients);
    }

    public async Task<IActionResult> Details(string id)
    {
        var client = await _db.Clients.Find(c => c.Id == id).FirstOrDefaultAsync();
        if (client == null) return NotFound();

        var appointments = await _db.Appointments.Find(a => a.ClientId == id)
            .SortByDescending(a => a.Start).Limit(30).ToListAsync();

        string botLink = null, qr = null;
        if (!string.IsNullOrEmpty(_telegram.BotUsername))
        {
            botLink = $"https://t.me/{_telegram.BotUsername}?start={client.LinkToken}";
            qr = _qr.ToPngDataUri(botLink);
        }

        return View(new ClientDetailsVm
        {
            Client = client,
            Appointments = await _svc.BuildRowsAsync(appointments),
            BotLink = botLink,
            QrDataUri = qr
        });
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new Client());

    [HttpPost]
    public async Task<IActionResult> Create([Bind(EditableFields)] Client model)
    {
        Normalize(model);
        ValidateExtra(model);
        if (!ModelState.IsValid) return View("Form", model);

        model.LinkToken = Guid.NewGuid().ToString("N");
        await _db.Clients.InsertOneAsync(model);

        TempData["Success"] = "Клиент добавлен";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [HttpPost]
    public async Task<IActionResult> CreateAjax([Bind(EditableFields)] Client model)
    {
        Normalize(model);
        ValidateExtra(model);
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
            return BadRequest(new { ok = false, errors });
        }

        model.LinkToken = Guid.NewGuid().ToString("N");
        await _db.Clients.InsertOneAsync(model);
        return Json(new { ok = true, id = model.Id, name = $"{model.FullName} — {model.Phone}" });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var client = await _db.Clients.Find(c => c.Id == id).FirstOrDefaultAsync();
        if (client == null) return NotFound();
        return View("Form", client);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([Bind("Id," + EditableFields)] Client model)
    {
        Normalize(model);
        ValidateExtra(model);
        if (!ModelState.IsValid) return View("Form", model);

        var update = Builders<Client>.Update
            .Set(c => c.LastName, model.LastName)
            .Set(c => c.FirstName, model.FirstName)
            .Set(c => c.MiddleName, model.MiddleName)
            .Set(c => c.BirthDate, model.BirthDate)
            .Set(c => c.Phone, model.Phone)
            .Set(c => c.Email, model.Email)
            .Set(c => c.Comment, model.Comment);

        var result = await _db.Clients.UpdateOneAsync(c => c.Id == model.Id, update);
        if (result.MatchedCount == 0) return NotFound();

        TempData["Success"] = "Изменения сохранены";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(string id)
    {
        var client = await _db.Clients.Find(c => c.Id == id).FirstOrDefaultAsync();
        if (client == null) return NotFound();

        var vm = new ConfirmDeleteVm
        {
            Title = "Удаление клиента",
            ObjectName = $"{client.FullName}, {client.Phone}",
            PostController = "Clients",
            PostAction = "Delete",
            Id = id,
            CancelUrl = Url.Action(nameof(Details), new { id })
        };

        var count = await _db.Appointments.CountDocumentsAsync(a => a.ClientId == id);
        if (count > 0)
            vm.Warnings.Add($"Будут удалены все записи этого клиента: {count} (вместе с журналом уведомлений по ним).");
        if (client.TelegramChatId.HasValue)
            vm.Warnings.Add("Подключение клиента к Telegram-боту будет утрачено.");

        return View("ConfirmDelete", vm);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var removed = await _svc.DeleteAppointmentsAsync(Builders<Appointment>.Filter.Eq(a => a.ClientId, id));
        await _db.Clients.DeleteOneAsync(c => c.Id == id);

        TempData["Success"] = removed > 0
            ? $"Клиент удалён вместе с записями ({removed})"
            : "Клиент удалён";
        return RedirectToAction(nameof(Index));
    }
    private static void Normalize(Client c)
    {
        c.LastName = c.LastName?.Trim();
        c.FirstName = c.FirstName?.Trim();
        c.MiddleName = string.IsNullOrWhiteSpace(c.MiddleName) ? null : c.MiddleName.Trim();
        c.Phone = c.Phone?.Trim();
        c.Email = string.IsNullOrWhiteSpace(c.Email) ? null : c.Email.Trim();
        c.Comment = string.IsNullOrWhiteSpace(c.Comment) ? null : c.Comment.Trim();
    }

    private void ValidateExtra(Client c)
    {
        if (c.BirthDate.HasValue && (c.BirthDate.Value.Date > DateTime.Today || c.BirthDate.Value.Year < 1900))
            ModelState.AddModelError(nameof(Client.BirthDate), "Дата рождения указана неверно");
    }
}

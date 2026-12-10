using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using SalonApp.Data;
using SalonApp.Models;
using SalonApp.Services;
using SalonApp.ViewModels;

namespace SalonApp.Controllers;

public class MastersController : Controller
{
    private const string EditableFields = "LastName,FirstName,MiddleName,SpecialtyIds";

    private readonly MongoDbContext _db;
    private readonly AppointmentService _svc;

    public MastersController(MongoDbContext db, AppointmentService svc)
    {
        _db = db;
        _svc = svc;
    }

    public async Task<IActionResult> Index()
    {
        var masters = await _db.Masters.Find(Builders<Master>.Filter.Empty)
            .SortBy(m => m.LastName).ThenBy(m => m.FirstName).ToListAsync();
        var specialties = (await _db.Specialties.Find(Builders<Specialty>.Filter.Empty).ToListAsync())
            .ToDictionary(s => s.Id, s => s.Name);

        var rows = masters.Select(m => new MasterRowVm
        {
            Master = m,
            SpecialtyNames = m.SpecialtyIds == null || m.SpecialtyIds.Count == 0
                ? "—"
                : string.Join(", ", m.SpecialtyIds.Select(id => specialties.TryGetValue(id, out var n) ? n : "?"))
        }).ToList();

        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadSpecialtiesAsync();
        return View("Form", new Master());
    }

    [HttpPost]
    public async Task<IActionResult> Create([Bind(EditableFields)] Master model)
    {
        Normalize(model);
        await ValidateSpecialtiesAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadSpecialtiesAsync();
            return View("Form", model);
        }

        await _db.Masters.InsertOneAsync(model);
        TempData["Success"] = "Мастер добавлен";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var master = await _db.Masters.Find(m => m.Id == id).FirstOrDefaultAsync();
        if (master == null) return NotFound();
        await LoadSpecialtiesAsync();
        return View("Form", master);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([Bind("Id," + EditableFields)] Master model)
    {
        Normalize(model);
        await ValidateSpecialtiesAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadSpecialtiesAsync();
            return View("Form", model);
        }

        var result = await _db.Masters.UpdateOneAsync(m => m.Id == model.Id,
            Builders<Master>.Update
                .Set(m => m.LastName, model.LastName)
                .Set(m => m.FirstName, model.FirstName)
                .Set(m => m.MiddleName, model.MiddleName)
                .Set(m => m.SpecialtyIds, model.SpecialtyIds));
        if (result.MatchedCount == 0) return NotFound();

        TempData["Success"] = "Изменения сохранены";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(string id)
    {
        var master = await _db.Masters.Find(m => m.Id == id).FirstOrDefaultAsync();
        if (master == null) return NotFound();

        var vm = new ConfirmDeleteVm
        {
            Title = "Удаление мастера",
            ObjectName = master.FullName,
            PostController = "Masters",
            PostAction = "Delete",
            Id = id,
            CancelUrl = Url.Action(nameof(Index))
        };

        var count = await _db.Appointments.CountDocumentsAsync(a => a.MasterId == id);
        if (count > 0)
            vm.Warnings.Add($"Будут удалены все записи к этому мастеру: {count} (вместе с журналом уведомлений по ним).");

        return View("ConfirmDelete", vm);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var removed = await _svc.DeleteAppointmentsAsync(Builders<Appointment>.Filter.Eq(a => a.MasterId, id));
        await _db.Masters.DeleteOneAsync(m => m.Id == id);

        TempData["Success"] = removed > 0 ? $"Мастер удалён вместе с записями ({removed})" : "Мастер удалён";
        return RedirectToAction(nameof(Index));
    }

    private static void Normalize(Master m)
    {
        m.LastName = m.LastName?.Trim();
        m.FirstName = m.FirstName?.Trim();
        m.MiddleName = string.IsNullOrWhiteSpace(m.MiddleName) ? null : m.MiddleName.Trim();
        m.SpecialtyIds = (m.SpecialtyIds ?? new List<string>()).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
    }

    private async Task LoadSpecialtiesAsync()
    {
        ViewBag.Specialties = await _db.Specialties.Find(Builders<Specialty>.Filter.Empty).SortBy(s => s.Name).ToListAsync();
    }

    private async Task ValidateSpecialtiesAsync(Master model)
    {
        if (model.SpecialtyIds.Count == 0)
        {
            ModelState.AddModelError(nameof(Master.SpecialtyIds), "Выберите хотя бы одну специальность");
            return;
        }

        var found = await _db.Specialties.CountDocumentsAsync(Builders<Specialty>.Filter.In(s => s.Id, model.SpecialtyIds));
        if (found != model.SpecialtyIds.Count)
            ModelState.AddModelError(nameof(Master.SpecialtyIds), "Одна из выбранных специальностей не найдена");
    }
}

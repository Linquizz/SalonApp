using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using SalonApp.Data;
using SalonApp.Models;
using SalonApp.Services;
using SalonApp.ViewModels;

namespace SalonApp.Controllers;

public class WorksController : Controller
{
    private const string EditableFields = "Name,DurationMinutes,SpecialtyId";

    private readonly MongoDbContext _db;
    private readonly AppointmentService _svc;

    public WorksController(MongoDbContext db, AppointmentService svc)
    {
        _db = db;
        _svc = svc;
    }

    public async Task<IActionResult> Index()
    {
        var works = await _db.WorkTypes.Find(Builders<WorkType>.Filter.Empty).SortBy(w => w.Name).ToListAsync();
        var specialties = (await _db.Specialties.Find(Builders<Specialty>.Filter.Empty).ToListAsync())
            .ToDictionary(s => s.Id, s => s.Name);

        var rows = works.Select(w => new WorkRowVm
        {
            Work = w,
            SpecialtyName = w.SpecialtyId != null && specialties.TryGetValue(w.SpecialtyId, out var n) ? n : "—"
        }).ToList();

        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadSpecialtiesAsync();
        return View("Form", new WorkType { DurationMinutes = 60 });
    }

    [HttpPost]
    public async Task<IActionResult> Create([Bind(EditableFields)] WorkType model)
    {
        model.Name = model.Name?.Trim();
        await ValidateSpecialtyAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadSpecialtiesAsync();
            return View("Form", model);
        }

        await _db.WorkTypes.InsertOneAsync(model);
        TempData["Success"] = "Вид работы добавлен";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAjax([Bind(EditableFields)] WorkType model)
    {
        model.Name = model.Name?.Trim();
        await ValidateSpecialtyAsync(model);
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
            return BadRequest(new { ok = false, errors });
        }

        await _db.WorkTypes.InsertOneAsync(model);
        return Json(new { ok = true, id = model.Id, name = model.Name, duration = model.DurationMinutes, specialtyId = model.SpecialtyId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var work = await _db.WorkTypes.Find(w => w.Id == id).FirstOrDefaultAsync();
        if (work == null) return NotFound();
        await LoadSpecialtiesAsync();
        return View("Form", work);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([Bind("Id," + EditableFields)] WorkType model)
    {
        model.Name = model.Name?.Trim();
        await ValidateSpecialtyAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadSpecialtiesAsync();
            return View("Form", model);
        }

        var result = await _db.WorkTypes.UpdateOneAsync(w => w.Id == model.Id,
            Builders<WorkType>.Update
                .Set(w => w.Name, model.Name)
                .Set(w => w.DurationMinutes, model.DurationMinutes)
                .Set(w => w.SpecialtyId, model.SpecialtyId));
        if (result.MatchedCount == 0) return NotFound();

        TempData["Success"] = "Изменения сохранены. Уже созданные записи сохраняют прежнее время окончания.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(string id)
    {
        var work = await _db.WorkTypes.Find(w => w.Id == id).FirstOrDefaultAsync();
        if (work == null) return NotFound();

        var vm = new ConfirmDeleteVm
        {
            Title = "Удаление вида работы",
            ObjectName = work.Name,
            PostController = "Works",
            PostAction = "Delete",
            Id = id,
            CancelUrl = Url.Action(nameof(Index))
        };

        var count = await _db.Appointments.CountDocumentsAsync(a => a.WorkTypeId == id);
        if (count > 0)
            vm.Warnings.Add($"Будут удалены все записи с этим видом работы: {count} (вместе с журналом уведомлений по ним).");

        return View("ConfirmDelete", vm);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var removed = await _svc.DeleteAppointmentsAsync(Builders<Appointment>.Filter.Eq(a => a.WorkTypeId, id));
        await _db.WorkTypes.DeleteOneAsync(w => w.Id == id);

        TempData["Success"] = removed > 0 ? $"Вид работы удалён вместе с записями ({removed})" : "Вид работы удалён";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadSpecialtiesAsync()
    {
        ViewBag.Specialties = await _db.Specialties.Find(Builders<Specialty>.Filter.Empty).SortBy(s => s.Name).ToListAsync();
    }

    private async Task ValidateSpecialtyAsync(WorkType model)
    {
        if (!string.IsNullOrEmpty(model.SpecialtyId)
            && !await _db.Specialties.Find(s => s.Id == model.SpecialtyId).AnyAsync())
        {
            ModelState.AddModelError(nameof(WorkType.SpecialtyId), "Выбранная специальность не найдена");
        }
    }
}

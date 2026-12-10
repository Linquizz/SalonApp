using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using SalonApp.Data;
using SalonApp.Services;
using SalonApp.ViewModels;

namespace SalonApp.Controllers;

public class HomeController : Controller
{
    private readonly MongoDbContext _db;
    private readonly AppointmentService _svc;

    public HomeController(MongoDbContext db, AppointmentService svc)
    {
        _db = db;
        _svc = svc;
    }

    public async Task<IActionResult> Index(string month)
    {
        if (string.IsNullOrEmpty(month)
            || !DateTime.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var first))
        {
            first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        }

        var gridStart = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
        var lastOfMonth = first.AddMonths(1).AddDays(-1);
        var gridEnd = lastOfMonth.AddDays(7 - (((int)lastOfMonth.DayOfWeek + 6) % 7));

        var from = DateTime.SpecifyKind(gridStart, DateTimeKind.Local);
        var to = DateTime.SpecifyKind(gridEnd, DateTimeKind.Local);

        var list = await _db.Appointments.Find(a => a.Start >= from && a.Start < to).SortBy(a => a.Start).ToListAsync();
        var rows = await _svc.BuildRowsAsync(list);
        var byDay = rows.GroupBy(r => r.Appointment.Start.Date).ToDictionary(g => g.Key, g => g.ToList());

        var days = new List<CalendarDayVm>();
        for (var d = gridStart; d < gridEnd; d = d.AddDays(1))
        {
            byDay.TryGetValue(d, out var dayRows);
            dayRows ??= new List<AppointmentRowVm>();

            var day = new CalendarDayVm
            {
                Date = d,
                InMonth = d.Month == first.Month,
                IsToday = d == DateTime.Today,
                Total = dayRows.Count,
                ActiveCount = dayRows.Count(r => !r.IsCancelled),
                Preview = dayRows.Take(3).Select(r => $"{r.Appointment.Start:HH:mm} {r.ClientShortName}").ToList(),
                MoreCount = Math.Max(0, dayRows.Count - 3)
            };

            if (dayRows.Count > 0)
            {
                var lines = dayRows.Take(10)
                    .Select(r => $"{r.Appointment.Start:HH:mm} {r.ClientName} — {r.WorkName} ({r.StatusName})");
                day.Tooltip = $"Записей: {dayRows.Count}\n" + string.Join("\n", lines)
                              + (dayRows.Count > 10 ? $"\n…и ещё {dayRows.Count - 10}" : "");
            }

            days.Add(day);
        }

        var vm = new CalendarVm
        {
            Month = first,
            PrevMonth = first.AddMonths(-1).ToString("yyyy-MM"),
            NextMonth = first.AddMonths(1).ToString("yyyy-MM"),
            Weeks = days.Chunk(7).Select(w => w.ToList()).ToList()
        };
        return View(vm);
    }

    public async Task<IActionResult> Day(DateTime? date)
    {
        var day = DateTime.SpecifyKind((date ?? DateTime.Today).Date, DateTimeKind.Local);
        var nextDay = day.AddDays(1);

        var list = await _db.Appointments
            .Find(a => a.Start >= day && a.Start < nextDay)
            .SortBy(a => a.Start).ThenBy(a => a.End)
            .ToListAsync();

        return View(new ScheduleVm
        {
            Date = day,
            Rows = await _svc.BuildRowsAsync(list)
        });
    }
}

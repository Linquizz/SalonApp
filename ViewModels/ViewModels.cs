using System.ComponentModel.DataAnnotations;
using SalonApp.Models;

namespace SalonApp.ViewModels;

public record MasterOption(string Value, string Text, string SpecialtyIds);

public class LoginVm
{
    [Required(ErrorMessage = "Введите электронную почту")]
    [EmailAddress(ErrorMessage = "Некорректный адрес электронной почты")]
    [Display(Name = "Электронная почта")]
    public string Email { get; set; }

    [Required(ErrorMessage = "Введите пароль")]
    [DataType(DataType.Password)]
    [Display(Name = "Пароль")]
    public string Password { get; set; }

    [Display(Name = "Запомнить меня")]
    public bool RememberMe { get; set; }

    public string ReturnUrl { get; set; }
}

public class AppointmentRowVm
{
    public Appointment Appointment { get; set; }
    public string ClientName { get; set; }
    public string ClientShortName { get; set; }
    public string ClientPhone { get; set; }
    public string MasterName { get; set; }
    public string WorkName { get; set; }
    public string StatusName { get; set; }
    public bool IsCancelled { get; set; }
    public List<Status> Statuses { get; set; } = new();

    public bool HasTelegram { get; set; }

    public bool CanNotify { get; set; }

    public string NotificationInfo { get; set; }
}

public class ScheduleVm
{
    public DateTime Date { get; set; }
    public List<AppointmentRowVm> Rows { get; set; } = new();
}

public class CalendarDayVm
{
    public DateTime Date { get; set; }
    public bool InMonth { get; set; }
    public bool IsToday { get; set; }
    public int Total { get; set; }
    public int ActiveCount { get; set; }
    public List<string> Preview { get; set; } = new();
    public int MoreCount { get; set; }
    public string Tooltip { get; set; }
}

public class CalendarVm
{
    public DateTime Month { get; set; }
    public string PrevMonth { get; set; }
    public string NextMonth { get; set; }
    public List<List<CalendarDayVm>> Weeks { get; set; } = new();
}

public class AppointmentFormVm
{
    public string Id { get; set; }

    [Required(ErrorMessage = "Выберите клиента")]
    public string ClientId { get; set; }

    [Required(ErrorMessage = "Выберите мастера")]
    public string MasterId { get; set; }

    [Required(ErrorMessage = "Выберите вид работы")]
    public string WorkTypeId { get; set; }

    [Required(ErrorMessage = "Укажите дату и время начала")]
    public DateTime? Start { get; set; }

    public DateTime? End { get; set; }

    public string StatusId { get; set; }

    public List<Client> Clients { get; set; } = new();
    public List<MasterOption> Masters { get; set; } = new();
    public List<WorkType> Works { get; set; } = new();
    public List<Status> Statuses { get; set; } = new();
    public List<Specialty> Specialties { get; set; } = new();
}

public class ClientDetailsVm
{
    public Client Client { get; set; }
    public List<AppointmentRowVm> Appointments { get; set; } = new();
    public string BotLink { get; set; }
    public string QrDataUri { get; set; }
}

public class MasterRowVm
{
    public Master Master { get; set; }
    public string SpecialtyNames { get; set; }
}

public class WorkRowVm
{
    public WorkType Work { get; set; }
    public string SpecialtyName { get; set; }
}

public class SettingsPageVm
{
    public AppSettings Settings { get; set; }
    public List<string> Channels { get; set; } = new();
    public bool TelegramConfigured { get; set; }
    public string BotUsername { get; set; }
}

public class ConfirmDeleteVm
{
    public string Title { get; set; }
    public string ObjectName { get; set; }
    public List<string> Warnings { get; set; } = new();
    public string BlockReason { get; set; }
    public string PostController { get; set; }
    public string PostAction { get; set; }
    public string Id { get; set; }
    public string ReturnDate { get; set; }
    public string CancelUrl { get; set; }
}

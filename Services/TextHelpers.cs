using SalonApp.Models;

namespace SalonApp.Services;

public static class TextHelpers
{
    public static string FormatDuration(int minutes)
    {
        var h = minutes / 60;
        var m = minutes % 60;
        if (h > 0 && m > 0) return $"{h} ч {m} мин";
        if (h > 0) return $"{h} ч";
        return $"{m} мин";
    }

    public static string BuildReminder(Client client, Appointment a, string masterName, string workName)
    {
        return $"Здравствуйте, {client.FirstName}!\n" +
               $"Напоминаем, что вы записаны в салон на {a.Start:dd.MM.yyyy} в {a.Start:HH:mm}.\n" +
               $"Услуга: {workName}. Мастер: {masterName}.\n" +
               "Если планы изменились, пожалуйста, сообщите нам заранее.";
    }
}

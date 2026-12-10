using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace SalonApp.Models;

public class AppSettings
{
    public const string MainId = "main";

    [BsonId]
    public string Id { get; set; } = MainId;

    [Range(1, 10080, ErrorMessage = "Укажите время от 1 минуты до 7 суток (10080 минут)")]
    [Display(Name = "Напоминать за (минут до записи)")]
    public int RemindBeforeMinutes { get; set; } = 60;

    [Required(ErrorMessage = "Выберите канал уведомлений")]
    [Display(Name = "Канал уведомлений")]
    public string Channel { get; set; } = "Telegram";
}

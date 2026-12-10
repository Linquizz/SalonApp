using System.ComponentModel.DataAnnotations;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SalonApp.Models;

[BsonIgnoreExtraElements]
public class Client
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; }

    [Required(ErrorMessage = "Укажите фамилию")]
    [StringLength(50, ErrorMessage = "Фамилия — не более 50 символов")]
    [RegularExpression(NameRules.Pattern, ErrorMessage = NameRules.Error)]
    [Display(Name = "Фамилия")]
    public string LastName { get; set; }

    [Required(ErrorMessage = "Укажите имя")]
    [StringLength(50, ErrorMessage = "Имя — не более 50 символов")]
    [RegularExpression(NameRules.Pattern, ErrorMessage = NameRules.Error)]
    [Display(Name = "Имя")]
    public string FirstName { get; set; }

    [StringLength(50, ErrorMessage = "Отчество — не более 50 символов")]
    [RegularExpression(NameRules.Pattern, ErrorMessage = NameRules.Error)]
    [Display(Name = "Отчество")]
    public string MiddleName { get; set; }

    [BsonDateTimeOptions(DateOnly = true)]
    [Display(Name = "Дата рождения")]
    public DateTime? BirthDate { get; set; }

    [Required(ErrorMessage = "Укажите номер телефона")]
    [RegularExpression(@"^\+?[0-9\s\-\(\)]{10,20}$", ErrorMessage = "Телефон указан неверно (пример: +7 900 123-45-67)")]
    [Display(Name = "Номер телефона")]
    public string Phone { get; set; }

    [EmailAddress(ErrorMessage = "Некорректный адрес электронной почты")]
    [Display(Name = "Email")]
    public string Email { get; set; }

    [StringLength(150, ErrorMessage = "Комментарий — не более 150 символов")]
    [Display(Name = "Комментарий")]
    public string Comment { get; set; }
    public long? TelegramChatId { get; set; }
    public string LinkToken { get; set; }

    [BsonIgnore]
    public string FullName =>
        string.Join(" ", new[] { LastName, FirstName, MiddleName }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [BsonIgnore]
    public string ShortName =>
        string.IsNullOrEmpty(FirstName) ? LastName : $"{LastName} {FirstName[0]}.";
}

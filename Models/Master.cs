using System.ComponentModel.DataAnnotations;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SalonApp.Models;

[BsonIgnoreExtraElements]
public class Master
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

    [BsonRepresentation(BsonType.ObjectId)]
    public List<string> SpecialtyIds { get; set; } = new();

    [BsonIgnore]
    public string FullName =>
        string.Join(" ", new[] { LastName, FirstName, MiddleName }.Where(s => !string.IsNullOrWhiteSpace(s)));

    [BsonIgnore]
    public string ShortName =>
        string.IsNullOrEmpty(FirstName) ? LastName : $"{LastName} {FirstName[0]}.";
}

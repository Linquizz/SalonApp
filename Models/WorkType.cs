using System.ComponentModel.DataAnnotations;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SalonApp.Models;

[BsonIgnoreExtraElements]
public class WorkType
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; }

    [Required(ErrorMessage = "Укажите название вида работы")]
    [StringLength(100, ErrorMessage = "Название не длиннее 100 символов")]
    [Display(Name = "Название")]
    public string Name { get; set; }

    [Range(5, 600, ErrorMessage = "Продолжительность — от 5 до 600 минут")]
    [Display(Name = "Продолжительность (минут)")]
    public int DurationMinutes { get; set; }

    [BsonRepresentation(BsonType.ObjectId)]
    [Required(ErrorMessage = "Выберите специальность")]
    [Display(Name = "Специальность")]
    public string SpecialtyId { get; set; }
}

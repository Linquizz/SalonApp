using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SalonApp.Models;

public class Appointment
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; }

    [BsonRepresentation(BsonType.ObjectId)] public string ClientId { get; set; }
    [BsonRepresentation(BsonType.ObjectId)] public string MasterId { get; set; }
    [BsonRepresentation(BsonType.ObjectId)] public string WorkTypeId { get; set; }
    [BsonRepresentation(BsonType.ObjectId)] public string StatusId { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime Start { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime End { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

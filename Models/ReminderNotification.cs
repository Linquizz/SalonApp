using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SalonApp.Models;

public class ReminderNotification
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; }

    [BsonRepresentation(BsonType.ObjectId)] public string AppointmentId { get; set; }
    [BsonRepresentation(BsonType.ObjectId)] public string ClientId { get; set; }

    public string Channel { get; set; }
    public bool IsSent { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime? SentAt { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime? LastAttemptAt { get; set; }

    public int Attempts { get; set; }

    public string LastError { get; set; }
    public string Text { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime? ManualSentAt { get; set; }

    public int ManualSentCount { get; set; }
}

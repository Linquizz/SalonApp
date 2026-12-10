using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SalonApp.Models;

public class Status
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; }

    public string Name { get; set; }

    public bool IsDefault { get; set; }

    public bool IsCancelled { get; set; }
}

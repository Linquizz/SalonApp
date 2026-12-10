using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace SalonApp.Models;

public class Specialty
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; }

    public string Name { get; set; }
}

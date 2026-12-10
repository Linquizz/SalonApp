using Microsoft.Extensions.Options;
using MongoDB.Driver;
using SalonApp.Models;

namespace SalonApp.Data;

public class MongoDbSettings
{
    public string ConnectionString { get; set; } = "mongodb://localhost:27017";
    public string DatabaseName { get; set; } = "salon_db";
}

public class MongoDbContext
{
    public IMongoCollection<User> Users { get; }
    public IMongoCollection<Client> Clients { get; }
    public IMongoCollection<Specialty> Specialties { get; }
    public IMongoCollection<Master> Masters { get; }
    public IMongoCollection<WorkType> WorkTypes { get; }
    public IMongoCollection<Status> Statuses { get; }
    public IMongoCollection<Appointment> Appointments { get; }
    public IMongoCollection<AppSettings> Settings { get; }
    public IMongoCollection<ReminderNotification> Notifications { get; }

    public MongoDbContext(IOptions<MongoDbSettings> options)
    {
        var clientSettings = MongoClientSettings.FromConnectionString(options.Value.ConnectionString);
        clientSettings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);

        var client = new MongoClient(clientSettings);
        var db = client.GetDatabase(options.Value.DatabaseName);

        Users = db.GetCollection<User>("users");
        Clients = db.GetCollection<Client>("clients");
        Specialties = db.GetCollection<Specialty>("specialties");
        Masters = db.GetCollection<Master>("masters");
        WorkTypes = db.GetCollection<WorkType>("work_types");
        Statuses = db.GetCollection<Status>("statuses");
        Appointments = db.GetCollection<Appointment>("appointments");
        Settings = db.GetCollection<AppSettings>("settings");
        Notifications = db.GetCollection<ReminderNotification>("notifications");
    }
}

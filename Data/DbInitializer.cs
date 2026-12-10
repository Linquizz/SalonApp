using MongoDB.Driver;
using SalonApp.Models;
using SalonApp.Services;

namespace SalonApp.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(MongoDbContext db, PasswordService pw, IConfiguration cfg)
    {
        await db.Users.Indexes.CreateOneAsync(new CreateIndexModel<User>(
            Builders<User>.IndexKeys.Ascending(u => u.Email), new CreateIndexOptions { Unique = true }));

        await db.Clients.Indexes.CreateOneAsync(new CreateIndexModel<Client>(
            Builders<Client>.IndexKeys.Ascending(c => c.LinkToken), new CreateIndexOptions { Unique = true }));

        await db.Appointments.Indexes.CreateOneAsync(new CreateIndexModel<Appointment>(
            Builders<Appointment>.IndexKeys.Ascending(a => a.MasterId).Ascending(a => a.Start)));

        await db.Appointments.Indexes.CreateOneAsync(new CreateIndexModel<Appointment>(
            Builders<Appointment>.IndexKeys.Ascending(a => a.Start)));

        await db.Notifications.Indexes.CreateOneAsync(new CreateIndexModel<ReminderNotification>(
            Builders<ReminderNotification>.IndexKeys.Ascending(n => n.AppointmentId),
            new CreateIndexOptions { Unique = true }));

        if (await db.Users.CountDocumentsAsync(Builders<User>.Filter.Empty) == 0)
        {
            await db.Users.InsertOneAsync(new User
            {
                Email = (cfg["Seed:AdminEmail"] ?? "admin@salon.local").Trim().ToLowerInvariant(),
                PasswordHash = pw.Hash(cfg["Seed:AdminPassword"] ?? "Admin123!"),
                FullName = cfg["Seed:AdminFullName"] ?? "Администратор",
                IsActive = true
            });
        }

        if (await db.Statuses.CountDocumentsAsync(Builders<Status>.Filter.Empty) == 0)
        {
            await db.Statuses.InsertManyAsync(new[]
            {
                new Status { Name = "В очереди", IsDefault = true },
                new Status { Name = "В работе" },
                new Status { Name = "Завершена" },
                new Status { Name = "Отказ", IsCancelled = true }
            });
        }

        if (await db.Settings.CountDocumentsAsync(s => s.Id == AppSettings.MainId) == 0)
        {
            await db.Settings.InsertOneAsync(new AppSettings());
        }

        var demo = cfg.GetValue<bool>("Seed:DemoData");
        if (demo
            && await db.Specialties.CountDocumentsAsync(Builders<Specialty>.Filter.Empty) == 0
            && await db.WorkTypes.CountDocumentsAsync(Builders<WorkType>.Filter.Empty) == 0
            && await db.Masters.CountDocumentsAsync(Builders<Master>.Filter.Empty) == 0)
        {
            var hair = new Specialty { Name = "Парикмахер" };
            var massage = new Specialty { Name = "Массажист" };
            var nails = new Specialty { Name = "Мастер маникюра" };
            await db.Specialties.InsertManyAsync(new[] { hair, massage, nails });

            await db.WorkTypes.InsertManyAsync(new[]
            {
                new WorkType { Name = "Стрижка женская", DurationMinutes = 60, SpecialtyId = hair.Id },
                new WorkType { Name = "Стрижка мужская", DurationMinutes = 30, SpecialtyId = hair.Id },
                new WorkType { Name = "Массаж спины", DurationMinutes = 45, SpecialtyId = massage.Id },
                new WorkType { Name = "Маникюр", DurationMinutes = 90, SpecialtyId = nails.Id }
            });

            await db.Masters.InsertManyAsync(new[]
            {
                new Master { LastName = "Петрова", FirstName = "Анна", MiddleName = "Сергеевна",
                             SpecialtyIds = new List<string> { hair.Id } },
                new Master { LastName = "Иванов", FirstName = "Дмитрий", MiddleName = "Олегович",
                             SpecialtyIds = new List<string> { massage.Id, hair.Id } },
                new Master { LastName = "Смирнова", FirstName = "Елена", MiddleName = "Викторовна",
                             SpecialtyIds = new List<string> { nails.Id } }
            });
        }
    }
}

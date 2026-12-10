using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using SalonApp.Data;
using SalonApp.Services;

var culture = new CultureInfo("ru-RU");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<MongoDbSettings>(builder.Configuration.GetSection("MongoDb"));
builder.Services.Configure<TelegramSettings>(builder.Configuration.GetSection("Telegram"));

builder.Services.AddSingleton<MongoDbContext>();                        // подключение к MongoDB (одно на всё приложение)
builder.Services.AddSingleton<PasswordService>();                       // хеширование паролей
builder.Services.AddSingleton<QrCodeService>();                         // генерация QR-кодов
builder.Services.AddHttpClient();
builder.Services.AddSingleton<TelegramApi>();                           // обёртка над Telegram Bot API
builder.Services.AddSingleton<INotificationChannel, TelegramChannel>(); // канал уведомлений (сюда можно добавить MAX)
builder.Services.AddScoped<AppointmentService>();                       // бизнес-логика записей

builder.Services.AddHostedService<ReminderBackgroundService>();         // раз в минуту ищет записи и шлёт напоминания
builder.Services.AddHostedService<TelegramPollingService>();            // слушает бота: привязка клиента по ссылке /start

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
    });

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AuthorizeFilter());                       // всё закрыто, пока не вошли
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()); // защита POST-форм (CSRF)
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<MongoDbContext>();
        var pw = scope.ServiceProvider.GetRequiredService<PasswordService>();
        await DbInitializer.InitializeAsync(db, pw, app.Configuration);
    }
    catch (Exception ex)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("Не удалось подключиться к MongoDB. Проверьте, что служба MongoDB запущена " +
                          "и строка подключения в appsettings.json верна.");
        Console.WriteLine(ex.Message);
        Console.ResetColor();
        throw;
    }
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

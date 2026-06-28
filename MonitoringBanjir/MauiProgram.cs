using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MonitoringBanjir.Data;
using MonitoringBanjir.Services;
using System.Text.Json;

namespace MonitoringBanjir;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // ── Database PostgreSQL Cloud (Supabase) ────────────────────────
        // Connection string dibaca dari secrets.json (file ini di-exclude dari git).
        // Salin secrets.example.json menjadi secrets.json dan isi dengan credential Anda.
        var connectionString = LoadSecret("DatabaseConnectionString");
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        // ── Services ─────────────────────────────────────────────────
        builder.Services.AddScoped<UserService>();
        builder.Services.AddScoped<ActivityLogService>();
        builder.Services.AddScoped<FloodDataService>();
        builder.Services.AddScoped<ExportService>();
        builder.Services.AddSingleton<FaceRecognitionService>();
        builder.Services.AddSingleton<CameraService>();

        // ── AI & Algoritma ───────────────────────────────────────────
        builder.Services.AddSingleton<FuzzyLogicEngine>();
        builder.Services.AddSingleton<NeuralNetworkEngine>(sp => 
        {
            var nn = new NeuralNetworkEngine();
            nn.PretrainModel(3000); // Pretrain model saat app nyala
            return nn;
        });
        builder.Services.AddSingleton<KMeansEngine>();

        // ── Chatbot AI ───────────────────────────────────────────
        builder.Services.AddSingleton<GeminiChatService>();
        builder.Services.AddTransient<Pages.LoginPage>();
        builder.Services.AddTransient<Pages.ChatbotPage>();

        builder.Services.AddTransient<Pages.SimulasiAIPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        // ── Inisialisasi database di background secara async ───────
        DbInitializer.Initialize(app.Services);

        return app;
    }

    /// <summary>
    /// Membaca nilai dari secrets.json. File ini di-exclude dari git (.gitignore).
    /// Salin secrets.example.json menjadi secrets.json dan isi dengan credential Anda.
    /// </summary>
    private static string LoadSecret(string key)
    {
        try
        {
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "secrets.json"),
                Path.Combine(AppContext.BaseDirectory, "..", "secrets.json"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "secrets.json"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "secrets.json"),
            };

            foreach (var path in candidates)
            {
                var fullPath = Path.GetFullPath(path);
                if (File.Exists(fullPath))
                {
                    var json = File.ReadAllText(fullPath);
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty(key, out var el))
                    {
                        var value = el.GetString() ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(value))
                            return value;
                    }
                }
            }
        }
        catch
        {
            // Gagal baca file secrets.json
        }

        return string.Empty;
    }
}

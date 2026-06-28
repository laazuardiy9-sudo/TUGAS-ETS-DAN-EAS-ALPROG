using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MonitoringBanjir.Data;
using MonitoringBanjir.Services;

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

        // Connection string: Simpan di secrets.json (di-exclude dari git!)
        // Salin dari secrets.example.json, isi dengan credential Anda.
        var connectionString = "LIHAT_secrets.json_untuk_connection_string";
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
}

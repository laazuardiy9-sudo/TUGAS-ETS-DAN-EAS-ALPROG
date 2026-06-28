using MonitoringBanjir.Models;
using MonitoringBanjir.Services;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace MonitoringBanjir.Pages;

public partial class DashboardUmumPage : ContentPage
{
    private readonly User _currentUser;
    private readonly FloodDataService _floodService;
    private readonly ActivityLogService _logService;
    private CancellationTokenSource? _cts;
    private readonly Random _rng = new();

    // Simulasi sensor (akan diganti data real dari IoT)
    private double _waterLevel = 142;
    private double _flowRate   = 3.2;
    private double _rainfall   = 8.4;
    private double _temperature = 27.1;

    public DashboardUmumPage(User user)
    {
        InitializeComponent();
        _currentUser  = user;
        _floodService = IPlatformApplication.Current!.Services.GetRequiredService<FloodDataService>();
        _logService   = IPlatformApplication.Current!.Services.GetRequiredService<ActivityLogService>();

        WelcomeLabel.Text = $"Halo, {user.Username}";
        TimeLabel.Text    = $"  ·  {DateTime.Now:dd MMM, HH:mm}";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        StartLiveClock();
        StartSensorUpdates();
        await LoadLocationsAsync();

        // Catat activity log
        _ = _logService.LogAsync(_currentUser, ActivityLogService.ACTION_VIEW_DATA,
            "Membuka Dashboard Masyarakat Umum");
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    // ── Jam real-time ────────────────────────────────────────────
    private void StartLiveClock()
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                var now = DateTime.Now;
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    ClockLabel.Text = now.ToString("HH:mm:ss");
                    DateLabel.Text  = now.ToString("ddd, dd MMM yyyy").ToUpper();
                });
                await Task.Delay(1000, token);
            }
        }, token);
    }

    // ── Simulasi sensor ──────────────────────────────────────────
    private void StartSensorUpdates()
    {
        var token = _cts!.Token;
        Task.Run(async () =>
        {
            await MainThread.InvokeOnMainThreadAsync(UpdateSensorUI);
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(3000, token);
                _waterLevel  = Clamp(_waterLevel  + (_rng.NextDouble() - 0.45) * 6, 10, 350);
                _flowRate    = Clamp(_flowRate    + (_rng.NextDouble() - 0.45) * 0.3, 0, 20);
                _rainfall    = Clamp(_rainfall    + (_rng.NextDouble() - 0.48) * 1.5, 0, 80);
                _temperature = Clamp(_temperature + (_rng.NextDouble() - 0.5) * 0.4, 15, 40);
                await MainThread.InvokeOnMainThreadAsync(UpdateSensorUI);
            }
        }, token);
    }

    private void UpdateSensorUI()
    {
        WaterLevelValue.Text = $"{_waterLevel:F0}";
        FlowRateValue.Text   = $"{_flowRate:F1}";
        RainfallValue.Text   = $"{_rainfall:F1}";
        TempValue.Text       = $"{_temperature:F1}";

        // Status tinggi air
        (string wLabel, string wColor) = _waterLevel switch
        {
            >= 250 => ("BAHAYA", "#FF3366"),
            >= 180 => ("SIAGA",  "#FFD600"),
            >= 100 => ("WASPADA","#FF6B35"),
            _      => ("Normal", "#00FF88")
        };
        WaterStatus.Text      = wLabel;
        WaterStatus.TextColor = MauiColor.FromArgb(wColor);

        FlowStatus.Text      = _flowRate > 10 ? "Tinggi" : "Normal";
        FlowStatus.TextColor = MauiColor.FromArgb(_flowRate > 10 ? "#FFD600" : "#00FF88");

        RainStatus.Text      = _rainfall switch { > 50 => "Lebat", > 20 => "Sedang", _ => "Ringan" };
        RainStatus.TextColor = MauiColor.FromArgb(_rainfall switch
            { > 50 => "#FF3366", > 20 => "#FFD600", _ => "#00FF88" });

        TempStatus.Text      = _temperature > 35 ? "Panas" : "Normal";
        TempStatus.TextColor = MauiColor.FromArgb(_temperature > 35 ? "#FF6B35" : "#00FF88");

        UpdateAlertBanner();
    }

    private void UpdateAlertBanner()
    {
        string icon, titleText, msgText, bgColor, strokeColor, textColor;
        if (_waterLevel >= 250)
        {
            (icon, titleText, bgColor, strokeColor, textColor) =
                ("⚠", $"⚠ BAHAYA BANJIR — {_waterLevel:F0} cm", "#FF336618", "#FF3366", "#FF3366");
            msgText = "Tinggi air melebihi batas kritis! Segera evakuasi!";
        }
        else if (_waterLevel >= 180)
        {
            (icon, titleText, bgColor, strokeColor, textColor) =
                ("!", "SIAGA — WASPADA BANJIR", "#FFD60015", "#FFD600", "#FFD600");
            msgText = $"Tinggi air {_waterLevel:F0} cm mendekati batas berbahaya.";
        }
        else
        {
            (icon, titleText, bgColor, strokeColor, textColor) =
                ("✓", "STATUS NORMAL", "#00FF8812", "#00FF8855", "#00FF88");
            msgText = "Semua sensor dalam kondisi normal. Tidak ada peringatan.";
        }

        AlertBanner.BackgroundColor = MauiColor.FromArgb(bgColor);
        AlertBanner.Stroke          = new SolidColorBrush(MauiColor.FromArgb(strokeColor));
        AlertIcon.Text              = icon;
        AlertIcon.TextColor         = MauiColor.FromArgb(textColor);
        AlertTitle.Text             = titleText;
        AlertTitle.TextColor        = MauiColor.FromArgb(textColor);
        AlertMessage.Text           = msgText;
        AlertTime.Text              = DateTime.Now.ToString("HH:mm");
    }

    // ── Load lokasi dari database ─────────────────────────────────
    private async Task LoadLocationsAsync(string keyword = "")
    {
        List<FloodReading> readings;
        if (string.IsNullOrWhiteSpace(keyword))
            readings = await _floodService.GetLatestReadingsAsync();
        else
            readings = await _floodService.SearchByLocationAsync(keyword);

        await MainThread.InvokeOnMainThreadAsync(() => BuildLocationList(readings, keyword));
    }

    private void BuildLocationList(List<FloodReading> readings, string keyword)
    {
        LocationList.Children.Clear();
        NoResultLabel.IsVisible = readings.Count == 0 && !string.IsNullOrWhiteSpace(keyword);

        foreach (var r in readings)
        {
            var row = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition { Width = GridLength.Star },
                    new ColumnDefinition { Width = new GridLength(80) },
                    new ColumnDefinition { Width = new GridLength(100) }
                ],
                BackgroundColor = MauiColor.FromArgb("#0D1E35"),
                Padding = new Thickness(10, 8)
            };

            row.Add(new VerticalStackLayout
            {
                Spacing = 2,
                Children =
                {
                    new Label { Text = r.LocationName, FontSize = 12,
                        TextColor = MauiColor.FromArgb("#E8F4FD"), FontAttributes = FontAttributes.Bold },
                    new Label { Text = r.District, FontSize = 10,
                        TextColor = MauiColor.FromArgb("#7B9BB5") }
                }
            }, 0, 0);

            row.Add(new Label
            {
                Text = $"{r.StatusIcon} {r.RiskLabel}",
                FontSize = 10, FontAttributes = FontAttributes.Bold,
                TextColor = MauiColor.FromArgb(r.StatusColor),
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions   = LayoutOptions.Center
            }, 1, 0);

            row.Add(new Label
            {
                Text = r.RecordedAt.ToString("HH:mm"),
                FontSize = 10, TextColor = MauiColor.FromArgb("#7B9BB5"),
                HorizontalOptions = LayoutOptions.End,
                VerticalOptions   = LayoutOptions.Center
            }, 2, 0);

            LocationList.Children.Add(row);
        }
    }

    // ── Event handlers ────────────────────────────────────────────
    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.NewTextValue))
            _ = LoadLocationsAsync();
    }

    private async void OnSearchClicked(object? sender, EventArgs e)
    {
        var keyword = SearchEntry.Text?.Trim() ?? "";
        await LoadLocationsAsync(keyword);
    }

    private async void OnLogoutClicked(object? sender, EventArgs e)
    {
        bool ok = await DisplayAlertAsync("Keluar", "Yakin ingin keluar?", "Ya, Keluar", "Batal");
        if (!ok) return;
        await _logService.LogAsync(_currentUser, ActivityLogService.ACTION_LOGOUT, "");
        _cts?.Cancel();
        await Navigation.PopToRootAsync();
    }

    private async void OnChatbotClicked(object sender, EventArgs e)
    {
        var chatbotPage = IPlatformApplication.Current!.Services.GetRequiredService<ChatbotPage>();
        await Navigation.PushModalAsync(chatbotPage);
    }

    private static double Clamp(double v, double min, double max)
        => Math.Max(min, Math.Min(max, v));
}

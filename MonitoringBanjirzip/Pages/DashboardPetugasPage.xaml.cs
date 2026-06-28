using MonitoringBanjir.Models;
using MonitoringBanjir.Services;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace MonitoringBanjir.Pages;

public partial class DashboardPetugasPage : ContentPage
{
    private readonly User _currentUser;
    private readonly FloodDataService _floodService;
    private readonly ActivityLogService _logService;
    private CancellationTokenSource? _cts;
    private readonly Random _rng = new();

    private double _waterLevel = 142, _flowRate = 3.2, _rainfall = 8.4, _temperature = 27.1;

    public DashboardPetugasPage(User user)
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
        await LoadMyHistoryAsync();
        _ = _logService.LogAsync(_currentUser, ActivityLogService.ACTION_VIEW_DATA,
            "Membuka Dashboard Petugas Lapangan");
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    // ── Clock ─────────────────────────────────────────────────────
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

    // ── Sensor simulasi ───────────────────────────────────────────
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
                _temperature = Clamp(_temperature + (_rng.NextDouble() - 0.5)  * 0.4, 15, 40);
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

        var (wLabel, wColor) = _waterLevel switch
        {
            >= 250 => ("BAHAYA", "#FF3366"),
            >= 180 => ("SIAGA",  "#FFD600"),
            >= 100 => ("WASPADA","#FF6B35"),
            _      => ("Normal", "#00FF88")
        };
        WaterStatus.Text = wLabel; WaterStatus.TextColor = MauiColor.FromArgb(wColor);
        FlowStatus.Text  = _flowRate > 10 ? "Tinggi" : "Normal";
        FlowStatus.TextColor = MauiColor.FromArgb(_flowRate > 10 ? "#FFD600" : "#00FF88");
        RainStatus.Text  = _rainfall switch { > 50 => "Lebat", > 20 => "Sedang", _ => "Ringan" };
        RainStatus.TextColor = MauiColor.FromArgb(_rainfall switch
            { > 50 => "#FF3366", > 20 => "#FFD600", _ => "#00FF88" });
        TempStatus.Text  = _temperature > 35 ? "Panas" : "Normal";
        TempStatus.TextColor = MauiColor.FromArgb(_temperature > 35 ? "#FF6B35" : "#00FF88");

        // Alert banner
        string icon, title, msg, bg, stroke, tc;
        if (_waterLevel >= 250)
        { (icon, title, bg, stroke, tc) = ("⚠", "⚠ BAHAYA — EVAKUASI", "#FF336618", "#FF3366", "#FF3366");
          msg = $"Tinggi air {_waterLevel:F0} cm! Segera laporkan!"; }
        else if (_waterLevel >= 180)
        { (icon, title, bg, stroke, tc) = ("!", "SIAGA — WASPADA", "#FFD60015", "#FFD600", "#FFD600");
          msg = $"Tinggi air {_waterLevel:F0} cm — pantau terus."; }
        else
        { (icon, title, bg, stroke, tc) = ("✓", "STATUS NORMAL", "#00FF8812", "#00FF8855", "#00FF88");
          msg = "Kondisi normal. Lanjutkan pemantauan rutin."; }

        AlertBanner.BackgroundColor = MauiColor.FromArgb(bg);
        AlertBanner.Stroke          = new SolidColorBrush(MauiColor.FromArgb(stroke));
        AlertIcon.Text = icon; AlertIcon.TextColor = MauiColor.FromArgb(tc);
        AlertTitle.Text = title; AlertTitle.TextColor = MauiColor.FromArgb(tc);
        AlertMessage.Text = msg;
        AlertTime.Text = DateTime.Now.ToString("HH:mm");
    }

    // ── Submit data lapangan ──────────────────────────────────────
    private async void OnSubmitDataClicked(object? sender, EventArgs e)
    {
        // Validasi input
        var location = LocationEntry.Text?.Trim() ?? "";
        var district = DistrictEntry.Text?.Trim() ?? "";

        if (string.IsNullOrEmpty(location))
        { await DisplayAlertAsync("Validasi", "Nama lokasi wajib diisi.", "OK"); return; }

        if (!double.TryParse(WaterLevelInput.Text, out double wl) || wl < 0)
        { await DisplayAlertAsync("Validasi", "Tinggi air harus angka positif.", "OK"); return; }

        double.TryParse(RainfallInput.Text, out double rain);
        double.TryParse(FlowVelocityInput.Text, out double flow);
        double.TryParse(HumidityInput.Text, out double hum);
        if (hum == 0) hum = 75; // default

        var reading = new FloodReading
        {
            LocationName    = location,
            District        = district,
            WaterLevel      = wl,
            Rainfall        = rain,
            FlowVelocity    = flow,
            Humidity        = hum,
            Temperature     = _temperature,
            Source          = "petugas",
            InputByUserId   = _currentUser.Id,
            InputByUsername = _currentUser.Username
        };

        var saved = await _floodService.AddReadingAsync(reading);

        // Catat activity log
        await _logService.LogAsync(_currentUser, ActivityLogService.ACTION_INPUT_DATA,
            $"Input data: {location} | WL={wl}cm | Status={saved.RiskLabel}");

        // Reset form
        LocationEntry.Text = DistrictEntry.Text = WaterLevelInput.Text =
        RainfallInput.Text = FlowVelocityInput.Text = HumidityInput.Text = "";

        InputStatusLabel.Text = $"✓ Terkirim {DateTime.Now:HH:mm}";
        InputStatusLabel.TextColor = MauiColor.FromArgb("#00FF88");

        await LoadMyHistoryAsync();
        await DisplayAlertAsync("Berhasil",
            $"Data '{location}' tersimpan.\nStatus: {saved.RiskLabel} ({saved.WaterLevel:F0} cm)", "OK");
    }

    // ── Riwayat input saya ────────────────────────────────────────
    private async Task LoadMyHistoryAsync()
    {
        var history = await _floodService.GetReadingsByPetugasAsync(_currentUser.Id, 10);
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            HistoryList.Children.Clear();
            HistoryCountLabel.Text = $"{history.Count} data";

            if (history.Count == 0)
            {
                HistoryList.Children.Add(new Label
                {
                    Text = "Belum ada data yang diinput.",
                    FontSize = 11, TextColor = MauiColor.FromArgb("#3D5A73")
                });
                return;
            }

            foreach (var r in history)
            {
                var row = new Grid
                {
                    ColumnDefinitions =
                    [
                        new ColumnDefinition { Width = GridLength.Star },
                        new ColumnDefinition { Width = new GridLength(70) },
                        new ColumnDefinition { Width = new GridLength(50) }
                    ],
                    BackgroundColor = MauiColor.FromArgb("#0D1E35"),
                    Padding = new Thickness(10, 7)
                };

                row.Add(new VerticalStackLayout
                {
                    Spacing = 1,
                    Children =
                    {
                        new Label { Text = r.LocationName, FontSize = 11,
                            TextColor = MauiColor.FromArgb("#E8F4FD"), FontAttributes = FontAttributes.Bold },
                        new Label { Text = $"WL: {r.WaterLevel:F0}cm | Rain: {r.Rainfall:F0}mm/h",
                            FontSize = 10, TextColor = MauiColor.FromArgb("#7B9BB5") }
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

                HistoryList.Children.Add(row);
            }
        });
    }

    // ── Logout ────────────────────────────────────────────────────
    private async void OnLogoutClicked(object? sender, EventArgs e)
    {
        bool ok = await DisplayAlertAsync("Keluar", "Yakin ingin keluar?", "Ya, Keluar", "Batal");
        if (!ok) return;
        await _logService.LogAsync(_currentUser, ActivityLogService.ACTION_LOGOUT, "");
        _cts?.Cancel();
        await Navigation.PopToRootAsync();
    }

    private static double Clamp(double v, double min, double max)
        => Math.Max(min, Math.Min(max, v));
}

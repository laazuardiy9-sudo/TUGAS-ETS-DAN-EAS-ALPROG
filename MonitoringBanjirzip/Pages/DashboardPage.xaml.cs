using MonitoringBanjir.Models;
using MonitoringBanjir.Services;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace MonitoringBanjir.Pages;

public partial class DashboardPage : ContentPage
{
    private readonly User _currentUser;
    private readonly UserService _userService;
    private readonly FaceRecognitionService _faceService;
    private CancellationTokenSource? _cts;
    private readonly Random _rng = new();

    // Data sensor (simulasi — ganti dengan sumber data real kamu)
    private double _waterLevel = 142;  // cm
    private double _flowRate = 3.2;  // m³/s
    private double _rainfall = 8.4;  // mm/h
    private double _temperature = 27.1; // °C

    private const double SIAGA2_WATER = 180;
    private const double SIAGA1_WATER = 250;
    private const double MAX_WATER = 350;

    private readonly List<string> _eventLog = [];
    private readonly HashSet<string> _loggedKeys = [];

    public DashboardPage(User user)
    {
        InitializeComponent();
        _currentUser = user;

        // Resolve services dari DI container
        _userService  = IPlatformApplication.Current!.Services.GetRequiredService<UserService>();
        _faceService  = IPlatformApplication.Current!.Services.GetRequiredService<FaceRecognitionService>();

        SetupDashboard();
    }


    protected override void OnAppearing()
    {
        base.OnAppearing();
        BuildStationList();
        BuildUserTable();
        RebuildEventLog(); // tampilkan state awal
        StartLiveClock();
        StartSensorUpdates();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    // ── Setup info user (pakai nama elemen lama) ─────────────────
    private void SetupDashboard()
    {
        bool isAdmin = _currentUser.Role?.ToLower() == "admin";

        WelcomeLabel.Text = _currentUser.Username;
        TimeLabel.Text = $"  ·  Login: {DateTime.Now:dd MMM, HH:mm}";
        RoleLabel.Text = isAdmin ? "ADMINISTRATOR" : "PETUGAS LAPANGAN";
        RoleLabel.TextColor = isAdmin
            ? MauiColor.FromArgb("#FF6B35")
            : MauiColor.FromArgb("#00D4FF");
        RoleIcon.Text = isAdmin ? "👑" : "🧑‍🚒";

        AdminPanel.IsVisible = isAdmin;
        if (isAdmin)
            UserCountLabel.Text = "5 pengguna";
    }

    // ── Jam realtime ──────────────────────────────────────────────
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
                    DateLabel.Text = now.ToString("ddd, dd MMM yyyy").ToUpper();
                    MemUsageLabel.Text = $"MEM: {GC.GetTotalMemory(false) / 1024 / 1024:F1} MB";
                });
                await Task.Delay(1000, token);
            }
        }, token);
    }

    // ── Update sensor real-time ───────────────────────────────────
    private void StartSensorUpdates()
    {
        var token = _cts!.Token;
        Task.Run(async () =>
        {
            // Update pertama langsung
            await MainThread.InvokeOnMainThreadAsync(UpdateUI);

            while (!token.IsCancellationRequested)
            {
                await Task.Delay(2500, token);

                // Simulasi fluktuasi sensor
                _waterLevel = Clamp(_waterLevel + (_rng.NextDouble() - 0.45) * 6, 10, MAX_WATER);
                _flowRate = Clamp(_flowRate + (_rng.NextDouble() - 0.45) * 0.3, 0, 20);
                _rainfall = Clamp(_rainfall + (_rng.NextDouble() - 0.48) * 1.5, 0, 80);
                _temperature = Clamp(_temperature + (_rng.NextDouble() - 0.5) * 0.4, 15, 40);

                await MainThread.InvokeOnMainThreadAsync(UpdateUI);
            }
        }, token);
    }

    private void UpdateUI()
    {
        // Nilai metrik
        WaterLevelValue.Text = $"{_waterLevel:F0}";
        FlowRateValue.Text = $"{_flowRate:F1}";
        RainfallValue.Text = $"{_rainfall:F1}";
        TempValue.Text = $"{_temperature:F1}";

        // Progress bar (lebar estimasi ~120px per kartu)
        WaterBar.WidthRequest = Math.Clamp(_waterLevel / MAX_WATER, 0, 1) * 120;
        FlowBar.WidthRequest = Math.Clamp(_flowRate / 20.0, 0, 1) * 120;
        RainBar.WidthRequest = Math.Clamp(_rainfall / 80.0, 0, 1) * 120;
        TempBar.WidthRequest = Math.Clamp((_temperature - 15) / 25.0, 0, 1) * 120;

        UpdateStatusLabels();
        UpdateAlertBanner();
        UpdateSiagaBars();
        CheckAndLogEvents();
    }

    private void UpdateStatusLabels()
    {
        // Tinggi air
        if (_waterLevel >= SIAGA1_WATER)
        {
            WaterStatus.Text = "SIAGA 1 — BAHAYA";
            WaterStatus.TextColor = MauiColor.FromArgb("#FF3366");
            WaterLevelValue.TextColor = MauiColor.FromArgb("#FF3366");
        }
        else if (_waterLevel >= SIAGA2_WATER)
        {
            WaterStatus.Text = "SIAGA 2 — WASPADA";
            WaterStatus.TextColor = MauiColor.FromArgb("#FFD600");
            WaterLevelValue.TextColor = MauiColor.FromArgb("#FFD600");
        }
        else
        {
            WaterStatus.Text = "Normal";
            WaterStatus.TextColor = MauiColor.FromArgb("#00FF88");
            WaterLevelValue.TextColor = MauiColor.FromArgb("#00D4FF");
        }

        // Debit
        FlowStatus.Text = _flowRate > 10 ? "Tinggi" : "Normal";
        FlowStatus.TextColor = _flowRate > 10
            ? MauiColor.FromArgb("#FFD600") : MauiColor.FromArgb("#00FF88");

        // Hujan
        RainStatus.Text = _rainfall switch { > 50 => "Lebat", > 20 => "Sedang", _ => "Ringan" };
        RainStatus.TextColor = _rainfall switch
        {
            > 50 => MauiColor.FromArgb("#FF3366"),
            > 20 => MauiColor.FromArgb("#FFD600"),
            _ => MauiColor.FromArgb("#00FF88")
        };

        // Suhu
        TempStatus.Text = _temperature > 35 ? "Panas" : "Normal";
        TempStatus.TextColor = _temperature > 35
            ? MauiColor.FromArgb("#FF6B35") : MauiColor.FromArgb("#00FF88");
    }

    private void UpdateAlertBanner()
    {
        if (_waterLevel >= SIAGA1_WATER)
        {
            AlertBanner.BackgroundColor = MauiColor.FromArgb("#FF336618");
            AlertBanner.Stroke = new SolidColorBrush(MauiColor.FromArgb("#FF3366"));
            AlertIcon.Text = "⚠";
            AlertIcon.TextColor = MauiColor.FromArgb("#FF3366");
            AlertTitle.Text = "⚠ SIAGA 1 — BAHAYA BANJIR";
            AlertTitle.TextColor = MauiColor.FromArgb("#FF3366");
            AlertMessage.Text = $"Tinggi air {_waterLevel:F0} cm — segera evakuasi!";
            CurrentLevelFrame.BackgroundColor = MauiColor.FromArgb("#FF336618");
            CurrentLevelFrame.Stroke = new SolidColorBrush(MauiColor.FromArgb("#FF3366"));
            CurrentLevelIcon.Text = "⚠";
            CurrentLevelIcon.TextColor = MauiColor.FromArgb("#FF3366");
            CurrentLevelLabel.Text = "SIAGA 1 — BAHAYA";
            CurrentLevelLabel.TextColor = MauiColor.FromArgb("#FF3366");
        }
        else if (_waterLevel >= SIAGA2_WATER)
        {
            AlertBanner.BackgroundColor = MauiColor.FromArgb("#FFD60015");
            AlertBanner.Stroke = new SolidColorBrush(MauiColor.FromArgb("#FFD600"));
            AlertIcon.Text = "!";
            AlertIcon.TextColor = MauiColor.FromArgb("#FFD600");
            AlertTitle.Text = "SIAGA 2 — WASPADA";
            AlertTitle.TextColor = MauiColor.FromArgb("#FFD600");
            AlertMessage.Text = $"Tinggi air {_waterLevel:F0} cm mendekati batas kritis.";
            CurrentLevelFrame.BackgroundColor = MauiColor.FromArgb("#FFD60015");
            CurrentLevelFrame.Stroke = new SolidColorBrush(MauiColor.FromArgb("#FFD600"));
            CurrentLevelIcon.Text = "!";
            CurrentLevelIcon.TextColor = MauiColor.FromArgb("#FFD600");
            CurrentLevelLabel.Text = "SIAGA 2 — WASPADA";
            CurrentLevelLabel.TextColor = MauiColor.FromArgb("#FFD600");
        }
        else
        {
            AlertBanner.BackgroundColor = MauiColor.FromArgb("#00FF8812");
            AlertBanner.Stroke = new SolidColorBrush(MauiColor.FromArgb("#00FF8855"));
            AlertIcon.Text = "✓";
            AlertIcon.TextColor = MauiColor.FromArgb("#00FF88");
            AlertTitle.Text = "STATUS NORMAL";
            AlertTitle.TextColor = MauiColor.FromArgb("#00FF88");
            AlertMessage.Text = "Semua sensor dalam kondisi normal. Tidak ada peringatan.";
            CurrentLevelFrame.BackgroundColor = MauiColor.FromArgb("#00FF8815");
            CurrentLevelFrame.Stroke = new SolidColorBrush(MauiColor.FromArgb("#00FF8850"));
            CurrentLevelIcon.Text = "✓";
            CurrentLevelIcon.TextColor = MauiColor.FromArgb("#00FF88");
            CurrentLevelLabel.Text = "NORMAL — AMAN";
            CurrentLevelLabel.TextColor = MauiColor.FromArgb("#00FF88");
        }
        AlertTime.Text = DateTime.Now.ToString("HH:mm");
    }

    private void UpdateSiagaBars()
    {
        const double barW = 200.0;
        double s1 = Math.Clamp((_waterLevel - SIAGA1_WATER) / (MAX_WATER - SIAGA1_WATER), 0, 1);
        double s2 = Math.Clamp((_waterLevel - SIAGA2_WATER) / (SIAGA1_WATER - SIAGA2_WATER), 0, 1);
        double nm = Math.Clamp(_waterLevel / SIAGA2_WATER, 0, 1);

        Siaga1Bar.WidthRequest = s1 * barW;
        Siaga2Bar.WidthRequest = s2 * barW;
        NormalBar.WidthRequest = nm * barW;
        Siaga1Pct.Text = $"{(int)(s1 * 100)}%";
        Siaga2Pct.Text = $"{(int)(s2 * 100)}%";
        NormalPct.Text = $"{(int)(nm * 100)}%";
    }

    // ── Pos Pantau ────────────────────────────────────────────────
    private void BuildStationList()
    {
        var stations = new[]
        {
            ("Pos Hulu Sungai",    "Online",  "#00FF88"),
            ("Pos Tengah Kota",   "Online",  "#00FF88"),
            ("Pos Hilir Selatan", "Online",  "#00FF88"),
            ("Pos Jembatan Baru", "Waspada", "#FFD600"),
            ("Pos Bendungan A",   "Offline", "#FF3366"),
        };

        StationList.Children.Clear();
        foreach (var (name, status, color) in stations)
        {
            var row = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition { Width = GridLength.Star },
                    new ColumnDefinition { Width = GridLength.Auto }
                ]
            };
            var left = new HorizontalStackLayout { Spacing = 8 };
            left.Children.Add(new BoxView
            {
                Color = MauiColor.FromArgb(color),
                WidthRequest = 7,
                HeightRequest = 7,
                CornerRadius = 3.5,
                VerticalOptions = LayoutOptions.Center
            });
            left.Children.Add(new Label
            {
                Text = name,
                FontSize = 12,
                TextColor = MauiColor.FromArgb("#E8F4FD"),
                VerticalOptions = LayoutOptions.Center
            });
            row.Add(left, 0, 0);
            row.Add(new Label
            {
                Text = status,
                FontSize = 10,
                FontAttributes = FontAttributes.Bold,
                TextColor = MauiColor.FromArgb(color),
                VerticalOptions = LayoutOptions.Center
            }, 1, 0);
            StationList.Children.Add(row);
        }
    }

    // ── Event Log ─────────────────────────────────────────────────
    private void CheckAndLogEvents()
    {
        if (_waterLevel > SIAGA1_WATER)
            TryAddLog($"⚠ DARURAT: Air {_waterLevel:F0}cm — Siaga 1!", warn: true);
        else if (_waterLevel > SIAGA2_WATER)
            TryAddLog($"Air {_waterLevel:F0}cm melebihi batas Siaga 2", warn: true);
    }

    private void TryAddLog(string msg, bool warn)
    {
        string key = msg[..Math.Min(msg.Length, 25)];
        if (!_loggedKeys.Add(key)) return;
        _eventLog.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {msg}");
        if (_eventLog.Count > 10) _eventLog.RemoveAt(_eventLog.Count - 1);
        RebuildEventLog();
    }

    private void RebuildEventLog()
    {
        EventLogList.Children.Clear();
        if (_eventLog.Count == 0)
        {
            EventLogList.Children.Add(new Label
            {
                Text = "Belum ada kejadian tercatat.",
                FontSize = 11,
                TextColor = MauiColor.FromArgb("#3D5A73")
            });
            LogCountLabel.Text = "0 event";
            return;
        }
        foreach (var entry in _eventLog)
        {
            bool isWarn = entry.Contains("DARURAT") || entry.Contains("Siaga");
            EventLogList.Children.Add(new Label
            {
                Text = entry,
                FontSize = 11,
                TextColor = isWarn
                    ? MauiColor.FromArgb("#FFD600") : MauiColor.FromArgb("#7B9BB5"),
                LineBreakMode = LineBreakMode.TailTruncation
            });
        }
        LogCountLabel.Text = $"{_eventLog.Count} event";
    }

    // ── Tabel pengguna (admin) ────────────────────────────────────
    private void BuildUserTable()
    {
        if (_currentUser.Role?.ToLower() != "admin") return;

        // Ganti dengan query _userService.GetAllUsers() kamu
        var users = new[]
        {
            ("admin",  "Admin", true),
            ("budi",   "User",  true),
            ("siti",   "User",  true),
            ("rahman", "User",  false),
        };

        UserTable.Children.Clear();
        foreach (var (uname, role, hasFace) in users)
        {
            var row = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition { Width = GridLength.Star },
                    new ColumnDefinition { Width = new GridLength(80) },
                    new ColumnDefinition { Width = new GridLength(70) }
                ],
                BackgroundColor = MauiColor.FromArgb("#0D1E35"),
                Padding = new Thickness(10, 7)
            };
            row.Add(new Label
            {
                Text = uname,
                FontSize = 12,
                TextColor = MauiColor.FromArgb("#E8F4FD"),
                VerticalOptions = LayoutOptions.Center
            }, 0, 0);
            row.Add(new Label
            {
                Text = role,
                FontSize = 10,
                FontAttributes = FontAttributes.Bold,
                TextColor = role == "Admin"
                    ? MauiColor.FromArgb("#FF6B35") : MauiColor.FromArgb("#00D4FF"),
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }, 1, 0);
            row.Add(new Label
            {
                Text = hasFace ? "✓ Aktif" : "✗ Belum",
                FontSize = 10,
                FontAttributes = FontAttributes.Bold,
                TextColor = hasFace
                    ? MauiColor.FromArgb("#00FF88") : MauiColor.FromArgb("#FF3366"),
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }, 2, 0);
            UserTable.Children.Add(row);
        }
    }

    // ── Admin button handlers ─────────────────────────────────────
    private async void OnUserManagementClicked(object? sender, EventArgs e)
        => await Navigation.PushAsync(new UserManagementPage(_userService));

    private async void OnConfigThresholdClicked(object? sender, EventArgs e)
        => await DisplayAlert("Konfigurasi Threshold",
               $"Siaga 1 : {SIAGA1_WATER} cm\nSiaga 2 : {SIAGA2_WATER} cm\nMaksimum: {MAX_WATER} cm", "OK");

    // ── Reset Data (dari kode lama, dipertahankan) ────────────────
    private async void OnResetDataClicked(object? sender, EventArgs e)
    {
        string action = await DisplayActionSheetAsync(
            "Reset Data", "Batal", null,
            "Hapus akun saya sendiri",
            "Hapus SEMUA akun (factory reset)");

        if (action == "Hapus akun saya sendiri")
        {
            bool confirm = await DisplayAlertAsync("Konfirmasi",
                $"Hapus akun '{_currentUser.Username}' beserta data wajahnya?", "Ya, Hapus", "Batal");
            if (!confirm) return;
            await Task.Run(() =>
            {
                _faceService.DeleteFaceData(_currentUser.Username);
                _userService.DeleteUser(_currentUser.Username);
            });
            await DisplayAlertAsync("Selesai", "Akun berhasil dihapus.", "OK");
            await Navigation.PopToRootAsync();
        }
        else if (action == "Hapus SEMUA akun (factory reset)")
        {
            bool confirm = await DisplayAlertAsync("⚠ Factory Reset",
                "Ini akan menghapus SEMUA akun dan data wajah!\nTidak dapat dibatalkan!",
                "Ya, Reset Semua", "Batal");
            if (!confirm) return;
            bool sure = await DisplayAlertAsync("Konfirmasi Akhir",
                "Yakin ingin menghapus semua data?", "Hapus Sekarang", "Batal");
            if (!sure) return;
            await Task.Run(() =>
            {
                var all = _userService.GetAllUsers();
                foreach (var u in all) _faceService.DeleteFaceData(u.Username);
                _userService.ClearAllUsers();
            });
            await DisplayAlertAsync("Selesai", "Semua data berhasil dihapus.", "OK");
            await Navigation.PopToRootAsync();
        }
    }

    // ── Logout ────────────────────────────────────────────────────
    private async void OnLogoutClicked(object? sender, EventArgs e)
    {
        bool ok = await DisplayAlertAsync("Keluar dari Sistem",
            "Yakin ingin keluar?", "Ya, Keluar", "Batal");
        if (ok)
        {
            _cts?.Cancel();
            await Navigation.PopToRootAsync();
        }
    }

    private static double Clamp(double v, double min, double max)
        => Math.Max(min, Math.Min(max, v));
}
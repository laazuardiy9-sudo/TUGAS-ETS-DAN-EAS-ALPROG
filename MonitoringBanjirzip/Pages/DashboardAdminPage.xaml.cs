using MonitoringBanjir.Models;
using MonitoringBanjir.Services;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace MonitoringBanjir.Pages;

public partial class DashboardAdminPage : ContentPage
{
    private readonly User _currentUser;
    private readonly UserService _userService;
    private readonly ActivityLogService _logService;
    private CancellationTokenSource? _cts;

    public DashboardAdminPage(User user)
    {
        InitializeComponent();
        _currentUser = user;
        _userService = IPlatformApplication.Current!.Services.GetRequiredService<UserService>();
        _logService  = IPlatformApplication.Current!.Services.GetRequiredService<ActivityLogService>();

        WelcomeLabel.Text = $"Halo, {user.Username}";
        TimeLabel.Text    = $"  ·  {DateTime.Now:dd MMM, HH:mm}";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        StartLiveClock();
        await RefreshAllDataAsync();
        _ = _logService.LogAsync(_currentUser, ActivityLogService.ACTION_VIEW_DATA,
            "Membuka Dashboard Administrator");
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    // ── Jam real-time ─────────────────────────────────────────────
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

    // ── Refresh semua data ────────────────────────────────────────
    private async Task RefreshAllDataAsync()
    {
        try
        {
            await LoadUserStatsAsync();
            await LoadUserListAsync();
            await LoadActivityLogsAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DASHBOARD REFRESH ERROR]: {ex.Message}");
        }
    }

    // ── Statistik user ────────────────────────────────────────────
    private async Task LoadUserStatsAsync()
    {
        var (total, umum, petugas, admin, aktif) = _userService.GetUserStats();
        var (logTotal, todayLogins, todayInputs) = await _logService.GetStatsAsync();

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            TotalUsersLabel.Text  = $"{total}";
            UmumCountLabel.Text   = $"{umum}";
            PetugasCountLabel.Text= $"{petugas}";
            TodayLogsLabel.Text   = $"{todayLogins + todayInputs}";
        });
    }

    // ── Daftar semua user ─────────────────────────────────────────
    private async Task LoadUserListAsync()
    {
        var users = await _userService.GetAllUsersAsync();
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            UserListContainer.Children.Clear();
            foreach (var u in users)
            {
                var row = new Grid
                {
                    ColumnDefinitions =
                    [
                        new ColumnDefinition { Width = GridLength.Star },
                        new ColumnDefinition { Width = new GridLength(80) },
                        new ColumnDefinition { Width = new GridLength(60) },
                        new ColumnDefinition { Width = new GridLength(45) },
                        new ColumnDefinition { Width = new GridLength(45) }
                    ],
                    BackgroundColor = MauiColor.FromArgb("#0D1E35"),
                    Padding = new Thickness(10, 8)
                };

                row.Add(new VerticalStackLayout
                {
                    Spacing = 1,
                    Children =
                    {
                        new Label { Text = u.Username, FontSize = 12,
                            TextColor = MauiColor.FromArgb("#E8F4FD"), FontAttributes = FontAttributes.Bold },
                        new Label { Text = u.FullName, FontSize = 10,
                            TextColor = MauiColor.FromArgb("#7B9BB5") }
                    }
                }, 0, 0);

                row.Add(new Label
                {
                    Text = $"{u.RoleIcon} {u.Role}",
                    FontSize = 10, FontAttributes = FontAttributes.Bold,
                    TextColor = MauiColor.FromArgb(u.RoleColorHex),
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions   = LayoutOptions.Center
                }, 1, 0);

                row.Add(new Label
                {
                    Text = u.IsActive ? "● Aktif" : "○ Off",
                    FontSize = 10,
                    TextColor = MauiColor.FromArgb(u.IsActive ? "#00FF88" : "#FF3366"),
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions   = LayoutOptions.Center
                }, 2, 0);

                // Tombol toggle aktif/nonaktif (tidak bisa nonaktifkan diri sendiri)
                if (u.Id != _currentUser.Id)
                {
                    var toggleBtn = new Button
                    {
                        Text            = u.IsActive ? "OFF" : "ON",
                        FontSize        = 10,
                        TextColor       = MauiColor.FromArgb(u.IsActive ? "#FF3366" : "#00FF88"),
                        BackgroundColor = MauiColor.FromArgb(u.IsActive ? "#FF336618" : "#00FF8818"),
                        BorderColor     = MauiColor.FromArgb(u.IsActive ? "#FF336650" : "#00FF8850"),
                        BorderWidth     = 1, CornerRadius = 6,
                        HeightRequest   = 28, Padding = new Thickness(0),
                        CommandParameter = u.Id
                    };
                    toggleBtn.Clicked += OnToggleUserClicked;
                    row.Add(toggleBtn, 3, 0);
                }

                // Tombol Delete (hanya untuk akun masyarakat umum / "umum" demi keamanan)
                if (u.Id != _currentUser.Id && u.Role == "umum")
                {
                    var deleteBtn = new Button
                    {
                        Text            = "🗑️",
                        FontSize        = 11,
                        TextColor       = MauiColor.FromArgb("#FF3366"),
                        BackgroundColor = MauiColor.FromArgb("#FF336618"),
                        BorderColor     = MauiColor.FromArgb("#FF336650"),
                        BorderWidth     = 1, CornerRadius = 6,
                        HeightRequest   = 28, Padding = new Thickness(0),
                        CommandParameter = u.Id
                    };
                    deleteBtn.Clicked += OnDeleteUserClicked;
                    row.Add(deleteBtn, 4, 0);
                }

                UserListContainer.Children.Add(row);
            }
        });
    }

    // ── Activity Log ──────────────────────────────────────────────
    private async Task LoadActivityLogsAsync()
    {
        var logs = await _logService.GetAllLogsAsync(50);
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            ActivityLogContainer.Children.Clear();
            LogCountLabel.Text = $"{logs.Count} entri";

            foreach (var log in logs)
            {
                var row = new Grid
                {
                    ColumnDefinitions =
                    [
                        new ColumnDefinition { Width = new GridLength(30) },
                        new ColumnDefinition { Width = new GridLength(80) },
                        new ColumnDefinition { Width = GridLength.Star },
                        new ColumnDefinition { Width = new GridLength(50) }
                    ],
                    ColumnSpacing = 8,
                    BackgroundColor = MauiColor.FromArgb("#0D1E35"),
                    Padding = new Thickness(8, 7)
                };

                row.Add(new Label
                {
                    Text = log.ActionIcon, FontSize = 14,
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions   = LayoutOptions.Center
                }, 0, 0);

                row.Add(new VerticalStackLayout
                {
                    Spacing = 1, VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new Label { Text = log.Username, FontSize = 11,
                            TextColor = MauiColor.FromArgb("#E8F4FD"), FontAttributes = FontAttributes.Bold },
                        new Label { Text = log.Role, FontSize = 9,
                            TextColor = MauiColor.FromArgb("#7B9BB5") }
                    }
                }, 1, 0);

                row.Add(new VerticalStackLayout
                {
                    Spacing = 1, VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new Label
                        {
                            Text = log.Action, FontSize = 10, FontAttributes = FontAttributes.Bold,
                            TextColor = MauiColor.FromArgb(log.ActionColorHex)
                        },
                        new Label
                        {
                            Text = log.Detail, FontSize = 10,
                            TextColor = MauiColor.FromArgb("#7B9BB5"),
                            LineBreakMode = LineBreakMode.TailTruncation,
                            MaxLines = 1
                        }
                    }
                }, 2, 0);

                row.Add(new Label
                {
                    Text = log.FormattedTime, FontSize = 10,
                    TextColor = MauiColor.FromArgb("#3D5A73"),
                    HorizontalOptions = LayoutOptions.End,
                    VerticalOptions   = LayoutOptions.Center
                }, 3, 0);

                ActivityLogContainer.Children.Add(row);
            }
        });
    }

    // ── Event handlers ────────────────────────────────────────────
    private async void OnCreateUserClicked(object? sender, EventArgs e)
    {
        var username = NewUsernameEntry.Text?.Trim() ?? "";
        var password = NewPasswordEntry.Text?.Trim() ?? "";
        var fullName = NewFullNameEntry.Text?.Trim() ?? "";
        var role     = RolePicker.SelectedItem?.ToString() ?? "";

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        { await DisplayAlertAsync("Validasi", "Username dan password wajib diisi.", "OK"); return; }
        if (username.Length < 3 || password.Length < 6)
        { await DisplayAlertAsync("Validasi", "Username min 3 char, password min 6 char.", "OK"); return; }
        if (string.IsNullOrEmpty(role))
        { await DisplayAlertAsync("Validasi", "Pilih role terlebih dahulu.", "OK"); return; }

        var newUser = new User
        {
            Username  = username,
            Password  = password,
            FullName  = fullName,
            Role      = role,
            IsActive  = true,
            CreatedAt = DateTime.Now
        };

        bool ok = await _userService.CreateUserByAdminAsync(newUser);
        if (!ok)
        { CreateStatusLabel.Text = "✗ Username sudah dipakai";
          CreateStatusLabel.TextColor = MauiColor.FromArgb("#FF3366"); return; }

        await _logService.LogAsync(_currentUser, ActivityLogService.ACTION_MANAGE_USER,
            $"Membuat akun baru: {username} ({role})");

        NewUsernameEntry.Text = NewPasswordEntry.Text = NewFullNameEntry.Text = "";
        RolePicker.SelectedItem = null;
        CreateStatusLabel.Text = $"✓ Akun '{username}' dibuat";
        CreateStatusLabel.TextColor = MauiColor.FromArgb("#00FF88");

        await LoadUserStatsAsync();
        await LoadUserListAsync();
    }

    private async void OnToggleUserClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.CommandParameter is not int userId) return;

        var users = _userService.GetAllUsers();
        var target = users.FirstOrDefault(u => u.Id == userId);
        if (target == null) return;

        bool newState = !target.IsActive;
        await _userService.SetUserActiveAsync(userId, newState);
        await _logService.LogAsync(_currentUser, ActivityLogService.ACTION_MANAGE_USER,
            $"{(newState ? "Aktifkan" : "Nonaktifkan")} akun: {target.Username}");

        await LoadUserListAsync();
        await LoadUserStatsAsync();
    }

    private async void OnRefreshClicked(object? sender, EventArgs e)
        => await RefreshAllDataAsync();

    private async void OnSimulasiAIClicked(object sender, EventArgs e)
    {
        var fuzzy = Handler.MauiContext.Services.GetService<FuzzyLogicEngine>();
        var nn = Handler.MauiContext.Services.GetService<NeuralNetworkEngine>();
        var kmeans = Handler.MauiContext.Services.GetService<KMeansEngine>();
        
        await Navigation.PushAsync(new SimulasiAIPage(fuzzy, nn, kmeans));
    }

    private async void OnExportExcelClicked(object sender, EventArgs e)
    {
        try
        {
            var exportSvc = Handler.MauiContext.Services.GetService<ExportService>();
            string filePath = await exportSvc.ExportDatabaseToExcelAsync();

            await _logService.LogAsync(_currentUser, ActivityLogService.ACTION_EXPORT, "Mengekspor database ke Excel");
            await DisplayAlert("Export Berhasil", $"Data berhasil diekspor ke Excel untuk keperluan SPSS.\n\nLokasi file:\n{filePath}", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Export Gagal", $"Terjadi kesalahan saat mengekspor: {ex.Message}", "OK");
        }
    }

    private async void OnLogoutClicked(object? sender, EventArgs e)
    {
        bool ok = await DisplayAlertAsync("Keluar", "Yakin ingin keluar dari panel admin?", "Ya", "Batal");
        if (!ok) return;
        await _logService.LogAsync(_currentUser, ActivityLogService.ACTION_LOGOUT, "");
        _cts?.Cancel();
        await Navigation.PopToRootAsync();
    }

    private async void OnDeleteUserClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.CommandParameter is not int userId) return;

        var users = await _userService.GetAllUsersAsync();
        var target = users.FirstOrDefault(u => u.Id == userId);
        if (target == null) return;

        bool confirm = await DisplayAlertAsync("Konfirmasi Hapus Akun", 
            $"Apakah Anda yakin ingin menghapus akun masyarakat '{target.Username}' ({target.FullName}) beserta seluruh data wajah dan log aktivitasnya secara permanen?", 
            "Hapus Permanen", "Batal");
            
        if (!confirm) return;

        bool success = await _userService.DeleteUserAndAllDataAsync(userId);
        if (success)
        {
            await _logService.LogAsync(_currentUser, ActivityLogService.ACTION_MANAGE_USER,
                $"Menghapus akun '{target.Username}' secara permanen");
            
            // Hapus juga cache data wajah lokal di perangkat jika ada
            var faceRec = Handler.MauiContext.Services.GetService<FaceRecognitionService>();
            faceRec?.DeleteFaceData(target.Username);

            await DisplayAlert("Berhasil", $"Akun '{target.Username}' telah berhasil dihapus dari cloud dan cache lokal.", "OK");
            await RefreshAllDataAsync();
        }
        else
        {
            await DisplayAlert("Gagal", "Terjadi kesalahan saat mencoba menghapus akun.", "OK");
        }
    }
}

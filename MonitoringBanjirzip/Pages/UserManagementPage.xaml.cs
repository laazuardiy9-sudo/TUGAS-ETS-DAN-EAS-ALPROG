using MonitoringBanjir.Services;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace MonitoringBanjir.Pages;

public class UserViewModel
{
    public string Username { get; set; } = "";
    public string RoleIcon { get; set; } = "👤";
    public string RoleLabel { get; set; } = "";
    public string FaceStatus { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public string StatusColor { get; set; } = "#00FF88";
}

public partial class UserManagementPage : ContentPage
{
    private readonly UserService _userService;
    private readonly FaceRecognitionService _faceService;

    public UserManagementPage(UserService userService)
    {
        InitializeComponent();
        _userService = userService;
        _faceService = IPlatformApplication.Current!.Services.GetRequiredService<FaceRecognitionService>();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _faceService.InitializeAsync();
        RefreshList();
    }

    private void RefreshList()
    {
        var users = _userService.GetAllUsers();
        UserList.ItemsSource = users.Select(u => new UserViewModel
        {
            Username  = u.Username,
            RoleIcon  = u.RoleIcon,
            RoleLabel = u.RoleDisplayName,
            IsActive  = u.IsActive,
            StatusColor = u.IsActive ? "#00FF88" : "#FF3366",
            FaceStatus = _faceService.IsUserRegistered(u.Username)
                ? "✅ Wajah terdaftar"
                : "⚠️ Belum terdaftar"
        }).ToList();
    }

    private async void OnDeleteUserClicked(object? sender, EventArgs e)
    {
        if (sender is not Button btn) return;
        var username = btn.CommandParameter?.ToString() ?? "";
        if (string.IsNullOrEmpty(username)) return;

        bool ok = await DisplayAlertAsync("Hapus User",
            $"Hapus '{username}' beserta data wajahnya?", "Ya", "Batal");
        if (!ok) return;

        _userService.DeleteUser(username);
        _faceService.DeleteFaceData(username);   // ← DeleteFaceData (bukan DeleteUserFaceData)
        RefreshList();
    }

    private async void OnClearAllClicked(object? sender, EventArgs e)
    {
        bool ok = await DisplayAlertAsync("⚠️ Hapus Semua",
            "Hapus SEMUA user dan data wajah?\nTidak bisa dibatalkan!",
            "Ya, Hapus Semua", "Batal");
        if (!ok) return;

        _userService.ClearAllUsers();

        RefreshList();

        await DisplayAlertAsync("Selesai", "Semua data telah dihapus.", "OK");
    }
}
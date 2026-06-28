using MonitoringBanjir.Models;
using MonitoringBanjir.Services;

namespace MonitoringBanjir.Pages;

public partial class LoginPage : ContentPage
{
    private readonly UserService _userService;
    private readonly ActivityLogService _logService;
    private readonly FaceRecognitionService _faceService;
    private readonly GeminiChatService _geminiService;

    public LoginPage(UserService userService, ActivityLogService logService, FaceRecognitionService faceService, GeminiChatService geminiService)
    {
        InitializeComponent();
        _userService  = userService;
        _logService   = logService;
        _faceService  = faceService;
        _geminiService = geminiService;
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        HideError();
        var username = UsernameEntry.Text?.Trim() ?? "";
        var password = PasswordEntry.Text?.Trim() ?? "";

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        { ShowError("Username dan password wajib diisi."); return; }

        // Cek dan tunggu jika inisialisasi database cloud belum selesai
        if (!DbInitializer.IsInitialized)
        {
            ShowError("Menghubungkan ke database cloud, mohon tunggu sebentar...");
            bool isSuccess = await DbInitializer.InitializationTask;
            HideError();
            if (!isSuccess)
            {
                ShowError($"Gagal terhubung ke database cloud. Detail: {DbInitializer.ErrorMessage}");
                return;
            }
        }

        var user = _userService.FindUser(username, password);
        if (user == null)
        {
            ShowError("Username atau password tidak sesuai, atau akun tidak aktif.");
            await ShakeAsync(UsernameEntry);
            return;
        }

        // Update last login
        _userService.UpdateLastLogin(username);

        // Fitur Bypass Admin: Admin login tanpa Face Recognition
        if (user.Role == "admin")
        {
            await _logService.LogAsync(user, ActivityLogService.ACTION_LOGIN, "Login admin berhasil via Bypass Password");
            await Navigation.PushAsync(new DashboardAdminPage(user));
            return;
        }

        var isRegistered = await _faceService.SyncAndCheckUserRegisteredAsync(user.Username);

        if (isRegistered)
            await Navigation.PushAsync(new VerificationPage(user, _faceService, _userService, _logService, _geminiService));
        else
            await Navigation.PushAsync(new FaceRegistrationPage(user, _faceService, _geminiService, _userService));
    }

    private async void OnRegisterClicked(object? sender, EventArgs e)
    {
        HideError();
        if (!DbInitializer.IsInitialized)
        {
            ShowError("Menghubungkan ke database cloud, mohon tunggu sebentar...");
            bool isSuccess = await DbInitializer.InitializationTask;
            HideError();
            if (!isSuccess)
            {
                ShowError($"Gagal terhubung ke database cloud. Detail: {DbInitializer.ErrorMessage}");
                return;
            }
        }
        await Navigation.PushAsync(new RegisterPage(_userService, _faceService, _geminiService));
    }

    private void ShowError(string msg)
    {
        ErrorLabel.Text = msg;
        ErrorBorder.IsVisible = true;
    }
    private void HideError() => ErrorBorder.IsVisible = false;

    private static async Task ShakeAsync(View v)
    {
        for (int i = 0; i < 3; i++)
        {
            await v.TranslateToAsync(-8, 0, 50);
            await v.TranslateToAsync(8, 0, 50);
        }
        await v.TranslateToAsync(0, 0, 50);
    }
}
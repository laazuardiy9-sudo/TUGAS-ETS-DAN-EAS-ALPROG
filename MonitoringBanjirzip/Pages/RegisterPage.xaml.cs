using MonitoringBanjir.Data;
using MonitoringBanjir.Models;
using MonitoringBanjir.Services;

namespace MonitoringBanjir.Pages;

public partial class RegisterPage : ContentPage
{
    private readonly UserService _userService;
    private readonly FaceRecognitionService _faceService;
    private readonly GeminiChatService _geminiService;

    public RegisterPage(UserService userService, FaceRecognitionService faceService, GeminiChatService geminiService)
    {
        InitializeComponent();
        _userService = userService;
        _faceService = faceService;
        _geminiService = geminiService;
    }

    private async void OnRegisterClicked(object? sender, EventArgs e)
    {
        HideError();
        var fullName = FullNameEntry.Text?.Trim() ?? "";
        var username = UsernameEntry.Text?.Trim() ?? "";
        var email    = EmailEntry.Text?.Trim() ?? "";
        var password = PasswordEntry.Text?.Trim() ?? "";
        var confirm  = ConfirmPasswordEntry.Text?.Trim() ?? "";

        // Validasi
        if (string.IsNullOrEmpty(fullName))
        { ShowError("Nama lengkap wajib diisi."); return; }
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        { ShowError("Username dan password tidak boleh kosong."); return; }
        if (username.Length < 3) { ShowError("Username minimal 3 karakter."); return; }
        if (password.Length < 6) { ShowError("Password minimal 6 karakter."); return; }
        if (password != confirm) { ShowError("Konfirmasi password tidak cocok."); return; }
        if (_userService.UsernameExists(username))
        { ShowError("Username sudah digunakan."); return; }

        // Buat user baru — role selalu "umum" untuk register publik
        var newUser = new User
        {
            FullName  = fullName,
            Username  = username,
            Email     = email,
            Password  = password,
            Role      = "umum",   // ← Publik hanya bisa jadi UMUM
            IsActive  = true,
            CreatedAt = DateTime.Now
        };

        bool ok = _userService.RegisterUser(newUser);
        if (!ok) { ShowError("Gagal menyimpan akun. Coba lagi."); return; }

        await DisplayAlertAsync("Akun Dibuat",
            $"Akun '{username}' berhasil dibuat sebagai Masyarakat Umum.\n" +
            "Lanjutkan dengan merekam wajah Anda untuk keamanan.",
            "Lanjutkan");

        // Ambil user yang baru saja dibuat (untuk mendapat Id dari DB)
        var savedUser = _userService.FindUser(username, password) ?? newUser;

        await Navigation.PushAsync(new FaceRegistrationPage(savedUser, _faceService, _geminiService, _userService));
    }

    private void ShowError(string msg)
    {
        ErrorLabel.Text = msg;
        ErrorBorder.IsVisible = true;
    }
    private void HideError() => ErrorBorder.IsVisible = false;

    private async void OnBackToLoginClicked(object? sender, EventArgs e)
        => await Navigation.PopAsync();
}
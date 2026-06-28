using Emgu.CV;
using Emgu.CV.CvEnum;
using MonitoringBanjir.Models;
using MonitoringBanjir.Services;
using System.Drawing;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace MonitoringBanjir.Pages;

public partial class FaceRegistrationPage : ContentPage
{
    private readonly FaceRecognitionService _faceService;
    private readonly User _currentUser;
    private readonly List<Mat> _faceSamples = new();
    private CancellationTokenSource? _cts;
    private bool _isCapturing;
    private const int REQUIRED_SAMPLES = 30;
    private DateTime _lastUiUpdate = DateTime.MinValue;
    private readonly GeminiChatService _geminiService;
    private readonly UserService _userService;

    public FaceRegistrationPage(User user, FaceRecognitionService faceService, GeminiChatService geminiService, UserService userService)
    {
        InitializeComponent();
        _currentUser = user;
        _faceService = faceService;
        _geminiService = geminiService;
        _userService = userService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        SetStatus("Menginisialisasi kamera...", "#FFAA00");
        StartButton.IsEnabled = false;
        SaveButton.IsEnabled = false;

        try { await _faceService.InitializeAsync(); }
        catch (Exception ex)
        { SetStatus($"Inisialisasi gagal: {ex.Message}", "#EF4444"); return; }

        SetStatus("Membuka kamera...", "#FFAA00");
        bool ok = await Task.Run(() => _faceService.OpenCamera());

        if (ok)
        {
            SetStatus("Kamera siap. Klik Mulai Rekam.", "#22C55E");
            StartButton.IsEnabled = true;
            StartCameraLoop();
        }
        else
            SetStatus("Kamera tidak ditemukan. Pastikan webcam terhubung.", "#EF4444");
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _cts?.Cancel(); _cts?.Dispose(); _cts = null;
        _faceService.CloseCamera();
        foreach (var m in _faceSamples) m.Dispose();
        _faceSamples.Clear();
    }

    private void StartCameraLoop()
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                byte[]? bytes = null;
                Rectangle[] faces = [];
                double brightness = 0;

                try { (bytes, faces, brightness) = _faceService.CaptureFrame(); }
                catch { await Task.Delay(100, token); continue; }

                if (bytes == null) { await Task.Delay(50, token); continue; }

                bool faceOk = faces.Length > 0;
                var (brightLabel, brightColor, brightOk) =
                    _faceService.GetBrightnessInfo(brightness);

                // Ambil sampel hanya jika cahaya cukup baik
                if (_isCapturing && faceOk && brightOk
                    && _faceSamples.Count < REQUIRED_SAMPLES)
                {
                    var mat = _faceService.CaptureFaceForRegistration();
                    if (mat is not null) _faceSamples.Add(mat);
                    await Task.Delay(150, token);
                }

                if ((DateTime.UtcNow - _lastUiUpdate).TotalMilliseconds < 100)
                { await Task.Delay(20, token); continue; }
                _lastUiUpdate = DateTime.UtcNow;

                var fb = bytes;
                int cnt = _faceSamples.Count;
                bool cap = _isCapturing;

                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    CameraFeed.Source = ImageSource.FromStream(
                        () => new MemoryStream(fb));

                    // Update indikator kecerahan
                    BrightnessLabel.Text = brightLabel;
                    BrightnessLabel.TextColor = MauiColor.FromArgb(brightColor);

                    SampleProgress.Progress = (double)cnt / REQUIRED_SAMPLES;
                    SampleCountLabel.Text = $"Sampel: {cnt} / {REQUIRED_SAMPLES}";

                    if (cap)
                    {
                        if (!brightOk)
                            SetStatus($"⚠ Perbaiki cahaya dulu: {brightLabel}", "#F59E0B");
                        else
                            SetStatus(faceOk
                                ? $"📸 Merekam sampel... ({cnt}/{REQUIRED_SAMPLES})"
                                : "Arahkan wajah ke kamera",
                                faceOk ? "#22C55E" : "#F59E0B");
                    }

                    if (cap && cnt >= REQUIRED_SAMPLES)
                    {
                        _isCapturing = false;
                        StartButton.IsEnabled = false;
                        SaveButton.IsEnabled = true;
                        SetStatus("✅ Perekaman selesai. Klik Simpan.", "#22C55E");
                    }
                });

                await Task.Delay(30, token);
            }
        }, token);
    }

    private void OnStartClicked(object? sender, EventArgs e)
    {
        _faceSamples.Clear();
        _isCapturing = true;
        StartButton.IsEnabled = false;
        SetStatus("Memulai perekaman sampel wajah...", "#F59E0B");
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        SaveButton.IsEnabled = false;
        SetStatus("⏳ Melatih model AI... harap tunggu", "#F59E0B");

        // Ambil sampel gambar pertama untuk NLP description sebelum diposisikan ke OpenCV
        byte[]? faceJpgBytes = null;
        if (_faceSamples.Count > 0)
        {
            try
            {
                using var buf = new Emgu.CV.Util.VectorOfByte();
                CvInvoke.Imencode(".jpg", _faceSamples[0], buf,
                    new KeyValuePair<ImwriteFlags, int>(ImwriteFlags.JpegQuality, 80));
                faceJpgBytes = buf.ToArray();
            }
            catch { }
        }

        try
        {
            var s = _faceSamples.ToList();
            await Task.Run(() => _faceService.RegisterFace(_currentUser.Username, s));
            SetStatus("✅ Model dilatih. Membuat deskripsi wajah via Gemini NLP...", "#3B82F6");
        }
        catch (Exception ex)
        {
            SetStatus($"Gagal: {ex.Message}", "#EF4444");
            SaveButton.IsEnabled = true;
            return;
        }

        if (faceJpgBytes != null)
        {
            try
            {
                var nlpDesc = await _geminiService.GenerateFaceDescriptionAsync(faceJpgBytes);
                _currentUser.FaceNlpDescription = nlpDesc;
                await _userService.UpdateFaceNlpDescriptionAsync(_currentUser.Username, nlpDesc);
                
                SetStatus("✅ Deskripsi NLP disimpan.", "#22C55E");
                await DisplayAlertAsync("NLP Face Profile", 
                    $"Deskripsi wajah Anda berhasil disimpan:\n\n\"{nlpDesc}\"\n\nIni akan membantu pengenalan wajah jika latar belakang berubah.", 
                    "OK");
            }
            catch (Exception ex)
            {
                SetStatus($"Gagal membuat deskripsi NLP: {ex.Message}", "#F59E0B");
                await Task.Delay(1500);
            }
        }

        await Task.Delay(1000);
        _cts?.Cancel();

        // Routing ke dashboard sesuai role
        Page nextPage = _currentUser.Role switch
        {
            "admin"   => new DashboardAdminPage(_currentUser),
            "petugas" => new DashboardPetugasPage(_currentUser),
            _         => new DashboardUmumPage(_currentUser)
        };
        await Navigation.PushAsync(nextPage);
    }
    private void SetStatus(string text, string hex)
    {
        StatusLabel.Text = text;
        StatusLabel.TextColor = MauiColor.FromArgb(hex);
    }
}
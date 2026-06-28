using Emgu.CV;
using MonitoringBanjir.Models;
using MonitoringBanjir.Services;
using System.Drawing;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace MonitoringBanjir.Pages;

public partial class VerificationPage : ContentPage
{
    private readonly User _currentUser;
    private readonly FaceRecognitionService _faceService;
    private readonly UserService _userService;
    private readonly ActivityLogService _logService;
    private readonly GeminiChatService _geminiService;
    private CancellationTokenSource? _cts;
    private byte[]? _lastFrameBytes;
    private bool _faceDetected;
    private DateTime _lastUiUpdate = DateTime.MinValue;

    public VerificationPage(User user, FaceRecognitionService faceService,
        UserService userService, ActivityLogService logService, GeminiChatService geminiService)
    {
        InitializeComponent();
        _currentUser = user;
        _faceService = faceService;
        _userService = userService;
        _logService  = logService;
        _geminiService = geminiService;
    }


    protected override async void OnAppearing()
    {
        base.OnAppearing();
        SetStatus("Membuka kamera...", "#F59E0B");
        VerifyButton.IsEnabled = false;

        await _faceService.InitializeAsync();
        bool ok = await Task.Run(() => _faceService.OpenCamera());

        if (ok) StartLiveFeed();
        else SetStatus("Kamera tidak dapat dibuka.", "#EF4444");
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _cts?.Cancel(); _cts?.Dispose(); _cts = null;
        _faceService.CloseCamera();
    }

    private void StartLiveFeed()
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        Task.Run(async () =>
        {
            // Warm-up: buang frame gelap awal
            int warmupCount = 0;
            while (!token.IsCancellationRequested && warmupCount < 20)
            {
                var (wb, _, _, _, _) = _faceService.CaptureFrameWithRecognition();
                if (wb != null) warmupCount++;
                await Task.Delay(50, token);
            }

            while (!token.IsCancellationRequested)
            {
                byte[]? bytes = null;
                Rectangle[] faces = [];
                string label = "";
                double conf = 999;
                double brightness = 0;

                try
                {
                    // Tuple 5 elemen — sesuai signature CaptureFrameWithRecognition
                    (bytes, faces, label, conf, brightness) =
                        _faceService.CaptureFrameWithRecognition();
                }
                catch { await Task.Delay(100, token); continue; }

                if (bytes == null) { await Task.Delay(50, token); continue; }

                _lastFrameBytes = bytes;
                _faceDetected = faces.Length > 0;

                // Throttle UI update ke max 10 fps
                if ((DateTime.UtcNow - _lastUiUpdate).TotalMilliseconds < 100)
                { await Task.Delay(20, token); continue; }
                _lastUiUpdate = DateTime.UtcNow;

                // Semua variabel di-capture untuk lambda
                var fb = bytes;
                bool fd = _faceDetected;
                double bright = brightness;
                string lbl = label;
                double cn = conf;
                int accuracy = Math.Clamp((int)(100 - conf), 0, 100);

                var (brightLabel, brightColor, brightIsGood) =
                    _faceService.GetBrightnessInfo(bright);

                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    // Update frame kamera
                    CameraFeed.Source = ImageSource.FromStream(
                        () => new MemoryStream(fb));

                    // Update indikator kecerahan
                    BrightnessLabel.Text = brightLabel;
                    BrightnessLabel.TextColor = MauiColor.FromArgb(brightColor);

                    // Update deteksi wajah
                    FaceDetectLabel.Text = fd ? "Wajah terdeteksi" : "Tidak ada wajah";
                    VerifyButton.IsEnabled = fd;

                    // Update status rekognisi realtime
                    if (fd && !string.IsNullOrEmpty(lbl))
                    {
                        bool isMatch = lbl == _currentUser.Username && cn < 80.0;
                        SetStatus(
                            isMatch
                                ? $"Wajah cocok: {lbl} ({accuracy}%)"
                                : $"Terdeteksi: {lbl} — belum cocok ({accuracy}%)",
                            isMatch ? "#22C55E" : "#F59E0B");
                    }
                    else if (fd)
                        SetStatus("Wajah ditemukan. Klik Verifikasi.", "#94A3B8");
                    else
                        SetStatus(
                            brightIsGood
                                ? "Arahkan wajah ke kamera..."
                                : brightLabel,
                            brightIsGood ? "#94A3B8" : brightColor);
                });

                await Task.Delay(30, token);
            }
        }, token);
    }

    private async void OnVerifyClicked(object? sender, EventArgs e)
    {
        if (_lastFrameBytes == null) return;
        VerifyButton.IsEnabled = false;
        SetStatus("Memverifikasi wajah...", "#F59E0B");

        var snapshot = _lastFrameBytes.ToArray();
        var result = await Task.Run(() =>
            _faceService.VerifyFace(snapshot, _currentUser.Username));

        // Clamp confidence agar tidak overflow
        double safeConf = Math.Clamp(result.confidence, 0, 100);
        int matchPct = (int)Math.Clamp(100 - safeConf, 0, 100);

        if (result.success)
        {
            _cts?.Cancel();
            SetStatus($"Verifikasi berhasil — {_currentUser.Username}", "#22C55E");
            ConfidenceLabel.Text = $"Tingkat kecocokan: {matchPct}%";

            // Catat activity log LOGIN
            await _logService.LogAsync(_currentUser,
                ActivityLogService.ACTION_LOGIN,
                $"Login berhasil via Face Recognition ({matchPct}% match)");

            await Task.Delay(1200);

            // Routing ke dashboard sesuai role
            Page nextPage = _currentUser.Role switch
            {
                "admin"   => new DashboardAdminPage(_currentUser),
                "petugas" => new DashboardPetugasPage(_currentUser),
                _         => new DashboardUmumPage(_currentUser)
            };
            await Navigation.PushAsync(nextPage);
        }
        else
        {
            // Ambil data terbaru dari DB jika data user di memori belum terupdate
            var dbUser = _userService.GetAllUsers().FirstOrDefault(u => u.Id == _currentUser.Id);
            string? nlpDesc = dbUser?.FaceNlpDescription ?? _currentUser.FaceNlpDescription;

            if (!string.IsNullOrEmpty(nlpDesc))
            {
                SetStatus("OpenCV kurang yakin (background berubah)... Menganalisis dengan Gemini NLP...", "#3B82F6");
                var nlpResult = await _geminiService.VerifyFaceNlpAsync(snapshot, nlpDesc);

                if (nlpResult.success)
                {
                    _cts?.Cancel();
                    SetStatus($"Verifikasi NLP Berhasil — {_currentUser.Username}", "#22C55E");
                    ConfidenceLabel.Text = $"Kecocokan (Gemini NLP): {(int)nlpResult.confidence}% - {nlpResult.explanation}";

                    // Catat activity log LOGIN
                    await _logService.LogAsync(_currentUser,
                        ActivityLogService.ACTION_LOGIN,
                        $"Login berhasil via Face Recognition Berbantuan NLP ({(int)nlpResult.confidence}% match). Alasan: {nlpResult.explanation}");

                    await Task.Delay(2500);

                    // Routing ke dashboard sesuai role
                    Page nextPage = _currentUser.Role switch
                    {
                        "admin"   => new DashboardAdminPage(_currentUser),
                        "petugas" => new DashboardPetugasPage(_currentUser),
                        _         => new DashboardUmumPage(_currentUser)
                    };
                    await Navigation.PushAsync(nextPage);
                    return;
                }
                else
                {
                    ConfidenceLabel.Text = $"Verifikasi NLP Gagal: {nlpResult.explanation}";
                }
            }

            SetStatus("Verifikasi gagal. Coba lagi.", "#EF4444");
            if (string.IsNullOrEmpty(nlpDesc))
            {
                ConfidenceLabel.Text = result.confidence >= 999
                    ? "Wajah tidak terdeteksi atau model belum terlatih."
                    : $"Kecocokan: {matchPct}% (perlu lebih tinggi)";
            }
            VerifyButton.IsEnabled = _faceDetected;
            await CameraFeed.ScaleToAsync(0.97, 80);
            await CameraFeed.ScaleToAsync(1.00, 80);
        }
    }

    private async void OnBackClicked(object? sender, EventArgs e)
        => await Navigation.PopToRootAsync();

    private void SetStatus(string text, string hex)
    {
        StatusLabel.Text = text;
        StatusLabel.TextColor = MauiColor.FromArgb(hex);
    }
}
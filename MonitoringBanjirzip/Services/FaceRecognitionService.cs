using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Face;
using Emgu.CV.Structure;
using Emgu.CV.Util;
using System.Drawing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonitoringBanjir.Data;
using MonitoringBanjir.Models;
using DrawingPoint = System.Drawing.Point;
using DrawingSize = System.Drawing.Size;
using DrawingRect = System.Drawing.Rectangle;


namespace MonitoringBanjir.Services;

public partial class FaceRecognitionService : IDisposable
{
    private CascadeClassifier? _detector;
    private LBPHFaceRecognizer? _recognizer;
    private VideoCapture? _camera;
    private readonly Lock _cameraLock = new();

    private readonly string _dataDir;
    private readonly string _modelPath;
    private readonly string _labelMapPath;
    private readonly IServiceProvider _serviceProvider;
    private bool _isInitialized;

    // Threshold LBPH — dinaikkan agar toleran terhadap beda background/cahaya
    private const double CONFIDENCE_THRESHOLD = 95.0;

    public FaceRecognitionService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _dataDir = Path.Combine(FileSystem.AppDataDirectory, "FaceData");
        _modelPath = Path.Combine(_dataDir, "lbph_model.yml");
        _labelMapPath = Path.Combine(_dataDir, "labels.json");
        Directory.CreateDirectory(_dataDir);
    }

    // ── Inisialisasi ──────────────────────────────────────────────
    public async Task InitializeAsync()
    {
        if (_isInitialized) return;

        var cascadeDest = Path.Combine(_dataDir, "haarcascade_frontalface_default.xml");
        if (!File.Exists(cascadeDest))
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync(
                "haarcascade_frontalface_default.xml");
            using var dest = File.Create(cascadeDest);
            await stream.CopyToAsync(dest);
        }

        try
        {
            _detector = new CascadeClassifier(cascadeDest);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[OPENCV INIT WARNING]: Modul objdetect tidak didukung di platform ini. Menggunakan fallback Center Crop. Detail: {ex.Message}");
            _detector = null;
        }

        // radius=3, neighbors=16 → area sampling lebih luas,
        // lebih tahan terhadap perubahan background & cahaya
        _recognizer = new LBPHFaceRecognizer(3, 16, 8, 8, 200.0);

        // Load model — jika params berubah model lama tidak kompatibel,
        // hapus model lama agar retrain otomatis saat user registrasi ulang
        if (File.Exists(_modelPath))
        {
            try { _recognizer.Read(_modelPath); }
            catch
            {
                // Model tidak kompatibel dengan params baru → hapus
                File.Delete(_modelPath);
            }
        }

        _isInitialized = true;
    }

    // ── Buka kamera ───────────────────────────────────────────────
    public bool OpenCamera(int index = 0)
    {
        CloseCamera();
        var backends = new[] { VideoCapture.API.DShow, VideoCapture.API.Any };

        foreach (var api in backends)
        {
            try
            {
                var cap = new VideoCapture(index, api);
                if (!cap.IsOpened) { cap.Dispose(); continue; }

                cap.Set(CapProp.FrameWidth, 640);
                cap.Set(CapProp.FrameHeight, 480);
                cap.Set(CapProp.Fps, 30);

                // Tunggu auto-exposure stabil
                Thread.Sleep(800);

                // Warm-up sampai frame terang
                using var dummy = new Mat();
                for (int i = 0; i < 60; i++)
                {
                    cap.Read(dummy);
                    if (!dummy.IsEmpty && GetFrameBrightness(dummy) > 20) break;
                    Thread.Sleep(50);
                }

                if (dummy.IsEmpty) { cap.Dispose(); continue; }

                lock (_cameraLock) _camera = cap;
                return true;
            }
            catch { }
        }
        return false;
    }

    // ── Tutup kamera ──────────────────────────────────────────────
    public void CloseCamera()
    {
        lock (_cameraLock)
        {
            _camera?.Release();
            _camera?.Dispose();
            _camera = null;
        }
    }

    // ── Ukur kecerahan frame (0-255) ──────────────────────────────
    public double GetFrameBrightness(Mat frame)
    {
        using var gray = new Mat();
        CvInvoke.CvtColor(frame, gray, ColorConversion.Bgr2Gray);
        return CvInvoke.Mean(gray).V0;
    }

    // ── Info kecerahan untuk UI ───────────────────────────────────
    // Returns: (label, hex color, isGood)
    public (string label, string color, bool isGood) GetBrightnessInfo(double brightness)
    {
        return brightness switch
        {
            < 40 => ("🌑 Terlalu Gelap — tambahkan cahaya", "#EF4444", false),
            < 70 => ("🌘 Kurang Terang — geser ke cahaya", "#F59E0B", false),
            < 180 => ("✅ Cahaya Optimal", "#22C55E", true),
            < 220 => ("🌤 Agak Silau — hindari cahaya langsung", "#F59E0B", false),
            _ => ("☀️ Terlalu Terang / Silau", "#EF4444", false),
        };
    }

    // ── Ambil frame biasa (untuk FaceRegistrationPage) ────────────
    public (byte[]? frameBytes, Rectangle[] faces, double brightness) CaptureFrame()
    {
        lock (_cameraLock)
        {
            if (_camera == null || !_camera.IsOpened) return (null, [], 0);

            using var frame = new Mat();
            try
            {
                if (!_camera.Grab()) return (null, [], 0);
                _camera.Retrieve(frame);
                if (frame.IsEmpty) return (null, [], 0);
                // Fix mirror: flip horizontal
                CvInvoke.Flip(frame, frame, FlipType.Horizontal);
            }
            catch { return (null, [], 0); }

            double brightness = GetFrameBrightness(frame);
            var faces = DetectFaces(frame);

            foreach (var face in faces)
                CvInvoke.Rectangle(frame, face, new MCvScalar(0, 200, 80), 2);

            using var buf = new VectorOfByte();
            CvInvoke.Imencode(".jpg", frame, buf,
                new KeyValuePair<ImwriteFlags, int>(ImwriteFlags.JpegQuality, 80));

            return (buf.ToArray(), faces, brightness);
        }
    }

    // ── Ambil frame dengan rekognisi realtime (VerificationPage) ──
    public (byte[]? frameBytes, DrawingRect[] faces, string label, double confidence, double brightness)
        CaptureFrameWithRecognition()
    {
        lock (_cameraLock)
        {
            if (_camera == null || !_camera.IsOpened) return (null, [], "", 999, 0);

            using var frame = new Mat();
            try
            {
                if (!_camera.Grab()) return (null, [], "", 999, 0);
                _camera.Retrieve(frame);
                if (frame.IsEmpty) return (null, [], "", 999, 0);
                // Fix mirror: flip horizontal
                CvInvoke.Flip(frame, frame, FlipType.Horizontal);
            }
            catch { return (null, [], "", 999, 0); }

            double brightness = GetFrameBrightness(frame);
            var faces = DetectFaces(frame);
            string bestLabel = "";
            double bestConf = 999;

            foreach (var face in faces)
            {
                CvInvoke.Rectangle(frame, face, new MCvScalar(0, 200, 80), 2);

                if (_recognizer != null && File.Exists(_modelPath))
                {
                    // Gunakan preprocessing yang sama dengan training
                    var faceImg = ExtractAndNormalizeFace(frame, face);
                    if (faceImg != null)
                    {
                        var result = _recognizer.Predict(faceImg);
                        faceImg.Dispose();

                        var labelMap = LoadLabelMap();
                        string name = labelMap.FirstOrDefault(x => x.Value == result.Label).Key ?? "";
                        double conf = result.Distance;

                        if (conf < bestConf) { bestConf = conf; bestLabel = name; }

                        bool match = !string.IsNullOrEmpty(name) && conf < CONFIDENCE_THRESHOLD;
                        int accuracy = Math.Clamp((int)(100 - conf), 0, 100);
                        string text = match
                            ? $"{name} | {accuracy}%"
                            : $"Tidak dikenal | {accuracy}%";

                        // Background teks
                        int baseline = 0;
                        var textSize = CvInvoke.GetTextSize(text,
                                            FontFace.HersheySimplex, 0.55, 1, ref baseline);
                        var bgRect = new DrawingRect(
                                            face.X,
                                            Math.Max(0, face.Y - textSize.Height - 10),
                                            textSize.Width + 8,
                                            textSize.Height + 8);
                        CvInvoke.Rectangle(frame, bgRect, new MCvScalar(0, 0, 0), -1);

                        var textOrg = new DrawingPoint(face.X + 4,
                                          Math.Max(textSize.Height, face.Y - 4));
                        CvInvoke.PutText(frame, text, textOrg,
                            FontFace.HersheySimplex, 0.55,
                            match ? new MCvScalar(0, 230, 100)
                                  : new MCvScalar(80, 80, 255), 1);
                    }
                }
            }

            // Oval guide
            var center = new DrawingPoint(frame.Width / 2, frame.Height / 2);
            var axes = new DrawingSize(frame.Width / 3, (int)(frame.Height * 0.42));
            CvInvoke.Ellipse(frame, center, axes, 0, 0, 360,
                new MCvScalar(78, 204, 163), 2);

            using var buf = new VectorOfByte();
            CvInvoke.Imencode(".jpg", frame, buf,
                new KeyValuePair<ImwriteFlags, int>(ImwriteFlags.JpegQuality, 80));

            return (buf.ToArray(), faces, bestLabel, bestConf, brightness);
        }
    }

    // ── Ambil 1 wajah untuk sampel registrasi ────────────────────
    public Mat? CaptureFaceForRegistration()
    {
        lock (_cameraLock)
        {
            if (_camera == null || !_camera.IsOpened) return null;
            using var frame = new Mat();
            try
            {
                if (!_camera.Grab()) return null;
                _camera.Retrieve(frame);
                if (frame.IsEmpty) return null;
            }
            catch { return null; }

            var faces = DetectFaces(frame);
            return faces.Length == 0 ? null : ExtractAndNormalizeFace(frame, faces[0]);
        }
    }

    // ── CLAHE simulasi via tile EqualizeHist (tanpa class CLAHE) ───
    private static void ApplyClahe(Mat src, Mat dst)
    {
        src.CopyTo(dst);
        int tileRows = 4, tileCols = 4;
        int tileH = src.Height / tileRows;
        int tileW = src.Width / tileCols;
        if (tileH < 8 || tileW < 8) { CvInvoke.EqualizeHist(src, dst); return; }
        for (int r = 0; r < tileRows; r++)
            for (int c = 0; c < tileCols; c++)
            {
                var roi = new DrawingRect(c * tileW, r * tileH, tileW, tileH);
                using var srcTile = new Mat(src, roi);
                using var dstTile = new Mat(dst, roi);
                using var tmp = new Mat();
                CvInvoke.EqualizeHist(srcTile, tmp);
                tmp.CopyTo(dstTile);
            }
    }

    public Rectangle[] DetectFaces(Mat frame)
    {
        if (_detector == null)
        {
            // Fallback: Kembalikan area tengah (sesuai oval guide) jika CascadeClassifier tidak didukung di platform ini.
            // Ini sangat berguna di Android di mana modul objdetect OpenCV tidak tersedia di runtime mini.
            int w = (int)(frame.Width * 0.45);
            int h = (int)(frame.Height * 0.55);
            int x = (frame.Width - w) / 2;
            int y = (frame.Height - h) / 2;
            return [new Rectangle(x, y, w, h)];
        }

        using var gray = new Mat();
        CvInvoke.CvtColor(frame, gray, ColorConversion.Bgr2Gray);

        using var clahed = new Mat();
        ApplyClahe(gray, clahed);

        var faces = _detector.DetectMultiScale(
            image: clahed,
            scaleFactor: 1.1,
            minNeighbors: 6,
            minSize: new DrawingSize(100, 100));

        if (faces.Length == 0)
            faces = _detector.DetectMultiScale(
                image: clahed,
                scaleFactor: 1.08,
                minNeighbors: 4,
                minSize: new DrawingSize(80, 80));

        if (faces.Length == 0) return [];

        // Filter false positive (cahaya jendela, objek terang, dll):
        // 1. Aspect ratio: lebar/tinggi harus antara 0.65–1.5 (wajah manusia)
        // 2. Region wajah tidak boleh terlalu terang (>220 = cahaya/jendela)
        // 3. Standar deviasi minimal 10 (wajah punya tekstur, cahaya seragam)
        var valid = faces.Where(f =>
        {
            double ar = (double)f.Width / f.Height;
            if (ar < 0.65 || ar > 1.5) return false;           // bukan proporsi wajah

            // Cek kecerahan rata-rata dan standar deviasi region ini
            var roi = new DrawingRect(
                Math.Max(0, f.X), Math.Max(0, f.Y),
                Math.Min(f.Width, frame.Width - f.X),
                Math.Min(f.Height, frame.Height - f.Y));
            if (roi.Width <= 0 || roi.Height <= 0) return false;

            using var region = new Mat(gray, roi);
            var mean = CvInvoke.Mean(region);
            if (mean.V0 > 220) return false;                    // terlalu terang = cahaya/jendela

            var meanVal = new MCvScalar();
            var stdVal = new MCvScalar();
            CvInvoke.MeanStdDev(region, ref meanVal, ref stdVal);
            double stdDev_V0 = stdVal.V0;
            if (stdDev_V0 < 10) return false;                   // terlalu seragam = bukan wajah

            return true;
        }).ToList();

        if (valid.Count == 0) return [];

        // Return 1 wajah terbesar yang lolos filter
        return [valid.OrderByDescending(r => r.Width * r.Height).First()];
    }

    // ── Extract + Crop ketat + CLAHE + Normalisasi → 100x100 ───────
    // Kunci robustness terhadap background berbeda:
    //   1. Crop bagian tengah wajah saja (buang tepi yg ada background)
    //   2. CLAHE normalisasi kontras lokal
    //   3. Brightness normalization → mean selalu ~128
    public static Mat? ExtractAndNormalizeFace(Mat frame, Rectangle faceRect)
    {
        if (faceRect.Width <= 0 || faceRect.Height <= 0) return null;

        using var gray = new Mat();
        CvInvoke.CvtColor(frame, gray, ColorConversion.Bgr2Gray);

        // Crop ke bagian tengah wajah: buang 15% dari tiap sisi
        // Ini menghilangkan background yang ikut ter-crop di tepi rect
        int shrinkX = (int)(faceRect.Width * 0.15);
        int shrinkY = (int)(faceRect.Height * 0.10); // atas sedikit lebih kecil (rambut)
        var tightRect = new DrawingRect(
            Math.Max(0, faceRect.X + shrinkX),
            Math.Max(0, faceRect.Y + shrinkY),
            Math.Min(faceRect.Width - shrinkX * 2, gray.Width - faceRect.X - shrinkX),
            Math.Min(faceRect.Height - shrinkY * 2, gray.Height - faceRect.Y - shrinkY));

        if (tightRect.Width < 20 || tightRect.Height < 20)
            tightRect = faceRect; // fallback ke rect penuh

        using var faceRegion = new Mat(gray, tightRect);

        // Step 1: Resize ke 100x100
        var resized = new Mat();
        CvInvoke.Resize(faceRegion, resized, new DrawingSize(100, 100));

        // Step 2: CLAHE-like normalisasi kontras lokal
        var clahed = new Mat();
        ApplyClahe(resized, clahed);
        resized.Dispose();

        // Step 3: Normalisasi brightness global → paksa mean = 128
        // Ini yang buat wajah dari ruangan terang & gelap menghasilkan
        // representasi piksel yang sama ke LBPH
        double mean = CvInvoke.Mean(clahed).V0;
        var normalized = new Mat();
        if (mean > 5)
        {
            double alpha = Math.Clamp(128.0 / mean, 0.5, 3.0);
            double beta = 128.0 - (mean * alpha); // shift agar mean pas di 128
            CvInvoke.ConvertScaleAbs(clahed, normalized, alpha, beta);
        }
        else
            clahed.CopyTo(normalized);
        clahed.Dispose();

        // Step 4: Gaussian blur ringan → kurangi noise sensor kamera
        CvInvoke.GaussianBlur(normalized, normalized, new DrawingSize(3, 3), 0.8);

        return normalized;
    }

    // Alias untuk kompatibilitas kode lama
    public static Mat? ExtractFace(Mat frame, Rectangle faceRect)
        => ExtractAndNormalizeFace(frame, faceRect);

    // ── Cek registrasi ────────────────────────────────────────────
    public bool IsUserRegistered(string username)
        => LoadLabelMap().ContainsKey(username);

    /// <summary>
    /// Sinkronisasi data wajah dari database cloud ke penyimpanan lokal perangkat (cache),
    /// lalu melatih model OpenCV lokal jika data wajah belum ada di cache lokal.
    /// </summary>
    public async Task<bool> SyncAndCheckUserRegisteredAsync(string username)
    {
        var isLocalRegistered = IsUserRegistered(username);
        
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == username.ToLower());
            if (user == null) return isLocalRegistered;

            var dbLabel = await db.FaceLabels.FirstOrDefaultAsync(f => f.UserId == user.Id);
            if (dbLabel != null && dbLabel.FacePhotoBytes != null && dbLabel.FacePhotoBytes.Length > 0)
            {
                var userDir = Path.Combine(_dataDir, username);
                Directory.CreateDirectory(userDir);
                
                var localFiles = Directory.GetFiles(userDir, "*.jpg");
                if (localFiles.Length == 0)
                {
                    // Unduh foto dari Cloud DB dan simpan di cache lokal
                    var filePath = Path.Combine(userDir, "face_0000.jpg");
                    await File.WriteAllBytesAsync(filePath, dbLabel.FacePhotoBytes);

                    // Sinkronisasi pemetaan label lokal
                    var labels = LoadLabelMap();
                    labels[username] = dbLabel.LabelIndex;
                    SaveLabelMap(labels);

                    // Retrain model secara lokal
                    RetrainModel();
                }
                return true;
            }
        }
        catch (Exception)
        {
            // Jika ada kegagalan jaringan, gunakan status cache lokal
        }

        return isLocalRegistered;
    }

    // ── Daftarkan wajah + augmentasi + latih model ────────────────
    public void RegisterFace(string username, List<Mat> faceSamples)
    {
        var labels = LoadLabelMap();
        if (!labels.TryGetValue(username, out int labelId))
            labelId = labels.Count + 1;
        labels[username] = labelId;
        SaveLabelMap(labels);

        var userDir = Path.Combine(_dataDir, username);
        Directory.CreateDirectory(userDir);
        foreach (var old in Directory.GetFiles(userDir, "face_*.jpg"))
            File.Delete(old);

        // Augmentasi: setiap sampel → 10 variasi → lebih robust
        var augmented = AugmentSamples(faceSamples);
        for (int i = 0; i < augmented.Count; i++)
            CvInvoke.Imwrite(Path.Combine(userDir, $"face_{i:D4}.jpg"), augmented[i]);

        // Ekstrak JPG bytes dari sampel pertama untuk diunggah ke database cloud
        byte[] faceJpgBytes = [];
        if (faceSamples.Count > 0)
        {
            try
            {
                using var buf = new VectorOfByte();
                CvInvoke.Imencode(".jpg", faceSamples[0], buf,
                    new KeyValuePair<ImwriteFlags, int>(ImwriteFlags.JpegQuality, 80));
                faceJpgBytes = buf.ToArray();
            }
            catch { }
        }

        // Simpan ke database cloud PostgreSQL secara background
        Task.Run(async () =>
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == username.ToLower());
                if (user != null)
                {
                    var existingLabel = await db.FaceLabels.FirstOrDefaultAsync(f => f.UserId == user.Id);
                    if (existingLabel == null)
                    {
                        db.FaceLabels.Add(new FaceLabel
                        {
                            UserId = user.Id,
                            Username = user.Username,
                            LabelIndex = labelId,
                            FacePhotoBytes = faceJpgBytes,
                            FaceDataPath = userDir,
                            SampleCount = augmented.Count,
                            TrainedAt = DateTime.Now,
                            IsActive = true
                        });
                    }
                    else
                    {
                        existingLabel.LabelIndex = labelId;
                        existingLabel.FacePhotoBytes = faceJpgBytes;
                        existingLabel.SampleCount = augmented.Count;
                        existingLabel.TrainedAt = DateTime.Now;
                        db.FaceLabels.Update(existingLabel);
                    }
                    await db.SaveChangesAsync();
                }
            }
            catch { }
        });

        // Dispose augmented (bukan original)
        for (int i = faceSamples.Count; i < augmented.Count; i++)
            augmented[i].Dispose();

        RetrainModel();
    }

    // Augmentasi: 10 variasi per sampel — fokus pada variasi cahaya & posisi
    // Tujuan: model terlatih menghadapi kondisi berbeda sehingga robust
    private static List<Mat> AugmentSamples(List<Mat> originals)
    {
        var result = new List<Mat>();

        foreach (var src in originals)
        {
            // 1. Asli
            result.Add(src);

            // 2. Flip horizontal (cermin)
            var flipped = new Mat();
            CvInvoke.Flip(src, flipped, FlipType.Horizontal);
            result.Add(flipped);

            // 3. Terang sedang (+30) — simulasi ruangan terang
            var bright1 = new Mat();
            CvInvoke.ConvertScaleAbs(src, bright1, 1.3, 30);
            result.Add(bright1);

            // 4. Terang tinggi (+60) — simulasi dekat jendela/lampu
            var bright2 = new Mat();
            CvInvoke.ConvertScaleAbs(src, bright2, 1.6, 60);
            result.Add(bright2);

            // 5. Gelap sedang (-30) — simulasi ruangan redup
            var dark1 = new Mat();
            CvInvoke.ConvertScaleAbs(src, dark1, 0.7, -30);
            result.Add(dark1);

            // 6. Gelap tinggi (-50) — simulasi malam hari
            var dark2 = new Mat();
            CvInvoke.ConvertScaleAbs(src, dark2, 0.5, -50);
            result.Add(dark2);

            // 7. Rotasi kiri +8° (kepala miring)
            result.Add(RotateMat(src, 8.0));

            // 8. Rotasi kanan -8°
            result.Add(RotateMat(src, -8.0));

            // 9. Blur (kamera tidak fokus / gerak)
            var blurred = new Mat();
            CvInvoke.GaussianBlur(src, blurred, new DrawingSize(5, 5), 1.2);
            result.Add(blurred);

            // 10. Flip + gelap (kombinasi variasi)
            var flipDark = new Mat();
            CvInvoke.ConvertScaleAbs(flipped, flipDark, 0.7, -25);
            result.Add(flipDark);
        }

        return result;
    }

    private static Mat RotateMat(Mat src, double angle)
    {
        var center = new System.Drawing.PointF(src.Width / 2f, src.Height / 2f);
        using var M = new Mat();
        CvInvoke.GetRotationMatrix2D(center, angle, 1.0, M);
        var rotated = new Mat();
        CvInvoke.WarpAffine(src, rotated, M,
            new DrawingSize(src.Width, src.Height),
            Inter.Linear, Warp.Default, BorderType.Replicate);
        return rotated;
    }

    // ── Verifikasi wajah ─────────────────────────────────────────
    public (bool success, string recognizedUser, double confidence)
        VerifyFace(byte[] frameBytes, string expectedUsername)
    {
        if (_recognizer == null || !File.Exists(_modelPath)) return (false, "", 999);

        using var buf = new VectorOfByte(frameBytes);
        using var frame = new Mat();
        CvInvoke.Imdecode((Emgu.CV.IInputArray)buf, ImreadModes.AnyColor, frame);
        if (frame.IsEmpty) return (false, "", 999);

        var faces = DetectFaces(frame);
        if (faces.Length == 0) return (false, "", 999);

        // Gunakan preprocessing yang SAMA dengan training
        using var faceImage = ExtractAndNormalizeFace(frame, faces[0]);
        if (faceImage == null) return (false, "", 999);

        var result = _recognizer.Predict(faceImage);
        var labelMap = LoadLabelMap();
        var recognizedUser = labelMap.FirstOrDefault(x => x.Value == result.Label).Key ?? "";
        bool isMatch = recognizedUser == expectedUsername
                          && result.Distance < CONFIDENCE_THRESHOLD;

        return (isMatch, recognizedUser, result.Distance);
    }

    // ── Hapus data wajah satu user ────────────────────────────────
    public void DeleteFaceData(string username)
    {
        var userDir = Path.Combine(_dataDir, username);
        if (Directory.Exists(userDir)) Directory.Delete(userDir, true);
        var labels = LoadLabelMap();
        labels.Remove(username);
        SaveLabelMap(labels);
        if (labels.Count > 0) RetrainModel();
        else if (File.Exists(_modelPath)) File.Delete(_modelPath);
    }

    // ── Latih ulang model ─────────────────────────────────────────
    private void RetrainModel()
    {
        if (_recognizer == null) return;

        using var allImages = new VectorOfMat();
        using var allLabels = new VectorOfInt();
        var labels = LoadLabelMap();

        foreach (var (username, labelId) in labels)
        {
            var userDir = Path.Combine(_dataDir, username);
            if (!Directory.Exists(userDir)) continue;
            foreach (var file in Directory.GetFiles(userDir, "*.jpg"))
            {
                var img = CvInvoke.Imread(file, ImreadModes.Grayscale);
                if (!img.IsEmpty)
                {
                    allImages.Push(img);
                    allLabels.Push(new[] { labelId });
                    img.Dispose();
                }
            }
        }

        if (allImages.Size > 0)
        {
            _recognizer.Train(allImages, allLabels);
            _recognizer.Write(_modelPath);
        }
    }

    // ── JSON label map ────────────────────────────────────────────
    private Dictionary<string, int> LoadLabelMap()
    {
        if (!File.Exists(_labelMapPath)) return [];
        var json = File.ReadAllText(_labelMapPath);
        return System.Text.Json.JsonSerializer
                   .Deserialize<Dictionary<string, int>>(json) ?? [];
    }

    private void SaveLabelMap(Dictionary<string, int> map)
        => File.WriteAllText(_labelMapPath,
               System.Text.Json.JsonSerializer.Serialize(map));

    public void Dispose()
    {
        CloseCamera();
        _detector?.Dispose();
        _recognizer?.Dispose();
        GC.SuppressFinalize(this);
    }
}
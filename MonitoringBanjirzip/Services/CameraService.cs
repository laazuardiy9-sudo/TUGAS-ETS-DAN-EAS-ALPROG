using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Util;

namespace MonitoringBanjir.Services;

public partial class CameraService : IDisposable
{
    private VideoCapture? _capture;
    private Thread? _thread;
    private volatile bool _isRunning;
    private volatile byte[]? _latestFrame;
    private bool _disposed;

    public bool IsReady => _isRunning;

    public Task<bool> InitializeAsync(int preferredIndex = 0)
    {
        return Task.Run(() =>
        {
            var attempts = new List<(int index, VideoCapture.API api, string label)>
            {
                (preferredIndex, VideoCapture.API.DShow, "DShow idx=0"),
                (preferredIndex, VideoCapture.API.Any,   "Any   idx=0"),
                (1,              VideoCapture.API.DShow, "DShow idx=1"),
                (1,              VideoCapture.API.Any,   "Any   idx=1"),
            };

            foreach (var (idx, api, label) in attempts)
            {
                try
                {
                    System.Diagnostics.Debug.WriteLine($"[Camera] Mencoba {label}...");
                    _capture = new VideoCapture(idx, api);

                    if (!_capture.IsOpened)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Camera] {label} → IsOpened=false");
                        _capture.Dispose();
                        _capture = null;
                        continue;
                    }

                    _capture.Set(CapProp.FrameWidth, 640);
                    _capture.Set(CapProp.FrameHeight, 480);

                    // Test baca frame
                    using var testFrame = new Mat();
                    for (int i = 0; i < 5; i++)
                    {
                        _capture.Read(testFrame);
                        if (!testFrame.IsEmpty) break;
                        Thread.Sleep(100);
                    }

                    if (testFrame.IsEmpty)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Camera] {label} → frame kosong");
                        _capture.Dispose();
                        _capture = null;
                        continue;
                    }

                    System.Diagnostics.Debug.WriteLine(
                        $"[Camera] ✅ Berhasil: {label}, " +
                        $"resolusi={testFrame.Width}x{testFrame.Height}");

                    _isRunning = true;
                    _thread = new Thread(CaptureLoop)
                    {
                        IsBackground = true,
                        Name = "CameraThread"
                    };
                    _thread.Start();

                    return true;  // ← FIX: return ada di dalam try, sebelum kurung foreach ditutup
                }
                catch (Exception ex)  // ← FIX: catch yang hilang ditambahkan kembali
                {
                    System.Diagnostics.Debug.WriteLine($"[Camera] {label} → exception: {ex.Message}");
                    _capture?.Dispose();
                    _capture = null;
                }
            }

            System.Diagnostics.Debug.WriteLine("[Camera] ❌ Semua percobaan gagal");
            return false;
        });
    }

    // ── FIX: CaptureLoop dipindah ke luar InitializeAsync ────────
    private void CaptureLoop()
    {
        using var frame = new Mat();

        // Warm-up singkat
        for (int i = 0; i < 3 && _isRunning; i++)
        {
            _capture?.Read(frame);
            Thread.Sleep(33);
        }

        while (_isRunning)
        {
            try
            {
                if (_capture == null || !_capture.IsOpened) break;
                _capture.Read(frame);

                if (!frame.IsEmpty)
                {
                    using var buf = new VectorOfByte();
                    CvInvoke.Imencode(".jpg", frame, buf);
                    _latestFrame = buf.ToArray();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Camera] Loop error: {ex.Message}");
                Thread.Sleep(100);
            }

            Thread.Sleep(33);
        }
    }

    public byte[]? GetLatestFrame() => _latestFrame;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _isRunning = false;
        _thread?.Join(2000);
        _capture?.Dispose();
        _capture = null;
        GC.SuppressFinalize(this);
    }
}

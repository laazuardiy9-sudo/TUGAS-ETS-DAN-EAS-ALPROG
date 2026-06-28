using Microsoft.EntityFrameworkCore;
using MonitoringBanjir.Data;
using MonitoringBanjir.Models;

namespace MonitoringBanjir.Services
{
    /// <summary>
    /// Service untuk mencatat dan mengambil activity log semua pengguna.
    /// Digunakan oleh Admin untuk monitoring seluruh aktivitas di server.
    /// </summary>
    public class ActivityLogService
    {
        private readonly AppDbContext _db;

        // Kode aksi yang valid
        public const string ACTION_LOGIN       = "LOGIN";
        public const string ACTION_LOGOUT      = "LOGOUT";
        public const string ACTION_VIEW_DATA   = "VIEW_DATA";
        public const string ACTION_INPUT_DATA  = "INPUT_DATA";
        public const string ACTION_EDIT_DATA   = "EDIT_DATA";
        public const string ACTION_DELETE_DATA = "DELETE_DATA";
        public const string ACTION_EXPORT      = "EXPORT";
        public const string ACTION_MANAGE_USER = "MANAGE_USER";

        public ActivityLogService(AppDbContext db)
        {
            _db = db;
        }

        /// <summary>Catat aktivitas pengguna ke database.</summary>
        public async Task LogAsync(User user, string action, string detail = "")
        {
            var log = new ActivityLog
            {
                UserId     = user.Id,
                Username   = user.Username,
                Role       = user.Role,
                Action     = action,
                Detail     = detail,
                DeviceInfo = DeviceInfo.Platform.ToString(),
                CreatedAt  = DateTime.Now
            };
            _db.ActivityLogs.Add(log);
            await _db.SaveChangesAsync();
        }

        /// <summary>Versi sinkron untuk kemudahan pemanggilan.</summary>
        public void Log(User user, string action, string detail = "")
        {
            var log = new ActivityLog
            {
                UserId     = user.Id,
                Username   = user.Username,
                Role       = user.Role,
                Action     = action,
                Detail     = detail,
                DeviceInfo = DeviceInfo.Platform.ToString(),
                CreatedAt  = DateTime.Now
            };
            _db.ActivityLogs.Add(log);
            _db.SaveChanges();
        }

        /// <summary>Ambil semua log, terbaru di atas (untuk admin).</summary>
        public Task<List<ActivityLog>> GetAllLogsAsync(int limit = 100)
            => _db.ActivityLogs
                  .OrderByDescending(a => a.CreatedAt)
                  .Take(limit)
                  .ToListAsync();

        /// <summary>Ambil log berdasarkan user tertentu.</summary>
        public Task<List<ActivityLog>> GetLogsByUserAsync(int userId, int limit = 50)
            => _db.ActivityLogs
                  .Where(a => a.UserId == userId)
                  .OrderByDescending(a => a.CreatedAt)
                  .Take(limit)
                  .ToListAsync();

        /// <summary>Ambil log berdasarkan jenis aksi.</summary>
        public Task<List<ActivityLog>> GetLogsByActionAsync(string action, int limit = 50)
            => _db.ActivityLogs
                  .Where(a => a.Action == action)
                  .OrderByDescending(a => a.CreatedAt)
                  .Take(limit)
                  .ToListAsync();

        /// <summary>Statistik ringkas untuk admin dashboard.</summary>
        public async Task<(int totalLogs, int todayLogins, int todayInputs)> GetStatsAsync()
        {
            var today = DateTime.Today;
            var total = await _db.ActivityLogs.CountAsync();
            var logins = await _db.ActivityLogs
                .CountAsync(a => a.Action == ACTION_LOGIN && a.CreatedAt >= today);
            var inputs = await _db.ActivityLogs
                .CountAsync(a => a.Action == ACTION_INPUT_DATA && a.CreatedAt >= today);
            return (total, logins, inputs);
        }
    }
}

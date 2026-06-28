using Microsoft.EntityFrameworkCore;
using MonitoringBanjir.Data;
using MonitoringBanjir.Models;

namespace MonitoringBanjir.Services
{
    /// <summary>
    /// Service untuk CRUD data pengguna menggunakan SQLite (migrasi dari JSON).
    /// Mendukung 3 role: umum, petugas, admin.
    /// </summary>
    public class UserService
    {
        private readonly AppDbContext _db;

        public UserService(AppDbContext db)
        {
            _db = db;
        }

        // ── READ ─────────────────────────────────────────────────────

        /// <summary>Ambil semua user (sinkron, untuk kompatibilitas dengan kode lama).</summary>
        public List<User> GetAllUsers()
            => _db.Users.ToList();

        /// <summary>Ambil semua user secara async.</summary>
        public Task<List<User>> GetAllUsersAsync()
            => _db.Users.OrderBy(u => u.Role).ThenBy(u => u.Username).ToListAsync();

        /// <summary>Ambil user berdasarkan role.</summary>
        public Task<List<User>> GetUsersByRoleAsync(string role)
            => _db.Users.Where(u => u.Role == role).ToListAsync();

        /// <summary>Cari user berdasarkan username + password.</summary>
        public User? FindUser(string username, string password)
            => _db.Users.FirstOrDefault(u =>
                u.Username.ToLower() == username.ToLower() &&
                u.Password == password &&
                u.IsActive);

        /// <summary>Cek apakah username sudah dipakai.</summary>
        public bool UsernameExists(string username)
            => _db.Users.Any(u => u.Username.ToLower() == username.ToLower());

        /// <summary>Ambil jumlah user per role untuk statistik admin.</summary>
        public (int total, int umum, int petugas, int admin, int aktif) GetUserStats()
        {
            var users = _db.Users.ToList();
            return (
                users.Count,
                users.Count(u => u.Role == "umum"),
                users.Count(u => u.Role == "petugas"),
                users.Count(u => u.Role == "admin"),
                users.Count(u => u.IsActive)
            );
        }

        // ── CREATE ───────────────────────────────────────────────────

        /// <summary>Daftarkan user baru. Default role = "umum" (untuk register publik).</summary>
        public bool RegisterUser(User newUser)
        {
            if (UsernameExists(newUser.Username)) return false;
            _db.Users.Add(newUser);
            _db.SaveChanges();
            return true;
        }

        /// <summary>Admin buat akun petugas atau admin baru.</summary>
        public async Task<bool> CreateUserByAdminAsync(User newUser)
        {
            if (UsernameExists(newUser.Username)) return false;
            _db.Users.Add(newUser);
            await _db.SaveChangesAsync();
            return true;
        }

        // ── UPDATE ───────────────────────────────────────────────────

        /// <summary>Update status aktif/nonaktif user (hanya admin).</summary>
        public async Task<bool> SetUserActiveAsync(int userId, bool isActive)
        {
            var user = await _db.Users.FindAsync(userId);
            if (user == null) return false;
            user.IsActive = isActive;
            await _db.SaveChangesAsync();
            return true;
        }

        /// <summary>Update role user (hanya admin).</summary>
        public async Task<bool> UpdateUserRoleAsync(int userId, string newRole)
        {
            var user = await _db.Users.FindAsync(userId);
            if (user == null) return false;
            user.Role = newRole;
            await _db.SaveChangesAsync();
            return true;
        }

        /// <summary>Update waktu login terakhir.</summary>
        public void UpdateLastLogin(string username)
        {
            var user = _db.Users.FirstOrDefault(u => u.Username.ToLower() == username.ToLower());
            if (user != null)
            {
                user.LastLogin = DateTime.Now;
                _db.SaveChanges();
            }
        }

        /// <summary>Update deskripsi wajah NLP Gemini.</summary>
        public async Task UpdateFaceNlpDescriptionAsync(string username, string description)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == username.ToLower());
            if (user != null)
            {
                user.FaceNlpDescription = description;
                await _db.SaveChangesAsync();
            }
        }

        // ── DELETE ───────────────────────────────────────────────────
        
        /// <summary>
        /// Menghapus akun user beserta seluruh data relasi (FaceLabel dan ActivityLog) dari database cloud.
        /// Hanya diizinkan untuk menghapus user dengan role "umum" demi keamanan.
        /// </summary>
        public async Task<bool> DeleteUserAndAllDataAsync(int userId)
        {
            var user = await _db.Users.FindAsync(userId);
            if (user == null) return false;
            
            // Pengaman: Hanya izinkan menghapus user dengan role "umum"
            if (user.Role != "umum") return false;

            // 1. Hapus FaceLabel terkait
            var faceLabels = await _db.FaceLabels.Where(f => f.UserId == userId).ToListAsync();
            _db.FaceLabels.RemoveRange(faceLabels);

            // 2. Hapus ActivityLog terkait
            var logs = await _db.ActivityLogs.Where(l => l.UserId == userId).ToListAsync();
            _db.ActivityLogs.RemoveRange(logs);

            // 3. Hapus User utama
            _db.Users.Remove(user);

            await _db.SaveChangesAsync();
            return true;
        }

        /// <summary>Hapus user berdasarkan username (sinkron, kompatibilitas lama).</summary>
        public void DeleteUser(string username)
        {
            var user = _db.Users.FirstOrDefault(u => u.Username.ToLower() == username.ToLower());
            if (user != null)
            {
                _db.Users.Remove(user);
                _db.SaveChanges();
            }
        }

        /// <summary>Hapus semua user kecuali admin (factory reset).</summary>
        public void ClearAllUsers()
        {
            var nonAdmins = _db.Users.Where(u => u.Role != "admin").ToList();
            _db.Users.RemoveRange(nonAdmins);
            _db.SaveChanges();
        }

        /// <summary>Hapus SEMUA user termasuk admin (full factory reset).</summary>
        public void ClearAllUsersIncludingAdmin()
        {
            _db.Users.RemoveRange(_db.Users);
            _db.SaveChanges();
        }
    }
}
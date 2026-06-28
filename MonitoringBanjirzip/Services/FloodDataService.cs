using Microsoft.EntityFrameworkCore;
using MonitoringBanjir.Data;
using MonitoringBanjir.Models;

namespace MonitoringBanjir.Services
{
    /// <summary>
    /// Service untuk menyimpan dan mengambil data pembacaan sensor banjir.
    /// Digunakan oleh Petugas Lapangan (input) dan semua role (baca).
    /// </summary>
    public class FloodDataService
    {
        private readonly AppDbContext _db;

        public FloodDataService(AppDbContext db)
        {
            _db = db;
        }

        // ── READ ─────────────────────────────────────────────────────

        public async Task<List<FloodReading>> GetLatestReadingsAsync()
        {
            var readings = await _db.FloodReadings
                .OrderByDescending(f => f.RecordedAt)
                .ToListAsync();

            return readings
                .GroupBy(f => f.LocationName)
                .Select(g => g.First())
                .OrderBy(f => f.LocationName)
                .ToList();
        }

        /// <summary>Ambil semua pembacaan (historis) untuk admin / export.</summary>
        public Task<List<FloodReading>> GetAllReadingsAsync(int limit = 200)
            => _db.FloodReadings
                  .OrderByDescending(f => f.RecordedAt)
                  .Take(limit)
                  .ToListAsync();

        public async Task<List<FloodReading>> SearchByLocationAsync(string keyword)
        {
            var readings = await _db.FloodReadings
                  .Where(f => f.LocationName.ToLower().Contains(keyword.ToLower()) ||
                              f.District.ToLower().Contains(keyword.ToLower()))
                  .OrderByDescending(f => f.RecordedAt)
                  .ToListAsync();
                  
            return readings
                  .GroupBy(f => f.LocationName)
                  .Select(g => g.First())
                  .ToList();
        }

        /// <summary>Ambil riwayat input oleh petugas tertentu.</summary>
        public Task<List<FloodReading>> GetReadingsByPetugasAsync(int userId, int limit = 30)
            => _db.FloodReadings
                  .Where(f => f.InputByUserId == userId)
                  .OrderByDescending(f => f.RecordedAt)
                  .Take(limit)
                  .ToListAsync();

        /// <summary>Ambil semua nama lokasi unik (untuk dropdown Petugas).</summary>
        public Task<List<string>> GetLocationNamesAsync()
            => _db.FloodReadings
                  .Select(f => f.LocationName)
                  .Distinct()
                  .OrderBy(n => n)
                  .ToListAsync();

        // ── CREATE / UPDATE ──────────────────────────────────────────

        /// <summary>Simpan data baru dari petugas lapangan.</summary>
        public async Task<FloodReading> AddReadingAsync(FloodReading reading)
        {
            reading.RecordedAt = DateTime.Now;
            reading.RiskLabel  = ComputeRiskLabel(reading.WaterLevel);
            _db.FloodReadings.Add(reading);
            await _db.SaveChangesAsync();
            return reading;
        }

        /// <summary>Update data yang sudah ada (oleh petugas pemilik atau admin).</summary>
        public async Task<bool> UpdateReadingAsync(FloodReading updated)
        {
            var existing = await _db.FloodReadings.FindAsync(updated.Id);
            if (existing == null) return false;

            existing.WaterLevel   = updated.WaterLevel;
            existing.Rainfall     = updated.Rainfall;
            existing.FlowVelocity = updated.FlowVelocity;
            existing.Humidity     = updated.Humidity;
            existing.Temperature  = updated.Temperature;
            existing.RiskLabel    = ComputeRiskLabel(updated.WaterLevel);
            await _db.SaveChangesAsync();
            return true;
        }

        // ── DELETE ───────────────────────────────────────────────────

        public async Task<bool> DeleteReadingAsync(int id)
        {
            var reading = await _db.FloodReadings.FindAsync(id);
            if (reading == null) return false;
            _db.FloodReadings.Remove(reading);
            await _db.SaveChangesAsync();
            return true;
        }

        // ── HELPER ───────────────────────────────────────────────────

        /// <summary>
        /// Klasifikasi risiko sederhana berdasarkan tinggi air (cm).
        /// Nanti akan digantikan oleh output Fuzzy Logic Engine.
        /// AMAN < 100cm | WASPADA 100-180cm | SIAGA 180-250cm | BAHAYA > 250cm
        /// </summary>
        public static string ComputeRiskLabel(double waterLevelCm)
        {
            return waterLevelCm switch
            {
                >= 250 => "BAHAYA",
                >= 180 => "SIAGA",
                >= 100 => "WASPADA",
                _      => "AMAN"
            };
        }

        /// <summary>Seed data awal — beberapa lokasi di Makassar.</summary>
        public async Task SeedDemoDataAsync()
        {
            if (await _db.FloodReadings.AnyAsync()) return; // sudah ada data

            var locations = new[]
            {
                ("Pos Hulu Sungai Jeneberang", "Pallangga",     85.0,  5.0, 1.2, 75, 27),
                ("Pos Tengah Kota",             "Tamalate",     142.0, 12.0, 2.8, 80, 26),
                ("Pos Hilir Selatan",            "Mariso",      168.0, 18.0, 3.1, 82, 26),
                ("Pos Jembatan Baru",            "Rappocini",   195.0, 25.0, 3.8, 85, 25),
                ("Pos Bendungan Bili-Bili",      "Bontomarannu", 62.0,  2.0, 0.8, 70, 28),
            };

            foreach (var (loc, dist, wl, rain, flow, hum, temp) in locations)
            {
                _db.FloodReadings.Add(new FloodReading
                {
                    LocationName  = loc,
                    District      = dist,
                    WaterLevel    = wl,
                    Rainfall      = rain,
                    FlowVelocity  = flow,
                    Humidity      = hum,
                    Temperature   = temp,
                    Source        = "sensor",
                    RiskLabel     = ComputeRiskLabel(wl),
                    RecordedAt    = DateTime.Now.AddMinutes(-new Random().Next(5, 60))
                });
            }
            await _db.SaveChangesAsync();
        }
    }
}

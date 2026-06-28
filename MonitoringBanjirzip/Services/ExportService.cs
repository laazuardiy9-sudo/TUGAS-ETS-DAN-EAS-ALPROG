using System;
using System.IO;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MonitoringBanjir.Data;

namespace MonitoringBanjir.Services
{
    public class ExportService
    {
        private readonly AppDbContext _db;

        public ExportService(AppDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Meng-export seluruh data di SQLite ke file Excel (.xlsx) untuk keperluan analisis SPSS.
        /// </summary>
        /// <returns>Path lengkap lokasi file excel disimpan.</returns>
        public async Task<string> ExportDatabaseToExcelAsync()
        {
            // Ambil semua data
            var users = await _db.Users.ToListAsync();
            var readings = await _db.FloodReadings.OrderByDescending(f => f.RecordedAt).ToListAsync();
            var logs = await _db.ActivityLogs.OrderByDescending(l => l.CreatedAt).ToListAsync();

            using var workbook = new XLWorkbook();

            // === SHEET 1: SENSOR READINGS ===
            var sheet1 = workbook.Worksheets.Add("Data_Sensor_Banjir");
            sheet1.Cell(1, 1).Value = "ID";
            sheet1.Cell(1, 2).Value = "LocationName";
            sheet1.Cell(1, 3).Value = "District";
            sheet1.Cell(1, 4).Value = "WaterLevel_cm";
            sheet1.Cell(1, 5).Value = "Rainfall_mmh";
            sheet1.Cell(1, 6).Value = "RiskLabel";
            sheet1.Cell(1, 7).Value = "RecordedAt";

            for (int i = 0; i < readings.Count; i++)
            {
                var r = readings[i];
                sheet1.Cell(i + 2, 1).Value = r.Id;
                sheet1.Cell(i + 2, 2).Value = r.LocationName;
                sheet1.Cell(i + 2, 3).Value = r.District;
                sheet1.Cell(i + 2, 4).Value = r.WaterLevel;
                sheet1.Cell(i + 2, 5).Value = r.Rainfall;
                sheet1.Cell(i + 2, 6).Value = r.RiskLabel;
                sheet1.Cell(i + 2, 7).Value = r.RecordedAt.ToString("yyyy-MM-dd HH:mm:ss");
            }
            sheet1.Columns().AdjustToContents();

            // === SHEET 2: USERS ===
            var sheet2 = workbook.Worksheets.Add("Data_Pengguna");
            sheet2.Cell(1, 1).Value = "ID";
            sheet2.Cell(1, 2).Value = "Username";
            sheet2.Cell(1, 3).Value = "Role";
            sheet2.Cell(1, 4).Value = "FullName";

            for (int i = 0; i < users.Count; i++)
            {
                sheet2.Cell(i + 2, 1).Value = users[i].Id;
                sheet2.Cell(i + 2, 2).Value = users[i].Username;
                sheet2.Cell(i + 2, 3).Value = users[i].Role;
                sheet2.Cell(i + 2, 4).Value = users[i].FullName;
            }
            sheet2.Columns().AdjustToContents();

            // === SHEET 3: ACTIVITY LOGS ===
            var sheet3 = workbook.Worksheets.Add("Log_Aktivitas");
            sheet3.Cell(1, 1).Value = "ID";
            sheet3.Cell(1, 2).Value = "Username";
            sheet3.Cell(1, 3).Value = "ActionType";
            sheet3.Cell(1, 4).Value = "Description";
            sheet3.Cell(1, 5).Value = "Timestamp";

            for (int i = 0; i < logs.Count; i++)
            {
                sheet3.Cell(i + 2, 1).Value = logs[i].Id;
                sheet3.Cell(i + 2, 2).Value = logs[i].Username;
                sheet3.Cell(i + 2, 3).Value = logs[i].Action;
                sheet3.Cell(i + 2, 4).Value = logs[i].Detail;
                sheet3.Cell(i + 2, 5).Value = logs[i].CreatedAt.ToString("yyyy-MM-dd HH:mm:ss");
            }
            sheet3.Columns().AdjustToContents();

            // Simpan file ke Documents Folder Windows
            string docFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string fileName = $"Hidrowatch_Export_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            string filePath = Path.Combine(docFolder, fileName);

            workbook.SaveAs(filePath);

            return filePath;
        }
    }
}

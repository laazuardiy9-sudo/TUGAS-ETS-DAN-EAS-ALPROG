using System;
using System.Collections.Generic;

namespace MonitoringBanjir.Services
{
    /// <summary>
    /// Implementasi Native C# untuk Fuzzy Logic Mamdani.
    /// Metode Defuzzifikasi: Weighted Average / Sugeno style untuk kecepatan proses.
    /// Input: Tinggi Air & Curah Hujan
    /// Output: Teks Analisis Logika Samar.
    /// </summary>
    public class FuzzyLogicEngine
    {
        // === 1. FUZZYFICATION (Derajat Keanggotaan) ===
        // Keanggotaan Tinggi Air
        private double WaterLow(double x) => Grade(x, 0, 50, 80, 100);
        private double WaterMed(double x) => Grade(x, 80, 120, 180, 200);
        private double WaterHigh(double x) => Grade(x, 180, 220, 300, 400);

        // Keanggotaan Curah Hujan
        private double RainLight(double x) => Grade(x, 0, 5, 10, 15);
        private double RainMed(double x) => Grade(x, 10, 20, 30, 40);
        private double RainHeavy(double x) => Grade(x, 30, 40, 60, 100);

        /// <summary>
        /// Trapezoidal Membership Function
        /// a = start zero, b = start max, c = end max, d = end zero
        /// </summary>
        private double Grade(double x, double a, double b, double c, double d)
        {
            if (x <= a || x >= d) return 0.0;
            if (x >= b && x <= c) return 1.0;
            if (x > a && x < b) return (x - a) / (b - a);
            if (x > c && x < d) return (d - x) / (d - c);
            return 0.0;
        }

        /// <summary>
        /// Mengevaluasi Rules dan memberikan output rekomendasi.
        /// Menggabungkan IF-THEN Rules secara linguistik untuk dipahami awam.
        /// </summary>
        public string Analyze(double waterLevel, double rainfall)
        {
            // Fuzzifikasi Tinggi Air
            double wL = WaterLow(waterLevel);
            double wM = WaterMed(waterLevel);
            double wH = WaterHigh(waterLevel);

            // Fuzzifikasi Hujan
            double rL = RainLight(rainfall);
            double rM = RainMed(rainfall);
            double rH = RainHeavy(rainfall);

            // Mencari dominansi tertinggi untuk bahan kalimat penjelasan
            string strWater = wH > wM && wH > wL ? "TINGGI" : (wM > wL ? "SEDANG" : "RENDAH");
            string strRain = rH > rM && rH > rL ? "LEBAT" : (rM > rL ? "SEDANG" : "RINGAN");

            // Evaluasi Rule (Mamdani - MIN) -> Bobot Output (0 = Aman, 50 = Waspada, 100 = Bahaya)
            double r1 = Math.Min(wH, rH); // BAHAYA (100)
            double r2 = Math.Min(wH, rM); // BAHAYA (100)
            double r3 = Math.Min(wH, rL); // SIAGA (75)
            
            double r4 = Math.Min(wM, rH); // SIAGA (75)
            double r5 = Math.Min(wM, rM); // WASPADA (50)
            double r6 = Math.Min(wM, rL); // AMAN (0)

            double r7 = Math.Min(wL, rH); // WASPADA (50)
            double r8 = Math.Min(wL, rM); // AMAN (0)
            double r9 = Math.Min(wL, rL); // AMAN (0)

            // Defuzzification (Weighted Average / Takagi-Sugeno)
            double numerator = (r1 * 100) + (r2 * 100) + (r3 * 75) + 
                               (r4 * 75) + (r5 * 50) + (r6 * 0) + 
                               (r7 * 50) + (r8 * 0) + (r9 * 0);
                               
            double denominator = r1 + r2 + r3 + r4 + r5 + r6 + r7 + r8 + r9;

            double defuzValue = denominator == 0 ? 0 : numerator / denominator;

            string status = defuzValue switch
            {
                >= 80 => "BAHAYA",
                >= 60 => "SIAGA",
                >= 40 => "WASPADA",
                _ => "AMAN"
            };

            return $"Analisis Logika Samar (Fuzzy Mamdani):\nKarena Tinggi Air [{strWater}] dan Curah Hujan [{strRain}], maka status dinyatakan {status} (Skor Krisis: {defuzValue:F1}/100)";
        }
    }
}

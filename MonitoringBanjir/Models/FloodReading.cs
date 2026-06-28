namespace MonitoringBanjir.Models
{
    /// <summary>
    /// Data pembacaan sensor banjir — bisa dari petugas lapangan atau sensor otomatis (IoT).
    /// </summary>
    public class FloodReading
    {
        public int Id { get; set; }

        /// <summary>Nama lokasi / pos pantau</summary>
        public string LocationName { get; set; } = string.Empty;

        /// <summary>Kecamatan / kelurahan</summary>
        public string District { get; set; } = string.Empty;

        /// <summary>Tinggi air dalam cm</summary>
        public double WaterLevel { get; set; }

        /// <summary>Curah hujan mm/jam</summary>
        public double Rainfall { get; set; }

        /// <summary>Kecepatan aliran air m/s</summary>
        public double FlowVelocity { get; set; }

        /// <summary>Kelembaban udara %</summary>
        public double Humidity { get; set; }

        /// <summary>Suhu air °C</summary>
        public double Temperature { get; set; }

        /// <summary>Probabilitas banjir 0-100% (output Neural Network)</summary>
        public double? PredictedRisk { get; set; }

        /// <summary>Label risiko: AMAN | WASPADA | SIAGA | BAHAYA (output Fuzzy Logic)</summary>
        public string RiskLabel { get; set; } = "AMAN";

        /// <summary>Sumber data: "sensor" = otomatis, "petugas" = input manual</summary>
        public string Source { get; set; } = "sensor";

        /// <summary>Id petugas yang menginput (null jika dari sensor otomatis)</summary>
        public int? InputByUserId { get; set; }

        /// <summary>Username petugas yang menginput</summary>
        public string InputByUsername { get; set; } = string.Empty;

        public DateTime RecordedAt { get; set; } = DateTime.Now;

        // Helper property untuk warna status
        public string StatusColor => RiskLabel switch
        {
            "BAHAYA"  => "#FF3366",
            "SIAGA"   => "#FFD600",
            "WASPADA" => "#FF6B35",
            _         => "#00FF88"
        };

        public string StatusIcon => RiskLabel switch
        {
            "BAHAYA"  => "⚠",
            "SIAGA"   => "!",
            "WASPADA" => "~",
            _         => "✓"
        };
    }
}

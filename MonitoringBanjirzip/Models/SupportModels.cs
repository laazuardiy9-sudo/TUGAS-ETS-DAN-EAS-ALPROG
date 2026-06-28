namespace MonitoringBanjir.Models
{
    /// <summary>Mapping antara user dan indeks label wajah di model face recognition.</summary>
    public class FaceLabel
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;

        /// <summary>Indeks label di model OpenCV LBPH (0, 1, 2, ...)</summary>
        public int LabelIndex { get; set; }

        /// <summary>Path folder tempat sampel wajah disimpan</summary>
        public string FaceDataPath { get; set; } = string.Empty;

        /// <summary>Foto wajah asli dalam bentuk byte array untuk disimpan di database cloud</summary>
        public byte[] FacePhotoBytes { get; set; } = [];

        /// <summary>Jumlah sampel wajah yang sudah dilatih</summary>
        public int SampleCount { get; set; }

        public DateTime TrainedAt { get; set; } = DateTime.Now;
        public bool IsActive { get; set; } = true;
    }

    /// <summary>Riwayat peringatan / alert banjir yang dikirim sistem.</summary>
    public class AlertHistory
    {
        public int Id { get; set; }

        /// <summary>Level: AMAN | WASPADA | SIAGA | BAHAYA</summary>
        public string Level { get; set; } = string.Empty;

        public string LocationName { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public double WaterLevel { get; set; }
        public bool IsRead { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}

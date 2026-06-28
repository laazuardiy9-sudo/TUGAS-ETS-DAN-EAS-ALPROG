namespace MonitoringBanjir.Models
{
    /// <summary>
    /// Log aktivitas setiap pengguna — dicatat untuk keperluan monitoring admin.
    /// </summary>
    public class ActivityLog
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;

        /// <summary>
        /// Kode aksi: LOGIN | LOGOUT | VIEW_DATA | INPUT_DATA |
        ///            EDIT_DATA | DELETE_DATA | EXPORT | MANAGE_USER
        /// </summary>
        public string Action { get; set; } = string.Empty;

        /// <summary>Detail tambahan, misal: "Input WL=230cm di Pos Hulu"</summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>Identitas device / platform</summary>
        public string DeviceInfo { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Helper untuk tampilan
        public string ActionIcon => Action switch
        {
            "LOGIN"       => "🔑",
            "LOGOUT"      => "🚪",
            "VIEW_DATA"   => "👁",
            "INPUT_DATA"  => "📝",
            "EDIT_DATA"   => "✏",
            "DELETE_DATA" => "🗑",
            "EXPORT"      => "📤",
            "MANAGE_USER" => "👤",
            _             => "•"
        };

        public string ActionColorHex => Action switch
        {
            "LOGIN"       => "#00FF88",
            "LOGOUT"      => "#7B9BB5",
            "INPUT_DATA"  => "#00D4FF",
            "EDIT_DATA"   => "#FFD600",
            "DELETE_DATA" => "#FF3366",
            "EXPORT"      => "#FF6B35",
            "MANAGE_USER" => "#FF6B35",
            _             => "#7B9BB5"
        };

        public string FormattedTime => CreatedAt.ToString("HH:mm:ss");
        public string FormattedDate => CreatedAt.ToString("dd MMM yyyy");
    }
}

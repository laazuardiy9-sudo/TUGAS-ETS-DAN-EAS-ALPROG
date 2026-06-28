namespace MonitoringBanjir.Models
{
    /// <summary>
    /// Model data pengguna sistem MonitoringBanjir.
    /// Role: "umum" = masyarakat umum, "petugas" = petugas lapangan, "admin" = administrator
    /// </summary>
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;

        /// <summary>Nilai: "umum" | "petugas" | "admin"</summary>
        public string Role { get; set; } = "umum";

        public string Email { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? LastLogin { get; set; }
        public string? FaceNlpDescription { get; set; }

        // Helper properties (tidak disimpan ke DB, hanya untuk UI)
        public string RoleDisplayName => Role switch
        {
            "admin"   => "ADMINISTRATOR",
            "petugas" => "PETUGAS LAPANGAN",
            _         => "MASYARAKAT UMUM"
        };

        public string RoleIcon => Role switch
        {
            "admin"   => "👑",
            "petugas" => "🧑‍🚒",
            _         => "👤"
        };

        public string RoleColorHex => Role switch
        {
            "admin"   => "#FF6B35",
            "petugas" => "#00D4FF",
            _         => "#00FF88"
        };
    }
}
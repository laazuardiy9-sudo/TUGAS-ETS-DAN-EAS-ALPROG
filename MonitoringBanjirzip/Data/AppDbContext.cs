using Microsoft.EntityFrameworkCore;
using MonitoringBanjir.Models;

namespace MonitoringBanjir.Data
{
    /// <summary>
    /// EF Core DbContext untuk database SQLite MonitoringBanjir.
    /// Database disimpan di AppDataDirectory device (lokal).
    /// </summary>
    public class AppDbContext : DbContext
    {
        public DbSet<User> Users { get; set; }
        public DbSet<FloodReading> FloodReadings { get; set; }
        public DbSet<ActivityLog> ActivityLogs { get; set; }
        public DbSet<FaceLabel> FaceLabels { get; set; }
        public DbSet<AlertHistory> AlertHistories { get; set; }

        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // === User ===
            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(u => u.Id);
                entity.HasIndex(u => u.Username).IsUnique();
                entity.Property(u => u.Role).HasDefaultValue("umum");
                entity.Property(u => u.IsActive).HasDefaultValue(true);
                entity.Property(u => u.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

                // Ignore computed properties (tidak ada di kolom DB)
                entity.Ignore(u => u.RoleDisplayName);
                entity.Ignore(u => u.RoleIcon);
                entity.Ignore(u => u.RoleColorHex);
            });

            // === FloodReading ===
            modelBuilder.Entity<FloodReading>(entity =>
            {
                entity.HasKey(f => f.Id);
                entity.Property(f => f.RecordedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                entity.Property(f => f.Source).HasDefaultValue("sensor");
                entity.Property(f => f.RiskLabel).HasDefaultValue("AMAN");
                entity.Ignore(f => f.StatusColor);
                entity.Ignore(f => f.StatusIcon);
            });

            // === ActivityLog ===
            modelBuilder.Entity<ActivityLog>(entity =>
            {
                entity.HasKey(a => a.Id);
                entity.Property(a => a.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                entity.Ignore(a => a.ActionIcon);
                entity.Ignore(a => a.ActionColorHex);
                entity.Ignore(a => a.FormattedTime);
                entity.Ignore(a => a.FormattedDate);
            });

            // === FaceLabel ===
            modelBuilder.Entity<FaceLabel>(entity =>
            {
                entity.HasKey(f => f.Id);
                entity.Property(f => f.TrainedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                entity.Property(f => f.IsActive).HasDefaultValue(true);
            });

            // === AlertHistory ===
            modelBuilder.Entity<AlertHistory>(entity =>
            {
                entity.HasKey(a => a.Id);
                entity.Property(a => a.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                entity.Property(a => a.IsRead).HasDefaultValue(false);
            });

            // Seed data awal: akun admin default
            modelBuilder.Entity<User>().HasData(new User
            {
                Id = 1,
                Username = "admin",
                Password = "123123",
                Role = "admin",
                FullName = "Administrator",
                Email = "admin@hidrowatch.id",
                IsActive = true,
                CreatedAt = new DateTime(2026, 1, 1)
            });
        }
    }
}

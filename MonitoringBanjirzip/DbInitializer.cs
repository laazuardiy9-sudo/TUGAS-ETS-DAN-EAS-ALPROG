using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using MonitoringBanjir.Data;
using MonitoringBanjir.Services;

namespace MonitoringBanjir
{
    public static class DbInitializer
    {
        private static readonly TaskCompletionSource<bool> _tcs = new TaskCompletionSource<bool>();
        public static Task<bool> InitializationTask => _tcs.Task;
        public static bool IsInitialized => _tcs.Task.IsCompleted && _tcs.Task.Result;
        public static string ErrorMessage { get; private set; } = string.Empty;

        public static void Initialize(IServiceProvider services)
        {
            Task.Run(async () =>
            {
                try
                {
                    using var scope = services.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    
                    // Uji apakah tabel Users sudah ada di database.
                    // Supabase memiliki skema dan tabel internal bawaan, sehingga databaseCreator.HasTablesAsync()
                    // seringkali mengembalikan true padahal tabel aplikasi kita belum dibuat.
                    bool needToCreateTables = false;
                    try
                    {
                        // Mencoba query ke tabel Users
                        await db.Users.AnyAsync();
                    }
                    catch
                    {
                        // Jika gagal, berarti tabel Users (dan tabel aplikasi lainnya) belum dibuat
                        needToCreateTables = true;
                    }

                    if (needToCreateTables)
                    {
                        var databaseCreator = db.Database.GetService<IDatabaseCreator>() as RelationalDatabaseCreator;
                        
                        if (databaseCreator != null)
                        {
                            if (!await databaseCreator.ExistsAsync())
                                await databaseCreator.CreateAsync();
                            
                            // Paksa pembuatan tabel aplikasi
                            await databaseCreator.CreateTablesAsync();
                        }
                        else
                        {
                            await db.Database.EnsureCreatedAsync();
                        }
                    }

                    // Seed data awal jika kosong
                    var floodService = scope.ServiceProvider.GetRequiredService<FloodDataService>();
                    await floodService.SeedDemoDataAsync();

                    _tcs.SetResult(true);
                }
                catch (Exception ex)
                {
                    ErrorMessage = ex.Message + (ex.InnerException != null ? " -> " + ex.InnerException.Message : "");
                    System.Diagnostics.Debug.WriteLine($"[DB INIT ERROR]: {ex.Message}");
                    _tcs.TrySetResult(false);
                }
            });
        }
    }
}

// Tes koneksi database Supabase dari host computer
using Npgsql;

// Connection string: Simpan di secrets.json (di-exclude dari git!), jangan hardcode di sini!
var supabaseConn = "LIHAT_secrets.json_untuk_connection_string";

Console.WriteLine("Testing Supabase pooler connection...");
try
{
    using var conn = new NpgsqlConnection(supabaseConn);
    conn.Open();
    Console.WriteLine($"✅ SUPABASE OK! Server: {conn.ServerVersion}");
    
    using var cmd = conn.CreateCommand();
    cmd.CommandText = "SELECT current_database(), current_user, version()";
    using var reader = cmd.ExecuteReader();
    if (reader.Read())
    {
        Console.WriteLine($"   Database: {reader.GetString(0)}");
        Console.WriteLine($"   User: {reader.GetString(1)}");
        Console.WriteLine($"   Version: {reader.GetString(2)}");
    }
    conn.Close();
}
catch (Exception ex)
{
    Console.WriteLine($"❌ SUPABASE GAGAL: {ex.Message}");
    if (ex.InnerException != null)
        Console.WriteLine($"   Inner: {ex.InnerException.Message}");
}

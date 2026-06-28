using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        var _httpClient = new HttpClient();
        // API Key: Simpan di secrets.json, jangan hardcode di sini!
        string ApiKey = "LIHAT_secrets.json";
        string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-1.5-flash:generateContent";
        var message = "test";
        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[] { new { text = message } }
                }
            }
        };

        var url = $"{BaseUrl}?key={ApiKey}";
        var response = await _httpClient.PostAsJsonAsync(url, requestBody);
        Console.WriteLine($"Status Code: {response.StatusCode}");
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"Error Content: {error}");
        }
    }
}

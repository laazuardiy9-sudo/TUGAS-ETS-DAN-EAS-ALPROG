using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonitoringBanjir.Services;

public class GeminiChatService
{
    private readonly HttpClient _httpClient;
    // API Key dibaca dari secrets.json (file ini di-exclude dari git)
    // Salin secrets.example.json menjadi secrets.json dan isi API Key Anda
    private static readonly string ApiKey = LoadApiKey();
    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-flash-latest:generateContent";

    private static string LoadApiKey()
    {
        try
        {
            // Cari file secrets.json di direktori aplikasi atau direktori induknya
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "secrets.json"),
                Path.Combine(AppContext.BaseDirectory, "..", "secrets.json"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "secrets.json"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "secrets.json"),
            };

            foreach (var path in candidates)
            {
                var fullPath = Path.GetFullPath(path);
                if (File.Exists(fullPath))
                {
                    var json = File.ReadAllText(fullPath);
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("GeminiApiKey", out var keyEl))
                    {
                        var key = keyEl.GetString() ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(key))
                            return key;
                    }
                }
            }
        }
        catch
        {
            // Gagal baca file, kembalikan string kosong agar pesan error muncul
        }

        return string.Empty;
    }

    public GeminiChatService()
    {
        _httpClient = new HttpClient();
    }

    public async Task<string> SendMessageAsync(string message)
    {
        if (string.IsNullOrEmpty(ApiKey) || ApiKey == "YOUR_GEMINI_API_KEY_HERE")
        {
            return "Maaf, API Key Gemini belum diatur. Silakan masukkan API key Anda di GeminiChatService.cs.";
        }

        try
        {
            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = message }
                        }
                    }
                },
                systemInstruction = new
                {
                    parts = new[]
                    {
                        new { text = "Kamu adalah asisten virtual (chatbot) untuk aplikasi MonitoringBanjir bernama HIDROWATCH. Tugasmu adalah membantu masyarakat umum dengan memberikan informasi seputar banjir, panduan evakuasi, dan menjawab pertanyaan terkait fitur aplikasi ini. Gunakan bahasa Indonesia yang sopan, ramah, dan mudah dipahami." }
                    }
                }
            };

            var url = $"{BaseUrl}?key={ApiKey}";
            var response = await _httpClient.PostAsJsonAsync(url, requestBody);
            
            if (response.IsSuccessStatusCode)
            {
                var jsonResponse = await response.Content.ReadAsStringAsync();
                var geminiResponse = JsonSerializer.Deserialize<GeminiResponse>(jsonResponse);
                
                return geminiResponse?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text ?? "Maaf, saya tidak mengerti maksud Anda.";
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                return $"Gagal menghubungi AI. Status: {response.StatusCode}. Detail: {error}";
            }
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    public async Task<string> GenerateFaceDescriptionAsync(byte[] imageBytes)
    {
        if (string.IsNullOrEmpty(ApiKey) || ApiKey == "YOUR_GEMINI_API_KEY_HERE")
        {
            return "Maaf, API Key Gemini belum diatur.";
        }

        try
        {
            string base64Image = Convert.ToBase64String(imageBytes);
            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new object[]
                        {
                            new { text = "Analisis foto wajah ini untuk pendaftaran Face Recognition. Berikan deskripsi tekstual (NLP Face Profile) yang rinci namun sangat singkat mengenai ciri-ciri fisik wajah orang ini (seperti: bentuk wajah, gaya rambut, kacamata jika ada, dsb.). Tuliskan dalam Bahasa Indonesia dalam 2-3 kalimat saja. Jangan ada teks pengantar atau penutup, langsung tuliskan deskripsinya." },
                            new { inlineData = new { mimeType = "image/jpeg", data = base64Image } }
                        }
                    }
                }
            };

            var url = $"{BaseUrl}?key={ApiKey}";
            var response = await _httpClient.PostAsJsonAsync(url, requestBody);
            
            if (response.IsSuccessStatusCode)
            {
                var jsonResponse = await response.Content.ReadAsStringAsync();
                var geminiResponse = JsonSerializer.Deserialize<GeminiResponse>(jsonResponse);
                
                return geminiResponse?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text?.Trim() ?? "Wajah terdeteksi.";
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                return $"Gagal generate deskripsi. Status: {response.StatusCode}. Detail: {error}";
            }
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    public async Task<(bool success, double confidence, string explanation)> VerifyFaceNlpAsync(byte[] imageBytes, string storedNlpDescription)
    {
        if (string.IsNullOrEmpty(ApiKey) || ApiKey == "YOUR_GEMINI_API_KEY_HERE")
        {
            return (false, 0, "API Key Gemini belum diatur.");
        }

        try
        {
            string base64Image = Convert.ToBase64String(imageBytes);
            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new object[]
                        {
                            new { text = $"Tugas Anda adalah melakukan verifikasi wajah berbantuan NLP (Natural Language Processing). Bandingkan wajah pada foto terbaru ini dengan deskripsi wajah terdaftar berikut:\n\n\"{storedNlpDescription}\"\n\nInstruksi:\n1. Abaikan perbedaan latar belakang (background), bayangan, atau pencahayaan.\n2. Fokus hanya pada fitur wajah orang tersebut.\n3. Apakah wajah pada foto ini adalah orang yang sama dengan deskripsi terdaftar?\n4. Berikan respons dalam format JSON mentah (tanpa markdown, tanpa ```json) seperti ini:\n{{\"match\": true, \"confidence\": 95, \"explanation\": \"Alasan singkat kenapa cocok/tidak cocok\"}}" },
                            new { inlineData = new { mimeType = "image/jpeg", data = base64Image } }
                        }
                    }
                }
            };

            var url = $"{BaseUrl}?key={ApiKey}";
            var response = await _httpClient.PostAsJsonAsync(url, requestBody);
            
            if (response.IsSuccessStatusCode)
            {
                var jsonResponse = await response.Content.ReadAsStringAsync();
                var geminiResponse = JsonSerializer.Deserialize<GeminiResponse>(jsonResponse);
                
                string responseText = geminiResponse?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text?.Trim() ?? "";
                
                // Bersihkan penanda markdown jika ada
                if (responseText.StartsWith("```json"))
                    responseText = responseText.Replace("```json", "").Replace("```", "").Trim();
                else if (responseText.StartsWith("```"))
                    responseText = responseText.Replace("```", "").Trim();

                try
                {
                    using var doc = JsonDocument.Parse(responseText);
                    var root = doc.RootElement;
                    bool match = root.GetProperty("match").GetBoolean();
                    double confidence = root.GetProperty("confidence").GetDouble();
                    string explanation = root.GetProperty("explanation").GetString() ?? "";
                    return (match, confidence, explanation);
                }
                catch
                {
                    // Fallback parsing manual jika JSON tidak valid
                    bool match = responseText.ToLower().Contains("true") || responseText.ToLower().Contains("cocok");
                    double confidence = match ? 85.0 : 0.0;
                    return (match, confidence, responseText);
                }
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                return (false, 0, $"Gagal menghubungi Gemini. Status: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            return (false, 0, $"Error: {ex.Message}");
        }
    }
}

// Model untuk deserialisasi respons Gemini API
public class GeminiResponse
{
    [JsonPropertyName("candidates")]
    public List<Candidate>? Candidates { get; set; }
}

public class Candidate
{
    [JsonPropertyName("content")]
    public Content? Content { get; set; }
}

public class Content
{
    [JsonPropertyName("parts")]
    public List<Part>? Parts { get; set; }
}

public class Part
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }
}

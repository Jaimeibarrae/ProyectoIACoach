using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace CyclingCoach.Infrastructure.Ollama;

public class OllamaOptions
{
    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";
    public string? Model { get; set; }
    /// <summary>Tiempo máximo para consultas rápidas (estado, modelos).</summary>
    public int TimeoutSeconds { get; set; } = 5;
    /// <summary>Tiempo máximo para una respuesta de chat (un modelo local puede tardar).</summary>
    public int ChatTimeoutSeconds { get; set; } = 180;
}

public record OllamaStatus(bool Available, string? Version, long LatencyMs, string? Error);
public record ChatMsg(string Role, string Content);
public record ChatResult(bool Ok, string? Content, string? Error);
public record OllamaModel(string Name, long SizeBytes, DateTime? ModifiedAt);

/// <summary>Cliente mínimo de la API REST de Ollama. Nunca lanza: la app debe funcionar sin Ollama.</summary>
public class OllamaClient(HttpClient http, OllamaOptions opts)
{
    CancellationTokenSource Timeout(CancellationToken ct, int seconds)
    {
        var c = CancellationTokenSource.CreateLinkedTokenSource(ct);
        c.CancelAfter(TimeSpan.FromSeconds(seconds));
        return c;
    }

    /// <summary>Envía una conversación a /api/chat sin streaming. Nunca lanza: devuelve Ok=false con un mensaje legible.</summary>
    public async Task<ChatResult> ChatAsync(string model, IReadOnlyList<ChatMsg> messages, double temperature, CancellationToken ct = default)
    {
        using var cts = Timeout(ct, opts.ChatTimeoutSeconds);
        try
        {
            var body = new { model, messages = messages.Select(m => new { role = m.Role, content = m.Content }), stream = false, think = false, options = new { temperature } };
            using var res = await http.PostAsJsonAsync("/api/chat", body, cts.Token);
            if (!res.IsSuccessStatusCode)
            {
                var detail = await res.Content.ReadAsStringAsync(cts.Token);
                return new(false, null, res.StatusCode == System.Net.HttpStatusCode.NotFound ? $"El modelo '{model}' no está instalado en Ollama." : $"Ollama respondió {(int)res.StatusCode}: {Trim(detail)}");
            }
            var r = await res.Content.ReadFromJsonAsync<ChatDto>(cts.Token);
            var text = r?.Message?.Content?.Trim();
            return string.IsNullOrEmpty(text) ? new(false, null, "El modelo devolvió una respuesta vacía.") : new(true, text, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(false, null, Describe(ex)); }
    }

    static string Trim(string s) => s.Length > 200 ? s[..200] + "…" : s;
    public async Task<OllamaStatus> GetStatusAsync(CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        using var cts = Timeout(ct, opts.TimeoutSeconds);
        try
        {
            var v = await http.GetFromJsonAsync<VersionDto>("/api/version", cts.Token);
            return new(true, v?.Version, sw.ElapsedMilliseconds, null);
        }
        catch (Exception ex) { return new(false, null, sw.ElapsedMilliseconds, Describe(ex)); }
    }

    public async Task<IReadOnlyList<OllamaModel>> GetModelsAsync(CancellationToken ct = default)
    {
        using var cts = Timeout(ct, opts.TimeoutSeconds);
        var r = await http.GetFromJsonAsync<TagsDto>("/api/tags", cts.Token);
        return r?.Models.Select(m => new OllamaModel(m.Name, m.Size, m.ModifiedAt)).ToList() ?? [];
    }

    static string Describe(Exception ex) => ex switch
    {
        OperationCanceledException => "Tiempo de espera agotado al contactar con Ollama.",
        HttpRequestException => "No se pudo conectar con Ollama. ¿Está iniciado (ollama serve)?",
        _ => ex.Message
    };

    record ChatDto([property: JsonPropertyName("message")] ChatMessageDto? Message);
    record ChatMessageDto([property: JsonPropertyName("content")] string? Content);
    record VersionDto([property: JsonPropertyName("version")] string Version);
    record TagsDto([property: JsonPropertyName("models")] List<TagModel> Models);
    record TagModel(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("size")] long Size,
        [property: JsonPropertyName("modified_at")] DateTime? ModifiedAt);
}

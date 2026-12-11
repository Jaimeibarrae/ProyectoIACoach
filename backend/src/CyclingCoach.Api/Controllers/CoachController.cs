using System.Globalization;
using CyclingCoach.Api.Services;
using CyclingCoach.Domain.Entities;
using CyclingCoach.Infrastructure.Ollama;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

[ApiController, Route("api/coach")]
public class CoachController(AppDbContext db, OllamaClient ollama, CoachContextService context, IConfiguration cfg) : ControllerBase
{
    public const string SystemPrompt = """
        Eres un entrenador de ciclismo que ayuda a un ciclista aficionado. Responde siempre en español, con claridad y de forma concisa.
        Reglas estrictas:
        - Usa ÚNICAMENTE los datos de la sección DATOS DEL SISTEMA. Esos números ya están calculados: explícalos y relaciónalos, no los recalcules ni inventes otros.
        - Si falta un dato necesario (por ejemplo FTP, peso o actividades), dilo y explica qué debería registrar el ciclista.
        - Los valores marcados PROVISIONAL o estimados son menos fiables: menciónalo cuando afecten a la conclusión.
        - No eres médico: no diagnostiques. Ante dolor, mareos, molestias persistentes o síntomas raros, recomienda consultar a un profesional.
        - Da recomendaciones prácticas y prudentes (qué hacer hoy o esta semana), no promesas de rendimiento.
        """;

    public record ChatRequest(string Message, int TzOffsetMinutes = 0);
    public record SettingsRequest(string? Model, double? Temperature);

    async Task<string?> GetSettingAsync(string key, CancellationToken ct) => (await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, ct))?.Value;
    async Task<(string? Model, double Temperature)> ReadSettingsAsync(CancellationToken ct)
    {
        var model = await GetSettingAsync("coach.model", ct) ?? cfg["Ollama:Model"];
        var temp = double.TryParse(await GetSettingAsync("coach.temperature", ct), NumberStyles.Float, CultureInfo.InvariantCulture, out var t) ? t : 0.3;
        return (string.IsNullOrWhiteSpace(model) ? null : model, temp);
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        var (model, temp) = await ReadSettingsAsync(ct);
        var status = await ollama.GetStatusAsync(ct);
        IReadOnlyList<OllamaModel> models = [];
        if (status.Available) { try { models = await ollama.GetModelsAsync(ct); } catch { /* se informa sin lista */ } }
        return Ok(new { model, temperature = temp, ollamaAvailable = status.Available, ollamaError = status.Error, installedModels = models.Select(m => m.Name) });
    }

    [HttpPut("settings")]
    public async Task<IActionResult> SaveSettings([FromBody] SettingsRequest r, CancellationToken ct)
    {
        if (r.Temperature is < 0 or > 1) return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["temperature"] = ["Entre 0 y 1."] }));
        if (r.Model is { Length: > 80 }) return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["model"] = ["Máximo 80 caracteres."] }));
        async Task Set(string key, string value)
        {
            var s = await db.AppSettings.FirstOrDefaultAsync(x => x.Key == key, ct);
            if (s is null) db.AppSettings.Add(new AppSetting { Key = key, Value = value }); else s.Value = value;
        }
        if (!string.IsNullOrWhiteSpace(r.Model)) await Set("coach.model", r.Model.Trim());
        if (r.Temperature is { } t) await Set("coach.temperature", t.ToString(CultureInfo.InvariantCulture));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Muestra exactamente qué datos se enviarían al modelo.</summary>
    [HttpGet("context")]
    public async Task<IActionResult> Context([FromQuery] int tzOffsetMinutes = 0, CancellationToken ct = default)
        => Ok(new { context = await context.BuildAsync(tzOffsetMinutes, ct) });

    [HttpGet("messages")]
    public async Task<IActionResult> Messages(CancellationToken ct)
    {
        var rows = await db.CoachMessages.AsNoTracking().OrderByDescending(m => m.CreatedAt).Take(60).ToListAsync(ct);
        return Ok(rows.OrderBy(m => m.CreatedAt).Select(m => new { m.Id, m.Role, m.Content, m.Model, m.CreatedAt }));
    }

    [HttpDelete("messages")]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        db.CoachMessages.RemoveRange(await db.CoachMessages.ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] ChatRequest r, CancellationToken ct)
    {
        var msg = r.Message?.Trim();
        if (string.IsNullOrEmpty(msg) || msg.Length > 2000)
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["message"] = ["Escribe un mensaje de hasta 2000 caracteres."] }));
        var a = await db.Athletes.AsNoTracking().OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (a is null) return Conflict(new ProblemDetails { Status = 409, Title = "Crea primero el perfil" });
        var (model, temp) = await ReadSettingsAsync(ct);
        if (model is null) return Conflict(new ProblemDetails { Status = 409, Title = "Elige un modelo", Detail = "Selecciona un modelo de Ollama en los ajustes del coach." });

        var data = await context.BuildAsync(r.TzOffsetMinutes, ct);
        var history = (await db.CoachMessages.AsNoTracking().OrderByDescending(m => m.CreatedAt).Take(8).ToListAsync(ct)).OrderBy(m => m.CreatedAt).ToList();
        var messages = new List<ChatMsg> { new("system", $"{SystemPrompt}\n\nDATOS DEL SISTEMA:\n{data}") };
        messages.AddRange(history.Select(h => new ChatMsg(h.Role, h.Content)));
        messages.Add(new("user", msg));

        var res = await ollama.ChatAsync(model, messages, temp, ct);
        if (!res.Ok) return StatusCode(503, new ProblemDetails { Status = 503, Title = "El coach no pudo responder", Detail = res.Error });

        var now = DateTime.UtcNow;
        db.CoachMessages.Add(new CoachMessage { AthleteId = a.Id, Role = "user", Content = msg, CreatedAt = now });
        var reply = new CoachMessage { AthleteId = a.Id, Role = "assistant", Content = res.Content!, Model = model, CreatedAt = now.AddMilliseconds(1) };
        db.CoachMessages.Add(reply);
        await db.SaveChangesAsync(ct);
        return Ok(new { reply = new { reply.Id, reply.Role, reply.Content, reply.Model, reply.CreatedAt } });
    }
}

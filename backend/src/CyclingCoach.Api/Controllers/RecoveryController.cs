using System.Text.Json;
using CyclingCoach.Api.Services;
using CyclingCoach.Domain.Entities;
using CyclingCoach.Domain.Planning;
using CyclingCoach.Domain.Recovery;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

[ApiController, Route("api/recovery")]
public class RecoveryController(AppDbContext db, RecoveryService recovery) : ControllerBase
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public record EntryRequest(double? SleepHours, int? SleepQuality, int? Fatigue, int? Stress, int? Soreness, int? RestingHr, string? Notes);

    [HttpGet("entries")]
    public async Task<IActionResult> Entries([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 400) return BadRequest(new ProblemDetails { Status = 400, Title = "Rango no válido" });
        var rows = await db.WellnessEntries.AsNoTracking().Where(e => e.Date >= from && e.Date <= to).OrderBy(e => e.Date).ToListAsync(ct);
        return Ok(rows.Select(e => new { e.Date, e.SleepHours, e.SleepQuality, e.Fatigue, e.Stress, e.Soreness, e.RestingHr, e.Notes }));
    }

    /// <summary>Crea o reemplaza el registro de un día (es un autoinforme diario, no un historial inmutable).</summary>
    [HttpPut("entries/{date}")]
    public async Task<IActionResult> Upsert(DateOnly date, [FromBody] EntryRequest r, CancellationToken ct)
    {
        var a = await db.Athletes.OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (a is null) return Conflict(new ProblemDetails { Status = 409, Title = "Crea primero el perfil" });

        var errors = new Dictionary<string, string[]>();
        if (date > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))) errors["date"] = ["No puede ser futura."];
        if (r.SleepHours is < 0 or > 16) errors["sleepHours"] = ["Entre 0 y 16 horas."];
        foreach (var (k, v) in new[] { ("sleepQuality", r.SleepQuality), ("fatigue", r.Fatigue), ("stress", r.Stress), ("soreness", r.Soreness) })
            if (v is < 1 or > 5) errors[k] = ["Entre 1 y 5."];
        if (r.RestingHr is < 25 or > 130) errors["restingHr"] = ["Entre 25 y 130 lpm."];
        if (r.Notes is { Length: > 500 }) errors["notes"] = ["Máximo 500 caracteres."];
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (r.SleepHours is null && r.SleepQuality is null && r.Fatigue is null && r.Stress is null && r.Soreness is null && r.RestingHr is null && string.IsNullOrWhiteSpace(r.Notes))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Registro vacío", Detail = "Rellena al menos un campo." });

        var e = await db.WellnessEntries.FirstOrDefaultAsync(x => x.AthleteId == a.Id && x.Date == date, ct);
        if (e is null) { e = new WellnessEntry { AthleteId = a.Id, Date = date }; db.WellnessEntries.Add(e); }
        e.SleepHours = r.SleepHours; e.SleepQuality = r.SleepQuality; e.Fatigue = r.Fatigue; e.Stress = r.Stress; e.Soreness = r.Soreness;
        e.RestingHr = r.RestingHr; e.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim(); e.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("entries/{date}")]
    public async Task<IActionResult> Delete(DateOnly date, CancellationToken ct)
    {
        var e = await db.WellnessEntries.FirstOrDefaultAsync(x => x.Date == date, ct);
        if (e is null) return NotFound();
        db.WellnessEntries.Remove(e);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("assessment")]
    public async Task<IActionResult> Assessment([FromQuery] int tzOffsetMinutes = 0, CancellationToken ct = default)
    {
        var r = await recovery.EvaluateAsync(tzOffsetMinutes, ct);
        return Ok(new { level = r.Level, flags = r.Flags, suggestion = r.Suggestion, hasRecentWellness = r.HasRecentWellness, disclaimer = "Orientación basada en reglas simples sobre tus datos; no sustituye a un profesional sanitario." });
    }

    /// <summary>Aplica la sugerencia a la próxima sesión (hoy o los 2 días siguientes). Solo actúa si el estado es ámbar o rojo.</summary>
    [HttpPost("adapt")]
    public async Task<IActionResult> Adapt([FromQuery] int tzOffsetMinutes = 0, CancellationToken ct = default)
    {
        var r = await recovery.EvaluateAsync(tzOffsetMinutes, ct);
        if (r.Level is not (ReadinessLevel.Amber or ReadinessLevel.Red))
            return Ok(new { changed = false, message = "No hace falta adaptar nada: no hay señales de fatiga." });

        var today = AnalysisService.LocalToday(tzOffsetMinutes);
        var w = await db.PlannedWorkouts.Where(x => x.Date >= today && x.Date <= today.AddDays(2) && !x.Skipped && x.Type != WorkoutType.Rest).OrderBy(x => x.Date).FirstOrDefaultAsync(ct);
        if (w is null) return Ok(new { changed = false, message = "No hay ninguna sesión planificada en los próximos 3 días." });

        var steps = JsonSerializer.Deserialize<List<WorkoutStep>>(w.StepsJson, Json) ?? [];
        var minutes = Math.Max(WorkoutBuilder.TotalSeconds(steps) / 60, 30);
        var before = $"{w.Name} ({w.Type}, {minutes} min)";
        var hard = w.Type is WorkoutType.Tempo or WorkoutType.SweetSpot or WorkoutType.Threshold or WorkoutType.Vo2Max or WorkoutType.Race;

        if (r.Level == ReadinessLevel.Red) { w.Type = WorkoutType.Recovery; minutes = Math.Min(minutes, 45); w.Name = "Recuperación (adaptada)"; }
        else if (hard) { w.Type = WorkoutType.Endurance; minutes = Math.Max((int)(minutes * 0.8), 30); w.Name = "Resistencia suave (adaptada)"; }
        else { minutes = Math.Max((int)(minutes * 0.8), 30); w.Name += " (acortada)"; }
        w.StepsJson = JsonSerializer.Serialize(WorkoutBuilder.Build(w.Type, minutes), Json);
        w.Description = $"Adaptada por señales de fatiga. Original: {before}.";
        await db.SaveChangesAsync(ct);
        return Ok(new { changed = true, message = $"Sesión del {w.Date:dd/MM} adaptada. Antes: {before}.", workoutId = w.Id });
    }
}

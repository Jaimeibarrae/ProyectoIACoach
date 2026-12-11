using CyclingCoach.Domain.Entities;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

/// <summary>Perfil del ciclista (aplicación de un solo atleta) y su historial de métricas.</summary>
[ApiController, Route("api/athlete")]
public class AthleteController(AppDbContext db) : ControllerBase
{
    static readonly string[] Disciplines = ["road", "mtb", "gravel", "track", "triathlon"];
    static readonly string[] Levels = ["beginner", "intermediate", "advanced", "elite"];
    static readonly string[] Methods = ["manual", "test20", "ramp", "estimated", "imported"];

    // Rangos fisiológicamente plausibles por tipo de métrica.
    static readonly Dictionary<MetricType, (decimal Min, decimal Max)> Ranges = new()
    {
        [MetricType.FtpWatts] = (50, 600),
        [MetricType.WeightKg] = (30, 200),
        [MetricType.MaxHeartRate] = (120, 230),
        [MetricType.ThresholdHeartRate] = (100, 220),
        [MetricType.MaxPowerWatts] = (100, 2500),
    };

    public record ProfileRequest(string Name, DateOnly? BirthDate, int? HeightCm, string? Sex, string? Discipline, string? ExperienceLevel);
    public record MetricRequest(MetricType Type, decimal Value, DateOnly? EffectiveDate, string Method, bool IsProvisional, string? Notes);
    public record MetricDto(Guid Id, MetricType Type, decimal Value, DateOnly EffectiveDate, string Method, bool IsProvisional, string? Notes);

    static MetricDto ToDto(AthleteMetric m) => new(m.Id, m.Type, m.Value, m.EffectiveDate, m.Method, m.IsProvisional, m.Notes);

    /// <summary>Perfil con la métrica vigente (la más reciente) de cada tipo. 404 si aún no existe perfil.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var a = await db.Athletes.AsNoTracking().OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (a is null) return NotFound(new ProblemDetails { Status = 404, Title = "Aún no hay perfil", Detail = "Crea el perfil con PUT /api/athlete." });

        var all = await db.AthleteMetrics.AsNoTracking().Where(m => m.AthleteId == a.Id).ToListAsync(ct);
        var current = all.GroupBy(m => m.Type)
            .Select(g => g.OrderByDescending(m => m.EffectiveDate).ThenByDescending(m => m.RecordedAt).First())
            .Select(ToDto).ToList();

        return Ok(new { a.Id, a.Name, a.BirthDate, a.HeightCm, a.Sex, a.Discipline, a.ExperienceLevel, a.IsDemo, a.UpdatedAt, currentMetrics = current });
    }

    /// <summary>Crea el perfil o actualiza sus datos estables. No toca las métricas.</summary>
    [HttpPut]
    public async Task<IActionResult> Upsert([FromBody] ProfileRequest r, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 120) errors["name"] = ["Obligatorio, máximo 120 caracteres."];
        if (r.HeightCm is < 100 or > 230) errors["heightCm"] = ["Debe estar entre 100 y 230 cm."];
        if (r.BirthDate is { } b && (b > DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-10) || b < new DateOnly(1900, 1, 1))) errors["birthDate"] = ["Fecha no válida."];
        if (r.Discipline is not null && !Disciplines.Contains(r.Discipline)) errors["discipline"] = [$"Valores: {string.Join(", ", Disciplines)}."];
        if (r.ExperienceLevel is not null && !Levels.Contains(r.ExperienceLevel)) errors["experienceLevel"] = [$"Valores: {string.Join(", ", Levels)}."];
        if (r.Sex is { Length: > 20 }) errors["sex"] = ["Máximo 20 caracteres."];
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));

        var a = await db.Athletes.OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        var created = a is null;
        a ??= db.Athletes.Add(new Athlete { Name = r.Name.Trim() }).Entity;

        a.Name = r.Name.Trim();
        a.BirthDate = r.BirthDate;
        a.HeightCm = r.HeightCm;
        a.Sex = string.IsNullOrWhiteSpace(r.Sex) ? null : r.Sex.Trim();
        a.Discipline = r.Discipline ?? a.Discipline;
        a.ExperienceLevel = r.ExperienceLevel ?? a.ExperienceLevel;
        a.IsDemo = false;               // al guardar datos reales deja de ser perfil demo
        a.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return created ? CreatedAtAction(nameof(Get), new { a.Id }) : NoContent();
    }

    /// <summary>Historial de una métrica (o todas), más reciente primero.</summary>
    [HttpGet("metrics")]
    public async Task<IActionResult> Metrics([FromQuery] MetricType? type, CancellationToken ct)
    {
        var q = db.AthleteMetrics.AsNoTracking().AsQueryable();
        if (type is not null) q = q.Where(m => m.Type == type);
        var rows = await q.OrderByDescending(m => m.EffectiveDate).ThenByDescending(m => m.RecordedAt).Take(500).ToListAsync(ct);
        return Ok(rows.Select(ToDto));
    }

    /// <summary>Añade un valor al historial. Nunca modifica registros anteriores.</summary>
    [HttpPost("metrics")]
    public async Task<IActionResult> AddMetric([FromBody] MetricRequest r, CancellationToken ct)
    {
        var a = await db.Athletes.OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (a is null) return Conflict(new ProblemDetails { Status = 409, Title = "Crea primero el perfil", Detail = "Usa PUT /api/athlete antes de registrar métricas." });

        var errors = new Dictionary<string, string[]>();
        if (!Enum.IsDefined(r.Type)) errors["type"] = ["Tipo de métrica desconocido."];
        else if (Ranges[r.Type] is var (min, max) && (r.Value < min || r.Value > max)) errors["value"] = [$"Debe estar entre {min} y {max}."];
        if (!Methods.Contains(r.Method)) errors["method"] = [$"Valores: {string.Join(", ", Methods)}."];
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (r.EffectiveDate is { } d && d > today) errors["effectiveDate"] = ["No puede ser futura."];
        if (r.Notes is { Length: > 500 }) errors["notes"] = ["Máximo 500 caracteres."];
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));

        var m = new AthleteMetric
        {
            AthleteId = a.Id, Type = r.Type, Value = r.Value, EffectiveDate = r.EffectiveDate ?? today,
            Method = r.Method, IsProvisional = r.IsProvisional, Notes = r.Notes
        };
        db.AthleteMetrics.Add(m);
        a.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Metrics), new { type = m.Type }, ToDto(m));
    }
}

using CyclingCoach.Domain.Analysis;
using CyclingCoach.Domain.Entities;
using CyclingCoach.Infrastructure.Import;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

/// <summary>FTP vigente en una fecha: el último valor con fecha efectiva ≤ la fecha de la actividad.</summary>
public class FtpTimeline(List<(DateOnly Date, decimal Value)> points)
{
    public static async Task<FtpTimeline> LoadAsync(AppDbContext db, Guid athleteId, CancellationToken ct)
    {
        var rows = await db.AthleteMetrics.AsNoTracking().Where(m => m.AthleteId == athleteId && m.Type == MetricType.FtpWatts)
            .OrderBy(m => m.EffectiveDate).ThenBy(m => m.RecordedAt).Select(m => new { m.EffectiveDate, m.Value }).ToListAsync(ct);
        return new(rows.Select(r => (r.EffectiveDate, r.Value)).ToList());
    }
    public decimal? At(DateOnly d) => points.LastOrDefault(p => p.Date <= d) is { Value: > 0 } p ? p.Value : null;
}

[ApiController, Route("api/analysis")]
public class AnalysisController(AppDbContext db, CyclingCoach.Api.Services.AnalysisService analysis) : ControllerBase
{
    /// <summary>Carga de entrenamiento (TSS, CTL, ATL, TSB) y resumen semanal. El día se toma en hora local del cliente.</summary>
    [HttpGet("load")]
    public async Task<IActionResult> Load([FromQuery] int days = 90, [FromQuery] int tzOffsetMinutes = 0, CancellationToken ct = default)
        => Ok(await analysis.LoadAsync(days, tzOffsetMinutes, ct));

    /// <summary>Mejores esfuerzos de potencia (5 s a 60 min) en los últimos N días.</summary>
    [HttpGet("power-curve")]
    public async Task<IActionResult> PowerCurve([FromQuery] int days = 90, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 7, 3650);
        await analysis.BackfillAsync(ct);
        var since = DateTime.UtcNow.AddDays(-days);
        var acts = await db.Activities.AsNoTracking().Where(a => a.StartTimeUtc >= since && a.BestEffortsJson != null)
            .Select(a => new { a.Id, a.Name, a.StartTimeUtc, a.BestEffortsJson }).ToListAsync(ct);

        var best = new Dictionary<int, (double W, Guid Id, string Name, DateTime Date, int Start)>();
        foreach (var a in acts)
            foreach (var e in System.Text.Json.JsonSerializer.Deserialize<List<ActivitySummary.BestEffortDto>>(a.BestEffortsJson!, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? [])
                if (!best.TryGetValue(e.Seconds, out var cur) || e.Watts > cur.W)
                    best[e.Seconds] = (e.Watts, a.Id, a.Name, a.StartTimeUtc, e.StartSecond);
        var best20 = best.TryGetValue(1200, out var b20) ? b20 : default((double W, Guid Id, string Name, DateTime Date, int Start)?);
        return Ok(new
        {
            days, activitiesAnalyzed = acts.Count,
            ftpSuggestion = best20 is { } x && FtpEstimator.FromBest20Min(x.W) is { } f ? new { watts = f, basis = "95 % de tu mejor media de 20 min", best20MinWatts = Math.Round(x.W, 0), activityId = x.Id, date = x.Date } : null,
            points = best.OrderBy(k => k.Key).Select(k => new { seconds = k.Key, watts = Math.Round(k.Value.W, 0), activityId = k.Value.Id, activityName = k.Value.Name, date = k.Value.Date, startSecond = k.Value.Start }),
        });
    }
}

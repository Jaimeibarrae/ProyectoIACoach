using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

/// <summary>Línea de tiempo unificada: actividades importadas y registros de métricas, más reciente primero.</summary>
[ApiController, Route("api/history")]
public class HistoryController(AppDbContext db) : ControllerBase
{
    /// <param name="kind">activity | metric | vacío (ambos)</param>
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? kind, [FromQuery] int take = 200, CancellationToken ct = default)
    {
        if (kind is not (null or "" or "activity" or "metric"))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Filtro no válido", Detail = "kind debe ser 'activity', 'metric' o vacío." });
        take = Math.Clamp(take, 1, 500);

        var items = new List<HistoryItem>();
        if (kind is null or "" or "activity")
        {
            var acts = await db.Activities.AsNoTracking().OrderByDescending(a => a.StartTimeUtc).Take(take)
                .Select(a => new { a.Id, a.Name, a.StartTimeUtc, a.DurationSeconds, a.DistanceMeters, a.AvgPowerWatts }).ToListAsync(ct);
            items.AddRange(acts.Select(a => new HistoryItem("activity", a.StartTimeUtc, a.Id,
                new { a.Name, a.DurationSeconds, a.DistanceMeters, a.AvgPowerWatts }, null)));
        }
        if (kind is null or "" or "metric")
        {
            var ms = await db.AthleteMetrics.AsNoTracking().OrderByDescending(m => m.EffectiveDate).ThenByDescending(m => m.RecordedAt).Take(take).ToListAsync(ct);
            items.AddRange(ms.Select(m => new HistoryItem("metric", m.EffectiveDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), m.Id,
                null, new { Type = m.Type.ToString(), m.Value, m.Method, m.IsProvisional, m.Notes })));
        }
        return Ok(items.OrderByDescending(i => i.Date).Take(take));
    }

    public record HistoryItem(string Kind, DateTime Date, Guid Id, object? Activity, object? Metric);
}

using System.Globalization;
using System.Text;
using System.Text.Json;
using CyclingCoach.Domain.Planning;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

/// <summary>Exportación de tus datos en formatos abiertos: CSV, calendario .ics y copia completa en JSON.</summary>
[ApiController, Route("api/export")]
public class ExportController(AppDbContext db) : ControllerBase
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    /// <summary>Escapa un campo CSV y neutraliza fórmulas (=, +, -, @) que Excel ejecutaría al abrir el archivo.</summary>
    public static string Csv(object? v)
    {
        var s = v switch { null => "", double d => d.ToString("0.###", Inv), decimal m => m.ToString("0.##", Inv), DateTime t => t.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv), DateOnly d => d.ToString("yyyy-MM-dd"), bool b => b ? "true" : "false", IFormattable f => f.ToString(null, Inv), _ => v.ToString() ?? "" };
        if (v is string && s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        return s.IndexOfAny([',', '"', '\n', '\r', ';']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
    static string Row(params object?[] cells) => string.Join(',', cells.Select(Csv));
    FileContentResult CsvFile(string name, IEnumerable<string> lines) => File(new UTF8Encoding(true).GetBytes(string.Join("\r\n", lines) + "\r\n"), "text/csv; charset=utf-8", name);

    [HttpGet("activities.csv")]
    public async Task<IActionResult> Activities(CancellationToken ct)
    {
        var rows = await db.Activities.AsNoTracking().OrderBy(a => a.StartTimeUtc).ToListAsync(ct);
        return CsvFile("actividades.csv", new[] { "id,nombre,inicio_utc,duracion_s,distancia_m,desnivel_m,pot_media_w,pot_max_w,pot_normalizada_w,fc_media,fc_max,cadencia_media,formato,archivo" }
            .Concat(rows.Select(a => Row(a.Id, a.Name, a.StartTimeUtc, a.DurationSeconds, a.DistanceMeters, a.ElevationGainMeters, a.AvgPowerWatts, a.MaxPowerWatts, a.NormalizedPowerWatts, a.AvgHeartRate, a.MaxHeartRate, a.AvgCadence, a.SourceFormat, a.SourceFileName))));
    }

    [HttpGet("activities/{id:guid}/samples.csv")]
    public async Task<IActionResult> Samples(Guid id, CancellationToken ct)
    {
        if (!await db.Activities.AnyAsync(a => a.Id == id, ct)) return NotFound();
        var rows = await db.ActivitySamples.AsNoTracking().Where(s => s.ActivityId == id).OrderBy(s => s.ElapsedSeconds).ToListAsync(ct);
        return CsvFile($"muestras-{id.ToString()[..8]}.csv", new[] { "segundo,potencia_w,fc,cadencia,velocidad_ms,altitud_m,distancia_m,lat,lon" }
            .Concat(rows.Select(s => Row(s.ElapsedSeconds, s.PowerWatts, s.HeartRate, s.Cadence, s.SpeedMps, s.AltitudeMeters, s.DistanceMeters, s.Latitude, s.Longitude))));
    }

    [HttpGet("metrics.csv")]
    public async Task<IActionResult> Metrics(CancellationToken ct)
    {
        var rows = await db.AthleteMetrics.AsNoTracking().OrderBy(m => m.EffectiveDate).ThenBy(m => m.RecordedAt).ToListAsync(ct);
        return CsvFile("metricas.csv", new[] { "tipo,valor,fecha_efectiva,metodo,provisional,notas,registrado_utc" }.Concat(rows.Select(m => Row(m.Type.ToString(), m.Value, m.EffectiveDate, m.Method, m.IsProvisional, m.Notes, m.RecordedAt))));
    }

    [HttpGet("wellness.csv")]
    public async Task<IActionResult> Wellness(CancellationToken ct)
    {
        var rows = await db.WellnessEntries.AsNoTracking().OrderBy(e => e.Date).ToListAsync(ct);
        return CsvFile("bienestar.csv", new[] { "fecha,sueno_h,calidad_sueno,fatiga,estres,agujetas,fc_reposo,notas" }.Concat(rows.Select(e => Row(e.Date, e.SleepHours, e.SleepQuality, e.Fatigue, e.Stress, e.Soreness, e.RestingHr, e.Notes))));
    }

    static string Ics(string s) => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");

    /// <summary>Calendario .ics con las sesiones planificadas (eventos de día completo) para Google/Apple/Outlook.</summary>
    [HttpGet("calendar.ics")]
    public async Task<IActionResult> Calendar(CancellationToken ct)
    {
        var ws = await db.PlannedWorkouts.AsNoTracking().Where(w => w.Type != WorkoutType.Rest).OrderBy(w => w.Date).ToListAsync(ct);
        var sb = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Cycling Coach//ES\r\nCALSCALE:GREGORIAN\r\nX-WR-CALNAME:Cycling Coach\r\n");
        foreach (var w in ws)
        {
            var steps = JsonSerializer.Deserialize<List<WorkoutStep>>(w.StepsJson, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
            var desc = $"{w.Type} · {WorkoutBuilder.TotalSeconds(steps) / 60} min · TSS estimado {WorkoutBuilder.EstimateTss(steps):0}" + (string.IsNullOrWhiteSpace(w.Description) ? "" : $"\n{w.Description}");
            sb.Append("BEGIN:VEVENT\r\n")
              .Append($"UID:{w.Id}@cycling-coach\r\nDTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}\r\n")
              .Append($"DTSTART;VALUE=DATE:{w.Date:yyyyMMdd}\r\nDTEND;VALUE=DATE:{w.Date.AddDays(1):yyyyMMdd}\r\n")
              .Append($"SUMMARY:{Ics((w.Skipped ? "[Omitida] " : "") + w.Name)}\r\nDESCRIPTION:{Ics(desc)}\r\nEND:VEVENT\r\n");
        }
        sb.Append("END:VCALENDAR\r\n");
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/calendar; charset=utf-8", "cycling-coach.ics");
    }

    /// <summary>Copia completa en JSON. Las muestras segundo a segundo solo se incluyen con ?samples=true (pueden ser muy grandes).</summary>
    [HttpGet("backup.json")]
    public async Task<IActionResult> Backup([FromQuery] bool samples = false, CancellationToken ct = default)
    {
        var data = new Dictionary<string, object?>
        {
            ["exportedAtUtc"] = DateTime.UtcNow, ["format"] = "cycling-coach-backup-v1",
            ["athlete"] = await db.Athletes.AsNoTracking().ToListAsync(ct),
            ["metrics"] = await db.AthleteMetrics.AsNoTracking().Select(m => new { m.Id, m.AthleteId, m.Type, m.Value, m.EffectiveDate, m.Method, m.IsProvisional, m.Notes, m.RecordedAt }).ToListAsync(ct),
            ["activities"] = await db.Activities.AsNoTracking().ToListAsync(ct),
            ["plans"] = await db.TrainingPlans.AsNoTracking().ToListAsync(ct),
            ["plannedWorkouts"] = await db.PlannedWorkouts.AsNoTracking().ToListAsync(ct),
            ["wellness"] = await db.WellnessEntries.AsNoTracking().ToListAsync(ct),
            ["coachMessages"] = await db.CoachMessages.AsNoTracking().ToListAsync(ct),
        };
        if (samples) data["samples"] = await db.ActivitySamples.AsNoTracking().ToListAsync(ct);
        return File(JsonSerializer.SerializeToUtf8Bytes(data, Json), "application/json", $"cycling-coach-backup-{DateTime.UtcNow:yyyyMMdd}.json");
    }
}

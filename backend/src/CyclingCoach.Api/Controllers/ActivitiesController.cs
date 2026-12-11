using System.Security.Cryptography;
using CyclingCoach.Domain.Entities;
using CyclingCoach.Infrastructure.Import;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

[ApiController, Route("api/activities")]
public class ActivitiesController(AppDbContext db, ILogger<ActivitiesController> log) : ControllerBase
{
    const long MaxFileBytes = 30 * 1024 * 1024;

    public record ImportResult(string FileName, string Status, string? Message, Guid? ActivityId);

    /// <summary>Importa uno o varios archivos (campo "files"). Cada archivo se procesa por separado: un fallo no cancela el resto.</summary>
    [HttpPost("import")]
    [RequestSizeLimit(150 * 1024 * 1024)]
    public async Task<IActionResult> Import([FromForm] List<IFormFile> files, CancellationToken ct)
    {
        if (files.Count == 0) return BadRequest(new ProblemDetails { Status = 400, Title = "No se recibió ningún archivo", Detail = "Envía al menos un archivo en el campo 'files'." });
        var athlete = await db.Athletes.OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (athlete is null) return Conflict(new ProblemDetails { Status = 409, Title = "Crea primero el perfil", Detail = "Las actividades se asocian a tu perfil. Créalo en Perfil del ciclista." });

        var results = new List<ImportResult>();
        foreach (var f in files)
        {
            var name = Path.GetFileName(f.FileName);
            try
            {
                if (f.Length == 0) throw new ImportException("El archivo está vacío.");
                if (f.Length > MaxFileBytes) throw new ImportException("El archivo supera el máximo de 30 MB.");
                byte[] bytes;
                using (var ms = new MemoryStream()) { await f.CopyToAsync(ms, ct); bytes = ms.ToArray(); }

                var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                var dup = await db.Activities.AsNoTracking().Where(a => a.AthleteId == athlete.Id && a.FileSha256 == sha).Select(a => a.Id).FirstOrDefaultAsync(ct);
                if (dup != Guid.Empty) { results.Add(new(name, "duplicate", "Este archivo ya estaba importado.", dup)); continue; }

                var (format, parsed) = ActivityParser.Parse(name, bytes);
                var a = new Activity
                {
                    AthleteId = athlete.Id, SourceFormat = format, SourceFileName = name, FileSha256 = sha,
                    Name = parsed.Name ?? Path.GetFileNameWithoutExtension(name), StartTimeUtc = parsed.StartUtc, Samples = parsed.Samples,
                };
                ActivitySummary.Apply(a);
                db.Activities.Add(a);
                await db.SaveChangesAsync(ct);
                results.Add(new(name, "imported", null, a.Id));
            }
            catch (ImportException ex) { db.ChangeTracker.Clear(); results.Add(new(name, "error", ex.Message, null)); }
            catch (DbUpdateException ex) { db.ChangeTracker.Clear(); log.LogError(ex, "Fallo al guardar {File}", name); results.Add(new(name, "error", "No se pudo guardar en la base de datos.", null)); }
        }
        return Ok(new { imported = results.Count(r => r.Status == "imported"), duplicates = results.Count(r => r.Status == "duplicate"), failed = results.Count(r => r.Status == "error"), results });
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int take = 50, [FromQuery] int skip = 0, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 200);
        var q = db.Activities.AsNoTracking();
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.StartTimeUtc).Skip(skip).Take(take)
            .Select(a => new { a.Id, a.Name, a.Sport, a.StartTimeUtc, a.DurationSeconds, a.DistanceMeters, a.ElevationGainMeters, a.AvgPowerWatts, a.MaxPowerWatts, a.AvgHeartRate, a.MaxHeartRate, a.SourceFormat, a.SourceFileName, a.ImportedAt })
            .ToListAsync(ct);
        return Ok(new { total, items });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var a = await db.Activities.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();
        var samples = await db.ActivitySamples.AsNoTracking().Where(s => s.ActivityId == id).OrderBy(s => s.ElapsedSeconds)
            .Select(s => new { s.ElapsedSeconds, s.PowerWatts, s.HeartRate, s.Cadence, s.SpeedMps, s.AltitudeMeters }).ToListAsync(ct);
        var ftp = (await FtpTimeline.LoadAsync(db, a.AthleteId, ct)).At(DateOnly.FromDateTime(a.StartTimeUtc));
        double? @if = a.NormalizedPowerWatts is { } np && ftp is { } f ? Math.Round(CyclingCoach.Domain.Analysis.PowerMetrics.IntensityFactor(np, (double)f), 2) : null;
        double? tss = a.NormalizedPowerWatts is { } np2 && ftp is { } f2 ? Math.Round(CyclingCoach.Domain.Analysis.PowerMetrics.Tss(a.DurationSeconds, np2, (double)f2), 0) : null;
        double? hrTss = null; decimal? lthr = null;
        if (a.NormalizedPowerWatts is null && a.AvgHeartRate is { } ahr)
        {
            lthr = await db.AthleteMetrics.AsNoTracking().Where(m => m.AthleteId == a.AthleteId && m.Type == MetricType.ThresholdHeartRate && m.EffectiveDate <= DateOnly.FromDateTime(a.StartTimeUtc))
                .OrderByDescending(m => m.EffectiveDate).ThenByDescending(m => m.RecordedAt).Select(m => (decimal?)m.Value).FirstOrDefaultAsync(ct);
            if (lthr is { } l) hrTss = Math.Round(CyclingCoach.Domain.Analysis.HeartRateMetrics.HrTss(a.DurationSeconds, ahr, (double)l), 0);
        }
        return Ok(new { analysis = new { a.NormalizedPowerWatts, intensityFactor = @if, tss, ftpUsed = ftp, hrTssEstimated = hrTss, thresholdHrUsed = lthr }, activity = new { a.Id, a.Name, a.Sport, a.StartTimeUtc, a.DurationSeconds, a.DistanceMeters, a.ElevationGainMeters, a.AvgPowerWatts, a.MaxPowerWatts, a.AvgHeartRate, a.MaxHeartRate, a.AvgCadence, a.SourceFormat, a.SourceFileName, a.ImportedAt }, samples });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var a = await db.Activities.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();
        db.Activities.Remove(a);          // las muestras se borran por cascada en la base de datos
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}

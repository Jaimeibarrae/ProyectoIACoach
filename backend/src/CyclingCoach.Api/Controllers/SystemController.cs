using CyclingCoach.Infrastructure.Ollama;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

[ApiController, Route("api")]
public class SystemController(AppDbContext db, OllamaClient ollama, IConfiguration cfg, IWebHostEnvironment env) : ControllerBase
{
    public record Check(bool Ok, string? Detail);

    [HttpGet("health")]
    public IActionResult Health() => Ok(new { status = "ok", version = AppInfo.Version });

    [HttpGet("system/status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        Check dbCheck;
        try { dbCheck = new(await db.Database.CanConnectAsync(ct), null); }
        catch (Exception ex) { dbCheck = new(false, ex.Message); }
        if (!dbCheck.Ok && dbCheck.Detail is null) dbCheck = new(false, "No se pudo conectar con PostgreSQL. ¿Está iniciado el contenedor (docker compose up -d)?");

        var o = await ollama.GetStatusAsync(ct);
        var model = cfg["Ollama:Model"];
        bool? modelInstalled = null;
        if (o.Available && !string.IsNullOrEmpty(model))
            modelInstalled = (await ollama.GetModelsAsync(ct)).Any(m => m.Name == model);

        DateTime? lastImport = null; var stored = 0;
        if (dbCheck.Ok)
        {
            try { stored = await db.Activities.CountAsync(ct); lastImport = await db.Activities.MaxAsync(a => (DateTime?)a.ImportedAt, ct); }
            catch { /* tabla aún no migrada: se informa como sin datos */ }
        }

        return Ok(new
        {
            version = AppInfo.Version,
            backend = new Check(true, null),
            database = dbCheck,
            ollama = new { o.Available, o.Version, o.LatencyMs, o.Error, activeModel = model, modelInstalled },
            lastImport,
            storedFiles = stored,
            lastBackup = LastBackupUtc(),
            serverTimeUtc = DateTime.UtcNow
        });
    }

    /// <summary>Fecha del respaldo .sql más reciente de la carpeta configurada (Backup:Directory); null si no hay.</summary>
    DateTime? LastBackupUtc()
    {
        try
        {
            var dir = cfg["Backup:Directory"];
            if (string.IsNullOrWhiteSpace(dir)) return null;
            dir = Path.GetFullPath(Path.Combine(env.ContentRootPath, dir));
            return Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*.sql").Select(f => (DateTime?)System.IO.File.GetLastWriteTimeUtc(f)).Max() : null;
        }
        catch { return null; }
    }

    [HttpGet("ollama/models")]
    public async Task<IActionResult> Models(CancellationToken ct)
    {
        var s = await ollama.GetStatusAsync(ct);
        if (!s.Available) return StatusCode(503, new ProblemDetails { Status = 503, Title = "Ollama no disponible", Detail = s.Error });
        return Ok(await ollama.GetModelsAsync(ct));
    }
}

public static class AppInfo
{
    public static string Version => typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
}

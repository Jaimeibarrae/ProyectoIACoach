using System.Text.Json;
using CyclingCoach.Domain.Entities;
using CyclingCoach.Domain.Planning;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Controllers;

[ApiController, Route("api/planning")]
public class PlanningController(AppDbContext db) : ControllerBase
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public record WorkoutRequest(DateOnly Date, string? Name, string? Description, WorkoutType? Type, string? TemplateId, int? DurationMinutes, List<WorkoutStep>? Steps, bool? Skipped);
    public record PlanRequestDto(string Name, PlanGoal Goal, DateOnly StartDate, int Weeks, double HoursPerWeek, List<DayOfWeek> Days, DateOnly? EventDate);

    object ToDto(PlannedWorkout w, int tz, DateOnly today, ILookup<DateOnly, Guid> acts)
    {
        var steps = JsonSerializer.Deserialize<List<WorkoutStep>>(w.StepsJson, Json) ?? [];
        var done = acts[w.Date].ToList();
        var status = w.Type == WorkoutType.Rest ? "rest" : w.Skipped ? "skipped" : done.Count > 0 ? "done" : w.Date < today ? "missed" : "planned";
        return new
        {
            w.Id, w.PlanId, w.Date, w.Name, w.Description, w.Type, steps, durationSeconds = WorkoutBuilder.TotalSeconds(steps),
            estimatedTss = Math.Round(WorkoutBuilder.EstimateTss(steps), 0), w.Skipped, status, completedActivityIds = done,
        };
    }

    [HttpGet("templates")]
    public IActionResult Templates() => Ok(WorkoutLibrary.Templates);

    /// <summary>Vista previa de una sesión generada (pasos, duración y TSS estimado) sin guardarla.</summary>
    [HttpGet("preview")]
    public IActionResult Preview([FromQuery] WorkoutType type, [FromQuery] int minutes = 60)
    {
        if (minutes is < 20 or > 480) return BadRequest(new ProblemDetails { Status = 400, Title = "Duración no válida", Detail = "Entre 20 y 480 minutos." });
        var steps = WorkoutBuilder.Build(type, minutes);
        return Ok(new { steps, durationSeconds = WorkoutBuilder.TotalSeconds(steps), estimatedTss = Math.Round(WorkoutBuilder.EstimateTss(steps), 0) });
    }

    [HttpGet("workouts")]
    public async Task<IActionResult> Workouts([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] int tzOffsetMinutes = 0, CancellationToken ct = default)
    {
        if (to < from || to.DayNumber - from.DayNumber > 400) return BadRequest(new ProblemDetails { Status = 400, Title = "Rango no válido", Detail = "'to' debe ser posterior a 'from' y el rango no puede superar 400 días." });
        tzOffsetMinutes = Math.Clamp(tzOffsetMinutes, -840, 840);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(tzOffsetMinutes));

        var ws = await db.PlannedWorkouts.AsNoTracking().Where(w => w.Date >= from && w.Date <= to).OrderBy(w => w.Date).ThenBy(w => w.CreatedAt).ToListAsync(ct);
        var lo = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddMinutes(-tzOffsetMinutes).AddDays(-1);
        var hi = to.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddMinutes(-tzOffsetMinutes).AddDays(1);
        var raw = await db.Activities.AsNoTracking().Where(a => a.StartTimeUtc >= lo && a.StartTimeUtc <= hi).Select(a => new { a.Id, a.StartTimeUtc }).ToListAsync(ct);
        var acts = raw.ToLookup(a => DateOnly.FromDateTime(a.StartTimeUtc.AddMinutes(tzOffsetMinutes)), a => a.Id);
        return Ok(ws.Select(w => ToDto(w, tzOffsetMinutes, today, acts)));
    }

    static string? ValidateSteps(List<WorkoutStep> steps)
    {
        if (steps.Count > 60) return "Máximo 60 pasos.";
        foreach (var s in steps)
        {
            if (s.DurationSeconds is < 10 or > 6 * 3600) return "Cada paso debe durar entre 10 s y 6 h.";
            if (s.PctFtpLow is < 20 or > 200 || s.PctFtpHigh is < 20 or > 200 || s.PctFtpLow > s.PctFtpHigh) return "La intensidad (% FTP) debe estar entre 20 y 200 y el mínimo no puede superar al máximo.";
        }
        return null;
    }

    [HttpPost("workouts")]
    public async Task<IActionResult> AddWorkout([FromBody] WorkoutRequest r, CancellationToken ct)
    {
        var a = await db.Athletes.OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (a is null) return Conflict(new ProblemDetails { Status = 409, Title = "Crea primero el perfil" });

        var tpl = r.TemplateId is null ? null : WorkoutLibrary.Find(r.TemplateId);
        if (r.TemplateId is not null && tpl is null) return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["templateId"] = ["Plantilla desconocida."] }));
        var type = tpl?.Type ?? r.Type;
        var name = (r.Name ?? tpl?.Name)?.Trim();
        var errors = new Dictionary<string, string[]>();
        if (type is null) errors["type"] = ["Indica un tipo o una plantilla."];
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120) errors["name"] = ["Obligatorio, máximo 120 caracteres."];
        if (r.DurationMinutes is < 20 or > 480) errors["durationMinutes"] = ["Entre 20 y 480 minutos."];
        if (r.Steps is not null && ValidateSteps(r.Steps) is { } msg) errors["steps"] = [msg];
        if (r.Description is { Length: > 1000 }) errors["description"] = ["Máximo 1000 caracteres."];
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));

        var steps = r.Steps ?? WorkoutBuilder.Build(type!.Value, r.DurationMinutes ?? tpl?.DefaultMinutes ?? 60);
        var w = new PlannedWorkout { AthleteId = a.Id, Date = r.Date, Name = name!, Description = r.Description ?? tpl?.Description, Type = type!.Value, StepsJson = JsonSerializer.Serialize(steps, Json) };
        db.PlannedWorkouts.Add(w);
        await db.SaveChangesAsync(ct);
        return Created($"/api/planning/workouts/{w.Id}", ToDto(w, 0, DateOnly.FromDateTime(DateTime.UtcNow), Enumerable.Empty<(DateOnly, Guid)>().ToLookup(x => x.Item1, x => x.Item2)));
    }

    [HttpPut("workouts/{id:guid}")]
    public async Task<IActionResult> UpdateWorkout(Guid id, [FromBody] WorkoutRequest r, CancellationToken ct)
    {
        var w = await db.PlannedWorkouts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (w is null) return NotFound();
        if (r.Steps is not null && ValidateSteps(r.Steps) is { } msg) return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["steps"] = [msg] }));
        if (r.Name is { Length: > 120 }) return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["name"] = ["Máximo 120 caracteres."] }));

        w.Date = r.Date;
        if (!string.IsNullOrWhiteSpace(r.Name)) w.Name = r.Name.Trim();
        if (r.Description is not null) w.Description = r.Description;
        if (r.Skipped is { } sk) w.Skipped = sk;
        if (r.Steps is not null) w.StepsJson = JsonSerializer.Serialize(r.Steps, Json);
        else if (r.Type is { } t && (t != w.Type || r.DurationMinutes is not null))
        {
            w.Type = t;
            w.StepsJson = JsonSerializer.Serialize(WorkoutBuilder.Build(t, r.DurationMinutes ?? Math.Max(WorkoutBuilder.TotalSeconds(JsonSerializer.Deserialize<List<WorkoutStep>>(w.StepsJson, Json) ?? []) / 60, 30)), Json);
        }
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("workouts/{id:guid}")]
    public async Task<IActionResult> DeleteWorkout(Guid id, CancellationToken ct)
    {
        var w = await db.PlannedWorkouts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (w is null) return NotFound();
        db.PlannedWorkouts.Remove(w);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("plans")]
    public async Task<IActionResult> Plans(CancellationToken ct)
    {
        var plans = await db.TrainingPlans.AsNoTracking().OrderByDescending(p => p.StartDate).ToListAsync(ct);
        var counts = await db.PlannedWorkouts.AsNoTracking().Where(w => w.PlanId != null).GroupBy(w => w.PlanId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
        return Ok(plans.Select(p => new { p.Id, p.Name, p.Goal, p.StartDate, p.Weeks, p.HoursPerWeek, p.EventDate, days = p.Days.Split(',', StringSplitOptions.RemoveEmptyEntries), workouts = counts.FirstOrDefault(c => c.Key == p.Id)?.N ?? 0 }));
    }

    [HttpPost("plans")]
    public async Task<IActionResult> CreatePlan([FromBody] PlanRequestDto r, CancellationToken ct)
    {
        var a = await db.Athletes.OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (a is null) return Conflict(new ProblemDetails { Status = 409, Title = "Crea primero el perfil" });

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 120) errors["name"] = ["Obligatorio, máximo 120 caracteres."];
        if (r.Weeks is < 4 or > 16) errors["weeks"] = ["Entre 4 y 16 semanas."];
        if (r.HoursPerWeek is < 2 or > 25) errors["hoursPerWeek"] = ["Entre 2 y 25 horas por semana."];
        if (r.Days is null || r.Days.Count is < 1 or > 7 || r.Days.Any(d => !Enum.IsDefined(d))) errors["days"] = ["Elige entre 1 y 7 días de entrenamiento."];
        if (r.Goal == PlanGoal.Event && (r.EventDate is null || r.EventDate <= r.StartDate)) errors["eventDate"] = ["Un plan para evento necesita una fecha posterior al inicio."];
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));

        var sessions = PlanGenerator.Generate(new PlanRequest(r.StartDate, r.Weeks, r.HoursPerWeek, r.Days!, r.Goal, r.EventDate));
        var plan = new TrainingPlan { AthleteId = a.Id, Name = r.Name.Trim(), Goal = r.Goal, StartDate = r.StartDate, Weeks = r.Weeks, HoursPerWeek = r.HoursPerWeek, Days = string.Join(',', r.Days!.Distinct()), EventDate = r.EventDate };
        db.TrainingPlans.Add(plan);
        foreach (var s in sessions)
            db.PlannedWorkouts.Add(new PlannedWorkout
            {
                AthleteId = a.Id, PlanId = plan.Id, Date = s.Date, Name = $"S{s.Week} · {s.Name}", Type = s.Type,
                Description = WorkoutLibrary.Templates.FirstOrDefault(t => t.Type == s.Type)?.Description,
                StepsJson = JsonSerializer.Serialize(WorkoutBuilder.Build(s.Type, s.Minutes), Json),
            });
        await db.SaveChangesAsync(ct);
        return Created($"/api/planning/plans/{plan.Id}", new { plan.Id, workouts = sessions.Count });
    }

    [HttpDelete("plans/{id:guid}")]
    public async Task<IActionResult> DeletePlan(Guid id, CancellationToken ct)
    {
        var p = await db.TrainingPlans.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        db.PlannedWorkouts.RemoveRange(await db.PlannedWorkouts.Where(w => w.PlanId == id).ToListAsync(ct));
        db.TrainingPlans.Remove(p);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}

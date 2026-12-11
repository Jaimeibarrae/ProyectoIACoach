using System.Globalization;
using System.Text;
using System.Text.Json;
using CyclingCoach.Api.Controllers;
using CyclingCoach.Domain.Analysis;
using CyclingCoach.Domain.Entities;
using CyclingCoach.Domain.Planning;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Services;

/// <summary>
/// Resume en texto los números YA CALCULADOS por el sistema que se envían al modelo. No incluye nombre ni datos de contacto.
/// El modelo solo los interpreta; nunca calcula ni inventa métricas.
/// </summary>
public class CoachContextService(AppDbContext db, AnalysisService analysis, RecoveryService recovery)
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<string> BuildAsync(int tz, CancellationToken ct)
    {
        var sb = new StringBuilder();
        var today = AnalysisService.LocalToday(tz);
        sb.AppendLine($"Fecha de hoy: {today:yyyy-MM-dd} ({today.DayOfWeek}).");

        var a = await db.Athletes.AsNoTracking().OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (a is null) { sb.AppendLine("PERFIL: el atleta aún no ha creado su perfil."); return sb.ToString(); }

        var age = a.BirthDate is { } b ? today.Year - b.Year - (today < b.AddYears(today.Year - b.Year) ? 1 : 0) : (int?)null;
        sb.AppendLine($"PERFIL: disciplina {a.Discipline}, nivel {a.ExperienceLevel}{(age is null ? "" : $", {age} años")}{(a.HeightCm is null ? "" : $", {a.HeightCm} cm")}.");

        var metrics = await db.AthleteMetrics.AsNoTracking().Where(m => m.AthleteId == a.Id).ToListAsync(ct);
        MetricType[] order = [MetricType.FtpWatts, MetricType.WeightKg, MetricType.ThresholdHeartRate, MetricType.MaxHeartRate, MetricType.MaxPowerWatts];
        var cur = order.Select(t => metrics.Where(m => m.Type == t).OrderByDescending(m => m.EffectiveDate).ThenByDescending(m => m.RecordedAt).FirstOrDefault()).Where(m => m is not null).ToList();
        if (cur.Count == 0) sb.AppendLine("MÉTRICAS: ninguna registrada todavía.");
        foreach (var m in cur) sb.AppendLine($"MÉTRICA {m!.Type}: {m.Value.ToString("0.#", Inv)} (fecha {m.EffectiveDate:yyyy-MM-dd}, método {m.Method}{(m.IsProvisional ? ", PROVISIONAL" : "")}).");
        var ftp = cur.FirstOrDefault(m => m!.Type == MetricType.FtpWatts); var w = cur.FirstOrDefault(m => m!.Type == MetricType.WeightKg);
        if (ftp is not null && w is not null) sb.AppendLine($"W/kg (FTP/peso): {(ftp.Value / w.Value).ToString("0.00", Inv)}.");

        var load = await analysis.LoadAsync(60, tz, ct);
        if (load.HasData && load.Current is { } c)
            sb.AppendLine($"CARGA (calculada): CTL {c.Ctl.ToString("0.0", Inv)}, ATL {c.Atl.ToString("0.0", Inv)}, TSB {c.Tsb.ToString("0.0", Inv)}. TSB = CTL(ayer) − ATL(hoy); muy negativo = fatiga acumulada.");
        else sb.AppendLine("CARGA: sin datos suficientes (faltan actividades con potencia o un FTP registrado).");
        if (load.Week is { } wk) sb.AppendLine($"SEMANA ACTUAL: {wk.Activities} actividades, {(wk.DurationSeconds / 3600.0).ToString("0.0", Inv)} h, TSS {wk.Tss}.");

        var ftps = ftp is null ? null : await FtpTimeline.LoadAsync(db, a.Id, ct);
        var acts = await db.Activities.AsNoTracking().OrderByDescending(x => x.StartTimeUtc).Take(5).ToListAsync(ct);
        foreach (var x in acts)
        {
            var d = DateOnly.FromDateTime(x.StartTimeUtc.AddMinutes(tz));
            var tss = x.NormalizedPowerWatts is { } np && ftps?.At(d) is { } f ? PowerMetrics.Tss(x.DurationSeconds, np, (double)f).ToString("0", Inv) : "n/d";
            sb.AppendLine($"ACTIVIDAD {d:yyyy-MM-dd}: {x.DurationSeconds / 60} min, {(x.DistanceMeters is null ? "distancia n/d" : (x.DistanceMeters.Value / 1000).ToString("0.0", Inv) + " km")}, " +
                          $"pot. media {x.AvgPowerWatts?.ToString() ?? "n/d"} W, NP {x.NormalizedPowerWatts?.ToString() ?? "n/d"} W, TSS {tss}, FC media {x.AvgHeartRate?.ToString() ?? "n/d"}.");
        }
        if (acts.Count == 0) sb.AppendLine("ACTIVIDADES: ninguna importada.");

        var planned = await db.PlannedWorkouts.AsNoTracking().Where(p => p.Date >= today && p.Date <= today.AddDays(7)).OrderBy(p => p.Date).ToListAsync(ct);
        foreach (var p in planned)
        {
            var steps = JsonSerializer.Deserialize<List<WorkoutStep>>(p.StepsJson, Json) ?? [];
            sb.AppendLine($"PLANIFICADO {p.Date:yyyy-MM-dd}: {p.Name} ({p.Type}), {WorkoutBuilder.TotalSeconds(steps) / 60} min, TSS estimado {WorkoutBuilder.EstimateTss(steps).ToString("0", Inv)}{(p.Skipped ? ", OMITIDA" : "")}.");
        }
        if (planned.Count == 0) sb.AppendLine("PLANIFICADO: nada en los próximos 7 días.");

        var well = await db.WellnessEntries.AsNoTracking().Where(e => e.Date >= today.AddDays(-2) && e.Date <= today).OrderBy(e => e.Date).ToListAsync(ct);
        foreach (var e in well)
            sb.AppendLine($"BIENESTAR {e.Date:yyyy-MM-dd}: sueño {e.SleepHours?.ToString("0.#", Inv) ?? "n/d"} h, calidad sueño {e.SleepQuality?.ToString() ?? "n/d"}/5, fatiga {e.Fatigue?.ToString() ?? "n/d"}/5, estrés {e.Stress?.ToString() ?? "n/d"}/5, agujetas {e.Soreness?.ToString() ?? "n/d"}/5, FC reposo {e.RestingHr?.ToString() ?? "n/d"}.");
        if (well.Count == 0) sb.AppendLine("BIENESTAR: sin registros en los últimos 3 días.");

        var r = await recovery.EvaluateAsync(tz, ct);
        sb.AppendLine($"VALORACIÓN DE RECUPERACIÓN (reglas del sistema): {r.Level}. {string.Join(" ", r.Flags)} {r.Suggestion}");
        return sb.ToString();
    }
}

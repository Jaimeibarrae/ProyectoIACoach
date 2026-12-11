using CyclingCoach.Api.Controllers;
using CyclingCoach.Domain.Analysis;
using CyclingCoach.Infrastructure.Import;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Services;

public record LoadPointDto(DateOnly Date, double Tss, double Ctl, double Atl, double Tsb);
public record CurrentLoad(DateOnly Date, double Ctl, double Atl, double Tsb);
public record WeekSummary(DateOnly From, int Activities, double Tss, int DurationSeconds, double? DistanceMeters, double? ElevationGainMeters);
public record LoadResult(bool HasData, List<LoadPointDto> Series, CurrentLoad? Current, WeekSummary? Week, int ActivitiesWithoutTss);

/// <summary>Carga de entrenamiento (TSS/CTL/ATL/TSB) compartida por el dashboard, la recuperación y el coach.</summary>
public class AnalysisService(AppDbContext db)
{
    public static DateOnly LocalToday(int tzOffsetMinutes) => DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(Math.Clamp(tzOffsetMinutes, -840, 840)));

    /// <summary>Calcula NP y mejores esfuerzos de actividades importadas antes de que existieran esos campos (se hace una sola vez por actividad).</summary>
    public async Task BackfillAsync(CancellationToken ct)
    {
        var pending = await db.Activities.Where(a => a.MaxPowerWatts != null && ((a.NormalizedPowerWatts == null && a.DurationSeconds >= 30) || a.BestEffortsJson == null)).ToListAsync(ct);
        foreach (var a in pending)
        {
            var samples = await db.ActivitySamples.AsNoTracking().Where(s => s.ActivityId == a.Id && s.PowerWatts != null).ToListAsync(ct);
            a.NormalizedPowerWatts ??= ActivitySummary.ComputeNp(samples);
            a.BestEffortsJson ??= ActivitySummary.ComputeBestEfforts(samples);
        }
        if (pending.Count > 0) await db.SaveChangesAsync(ct);
    }

    public async Task<LoadResult> LoadAsync(int days, int tzOffsetMinutes, CancellationToken ct)
    {
        days = Math.Clamp(days, 7, 730);
        tzOffsetMinutes = Math.Clamp(tzOffsetMinutes, -840, 840);
        var athlete = await db.Athletes.AsNoTracking().OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (athlete is null) return new(false, [], null, null, 0);

        await BackfillAsync(ct);
        var ftps = await FtpTimeline.LoadAsync(db, athlete.Id, ct);
        var acts = await db.Activities.AsNoTracking().Select(a => new { a.StartTimeUtc, a.DurationSeconds, a.NormalizedPowerWatts, a.DistanceMeters, a.ElevationGainMeters }).ToListAsync(ct);

        DateOnly Local(DateTime utc) => DateOnly.FromDateTime(utc.AddMinutes(tzOffsetMinutes));
        var today = LocalToday(tzOffsetMinutes);
        var daily = new Dictionary<DateOnly, double>();
        int withoutTss = 0;
        foreach (var a in acts)
        {
            var day = Local(a.StartTimeUtc);
            if (a.NormalizedPowerWatts is not { } np || ftps.At(day) is not { } ftp) { withoutTss++; continue; }
            daily[day] = daily.GetValueOrDefault(day) + PowerMetrics.Tss(a.DurationSeconds, np, (double)ftp);
        }

        var end = daily.Count > 0 && daily.Keys.Max() > today ? daily.Keys.Max() : today;
        var all = TrainingLoad.Compute(daily, end);
        var cut = today.AddDays(-(days - 1));
        var series = all.Where(p => p.Date >= cut).Select(p => new LoadPointDto(p.Date, Math.Round(p.Tss, 1), Math.Round(p.Ctl, 1), Math.Round(p.Atl, 1), Math.Round(p.Tsb, 1))).ToList();

        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var week = acts.Where(a => Local(a.StartTimeUtc) >= monday && Local(a.StartTimeUtc) <= today).ToList();
        var weekTss = daily.Where(kv => kv.Key >= monday && kv.Key <= today).Sum(kv => kv.Value);
        var last = series.LastOrDefault();
        return new(daily.Count > 0, series, last is null ? null : new(last.Date, last.Ctl, last.Atl, last.Tsb),
            new(monday, week.Count, Math.Round(weekTss, 0), week.Sum(a => a.DurationSeconds),
                week.Any(a => a.DistanceMeters is not null) ? Math.Round(week.Sum(a => a.DistanceMeters ?? 0), 0) : null,
                week.Any(a => a.ElevationGainMeters is not null) ? Math.Round(week.Sum(a => a.ElevationGainMeters ?? 0), 0) : null),
            withoutTss);
    }
}

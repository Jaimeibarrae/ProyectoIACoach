using CyclingCoach.Domain.Recovery;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Api.Services;

public class RecoveryService(AppDbContext db, AnalysisService analysis)
{
    public async Task<ReadinessResult> EvaluateAsync(int tz, CancellationToken ct)
    {
        var today = AnalysisService.LocalToday(tz);
        var load = await analysis.LoadAsync(30, tz, ct);
        var entries = await db.WellnessEntries.AsNoTracking().Where(e => e.Date >= today.AddDays(-16) && e.Date <= today).ToListAsync(ct);
        double? ramp = null;
        if (load.HasData && load.Series.Count > 7) ramp = load.Series[^1].Ctl - load.Series[^8].Ctl;
        return ReadinessRules.Evaluate(new ReadinessInput(today, load.HasData ? load.Current?.Tsb : null, ramp,
            entries.Select(e => new WellnessDay(e.Date, e.SleepHours, e.SleepQuality, e.Fatigue, e.Stress, e.Soreness, e.RestingHr)).ToList()));
    }
}

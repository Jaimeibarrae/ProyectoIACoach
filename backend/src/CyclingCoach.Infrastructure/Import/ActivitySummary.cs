using CyclingCoach.Domain.Analysis;
using CyclingCoach.Domain.Entities;

namespace CyclingCoach.Infrastructure.Import;

public static class ActivitySummary
{
    /// <summary>Rellena los resúmenes de la actividad desde sus muestras. Lo que no se pueda medir queda en null.</summary>
    public static void Apply(Activity a)
    {
        var s = a.Samples.OrderBy(x => x.ElapsedSeconds).ToList();
        a.DurationSeconds = s.Count == 0 ? 0 : s[^1].ElapsedSeconds;

        var power = s.Where(x => x.PowerWatts is > 0 or 0).Select(x => x.PowerWatts!.Value).ToList();
        if (power.Count > 0) { a.AvgPowerWatts = (int)Math.Round(power.Average()); a.MaxPowerWatts = power.Max(); }

        a.NormalizedPowerWatts = ComputeNp(s);
        a.BestEffortsJson = ComputeBestEfforts(s);

        var hr = s.Where(x => x.HeartRate is > 0).Select(x => x.HeartRate!.Value).ToList();
        if (hr.Count > 0) { a.AvgHeartRate = (int)Math.Round(hr.Average()); a.MaxHeartRate = hr.Max(); }

        var cad = s.Where(x => x.Cadence is > 0).Select(x => x.Cadence!.Value).ToList();
        if (cad.Count > 0) a.AvgCadence = (int)Math.Round(cad.Average());

        var dist = s.Where(x => x.DistanceMeters is not null).Select(x => x.DistanceMeters!.Value).ToList();
        if (dist.Count > 0) a.DistanceMeters = Math.Round(dist.Max(), 1);
        else if (s.Any(x => x.SpeedMps is not null))
        {   // Sin distancia acumulada: integra la velocidad (1 muestra ≈ intervalo hasta la siguiente).
            double m = 0;
            for (int i = 1; i < s.Count; i++) m += (s[i].SpeedMps ?? 0) * (s[i].ElapsedSeconds - s[i - 1].ElapsedSeconds);
            a.DistanceMeters = Math.Round(m, 1);
        }

        a.ElevationGainMeters = ElevationGain(s.Where(x => x.AltitudeMeters is not null).Select(x => x.AltitudeMeters!.Value));
    }

    public record BestEffortDto(int Seconds, double Watts, int StartSecond);

    /// <summary>Mejores esfuerzos de 5 s a 60 min de esta actividad, serializados para no recalcularlos en cada consulta.</summary>
    public static string ComputeBestEfforts(IEnumerable<ActivitySample> samples)
    {
        var arr = PowerMetrics.ToOneHertz(samples.Where(x => x.PowerWatts is not null).Select(x => (x.ElapsedSeconds, x.PowerWatts!.Value)));
        var list = PowerMetrics.CurveDurations.Select(d => (d, r: PowerMetrics.BestEffort(arr, d))).Where(x => x.r is not null)
            .Select(x => new BestEffortDto(x.d, Math.Round(x.r!.Value.Watts, 1), x.r.Value.StartSecond)).ToList();
        return System.Text.Json.JsonSerializer.Serialize(list);
    }

    public static int? ComputeNp(IEnumerable<ActivitySample> samples)
    {
        var np = PowerMetrics.NormalizedPower(PowerMetrics.ToOneHertz(samples.Where(x => x.PowerWatts is not null).Select(x => (x.ElapsedSeconds, x.PowerWatts!.Value))));
        return np is null ? null : (int)Math.Round(np.Value);
    }

    /// <summary>Desnivel positivo con histéresis de 3 m para no sumar el ruido del altímetro.</summary>
    static double? ElevationGain(IEnumerable<double> alts)
    {
        const double threshold = 3;
        double? anchor = null; double gain = 0; bool any = false;
        foreach (var h in alts)
        {
            any = true;
            if (anchor is null) { anchor = h; continue; }
            if (h - anchor >= threshold) { gain += h - anchor.Value; anchor = h; }
            else if (anchor - h >= threshold) anchor = h;
        }
        return any ? Math.Round(gain, 0) : null;
    }
}

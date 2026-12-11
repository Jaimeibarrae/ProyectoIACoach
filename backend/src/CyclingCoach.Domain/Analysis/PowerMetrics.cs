namespace CyclingCoach.Domain.Analysis;

/// <summary>Cálculos de potencia sobre una serie a 1 Hz. Código puro, sin acceso a datos.</summary>
public static class PowerMetrics
{
    public static readonly int[] CurveDurations = [5, 10, 30, 60, 300, 600, 1200, 1800, 3600];
    const int MaxHoldGapSeconds = 15;

    /// <summary>
    /// Convierte muestras (segundo, vatios) a una serie de 1 valor por segundo.
    /// Huecos ≤ 15 s (grabación inteligente): se mantiene el último valor. Huecos mayores (pausas): 0 W.
    /// </summary>
    public static double[] ToOneHertz(IEnumerable<(int Second, int Watts)> samples)
    {
        var s = samples.OrderBy(x => x.Second).ToList();
        if (s.Count == 0) return [];
        var arr = new double[s[^1].Second - s[0].Second + 1];
        var t0 = s[0].Second;
        for (int i = 0; i < s.Count; i++)
        {
            int from = s[i].Second - t0;
            int to = i + 1 < s.Count ? s[i + 1].Second - t0 : from + 1;
            int gap = to - from;
            for (int k = from; k < to && k < arr.Length; k++)
                arr[k] = k == from || gap <= MaxHoldGapSeconds ? s[i].Watts : 0;
        }
        return arr;
    }

    /// <summary>Potencia normalizada: media 4.ª de la media móvil de 30 s. Null si hay menos de 30 s.</summary>
    public static double? NormalizedPower(double[] w)
    {
        if (w.Length < 30) return null;
        var prefix = Prefix(w);
        double sum4 = 0; int n = 0;
        for (int i = 30; i <= w.Length; i++)
        {
            var avg = (prefix[i] - prefix[i - 30]) / 30.0;
            sum4 += Math.Pow(avg, 4); n++;
        }
        return Math.Pow(sum4 / n, 0.25);
    }

    /// <summary>Mejor media de potencia en una ventana de <paramref name="seconds"/>. Null si la serie es más corta.</summary>
    public static (double Watts, int StartSecond)? BestEffort(double[] w, int seconds)
    {
        if (w.Length < seconds) return null;
        var p = Prefix(w);
        double best = -1; int at = 0;
        for (int i = seconds; i <= w.Length; i++)
        {
            var avg = (p[i] - p[i - seconds]) / seconds;
            if (avg > best) { best = avg; at = i - seconds; }
        }
        return (best, at);
    }

    public static double IntensityFactor(double np, double ftp) => np / ftp;

    /// <summary>TSS = segundos · NP · IF / (FTP · 3600) · 100.</summary>
    public static double Tss(double durationSeconds, double np, double ftp) => durationSeconds * np * (np / ftp) / (ftp * 3600) * 100;

    static double[] Prefix(double[] w)
    {
        var p = new double[w.Length + 1];
        for (int i = 0; i < w.Length; i++) p[i + 1] = p[i] + w[i];
        return p;
    }
}

public record LoadPoint(DateOnly Date, double Tss, double Ctl, double Atl, double Tsb);

public static class TrainingLoad
{
    /// <summary>
    /// CTL (42 d) y ATL (7 d) como medias exponenciales del TSS diario; días sin entrenar = 0.
    /// Arrancan en 0 en la primera fecha con datos. TSB(día) = CTL(ayer) − ATL(hoy).
    /// </summary>
    public static List<LoadPoint> Compute(IReadOnlyDictionary<DateOnly, double> dailyTss, DateOnly end)
    {
        var result = new List<LoadPoint>();
        if (dailyTss.Count == 0) return result;
        var start = dailyTss.Keys.Min();
        double ctl = 0, atl = 0;
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            var tss = dailyTss.GetValueOrDefault(d);
            var ctlYesterday = ctl;
            ctl += (tss - ctl) / 42.0;
            atl += (tss - atl) / 7.0;
            result.Add(new LoadPoint(d, tss, ctl, atl, ctlYesterday - atl));
        }
        return result;
    }
}

public static class HeartRateMetrics
{
    /// <summary>
    /// hrTSS ESTIMADO: horas · (FC media / FC umbral)² · 100. Aproximación para salidas sin potencia;
    /// no se mezcla con el TSS de potencia ni entra en CTL/ATL.
    /// </summary>
    public static double HrTss(double durationSeconds, double avgHr, double thresholdHr)
        => durationSeconds / 3600.0 * Math.Pow(avgHr / thresholdHr, 2) * 100;
}

public static class FtpEstimator
{
    /// <summary>Sugerencia clásica: 95 % de la mejor potencia media de 20 min. Solo orientativa.</summary>
    public static int? FromBest20Min(double? best20MinWatts) => best20MinWatts is > 0 ? (int)Math.Round(best20MinWatts.Value * 0.95) : null;
}

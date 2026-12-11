namespace CyclingCoach.Domain.Recovery;

public record WellnessDay(DateOnly Date, double? SleepHours, int? SleepQuality, int? Fatigue, int? Stress, int? Soreness, int? RestingHr);
public enum ReadinessLevel { Unknown, Green, Amber, Red }
public record ReadinessInput(DateOnly Today, double? Tsb, double? CtlChange7d, IReadOnlyList<WellnessDay> Entries);
public record ReadinessResult(ReadinessLevel Level, List<string> Flags, string Suggestion, bool HasRecentWellness);

/// <summary>
/// Reglas transparentes (no es un modelo médico ni predictivo) que combinan la carga calculada y el bienestar
/// que el propio atleta registra. Escalas: fatiga, estrés y agujetas 1 (bajo) a 5 (alto); calidad de sueño 1 (mala) a 5 (buena).
/// </summary>
public static class ReadinessRules
{
    public const double LowSleepHours = 6.0;
    public const int HighScore = 4;
    public const double HighFatigueTsb = -30;
    public const double FastRampCtl = 8;
    public const int RestingHrRise = 7;

    public static ReadinessResult Evaluate(ReadinessInput i)
    {
        var recent = i.Entries.Where(e => e.Date >= i.Today.AddDays(-2) && e.Date <= i.Today).ToList();
        var baseline = i.Entries.Where(e => e.Date >= i.Today.AddDays(-16) && e.Date < i.Today.AddDays(-2) && e.RestingHr is not null).ToList();
        bool hasWellness = recent.Count > 0;
        if (!hasWellness && i.Tsb is null)
            return new(ReadinessLevel.Unknown, [], "Aún no hay datos suficientes. Registra cómo te sientes cada día y entrena con potencia para obtener una valoración.", false);

        var load = new List<string>(); var well = new List<string>();
        if (i.Tsb is { } tsb && tsb < HighFatigueTsb) load.Add($"Balance de carga muy negativo (TSB {tsb:0}).");
        if (i.CtlChange7d is { } r && r > FastRampCtl) load.Add($"Tu forma (CTL) ha subido {r:0.0} puntos en 7 días: aumento de carga rápido.");

        double? Avg<T>(Func<WellnessDay, T?> f) where T : struct, IConvertible
        { var v = recent.Select(f).Where(x => x.HasValue).Select(x => Convert.ToDouble(x!.Value)).ToList(); return v.Count == 0 ? null : v.Average(); }

        if (Avg(e => e.SleepHours) is { } sleep && sleep < LowSleepHours) well.Add($"Sueño medio de {sleep:0.0} h (menos de {LowSleepHours:0} h).");
        if (Avg(e => e.SleepQuality) is { } sq && sq <= 2) well.Add($"Calidad de sueño baja ({sq:0.0}/5).");
        if (Avg(e => e.Fatigue) is { } fa && fa >= HighScore) well.Add($"Fatiga percibida alta ({fa:0.0}/5).");
        if (Avg(e => e.Stress) is { } st && st >= HighScore) well.Add($"Estrés alto ({st:0.0}/5).");
        if (Avg(e => e.Soreness) is { } so && so >= HighScore) well.Add($"Agujetas o molestias musculares altas ({so:0.0}/5).");
        if (baseline.Count >= 4 && Avg(e => e.RestingHr) is { } rhr && rhr - baseline.Average(b => b.RestingHr!.Value) >= RestingHrRise)
            well.Add($"FC en reposo {rhr - baseline.Average(b => b.RestingHr!.Value):0} lpm por encima de tu media habitual.");

        var flags = load.Concat(well).ToList();
        var level = flags.Count >= 3 || (load.Count > 0 && well.Count > 0) ? ReadinessLevel.Red : flags.Count > 0 ? ReadinessLevel.Amber : ReadinessLevel.Green;
        var suggestion = level switch
        {
            ReadinessLevel.Red => "Varias señales de fatiga a la vez. Cambia la próxima sesión por recuperación o descanso. Si hay dolor, mareo o malestar, consulta a un profesional.",
            ReadinessLevel.Amber => "Hay alguna señal de fatiga. Mantén la sesión pero baja la intensidad o recorta su duración, y vigila cómo evoluciona.",
            _ => hasWellness ? "Sin señales de fatiga acumulada. Puedes seguir el plan." : "La carga no muestra alarmas, pero no hay registro de bienestar reciente: añadirlo mejora la valoración.",
        };
        return new(level, flags, suggestion, hasWellness);
    }
}

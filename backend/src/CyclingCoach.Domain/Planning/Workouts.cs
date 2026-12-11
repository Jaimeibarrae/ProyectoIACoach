namespace CyclingCoach.Domain.Planning;

public enum WorkoutType { Rest, Recovery, Endurance, Tempo, SweetSpot, Threshold, Vo2Max, Race }

/// <summary>Paso de una sesión estructurada; la intensidad es un % del FTP (la app calcula los vatios con tu FTP vigente).</summary>
public record WorkoutStep(string Label, int DurationSeconds, int PctFtpLow, int PctFtpHigh);

public record WorkoutTemplate(string Id, string Name, WorkoutType Type, int DefaultMinutes, string Description);

public static class WorkoutLibrary
{
    public static readonly IReadOnlyList<WorkoutTemplate> Templates =
    [
        new("recovery", "Rodaje de recuperación", WorkoutType.Recovery, 45, "Muy suave, cadencia alta. Recupera sin sumar fatiga."),
        new("endurance", "Resistencia base", WorkoutType.Endurance, 90, "Ritmo conversacional constante. Base aeróbica."),
        new("endurance-long", "Fondo largo", WorkoutType.Endurance, 150, "Salida larga a ritmo estable; come y bebe con regularidad."),
        new("tempo", "Tempo", WorkoutType.Tempo, 75, "Bloques sostenidos por debajo del umbral."),
        new("sweetspot", "Sweet spot", WorkoutType.SweetSpot, 75, "Bloques largos al 88–94 % del FTP: mucho estímulo, poca fatiga."),
        new("threshold", "Umbral", WorkoutType.Threshold, 75, "Intervalos alrededor del FTP."),
        new("vo2", "VO2max", WorkoutType.Vo2Max, 70, "Intervalos cortos e intensos con recuperación completa."),
    ];

    public static WorkoutTemplate? Find(string id) => Templates.FirstOrDefault(t => t.Id == id);
}

public static class WorkoutBuilder
{
    const int WarmupMin = 10, CooldownMin = 5;

    /// <summary>Construye los pasos de una sesión de <paramref name="totalMinutes"/> minutos del tipo dado.</summary>
    public static List<WorkoutStep> Build(WorkoutType type, int totalMinutes)
    {
        totalMinutes = Math.Clamp(totalMinutes, 20, 480);
        if (type == WorkoutType.Rest) return [];
        if (type == WorkoutType.Recovery) return [new("Rodaje suave", totalMinutes * 60, 45, 55)];
        if (type is WorkoutType.Endurance or WorkoutType.Race)
            return [new("Calentamiento", Math.Min(WarmupMin, totalMinutes / 4) * 60, 50, 65),
                    new(type == WorkoutType.Race ? "Ritmo de competición" : "Resistencia", Math.Max(totalMinutes - Math.Min(WarmupMin, totalMinutes / 4) - 5, 10) * 60, 60, 75),
                    new("Vuelta a la calma", 5 * 60, 45, 55)];

        // (duración del intervalo, recuperación, % bajo, % alto, etiqueta)
        var (len, rest, lo, hi, label) = type switch
        {
            WorkoutType.Tempo => (20, 5, 76, 90, "Tempo"),
            WorkoutType.SweetSpot => (15, 5, 88, 94, "Sweet spot"),
            WorkoutType.Threshold => (10, 5, 95, 105, "Umbral"),
            _ => (4, 4, 106, 120, "VO2max"),
        };
        int main = totalMinutes - WarmupMin - CooldownMin;
        int count = Math.Clamp(main / (len + rest), 2, 6);
        int block = count * len + (count - 1) * rest;
        int filler = Math.Max(main - block, 0);

        var steps = new List<WorkoutStep> { new("Calentamiento", WarmupMin * 60, 50, 65) };
        if (filler > 0) steps.Add(new("Resistencia", filler * 60, 60, 70));
        for (int i = 1; i <= count; i++)
        {
            steps.Add(new($"{label} {i}/{count}", len * 60, lo, hi));
            if (i < count) steps.Add(new("Recuperación", rest * 60, 45, 55));
        }
        steps.Add(new("Vuelta a la calma", CooldownMin * 60, 45, 55));
        return steps;
    }

    /// <summary>TSS estimado: Σ horas · (intensidad media / 100)² · 100. Es una previsión, no una medición.</summary>
    public static double EstimateTss(IEnumerable<WorkoutStep> steps)
        => steps.Sum(s => s.DurationSeconds / 3600.0 * Math.Pow((s.PctFtpLow + s.PctFtpHigh) / 200.0, 2) * 100);

    public static int TotalSeconds(IEnumerable<WorkoutStep> steps) => steps.Sum(s => s.DurationSeconds);
}

namespace CyclingCoach.Domain.Entities;

/// <summary>Actividad importada. Los resúmenes se calculan a partir de las muestras; null = el archivo no traía ese dato.</summary>
public class Activity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AthleteId { get; set; }
    public Athlete? Athlete { get; set; }
    public required string Name { get; set; }
    public string Sport { get; set; } = "cycling";
    public DateTime StartTimeUtc { get; set; }
    public int DurationSeconds { get; set; }
    public double? DistanceMeters { get; set; }
    public double? ElevationGainMeters { get; set; }
    public int? AvgPowerWatts { get; set; }
    public int? MaxPowerWatts { get; set; }
    /// <summary>Potencia normalizada (null si no hay potencia o dura menos de 30 s).</summary>
    public int? NormalizedPowerWatts { get; set; }
    /// <summary>Mejores esfuerzos precalculados (JSON: [{seconds, watts, startSecond}]). "[]" = calculado y sin datos; null = pendiente.</summary>
    public string? BestEffortsJson { get; set; }
    public int? AvgHeartRate { get; set; }
    public int? MaxHeartRate { get; set; }
    public int? AvgCadence { get; set; }
    /// <summary>fit | tcx | csv</summary>
    public required string SourceFormat { get; set; }
    public required string SourceFileName { get; set; }
    /// <summary>SHA-256 del archivo original: evita importar dos veces el mismo archivo.</summary>
    public required string FileSha256 { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
    public List<ActivitySample> Samples { get; set; } = new();
}

/// <summary>Muestra temporal (normalmente 1 Hz). Cada canal es opcional.</summary>
public class ActivitySample
{
    public long Id { get; set; }
    public Guid ActivityId { get; set; }
    public int ElapsedSeconds { get; set; }
    public int? PowerWatts { get; set; }
    public int? HeartRate { get; set; }
    public int? Cadence { get; set; }
    public double? SpeedMps { get; set; }
    public double? AltitudeMeters { get; set; }
    public double? DistanceMeters { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}

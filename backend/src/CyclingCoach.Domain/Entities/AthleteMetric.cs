namespace CyclingCoach.Domain.Entities;

public enum MetricType { FtpWatts, WeightKg, MaxHeartRate, ThresholdHeartRate, MaxPowerWatts }

/// <summary>Registro histórico inmutable: nunca se sobrescribe, se añade un nuevo valor con fecha y método.</summary>
public class AthleteMetric
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AthleteId { get; set; }
    public Athlete? Athlete { get; set; }
    public MetricType Type { get; set; }
    public decimal Value { get; set; }
    public DateOnly EffectiveDate { get; set; }
    /// <summary>manual | test20 | ramp | estimated | imported</summary>
    public required string Method { get; set; }
    /// <summary>true cuando el valor aún no está confirmado (p. ej. peso aproximado del perfil demo).</summary>
    public bool IsProvisional { get; set; }
    public string? Notes { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
}

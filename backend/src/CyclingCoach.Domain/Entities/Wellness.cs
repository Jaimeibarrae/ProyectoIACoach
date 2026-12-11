namespace CyclingCoach.Domain.Entities;

/// <summary>Registro diario subjetivo. Fatiga/estrés/agujetas: 1 (bajo) a 5 (alto). Calidad de sueño: 1 (mala) a 5 (buena).</summary>
public class WellnessEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AthleteId { get; set; }
    public DateOnly Date { get; set; }
    public double? SleepHours { get; set; }
    public int? SleepQuality { get; set; }
    public int? Fatigue { get; set; }
    public int? Stress { get; set; }
    public int? Soreness { get; set; }
    public int? RestingHr { get; set; }
    public string? Notes { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class CoachMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AthleteId { get; set; }
    /// <summary>user | assistant</summary>
    public required string Role { get; set; }
    public required string Content { get; set; }
    public string? Model { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AppSetting
{
    public required string Key { get; set; }
    public required string Value { get; set; }
}

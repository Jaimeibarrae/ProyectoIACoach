namespace CyclingCoach.Domain.Entities;

/// <summary>Perfil del ciclista. Los valores cambiantes (FTP, peso...) viven en <see cref="AthleteMetric"/> con historial.</summary>
public class Athlete
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public DateOnly? BirthDate { get; set; }
    public int? HeightCm { get; set; }
    public string? Sex { get; set; }            // opcional
    public string Discipline { get; set; } = "road";
    public string ExperienceLevel { get; set; } = "intermediate";
    public bool IsDemo { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<AthleteMetric> Metrics { get; set; } = new();
}

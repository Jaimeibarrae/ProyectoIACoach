using CyclingCoach.Domain.Planning;

namespace CyclingCoach.Domain.Entities;

public class TrainingPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AthleteId { get; set; }
    public required string Name { get; set; }
    public PlanGoal Goal { get; set; }
    public DateOnly StartDate { get; set; }
    public int Weeks { get; set; }
    public double HoursPerWeek { get; set; }
    /// <summary>Días disponibles separados por coma (nombres de DayOfWeek).</summary>
    public string Days { get; set; } = "";
    public DateOnly? EventDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class PlannedWorkout
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AthleteId { get; set; }
    public Guid? PlanId { get; set; }
    public DateOnly Date { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public WorkoutType Type { get; set; }
    /// <summary>Pasos serializados (List&lt;WorkoutStep&gt; en JSON).</summary>
    public string StepsJson { get; set; } = "[]";
    public bool Skipped { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

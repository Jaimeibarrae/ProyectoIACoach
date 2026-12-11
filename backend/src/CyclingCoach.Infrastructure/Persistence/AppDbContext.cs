using CyclingCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CyclingCoach.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Athlete> Athletes => Set<Athlete>();
    public DbSet<AthleteMetric> AthleteMetrics => Set<AthleteMetric>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<ActivitySample> ActivitySamples => Set<ActivitySample>();
    public DbSet<TrainingPlan> TrainingPlans => Set<TrainingPlan>();
    public DbSet<PlannedWorkout> PlannedWorkouts => Set<PlannedWorkout>();
    public DbSet<WellnessEntry> WellnessEntries => Set<WellnessEntry>();
    public DbSet<CoachMessage> CoachMessages => Set<CoachMessage>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Athlete>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Sex).HasMaxLength(20);
            e.Property(x => x.Discipline).HasMaxLength(30);
            e.Property(x => x.ExperienceLevel).HasMaxLength(30);
        });
        b.Entity<AthleteMetric>(e =>
        {
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Method).HasMaxLength(30);
            e.Property(x => x.Value).HasPrecision(8, 2);
            e.HasIndex(x => new { x.AthleteId, x.Type, x.EffectiveDate });
            e.HasOne(x => x.Athlete).WithMany(a => a.Metrics).HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Activity>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Sport).HasMaxLength(30);
            e.Property(x => x.SourceFormat).HasMaxLength(10);
            e.Property(x => x.SourceFileName).HasMaxLength(260);
            e.Property(x => x.FileSha256).HasMaxLength(64);
            e.Property(x => x.BestEffortsJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.AthleteId, x.FileSha256 }).IsUnique();
            e.HasIndex(x => new { x.AthleteId, x.StartTimeUtc });
            e.HasOne(x => x.Athlete).WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<ActivitySample>(e =>
        {
            e.HasIndex(x => new { x.ActivityId, x.ElapsedSeconds });
            e.HasOne<Activity>().WithMany(a => a.Samples).HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<TrainingPlan>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Goal).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Days).HasMaxLength(80);
            e.HasOne<Athlete>().WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<PlannedWorkout>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.StepsJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.AthleteId, x.Date });
            e.HasOne<Athlete>().WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<TrainingPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<WellnessEntry>(e =>
        {
            e.Property(x => x.Notes).HasMaxLength(500);
            e.HasIndex(x => new { x.AthleteId, x.Date }).IsUnique();
            e.HasOne<Athlete>().WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<CoachMessage>(e =>
        {
            e.Property(x => x.Role).HasMaxLength(12);
            e.Property(x => x.Model).HasMaxLength(80);
            e.HasIndex(x => new { x.AthleteId, x.CreatedAt });
            e.HasOne<Athlete>().WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<AppSetting>(e => { e.HasKey(x => x.Key); e.Property(x => x.Key).HasMaxLength(60); e.Property(x => x.Value).HasMaxLength(400); });
    }
}

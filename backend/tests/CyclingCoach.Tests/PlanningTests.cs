using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CyclingCoach.Domain.Analysis;
using CyclingCoach.Domain.Planning;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CyclingCoach.Tests;

public class PlanningDomainTests
{
    [Fact] public void HrTss_one_hour_at_threshold_is_100() => Assert.Equal(100, HeartRateMetrics.HrTss(3600, 160, 160), 6);
    [Fact] public void Ftp_suggestion_is_95_percent_of_20min() { Assert.Equal(238, FtpEstimator.FromBest20Min(250)); Assert.Null(FtpEstimator.FromBest20Min(null)); }

    [Theory]
    [InlineData(WorkoutType.Endurance, 90)] [InlineData(WorkoutType.Tempo, 75)] [InlineData(WorkoutType.SweetSpot, 75)]
    [InlineData(WorkoutType.Threshold, 60)] [InlineData(WorkoutType.Vo2Max, 70)] [InlineData(WorkoutType.Recovery, 45)]
    public void Built_workout_matches_requested_duration_closely(WorkoutType t, int minutes)
    {
        var steps = WorkoutBuilder.Build(t, minutes);
        Assert.InRange(WorkoutBuilder.TotalSeconds(steps) / 60, minutes - 12, minutes + 1);   // los bloques de intervalos pueden quedar algo por debajo
        Assert.All(steps, s => Assert.True(s.PctFtpLow <= s.PctFtpHigh && s.DurationSeconds > 0));
    }

    [Fact]
    public void Tss_estimate_orders_by_intensity()
    {
        var easy = WorkoutBuilder.EstimateTss(WorkoutBuilder.Build(WorkoutType.Endurance, 60));
        var hard = WorkoutBuilder.EstimateTss(WorkoutBuilder.Build(WorkoutType.Threshold, 60));
        Assert.True(hard > easy && easy > 20);
        Assert.Equal(100, WorkoutBuilder.EstimateTss([new("x", 3600, 100, 100)]), 6);        // 1 h al FTP
    }

    static readonly DayOfWeek[] Days = [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    [Fact]
    public void Plan_uses_only_available_days_and_is_deterministic()
    {
        var req = new PlanRequest(new DateOnly(2026, 1, 5), 8, 8, Days, PlanGoal.Ftp, null);   // lunes
        var a = PlanGenerator.Generate(req); var b = PlanGenerator.Generate(req);
        Assert.Equal(a, b);
        Assert.Equal(8 * 4, a.Count);
        Assert.All(a, s => Assert.Contains(s.Date.DayOfWeek, Days));
        Assert.Equal(WorkoutType.Endurance, a.Where(s => s.Week == 1).Last().Type);              // la última jornada es el fondo largo
    }

    [Fact]
    public void Every_fourth_week_is_a_recovery_week_with_less_volume()
    {
        var s = PlanGenerator.Generate(new PlanRequest(new DateOnly(2026, 1, 5), 8, 10, Days, PlanGoal.Base, null));
        int Vol(int w) => s.Where(x => x.Week == w).Sum(x => x.Minutes);
        Assert.True(Vol(4) < Vol(3) * 0.8);
        Assert.True(Vol(8) >= Vol(4));   // la última semana de un plan sin evento no se trata como descarga
    }

    [Fact]
    public void Event_plan_tapers_and_places_the_event_on_its_date()
    {
        var ev = new DateOnly(2026, 3, 1);   // domingo, fin de la semana 8
        var s = PlanGenerator.Generate(new PlanRequest(new DateOnly(2026, 1, 5), 8, 10, Days, PlanGoal.Event, ev));
        Assert.Contains(s, x => x.Date == ev);
        Assert.True(s.Where(x => x.Week == 8).Sum(x => x.Minutes) < s.Where(x => x.Week == 7).Sum(x => x.Minutes));
        Assert.DoesNotContain(s, x => x.Date > ev);
    }

    [Fact]
    public void Plan_starting_midweek_skips_days_before_start()
    {
        var s = PlanGenerator.Generate(new PlanRequest(new DateOnly(2026, 1, 8), 4, 6, Days, PlanGoal.Base, null));   // jueves
        Assert.All(s, x => Assert.True(x.Date >= new DateOnly(2026, 1, 8)));
    }
}

public class PlanningEndpointTests
{
    static async Task<HttpClient> NewClient()
    {
        var name = Guid.NewGuid().ToString();
        var c = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(x => x.ServiceType.FullName!.Contains("DbContextOptions")).ToList()) s.Remove(d);
            s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(name));
        })).CreateClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "T" });
        return c;
    }

    [Fact]
    public async Task Create_plan_then_list_and_delete()
    {
        var c = await NewClient();
        var res = await c.PostAsJsonAsync("/api/planning/plans", new { name = "Base", goal = "Base", startDate = "2026-01-05", weeks = 4, hoursPerWeek = 6, days = new[] { "Tuesday", "Thursday", "Sunday" } });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(12, body.GetProperty("workouts").GetInt32());

        var list = await c.GetFromJsonAsync<JsonElement>("/api/planning/workouts?from=2026-01-05&to=2026-02-01");
        Assert.Equal(12, list.GetArrayLength());
        Assert.True(list[0].GetProperty("estimatedTss").GetDouble() > 0);

        var plans = await c.GetFromJsonAsync<JsonElement>("/api/planning/plans");
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/planning/plans/{plans[0].GetProperty("id").GetGuid()}")).StatusCode);
    }

    [Theory]
    [InlineData(2, 6, "Monday")]
    [InlineData(8, 1, "Monday")]
    public async Task Plan_validation_rejects_bad_input(int weeks, double hours, string day)
    {
        var c = await NewClient();
        var res = await c.PostAsJsonAsync("/api/planning/plans", new { name = "X", goal = "Base", startDate = "2026-01-05", weeks, hoursPerWeek = hours, days = new[] { day } });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Event_plan_requires_event_date()
        => Assert.Equal(HttpStatusCode.BadRequest, (await (await NewClient()).PostAsJsonAsync("/api/planning/plans", new { name = "X", goal = "Event", startDate = "2026-01-05", weeks = 8, hoursPerWeek = 6, days = new[] { "Monday" } })).StatusCode);

    [Fact]
    public async Task Workout_from_template_is_marked_done_when_an_activity_exists_that_day_and_missed_otherwise()
    {
        var c = await NewClient();
        await c.PostAsJsonAsync("/api/planning/workouts", new { date = "2026-03-01", templateId = "endurance" });
        await c.PostAsJsonAsync("/api/planning/workouts", new { date = "2026-03-02", templateId = "tempo" });
        var csv = "time,power\n2026-03-01T10:00:00Z,150\n2026-03-01T10:30:00Z,150\n";
        await c.PostAsync("/api/activities/import", new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "files", "r.csv" } });

        var list = await c.GetFromJsonAsync<JsonElement>("/api/planning/workouts?from=2026-03-01&to=2026-03-02");
        Assert.Equal("done", list[0].GetProperty("status").GetString());
        Assert.Equal("missed", list[1].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Custom_steps_are_validated()
    {
        var c = await NewClient();
        var bad = await c.PostAsJsonAsync("/api/planning/workouts", new { date = "2026-03-01", name = "X", type = "Tempo", steps = new[] { new { label = "a", durationSeconds = 600, pctFtpLow = 120, pctFtpHigh = 100 } } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Update_can_skip_and_move_a_workout()
    {
        var c = await NewClient();
        var created = await (await c.PostAsJsonAsync("/api/planning/workouts", new { date = "2099-01-01", templateId = "recovery" })).Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync($"/api/planning/workouts/{id}", new { date = "2099-01-02", skipped = true })).StatusCode);
        var list = await c.GetFromJsonAsync<JsonElement>("/api/planning/workouts?from=2099-01-01&to=2099-01-03");
        Assert.Equal("skipped", list[0].GetProperty("status").GetString());
        Assert.Equal("2099-01-02", list[0].GetProperty("date").GetString());
    }

    [Fact]
    public async Task Bad_range_is_400()
        => Assert.Equal(HttpStatusCode.BadRequest, (await (await NewClient()).GetAsync("/api/planning/workouts?from=2026-03-05&to=2026-03-01")).StatusCode);
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CyclingCoach.Domain.Recovery;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CyclingCoach.Tests;

public class ReadinessRulesTests
{
    static readonly DateOnly Today = new(2026, 6, 10);
    static WellnessDay Day(int ago, double? sleep = 8, int? sq = 4, int? fa = 2, int? st = 2, int? so = 2, int? hr = 50) => new(Today.AddDays(-ago), sleep, sq, fa, st, so, hr);

    [Fact] public void No_data_is_unknown() => Assert.Equal(ReadinessLevel.Unknown, ReadinessRules.Evaluate(new(Today, null, null, [])).Level);

    [Fact]
    public void Healthy_entries_are_green()
    {
        var r = ReadinessRules.Evaluate(new(Today, -5, 2, [Day(0), Day(1), Day(2)]));
        Assert.Equal(ReadinessLevel.Green, r.Level); Assert.Empty(r.Flags);
    }

    [Fact]
    public void Single_flag_is_amber()
    {
        var r = ReadinessRules.Evaluate(new(Today, 0, 0, [Day(0, sleep: 5), Day(1, sleep: 5.5), Day(2, sleep: 5)]));
        Assert.Equal(ReadinessLevel.Amber, r.Level); Assert.Single(r.Flags);
    }

    [Fact]
    public void High_load_plus_a_wellness_flag_is_red()
    {
        var r = ReadinessRules.Evaluate(new(Today, -35, 3, [Day(0, fa: 5), Day(1, fa: 4)]));
        Assert.Equal(ReadinessLevel.Red, r.Level);
    }

    [Fact]
    public void Heavy_load_alone_is_only_amber()
        => Assert.Equal(ReadinessLevel.Amber, ReadinessRules.Evaluate(new(Today, -40, 2, [Day(0)])).Level);

    [Fact]
    public void Three_wellness_flags_are_red()
        => Assert.Equal(ReadinessLevel.Red, ReadinessRules.Evaluate(new(Today, 0, 0, [Day(0, sleep: 4, fa: 5, st: 5)])).Level);

    [Fact]
    public void Raised_resting_hr_against_baseline_is_flagged()
    {
        var entries = new List<WellnessDay> { Day(0, hr: 62), Day(1, hr: 61) };
        for (int i = 4; i < 12; i++) entries.Add(Day(i, hr: 50));
        Assert.Contains(ReadinessRules.Evaluate(new(Today, 0, 0, entries)).Flags, f => f.Contains("FC en reposo"));
    }

    [Fact]
    public void Old_entries_are_ignored()
        => Assert.False(ReadinessRules.Evaluate(new(Today, 0, 0, [Day(5, sleep: 3)])).HasRecentWellness);
}

public class RecoveryEndpointTests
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
    static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

    [Fact]
    public async Task Upsert_replaces_the_same_day_and_validates()
    {
        var c = await NewClient();
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync($"/api/recovery/entries/{Today}", new { sleepHours = 7, fatigue = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync($"/api/recovery/entries/{Today}", new { sleepHours = 8, fatigue = 3 })).StatusCode);
        var rows = await c.GetFromJsonAsync<JsonElement>($"/api/recovery/entries?from={Today}&to={Today}");
        Assert.Equal(1, rows.GetArrayLength()); Assert.Equal(8, rows[0].GetProperty("sleepHours").GetDouble());

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync($"/api/recovery/entries/{Today}", new { fatigue = 9 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync($"/api/recovery/entries/{Today}", new { })).StatusCode);
    }

    [Fact]
    public async Task Adapt_turns_next_hard_session_into_recovery_when_red()
    {
        var c = await NewClient();
        for (int i = 0; i < 3; i++)
            await c.PutAsJsonAsync($"/api/recovery/entries/{DateTime.UtcNow.AddDays(-i):yyyy-MM-dd}", new { sleepHours = 4, fatigue = 5, stress = 5 });
        await c.PostAsJsonAsync("/api/planning/workouts", new { date = Today, templateId = "threshold" });

        var a = await c.GetFromJsonAsync<JsonElement>("/api/recovery/assessment");
        Assert.Equal("Red", a.GetProperty("level").GetString());

        var res = await (await c.PostAsync("/api/recovery/adapt", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(res.GetProperty("changed").GetBoolean());
        var w = await c.GetFromJsonAsync<JsonElement>($"/api/planning/workouts?from={Today}&to={Today}");
        Assert.Equal("Recovery", w[0].GetProperty("type").GetString());
    }

    [Fact]
    public async Task Adapt_does_nothing_when_green()
    {
        var c = await NewClient();
        await c.PutAsJsonAsync($"/api/recovery/entries/{Today}", new { sleepHours = 8, sleepQuality = 4, fatigue = 1, stress = 1, soreness = 1 });
        await c.PostAsJsonAsync("/api/planning/workouts", new { date = Today, templateId = "threshold" });
        var res = await (await c.PostAsync("/api/recovery/adapt", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(res.GetProperty("changed").GetBoolean());
    }
}

using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CyclingCoach.Domain.Analysis;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CyclingCoach.Tests;

public class PowerMetricsTests
{
    static double[] Constant(double w, int s) => Enumerable.Repeat(w, s).ToArray();

    [Fact] public void Np_of_constant_power_equals_that_power() => Assert.Equal(200, PowerMetrics.NormalizedPower(Constant(200, 600))!.Value, 6);
    [Fact] public void Np_needs_at_least_30_seconds() => Assert.Null(PowerMetrics.NormalizedPower(Constant(200, 29)));

    [Fact]
    public void Np_is_higher_than_average_for_variable_power()
    {
        var w = Enumerable.Range(0, 1200).Select(i => i / 60 % 2 == 0 ? 100.0 : 300.0).ToArray();   // media 200 W
        Assert.True(PowerMetrics.NormalizedPower(w)! > 200);
    }

    [Fact] public void One_hour_at_ftp_is_100_tss() => Assert.Equal(100, PowerMetrics.Tss(3600, 250, 250), 6);
    [Fact] public void Tss_scales_with_intensity_squared() => Assert.Equal(12.5, PowerMetrics.Tss(1800, 125, 250), 6);   // 0,5 h · IF² 0,25 · 100

    [Fact]
    public void Short_gaps_hold_last_value_and_long_gaps_are_zero()
    {
        var a = PowerMetrics.ToOneHertz([(0, 100), (4, 200), (100, 300)]);
        Assert.Equal(101, a.Length);
        Assert.Equal(100, a[3]);     // hueco de 4 s: mantiene
        Assert.Equal(0, a[50]);      // pausa de 96 s: 0 W
        Assert.Equal(300, a[100]);
    }

    [Fact]
    public void Best_effort_finds_the_peak_window()
    {
        var w = Constant(100, 100); for (int i = 40; i < 50; i++) w[i] = 400;
        var r = PowerMetrics.BestEffort(w, 10)!.Value;
        Assert.Equal(400, r.Watts); Assert.Equal(40, r.StartSecond);
        Assert.Null(PowerMetrics.BestEffort(w, 101));
    }

    [Fact]
    public void Load_single_day_follows_exponential_averages_and_tsb_convention()
    {
        var d = new DateOnly(2026, 5, 1);
        var p = TrainingLoad.Compute(new Dictionary<DateOnly, double> { [d] = 100 }, d.AddDays(1));
        Assert.Equal(2, p.Count);
        Assert.Equal(100.0 / 42, p[0].Ctl, 6);
        Assert.Equal(100.0 / 7, p[0].Atl, 6);
        Assert.Equal(0 - 100.0 / 7, p[0].Tsb, 6);                    // CTL(ayer)=0 − ATL(hoy)
        Assert.Equal(p[0].Ctl - p[1].Atl, p[1].Tsb, 6);               // CTL(ayer) − ATL(hoy)
        Assert.Equal(0, p[1].Tss);                                    // día sin entrenar
    }
}

public class AnalysisEndpointTests
{
    static HttpClient NewClient() => new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(s =>
    {
        foreach (var d in s.Where(x => x.ServiceType.FullName!.Contains("DbContextOptions")).ToList()) s.Remove(d);
        var name = Guid.NewGuid().ToString();
        s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(name));
    })).CreateClient();

    static string RideCsv(DateTime start, int seconds, int watts)
    {
        var sb = new StringBuilder("time,power\n");
        for (int i = 0; i < seconds; i++) sb.Append(start.AddSeconds(i).ToString("yyyy-MM-ddTHH:mm:ssZ")).Append(',').Append(watts).Append('\n');
        return sb.ToString();
    }

    [Fact]
    public async Task Load_and_detail_compute_tss_from_ftp_at_the_time()
    {
        var c = NewClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "T" });
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "FtpWatts", value = 200, effectiveDate = "2020-01-01", method = "manual" });
        var start = DateTime.UtcNow.Date;   // hoy (UTC) a las 00:00; 30 min a 200 W = 50 TSS
        var up = await c.PostAsync("/api/activities/import", new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(RideCsv(start, 1800, 200))), "files", "r.csv" } });
        var id = (await up.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("results")[0].GetProperty("activityId").GetGuid();

        var detail = (await c.GetFromJsonAsync<JsonElement>($"/api/activities/{id}")).GetProperty("analysis");
        Assert.Equal(200, detail.GetProperty("normalizedPowerWatts").GetInt32());
        Assert.Equal(1.0, detail.GetProperty("intensityFactor").GetDouble());
        Assert.Equal(50, detail.GetProperty("tss").GetDouble());

        var load = await c.GetFromJsonAsync<JsonElement>("/api/analysis/load?days=30");
        Assert.True(load.GetProperty("hasData").GetBoolean());
        Assert.Equal(1.2, load.GetProperty("current").GetProperty("ctl").GetDouble());   // 50/42
        Assert.Equal(50, load.GetProperty("series").EnumerateArray().Last().GetProperty("tss").GetDouble());
    }

    [Fact]
    public async Task Without_ftp_there_is_no_tss_and_it_is_reported()
    {
        var c = NewClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "T" });
        await c.PostAsync("/api/activities/import", new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(RideCsv(DateTime.UtcNow.AddHours(-2), 600, 180))), "files", "r.csv" } });
        var load = await c.GetFromJsonAsync<JsonElement>("/api/analysis/load");
        Assert.False(load.GetProperty("hasData").GetBoolean());
        Assert.Equal(1, load.GetProperty("activitiesWithoutTss").GetInt32());
    }

    [Fact]
    public async Task Power_curve_returns_best_efforts()
    {
        var c = NewClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "T" });
        await c.PostAsync("/api/activities/import", new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(RideCsv(DateTime.UtcNow.AddHours(-2), 400, 250))), "files", "r.csv" } });
        var pts = (await c.GetFromJsonAsync<JsonElement>("/api/analysis/power-curve")).GetProperty("points").EnumerateArray().ToList();
        Assert.Contains(pts, p => p.GetProperty("seconds").GetInt32() == 300 && p.GetProperty("watts").GetDouble() == 250);
        Assert.DoesNotContain(pts, p => p.GetProperty("seconds").GetInt32() == 600);      // la salida dura 400 s
    }
}

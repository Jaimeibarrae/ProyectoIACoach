using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CyclingCoach.Tests;

public class AthleteEndpointsTests
{
    static HttpClient NewClient()
    {
        var dbName = Guid.NewGuid().ToString();
        return new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(x => x.ServiceType.FullName!.Contains("DbContextOptions")).ToList()) s.Remove(d);
            s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        })).CreateClient();
    }

    [Fact]
    public async Task Get_without_profile_is_404()
        => Assert.Equal(HttpStatusCode.NotFound, (await NewClient().GetAsync("/api/athlete")).StatusCode);

    [Fact]
    public async Task Metric_requires_profile()
    {
        var res = await NewClient().PostAsJsonAsync("/api/athlete/metrics", new { type = "FtpWatts", value = 250, method = "manual" });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Profile_and_metric_history_flow()
    {
        var c = NewClient();
        Assert.Equal(HttpStatusCode.Created, (await c.PutAsJsonAsync("/api/athlete", new { name = "Test", heightCm = 175 })).StatusCode);

        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "FtpWatts", value = 240, effectiveDate = "2026-01-01", method = "manual" });
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "FtpWatts", value = 255, effectiveDate = "2026-06-01", method = "test20" });

        var json = await c.GetFromJsonAsync<JsonElement>("/api/athlete");
        var ftp = json.GetProperty("currentMetrics").EnumerateArray().Single();
        Assert.Equal(255, ftp.GetProperty("value").GetDecimal());

        var history = await c.GetFromJsonAsync<JsonElement>("/api/athlete/metrics?type=FtpWatts");
        Assert.Equal(2, history.GetArrayLength());   // historial inmutable: el anterior se conserva
    }

    [Theory]
    [InlineData("FtpWatts", 5000, "manual")]
    [InlineData("FtpWatts", 250, "bogus")]
    public async Task Invalid_metric_is_rejected(string type, decimal value, string method)
    {
        var c = NewClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "Test" });
        var res = await c.PostAsJsonAsync("/api/athlete/metrics", new { type, value, method });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}

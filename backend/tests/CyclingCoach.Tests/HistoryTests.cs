using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CyclingCoach.Tests;

public class HistoryTests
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
    public async Task Merges_activities_and_metrics_newest_first_and_filters()
    {
        var c = NewClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "T" });
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "FtpWatts", value = 240, effectiveDate = "2026-01-01", method = "manual" });
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "WeightKg", value = 70, effectiveDate = "2026-06-01", method = "manual" });
        var csv = "time,power\n2026-03-01T10:00:00Z,200\n2026-03-01T10:00:01Z,210\n";
        await c.PostAsync("/api/activities/import", new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "files", "r.csv" } });

        var all = await c.GetFromJsonAsync<JsonElement>("/api/history");
        Assert.Equal(new[] { "metric", "activity", "metric" }, all.EnumerateArray().Select(i => i.GetProperty("kind").GetString()!).ToArray());

        var onlyMetrics = await c.GetFromJsonAsync<JsonElement>("/api/history?kind=metric");
        Assert.Equal(2, onlyMetrics.GetArrayLength());
    }

    [Fact]
    public async Task Invalid_kind_is_400()
        => Assert.Equal(HttpStatusCode.BadRequest, (await NewClient().GetAsync("/api/history?kind=x")).StatusCode);

    [Fact]
    public async Task Empty_history_is_empty_list()
        => Assert.Equal(0, (await NewClient().GetFromJsonAsync<JsonElement>("/api/history")).GetArrayLength());
}

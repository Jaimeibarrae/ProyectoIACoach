using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CyclingCoach.Api.Controllers;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CyclingCoach.Tests;

public class ExportTests
{
    [Theory]
    [InlineData("simple", "simple")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("di\"ce", "\"di\"\"ce\"")]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("-2+3", "'-2+3")]
    public void Csv_escapes_and_neutralizes_formulas(string input, string expected) => Assert.Equal(expected, ExportController.Csv(input));

    [Fact] public void Csv_numbers_use_invariant_culture_and_empty_for_null() { Assert.Equal("1.5", ExportController.Csv(1.5)); Assert.Equal("", ExportController.Csv(null)); }

    [Fact]
    public async Task Exports_return_expected_content()
    {
        var name = Guid.NewGuid().ToString();
        var c = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(x => x.ServiceType.FullName!.Contains("DbContextOptions")).ToList()) s.Remove(d);
            s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(name));
        })).CreateClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "T" });
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "FtpWatts", value = 250, effectiveDate = "2026-01-01", method = "manual" });
        await c.PostAsJsonAsync("/api/planning/workouts", new { date = "2026-05-02", templateId = "endurance" });
        var csv = "time,power\n2026-05-01T10:00:00Z,200\n2026-05-01T10:00:01Z,210\n";
        var up = await (await c.PostAsync("/api/activities/import", new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "files", "=evil.csv" } })).Content.ReadFromJsonAsync<JsonElement>();
        var id = up.GetProperty("results")[0].GetProperty("activityId").GetGuid();

        var acts = await c.GetStringAsync("/api/export/activities.csv");
        Assert.Contains("pot_media_w", acts); Assert.Contains("'=evil", acts); Assert.DoesNotContain(",=evil", acts);
        Assert.Contains("FtpWatts,250", await c.GetStringAsync("/api/export/metrics.csv"));
        Assert.Contains("segundo,potencia_w", await c.GetStringAsync($"/api/export/activities/{id}/samples.csv"));

        var ics = await c.GetStringAsync("/api/export/calendar.ics");
        Assert.Contains("BEGIN:VEVENT", ics); Assert.Contains("DTSTART;VALUE=DATE:20260502", ics); Assert.EndsWith("END:VCALENDAR\r\n", ics);

        var backup = JsonDocument.Parse(await c.GetStringAsync("/api/export/backup.json")).RootElement;
        Assert.Equal("cycling-coach-backup-v1", backup.GetProperty("format").GetString());
        Assert.Equal(1, backup.GetProperty("activities").GetArrayLength());
        Assert.False(backup.TryGetProperty("samples", out _));
        Assert.True(JsonDocument.Parse(await c.GetStringAsync("/api/export/backup.json?samples=true")).RootElement.TryGetProperty("samples", out _));
    }
}

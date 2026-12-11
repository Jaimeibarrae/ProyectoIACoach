using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CyclingCoach.Tests;

/// <summary>Se ejecuta solo si TEST_PG_CONNECTION apunta a una base DESECHABLE de PostgreSQL (su nombre debe contener "test" o "qa").</summary>
public sealed class PgFactAttribute : FactAttribute
{
    public PgFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("TEST_PG_CONNECTION") is not { Length: > 0 }) Skip = "Define TEST_PG_CONNECTION (base desechable) para ejecutar las pruebas contra PostgreSQL.";
    }
}

public class PostgresIntegrationTests
{
    static string Connection()
    {
        var cs = Environment.GetEnvironmentVariable("TEST_PG_CONNECTION")!;
        var db = cs.Split(';').Select(p => p.Split('=', 2)).FirstOrDefault(p => p[0].Trim().Equals("Database", StringComparison.OrdinalIgnoreCase))?[1] ?? "";
        if (!db.Contains("test", StringComparison.OrdinalIgnoreCase) && !db.Contains("qa", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Por seguridad, estas pruebas solo se ejecutan contra bases cuyo nombre contenga 'test' o 'qa' (recibida: '{db}').");
        return cs;
    }

    [PgFact]
    public async Task Whole_flow_works_against_real_postgres()
    {
        var c = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Default", Connection())).CreateClient();
        var today = DateTime.UtcNow.Date;

        // Perfil y métricas
        Assert.True((await c.PutAsJsonAsync("/api/athlete", new { name = "PG Test", heightCm = 175 })).IsSuccessStatusCode);
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "FtpWatts", value = 200, effectiveDate = "2020-01-01", method = "manual" });
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "ThresholdHeartRate", value = 170, effectiveDate = "2020-01-01", method = "manual" });

        // Importación (único por contenido: evita choques con ejecuciones anteriores)
        var sb = new StringBuilder("time,power,hr\n");
        for (int i = 0; i < 900; i++) sb.Append(today.AddHours(6).AddSeconds(i).ToString("yyyy-MM-ddTHH:mm:ssZ")).Append(',').Append(180 + i % 7).Append(',').Append(140 + i % 5).Append('\n');
        sb.Append("# ").Append(Guid.NewGuid()).Append('\n');
        var up = await c.PostAsync("/api/activities/import", new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(sb.ToString().TrimEnd())), "files", "pg.csv" } });
        var up1 = (await up.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("results")[0];
        Assert.Equal("imported", up1.GetProperty("status").GetString());
        var id = up1.GetProperty("activityId").GetGuid();

        // Las consultas con fechas son las que fallan con Npgsql si el Kind no es UTC
        var d = today.ToString("yyyy-MM-dd");
        await c.PostAsJsonAsync("/api/planning/workouts", new { date = d, templateId = "endurance" });
        var w = await c.GetFromJsonAsync<JsonElement>($"/api/planning/workouts?from={today.AddDays(-7):yyyy-MM-dd}&to={today.AddDays(35):yyyy-MM-dd}&tzOffsetMinutes=-360");
        Assert.True(w.GetArrayLength() >= 1);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/analysis/load?days=30&tzOffsetMinutes=-360")).StatusCode);
        var curve = await c.GetFromJsonAsync<JsonElement>("/api/analysis/power-curve?days=30");
        Assert.True(curve.GetProperty("points").GetArrayLength() > 0);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/recovery/assessment?tzOffsetMinutes=-360")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/history")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/coach/context?tzOffsetMinutes=-360")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/export/backup.json")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/export/calendar.ics")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/export/activities/{id}/samples.csv")).StatusCode);

        // Borrado: las muestras y el resto de dependientes caen por cascada en la base de datos
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/activities/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/activities/{id}")).StatusCode);
    }

    [Fact]
    public void Guard_refuses_a_real_database_name()
    {
        var old = Environment.GetEnvironmentVariable("TEST_PG_CONNECTION");
        try
        {
            Environment.SetEnvironmentVariable("TEST_PG_CONNECTION", "Host=localhost;Database=cyclingcoach;Username=u;Password=p");
            Assert.Throws<InvalidOperationException>(Connection);
            Environment.SetEnvironmentVariable("TEST_PG_CONNECTION", "Host=localhost;Database=cyclingcoach_test;Username=u;Password=p");
            Assert.Contains("cyclingcoach_test", Connection());
        }
        finally { Environment.SetEnvironmentVariable("TEST_PG_CONNECTION", old); }
    }
}

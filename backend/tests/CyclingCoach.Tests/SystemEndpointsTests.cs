using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CyclingCoach.Tests;

public class SystemEndpointsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_returns_ok()
    {
        var res = await factory.CreateClient().GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Status_works_even_when_database_and_ollama_are_down()
    {
        // Puertos sin servicio: la app debe responder 200 informando fallos, no caerse.
        var client = factory.WithWebHostBuilder(b => b.UseSetting("Ollama:BaseUrl", "http://localhost:1")
            .UseSetting("ConnectionStrings:Default", "Host=localhost;Port=1;Database=x;Username=x;Password=x;Timeout=1")).CreateClient();
        var res = await client.GetAsync("/api/system/status");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(json.GetProperty("database").GetProperty("ok").GetBoolean());
        Assert.False(json.GetProperty("ollama").GetProperty("available").GetBoolean());
        Assert.True(json.GetProperty("backend").GetProperty("ok").GetBoolean());
    }
}

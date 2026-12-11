using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CyclingCoach.Infrastructure.Ollama;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CyclingCoach.Tests;

public class CoachTests
{
    class StubOllama(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct));
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    static async Task<HttpClient> NewClient(StubOllama? stub = null, string? model = "test-model")
    {
        var name = Guid.NewGuid().ToString();
        var c = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            if (model is not null) b.UseSetting("Ollama:Model", model);
            b.ConfigureServices(s =>
            {
                foreach (var d in s.Where(x => x.ServiceType.FullName!.Contains("DbContextOptions")).ToList()) s.Remove(d);
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(name));
                if (stub is not null) s.AddHttpClient<OllamaClient>(h => h.BaseAddress = new Uri("http://stub")).ConfigurePrimaryHttpMessageHandler(() => stub);
            });
        }).CreateClient();
        await c.PutAsJsonAsync("/api/athlete", new { name = "Nombre Secreto", heightCm = 180, birthDate = "1990-01-01" });
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "FtpWatts", value = 250, effectiveDate = "2026-01-01", method = "test20" });
        await c.PostAsJsonAsync("/api/athlete/metrics", new { type = "WeightKg", value = 70, effectiveDate = "2026-01-01", method = "manual", isProvisional = true });
        return c;
    }

    [Fact]
    public async Task Context_has_computed_numbers_and_never_the_athletes_name()
    {
        var c = await NewClient();
        var ctx = (await c.GetFromJsonAsync<JsonElement>("/api/coach/context")).GetProperty("context").GetString()!;
        Assert.Contains("FtpWatts: 250", ctx);
        Assert.Contains("W/kg (FTP/peso): 3.57", ctx);
        Assert.Contains("PROVISIONAL", ctx);
        Assert.DoesNotContain("Nombre Secreto", ctx);
    }

    [Fact]
    public async Task Chat_sends_system_prompt_with_data_and_stores_both_messages()
    {
        var stub = new StubOllama(HttpStatusCode.OK, """{"message":{"role":"assistant","content":"Todo bien."}}""");
        var c = await NewClient(stub);
        var res = await c.PostAsJsonAsync("/api/coach/chat", new { message = "¿Cómo voy?" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("Todo bien.", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reply").GetProperty("content").GetString());

        var sent = JsonDocument.Parse(stub.Requests.Single()).RootElement;
        Assert.Equal("test-model", sent.GetProperty("model").GetString());
        Assert.False(sent.GetProperty("stream").GetBoolean());
        var system = sent.GetProperty("messages")[0];
        Assert.Equal("system", system.GetProperty("role").GetString());
        Assert.Contains("DATOS DEL SISTEMA", system.GetProperty("content").GetString());
        Assert.Contains("FtpWatts: 250", system.GetProperty("content").GetString());

        var msgs = await c.GetFromJsonAsync<JsonElement>("/api/coach/messages");
        Assert.Equal(new[] { "user", "assistant" }, msgs.EnumerateArray().Select(m => m.GetProperty("role").GetString()!).ToArray());
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync("/api/coach/messages")).StatusCode);
        Assert.Equal(0, (await c.GetFromJsonAsync<JsonElement>("/api/coach/messages")).GetArrayLength());
    }

    [Fact]
    public async Task Ollama_down_gives_503_and_saves_nothing()
    {
        var c = await NewClient(new StubOllama(HttpStatusCode.NotFound, "{}"));
        var res = await c.PostAsJsonAsync("/api/coach/chat", new { message = "hola" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        Assert.Contains("no está instalado", await res.Content.ReadAsStringAsync());
        Assert.Equal(0, (await c.GetFromJsonAsync<JsonElement>("/api/coach/messages")).GetArrayLength());
    }

    [Fact]
    public async Task Empty_or_too_long_message_is_rejected()
    {
        var c = await NewClient(new StubOllama(HttpStatusCode.OK, "{}"));
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/coach/chat", new { message = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/coach/chat", new { message = new string('x', 2001) })).StatusCode);
    }

    [Fact]
    public async Task Settings_persist_and_validate()
    {
        var c = await NewClient(model: null);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync("/api/coach/settings", new { model = "otro:latest", temperature = 0.5 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/coach/settings", new { temperature = 3 })).StatusCode);
        var s = await c.GetFromJsonAsync<JsonElement>("/api/coach/settings");
        Assert.Equal("otro:latest", s.GetProperty("model").GetString());
        Assert.Equal(0.5, s.GetProperty("temperature").GetDouble());
    }
}

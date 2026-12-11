using CyclingCoach.Api.Middleware;
using CyclingCoach.Infrastructure.Ollama;
using CyclingCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((ctx, lc) => lc.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console()
    .WriteTo.File("logs/api-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14));

// Cadena de conexión: variable de entorno ConnectionStrings__Default o user-secrets. Nunca en Git.
var conn = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=cyclingcoach;Username=cyclingcoach;Password=dev-only-change-me";
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(conn));

var ollamaOpts = builder.Configuration.GetSection("Ollama").Get<OllamaOptions>() ?? new();
builder.Services.AddSingleton(ollamaOpts);
builder.Services.AddHttpClient<OllamaClient>(c =>
{
    c.BaseAddress = new Uri(ollamaOpts.BaseUrl);
    c.Timeout = Timeout.InfiniteTimeSpan;      // cada llamada aplica su propio límite (estado: TimeoutSeconds; chat: ChatTimeoutSeconds)
});

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddScoped<CyclingCoach.Api.Services.AnalysisService>();
builder.Services.AddScoped<CyclingCoach.Api.Services.RecoveryService>();
builder.Services.AddScoped<CyclingCoach.Api.Services.CoachContextService>();
builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Aplica las migraciones pendientes al arrancar (desactivable con Database:MigrateOnStartup=false). Si la BD no está lista, la app arranca igualmente y lo informa en /api/system/status.
if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsRelational())
    {
        try { await db.Database.MigrateAsync(); }
        catch (Exception ex) { Log.Error(ex, "No se pudieron aplicar las migraciones al arrancar (¿está PostgreSQL iniciado?)"); }
    }
}

app.UseResponseCompression();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseSerilogRequestLogging();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseCors();
app.MapControllers();
app.Run();

public partial class Program { }

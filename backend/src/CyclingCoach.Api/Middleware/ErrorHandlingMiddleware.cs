using Microsoft.AspNetCore.Mvc;

namespace CyclingCoach.Api.Middleware;

/// <summary>Manejo centralizado de errores → application/problem+json.</summary>
public class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> log)
{
    public async Task Invoke(HttpContext ctx)
    {
        try { await next(ctx); }
        catch (Exception ex)
        {
            log.LogError(ex, "Error no controlado en {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
            ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
            ctx.Response.ContentType = "application/problem+json";
            await ctx.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = 500, Title = "Error interno", Detail = "Ocurrió un error inesperado. Revisa los logs del backend."
            });
        }
    }
}


using System.Diagnostics;

namespace API.Middlewares;

public class RequestTimingMiddleware(ILogger<RequestTimingMiddleware> _logger) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        // Stopwatch on tarkoitettu kestojen mittaamiseen, eikä siihen vaikuta kellon säätäminen
        var stopwatch = Stopwatch.StartNew();

        // Kaikki myöhemmät middlewaret ja itse action suoritetaan tämän kutsun sisällä
        await next(context);

        stopwatch.Stop();

        _logger.LogInformation("{Method} {Path} -> {StatusCode} ({ElapsedMs} ms)",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            stopwatch.ElapsedMilliseconds);
    }
}
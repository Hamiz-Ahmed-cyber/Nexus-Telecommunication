namespace Nexus.Services;

/// <summary>
/// Sits just inside UseExceptionHandler. It saves the exception, then rethrows it so the normal error page
/// (or the developer page while testing) still appears.
/// </summary>
public class ErrorLoggingMiddleware
{
    private readonly RequestDelegate _next;

    public ErrorLoggingMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext ctx, ErrorLogger logger)
    {
        try
        {
            await _next(ctx);
        }
        catch (Exception ex) when (!ctx.RequestAborted.IsCancellationRequested)
        {
            await logger.LogAsync(ctx, ex);
            throw;
        }
    }
}

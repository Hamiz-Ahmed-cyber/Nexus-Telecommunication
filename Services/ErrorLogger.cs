using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// Saves an exception to the ErrorLogs table. It uses its OWN database context (a new scope), because the
/// request's context may be the thing that failed. Logging must never throw: a failing logger would hide the real error.
/// </summary>
public class ErrorLogger
{
    private readonly IServiceScopeFactory _scopes;

    public ErrorLogger(IServiceScopeFactory scopes) => _scopes = scopes;

    public async Task LogAsync(HttpContext ctx, Exception ex)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();

            db.ErrorLogs.Add(new ErrorLog
            {
                OccurredAt = DateTime.UtcNow,
                Path = Cut(ctx.Request.Path + ctx.Request.QueryString, 300),
                HttpMethod = Cut(ctx.Request.Method, 10),
                ExceptionType = Cut(ex.GetType().FullName ?? ex.GetType().Name, 200),
                Message = Cut(ex.Message, 1000),
                StackTrace = Cut(ex.ToString(), 8000),
                Username = Cut(ctx.User.Identity?.Name ?? "anonymous", 50),
                IpAddress = ctx.Connection.RemoteIpAddress?.ToString()
            });
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            // Nothing sensible to do: the original exception must still reach the error page.
        }
    }

    private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];
}

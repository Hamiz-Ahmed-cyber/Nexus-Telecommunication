using Microsoft.AspNetCore.Authentication.Cookies;
using Nexus.Data;
using Nexus.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Database. NexusDbContext already knows the connection string (see OnConfiguring in NexusDbContext.cs).
// If your old Program.cs had its own AddDbContext line, keep that line instead of this one.
builder.Services.AddDbContext<NexusDbContext>();

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<OrderService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditService>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddSingleton<ErrorLogger>();
var app = builder.Build();

// Creates the test customer (customer1) the first time the app starts.
// Wrapped in try/catch so a DB connectivity issue at startup does not crash the web server.
using (var scope = app.Services.CreateScope())
{
    try
    {
        await DbSeeder.SeedAsync(scope.ServiceProvider);
        await AdminSeeder.SeedAsync(scope.ServiceProvider);
        await RetailSeeder.SeedAsync(scope.ServiceProvider);
        await TechnicalSeeder.SeedAsync(scope.ServiceProvider);
        await AccountsSeeder.SeedAsync(scope.ServiceProvider);
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex,
            "DbSeeder could not reach the database at startup. " +
            "The app will start anyway — seed data will be missing until the DB is reachable and the app is restarted.");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseMiddleware<ErrorLoggingMiddleware>();

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseMiddleware<MaintenanceMiddleware>();
// must come before UseAuthorization
app.UseAuthorization();

app.MapStaticAssets();

// Area pages (for example /Customer/Dashboard). This route must be above the default one.
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

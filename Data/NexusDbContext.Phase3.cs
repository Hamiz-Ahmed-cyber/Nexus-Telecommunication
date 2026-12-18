using Microsoft.EntityFrameworkCore;
using Nexus.Models;

namespace Nexus.Data;

// Third half of the DbContext (same idea as NexusDbContext.Admin.cs).
public partial class NexusDbContext
{
    public DbSet<SiteSetting> SiteSettings { get; set; } = null!;
    public DbSet<SitePage> SitePages { get; set; } = null!;
    public DbSet<ErrorLog> ErrorLogs { get; set; } = null!;
}

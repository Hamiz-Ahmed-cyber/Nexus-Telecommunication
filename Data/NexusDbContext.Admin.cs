using Microsoft.EntityFrameworkCore;
using Nexus.Models;

namespace Nexus.Data;

// Second half of the DbContext. Keeps admin additions out of the scaffolded file,
// so re-scaffolding never wipes them.
public partial class NexusDbContext
{
    public DbSet<AuditLog> AuditLogs { get; set; } = null!;
}

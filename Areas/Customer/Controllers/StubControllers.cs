// Placeholders so remaining sidebar links work. As you build each page, move its controller
// into its own file and replace the stub.
using Microsoft.AspNetCore.Mvc;
using Nexus.Data;

namespace Nexus.Areas.Customer.Controllers;

public class ConnectionsController : CustomerBaseController
{
    public ConnectionsController(NexusDbContext db) : base(db) { }
    public IActionResult Index() => View();
}

public class BillsController : CustomerBaseController
{
    public BillsController(NexusDbContext db) : base(db) { }
    public IActionResult Index() => View();
}

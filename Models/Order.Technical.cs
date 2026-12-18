namespace Nexus.Models;

// Second half of the scaffolded Order class (it is declared "partial").
// Keeps our two extra columns out of the scaffolded file, so re-scaffolding never removes them.
public partial class Order
{
    public DateTime? ScheduledDate { get; set; }
    public int? TechnicianId { get; set; }
}

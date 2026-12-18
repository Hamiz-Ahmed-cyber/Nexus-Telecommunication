using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// The rules for how an order moves through the technical stages. One place, so every screen agrees.
///
///   Pending -> UnderFeasibility -> Feasible -> Provisioning -> Completed
///                              \-> NotFeasible (can be re-checked)
/// </summary>
public static class TechnicalFlow
{
    /// <summary>Statuses that still need technical work.</summary>
    public static readonly OrderStatus[] Open =
    {
        OrderStatus.Pending, OrderStatus.UnderFeasibility, OrderStatus.Feasible,
        OrderStatus.NotFeasible, OrderStatus.Provisioning
    };

    /// <summary>Moves a technician may make by hand. Other moves happen through their own action.</summary>
    public static OrderStatus[] ManualMoves(OrderStatus from) => from switch
    {
        OrderStatus.Pending => new[] { OrderStatus.UnderFeasibility },
        OrderStatus.Feasible => new[] { OrderStatus.UnderFeasibility },
        OrderStatus.NotFeasible => new[] { OrderStatus.UnderFeasibility },
        _ => Array.Empty<OrderStatus>()
    };

    public static bool CanCheckFeasibility(OrderStatus s) =>
        s is OrderStatus.Pending or OrderStatus.UnderFeasibility or OrderStatus.Feasible or OrderStatus.NotFeasible;

    public static bool CanProvision(OrderStatus s) => s == OrderStatus.Feasible;

    public static bool CanSchedule(OrderStatus s) => s is OrderStatus.Feasible or OrderStatus.Provisioning;
}

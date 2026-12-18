namespace Nexus.Services;

/// <summary>The result of pricing one connection for one month. All amounts are rounded to 2 decimals.</summary>
public record BillCharge(decimal Plan, decimal Usage, decimal Equipment, decimal Subtotal, decimal Tax, decimal Total);

/// <summary>
/// The billing rules in one place, with no database access, so they are easy to read and to test.
///
///   Hourly              usage = hours x rate                      (Dial-Up / Broadband by the hour)
///   UnlimitedMonthly    plan  = rate every month
///   UnlimitedQuarterly  plan  = rate, billed in Jan / Apr / Jul / Oct only
///   LandlineRental      plan  = monthly rental, usage = local minutes x local rate + STD minutes x STD rate
///   Any connection with a modem or router also pays that equipment's monthly charge.
///   Tax is 12.24% of the subtotal.
/// </summary>
public static class BillingCalculator
{
    public const decimal TaxRate = 12.24m;

    public static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    public static BillCharge Compute(string billingMode, decimal baseRate, decimal? localRate, decimal? stdRate,
        int month, decimal hours, int localMinutes, int stdMinutes, decimal equipmentMonthly)
    {
        decimal plan = 0, usage = 0;

        switch (billingMode)
        {
            case "Hourly":
                usage = hours * baseRate;
                break;
            case "UnlimitedMonthly":
                plan = baseRate;
                break;
            case "UnlimitedQuarterly":
                plan = month is 1 or 4 or 7 or 10 ? baseRate : 0m;
                break;
            case "LandlineRental":
                plan = baseRate;
                usage = localMinutes * (localRate ?? 0m) + stdMinutes * (stdRate ?? 0m);
                break;
        }

        plan = Round(plan);
        usage = Round(usage);
        var equipment = Round(equipmentMonthly);
        var subtotal = plan + usage + equipment;
        var tax = Round(subtotal * TaxRate / 100m);
        return new BillCharge(plan, usage, equipment, subtotal, tax, subtotal + tax);
    }
}

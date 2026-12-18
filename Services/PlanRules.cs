namespace Nexus.Services;

/// <summary>
/// Which billing modes make sense for which kind of connection, in one place.
/// The Plans screen uses it to refuse nonsense (for example an "Unlimited quarterly" landline),
/// and the Accounts billing code understands exactly these four mode names.
/// </summary>
public static class PlanRules
{
    public const string Hourly = "Hourly";
    public const string UnlimitedMonthly = "UnlimitedMonthly";
    public const string UnlimitedQuarterly = "UnlimitedQuarterly";
    public const string LandlineRental = "LandlineRental";

    public static readonly string[] AllModes = { Hourly, UnlimitedMonthly, UnlimitedQuarterly, LandlineRental };

    /// <summary>typeCode is the connection type's one-letter code: D, B or T.</summary>
    public static string[] ModesFor(string? typeCode) => typeCode switch
    {
        "D" => new[] { Hourly, UnlimitedMonthly },
        "B" => new[] { Hourly, UnlimitedMonthly, UnlimitedQuarterly },
        "T" => new[] { LandlineRental },
        _ => Array.Empty<string>()
    };

    public static string Label(string mode) => mode switch
    {
        Hourly => "Hourly (pay per hour)",
        UnlimitedMonthly => "Unlimited, monthly",
        UnlimitedQuarterly => "Unlimited, quarterly",
        LandlineRental => "Landline rental + call charges",
        _ => mode
    };

    public static string RateMeaning(string mode) => mode switch
    {
        Hourly => "per hour",
        UnlimitedMonthly => "per month",
        UnlimitedQuarterly => "per quarter",
        LandlineRental => "monthly rental",
        _ => ""
    };
}

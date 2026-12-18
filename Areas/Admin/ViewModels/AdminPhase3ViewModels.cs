using System.ComponentModel.DataAnnotations;

namespace Nexus.Areas.Admin.ViewModels;

// ============================================================== settings
public class AdmGeneralSettingsForm
{
    [Required, StringLength(80)]
    public string CompanyName { get; set; } = "";

    [Required, EmailAddress, StringLength(120)]
    public string SupportEmail { get; set; } = "";

    [Required, StringLength(30), RegularExpression(@"^[0-9+\-\s()]+$", ErrorMessage = "Use digits, spaces, + - ( ) only.")]
    public string SupportPhone { get; set; } = "";

    [Required, StringLength(200)]
    public string Address { get; set; } = "";
}

public class AdmMaintenanceForm
{
    public bool Enabled { get; set; }

    [Required, StringLength(300)]
    public string Message { get; set; } = "";
}

public class AdmSettingsPageVm
{
    public AdmGeneralSettingsForm General { get; set; } = new();
    public AdmMaintenanceForm Maintenance { get; set; } = new();
    public int OpenErrors { get; set; }
}

// ================================================================= pages
public class AdmPageRow
{
    public int SitePageId { get; set; }
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public bool IsPublished { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}

public class AdmPageForm
{
    public int SitePageId { get; set; }

    [Required, StringLength(60)]
    [RegularExpression(@"^[a-z0-9]+(-[a-z0-9]+)*$", ErrorMessage = "Use lowercase letters, digits and single dashes, for example opening-hours.")]
    public string Slug { get; set; } = "";

    [Required, StringLength(120)]
    public string Title { get; set; } = "";

    [Required, StringLength(20000)]
    public string Body { get; set; } = "";

    public bool IsPublished { get; set; } = true;
    public bool IsNew => SitePageId == 0;
}

// =============================================================== errors
public class AdmErrorRow
{
    public int ErrorLogId { get; set; }
    public DateTime OccurredAt { get; set; }
    public string Path { get; set; } = "";
    public string HttpMethod { get; set; } = "";
    public string ExceptionType { get; set; } = "";
    public string Message { get; set; } = "";
    public string Username { get; set; } = "";
    public bool IsResolved { get; set; }
}

public class AdmErrorListVm
{
    public List<AdmErrorRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }        // open / resolved / (blank = open)
    public int OpenCount { get; set; }
    public int ResolvedOldCount { get; set; }  // resolved and older than 30 days: what Purge would remove
    public PagerVm Pager { get; set; } = new();
}

public class AdmErrorDetailsVm
{
    public AdmErrorRow Row { get; set; } = new();
    public string? StackTrace { get; set; }
    public string? IpAddress { get; set; }
}

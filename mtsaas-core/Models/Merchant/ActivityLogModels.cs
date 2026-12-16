using Microsoft.AspNetCore.Mvc;

namespace Core.Models.Merchant;

public class ActivityLogModel
{
    public int Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public string Source { get; set; } = string.Empty;
    public int? OrderId { get; set; }
    public int? OrderNumber { get; set; }
    public string? Subject { get; set; }
    public bool Succeeded { get; set; }
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Query string of GET api/activity-logs
public class ActivityLogFilterModel
{
    // A user name, an invoice number (with or without #) or a log id.
    [FromQuery(Name = "search")]
    public string? Search { get; set; }
    [FromQuery(Name = "action")]
    public string? Action { get; set; }

    // Days of the configured time zone. Both ends are included.
    [FromQuery(Name = "date_from")]
    public DateOnly? DateFrom { get; set; }
    [FromQuery(Name = "date_to")]
    public DateOnly? DateTo { get; set; }

    [FromQuery(Name = "page_number")]
    public int PageNumber { get; set; } = 1;
    [FromQuery(Name = "page_size")]
    public int PageSize { get; set; } = 20;
}

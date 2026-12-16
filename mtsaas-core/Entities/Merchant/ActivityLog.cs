using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant;

// One line of the store's activity log ("سجل النشاط"). Rows are only added, never edited.
[Table("activity_logs")]
public class ActivityLog : TenantEntityBase
{
    // One of ActivityActions
    [StringLength(40)]
    [Required]
    public string Action { get; set; } = string.Empty;

    // Who did it. Null for the public storefront.
    [StringLength(450)]
    public string? UserId { get; set; }

    // Copied when the row is written, so the log still reads well after a user is renamed or deleted.
    [StringLength(256)]
    public string? UserName { get; set; }

    // "user" (someone in the dashboard) or "store" (a customer on the storefront).
    [StringLength(20)]
    [Required]
    public string Source { get; set; } = "user";

    public int? OrderId { get; set; }
    public int? OrderNumber { get; set; }

    // The subject when it is not an order (a product name, a user name, ...).
    [StringLength(256)]
    public string? Subject { get; set; }

    public bool Succeeded { get; set; } = true;

    // A small JSON object: what changed (for example {"from":"new","to":"confirmed"}).
    [StringLength(4000)]
    public string? Details { get; set; }
}

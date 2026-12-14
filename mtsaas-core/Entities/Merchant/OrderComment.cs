using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant;

[Table("order_comments")]
public class OrderComment : TenantEntityBase
{
    public int OrderId { get; set; }

    [StringLength(256)]
    public string Author { get; set; } = string.Empty;

    [StringLength(2000)]
    public string Text { get; set; } = string.Empty;
}

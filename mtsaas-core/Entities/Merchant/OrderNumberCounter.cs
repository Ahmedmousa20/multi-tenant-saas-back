using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant;

[Table("order_number_counters")]
public class OrderNumberCounter
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int TenantId { get; set; }

    public int LastNumber { get; set; }
}

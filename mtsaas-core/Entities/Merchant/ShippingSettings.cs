using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant;

// One row per store: the carrier fee used when a governorate has no fee of its own.
[Table("shipping_settings")]
public class ShippingSettings : TenantEntityBase
{
    [Column(TypeName = "numeric(10,2)")]
    public decimal DefaultFee { get; set; }

    // true: storefront customers pay no shipping (the store pays the carrier).
    // false: they pay the carrier fee of their governorate, shown on the order form.
    public bool FreeShippingForCustomers { get; set; }
}

// What the shipping company charges the store for one order to this governorate.
// It is suggested as the customer's shipping fee and the carrier cost of a new order.
[Table("shipping_governorate_fees")]
public class ShippingGovernorateFee : TenantEntityBase
{
    [StringLength(100)]
    [Required]
    public string Governorate { get; set; } = string.Empty;

    [Column(TypeName = "numeric(10,2)")]
    public decimal Fee { get; set; }
}

// The governorates the store ships to on one day of the week (Egypt time).
[Table("shipping_schedule_entries")]
public class ShippingScheduleEntry : TenantEntityBase
{
    public DayOfWeek Weekday { get; set; }

    [StringLength(100)]
    [Required]
    public string Governorate { get; set; } = string.Empty;
}

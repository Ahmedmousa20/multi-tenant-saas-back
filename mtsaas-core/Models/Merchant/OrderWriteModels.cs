using System.ComponentModel.DataAnnotations;

namespace Core.Models.Merchant;

public class OrderWriteModel
{
    [StringLength(150), Required]
    public string CustomerName { get; set; } = string.Empty;

    [StringLength(40), Required]
    public string Phone { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Governorate { get; set; }

    [StringLength(100)]
    public string? City { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public DateOnly? FollowUpDate { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal? CarrierShippingCost { get; set; }

    [Required, MinLength(1), MaxLength(100)]
    public List<OrderWriteLineModel> Lines { get; set; } = [];
}

public class OrderEditModel : OrderWriteModel
{
    [Required]
    public uint? RowVersion { get; set; }
}

public class OrderWriteLineModel
{
    public int? Id { get; set; }
    public int ProductId { get; set; }

    // Required for a new line of a product that has variants (colour / size)
    public int? VariantId { get; set; }
    public int Quantity { get; set; }
    public int? DeliveredQuantity { get; set; }
    public decimal UnitPrice { get; set; }

    [StringLength(500)]
    public string? Specifications { get; set; }
}

public class OrderDeliveryModel
{
    [Required]
    public uint? RowVersion { get; set; }
    public decimal ShippingFee { get; set; }
    [Required]
    public decimal? CollectedAmount { get; set; }

    [Required, MinLength(1), MaxLength(100)]
    public List<OrderDeliveryLineModel> Lines { get; set; } = [];
}

public class OrderDeliveryLineModel
{
    public int Id { get; set; }
    public int DeliveredQuantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class OrderCollectionModel
{
    [Required]
    public uint? RowVersion { get; set; }

    [Required]
    public decimal? CollectedAmount { get; set; }
}

public class OrderCommentWriteModel
{
    [Required, StringLength(2000)]
    public string Text { get; set; } = string.Empty;
}

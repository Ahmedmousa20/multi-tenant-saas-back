using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant;

// A quantity package of a product ("باقات الأسعار حسب الكمية"): Quantity pieces for Price in total.
[Table("product_price_tiers")]
public class ProductPriceTier : TenantEntityBase
{
    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int Quantity { get; set; }

    [Column(TypeName = "numeric(10,2)")]
    public decimal Price { get; set; }
}

// What the store spent on a product on one day (Egypt time). Used by the daily profitability page.
[Table("product_daily_expenses")]
public class ProductDailyExpense : TenantEntityBase
{
    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public DateOnly Date { get; set; }

    [Column(TypeName = "numeric(12,2)")]
    public decimal AdSpend { get; set; }

    [Column(TypeName = "numeric(12,2)")]
    public decimal OtherExpenses { get; set; }
}

namespace Core.Models.Merchant;

// POST api/orders/overview: the dashboard ("نظرة عامة"). Days are days of the configured time zone.
public class OrderOverviewFilterModel
{
    // Status cards: orders created in this range (default: today).
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }

    // Daily chart range (default: the last 30 days up to today).
    public DateOnly? ChartFrom { get; set; }
    public DateOnly? ChartTo { get; set; }

    public int? ProductId { get; set; }
}

public class OrderOverviewModel
{
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public int Total { get; set; }

    // Every status of OrderStatuses, 0 when there is none.
    public Dictionary<string, int> StatusCounts { get; set; } = [];

    public DateOnly ChartFrom { get; set; }
    public DateOnly ChartTo { get; set; }
    public int ChartTotal { get; set; }
    public List<DailyCountModel> Daily { get; set; } = [];
}

public class DailyCountModel
{
    public DateOnly Date { get; set; }
    public int Count { get; set; }
}

// One order line of one product, with what the reports need from its order. Read only.
public class ProductOrderFact
{
    public int OrderId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int? DeliveredQuantity { get; set; }
    public decimal UnitPrice { get; set; }

    // The piece cost saved on the order line when it was added (not the product's cost now).
    public decimal UnitCost { get; set; }
    public decimal CarrierShippingCost { get; set; }

    // Shipping fee the customer paid on the order (0 when shipping was free for the customer).
    public decimal CustomerShippingFee { get; set; }

    // Sum of every line of the order (unit price x delivered or ordered quantity), to share the carrier cost.
    public decimal OrderProductsTotal { get; set; }
}

// GET api/products/{id}/analytics ("إحصائيات المنتج")
public class ProductAnalyticsModel
{
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public int TotalOrders { get; set; }
    public int ConfirmedOrders { get; set; }
    public int ShippedOrders { get; set; }
    public int DeliveredOrders { get; set; }
    public int LateShippedOrders { get; set; }

    // Orders whose status is "shipped" now (at the carrier, not delivered yet), and their share of the confirmed ones.
    public int InShippingOrders { get; set; }
    public decimal InShippingRate { get; set; }

    // Pieces ordered, at the carrier and delivered: the totals of the package distribution.
    public int TotalPieces { get; set; }
    public int InShippingPieces { get; set; }
    public int DeliveredPieces { get; set; }
    public decimal ConfirmationRate { get; set; }
    public decimal ShippedRate { get; set; }
    public decimal DeliveryRate { get; set; }

    // Orders grouped by the quantity of this product in the order.
    public List<ProductPackageStatModel> Packages { get; set; } = [];
}

public class ProductPackageStatModel
{
    public int Quantity { get; set; }
    public int TotalOrders { get; set; }
    public int ShippedOrders { get; set; }
    public int DeliveredOrders { get; set; }
    public decimal DeliveryRate { get; set; }
}

// GET api/products/{id}/profitability ("ربحية المنتج")
public class ProductProfitabilityModel
{
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public decimal UnitCost { get; set; }
    public decimal NetSales { get; set; }

    // Null when a day with orders has no expenses entered.
    public decimal? Expenses { get; set; }
    public decimal? Profit { get; set; }
    public decimal? Margin { get; set; }
    public int MissingExpenseDays { get; set; }

    // Days with orders or expenses whose expenses were entered: expenses, profit and margin cover these days.
    public int CompleteDays { get; set; }
    public List<ProductProfitabilityDayModel> Days { get; set; } = [];
}

public class ProductProfitabilityDayModel
{
    public DateOnly Date { get; set; }
    public int FollowUpOrders { get; set; }
    public int TotalOrders { get; set; }
    public int ConfirmedOrders { get; set; }
    public int DeliveredOrders { get; set; }
    public decimal? AdSpend { get; set; }
    public decimal? OtherExpenses { get; set; }

    // Cost per result: ad spend / total orders.
    public decimal? CostPerResult { get; set; }
    public decimal? CostPerDeliveredOrder { get; set; }
    public decimal NetSales { get; set; }

    // Parts of Expenses the server works out itself (shown even when the day's expenses were not entered):
    // pieces delivered, their cost (unit cost x pieces) and the shipping the store pays (carrier cost minus
    // what customers paid; can be negative).
    public int DeliveredPieces { get; set; }

    // Piece cost of the day's delivered pieces, from the cost saved on each order line (an average when the
    // lines were made at different costs). Null when nothing was delivered.
    public decimal? UnitCost { get; set; }
    public decimal ProductCost { get; set; }
    public decimal ShippingCost { get; set; }

    public decimal? Expenses { get; set; }
    public decimal? Profit { get; set; }
    public decimal? Margin { get; set; }

    // false when the day has orders but no expenses entered.
    public bool IsComplete { get; set; }
}

public class ProductExpenseWriteModel
{
    public DateOnly Date { get; set; }
    public decimal AdSpend { get; set; }
    public decimal OtherExpenses { get; set; }
}

public class ProductPriceTierModel
{
    public int? Id { get; set; }
    public int Quantity { get; set; }
    public decimal Price { get; set; }
}

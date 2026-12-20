using Core.Constants;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.Models.Merchant;
using Services.Error;

namespace Services.Modules.Merchant.Products;

// Archive, product statistics and daily profitability.
public partial class ProductService
{
    private const decimal MaxExpense = 9_999_999_999.99m;

    // Statuses after the customer confirmed the order.
    private static readonly HashSet<string> ConfirmedStatuses =
    [
        OrderStatuses.Confirmed, OrderStatuses.Shipped, OrderStatuses.Delivered, OrderStatuses.Returned, OrderStatuses.Refused
    ];

    // Final statuses: every other order is still being followed up (not delivered, returned, refused or cancelled yet).
    private static readonly HashSet<string> FinalStatuses =
    [
        OrderStatuses.Delivered, OrderStatuses.Returned, OrderStatuses.Refused, OrderStatuses.Cancelled
    ];

    // Orders that reached the shipping company.
    private static readonly HashSet<string> ShippedStatuses =
    [
        OrderStatuses.Shipped, OrderStatuses.Delivered, OrderStatuses.Returned, OrderStatuses.Refused
    ];

    // A shipped order still not delivered after this many days is late.
    private const int LateShippingDays = 5;

    public async Task<ProductCountsModel> GetCountsAsync() => new()
    {
        Active = await _repository.CountAsync(p => p.IsActive),
        Archived = await _repository.CountAsync(p => !p.IsActive),
    };

    public async Task<ProductModel> SetArchivedAsync(int id, bool archived)
    {
        var product = await LoadProductAsync(id);
        if (product.IsActive == !archived)
            return await GetByIdAsync(id);

        product.IsActive = !archived;
        await _repository.SaveChangesAsync();
        await _activityLog.LogAsync(archived ? ActivityActions.ProductArchived : ActivityActions.ProductRestored, subject: product.Name);
        return await GetByIdAsync(id);
    }

    public async Task<ProductAnalyticsModel> GetAnalyticsAsync(int id, DateOnly? dateFrom, DateOnly? dateTo)
    {
        await LoadProductAsync(id);
        ValidateDays(dateFrom, dateTo);

        var facts = await _orderRepository.GetProductFactsAsync(id,
            dateFrom is DateOnly from ? _clock.StartOfDayUtc(from) : null,
            dateTo is DateOnly to ? _clock.StartOfDayUtc(to.AddDays(1)) : null);

        // One order can hold the product on two lines: count it once with the sum of its quantities.
        var orders = facts.GroupBy(fact => fact.OrderId)
            .Select(group => new
            {
                Status = group.First().Status,
                CreatedAt = group.First().CreatedAt,
                Quantity = group.Sum(fact => fact.Quantity),
            })
            .ToList();

        var lateLimit = _clock.UtcNow.AddDays(-LateShippingDays);
        var confirmed = orders.Count(order => ConfirmedStatuses.Contains(order.Status));
        var shipped = orders.Count(order => ShippedStatuses.Contains(order.Status));
        var delivered = orders.Count(order => order.Status == OrderStatuses.Delivered);
        var inShipping = orders.Count(order => order.Status == OrderStatuses.Shipped);

        return new ProductAnalyticsModel
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            TotalOrders = orders.Count,
            ConfirmedOrders = confirmed,
            ShippedOrders = shipped,
            DeliveredOrders = delivered,
            InShippingOrders = inShipping,
            InShippingRate = Rate(inShipping, confirmed),
            TotalPieces = orders.Sum(order => order.Quantity),
            InShippingPieces = orders.Where(order => order.Status == OrderStatuses.Shipped).Sum(order => order.Quantity),
            DeliveredPieces = orders.Where(order => order.Status == OrderStatuses.Delivered).Sum(order => order.Quantity),
            LateShippedOrders = orders.Count(order => order.Status == OrderStatuses.Shipped && order.CreatedAt < lateLimit),
            ConfirmationRate = Rate(confirmed, orders.Count),
            ShippedRate = Rate(shipped, confirmed),
            DeliveryRate = Rate(delivered, confirmed),
            Packages = orders.GroupBy(order => order.Quantity)
                .OrderBy(group => group.Key)
                .Select(group =>
                {
                    var packageShipped = group.Count(order => ShippedStatuses.Contains(order.Status));
                    var packageDelivered = group.Count(order => order.Status == OrderStatuses.Delivered);
                    return new ProductPackageStatModel
                    {
                        Quantity = group.Key,
                        TotalOrders = group.Count(),
                        ShippedOrders = packageShipped,
                        DeliveredOrders = packageDelivered,
                        // Share of the package's orders that were delivered
                        DeliveryRate = Rate(packageDelivered, group.Count()),
                    };
                })
                .ToList(),
        };
    }

    public async Task<ProductProfitabilityModel> GetProfitabilityAsync(int id, DateOnly? dateFrom, DateOnly? dateTo)
    {
        var product = await LoadProductAsync(id);
        var to = dateTo ?? _clock.Today;
        var from = dateFrom ?? to;
        ValidateDays(from, to);
        if (to.DayNumber - from.DayNumber > 366)
            throw new BusinessValidationException(ErrorMessages.OrderReportInvalidRange);

        var facts = await _orderRepository.GetProductFactsAsync(id, _clock.StartOfDayUtc(from), _clock.StartOfDayUtc(to.AddDays(1)));
        var expenses = (await _expenseRepository.FindByCondition(e => e.ProductId == id && e.Date >= from && e.Date <= to))
            .ToDictionary(e => e.Date);
        var factsByDay = facts.GroupBy(fact => _clock.ToLocalDate(fact.CreatedAt)).ToDictionary(group => group.Key, group => group.ToList());

        var days = new List<ProductProfitabilityDayModel>();
        for (var day = to; day >= from; day = day.AddDays(-1))
        {
            var dayFacts = factsByDay.GetValueOrDefault(day) ?? [];
            expenses.TryGetValue(day, out var expense);
            if (dayFacts.Count == 0 && expense is null)
                continue;

            days.Add(BuildDay(day, dayFacts, expense));
        }

        // Net sales need no expenses: all days. Expenses, profit and margin come from the days whose expenses
        // were entered (null when there is none); MissingExpenseDays tells the page the period is incomplete.
        var completeDays = days.Where(day => day.IsComplete).ToList();
        var netSales = days.Sum(day => day.NetSales);
        var completeNetSales = completeDays.Sum(day => day.NetSales);
        decimal? totalExpenses = completeDays.Count > 0 ? completeDays.Sum(day => day.Expenses ?? 0) : null;
        decimal? profit = totalExpenses is null ? null : completeNetSales - totalExpenses;

        return new ProductProfitabilityModel
        {
            DateFrom = from,
            DateTo = to,
            UnitCost = product.UnitCost,
            NetSales = netSales,
            Expenses = totalExpenses,
            Profit = profit,
            Margin = profit is null || completeNetSales == 0 ? null : Rate(profit.Value, completeNetSales),
            CompleteDays = completeDays.Count,
            MissingExpenseDays = days.Count(day => !day.IsComplete),
            Days = days,
        };
    }

    public async Task<ProductProfitabilityModel> SaveExpenseAsync(int id, ProductExpenseWriteModel model)
    {
        await LoadProductAsync(id);
        if (model is null || model.AdSpend < 0 || model.OtherExpenses < 0 || model.AdSpend > MaxExpense || model.OtherExpenses > MaxExpense
            || decimal.Round(model.AdSpend, 2) != model.AdSpend || decimal.Round(model.OtherExpenses, 2) != model.OtherExpenses
            || model.Date > _clock.Today)
            throw new BusinessValidationException(ErrorMessages.InvalidInput);

        var expense = (await _expenseRepository.FindByCondition(e => e.ProductId == id && e.Date == model.Date)).FirstOrDefault();
        if (expense is null)
        {
            await _expenseRepository.AddAsync(new ProductDailyExpense
            {
                ProductId = id,
                Date = model.Date,
                AdSpend = model.AdSpend,
                OtherExpenses = model.OtherExpenses,
            });
        }
        else
        {
            expense.AdSpend = model.AdSpend;
            expense.OtherExpenses = model.OtherExpenses;
            await _expenseRepository.SaveChangesAsync();
        }

        return await GetProfitabilityAsync(id, model.Date, model.Date);
    }

    #region Private Helper Methods

    private ProductProfitabilityDayModel BuildDay(DateOnly day, List<ProductOrderFact> facts, ProductDailyExpense? expense)
    {
        var orders = facts.GroupBy(fact => fact.OrderId).Select(group => group.ToList()).ToList();
        var delivered = orders.Where(lines => lines[0].Status == OrderStatuses.Delivered).ToList();

        // Net sales: what this product brought in the delivered orders.
        var netSales = delivered.SelectMany(lines => lines).Sum(LineAmount);

        // Shipping the store pays: the carrier cost of every order that reached the shipping company (shipped,
        // delivered, returned or refused), minus the shipping fee the customer paid on the delivered ones (a returned
        // or refused customer paid nothing; free shipping means a fee of 0). Both are shared between the order's
        // products by amount. Can be negative when the customer paid more than the carrier cost.
        var shipped = orders.Where(lines => ShippedStatuses.Contains(lines[0].Status)).ToList();
        var carrierCost = shipped.Sum(lines => ProductShare(lines, lines[0].CarrierShippingCost))
            - delivered.Sum(lines => ProductShare(lines, lines[0].CustomerShippingFee));
        // Each line's piece cost is the one saved when the order was made, so changing the product's cost later
        // does not change old days.
        var deliveredLines = delivered.SelectMany(lines => lines).ToList();
        var deliveredPieces = deliveredLines.Sum(line => line.DeliveredQuantity ?? line.Quantity);
        var productCost = deliveredLines.Sum(line => line.UnitCost * (line.DeliveredQuantity ?? line.Quantity));

        var isComplete = expense is not null || orders.Count == 0;
        decimal? expenses = isComplete ? decimal.Round((expense?.AdSpend ?? 0) + (expense?.OtherExpenses ?? 0) + carrierCost + productCost, 2) : null;
        decimal? profit = expenses is null ? null : netSales - expenses;

        return new ProductProfitabilityDayModel
        {
            Date = day,
            FollowUpOrders = orders.Count(lines => !FinalStatuses.Contains(lines[0].Status)),
            TotalOrders = orders.Count,
            ConfirmedOrders = orders.Count(lines => ConfirmedStatuses.Contains(lines[0].Status)),
            DeliveredOrders = delivered.Count,
            AdSpend = expense?.AdSpend,
            OtherExpenses = expense?.OtherExpenses,
            CostPerResult = expense is null || orders.Count == 0 ? null : decimal.Round(expense.AdSpend / orders.Count, 2),
            CostPerDeliveredOrder = expense is null || delivered.Count == 0 ? null : decimal.Round(expense.AdSpend / delivered.Count, 2),
            NetSales = netSales,
            DeliveredPieces = deliveredPieces,
            UnitCost = deliveredPieces == 0 ? null : decimal.Round(productCost / deliveredPieces, 2),
            ProductCost = decimal.Round(productCost, 2),
            ShippingCost = decimal.Round(carrierCost, 2),
            Expenses = expenses,
            Profit = profit,
            Margin = profit is null || netSales == 0 ? null : Rate(profit.Value, netSales),
            IsComplete = isComplete,
        };
    }

    // This product's part of an order-level amount, by the value of its lines in the order.
    private static decimal ProductShare(List<ProductOrderFact> lines, decimal orderAmount)
    {
        var orderTotal = lines[0].OrderProductsTotal;
        return orderTotal == 0 ? orderAmount : orderAmount * lines.Sum(LineAmount) / orderTotal;
    }

    private static decimal LineAmount(ProductOrderFact fact) => fact.UnitPrice * (fact.DeliveredQuantity ?? fact.Quantity);

    // Percentage with one decimal; 0 when there is nothing to divide by.
    private static decimal Rate(decimal part, decimal whole) => whole == 0 ? 0 : decimal.Round(part * 100 / whole, 1);

    private static void ValidateDays(DateOnly? from, DateOnly? to)
    {
        if (from > to)
            throw new BusinessValidationException(ErrorMessages.OrderReportInvalidRange);
    }

    private async Task<Product> LoadProductAsync(int id)
    {
        if (id <= 0)
            throw new BusinessValidationException(ErrorMessages.InvalidId);
        return await _repository.GetByIdAsync(id) ?? throw new NotFoundException(ErrorMessages.NotFound);
    }

    #endregion
}

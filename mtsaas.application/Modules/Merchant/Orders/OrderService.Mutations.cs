using Core.Constants;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.Models.Merchant;
using Services.Error;
using Services.Helper;

namespace Services.Modules.Merchant.Orders;

public partial class OrderService
{
    private const decimal MaxUnitPrice = 99_999_999.99m;
    private const decimal MaxOrderAmount = 9_999_999_999.99m;
    private const int MaxLineQuantity = 1_000_000;

    public async Task<OrderModel> CreateOrderAsync(OrderWriteModel model)
    {
        var order = new Order();
        // No carrier cost sent: the fee of the governorate from the shipping settings.
        model.CarrierShippingCost ??= await _shippingSettings.GetFeeAsync(model.Governorate);
        await ApplyEditAsync(order, model);
        await _repository.AddWithOrderNumberAsync(order);
        await _activityLog.LogAsync(ActivityActions.OrderCreated, order);
        return ConvertToDto(order);
    }

    public async Task<OrderModel> EditOrderAsync(int id, OrderEditModel model)
    {
        var order = await LoadOrderAsync(id, model.RowVersion);
        var previousStock = GetDeductedStock(order);
        var previousTotal = order.TotalAmount;
        await ApplyEditAsync(order, model);
        // A delivered order whose collected amount was still the order total follows the new total;
        // an amount the merchant set to something else stays as it is.
        if (order.Status == OrderStatuses.Delivered && order.CollectedAmount == previousTotal)
            order.CollectedAmount = order.TotalAmount;
        await SaveOrderAsync(order, previousStock);
        await _activityLog.LogAsync(ActivityActions.OrderEdited, order);
        return ConvertToDto(order);
    }

    public async Task<OrderModel> ChangeStatusAsync(int id, OrderStatusModel model)
    {
        var status = model.Status.Trim().ToLowerInvariant();
        if (!OrderStatuses.All.Contains(status))
            throw new BusinessValidationException(ErrorMessages.OrderInvalidStatus);

        var order = await LoadOrderAsync(id, model.RowVersion, includeComments: true);
        ValidateTransition(order.Status, status);
        if (model.FollowUpDate.HasValue)
            order.FollowUpDate = model.FollowUpDate;

        if (order.Status == status)
        {
            await _repository.SaveChangesAsync();
            return ConvertToDto(order);
        }

        var previousStock = GetDeductedStock(order);
        if (status == OrderStatuses.Delivered)
        {
            // Existing API callers can still mark the full order delivered.
            foreach (var line in order.Lines)
                line.DeliveredQuantity = line.Quantity;
            UpdateTotal(order);
            // Not set by the merchant yet: the customer paid the order total.
            order.CollectedAmount ??= order.TotalAmount;
        }
        if (status == OrderStatuses.Shipped && order.ShippedAt is null)
        {
            order.ShippedAt = _clock.UtcNow;
            order.ShippingDay = _clock.Today.DayOfWeek;
        }

        var previousStatus = order.Status;
        order.Status = status;
        order.StockDeducted = status == OrderStatuses.Delivered;
        await SaveOrderAsync(order, previousStock);
        await _activityLog.LogAsync(ActivityActions.OrderStatusChanged, order, details: new { from = previousStatus, to = status });
        return ConvertToDto(order);
    }

    public async Task<OrderModel> DeliverAsync(int id, OrderDeliveryModel model)
    {
        var order = await LoadOrderAsync(id, model.RowVersion);
        ValidateTransition(order.Status, OrderStatuses.Delivered);
        if (order.Status == OrderStatuses.Delivered)
            return ConvertToDto(order);

        if (model.Lines.Count != order.Lines.Count || model.Lines.Any(line => line is null)
            || model.Lines.Select(line => line.Id).Distinct().Count() != order.Lines.Count)
            throw InvalidInput();

        var updates = model.Lines.ToDictionary(line => line.Id);
        foreach (var line in order.Lines)
        {
            if (!updates.TryGetValue(line.Id, out var update)
                || update.DeliveredQuantity < 0 || update.DeliveredQuantity > line.Quantity)
                throw InvalidInput();
            line.DeliveredQuantity = update.DeliveredQuantity;
            line.UnitPrice = ValidateMoney(update.UnitPrice, MaxUnitPrice);
        }
        ValidateDeliveredItems(order);

        var previousStock = GetDeductedStock(order);
        var previousStatus = order.Status;
        order.ShippingFee = ValidateMoney(model.ShippingFee);
        order.CollectedAmount = ValidateMoney(model.CollectedAmount!.Value);
        order.Status = OrderStatuses.Delivered;
        order.StockDeducted = true;
        UpdateTotal(order);
        await SaveOrderAsync(order, previousStock);
        await _activityLog.LogAsync(ActivityActions.OrderStatusChanged, order, details: new
        {
            from = previousStatus,
            to = OrderStatuses.Delivered,
            total = order.TotalAmount,
            collected = order.CollectedAmount,
        });
        return ConvertToDto(order);
    }

    public async Task<OrderModel> UpdateCollectionAsync(int id, OrderCollectionModel model)
    {
        var order = await LoadOrderAsync(id, model.RowVersion, includeComments: true);
        var previous = order.CollectedAmount;
        order.CollectedAmount = ValidateMoney(model.CollectedAmount!.Value);
        await _repository.SaveChangesAsync();
        await _activityLog.LogAsync(ActivityActions.OrderCollectionChanged, order, details: new { from = previous, to = order.CollectedAmount });
        return ConvertToDto(order);
    }

    public async Task<OrderModel> AddCommentAsync(int id, string userId, string text)
    {
        var order = await LoadOrderAsync(id, includeComments: true);
        var author = await _repository.GetCommentAuthorAsync(userId)
            ?? throw new ForbiddenException(CommonErrorKeys.TenantMismatch);
        text = text.Trim();
        if (text.Length == 0)
            throw InvalidInput();

        var comment = new OrderComment { Author = author, Text = text };
        order.Comments.Add(comment);
        order.UpdatedAt = _clock.UtcNow;
        await _repository.SaveChangesAsync();
        return ConvertToDto(order);
    }

    public async Task DeleteOrderAsync(int id, uint rowVersion)
    {
        var order = await LoadOrderAsync(id, rowVersion);
        // Deleting an invoice has no physical effect on items already delivered.
        _repository.Remove(order);
        await _repository.SaveChangesAsync();
        await _activityLog.LogAsync(ActivityActions.OrderDeleted, order, details: new { total = order.TotalAmount });
    }

    private async Task<Order> LoadOrderAsync(int id, uint? rowVersion = null, bool includeComments = false)
    {
        if (id <= 0)
            throw new BusinessValidationException(ErrorMessages.InvalidId);
        var order = await _repository.GetWithLinesAsync(id, includeComments) ?? throw new NotFoundException(ErrorMessages.NotFound);
        if (rowVersion.HasValue && order.RowVersion != rowVersion)
            throw new ConflictException(ErrorMessages.RecordModifiedByAnotherUser);
        return order;
    }

    private async Task ApplyEditAsync(Order order, OrderWriteModel model)
    {
        var customerName = model.CustomerName.Trim();
        var phone = TextHelper.NormalizeEgyptianPhone(model.Phone);
        var governorate = model.Governorate?.Trim() ?? string.Empty;
        if (customerName.Length == 0 || model.Lines.Count == 0 || model.Lines.Any(line => line is null))
            throw InvalidInput();
        if (!TextHelper.IsEgyptianMobile(phone))
            throw new BusinessValidationException(ErrorMessages.OrderInvalidPhone);
        if (governorate.Length > 0 && !EgyptGovernorates.All.Contains(governorate))
            throw new BusinessValidationException(ErrorMessages.OrderInvalidGovernorate);

        var ids = model.Lines.Select(line => line.ProductId).Distinct().ToArray();
        var products = (await _productRepository.GetWithIncludesAndCondition(product => ids.Contains(product.Id), product => product.Variants))
            .ToDictionary(product => product.Id);
        var existing = order.Lines.ToDictionary(line => line.Id);

        var lines = new List<OrderLine>();
        foreach (var input in model.Lines)
        {
            if (!products.TryGetValue(input.ProductId, out var product)
                || input.Quantity is < 1 or > MaxLineQuantity)
                throw InvalidInput();

            var line = new OrderLine();
            if (input.Id is int lineId && !existing.Remove(lineId, out line!))
                throw InvalidInput();
            if (!product.IsActive && (line.Id == 0 || line.ProductId != product.Id))
                throw new BusinessValidationException(ErrorMessages.StoreProductNotAvailable);
            var productChanged = line.ProductId != product.Id;
            if (productChanged)
            {
                line.ProductName = product.Name;
                // A new line (or one moved to another product) takes the product's cost now; an old line keeps its own.
                line.UnitCost = product.UnitCost;
            }

            // The variant: one of this product's. A new line (or a line moved to another product) of a product
            // with variants must name one; an old line made before the product had variants may stay without.
            if (input.VariantId is int variantId)
            {
                var variant = product.Variants.FirstOrDefault(v => v.Id == variantId) ?? throw InvalidInput();
                if (!variant.IsActive && line.VariantId != variant.Id)
                    throw new BusinessValidationException(ErrorMessages.StoreProductNotAvailable);
                if (line.VariantId != variant.Id || productChanged)
                    line.VariantName = variant.DisplayName;
                line.VariantId = variant.Id;
            }
            else if (product.Variants.Count > 0 && (line.Id == 0 || productChanged || line.VariantId != null))
            {
                throw InvalidInput();
            }
            else
            {
                line.VariantId = null;
                line.VariantName = null;
            }

            line.ProductId = product.Id;
            line.Quantity = input.Quantity;
            line.UnitPrice = ValidateMoney(input.UnitPrice, MaxUnitPrice);
            line.Specifications = input.Specifications?.Trim();
            line.DeliveredQuantity = order.StockDeducted
                ? input.DeliveredQuantity ?? Math.Min(line.DeliveredQuantity ?? line.Quantity, line.Quantity)
                : null;
            if (line.DeliveredQuantity < 0 || line.DeliveredQuantity > line.Quantity)
                throw InvalidInput();
            lines.Add(line);
        }

        order.Lines = lines;
        order.CustomerName = customerName;
        order.Phone = phone;
        order.Governorate = governorate;
        order.City = model.City?.Trim() ?? string.Empty;
        order.Address = model.Address?.Trim() ?? string.Empty;
        order.Notes = model.Notes?.Trim();
        order.FollowUpDate = model.FollowUpDate;
        order.ShippingFee = ValidateMoney(model.ShippingFee);
        order.CarrierShippingCost = ValidateMoney(model.CarrierShippingCost ?? order.CarrierShippingCost);
        if (order.StockDeducted)
            ValidateDeliveredItems(order);
        UpdateTotal(order);
    }

    private static void ValidateTransition(string current, string target)
    {
        if (current == OrderStatuses.Delivered && target != current
            && target is not (OrderStatuses.Returned or OrderStatuses.Cancelled or OrderStatuses.Refused))
            throw new BusinessValidationException(ErrorMessages.OrderDeliveredStatusLocked);
    }

    private static void ValidateDeliveredItems(Order order)
    {
        if (order.Lines.All(line => line.DeliveredQuantity == 0))
            throw InvalidInput();
    }

    // The pieces taken out of the stock by this order, per product and variant
    private static Dictionary<(int ProductId, int? VariantId), int> GetDeductedStock(Order order)
    {
        if (!order.StockDeducted)
            return [];

        return order.Lines.GroupBy(line => (line.ProductId, line.VariantId))
            .ToDictionary(lines => lines.Key, lines => lines.Sum(line => line.DeliveredQuantity ?? line.Quantity));
    }

    private async Task SaveOrderAsync(Order order, Dictionary<(int ProductId, int? VariantId), int> previousStock)
    {
        var currentStock = GetDeductedStock(order);
        var adjustments = previousStock.Keys.Union(currentStock.Keys).OrderBy(key => key.ProductId).ThenBy(key => key.VariantId)
            .Select(id => (Id: id, Quantity: previousStock.GetValueOrDefault(id) - currentStock.GetValueOrDefault(id)))
            .Where(adjustment => adjustment.Quantity != 0)
            .ToArray();

        order.UpdatedAt = _clock.UtcNow;
        if (adjustments.Length == 0)
        {
            await _repository.SaveChangesAsync();
            return;
        }

        await _repository.BeginTransactionAsync();
        try
        {
            await _repository.SaveChangesAsync();
            foreach (var adjustment in adjustments)
                await _productRepository.AdjustStockAsync(adjustment.Id.ProductId, adjustment.Id.VariantId, adjustment.Quantity);
            await _repository.CommitAsync();
        }
        catch
        {
            await _repository.RollbackAsync();
            throw;
        }
    }

    private static void UpdateTotal(Order order)
        => order.TotalAmount = ValidateMoney(order.ShippingFee + order.Lines.Sum(
            line => line.UnitPrice * (line.DeliveredQuantity ?? line.Quantity)));

    private static decimal ValidateMoney(decimal amount, decimal max = MaxOrderAmount)
    {
        if (amount < 0 || amount > max || decimal.Round(amount, 2) != amount)
            throw InvalidInput();
        return amount;
    }

    private static BusinessValidationException InvalidInput() => new(ErrorMessages.InvalidInput);
}

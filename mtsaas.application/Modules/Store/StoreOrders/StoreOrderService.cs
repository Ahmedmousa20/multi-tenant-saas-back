using Core.Constants;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.Models.Store;
using Core.Tenancy;
using Infrastructure.Interfaces.Merchant;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Services.Error;
using Services.Helper;
using Core.Models.Merchant;
using Services.Modules.Merchant.ActivityLogs;
using Services.Modules.Merchant.Notifications;
using Services.Modules.Merchant.Shipping;
using Services.Security;

namespace Services.Modules.Store.StoreOrders
{
    public class StoreOrderService : IStoreOrderService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IProductRepository _productRepository;
        private readonly ITenantContext _tenantContext;
        private readonly IShippingSettingsService _shippingSettings;
        private readonly IActivityLogService _activityLog;
        private readonly ICaptchaVerifier _captcha;
        private readonly IConfiguration _configuration;
        private readonly ILogger<StoreOrderService> _logger;
        private readonly IOrderNotifier _notifier;

        public StoreOrderService(
            IOrderRepository orderRepository,
            IProductRepository productRepository,
            ITenantContext tenantContext,
            IShippingSettingsService shippingSettings,
            IActivityLogService activityLog,
            ICaptchaVerifier captcha,
            IConfiguration configuration,
            ILogger<StoreOrderService> logger,
            IOrderNotifier notifier)
        {
            _notifier = notifier;
            _captcha = captcha;
            _configuration = configuration;
            _logger = logger;
            _orderRepository = orderRepository;
            _productRepository = productRepository;
            _tenantContext = tenantContext;
            _shippingSettings = shippingSettings;
            _activityLog = activityLog;
        }

        public async Task<OrderConfirmationModel> PlaceOrderAsync(PlaceOrderModel model)
        {
            try
            {
                StoreAccess.EnsureOpen(_tenantContext);

                if (model == null)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                // The hidden bot-trap field: a person never sees it, so never fills it in.
                if (!string.IsNullOrWhiteSpace(model.Website))
                {
                    _logger.LogWarning("Order refused: bot-trap field filled in (tenant {TenantId})", _tenantContext.TenantId);
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);
                }

                if (!await _captcha.VerifyAsync(model.CaptchaToken))
                    throw new BusinessValidationException(ErrorMessages.CaptchaFailed);

                Normalize(model);
                var requested = GetRequestedLines(model);

                var productIds = requested.Select(line => line.ProductId).Distinct().ToArray();
                var products = (await _productRepository.GetWithIncludesAndCondition(
                        p => productIds.Contains(p.Id) && p.IsActive && p.Category!.IsActive,
                        p => p.PriceTiers,
                        p => p.Variants))
                    .ToDictionary(p => p.Id);

                // A double tap, a refresh or a bot resending the same form: the order already made is answered again.
                var duplicate = await FindRecentDuplicateAsync(model.Phone, requested);
                if (duplicate != null)
                    return duplicate;

                await EnsurePhoneLimitAsync(model.Phone);

                // The prices always come from the database, never from the browser.
                // A quantity package whose piece count is exactly the number of pieces of that product in the order
                // (all its colours / sizes together) sets the price of those pieces: each line keeps the price of one piece.
                // Without a package, a piece costs the variant's price, or the product price.
                var lines = new List<OrderLine>();
                decimal totalAmount = 0;
                foreach (var group in requested.GroupBy(line => line.ProductId))
                {
                    if (!products.TryGetValue(group.Key, out var product))
                        throw new BusinessValidationException(ErrorMessages.StoreProductNotAvailable);

                    var pieces = group.Sum(line => line.Quantity);
                    var tier = product.PriceTiers.FirstOrDefault(t => t.Quantity == pieces);
                    var tierUnitPrice = tier != null ? decimal.Round(tier.Price / pieces, 2) : (decimal?)null;

                    decimal productTotal = 0;
                    foreach (var input in group)
                    {
                        ProductVariant? variant = null;
                        if (product.Variants.Count > 0)
                        {
                            variant = product.Variants.FirstOrDefault(v => v.Id == input.VariantId && v.IsActive)
                                ?? throw new BusinessValidationException(ErrorMessages.StoreProductNotAvailable);
                        }
                        else if (input.VariantId != null)
                        {
                            throw new BusinessValidationException(ErrorMessages.InvalidInput);
                        }

                        var unitPrice = tierUnitPrice ?? variant?.Price ?? product.Price;
                        productTotal += unitPrice * input.Quantity;

                        // The name and the price are copied to the line: later product edits do not change this order.
                        lines.Add(new OrderLine
                        {
                            ProductId = product.Id,
                            ProductName = product.Name,
                            VariantId = variant?.Id,
                            VariantName = variant?.DisplayName,
                            UnitPrice = unitPrice,
                            UnitCost = product.UnitCost,
                            Quantity = input.Quantity
                        });
                    }

                    totalAmount += tier?.Price ?? productTotal;
                }

                // The customer pays the store's carrier fee for the governorate (shown on the order form),
                // unless the store offers free shipping. The merchant can change it on the order.
                var carrierFee = await _shippingSettings.GetFeeAsync(model.Governorate);
                var shippingFee = (await _shippingSettings.GetAsync()).FreeShippingForCustomers ? 0 : carrierFee;

                // The stock is not checked or changed here: it changes when the merchant marks the order as delivered.
                var order = new Order
                {
                    CustomerName = model.CustomerName,
                    Phone = model.Phone,
                    Governorate = model.Governorate,
                    City = model.City,
                    Address = model.Address,
                    Notes = model.Notes,
                    Status = OrderStatuses.New,
                    StockDeducted = false,
                    TotalAmount = totalAmount + shippingFee,
                    ShippingFee = shippingFee,
                    // What the carrier will charge the store.
                    CarrierShippingCost = carrierFee,
                    Lines = lines
                };

                await _orderRepository.AddWithOrderNumberAsync(order);
                await _activityLog.LogStoreOrderAsync(order);

                // The store's open dashboards hear about it at once (a repeated order above is not announced again)
                if (_tenantContext.TenantId is int tenantId)
                {
                    await _notifier.PublishAsync(tenantId, new OrderNotificationModel
                    {
                        OrderId = order.Id,
                        OrderNumber = order.OrderNumber,
                        CustomerName = order.CustomerName,
                        ProductName = lines.Count == 1 ? lines[0].ProductName : $"{lines[0].ProductName} +{lines.Count - 1}",
                        Quantity = lines.Sum(line => line.Quantity),
                        TotalAmount = order.TotalAmount,
                        CreatedAt = order.CreatedAt
                    });
                }

                return ToConfirmation(order);
            }
            catch (CustomException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable, ex);
            }
        }

        public async Task<StoreShippingFeesModel> GetShippingFeesAsync()
        {
            StoreAccess.EnsureOpen(_tenantContext);
            var settings = await _shippingSettings.GetAsync();
            return settings.FreeShippingForCustomers
                ? new StoreShippingFeesModel { FreeShipping = true }
                : new StoreShippingFeesModel { DefaultFee = settings.DefaultFee, Fees = settings.Fees };
        }

        #region Private Helper Methods

        // The basket (lines), or the single product of the older form (product_id + quantity).
        // The same product and variant twice is one line.
        private static List<PlaceOrderLineModel> GetRequestedLines(PlaceOrderModel model)
        {
            var lines = model.Lines is { Count: > 0 }
                ? model.Lines
                : new List<PlaceOrderLineModel> { new() { ProductId = model.ProductId, VariantId = model.VariantId, Quantity = model.Quantity } };

            if (lines.Count > PlaceOrderModel.MaxLines || lines.Any(line => line is null || line.ProductId <= 0 || line.Quantity < 1))
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            var merged = lines
                .GroupBy(line => (line.ProductId, line.VariantId))
                .Select(group => new PlaceOrderLineModel { ProductId = group.Key.ProductId, VariantId = group.Key.VariantId, Quantity = group.Sum(line => line.Quantity) })
                .ToList();

            if (merged.Any(line => line.Quantity > PlaceOrderModel.MaxQuantity))
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            return merged;
        }

        private static OrderConfirmationModel ToConfirmation(Order order)
        {
            var lines = order.Lines.OrderBy(line => line.Id).ToList();
            var first = lines.First();
            return new OrderConfirmationModel
            {
                OrderNumber = order.OrderNumber,
                ProductName = first.ProductName,
                Quantity = first.Quantity,
                UnitPrice = first.UnitPrice,
                TotalAmount = order.TotalAmount,
                ShippingFee = order.ShippingFee,
                Lines = lines.Select(line => new OrderConfirmationLineModel
                {
                    ProductName = line.ProductName,
                    VariantName = line.VariantName,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice
                }).ToList()
            };
        }

        // The same phone ordered the same products, variants and quantities in the last minutes
        // ("OrderProtection:DuplicateWindowMinutes", 10 by default, 0 = off).
        private async Task<OrderConfirmationModel?> FindRecentDuplicateAsync(string phone, List<PlaceOrderLineModel> requested)
        {
            var windowMinutes = _configuration.GetValue<int?>("OrderProtection:DuplicateWindowMinutes") ?? 10;
            if (windowMinutes <= 0)
                return null;

            var since = DateTime.UtcNow.AddMinutes(-windowMinutes);
            var firstProductId = requested[0].ProductId;
            var signature = Signature(requested.Select(line => (line.ProductId, line.VariantId, line.Quantity)));

            var orders = await _orderRepository.GetWithIncludesAndCondition(
                o => o.Phone == phone && o.CreatedAt >= since && o.Lines.Any(l => l.ProductId == firstProductId),
                o => o.Lines);
            var order = orders
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefault(o => Signature(o.Lines.Select(line => (line.ProductId, line.VariantId, line.Quantity))) == signature);
            if (order == null)
                return null;

            _logger.LogInformation("Duplicate order answered with order {OrderNumber} (tenant {TenantId})", order.OrderNumber, _tenantContext.TenantId);
            return ToConfirmation(order);
        }

        private static string Signature(IEnumerable<(int ProductId, int? VariantId, int Quantity)> lines)
            => string.Join(";", lines.OrderBy(line => line.ProductId).ThenBy(line => line.VariantId)
                .Select(line => $"{line.ProductId}:{line.VariantId}:{line.Quantity}"));

        // At most N orders per phone number and store in 24 hours
        // ("OrderProtection:MaxOrdersPerPhonePerDay", 5 by default, 0 = off).
        private async Task EnsurePhoneLimitAsync(string phone)
        {
            var maxPerDay = _configuration.GetValue<int?>("OrderProtection:MaxOrdersPerPhonePerDay") ?? 5;
            if (maxPerDay <= 0)
                return;

            var since = DateTime.UtcNow.AddHours(-24);
            var count = await _orderRepository.CountAsync(o => o.Phone == phone && o.CreatedAt >= since);

            if (count >= maxPerDay)
            {
                _logger.LogWarning("Order refused: {Count} orders from one phone in 24h (tenant {TenantId})", count, _tenantContext.TenantId);
                throw new TooManyRequestsException(ErrorMessages.OrderPhoneLimit);
            }
        }

        private static void Normalize(PlaceOrderModel model)
        {
            model.CustomerName = (model.CustomerName ?? string.Empty).Trim();
            model.Governorate = (model.Governorate ?? string.Empty).Trim();
            model.City = (model.City ?? string.Empty).Trim();
            model.Address = (model.Address ?? string.Empty).Trim();
            model.Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim();

            model.Phone = TextHelper.NormalizeEgyptianPhone(model.Phone ?? string.Empty);

            if (model.CustomerName.Length < 3 || model.City.Length < 2 || model.Address.Length < 5)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            if (model.Quantity < 1 || model.Quantity > PlaceOrderModel.MaxQuantity)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            if (!TextHelper.IsEgyptianMobile(model.Phone))
                throw new BusinessValidationException(ErrorMessages.OrderInvalidPhone);

            if (!EgyptGovernorates.All.Contains(model.Governorate))
                throw new BusinessValidationException(ErrorMessages.OrderInvalidGovernorate);
        }

        #endregion
    }
}

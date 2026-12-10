using Core.Constants;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.Models.Store;
using Core.Tenancy;
using Infrastructure.Interfaces.Merchant;
using Services.Error;
using Services.Helper;
using System.Text.RegularExpressions;

namespace Services.Modules.Store.StoreOrders
{
    public class StoreOrderService : IStoreOrderService
    {
        // Two customers can ask for the next order number at the same moment: the unique index
        // (tenant_id, order_number) refuses the second one, and it is tried again with the next number.
        private const int MaxOrderNumberAttempts = 5;

        // Egyptian mobile numbers: 010 / 011 / 012 / 015 + 8 digits
        private static readonly Regex PhoneRegex = new Regex("^01[0125][0-9]{8}$", RegexOptions.Compiled);

        private readonly IOrderRepository _orderRepository;
        private readonly IProductRepository _productRepository;
        private readonly ITenantContext _tenantContext;

        public StoreOrderService(
            IOrderRepository orderRepository,
            IProductRepository productRepository,
            ITenantContext tenantContext)
        {
            _orderRepository = orderRepository;
            _productRepository = productRepository;
            _tenantContext = tenantContext;
        }

        public async Task<OrderConfirmationModel> PlaceOrderAsync(PlaceOrderModel model)
        {
            try
            {
                StoreAccess.EnsureOpen(_tenantContext);

                if (model == null)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                Normalize(model);

                var products = await _productRepository.GetWithIncludesAndCondition(
                    p => p.Id == model.ProductId && p.IsActive && p.Category!.IsActive);
                var product = products.FirstOrDefault();

                if (product == null)
                    throw new BusinessValidationException(ErrorMessages.StoreProductNotAvailable);

                // The name and the price are copied to the line: later product edits do not change this order.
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
                    TotalAmount = product.Price * model.Quantity,
                    Lines = new List<OrderLine>
                    {
                        new OrderLine
                        {
                            ProductId = product.Id,
                            ProductName = product.Name,
                            UnitPrice = product.Price,
                            Quantity = model.Quantity
                        }
                    }
                };

                await SaveWithNextOrderNumber(order);

                return new OrderConfirmationModel
                {
                    OrderNumber = order.OrderNumber,
                    ProductName = product.Name,
                    Quantity = model.Quantity,
                    UnitPrice = product.Price,
                    TotalAmount = order.TotalAmount
                };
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

        #region Private Helper Methods

        private async Task SaveWithNextOrderNumber(Order order)
        {
            for (var attempt = 1; ; attempt++)
            {
                order.OrderNumber = await _orderRepository.GetNextOrderNumberAsync();

                try
                {
                    if (attempt == 1)
                    {
                        await _orderRepository.AddAsync(order);
                    }
                    else
                    {
                        // The order is already attached as "added" by the first attempt.
                        await _orderRepository.SaveChangesAsync();
                    }
                    return;
                }
                catch (ConflictException) when (attempt < MaxOrderNumberAttempts)
                {
                    // Another order took this number in the meantime: next number.
                }
            }
        }

        private static void Normalize(PlaceOrderModel model)
        {
            model.CustomerName = (model.CustomerName ?? string.Empty).Trim();
            model.Governorate = (model.Governorate ?? string.Empty).Trim();
            model.City = (model.City ?? string.Empty).Trim();
            model.Address = (model.Address ?? string.Empty).Trim();
            model.Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim();

            // "٠١٠ ١٢٣٤ ٥٦٧٨", "+20 10 1234 5678", "010-1234-5678" -> 01012345678
            var phone = TextHelper.ToLatinDigits(model.Phone ?? string.Empty);
            phone = Regex.Replace(phone, "[\\s\\-()]", string.Empty);
            if (phone.StartsWith("+20")) phone = "0" + phone.Substring(3);
            else if (phone.StartsWith("0020")) phone = "0" + phone.Substring(4);
            else if (phone.StartsWith("20") && phone.Length == 12) phone = "0" + phone.Substring(2);
            model.Phone = phone;

            if (model.CustomerName.Length < 3 || model.City.Length < 2 || model.Address.Length < 5)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            if (model.Quantity < 1 || model.Quantity > PlaceOrderModel.MaxQuantity)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            if (!PhoneRegex.IsMatch(model.Phone))
                throw new BusinessValidationException(ErrorMessages.OrderInvalidPhone);

            if (!EgyptGovernorates.All.Contains(model.Governorate))
                throw new BusinessValidationException(ErrorMessages.OrderInvalidGovernorate);
        }

        #endregion
    }
}

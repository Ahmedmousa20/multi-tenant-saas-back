using Core.Constants;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.Models.Store;
using Core.Tenancy;
using Infrastructure.Interfaces.Merchant;
using Services.Error;
using Services.Helper;

namespace Services.Modules.Store.StoreOrders
{
    public class StoreOrderService : IStoreOrderService
    {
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

                await _orderRepository.AddWithOrderNumberAsync(order);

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

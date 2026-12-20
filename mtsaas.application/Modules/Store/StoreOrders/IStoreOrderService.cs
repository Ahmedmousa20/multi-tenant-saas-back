using Core.Models.Store;

namespace Services.Modules.Store.StoreOrders
{
    public interface IStoreOrderService
    {
        // Places an order from the public storefront and returns what the confirmation page shows.
        Task<OrderConfirmationModel> PlaceOrderAsync(PlaceOrderModel model);

        // The shipping the customer pays, per governorate (the store's carrier fees), for the order form.
        Task<StoreShippingFeesModel> GetShippingFeesAsync();
    }
}

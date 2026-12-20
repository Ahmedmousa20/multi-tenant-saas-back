using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Services.Generic;

namespace Services.Modules.Merchant.Orders
{
    public interface IOrderService : IGenericService<Order, OrderModel, OrderFilterParams>
    {
        // Changes the status and applies the stock rules in one transaction.
        Task<OrderModel> ChangeStatusAsync(int id, OrderStatusModel model);
        Task<OrderModel> CreateOrderAsync(OrderWriteModel model);
        Task<OrderModel> EditOrderAsync(int id, OrderEditModel model);
        Task<OrderModel> DeliverAsync(int id, OrderDeliveryModel model);
        Task<OrderModel> UpdateCollectionAsync(int id, OrderCollectionModel model);
        Task<OrderModel> AddCommentAsync(int id, string userId, string text);
        Task DeleteOrderAsync(int id, uint rowVersion);

        // Orders still in the "new" status, optionally only those placed after a moment (the bell of the top bar).
        Task<int> CountNewOrdersAsync(DateTime? sinceUtc = null);

        // The bell panel: the latest orders still in the "new" status, newest first.
        Task<List<OrderNotificationModel>> GetLatestNewOrdersAsync(int take);

        // Dashboard: number of orders placed today.
        Task<DashboardModel> GetDashboardAsync();

        // Overview: orders per status in a date range and orders per day for the chart.
        Task<OrderOverviewModel> GetOverviewAsync(OrderOverviewFilterModel model);

        // The orders page's Excel file: the orders that match the filter, newest first.
        Task<byte[]> ExportAsync(OrderFilterParams model, string? language);
    }
}

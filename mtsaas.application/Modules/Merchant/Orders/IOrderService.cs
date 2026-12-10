using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Services.Generic;

namespace Services.Modules.Merchant.Orders
{
    public interface IOrderService : IGenericService<Order, OrderModel, OrderFilterParams>
    {
        // Changes the status and applies the stock rules in one transaction.
        Task<OrderModel> ChangeStatusAsync(int id, string status);

        // Dashboard: number of orders placed today.
        Task<DashboardModel> GetDashboardAsync();

        // Report: number of orders in a date range, optionally for one category.
        Task<OrderReportModel> GetReportAsync(OrderReportFilterModel model);
    }
}

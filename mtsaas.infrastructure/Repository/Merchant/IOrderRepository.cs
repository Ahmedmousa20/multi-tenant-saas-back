using Core.Entities.Merchant;
using Core.Models.Merchant;
using System.Linq.Expressions;

namespace Infrastructure.Interfaces.Merchant
{
    public interface IOrderRepository : IGenericRepository<Order>
    {
        // The order with its lines, tracked (for the status change).
        Task<Order?> GetWithLinesAsync(int id, bool includeComments = false);

        Task AddWithOrderNumberAsync(Order order);
        Task<string?> GetCommentAuthorAsync(string userId);

        // Number of orders per status that match the filter.
        Task<Dictionary<string, int>> CountByStatusAsync(Expression<Func<Order, bool>> filter);

        // The creation time of every order that matches the filter (for the daily chart).
        Task<List<DateTime>> GetCreatedAtAsync(Expression<Func<Order, bool>> filter);

        // The lines of one product in orders created in [fromUtc, toUtc).
        Task<List<ProductOrderFact>> GetProductFactsAsync(int productId, DateTime? fromUtc, DateTime? toUtc);

        // The latest orders still in the "new" status, newest first (the bell panel of the dashboard).
        Task<List<OrderNotificationModel>> GetLatestNewOrdersAsync(int take);
    }
}

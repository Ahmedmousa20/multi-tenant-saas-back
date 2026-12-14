using Core.Entities.Merchant;

namespace Infrastructure.Interfaces.Merchant
{
    public interface IOrderRepository : IGenericRepository<Order>
    {
        // The order with its lines, tracked (for the status change).
        Task<Order?> GetWithLinesAsync(int id, bool includeComments = false);

        Task AddWithOrderNumberAsync(Order order);
        Task<string?> GetCommentAuthorAsync(string userId);
    }
}

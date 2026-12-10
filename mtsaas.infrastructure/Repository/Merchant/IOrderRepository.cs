using Core.Entities.Merchant;

namespace Infrastructure.Interfaces.Merchant
{
    public interface IOrderRepository : IGenericRepository<Order>
    {
        // The order with its lines, tracked (for the status change).
        Task<Order?> GetWithLinesAsync(int id);

        // The next order number of the current tenant (the highest one + 1).
        Task<int> GetNextOrderNumberAsync();
    }
}

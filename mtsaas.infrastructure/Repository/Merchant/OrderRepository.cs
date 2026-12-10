using Core.Entities.Merchant;
using Infrastructure.Interfaces.Merchant;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repository.Merchant
{
    public class OrderRepository(ApplicationDBContext context) : GenericRepository<Order>(context), IOrderRepository
    {
        public async Task<Order?> GetWithLinesAsync(int id)
        {
            return await Context.Orders
                .Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == id);
        }

        // The tenant condition comes from the global query filter, so the numbers are a sequence per tenant.
        public async Task<int> GetNextOrderNumberAsync()
        {
            var lastOrderNumber = await Context.Orders.MaxAsync(o => (int?)o.OrderNumber) ?? 0;
            return lastOrderNumber + 1;
        }
    }
}

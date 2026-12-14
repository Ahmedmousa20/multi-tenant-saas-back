using Core.Entities.Merchant;
using Core.Constants;
using Core.Exceptions;
using Infrastructure.Interfaces.Merchant;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repository.Merchant
{
    public class OrderRepository(ApplicationDBContext context) : GenericRepository<Order>(context), IOrderRepository
    {
        public async Task<Order?> GetWithLinesAsync(int id, bool includeComments = false)
        {
            var query = Context.Orders.Include(o => o.Lines).AsQueryable();
            if (includeComments)
                query = query.Include(o => o.Comments).AsSplitQuery();

            return await query.FirstOrDefaultAsync(o => o.Id == id);
        }

        public async Task AddWithOrderNumberAsync(Order order)
        {
            var tenantId = Context.CurrentTenantId ?? throw new ForbiddenException(CommonErrorKeys.TenantRequired);

            await BeginTransactionAsync();
            try
            {
                // The upsert locks this tenant's counter until the order insert commits.
                await Context.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO order_number_counters (tenant_id, last_number) VALUES ({tenantId}, 1)
                    ON CONFLICT (tenant_id) DO UPDATE SET last_number = order_number_counters.last_number + 1
                    """);
                order.OrderNumber = await Context.Set<OrderNumberCounter>()
                    .Where(counter => counter.TenantId == tenantId)
                    .Select(counter => counter.LastNumber)
                    .SingleAsync();
                await AddAsync(order);
                await CommitAsync();
            }
            catch
            {
                await RollbackAsync();
                throw;
            }
        }

        public Task<string?> GetCommentAuthorAsync(string userId) => Context.Users
            .Where(user => user.Id == userId && user.TenantId == Context.CurrentTenantId)
            .Select(user => user.UserName)
            .SingleOrDefaultAsync();
    }
}

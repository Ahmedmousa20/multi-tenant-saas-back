using Core.Entities.Merchant;
using Core.Models.Merchant;
using System.Linq.Expressions;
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
    
        public async Task<Dictionary<string, int>> CountByStatusAsync(Expression<Func<Order, bool>> filter)
            => await Context.Orders.Where(filter)
                .GroupBy(order => order.Status)
                .Select(group => new { Status = group.Key, Count = group.Count() })
                .ToDictionaryAsync(row => row.Status, row => row.Count);

        public Task<List<DateTime>> GetCreatedAtAsync(Expression<Func<Order, bool>> filter)
            => Context.Orders.Where(filter).Select(order => order.CreatedAt).ToListAsync();

        public Task<List<OrderNotificationModel>> GetLatestNewOrdersAsync(int take)
            => Context.Orders.AsNoTracking()
                .Where(order => order.Status == OrderStatuses.New)
                .OrderByDescending(order => order.CreatedAt)
                .Take(take)
                .Select(order => new OrderNotificationModel
                {
                    OrderId = order.Id,
                    OrderNumber = order.OrderNumber,
                    CustomerName = order.CustomerName,
                    ProductName = order.Lines.OrderBy(line => line.Id).Select(line => line.ProductName).FirstOrDefault() ?? string.Empty,
                    Quantity = order.Lines.Sum(line => line.Quantity),
                    TotalAmount = order.TotalAmount,
                    CreatedAt = order.CreatedAt
                })
                .ToListAsync();

        public Task<List<ProductOrderFact>> GetProductFactsAsync(int productId, DateTime? fromUtc, DateTime? toUtc)
        {
            var lines = Context.OrderLines.Where(line => line.ProductId == productId);
            if (fromUtc != null)
                lines = lines.Where(line => line.Order!.CreatedAt >= fromUtc);
            if (toUtc != null)
                lines = lines.Where(line => line.Order!.CreatedAt < toUtc);

            return lines.Select(line => new ProductOrderFact
            {
                OrderId = line.OrderId,
                CreatedAt = line.Order!.CreatedAt,
                Status = line.Order.Status,
                Quantity = line.Quantity,
                DeliveredQuantity = line.DeliveredQuantity,
                UnitPrice = line.UnitPrice,
                UnitCost = line.UnitCost,
                CarrierShippingCost = line.Order.CarrierShippingCost,
                CustomerShippingFee = line.Order.ShippingFee,
                OrderProductsTotal = line.Order.Lines.Sum(other => other.UnitPrice * (other.DeliveredQuantity ?? other.Quantity)),
            }).ToListAsync();
        }
    }
}

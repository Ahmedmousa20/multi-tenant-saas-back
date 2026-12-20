using Core.Entities.Merchant;
using Infrastructure.Interfaces.Merchant;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repository.Merchant
{
    public class ProductRepository(ApplicationDBContext context) : GenericRepository<Product>(context), IProductRepository
    {
        // UPDATE products SET stock_quantity = stock_quantity + @change WHERE id = @id AND tenant_id = @currentTenant
        // (the tenant condition comes from the global query filter).
        public async Task AdjustStockAsync(int productId, int? variantId, int quantityChange)
        {
            await Context.Products
                .Where(p => p.Id == productId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.StockQuantity, p => p.StockQuantity + quantityChange));

            if (variantId is int id)
            {
                await Context.ProductVariants
                    .Where(v => v.Id == id && v.ProductId == productId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(v => v.StockQuantity, v => v.StockQuantity + quantityChange));
            }
        }
    }
}

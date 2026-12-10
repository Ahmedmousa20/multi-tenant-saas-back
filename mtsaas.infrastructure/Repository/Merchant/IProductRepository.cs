using Core.Entities.Merchant;

namespace Infrastructure.Interfaces.Merchant
{
    public interface IProductRepository : IGenericRepository<Product>
    {
        // Adds quantityChange (negative to decrease) to the stock of the product in one database statement,
        // so two changes made at the same moment are both counted. Runs inside the current transaction.
        Task AdjustStockAsync(int productId, int quantityChange);
    }
}

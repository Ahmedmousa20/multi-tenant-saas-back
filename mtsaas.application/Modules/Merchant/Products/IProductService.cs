using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Services.Generic;

namespace Services.Modules.Merchant.Products
{
    public interface IProductService : IGenericService<Product, ProductModel, ProductFilterParams>
    {
        // Number of active and archived products (the two tabs of the list).
        Task<ProductCountsModel> GetCountsAsync();

        // Archived = hidden from the storefront and from the product list of a new order. Nothing is deleted.
        Task<ProductModel> SetArchivedAsync(int id, bool archived);

        Task<ProductAnalyticsModel> GetAnalyticsAsync(int id, DateOnly? dateFrom, DateOnly? dateTo);
        Task<ProductProfitabilityModel> GetProfitabilityAsync(int id, DateOnly? dateFrom, DateOnly? dateTo);

        // Sets the ad spend and other expenses of one day (creates or replaces), then returns that day.
        Task<ProductProfitabilityModel> SaveExpenseAsync(int id, ProductExpenseWriteModel model);
    }
}

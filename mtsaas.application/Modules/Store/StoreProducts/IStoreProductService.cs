using Core.FilterParamsModels;
using Core.FilterParamsModels.Store;
using Core.Models.Generic;
using Core.Models.Store;
using Core.SharedModels.Response;

namespace Services.Modules.Store.StoreProducts
{
    // Read only, public: active products in active categories of the store of the current host.
    public interface IStoreProductService
    {
        Task<PaginatedResult<StoreProductModel>> GetProductsAsync(PagingAndSortingParams pagingAndSortingParams, StoreProductFilterParams model);
        Task<StoreProductModel> GetProductAsync(int id);
        Task<IEnumerable<StoreCategoryModel>> GetCategoriesAsync();
    }
}

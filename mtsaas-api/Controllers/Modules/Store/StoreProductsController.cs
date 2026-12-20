using Core.FilterParamsModels;
using Core.FilterParamsModels.Store;
using Core.Models.Generic;
using Core.Models.Store;
using Core.SharedModels.Response;
using Services.Modules.Store.StoreProducts;

namespace WebApi.Controllers.Modules.Store
{
    // Public storefront (no login). Returns StoreProductModel only: never the merchant ProductModel,
    // so the stock quantity cannot leak from here.
    [AllowAnonymous]
    [Route("api/store")]
    [ApiController]
    public class StoreProductsController : ControllerBase
    {
        private readonly IStoreProductService _storeProductService;

        public StoreProductsController(IStoreProductService storeProductService)
        {
            _storeProductService = storeProductService;
        }

        [HttpPost("products/GetWithPaging")]
        public async Task<IActionResult> GetWithPagingAsync([FromQuery] PagingAndSortingParams pagingAndSortingParams, [FromBody] StoreProductFilterParams model)
        {
            var result = await _storeProductService.GetProductsAsync(pagingAndSortingParams, model);
            var apiResponse = ApiResponse<PaginatedResult<StoreProductModel>>.Success(result);
            return Ok(apiResponse);
        }

        [HttpGet("products/{id:int}")]
        public async Task<IActionResult> Get(int id)
        {
            var result = await _storeProductService.GetProductAsync(id);
            var apiResponse = ApiResponse<StoreProductModel>.Success(result);
            return Ok(apiResponse);
        }

        [HttpGet("categories")]
        public async Task<IActionResult> GetCategories()
        {
            var result = await _storeProductService.GetCategoriesAsync();
            var apiResponse = ApiResponse<IEnumerable<StoreCategoryModel>>.Success(result);
            return Ok(apiResponse);
        }
    }
}

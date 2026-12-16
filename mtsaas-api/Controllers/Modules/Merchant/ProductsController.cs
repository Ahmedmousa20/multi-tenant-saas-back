using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.Products;

namespace WebApi.Controllers.Modules.Merchant
{
    // Store administrator only. Staff follow up orders and never see products, costs or stock.
    [Authorize(Roles = UserRoles.Merchant)]
    [Route("api/products")]
    [ApiController]
    public class ProductsController : GenericBaseController<Product, ProductModel, IProductService, ProductFilterParams>
    {
        private readonly IProductService _productService;

        public ProductsController(IProductService service) : base(service)
        {
            _productService = service;
        }

        [HttpGet("counts")]
        public async Task<IActionResult> GetCounts()
            => Ok(ApiResponse<ProductCountsModel>.Success(await _productService.GetCountsAsync()));

        [HttpPut("{id:int}/archive")]
        public async Task<IActionResult> Archive(int id)
            => Ok(ApiResponse<ProductModel>.Success(await _productService.SetArchivedAsync(id, true)));

        [HttpPut("{id:int}/restore")]
        public async Task<IActionResult> Restore(int id)
            => Ok(ApiResponse<ProductModel>.Success(await _productService.SetArchivedAsync(id, false)));

        [HttpGet("{id:int}/analytics")]
        public async Task<IActionResult> GetAnalytics(int id, [FromQuery(Name = "date_from")] DateOnly? dateFrom, [FromQuery(Name = "date_to")] DateOnly? dateTo)
            => Ok(ApiResponse<ProductAnalyticsModel>.Success(await _productService.GetAnalyticsAsync(id, dateFrom, dateTo)));

        // Costs and profit: store administrator only.
        [Authorize(Roles = UserRoles.Merchant)]
        [HttpGet("{id:int}/profitability")]
        public async Task<IActionResult> GetProfitability(int id, [FromQuery(Name = "date_from")] DateOnly? dateFrom, [FromQuery(Name = "date_to")] DateOnly? dateTo)
            => Ok(ApiResponse<ProductProfitabilityModel>.Success(await _productService.GetProfitabilityAsync(id, dateFrom, dateTo)));

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpPut("{id:int}/expenses")]
        public async Task<IActionResult> SaveExpense(int id, [FromBody] ProductExpenseWriteModel model)
            => Ok(ApiResponse<ProductProfitabilityModel>.Success(await _productService.SaveExpenseAsync(id, model)));
    }
}

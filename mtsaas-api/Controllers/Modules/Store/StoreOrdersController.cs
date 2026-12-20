using Core.Constants;
using Core.Models.Store;
using Core.SharedModels.Response;
using Microsoft.AspNetCore.RateLimiting;
using Services.Modules.Store.StoreOrders;

namespace WebApi.Controllers.Modules.Store
{
    // Public storefront (no login): the order form.
    [AllowAnonymous]
    [Route("api/store/orders")]
    [ApiController]
    public class StoreOrdersController : ControllerBase
    {
        private readonly IStoreOrderService _storeOrderService;

        public StoreOrdersController(IStoreOrderService storeOrderService)
        {
            _storeOrderService = storeOrderService;
        }

        // Limited per client address and store (policy in Program.cs, limits in "RateLimiting:PublicOrders")
        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.PublicOrders)]
        public async Task<IActionResult> Post([FromBody] PlaceOrderModel model)
        {
            var result = await _storeOrderService.PlaceOrderAsync(model);
            var apiResponse = ApiResponse<OrderConfirmationModel>.Success(result);
            return Ok(apiResponse);
        }

        [HttpGet("shipping-fees")]
        public async Task<IActionResult> GetShippingFees()
        {
            var result = await _storeOrderService.GetShippingFeesAsync();
            var apiResponse = ApiResponse<StoreShippingFeesModel>.Success(result);
            return Ok(apiResponse);
        }
    }
}

using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.Shipping;

namespace WebApi.Controllers.Modules.Merchant
{
    // Shipping fees per governorate and the weekly shipping schedule ("إعدادات الشحن").
    [Route("api/shipping-settings")]
    [ApiController]
    public class ShippingSettingsController : ControllerBase
    {
        private readonly IShippingSettingsService _service;

        public ShippingSettingsController(IShippingSettingsService service)
        {
            _service = service;
        }

        // The order form of the administrator suggests the fee of the chosen governorate.
        [Authorize(Roles = UserRoles.Merchant)]
        [HttpGet]
        public async Task<IActionResult> Get()
            => Ok(ApiResponse<ShippingSettingsModel>.Success(await _service.GetAsync()));

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpPut("fees")]
        public async Task<IActionResult> SaveFees([FromBody] ShippingFeesWriteModel model)
            => Ok(ApiResponse<ShippingSettingsModel>.Success(await _service.SaveFeesAsync(model)));

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpPut("schedule")]
        public async Task<IActionResult> SaveSchedule([FromBody] ShippingScheduleWriteModel model)
            => Ok(ApiResponse<ShippingSettingsModel>.Success(await _service.SaveScheduleAsync(model)));
    }
}

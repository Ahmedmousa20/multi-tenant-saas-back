using Core.Models.FileUpload;
using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.StoreSettings;

namespace WebApi.Controllers.Modules.Merchant
{
    // How the storefront looks ("مظهر المتجر"): the cover image of the home page.
    [Authorize(Roles = UserRoles.Merchant)]
    [Route("api/store-settings")]
    [ApiController]
    public class StoreSettingsController : ControllerBase
    {
        private readonly IStoreSettingsService _service;

        public StoreSettingsController(IStoreSettingsService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
            => Ok(ApiResponse<StoreSettingsModel>.Success(await _service.GetAsync()));

        // The picture as base64, like the product images; checked for size and shape
        [HttpPut("hero")]
        public async Task<IActionResult> SetHero([FromBody] FileUploadModel model)
            => Ok(ApiResponse<StoreSettingsModel>.Success(await _service.SetHeroImageAsync(model)));

        // Back to the default cover
        [HttpDelete("hero")]
        public async Task<IActionResult> RemoveHero()
            => Ok(ApiResponse<StoreSettingsModel>.Success(await _service.RemoveHeroImageAsync()));
    }
}

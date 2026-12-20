using Core.Models.Store;
using Core.SharedModels.Response;
using Services.Modules.Store.StoreInfo;

namespace WebApi.Controllers.Modules.Store
{
    // Public. The front end calls it once on startup to know which area the current host serves.
    [AllowAnonymous]
    [Route("api/store")]
    [ApiController]
    public class StoreController : ControllerBase
    {
        private readonly IStoreInfoService _storeInfoService;

        public StoreController(IStoreInfoService storeInfoService)
        {
            _storeInfoService = storeInfoService;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var result = await _storeInfoService.GetStoreInfoAsync();
            var apiResponse = ApiResponse<StoreInfoModel>.Success(result);
            return Ok(apiResponse);
        }
    }
}

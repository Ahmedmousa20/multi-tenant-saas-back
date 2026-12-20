using Core.Tenancy;
using Services.Modules.Store.StorePages;

namespace WebApi.Controllers.Modules.Store
{
    // Not an API end point: the HTML page of a product, the address customers share (https://<domain>/store/{store}/p/{id}).
    // The store is resolved from the same address by TenantResolutionMiddleware.
    [AllowAnonymous]
    [ApiExplorerSettings(IgnoreApi = true)]
    public class StorePagesController : ControllerBase
    {
        private readonly IStorePageService _storePageService;

        public StorePagesController(IStorePageService storePageService)
        {
            _storePageService = storePageService;
        }

        [HttpGet("/" + StoreAddress.PathPrefix + "/{store}/p/{id:int}")]
        public async Task<IActionResult> ProductPage(string store, int id)
        {
            var origin = $"{Request.Scheme}://{Request.Host}";
            var html = await _storePageService.GetProductPageAsync(id, origin);

            // The page changes with the product (name, price, image): it must not be cached like a static file.
            Response.Headers.CacheControl = "no-cache";
            return Content(html, "text/html; charset=utf-8");
        }
    }
}

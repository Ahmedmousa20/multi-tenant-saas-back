using Services.Modules.Store.StorePages;

namespace WebApi.Controllers.Modules.Store
{
    // Not an API end point: the HTML page of a product, the address customers share (https://<store>/p/{id}).
    [AllowAnonymous]
    [ApiExplorerSettings(IgnoreApi = true)]
    public class StorePagesController : ControllerBase
    {
        private readonly IStorePageService _storePageService;

        public StorePagesController(IStorePageService storePageService)
        {
            _storePageService = storePageService;
        }

        [HttpGet("/p/{id:int}")]
        public async Task<IActionResult> ProductPage(int id)
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var html = await _storePageService.GetProductPageAsync(id, baseUrl);

            // The page changes with the product (name, price, image): it must not be cached like a static file.
            Response.Headers.CacheControl = "no-cache";
            return Content(html, "text/html; charset=utf-8");
        }
    }
}

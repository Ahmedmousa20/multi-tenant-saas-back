using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Services.Modules.Merchant.Products;

namespace WebApi.Controllers.Modules.Merchant
{
    // Merchant only: this is the only products controller that returns the stock quantity.
    [Authorize(Roles = UserRoles.Merchant)]
    [Route("api/products")]
    [ApiController]
    public class ProductsController : GenericBaseController<Product, ProductModel, IProductService, ProductFilterParams>
    {
        public ProductsController(IProductService service) : base(service)
        {
        }
    }
}

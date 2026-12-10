using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Services.Modules.Merchant.Categories;

namespace WebApi.Controllers.Modules.Merchant
{
    // Merchant only. List / lookup (active only) / get / add / edit come from the base controller.
    [Authorize(Roles = UserRoles.Merchant)]
    [Route("api/categories")]
    [ApiController]
    public class CategoriesController : GenericBaseController<Category, CategoryModel, ICategoryService, CategoryFilterParams>
    {
        public CategoriesController(ICategoryService service) : base(service)
        {
        }
    }
}

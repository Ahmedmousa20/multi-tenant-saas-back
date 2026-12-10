using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Services.Generic;

namespace Services.Modules.Merchant.Categories
{
    public interface ICategoryService : IGenericService<Category, CategoryModel, CategoryFilterParams>
    {
    }
}

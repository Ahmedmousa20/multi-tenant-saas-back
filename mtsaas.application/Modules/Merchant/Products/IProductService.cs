using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Services.Generic;

namespace Services.Modules.Merchant.Products
{
    public interface IProductService : IGenericService<Product, ProductModel, ProductFilterParams>
    {
    }
}

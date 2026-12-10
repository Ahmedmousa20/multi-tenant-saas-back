using AutoMapper;
using Core.Entities.Merchant;
using Core.Entities.Platform;
using Core.Models.Generic;
using Core.Models.Merchant;
using Core.Models.Platform;
using Core.Models.Store;
using Services.FileUpload;

namespace Services.Mapping
{
    // Two lines per entity:
    //   CreateMap<XxxModel, Xxx>().IgnoreBaseFields();   (what the client may write)
    //   CreateMap<Xxx, XxxModel>();                      (what the client reads)
    public class MappingProfile : Profile
    {
        public MappingProfile()
        {
            #region Platform
            CreateMap<TenantModel, Tenant>().IgnoreBaseFields();
            CreateMap<Tenant, TenantModel>();
            CreateMap<Tenant, BaseLookupModel>()
                .ForMember(destination => destination.Name, options => options.MapFrom(source => source.BrandName));
            #endregion

            #region Merchant
            CreateMap<CategoryModel, Category>().IgnoreBaseFields();
            CreateMap<Category, CategoryModel>();
            CreateMap<Category, BaseLookupModel>();

            // The images and the category are not written from the model: ProductService handles the images,
            // and the category is chosen by category_id.
            CreateMap<ProductModel, Product>().IgnoreBaseFields()
                .ForMember(destination => destination.Images, options => options.Ignore())
                .ForMember(destination => destination.Category, options => options.Ignore());
            CreateMap<Product, ProductModel>()
                .ForMember(destination => destination.CategoryName, options => options.MapFrom(source => source.Category != null ? source.Category.Name : null))
                .ForMember(destination => destination.Images, options => options.MapFrom(source => source.Images.OrderBy(image => image.SortOrder)));
            CreateMap<ProductImage, ProductImageModel>()
                .ForMember(destination => destination.Url, options => options.MapFrom(source => UploadPaths.GetUrl(source.TenantId, source.FileName)));
            CreateMap<Product, BaseLookupModel>();

            // Read only: orders are never written from OrderModel.
            CreateMap<Order, OrderModel>();
            CreateMap<OrderLine, OrderLineModel>()
                .ForMember(destination => destination.LineTotal, options => options.MapFrom(source => source.UnitPrice * source.Quantity));
            #endregion

            #region Store
            #endregion

            #region Storefront (public)
            // StoreProductModel has no stock quantity: it is never mapped to a public response.
            CreateMap<Product, StoreProductModel>()
                .ForMember(destination => destination.CategoryName, options => options.MapFrom(source => source.Category != null ? source.Category.Name : null))
                .ForMember(destination => destination.Images, options => options.MapFrom(source => source.Images
                    .OrderBy(image => image.SortOrder)
                    .Select(image => UploadPaths.GetUrl(image.TenantId, image.FileName))
                    .ToList()))
                .ForMember(destination => destination.ImageUrl, options => options.MapFrom(source => source.Images
                    .OrderBy(image => image.SortOrder)
                    .Select(image => UploadPaths.GetUrl(image.TenantId, image.FileName))
                    .FirstOrDefault()));
            #endregion
        }
    }
}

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
            CreateMap<CategoryModel, Category>().IgnoreBaseFields()
                .ForMember(destination => destination.ParentId, options => options.Ignore())
                .ForMember(destination => destination.Parent, options => options.Ignore())
                .ForMember(destination => destination.Children, options => options.Ignore());
            CreateMap<Category, CategoryModel>()
                .ForMember(destination => destination.ParentName, options => options.MapFrom(source => source.Parent != null ? source.Parent.Name : null))
                .ForMember(destination => destination.SubCategoriesCount, options => options.MapFrom(source => source.Children.Count))
                .ForMember(destination => destination.SubCategories, options => options.MapFrom(source => source.Children.OrderBy(c => c.Name)));
            // The third level is filled by CategoryService.GetByIdAsync; elsewhere it stays null ("not loaded")
            CreateMap<Category, SubCategoryModel>()
                .ForMember(destination => destination.ProductsCount, options => options.Ignore())
                .ForMember(destination => destination.SubCategories, options => options.Ignore());
            CreateMap<Category, BaseLookupModel>();

            // The images and the category are not written from the model: ProductService handles the images,
            // and the category is chosen by category_id.
            CreateMap<ProductModel, Product>().IgnoreBaseFields()
                .ForMember(destination => destination.Images, options => options.Ignore())
                .ForMember(destination => destination.PriceTiers, options => options.Ignore())
                .ForMember(destination => destination.Options, options => options.Ignore())
                .ForMember(destination => destination.Variants, options => options.Ignore())
                .ForMember(destination => destination.StockQuantity, options => options.Condition(source => source.Variants == null || source.Variants.Count == 0))
                .ForMember(destination => destination.Category, options => options.Ignore());
            CreateMap<Product, ProductModel>()
                .ForMember(destination => destination.CategoryName, options => options.MapFrom(source => source.Category != null ? source.Category.Name : null))
                .ForMember(destination => destination.Images, options => options.MapFrom(source => source.Images.OrderBy(image => image.SortOrder)))
                .ForMember(destination => destination.PriceTiers, options => options.MapFrom(source => source.PriceTiers.OrderBy(tier => tier.Quantity)))
                .ForMember(destination => destination.Variants, options => options.MapFrom(source => source.Variants.OrderBy(variant => variant.SortOrder)));
            CreateMap<ProductPriceTier, ProductPriceTierModel>();
            CreateMap<ProductOption, ProductOptionModel>();
            CreateMap<ProductOptionValue, ProductOptionValueModel>();
            CreateMap<ProductVariant, ProductVariantModel>()
                .ForMember(destination => destination.Values, options => options.MapFrom(source => source.Value2 == null
                    ? new List<string> { source.Value1 }
                    : new List<string> { source.Value1, source.Value2 }))
                .ForMember(destination => destination.Name, options => options.MapFrom(source => source.Value2 == null ? source.Value1 : source.Value1 + " / " + source.Value2))
                .ForMember(destination => destination.ImageUrl, options => options.MapFrom(source => source.ImageFileName == null ? null : UploadPaths.GetUrl(source.TenantId, source.ImageFileName)));
            CreateMap<ProductImage, ProductImageModel>()
                .ForMember(destination => destination.Url, options => options.MapFrom(source => UploadPaths.GetUrl(source.TenantId, source.FileName)));
            CreateMap<Product, BaseLookupModel>();

            CreateMap<Order, OrderModel>()
                .ForMember(destination => destination.Lines, options => options.MapFrom(source => source.Lines.OrderBy(line => line.Id)))
                .ForMember(destination => destination.Comments, options => options.MapFrom(source => source.Comments.OrderByDescending(comment => comment.Id)));
            CreateMap<OrderLine, OrderLineModel>()
                .ForMember(destination => destination.LineTotal, options => options.MapFrom(source => source.UnitPrice * (source.DeliveredQuantity ?? source.Quantity)));
            CreateMap<OrderComment, OrderCommentModel>();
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
                    .FirstOrDefault()))
                .ForMember(destination => destination.PriceTiers, options => options.MapFrom(source => source.PriceTiers.OrderBy(tier => tier.Quantity)))
                .ForMember(destination => destination.Options, options => options.MapFrom(source => source.Options
                    .Select(option => new StoreProductOptionModel
                    {
                        Name = option.Name,
                        Values = option.Values.Select(value => new StoreProductOptionValueModel
                        {
                            Value = value.Value,
                            ColorHex = value.ColorHex,
                            Images = value.Images.Select(file => UploadPaths.GetUrl(source.TenantId, file)).ToList()
                        }).ToList()
                    })
                    .ToList()))
                .ForMember(destination => destination.Variants, options => options.MapFrom(source => source.Variants
                    .Where(variant => variant.IsActive)
                    .OrderBy(variant => variant.SortOrder)
                    .Select(variant => new StoreProductVariantModel
                    {
                        Id = variant.Id,
                        Values = variant.Value2 == null ? new List<string> { variant.Value1 } : new List<string> { variant.Value1, variant.Value2 },
                        Price = variant.Price ?? source.Price,
                        ImageUrl = variant.ImageFileName == null ? null : UploadPaths.GetUrl(variant.TenantId, variant.ImageFileName)
                    })
                    .ToList()));
            CreateMap<ProductPriceTier, StorePriceTierModel>();
            #endregion
        }
    }
}

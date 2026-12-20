using AutoMapper;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Infrastructure.Interfaces.Merchant;
using Services.Error;
using Services.FileUpload;
using Core.Constants;
using Infrastructure.Interfaces;
using Services.Generic;
using Services.Helper;
using Services.Modules.Merchant.ActivityLogs;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace Services.Modules.Merchant.Products
{
    public partial class ProductService : GenericService<Product, ProductModel, IProductRepository, ProductFilterParams>, IProductService
    {
        private readonly ICategoryRepository _categoryRepository;
        private readonly IFileUploadService _fileUploadService;
        private readonly IOrderRepository _orderRepository;
        private readonly IGenericRepository<ProductDailyExpense> _expenseRepository;
        private readonly IActivityLogService _activityLog;
        private readonly IAppClock _clock;

        // Files of the images removed by the current update. Deleted from the disk after the save succeeds.
        private readonly List<string> _removedImageFiles = new List<string>();

        public ProductService(
            IProductRepository repository,
            IMapper mapper,
            ICategoryRepository categoryRepository,
            IFileUploadService fileUploadService,
            IOrderRepository orderRepository,
            IGenericRepository<ProductDailyExpense> expenseRepository,
            IActivityLogService activityLog,
            IAppClock clock) : base(repository, mapper)
        {
            _categoryRepository = categoryRepository;
            _fileUploadService = fileUploadService;
            _orderRepository = orderRepository;
            _expenseRepository = expenseRepository;
            _activityLog = activityLog;
            _clock = clock;
        }

        public override async Task<ProductModel> GetByIdAsync(int id)
        {
            try
            {
                if (id <= 0)
                    throw new BusinessValidationException(ErrorMessages.InvalidId);

                var products = await _repository.GetWithIncludesAndCondition(p => p.Id == id, p => p.Category!, p => p.Images, p => p.PriceTiers, p => p.Variants);
                var entity = products.FirstOrDefault();

                if (entity == null)
                    throw new NotFoundException(ErrorMessages.NotFound);

                return ConvertToDto(entity);
            }
            catch (CustomException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable, ex);
            }
        }

        // The full catalogue (the product list of the order form): with the packages and the variants,
        // so the form can fill in the package price and offer the colours / sizes.
        public override async Task<IEnumerable<ProductModel>> GetAllAsync()
        {
            try
            {
                var products = await _repository.GetWithIncludesAndCondition(null, p => p.Category!, p => p.PriceTiers, p => p.Variants);
                return ConvertToDto(products);
            }
            catch (CustomException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable, ex);
            }
        }

        public override async Task<ProductModel> UpdateAsync(ProductModel dto)
        {
            _removedImageFiles.Clear();

            var result = await base.UpdateAsync(dto);

            foreach (var fileName in _removedImageFiles)
            {
                await _fileUploadService.Remove(fileName);
            }

            await _activityLog.LogAsync(ActivityActions.ProductEdited, subject: result.Name);
            return result;
        }

        public override async Task<ProductModel> AddAsync(ProductModel dto)
        {
            var result = await base.AddAsync(dto);
            await _activityLog.LogAsync(ActivityActions.ProductCreated, subject: result.Name);
            return result;
        }

        #region Overrides

        protected override Expression<Func<Product, object>>[] GetPagingIncludes()
        {
            return new Expression<Func<Product, object>>[] { p => p.Category!, p => p.Images, p => p.PriceTiers, p => p.Variants };
        }

        // The images are loaded with the product so the update can compare them with the list sent by the client.
        // (The category is not loaded here: it must not be saved again with the product.)
        protected override async Task<Product?> GetExistingEntityById(object id)
        {
            if (id is not int productId) return null;

            var products = await _repository.GetWithIncludesAndCondition(p => p.Id == productId, p => p.Images, p => p.PriceTiers, p => p.Variants);
            return products.FirstOrDefault();
        }

        protected override async Task ValidateEntityForCreation(ProductModel dto)
        {
            Normalize(dto);
            await ValidateSku(dto.Sku, null);
            await ValidateCategory(dto.CategoryId, mustBeActive: true);
            await ValidateNewImages(dto.Images.Select(image => image.FileName).ToList());
        }

        protected override async Task ValidateEntityForUpdate(ProductModel dto, Product existingEntity)
        {
            Normalize(dto);
            await ValidateSku(dto.Sku, existingEntity.Id);

            // A product can stay in a category that was deactivated later, but cannot be moved to an inactive one.
            await ValidateCategory(dto.CategoryId, mustBeActive: dto.CategoryId != existingEntity.CategoryId);

            var currentFiles = existingEntity.Images.Select(image => image.FileName).ToList();
            var newFiles = dto.Images
                .Select(image => image.FileName)
                .Where(fileName => !currentFiles.Contains(fileName))
                .ToList();

            await ValidateNewImages(newFiles);
        }

        protected override Product ConvertToEntity(ProductModel dto)
        {
            var entity = base.ConvertToEntity(dto);

            entity.Images = dto.Images
                .Select((image, index) => new ProductImage { FileName = image.FileName, SortOrder = index })
                .ToList();
            entity.PriceTiers = dto.PriceTiers
                .Select(tier => new ProductPriceTier { Quantity = tier.Quantity, Price = tier.Price })
                .ToList();
            entity.Options = ToOptions(dto.Options);
            entity.Variants = dto.Variants
                .Select((variant, index) => ApplyVariant(new ProductVariant(), variant, index))
                .ToList();
            if (entity.Variants.Count > 0)
                entity.StockQuantity = entity.Variants.Sum(variant => variant.StockQuantity);

            return entity;
        }

        protected override void UpdateEntityFromDto(Product entity, ProductModel dto)
        {
            // Maps the plain fields. The images are not part of the map, they are synchronized below.
            base.UpdateEntityFromDto(entity, dto);

            var requestedFiles = dto.Images.Select(image => image.FileName).ToList();

            foreach (var removedImage in entity.Images.Where(image => !requestedFiles.Contains(image.FileName)).ToList())
            {
                entity.Images.Remove(removedImage);
                _removedImageFiles.Add(removedImage.FileName);
            }

            for (var index = 0; index < requestedFiles.Count; index++)
            {
                var fileName = requestedFiles[index];
                var existingImage = entity.Images.FirstOrDefault(image => image.FileName == fileName);

                if (existingImage == null)
                {
                    entity.Images.Add(new ProductImage { FileName = fileName, SortOrder = index });
                }
                else
                {
                    existingImage.SortOrder = index;
                }
            }

            // Price tiers: matched by quantity, which is unique per product.
            var requestedTiers = dto.PriceTiers.ToDictionary(tier => tier.Quantity, tier => tier.Price);
            foreach (var tier in entity.PriceTiers.ToList())
            {
                if (requestedTiers.Remove(tier.Quantity, out var price))
                    tier.Price = price;
                else
                    entity.PriceTiers.Remove(tier);
            }
            foreach (var (quantity, price) in requestedTiers)
                entity.PriceTiers.Add(new ProductPriceTier { Quantity = quantity, Price = price });

            // Options are replaced as a whole. Variants keep their row (and id) when sent back with their id,
            // or when the same combination is sent again; the others are deleted (old orders keep the copied name).
            entity.Options = ToOptions(dto.Options);
            var kept = new HashSet<ProductVariant>();
            for (var index = 0; index < dto.Variants.Count; index++)
            {
                var input = dto.Variants[index];
                var (value1, value2) = SplitValues(input.Values);
                var variant = entity.Variants.FirstOrDefault(v => input.Id != null && v.Id == input.Id && !kept.Contains(v))
                    ?? entity.Variants.FirstOrDefault(v => v.Value1 == value1 && v.Value2 == value2 && !kept.Contains(v));
                if (variant == null)
                {
                    variant = new ProductVariant();
                    entity.Variants.Add(variant);
                }
                ApplyVariant(variant, input, index);
                kept.Add(variant);
            }
            foreach (var removed in entity.Variants.Where(v => !kept.Contains(v)).ToList())
                entity.Variants.Remove(removed);

            // With variants, the product stock is their total
            if (entity.Variants.Count > 0)
                entity.StockQuantity = entity.Variants.Sum(variant => variant.StockQuantity);
        }

        protected override Expression<Func<Product, bool>>? BuildFilter(ProductFilterParams model)
        {
            var filter = base.BuildFilter(model);
            var search = model.Search?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(search))
                return filter;

            Expression<Func<Product, bool>> searchFilter = p => p.Name.ToLower().Contains(search)
                || (p.Sku != null && p.Sku.ToLower().Contains(search));
            return filter == null ? searchFilter : filter.AndAlso(searchFilter);
        }

        #endregion

        #region Private Helper Methods

        private static void Normalize(ProductModel dto)
        {
            dto.Name = (dto.Name ?? string.Empty).Trim();
            dto.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            dto.Images ??= new List<ProductImageModel>();
            dto.PriceTiers ??= new List<ProductPriceTierModel>();
            dto.Sku = string.IsNullOrWhiteSpace(dto.Sku) ? null : dto.Sku.Trim();

            if (dto.UnitCost < 0 || decimal.Round(dto.UnitCost, 2) != dto.UnitCost)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            if (dto.PriceTiers.Any(tier => tier is null || tier.Quantity is < 1 or > 100_000
                    || tier.Price < 0 || tier.Price > 99_999_999.99m || decimal.Round(tier.Price, 2) != tier.Price)
                || dto.PriceTiers.Select(tier => tier.Quantity).Distinct().Count() != dto.PriceTiers.Count
                || dto.PriceTiers.Count > 20)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            if (dto.Name.Length == 0)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            var fileNames = dto.Images.Select(image => image.FileName).ToList();
            if (fileNames.Distinct().Count() != fileNames.Count)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            NormalizeOptions(dto, fileNames);
        }

        private const int MaxOptions = 2;
        private const int MaxOptionValues = 30;
        private const int MaxVariants = 200;
        private const int MaxValueImages = 10;
        private static readonly Regex ColorHexPattern = new("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled);

        // Options: at most two, each with a name and distinct values. Variants: one value of each option,
        // each combination once, a valid price / stock, and a photo taken from the product images.
        private static void NormalizeOptions(ProductModel dto, List<string> imageFiles)
        {
            dto.Options ??= new List<ProductOptionModel>();
            dto.Variants ??= new List<ProductVariantModel>();

            if (dto.Options.Count > MaxOptions || dto.Options.Any(option => option is null))
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            foreach (var option in dto.Options)
            {
                option.Name = (option.Name ?? string.Empty).Trim();
                option.Values ??= new List<ProductOptionValueModel>();
                if (option.Name.Length is 0 or > 50 || option.Values.Count is 0 or > MaxOptionValues || option.Values.Any(value => value is null))
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                foreach (var value in option.Values)
                {
                    value.Value = (value.Value ?? string.Empty).Trim();
                    value.ColorHex = string.IsNullOrWhiteSpace(value.ColorHex) ? null : value.ColorHex.Trim().ToLowerInvariant();
                    value.Images = (value.Images ?? new List<string>())
                        .Where(file => !string.IsNullOrWhiteSpace(file))
                        .Select(file => file.Trim())
                        .Distinct()
                        .ToList();
                    if (value.Value.Length is 0 or > ProductVariant.MaxValueLength
                        || (value.ColorHex != null && !ColorHexPattern.IsMatch(value.ColorHex))
                        || value.Images.Count > MaxValueImages
                        || value.Images.Any(file => !imageFiles.Contains(file)))
                        throw new BusinessValidationException(ErrorMessages.InvalidInput);
                }

                if (option.Values.Select(value => value.Value).Distinct().Count() != option.Values.Count)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);
            }

            if (dto.Options.Select(option => option.Name).Distinct().Count() != dto.Options.Count)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            if (dto.Options.Count == 0 ? dto.Variants.Count > 0 : dto.Variants.Count is 0 or > MaxVariants)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            var combinations = new HashSet<string>();
            foreach (var variant in dto.Variants)
            {
                if (variant is null)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                variant.Values = (variant.Values ?? new List<string>()).Select(value => (value ?? string.Empty).Trim()).ToList();
                variant.ImageFileName = string.IsNullOrWhiteSpace(variant.ImageFileName) ? null : variant.ImageFileName.Trim();

                if (variant.Values.Count != dto.Options.Count
                    || variant.Values.Where((value, index) => dto.Options[index].Values.All(v => v.Value != value)).Any()
                    || !combinations.Add(string.Join("\u0001", variant.Values))
                    || variant.StockQuantity is < 0 or > 1_000_000
                    || (variant.Price is decimal price && (price < 0 || price > 9_999_999 || decimal.Round(price, 2) != price))
                    || (variant.ImageFileName != null && !imageFiles.Contains(variant.ImageFileName)))
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                // A combination with no photo of its own shows the main photo of its colour
                variant.ImageFileName ??= variant.Values
                    .Select((value, index) => dto.Options[index].Values.First(v => v.Value == value).Images.FirstOrDefault())
                    .FirstOrDefault(file => file != null);
            }
        }

        private static List<ProductOption> ToOptions(List<ProductOptionModel> options)
            => options.Select(option => new ProductOption
            {
                Name = option.Name,
                Values = option.Values.Select(value => new ProductOptionValue { Value = value.Value, ColorHex = value.ColorHex, Images = value.Images.ToList() }).ToList()
            }).ToList();

        private static (string Value1, string? Value2) SplitValues(List<string> values)
            => (values[0], values.Count > 1 ? values[1] : null);

        private static ProductVariant ApplyVariant(ProductVariant variant, ProductVariantModel input, int index)
        {
            (variant.Value1, variant.Value2) = SplitValues(input.Values);
            variant.Price = input.Price;
            variant.StockQuantity = input.StockQuantity;
            variant.ImageFileName = input.ImageFileName;
            variant.IsActive = input.IsActive;
            variant.SortOrder = index;
            return variant;
        }

        private async Task ValidateSku(string? sku, int? productId)
        {
            if (sku == null)
                return;

            var lowered = sku.ToLower();
            if (await _repository.AnyAsync(p => p.Id != productId && p.Sku != null && p.Sku.ToLower() == lowered))
                throw new ConflictException(ErrorMessages.ProductSkuExists);
        }

        private async Task ValidateCategory(int categoryId, bool mustBeActive)
        {
            var categories = await _categoryRepository.FindByCondition(c => c.Id == categoryId);
            var category = categories.FirstOrDefault();

            if (category == null)
                throw new BusinessValidationException(ErrorMessages.ProductCategoryNotFound);

            if (mustBeActive && !category.IsActive)
                throw new BusinessValidationException(ErrorMessages.ProductCategoryInactive);

            // A category with sub categories holds no products: they go to one of its sub categories
            if (await _categoryRepository.AnyAsync(c => c.ParentId == categoryId))
                throw new BusinessValidationException(ErrorMessages.ProductCategoryHasSubcategories);
        }

        // A new image must be a file uploaded by this tenant, and one file belongs to one product only.
        private async Task ValidateNewImages(List<string> fileNames)
        {
            foreach (var fileName in fileNames)
            {
                if (!await _fileUploadService.ImageExists(fileName))
                    throw new BusinessValidationException(ErrorMessages.ProductImageNotFound);

                if (await _repository.AnyAsync(p => p.Images.Any(image => image.FileName == fileName)))
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);
            }
        }

        #endregion
    }
}

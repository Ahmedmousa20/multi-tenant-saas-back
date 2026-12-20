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

                var products = await _repository.GetWithIncludesAndCondition(p => p.Id == id, p => p.Category!, p => p.Images, p => p.PriceTiers);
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
            return new Expression<Func<Product, object>>[] { p => p.Category!, p => p.Images };
        }

        // The images are loaded with the product so the update can compare them with the list sent by the client.
        // (The category is not loaded here: it must not be saved again with the product.)
        protected override async Task<Product?> GetExistingEntityById(object id)
        {
            if (id is not int productId) return null;

            var products = await _repository.GetWithIncludesAndCondition(p => p.Id == productId, p => p.Images, p => p.PriceTiers);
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

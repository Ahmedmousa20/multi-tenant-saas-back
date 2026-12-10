using AutoMapper;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Infrastructure.Interfaces.Merchant;
using Services.Error;
using Services.FileUpload;
using Services.Generic;
using System.Linq.Expressions;

namespace Services.Modules.Merchant.Products
{
    public class ProductService : GenericService<Product, ProductModel, IProductRepository, ProductFilterParams>, IProductService
    {
        private readonly ICategoryRepository _categoryRepository;
        private readonly IFileUploadService _fileUploadService;

        // Files of the images removed by the current update. Deleted from the disk after the save succeeds.
        private readonly List<string> _removedImageFiles = new List<string>();

        public ProductService(
            IProductRepository repository,
            IMapper mapper,
            ICategoryRepository categoryRepository,
            IFileUploadService fileUploadService) : base(repository, mapper)
        {
            _categoryRepository = categoryRepository;
            _fileUploadService = fileUploadService;
        }

        public override async Task<ProductModel> GetByIdAsync(int id)
        {
            try
            {
                if (id <= 0)
                    throw new BusinessValidationException(ErrorMessages.InvalidId);

                var products = await _repository.GetWithIncludesAndCondition(p => p.Id == id, p => p.Category!, p => p.Images);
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
                _fileUploadService.Remove(fileName);
            }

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

            var products = await _repository.GetWithIncludesAndCondition(p => p.Id == productId, p => p.Images);
            return products.FirstOrDefault();
        }

        protected override async Task ValidateEntityForCreation(ProductModel dto)
        {
            Normalize(dto);
            await ValidateCategory(dto.CategoryId, mustBeActive: true);
            await ValidateNewImages(dto.Images.Select(image => image.FileName).ToList());
        }

        protected override async Task ValidateEntityForUpdate(ProductModel dto, Product existingEntity)
        {
            Normalize(dto);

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
        }

        #endregion

        #region Private Helper Methods

        private static void Normalize(ProductModel dto)
        {
            dto.Name = (dto.Name ?? string.Empty).Trim();
            dto.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            dto.Images ??= new List<ProductImageModel>();

            if (dto.Name.Length == 0)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);

            var fileNames = dto.Images.Select(image => image.FileName).ToList();
            if (fileNames.Distinct().Count() != fileNames.Count)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);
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
                if (!_fileUploadService.Exists(fileName))
                    throw new BusinessValidationException(ErrorMessages.ProductImageNotFound);

                if (await _repository.AnyAsync(p => p.Images.Any(image => image.FileName == fileName)))
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);
            }
        }

        #endregion
    }
}

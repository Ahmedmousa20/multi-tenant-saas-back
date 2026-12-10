using AutoMapper;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Infrastructure.Interfaces.Merchant;
using Services.Error;
using Services.Generic;
using System.Linq.Expressions;

namespace Services.Modules.Merchant.Categories
{
    public class CategoryService : GenericService<Category, CategoryModel, ICategoryRepository, CategoryFilterParams>, ICategoryService
    {
        public CategoryService(ICategoryRepository repository, IMapper mapper) : base(repository, mapper)
        {
        }

        #region Overrides

        protected override async Task ValidateEntityForCreation(CategoryModel dto)
        {
            Normalize(dto);
            await Task.CompletedTask;
        }

        protected override async Task ValidateEntityForUpdate(CategoryModel dto, Category existingEntity)
        {
            Normalize(dto);
            await Task.CompletedTask;
        }

        // The lookup feeds the category dropdown of the product form: inactive categories are not offered.
        protected override Expression<Func<Category, bool>>? GetLookupFilter()
        {
            return c => c.IsActive;
        }

        #endregion

        #region Private Helper Methods

        private static void Normalize(CategoryModel dto)
        {
            dto.Name = (dto.Name ?? string.Empty).Trim();

            if (dto.Name.Length == 0)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);
        }

        #endregion
    }
}

using AutoMapper;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Core.Models.Generic;
using Infrastructure.Interfaces.Merchant;
using Services.Error;
using Services.Generic;
using Services.Helper;
using System.Linq.Expressions;

namespace Services.Modules.Merchant.Categories
{
    public class CategoryService : GenericService<Category, CategoryModel, ICategoryRepository, CategoryFilterParams>, ICategoryService
    {
        // Main category > sub category > third level
        private const int MaxLevels = 3;

        private readonly IProductRepository _productRepository;

        public CategoryService(ICategoryRepository repository, IProductRepository productRepository, IMapper mapper) : base(repository, mapper)
        {
            _productRepository = productRepository;
        }

        // The category dropdown of the product form: active categories that take products (nothing under them),
        // shown with their path ("Men / Shirts / Oversized"). A category under an inactive one is not offered.
        public override async Task<IEnumerable<BaseLookupModel>> GetAllAsLookupAsync()
        {
            try
            {
                var all = (await _repository.FindByCondition(c => true)).ToList();
                var byId = all.ToDictionary(c => c.Id);
                var parentIds = all.Where(c => c.ParentId != null).Select(c => c.ParentId!.Value).ToHashSet();

                var result = new List<BaseLookupModel>();
                foreach (var category in all.Where(c => c.IsActive && !parentIds.Contains(c.Id)))
                {
                    var path = new List<string> { category.Name };
                    var visible = true;
                    for (var parentId = category.ParentId; parentId != null; parentId = byId[parentId.Value].ParentId)
                    {
                        var parent = byId[parentId.Value];
                        if (!parent.IsActive) { visible = false; break; }
                        path.Insert(0, parent.Name);
                    }
                    if (visible)
                        result.Add(new BaseLookupModel { Id = category.Id, Name = string.Join(" / ", path) });
                }

                return result.OrderBy(c => c.Name).ToList();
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

        #region Overrides

        // A main category is saved together with its sub categories, in one transaction
        public override async Task<CategoryModel> AddAsync(CategoryModel dto)
        {
            await _repository.BeginTransactionAsync();
            try
            {
                var created = await base.AddAsync(dto);
                await SyncSubCategories(created.Id!.Value, dto.SubCategories);
                await _repository.CommitAsync();
                return await GetByIdAsync(created.Id!.Value);
            }
            catch
            {
                await _repository.RollbackAsync();
                throw;
            }
        }

        public override async Task<CategoryModel> UpdateAsync(CategoryModel dto)
        {
            await _repository.BeginTransactionAsync();
            try
            {
                var updated = await base.UpdateAsync(dto);
                await SyncSubCategories(updated.Id!.Value, dto.SubCategories);
                await _repository.CommitAsync();
                return await GetByIdAsync(updated.Id!.Value);
            }
            catch
            {
                await _repository.RollbackAsync();
                throw;
            }
        }

        protected override async Task ValidateEntityForCreation(CategoryModel dto)
        {
            Normalize(dto);
            await ValidateSubCategories(dto, null);
        }

        protected override async Task ValidateEntityForUpdate(CategoryModel dto, Category existingEntity)
        {
            Normalize(dto);
            await ValidateSubCategories(dto, existingEntity);
        }

        protected override Expression<Func<Category, object>>[] GetPagingIncludes()
        {
            return new Expression<Func<Category, object>>[] { c => c.Parent!, c => c.Children };
        }

        // The category with two levels under it, and how many products each sub category holds
        // (a sub category that holds products cannot be removed)
        public override async Task<CategoryModel> GetByIdAsync(int id)
        {
            var categories = await _repository.GetWithIncludesAndCondition(c => c.Id == id, c => c.Parent!, c => c.Children);
            var category = categories.FirstOrDefault() ?? throw new NotFoundException(ErrorMessages.NotFound);
            var model = _mapper.Map<CategoryModel>(category);

            var childIds = category.Children.Select(c => c.Id).ToList();
            var grandChildren = (await _repository.FindByCondition(c => c.ParentId != null && childIds.Contains(c.ParentId.Value))).ToList();
            foreach (var sub in model.SubCategories ?? new List<SubCategoryModel>())
            {
                sub.ProductsCount = await _productRepository.CountAsync(p => p.CategoryId == sub.Id);
                sub.SubCategories = new List<SubCategoryModel>();
                foreach (var child in grandChildren.Where(c => c.ParentId == sub.Id).OrderBy(c => c.Name))
                {
                    sub.SubCategories.Add(new SubCategoryModel
                    {
                        Id = child.Id,
                        Name = child.Name,
                        IsActive = child.IsActive,
                        ProductsCount = await _productRepository.CountAsync(p => p.CategoryId == child.Id),
                    });
                }
            }
            return model;
        }

        // MainOnly is not an entity column: it is added here as "no parent"
        protected override Expression<Func<Category, bool>>? BuildFilter(CategoryFilterParams model)
        {
            var filter = base.BuildFilter(model);
            if (model?.MainOnly != true)
                return filter;

            Expression<Func<Category, bool>> mainOnly = c => c.ParentId == null;
            return filter == null ? mainOnly : filter.AndAlso(mainOnly);
        }

        // The lookup feeds the category dropdown of the product form: inactive categories are not offered.
        protected override Expression<Func<Category, bool>>? GetLookupFilter()
        {
            return c => c.IsActive;
        }

        #endregion

        #region Private Helper Methods

        // Up to three levels: main category > sub category > third level. Products sit on the last level, so a
        // category that holds products cannot get categories under it, and a category that holds products (itself
        // or below it) cannot be removed.
        private async Task ValidateSubCategories(CategoryModel dto, Category? existing)
        {
            if (dto.SubCategories is not List<SubCategoryModel> subs)
                return;

            // Sub categories are edited from their main category only
            if (existing?.ParentId != null && subs.Count > 0)
                throw new BusinessValidationException(ErrorMessages.CategoryInvalidParent);

            var all = existing == null ? new List<Category>() : (await _repository.FindByCondition(c => true)).ToList();
            await ValidateLevel(existing?.Id, subs, level: 2, all);
        }

        private async Task ValidateLevel(int? parentId, List<SubCategoryModel> subs, int level, List<Category> all)
        {
            foreach (var sub in subs)
            {
                sub.Name = (sub.Name ?? string.Empty).Trim();
                if (sub.Name.Length == 0 || sub.Name.Length > 150)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);
                if (level == MaxLevels && sub.SubCategories is { Count: > 0 })
                    throw new BusinessValidationException(ErrorMessages.CategoryInvalidParent);
            }

            if (subs.GroupBy(s => s.Name.ToLowerInvariant()).Any(g => g.Count() > 1))
                throw new BusinessValidationException(ErrorMessages.SubCategoryDuplicateName);

            var current = parentId == null ? new List<Category>() : all.Where(c => c.ParentId == parentId).ToList();
            var currentIds = current.Select(c => c.Id).ToHashSet();
            if (subs.Any(s => s.Id is int id && !currentIds.Contains(id)))
                throw new BusinessValidationException(ErrorMessages.CategoryInvalidParent);

            if (parentId is int existingParentId && current.Count == 0 && subs.Count > 0
                && await _productRepository.AnyAsync(p => p.CategoryId == existingParentId))
                throw new BusinessValidationException(ErrorMessages.CategoryParentHasProducts);

            var keptIds = subs.Where(s => s.Id != null).Select(s => s.Id!.Value).ToHashSet();
            var removedIds = currentIds.Where(id => !keptIds.Contains(id)).SelectMany(id => WithDescendants(id, all)).ToList();
            if (removedIds.Count > 0 && await _productRepository.AnyAsync(p => removedIds.Contains(p.CategoryId)))
                throw new BusinessValidationException(ErrorMessages.SubCategoryHasProducts);

            foreach (var sub in subs.Where(s => s.SubCategories != null))
                await ValidateLevel(sub.Id, sub.SubCategories!, level + 1, all);
        }

        // Applies a new list of categories under one category: adds rows without an id, renames the others,
        // removes the missing ones (with the categories under them), then does the same one level down
        private async Task SyncSubCategories(int parentId, List<SubCategoryModel>? subs)
        {
            if (subs == null)
                return;

            var all = (await _repository.FindByCondition(c => true)).ToList();
            var current = all.Where(c => c.ParentId == parentId).ToList();
            foreach (var category in current)
            {
                var sub = subs.FirstOrDefault(s => s.Id == category.Id);
                if (sub == null)
                {
                    // The deepest first: a category cannot be removed while others point to it
                    foreach (var removedId in WithDescendants(category.Id, all).Reverse())
                        _repository.Remove(all.First(c => c.Id == removedId));
                    await _repository.SaveChangesAsync();
                }
                else if (category.Name != sub.Name || category.IsActive != sub.IsActive)
                {
                    category.Name = sub.Name;
                    category.IsActive = sub.IsActive;
                    _repository.Update(category);
                }
            }
            await _repository.SaveChangesAsync();

            foreach (var sub in subs)
            {
                if (sub.Id == null)
                {
                    var created = await _repository.AddAsync(new Category { Name = sub.Name, IsActive = sub.IsActive, ParentId = parentId });
                    sub.Id = created.Id;
                }
                await SyncSubCategories(sub.Id!.Value, sub.SubCategories);
            }
        }

        // The category and every category under it, parents before children
        private static IEnumerable<int> WithDescendants(int id, List<Category> all)
        {
            var result = new List<int> { id };
            for (var i = 0; i < result.Count; i++)
                result.AddRange(all.Where(c => c.ParentId == result[i]).Select(c => c.Id));
            return result;
        }

        private static void Normalize(CategoryModel dto)
        {
            dto.Name = (dto.Name ?? string.Empty).Trim();

            if (dto.Name.Length == 0)
                throw new BusinessValidationException(ErrorMessages.InvalidInput);
        }

        #endregion
    }
}

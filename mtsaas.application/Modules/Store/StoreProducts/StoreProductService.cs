using AutoMapper;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.FilterParamsModels;
using Core.FilterParamsModels.Store;
using Core.Models.Generic;
using Core.Models.Store;
using Core.SharedModels.Response;
using Core.Tenancy;
using Infrastructure.Interfaces.Merchant;
using Services.Error;
using Services.Generic;
using Services.Helper;
using System.Linq.Expressions;

namespace Services.Modules.Store.StoreProducts
{
    // Uses the generic service for paging and mapping, with the public DTO (StoreProductModel).
    // Only the read methods of IStoreProductService are exposed to the controllers.
    public class StoreProductService : GenericService<Product, StoreProductModel, IProductRepository, StoreProductFilterParams>, IStoreProductService
    {
        private const int MaxPageSize = 48;

        private readonly ICategoryRepository _categoryRepository;
        private readonly ITenantContext _tenantContext;

        public StoreProductService(
            IProductRepository repository,
            IMapper mapper,
            ICategoryRepository categoryRepository,
            ITenantContext tenantContext) : base(repository, mapper)
        {
            _categoryRepository = categoryRepository;
            _tenantContext = tenantContext;
        }

        public async Task<PaginatedResult<StoreProductModel>> GetProductsAsync(PagingAndSortingParams pagingAndSortingParams, StoreProductFilterParams model)
        {
            StoreAccess.EnsureOpen(_tenantContext);

            // The storefront always shows the newest products first, in pages of a limited size.
            pagingAndSortingParams.OrderBy = null;
            pagingAndSortingParams.SortDir = null;
            if (pagingAndSortingParams.PageSize > MaxPageSize)
                pagingAndSortingParams.PageSize = MaxPageSize;

            return await GetAllWithPagingAsync(pagingAndSortingParams, model ?? new StoreProductFilterParams());
        }

        public async Task<StoreProductModel> GetProductAsync(int id)
        {
            try
            {
                StoreAccess.EnsureOpen(_tenantContext);

                if (id <= 0)
                    throw new BusinessValidationException(ErrorMessages.InvalidId);

                var products = await _repository.GetWithIncludesAndCondition(
                    p => p.Id == id && p.IsActive && p.Category!.IsActive,
                    p => p.Category!,
                    p => p.Images,
                    p => p.PriceTiers,
                    p => p.Variants);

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

        public async Task<IEnumerable<BaseLookupModel>> GetCategoriesAsync()
        {
            try
            {
                StoreAccess.EnsureOpen(_tenantContext);

                var categories = await _categoryRepository.FindByCondition(c => c.IsActive);

                return _mapper.Map<IEnumerable<BaseLookupModel>>(categories.OrderBy(c => c.Name));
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

        protected override Expression<Func<Product, object>>[] GetPagingIncludes()
        {
            return new Expression<Func<Product, object>>[] { p => p.Category!, p => p.Images };
        }

        // Whatever the client sends, only active products in active categories are listed.
        protected override Expression<Func<Product, bool>>? BuildFilter(StoreProductFilterParams model)
        {
            Expression<Func<Product, bool>> visibleFilter = p => p.IsActive && p.Category!.IsActive;

            var filter = base.BuildFilter(model);

            return filter == null ? visibleFilter : filter.AndAlso(visibleFilter);
        }

        #endregion
    }
}

using Core.FilterParamsModels;
using Core.Models.Generic;
using Core.SharedModels.Response;

namespace Services.Generic
{
    public interface IGenericService<TEntity, TDto, TFilter>
        where TEntity : class
        where TDto : class
        where TFilter : BaseFilterParams
    {
        Task<PaginatedResult<TDto>> GetAllWithPagingAsync(PagingAndSortingParams pagingAndSortingParams, TFilter model);
        Task<IEnumerable<BaseLookupModel>> GetAllAsLookupAsync();
        Task<IEnumerable<TDto>> GetAllAsync();
        Task<TDto> GetByIdAsync(int id);
        Task<TDto> AddAsync(TDto dto);
        Task<TDto> UpdateAsync(TDto dto);
    }
}

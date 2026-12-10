using AutoMapper;
using Core.Exceptions;
using Core.FilterParamsModels;
using Core.Models.Generic;
using Core.SharedModels.Response;
using Infrastructure.Interfaces;
using Services.Error;
using System.Linq.Expressions;

namespace Services.Generic
{
    public class GenericService<TEntity, TDto, TRepository, TFilter> : IGenericService<TEntity, TDto, TFilter>
        where TEntity : class
        where TDto : class
        where TFilter : BaseFilterParams
        where TRepository : IGenericRepository<TEntity>
    {
        private const int MaxPageSize = 1000;

        protected readonly TRepository _repository;
        protected readonly IMapper _mapper;

        public GenericService(TRepository repository, IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        #region Read Operations

        public virtual async Task<PaginatedResult<TDto>> GetAllWithPagingAsync(PagingAndSortingParams pagingAndSortingParams, TFilter model)
        {
            try
            {
                ValidatePagingParams(pagingAndSortingParams);

                var filter = model != null ? BuildFilter(model) : null;
                var orderBy = ResolveSortField(pagingAndSortingParams.OrderBy);

                // No sort field sent: newest first.
                var isDescending = orderBy == null
                    || string.Equals(pagingAndSortingParams.SortDir, "desc", StringComparison.OrdinalIgnoreCase);

                var (entities, totalItems) = await _repository.GetPagedAsync(
                    filter,
                    orderBy,
                    isDescending,
                    pagingAndSortingParams.PageNumber,
                    pagingAndSortingParams.PageSize,
                    GetPagingIncludes());

                var dtoItems = ConvertToDto(entities);
                var paginationInfo = CalculatePaginationInfo(totalItems, pagingAndSortingParams.PageNumber, pagingAndSortingParams.PageSize);

                return new PaginatedResult<TDto>
                {
                    List = [.. dtoItems],
                    PaginationInfo = paginationInfo
                };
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

        public virtual async Task<IEnumerable<BaseLookupModel>> GetAllAsLookupAsync()
        {
            try
            {
                var filter = GetLookupFilter();
                var entities = filter == null
                    ? await _repository.GetAllAsync()
                    : await _repository.FindByCondition(filter);

                return _mapper.Map<IEnumerable<BaseLookupModel>>(entities);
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

        public virtual async Task<IEnumerable<TDto>> GetAllAsync()
        {
            try
            {
                var entities = await _repository.GetAllAsync();
                return ConvertToDto(entities);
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

        public virtual async Task<TDto> GetByIdAsync(int id)
        {
            try
            {
                if (id <= 0)
                    throw new BusinessValidationException(ErrorMessages.InvalidId);

                var entity = await _repository.GetByIdAsync(id);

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

        #endregion

        #region Write Operations

        public virtual async Task<TDto> AddAsync(TDto dto)
        {
            try
            {
                if (dto == null)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                await ValidateEntityForCreation(dto);

                var entity = ConvertToEntity(dto);
                var createdEntity = await _repository.AddAsync(entity);

                return ConvertToDto(createdEntity);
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

        public virtual async Task<TDto> UpdateAsync(TDto dto)
        {
            try
            {
                if (dto == null)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                // Get the ID from the DTO
                var entityId = GetEntityId(dto);
                if (entityId == null)
                    throw new BusinessValidationException(ErrorMessages.InvalidId);
                var entityVersion = GetEntityVersion(dto);
                if (entityVersion == null)
                    throw new BusinessValidationException(ErrorMessages.RequiredVersion);

                // Fetch existing entity from database
                var existingEntity = await GetExistingEntityById(entityId);
                if (existingEntity == null)
                    throw new NotFoundException(ErrorMessages.NotFound);

                await ValidateEntityForUpdate(dto, existingEntity);

                // Update only the fields that are provided in the DTO
                UpdateEntityFromDto(existingEntity, dto);

                // The update succeeds only if the row still has the version the client edited.
                if (entityVersion is uint rowVersion)
                {
                    _repository.SetOriginalRowVersion(existingEntity, rowVersion);
                }

                _repository.Update(existingEntity);

                await _repository.SaveChangesAsync();

                return ConvertToDto(existingEntity);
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

        #endregion

        #region Protected Virtual Methods - Override in Derived Classes

        protected virtual TDto ConvertToDto(TEntity entity)
        {
            return _mapper.Map<TDto>(entity);
        }

        protected virtual IEnumerable<TDto> ConvertToDto(IEnumerable<TEntity> entities)
        {
            if (entities == null)
                return Enumerable.Empty<TDto>();

            return _mapper.Map<IEnumerable<TDto>>(entities);
        }

        protected virtual TEntity ConvertToEntity(TDto dto)
        {
            return _mapper.Map<TEntity>(dto);
        }

        protected virtual void UpdateEntityFromDto(TEntity entity, TDto dto)
        {
            if (entity == null || dto == null) return;

            // Use AutoMapper's Map method to update existing entity
            // This will only update properties that exist in the DTO
            _mapper.Map(dto, entity);
        }

        protected virtual async Task ValidateEntityForCreation(TDto dto)
        {
            // Override in derived classes for entity-specific validation
            await Task.CompletedTask;
        }

        protected virtual async Task ValidateEntityForUpdate(TDto dto, TEntity existingEntity)
        {
            // Override in derived classes for entity-specific validation
            await Task.CompletedTask;
        }

        // Extra condition applied to the lookup endpoint (e.g. active rows only).
        protected virtual Expression<Func<TEntity, bool>>? GetLookupFilter()
        {
            return null;
        }

        // Navigation properties loaded with the paged list.
        protected virtual Expression<Func<TEntity, object>>[] GetPagingIncludes()
        {
            return Array.Empty<Expression<Func<TEntity, object>>>();
        }

        protected virtual object? GetEntityId(TDto dto)
        {
            // Try to get ID property using reflection
            var idProperty = typeof(TDto).GetProperty("Id");
            if (idProperty != null)
            {
                return idProperty.GetValue(dto);
            }

            // Override in derived classes for custom ID extraction logic
            return null;
        }

        protected virtual object? GetEntityVersion(TDto dto)
        {
            var versionProperty = typeof(TDto).GetProperty("RowVersion");
            if (versionProperty != null)
            {
                return versionProperty.GetValue(dto);
            }

            return null;
        }

        protected virtual async Task<TEntity?> GetExistingEntityById(object id)
        {
            // Try both int and string ID types
            if (id is int intId)
            {
                return await _repository.GetByIdAsync(intId);
            }
            else if (id is string stringId)
            {
                return await _repository.GetByIdAsyncForStringKeys(stringId);
            }

            return null;
        }

        // Builds the WHERE condition from the filter object:
        // every filter property that has a value and has the same name as an entity property becomes a condition.
        // Strings are matched with "contains" (case-insensitive), other types with "equals".
        protected virtual Expression<Func<TEntity, bool>>? BuildFilter(TFilter model)
        {
            if (model == null) return null;

            var parameter = Expression.Parameter(typeof(TEntity), "e");
            Expression? body = null;

            foreach (var prop in typeof(TFilter).GetProperties())
            {
                var value = prop.GetValue(model);
                if (value == null || value is string stringVal && string.IsNullOrWhiteSpace(stringVal)) continue;

                var entityProp = typeof(TEntity).GetProperty(prop.Name);
                if (entityProp == null) continue;

                var member = Expression.Property(parameter, entityProp);
                Expression condition;

                if (entityProp.PropertyType == typeof(string) && value is string stringValue)
                {
                    var toLowerMethod = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;
                    var containsMethod = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

                    condition = Expression.Call(
                        Expression.Call(member, toLowerMethod),
                        containsMethod,
                        Expression.Constant(stringValue.Trim().ToLower()));
                }
                else if (GetNonNullableType(entityProp.PropertyType) == GetNonNullableType(prop.PropertyType))
                {
                    condition = Expression.Equal(member, Expression.Constant(value, entityProp.PropertyType));
                }
                else
                {
                    continue;
                }

                body = body == null ? condition : Expression.AndAlso(body, condition);
            }

            return body == null ? null : Expression.Lambda<Func<TEntity, bool>>(body, parameter);
        }

        protected static Type GetNonNullableType(Type type)
        {
            return Nullable.GetUnderlyingType(type) ?? type;
        }

        // Accepts the column name (brand_name) or the property name (BrandName) and returns the entity property name.
        protected virtual string? ResolveSortField(string? orderBy)
        {
            if (string.IsNullOrWhiteSpace(orderBy)) return null;

            var normalized = orderBy.Replace("_", string.Empty);
            var property = typeof(TEntity).GetProperties()
                .FirstOrDefault(p => string.Equals(p.Name, normalized, StringComparison.OrdinalIgnoreCase));

            if (property == null)
                throw new BusinessValidationException(ErrorMessages.InvalidSortField);

            return property.Name;
        }

        #endregion

        #region Private Helper Methods

        private static void ValidatePagingParams(PagingAndSortingParams pagingParams)
        {
            if (pagingParams == null)
                throw new BusinessValidationException(ErrorMessages.InvalidPagingParams);

            if (pagingParams.PageNumber <= 0)
                throw new BusinessValidationException(ErrorMessages.InvalidPageNumber);

            if (pagingParams.PageSize <= 0 || pagingParams.PageSize > MaxPageSize) // Max page size limit
                throw new BusinessValidationException(ErrorMessages.InvalidPageSize);
        }

        private static PagingInfo CalculatePaginationInfo(int totalItems, int currentPage, int pageSize)
        {
            var totalPages = totalItems > 0 ? (int)Math.Ceiling((double)totalItems / pageSize) : 0;
            currentPage = Math.Max(1, Math.Min(currentPage, Math.Max(1, totalPages)));

            return new PagingInfo
            {
                CurrentPage = currentPage,
                PageSize = pageSize,
                TotalPages = totalPages,
                TotalItems = totalItems
            };
        }

        #endregion
    }
}

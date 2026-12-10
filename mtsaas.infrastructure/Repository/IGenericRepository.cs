using System.Linq.Expressions;

namespace Infrastructure.Interfaces
{
    public interface IGenericRepository<TEntity> where TEntity : class
    {
        Task<IEnumerable<TEntity>> GetAllAsync();
        Task<TEntity?> GetByIdAsync(int id);
        Task<TEntity?> GetByIdAsyncForStringKeys(string id);
        Task<IEnumerable<TEntity>> FindByCondition(Expression<Func<TEntity, bool>> expression);
        Task<bool> AnyAsync(Expression<Func<TEntity, bool>> expression);
        Task<int> CountAsync(Expression<Func<TEntity, bool>>? expression = null);
        Task<IEnumerable<TEntity>> GetWithIncludesAndCondition(Expression<Func<TEntity, bool>>? condition = null, params Expression<Func<TEntity, object>>[] includes);

        // Filtering, sorting and paging run in the database. orderBy is an entity property name (null = Id).
        Task<(List<TEntity> Items, int TotalItems)> GetPagedAsync(
            Expression<Func<TEntity, bool>>? filter,
            string? orderBy,
            bool descending,
            int pageNumber,
            int pageSize,
            params Expression<Func<TEntity, object>>[] includes);

        Task<TEntity> AddAsync(TEntity entity);
        Task<ICollection<TEntity>> AddRange(ICollection<TEntity> entityList);
        void Update(TEntity entity);
        void Remove(TEntity entity);
        Task<int> SaveChangesAsync();

        // Tells the database which version of the row the client edited (optimistic concurrency).
        void SetOriginalRowVersion(TEntity entity, uint rowVersion);

        Task BeginTransactionAsync();
        Task CommitAsync();
        Task RollbackAsync();
    }
}

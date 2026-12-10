using Core.Constants;
using Core.Exceptions;
using Infrastructure.Interfaces;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using System.Linq.Expressions;
using System.Reflection;

namespace Infrastructure.Repository
{
    public class GenericRepository<TEntity>(ApplicationDBContext context) : IGenericRepository<TEntity> where TEntity : class
    {
        private IDbContextTransaction? _transaction;

        // For the entity repositories that inherit from this class.
        protected ApplicationDBContext Context => context;

        #region Query Methods

        public async Task<IEnumerable<TEntity>> GetAllAsync()
        {
            return await context.Set<TEntity>().AsNoTracking().ToListAsync();
        }

        // Goes through the query pipeline (not Find) so the global tenant filter always applies.
        public async Task<TEntity?> GetByIdAsync(int id)
        {
            return await context.Set<TEntity>().FirstOrDefaultAsync(e => EF.Property<int>(e, "Id") == id);
        }

        public async Task<TEntity?> GetByIdAsyncForStringKeys(string id)
        {
            return await context.Set<TEntity>().FirstOrDefaultAsync(e => EF.Property<string>(e, "Id") == id);
        }

        public async Task<IEnumerable<TEntity>> FindByCondition(Expression<Func<TEntity, bool>> expression)
        {
            return await context.Set<TEntity>().AsNoTracking().Where(expression).ToListAsync();
        }

        public async Task<bool> AnyAsync(Expression<Func<TEntity, bool>> expression)
        {
            return await context.Set<TEntity>().AsNoTracking().AnyAsync(expression);
        }

        public async Task<int> CountAsync(Expression<Func<TEntity, bool>>? expression = null)
        {
            IQueryable<TEntity> query = context.Set<TEntity>().AsNoTracking();
            if (expression is not null)
            {
                query = query.Where(expression);
            }
            return await query.CountAsync();
        }

        public async Task<IEnumerable<TEntity>> GetWithIncludesAndCondition(Expression<Func<TEntity, bool>>? condition = null, params Expression<Func<TEntity, object>>[] includes)
        {
            IQueryable<TEntity> query = context.Set<TEntity>();
            foreach (var include in includes)
            {
                query = query.Include(include);
            }
            if (condition is not null)
                return await query.Where(condition).ToListAsync();
            else
                return await query.ToListAsync();
        }

        public async Task<(List<TEntity> Items, int TotalItems)> GetPagedAsync(
            Expression<Func<TEntity, bool>>? filter,
            string? orderBy,
            bool descending,
            int pageNumber,
            int pageSize,
            params Expression<Func<TEntity, object>>[] includes)
        {
            IQueryable<TEntity> query = context.Set<TEntity>().AsNoTracking();

            foreach (var include in includes)
            {
                query = query.Include(include);
            }

            if (filter is not null)
            {
                query = query.Where(filter);
            }

            var totalItems = await query.CountAsync();

            var items = await ApplyOrdering(query, orderBy, descending)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalItems);
        }

        #endregion

        #region Command Methods

        public async Task<TEntity> AddAsync(TEntity entity)
        {
            await context.Set<TEntity>().AddAsync(entity);
            await SaveChangesAsync();
            return entity;
        }

        public async Task<ICollection<TEntity>> AddRange(ICollection<TEntity> entityList)
        {
            await context.AddRangeAsync(entityList);
            await SaveChangesAsync();
            return entityList;
        }

        public void Update(TEntity entity)
        {
            context.Set<TEntity>().Update(entity);
        }

        public void Remove(TEntity entity)
        {
            context.Set<TEntity>().Remove(entity);
        }

        public async Task<int> SaveChangesAsync()
        {
            try
            {
                return await context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                throw new ConflictException(CommonErrorKeys.RecordModifiedByAnotherUser, ex);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                throw new ConflictException(CommonErrorKeys.Conflict, ex);
            }
        }

        public void SetOriginalRowVersion(TEntity entity, uint rowVersion)
        {
            var entry = context.Entry(entity);
            if (entry.Metadata.FindProperty("RowVersion") is not null)
            {
                entry.Property("RowVersion").OriginalValue = rowVersion;
            }
        }

        #endregion

        #region Transaction Methods

        // The DbContext is shared by all repositories of the request,
        // so a transaction started here covers the work done through the other repositories too.
        public async Task BeginTransactionAsync()
        {
            _transaction ??= await context.Database.BeginTransactionAsync();
        }

        public async Task CommitAsync()
        {
            if (_transaction is null) return;

            await _transaction.CommitAsync();
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        public async Task RollbackAsync()
        {
            if (_transaction is null) return;

            await _transaction.RollbackAsync();
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        #endregion

        #region Private Helper Methods

        private static IQueryable<TEntity> ApplyOrdering(IQueryable<TEntity> query, string? orderBy, bool descending)
        {
            var propertyName = string.IsNullOrWhiteSpace(orderBy) ? "Id" : orderBy;
            var property = typeof(TEntity).GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (property is null) return query;

            var parameter = Expression.Parameter(typeof(TEntity), "e");
            var keySelector = Expression.Lambda(Expression.Property(parameter, property), parameter);

            var orderCall = Expression.Call(
                typeof(Queryable),
                descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy),
                new[] { typeof(TEntity), property.PropertyType },
                query.Expression,
                Expression.Quote(keySelector));

            return query.Provider.CreateQuery<TEntity>(orderCall);
        }

        #endregion
    }
}

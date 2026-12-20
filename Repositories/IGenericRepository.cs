using System.Linq.Expressions;

namespace AspCoreFirstApp.Repositories
{
    public interface IGenericRepository<T> where T : class
    {
        IQueryable<T> Query();
        Task<List<T>> GetAllAsync();
        Task<T?> GetByIdAsync(object id);
        Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate);
        Task AddAsync(T entity);
        void Update(T entity);
        void Remove(T entity);
        Task<int> SaveChangesAsync();
    }
}
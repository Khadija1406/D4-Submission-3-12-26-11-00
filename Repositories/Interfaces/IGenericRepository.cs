namespace PulseMvc.Repositories.Interfaces;

public interface IGenericRepository<T> where T : class, new()
{
    Task<T?> GetByIdAsync(string id);
    Task<T?> GetByIdForUserAsync(string id, string userId);
    Task<IEnumerable<T>> GetAllAsync();
    Task<IEnumerable<T>> GetByUserIdAsync(string userId);
    Task<IEnumerable<T>> FindAsync(string whereSql, Dictionary<string, object?>? parameters = null);
    Task<int> InsertAsync(T entity);
    Task<int> UpdateAsync(T entity);
    Task<int> DeleteAsync(string id);
    Task<int> DeleteForUserAsync(string id, string userId);
}

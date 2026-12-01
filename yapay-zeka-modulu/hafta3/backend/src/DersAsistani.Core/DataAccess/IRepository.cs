using System.Linq.Expressions;
using DersAsistani.Core.Entities;

namespace DersAsistani.Core.DataAccess;

/// <summary>Her varlık için ortak CRUD sözleşmesi. Varlığa özel sorgular kendi repository arayüzüne eklenir.</summary>
public interface IRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<T?> GetAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default);
    Task<List<T>> ListAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default);
    Task<bool> AnyAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}

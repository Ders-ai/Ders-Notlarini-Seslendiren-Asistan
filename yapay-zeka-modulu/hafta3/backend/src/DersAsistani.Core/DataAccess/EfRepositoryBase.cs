using System.Linq.Expressions;
using DersAsistani.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DersAsistani.Core.DataAccess;

/// <summary>IRepository'nin EF Core ile genel uygulaması. Kaydetme işi IUnitOfWork'tedir.</summary>
public class EfRepositoryBase<T, TContext> : IRepository<T>
    where T : BaseEntity
    where TContext : DbContext
{
    protected readonly TContext Context;
    protected readonly DbSet<T> Set;

    public EfRepositoryBase(TContext context)
    {
        Context = context;
        Set = context.Set<T>();
    }

    public Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<T?> GetAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(filter, ct);

    public Task<List<T>> ListAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default) =>
        (filter is null ? Set : Set.Where(filter)).AsNoTracking().ToListAsync(ct);

    public Task<bool> AnyAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default) =>
        Set.AnyAsync(filter, ct);

    public async Task AddAsync(T entity, CancellationToken ct = default) =>
        await Set.AddAsync(entity, ct);

    public void Update(T entity) => Set.Update(entity);

    public void Remove(T entity) => Set.Remove(entity);
}

namespace DersAsistani.Core.DataAccess;

/// <summary>Repository'lerde yapılan değişiklikleri tek bir işlemde (transaction) kaydeder.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

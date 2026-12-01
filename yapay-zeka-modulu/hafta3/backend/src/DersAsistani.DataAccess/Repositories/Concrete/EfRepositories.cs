using DersAsistani.Core.DataAccess;
using DersAsistani.DataAccess.Context;
using DersAsistani.DataAccess.Repositories.Abstract;
using DersAsistani.Entities.Documents;
using DersAsistani.Entities.Identity;
using Microsoft.EntityFrameworkCore;

namespace DersAsistani.DataAccess.Repositories.Concrete;

public class EfUserRepository(AppDbContext context) : EfRepositoryBase<User, AppDbContext>(context), IUserRepository
{
    public Task<User?> GetByEmailWithRolesAsync(string email, CancellationToken ct = default) =>
        Set.Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
           .FirstOrDefaultAsync(u => u.Email == email, ct);

    public Task<User?> GetByIdWithRolesAsync(Guid id, CancellationToken ct = default) =>
        Set.Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
           .AsNoTracking()
           .FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<List<User>> ListWithRolesAsync(CancellationToken ct = default) =>
        Set.Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
           .OrderBy(u => u.CreatedAt)
           .AsNoTracking()
           .ToListAsync(ct);
}

public class EfRoleRepository(AppDbContext context) : EfRepositoryBase<Role, AppDbContext>(context), IRoleRepository;

public class EfDocumentRepository(AppDbContext context) : EfRepositoryBase<Document, AppDbContext>(context), IDocumentRepository
{
    public Task<List<Document>> ListByOwnerAsync(Guid ownerId, CancellationToken ct = default) =>
        Set.Where(d => d.OwnerId == ownerId)
           .OrderByDescending(d => d.CreatedAt)
           .AsNoTracking()
           .ToListAsync(ct);

    public Task<List<DocumentSection>> GetSectionsAsync(Guid documentId, CancellationToken ct = default) =>
        Context.DocumentSections
           .Where(s => s.DocumentId == documentId)
           .OrderBy(s => s.Level).ThenBy(s => s.Order)
           .AsNoTracking()
           .ToListAsync(ct);

    public async Task ReplaceSectionsAsync(Guid documentId, IEnumerable<DocumentSection> sections, CancellationToken ct = default)
    {
        // Yeniden işleme durumunda eski ağaç tamamen silinip yenisi yazılır.
        await Context.DocumentSections.Where(s => s.DocumentId == documentId).ExecuteDeleteAsync(ct);
        await Context.DocumentSections.AddRangeAsync(sections, ct);
    }
}

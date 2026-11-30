using DersAsistani.Core.DataAccess;
using DersAsistani.Entities.Documents;
using DersAsistani.Entities.Identity;

namespace DersAsistani.DataAccess.Repositories.Abstract;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByEmailWithRolesAsync(string email, CancellationToken ct = default);
    Task<User?> GetByIdWithRolesAsync(Guid id, CancellationToken ct = default);
    Task<List<User>> ListWithRolesAsync(CancellationToken ct = default);
}

public interface IRoleRepository : IRepository<Role>;

public interface IDocumentRepository : IRepository<Document>
{
    Task<List<Document>> ListByOwnerAsync(Guid ownerId, CancellationToken ct = default);
    Task<List<DocumentSection>> GetSectionsAsync(Guid documentId, CancellationToken ct = default);
    Task ReplaceSectionsAsync(Guid documentId, IEnumerable<DocumentSection> sections, CancellationToken ct = default);
}

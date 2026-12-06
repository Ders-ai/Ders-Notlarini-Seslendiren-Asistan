using SesliAsistan.Business.Interfaces;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

/// <summary>
/// FG-7: Paylaşılan özet, deste ve testlere erişim kuralı. İçeriğin sahibi her zaman erişir; diğer kullanıcılar
/// yalnızca içerik paylaşılmışsa ve ShareAccessHandler'ın gizlilik düzeyi kuralları izin veriyorsa erişir.
/// </summary>
public class SharedContentAccess : ISharedContentAccess
{
    private readonly ISharedContentRepository _shares;
    private readonly IShareAccessHandler _accessHandler;

    public SharedContentAccess(ISharedContentRepository shares, IShareAccessHandler accessHandler)
    {
        _shares = shares;
        _accessHandler = accessHandler;
    }

    public async Task<bool> CanViewAsync(
        Guid userId, SharedContentType contentType, Guid contentId, Guid ownerId, CancellationToken ct = default)
    {
        if (ownerId == userId) return true;

        var share = await _shares.GetByContentAsync(contentType, contentId, ct);
        return share is not null && await _accessHandler.CanAccessAsync(userId, share, ct);
    }
}

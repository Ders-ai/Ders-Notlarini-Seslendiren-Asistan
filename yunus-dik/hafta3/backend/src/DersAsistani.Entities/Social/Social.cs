using DersAsistani.Core.Entities;
using DersAsistani.Entities.Enums;
using DersAsistani.Entities.Identity;

namespace DersAsistani.Entities.Social;

/// <summary>İşbirlikçi Ağ: arkadaşlık isteği ve ilişkisi.</summary>
public class Friendship : BaseEntity
{
    public Guid RequesterId { get; set; }
    public User Requester { get; set; } = null!;
    public Guid AddresseeId { get; set; }
    public User Addressee { get; set; } = null!;

    public FriendshipStatus Status { get; set; } = FriendshipStatus.Pending;
}

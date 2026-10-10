using Gam3eya.Domain.Common;
using Gam3eya.Domain.Enums;

namespace Gam3eya.Domain.Entities;

public class Notification : BaseAuditableEntity
{
    public Guid UserId {  get; set; }
    public string Title { get; set; } = null!;
    public string Message { get; set; } = null!;
    public NotificationType Type { get; set; } = NotificationType.General; // General, Group, Payment, Invitation
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }

    public ApplicationUser ApplicationUser { get; set; } = null!;
}

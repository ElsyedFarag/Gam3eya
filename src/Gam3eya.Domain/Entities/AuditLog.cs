using Gam3eya.Domain.Common;

namespace Gam3eya.Domain.Entities;

public class AuditLog : BaseAuditableEntity
{
    public Guid UserId { get; set; }
    public string Action { get; set; } = null!;
    public string EntityName { get; set; } = null!;
    public Guid EntityId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public ApplicationUser ApplicationUser { get; set; } = null!;
}

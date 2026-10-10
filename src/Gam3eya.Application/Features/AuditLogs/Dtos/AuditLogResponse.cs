namespace Gam3eya.Application.Features.AuditLogs.Dtos
{
    public record AuditLogResponse(
        Guid Id,
        Guid UserId,
        string? UserName,
        string Action,
        string EntityName,
        Guid EntityId,
        string? OldValues,
        string? NewValues,
        string? IpAddress,
        string? UserAgent,
        DateTime CreatedAt);

    public record AuditLogQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public string? EntityName { get; init; }

        public Guid? EntityId { get; init; }

        public Guid? UserId { get; init; }

        public string? Action { get; init; }

        public DateTime? From { get; init; }

        public DateTime? To { get; init; }
    }
}

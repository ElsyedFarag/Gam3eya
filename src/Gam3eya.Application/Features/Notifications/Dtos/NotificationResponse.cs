namespace Gam3eya.Application.Features.Notifications.Dtos
{
    public record NotificationResponse(
        Guid Id,
        string Title,
        string Message,
        string Type,
        bool IsRead,
        DateTime CreatedAt,
        DateTime? ReadAt);

    public record NotificationQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        public bool? IsRead { get; init; }
    }
}

using Gam3eya.Domain.Enums;

namespace Gam3eya.Application.Features.Group.Dtos
{
    public record GroupQueryParameters
    {
        public int PageNumber { get; init; } = 1;

        public int PageSize { get; init; } = 20;

        /// <summary>Case-insensitive search over the group name.</summary>
        public string? Search { get; init; }

        public Status? Status { get; init; }

        public Frequency? Frequency { get; init; }
    }
}

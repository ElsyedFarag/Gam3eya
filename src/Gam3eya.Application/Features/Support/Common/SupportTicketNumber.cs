namespace Gam3eya.Application.Features.Support.Common;

public static class SupportTicketNumber
{
    /// <summary>The member-facing reference, e.g. 42 → "TKT-000042".</summary>
    public static string Format(int number) => $"TKT-{number:D6}";
}

namespace Gam3eya.Domain.Enums;

public enum IdempotencyKeyStatus
{
    /// <summary>The original request is still executing (or crashed before completing) - no cached response exists yet.</summary>
    InProgress,

    /// <summary>The original request finished successfully and its response is cached for replay.</summary>
    Completed
}

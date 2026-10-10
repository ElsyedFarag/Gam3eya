namespace Gam3eya.Contracts.Options;

/// <summary>
/// Where uploaded member-facing files (currently: profile avatars) live on
/// disk. Not a secret - just a path.
///
/// Left empty (the default), avatars are stored under the API's own
/// <c>wwwroot/uploads/avatars</c>, which works fine for local development
/// and for the test host, but is fragile on a shared host like runasp.net
/// where a redeploy commonly replaces the entire application folder
/// (exactly like the DataProtection key ring - see
/// Program.cs/AddDataProtection): any avatar uploaded since the last
/// deploy disappears, and the stored (correctly relative) URL then 404s
/// even though nothing about the URL itself was wrong.
///
/// Set <c>AvatarsRootPath</c> to an absolute path outside the deployed
/// application folder (see SECRETS.md for the exact runasp.net
/// recommendation) to make uploads survive a redeploy.
/// </summary>
public class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>
    /// Absolute path to a folder used to store avatars, outside the
    /// deployed application folder. Empty/unset falls back to
    /// <c>{ContentRoot}/wwwroot/uploads/avatars</c>.
    /// </summary>
    public string? AvatarsRootPath { get; set; }

    /// <summary>
    /// Absolute path to a folder used to persist ASP.NET Core Data
    /// Protection keys (see Program.cs's AddDataProtection call), outside
    /// the deployed application folder. Left empty, the framework default
    /// applies - typically a per-user profile folder on Windows hosting,
    /// which most shared hosts (including runasp.net, per the reported
    /// symptom this fixes) recreate on every deploy, silently invalidating
    /// every previously-issued password-reset/email-confirmation link and
    /// any cookie protected by IDataProtector the moment a new deploy
    /// lands. This is a plain file path, not a secret - the risk from it
    /// leaking is that someone with disk access could forge tokens
    /// normally protected by these keys, the same risk as leaving the
    /// framework default in place, just at a predictable location instead
    /// of an unpredictable one.
    /// </summary>
    public string? DataProtectionKeysPath { get; set; }
}

namespace Gam3eya.Contracts.Options;

/// <summary>
/// Base URL of the deployed frontend SPA, used to build clickable links
/// (password reset, email confirmation, ...) that are embedded in
/// transactional emails. Must not have a trailing slash.
/// </summary>
public class FrontendSettings
{
    public const string SectionName = "FrontendSettings";

    public string BaseUrl { get; set; } = string.Empty;
}

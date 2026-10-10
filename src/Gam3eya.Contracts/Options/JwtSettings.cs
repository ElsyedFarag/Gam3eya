namespace Gam3eya.Contracts.Options;

public class JwtSettings
{
    public const string SectionName = "JwtSettings";

    public string SecretKey { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public int ExpiryMinutes { get; set; } = 60;

    public int RefreshTokenExpiryDays { get; set; } = 7;

    /// <summary>
    /// Validity window, in minutes, for the short-lived challenge token
    /// issued between "password verified" and "2FA code verified" during a
    /// two-factor login. Deliberately short since it only needs to survive
    /// the couple of minutes it takes to receive and type an SMS code.
    /// </summary>
    public int TwoFactorChallengeExpiryMinutes { get; set; } = 5;
}

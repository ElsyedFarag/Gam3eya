namespace Gam3eya.Application.Features.Auth.Dtos;

/// <summary>Submitted after <see cref="Commands.LoginCommandHandler"/> returns <c>RequiresTwoFactor: true</c>.</summary>
public class VerifyLoginTwoFactorDto
{
    public string ChallengeToken { get; set; } = null!;
    public string Code { get; set; } = null!;
}

/// <summary>Requests a fresh SMS code for an in-progress login challenge, subject to the same cooldown as the initial send.</summary>
public class ResendLoginTwoFactorDto
{
    public string ChallengeToken { get; set; } = null!;
}

/// <summary>Confirms the code sent by <c>POST /auth/2fa/enable</c>, turning two-factor login on for the calling account.</summary>
public class ConfirmEnableTwoFactorDto
{
    public string Code { get; set; } = null!;
}

/// <summary>Password re-entry is required to turn 2FA off, same as any other security-downgrading action.</summary>
public class DisableTwoFactorDto
{
    public string Password { get; set; } = null!;
}

/// <summary>Starts the authenticator-app setup; password re-entry because it may replace an SMS second factor.</summary>
public class SetupAuthenticatorDto
{
    public string Password { get; set; } = null!;
}

/// <summary>The first valid code from the user's authenticator app, proving the secret was scanned correctly.</summary>
public class ConfirmAuthenticatorDto
{
    public string Code { get; set; } = null!;
}

public class RegenerateRecoveryCodesDto
{
    public string Password { get; set; } = null!;
}

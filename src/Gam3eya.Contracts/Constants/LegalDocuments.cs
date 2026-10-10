namespace Gam3eya.Contracts.Constants;

/// <summary>
/// Bump <see cref="CurrentTermsVersion"/> whenever the Terms of Service /
/// Privacy Policy text changes materially - every account whose
/// ApplicationUser.AcceptedTermsVersion doesn't match this value gets
/// RequiresTermsAcceptance = true (see GetTermsStatusQueryHandler and
/// LoginCommandHandler) until they accept again. A plain string (not a
/// number) so it can be a date stamp ("2026-09-05") or a semantic version
/// ("1.1") - whatever the legal/product team actually wants to track.
///
/// The document text itself deliberately isn't modeled or served from
/// here: legal copy is content to be reviewed by an actual lawyer and
/// hosted as a static page by the frontend (see frontend/src/pages/TermsPage.tsx),
/// not something to template out of backend code. This constant only
/// answers "has this specific user consented to the current version".
/// </summary>
public static class LegalDocuments
{
    public const string CurrentTermsVersion = "1.0";
}

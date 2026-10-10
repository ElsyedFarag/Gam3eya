/**
 * Mirrors Gam3eya.Contracts.Constants.LegalDocuments.CurrentTermsVersion
 * on the backend - kept in sync manually since frontend and backend are
 * separately deployable. This value is display-only here (shown on
 * TermsPage); the value that actually matters for gating access is the
 * backend's, compared server-side in GetTermsStatusQueryHandler /
 * AuthSessionService against each user's stored AcceptedTermsVersion.
 * Bumping this without also bumping the backend constant only means the
 * page displays the wrong version number - it doesn't change who gets
 * re-prompted.
 */
export const LegalDocuments = {
  currentTermsVersion: '1.0',
};

namespace Gam3eya.Application.Common.Interfaces;

/// <summary>
/// Stores a KYC identity-document image (national ID front/back photos)
/// and returns an opaque storage key - deliberately NOT a URL the way
/// <c>IAvatarStorageService</c> returns one. A government ID photo must
/// never be reachable by a bare link the way an avatar is (avatars are
/// served publicly by design via UseStaticFiles - see
/// LocalAvatarStorageService); every read of a document stored here
/// goes through GetKycDocumentQuery's owner-or-admin authorization
/// check instead, using the key this returns to look the file back up.
/// </summary>
public interface IKycDocumentStorageService
{
    /// <summary>Saves the document, returning an opaque key to pass to <see cref="ReadAsync"/> later - never a path or URL a caller could use directly.</summary>
    Task<string> SaveAsync(
        Guid userId,
        byte[] content,
        string fileExtension,
        CancellationToken cancellationToken);

    /// <summary>Returns the raw bytes for a previously-saved document, or null if the key doesn't resolve to an existing file.</summary>
    Task<byte[]?> ReadAsync(string documentKey, CancellationToken cancellationToken);
}

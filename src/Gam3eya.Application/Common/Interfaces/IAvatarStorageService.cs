namespace Gam3eya.Application.Common.Interfaces;

/// <summary>
/// Persists user profile-picture files outside the database and hands
/// back a relative URL the frontend can render directly as an
/// <c>&lt;img src&gt;</c>. Kept as its own small abstraction (rather than
/// reusing e.g. <c>IReceiptPdfService</c>'s pattern) since receipts are
/// generated on demand and never stored, while avatars are user-uploaded
/// binary content that has to live somewhere between requests.
/// </summary>
public interface IAvatarStorageService
{
    /// <summary>
    /// Saves <paramref name="content"/> as the given user's profile
    /// picture, replacing (and deleting) any previously stored picture
    /// for that user regardless of its extension - a user can only ever
    /// have one avatar file on disk at a time, so this never leaks
    /// orphaned files across re-uploads.
    /// </summary>
    /// <param name="userId">Owner of the picture.</param>
    /// <param name="content">Raw file bytes - already validated by the caller.</param>
    /// <param name="fileExtension">
    /// Extension including the dot (e.g. <c>.jpg</c>), derived from the
    /// validated content-type rather than the client-supplied file name,
    /// so it can't be used to smuggle an unexpected extension onto disk.
    /// </param>
    /// <returns>The relative URL the picture is now reachable at.</returns>
    Task<string> SaveAsync(
        Guid userId,
        byte[] content,
        string fileExtension,
        CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the stored file behind <paramref name="relativeUrl"/> if it
    /// exists. A no-op (not an error) when the file is already gone, since
    /// callers use this defensively (e.g. before overwriting, or when the
    /// user removes their picture) and don't need to special-case "already
    /// missing".
    /// </summary>
    void Delete(string? relativeUrl);

    /// <summary>
    /// Absolute path to the folder avatars are physically stored in.
    /// Exposed so Program.cs can serve that exact folder as static files
    /// and detect a missing file to fall back to a default avatar,
    /// without duplicating the storage root's resolution/fallback logic
    /// in two places.
    /// </summary>
    string GetFolderPath();
}

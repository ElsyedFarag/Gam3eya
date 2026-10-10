namespace Gam3eya.Domain.Common;

/// <summary>
/// Confirms an uploaded file's actual bytes match one of the image formats
/// this app accepts (JPEG/PNG/WEBP), regardless of what the client
/// *claimed* the Content-Type or file extension was. A declared
/// Content-Type is just a header the uploader's browser/HTTP client sent -
/// trivially set to "image/jpeg" on a file that is actually anything else
/// (an HTML file with an embedded script, a ZIP, a PHP file on a
/// misconfigured host) - so checking only the declared type, as
/// UploadProfilePictureCommand/SubmitKycVerificationCommand did before
/// this existed, verifies nothing about what was actually stored on disk
/// and later served back (avatars) or reviewed by an admin (KYC).
/// </summary>
public static class ImageFileSignature
{
    /// <summary>
    /// True if <paramref name="content"/>'s first bytes match the magic
    /// number for the image format its declared <paramref name="contentType"/>
    /// claims to be. An unrecognized content type returns false - callers
    /// are expected to also validate the content type itself is one of the
    /// allowed values before/alongside this check.
    /// </summary>
    public static bool MatchesDeclaredType(byte[]? content, string? contentType)
    {
        if (content is null || contentType is null)
        {
            return false;
        }

        return contentType.ToLowerInvariant() switch
        {
            "image/jpeg" => StartsWith(content, 0xFF, 0xD8, 0xFF),
            "image/png" => StartsWith(content, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
            // RIFF....WEBP - the 4 bytes at offset 8 identify the RIFF
            // container's payload as WEBP specifically (offsets 4-7 are a
            // file-size field, not part of the signature).
            "image/webp" => StartsWith(content, 0x52, 0x49, 0x46, 0x46) &&
                             content.Length >= 12 &&
                             content[8] == 0x57 && content[9] == 0x45 && content[10] == 0x42 && content[11] == 0x50,
            _ => false,
        };
    }

    private static bool StartsWith(byte[] content, params byte[] signature)
    {
        if (content.Length < signature.Length)
        {
            return false;
        }

        for (var i = 0; i < signature.Length; i++)
        {
            if (content[i] != signature[i])
            {
                return false;
            }
        }

        return true;
    }
}

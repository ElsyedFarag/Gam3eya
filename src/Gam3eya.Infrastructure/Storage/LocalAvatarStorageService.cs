using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Contracts.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gam3eya.Infrastructure.Storage;

/// <summary>
/// Stores profile pictures directly on the API's own disk, under
/// <c>wwwroot/uploads/avatars</c>, served back out by <c>app.UseStaticFiles()</c>
/// (see Program.cs). Deliberately the simplest thing that works for a
/// single-instance deployment (like the current runasp.net hosting) -
/// there's no CDN/blob-storage config anywhere else in this project, so
/// adding one here would be new infrastructure with nothing else to
/// justify it. If this API ever moves behind a load balancer with
/// multiple instances/ephemeral disks, swap this implementation for one
/// backed by blob storage (e.g. Azure Blob/S3) without touching
/// <see cref="IAvatarStorageService"/>'s callers.
/// </summary>
public class LocalAvatarStorageService : IAvatarStorageService
{
    private const string RelativeFolder = "uploads/avatars";

    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<LocalAvatarStorageService> _logger;
    private readonly StorageOptions _options;

    public LocalAvatarStorageService(
        IWebHostEnvironment environment,
        ILogger<LocalAvatarStorageService> logger,
        IOptions<StorageOptions> options)
    {
        _environment = environment;
        _logger = logger;
        _options = options.Value;
    }

    public async Task<string> SaveAsync(
        Guid userId,
        byte[] content,
        string fileExtension,
        CancellationToken cancellationToken)
    {
        var folderPath = GetFolderPath();
        Directory.CreateDirectory(folderPath);

        // One avatar per user regardless of extension - delete any
        // previous file(s) for this user first so re-uploading in a
        // different format (e.g. png after a jpg) doesn't leave the old
        // one behind forever.
        DeleteExistingFilesFor(folderPath, userId);

        // The filename itself carries a version stamp (not just the
        // userId+extension) specifically so re-uploading changes the URL.
        // A stable "{userId}{extension}" URL means a same-format
        // re-upload (jpg replacing jpg) keeps the exact same
        // ProfilePictureUrl - the file on disk changes, but the browser
        // has no reason to know that, and either serves the old image
        // from its own cache or a 304 comes back with the old body. The
        // frontend's <img src> also won't re-render on an unchanged URL
        // even once the new profile object is in the React Query cache.
        // Ticks guarantees a fresh name every call without needing to
        // hash the content.
        var fileName = $"{userId}-{DateTime.UtcNow.Ticks}{fileExtension}";
        var filePath = Path.Combine(folderPath, fileName);

        await File.WriteAllBytesAsync(filePath, content, cancellationToken);

        return $"/{RelativeFolder}/{fileName}";
    }

    public void Delete(string? relativeUrl)
    {
        if (string.IsNullOrWhiteSpace(relativeUrl))
        {
            return;
        }

        var fileName = Path.GetFileName(relativeUrl);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return;
        }

        var filePath = Path.Combine(GetFolderPath(), fileName);

        TryDeleteFile(filePath);
    }

    public string GetFolderPath()
    {
        if (!string.IsNullOrWhiteSpace(_options.AvatarsRootPath))
        {
            return _options.AvatarsRootPath;
        }

        // WebRootPath is only null if a wwwroot folder didn't exist at
        // startup - fall back to creating one under ContentRootPath so
        // this doesn't hard-crash a deployment that never needed static
        // files before this feature existed.
        var webRoot = _environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRoot))
        {
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");
        }

        return Path.Combine(webRoot, "uploads", "avatars");
    }

    /// <summary>
    /// Deletes every previously stored file for this user regardless of
    /// extension or version stamp - filenames are now
    /// "{userId}-{ticks}{ext}" (see SaveAsync), so the glob has to match
    /// on the userId prefix rather than an exact "{userId}.*" name.
    /// </summary>
    private void DeleteExistingFilesFor(string folderPath, Guid userId)
    {
        string[] existingFiles;
        try
        {
            existingFiles = Directory.GetFiles(folderPath, $"{userId}-*")
                .Concat(Directory.GetFiles(folderPath, $"{userId}.*")) // pre-versioning files, if any survive an upgrade
                .ToArray();
        }
        catch (IOException ex)
        {
            _logger.LogWarning(
                ex,
                "Could not enumerate existing avatar files for user {UserId} before replacing.",
                userId);
            return;
        }

        foreach (var existingFile in existingFiles)
        {
            TryDeleteFile(existingFile);
        }
    }

    private void TryDeleteFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (IOException ex)
        {
            // Deletion is best-effort cleanup, not a correctness
            // requirement - a leftover file on disk is harmless (it's no
            // longer referenced by ApplicationUser.ProfilePictureUrl), so
            // this is logged and swallowed rather than failing the
            // caller's upload/remove request over it.
            _logger.LogWarning(ex, "Could not delete avatar file at {FilePath}.", filePath);
        }
    }
}

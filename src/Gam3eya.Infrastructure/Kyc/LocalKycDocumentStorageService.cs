using Gam3eya.Application.Common.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Infrastructure.Kyc;

/// <summary>
/// Stores KYC documents under the API's ContentRootPath - explicitly
/// NOT under WebRootPath/wwwroot the way LocalAvatarStorageService's
/// files are, so nothing in UseStaticFiles' pipeline can ever serve one
/// of these directly by URL regardless of how it's configured elsewhere;
/// the only way to read one back is GetKycDocumentQuery's
/// owner-or-admin-checked call to <see cref="ReadAsync"/>. Same
/// swappable-behind-an-interface reasoning as
/// LocalAvatarStorageService if this ever needs to move to encrypted
/// blob storage instead.
/// </summary>
public class LocalKycDocumentStorageService : IKycDocumentStorageService
{
    private const string StorageRelativePath = "kyc-uploads";

    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<LocalKycDocumentStorageService> _logger;

    public LocalKycDocumentStorageService(
        IWebHostEnvironment environment,
        ILogger<LocalKycDocumentStorageService> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public async Task<string> SaveAsync(
        Guid userId,
        byte[] content,
        string fileExtension,
        CancellationToken cancellationToken)
    {
        var directory = GetStorageDirectory();
        Directory.CreateDirectory(directory);

        // Unlike LocalAvatarStorageService's one-file-per-user scheme,
        // each call here gets its own unguessable file name - a
        // KycVerification row is an immutable historical submission
        // (see that entity's doc comment), so a new submission must
        // never overwrite an old one's file out from under it.
        var fileName = $"{userId:D}-{Guid.NewGuid():N}{fileExtension}";
        var physicalPath = Path.Combine(directory, fileName);

        await File.WriteAllBytesAsync(physicalPath, content, cancellationToken);

        return fileName;
    }

    public async Task<byte[]?> ReadAsync(string documentKey, CancellationToken cancellationToken)
    {
        // GetFileName strips any directory segments, so a documentKey
        // that somehow contained "../.." still only ever resolves to a
        // file directly inside GetStorageDirectory() - same defense as
        // LocalAvatarStorageService.Delete.
        var fileName = Path.GetFileName(documentKey);

        if (string.IsNullOrEmpty(fileName))
        {
            return null;
        }

        var physicalPath = Path.Combine(GetStorageDirectory(), fileName);

        if (!File.Exists(physicalPath))
        {
            return null;
        }

        try
        {
            return await File.ReadAllBytesAsync(physicalPath, cancellationToken);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Failed to read KYC document {FileName}.", fileName);
            return null;
        }
    }

    private string GetStorageDirectory() =>
        Path.Combine(_environment.ContentRootPath, StorageRelativePath);
}

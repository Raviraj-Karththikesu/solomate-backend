using Microsoft.Extensions.DependencyInjection.Extensions;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
using Solo_Mate_backend.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Approved upload rules (Task 08 section 11: "allowed file extensions, MIME types, file size
/// thresholds and antivirus scan responsibility" are targets to approve). Nothing is defaulted:
/// an unconfigured policy rejects every upload as PolicyPending.
/// </summary>
public sealed class ProviderUploadPolicy
{
    // Magic-byte signatures for the formats this module can verify. Policy chooses a subset.
    private static readonly Dictionary<string, (string[] Extensions, Func<byte[], bool> Matches)> Known = new(StringComparer.Ordinal)
    {
        ["image/jpeg"] = (new[] { ".jpg", ".jpeg" }, b => b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF),
        ["image/png"] = (new[] { ".png" }, b => b.Length >= 8 && b.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })),
        ["image/webp"] = (new[] { ".webp" }, b => b.Length >= 12 && b.AsSpan(0, 4).SequenceEqual("RIFF"u8) && b.AsSpan(8, 4).SequenceEqual("WEBP"u8)),
        ["application/pdf"] = (new[] { ".pdf" }, b => b.Length >= 5 && b.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
    };

    public static readonly ProviderUploadPolicy NotConfigured = new();

    private ProviderUploadPolicy() { }

    public ProviderUploadPolicy(long maxMediaBytes, long maxDocumentBytes, IReadOnlyCollection<string> mediaContentTypes,
        IReadOnlyCollection<string> documentContentTypes, IReadOnlyCollection<string> documentTypes, int maxMediaPerListing,
        bool requireMalwareScan)
    {
        if (maxMediaBytes is < 1 or > 50 * 1024 * 1024 || maxDocumentBytes is < 1 or > 50 * 1024 * 1024)
            throw new InvalidOperationException("Upload size limits must be between 1 byte and 50 MB.");
        if (maxMediaPerListing is < 1 or > 100) throw new InvalidOperationException("Media-per-listing limit must be 1-100.");
        if (mediaContentTypes.Count == 0 || documentContentTypes.Count == 0 || documentTypes.Count == 0 ||
            mediaContentTypes.Concat(documentContentTypes).Any(t => !Known.ContainsKey(t)) ||
            mediaContentTypes.Any(t => !t.StartsWith("image/", StringComparison.Ordinal)))
            throw new InvalidOperationException("Upload content types must be a verifiable subset (media: images only).");
        if (documentTypes.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 50 || !t.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')))
            throw new InvalidOperationException("Document types must be codes of letters, digits or '_' (max 50).");
        IsConfigured = true;
        MaxMediaBytes = maxMediaBytes;
        MaxDocumentBytes = maxDocumentBytes;
        MediaContentTypes = new HashSet<string>(mediaContentTypes, StringComparer.Ordinal);
        DocumentContentTypes = new HashSet<string>(documentContentTypes, StringComparer.Ordinal);
        DocumentTypes = new HashSet<string>(documentTypes, StringComparer.Ordinal);
        MaxMediaPerListing = maxMediaPerListing;
        RequireMalwareScan = requireMalwareScan;
    }

    public bool IsConfigured { get; }
    public long MaxMediaBytes { get; }
    public long MaxDocumentBytes { get; }
    public IReadOnlySet<string> MediaContentTypes { get; } = new HashSet<string>();
    public IReadOnlySet<string> DocumentContentTypes { get; } = new HashSet<string>();
    public IReadOnlySet<string> DocumentTypes { get; } = new HashSet<string>();
    public int MaxMediaPerListing { get; }
    public bool RequireMalwareScan { get; }

    /// <summary>Reads at most max+1 bytes, then checks size (413), declared type, extension and magic bytes (415).</summary>
    public static async Task<(byte[] Bytes, string ContentType)> ReadVerifiedAsync(ProviderUpload upload, long maxBytes,
        IReadOnlySet<string> allowed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        if (upload.DeclaredLength > maxBytes)
            throw new ProviderOperationException(ProviderOperationError.PayloadTooLarge, "The file exceeds the allowed size.");
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await upload.Content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
                throw new ProviderOperationException(ProviderOperationError.PayloadTooLarge, "The file exceeds the allowed size.");
            buffer.Write(chunk, 0, read);
        }
        var bytes = buffer.ToArray();
        if (bytes.Length == 0) throw new ProviderOperationException(ProviderOperationError.InvalidInput, "The file is empty.");

        var declared = (upload.DeclaredContentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        var extension = Path.GetExtension(upload.FileName ?? string.Empty).ToLowerInvariant();
        if (!allowed.Contains(declared) || !Known.TryGetValue(declared, out var format) ||
            !format.Extensions.Contains(extension) || !format.Matches(bytes))
            throw new ProviderOperationException(ProviderOperationError.UnsupportedMediaType, "The file type is not allowed.");
        return (bytes, declared);
    }
}

public sealed class UnconfiguredProviderFileStorage : IProviderFileStorage
{
    public bool IsConfigured => false;
    public Task PutAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No approved provider file storage is configured.");
    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No approved provider file storage is configured.");
}

public sealed class UnconfiguredProviderFileScanner : IProviderFileScanner
{
    public bool IsConfigured => false;
    public Task<ProviderFileScanVerdict> ScanAsync(Stream content, CancellationToken cancellationToken) =>
        Task.FromResult(ProviderFileScanVerdict.Unavailable);
}

/// <summary>
/// Media and evidence uploads (FR-PRO-06, FR-PRO-09). Order: authorize (read-only) → validate
/// bytes → scan → store with a server-generated private key → commit metadata; a failed commit
/// deletes the stored object. Removal commits first, then deletes the object.
/// </summary>
public sealed class ProviderAssetService(
    IProviderAssetMutationRepository repository,
    IProviderFileStorage storage,
    IProviderFileScanner scanner,
    ProviderUploadPolicy policy,
    ILogger<ProviderAssetService> logger) : IProviderAssetService
{
    public async Task<ProviderMediaMutationResponse> AddListingMediaAsync(Guid authenticatedUserId, Guid listingId,
        string expectedVersion, ProviderUpload upload, CancellationToken cancellationToken = default)
    {
        RequireUploadsAvailable();
        var providerId = await repository.RequireMediaEditableAsync(authenticatedUserId, listingId, expectedVersion,
            policy.MaxMediaPerListing, cancellationToken);
        var (bytes, contentType) = await ProviderUploadPolicy.ReadVerifiedAsync(upload, policy.MaxMediaBytes,
            policy.MediaContentTypes, cancellationToken);
        await ScanAsync(bytes, cancellationToken);
        var key = $"providers/{providerId:N}/listings/{listingId:N}/media/{Guid.NewGuid():N}";
        return await StoreThenCommitAsync(key, bytes, contentType, () =>
            repository.AddMediaAsync(authenticatedUserId, listingId, expectedVersion, contentType, key,
                policy.MaxMediaPerListing, cancellationToken), cancellationToken);
    }

    public async Task<ProviderListingVersionResponse> RemoveListingMediaAsync(Guid authenticatedUserId, Guid listingId,
        Guid mediaId, string expectedVersion, CancellationToken cancellationToken = default)
    {
        if (!storage.IsConfigured)
            throw new ProviderOperationException(ProviderOperationError.Unavailable, "Provider file storage is unavailable.");
        var (response, key) = await repository.RemoveMediaAsync(authenticatedUserId, listingId, mediaId, expectedVersion,
            cancellationToken);
        try { await storage.DeleteAsync(key, CancellationToken.None); }
        catch (Exception exception)
        {
            // Metadata is already removed; the object is unreachable and left for the retention sweep.
            logger.LogWarning("Provider media object deletion deferred: {Error}", exception.GetType().Name);
        }
        return response;
    }

    public async Task<ProviderDocumentMutationResponse> AddDocumentAsync(Guid authenticatedUserId, string expectedProfileVersion,
        string documentType, DateTimeOffset? expiresAt, ProviderUpload upload, CancellationToken cancellationToken = default)
    {
        RequireUploadsAvailable();
        if (string.IsNullOrWhiteSpace(documentType) || !policy.DocumentTypes.Contains(documentType))
            throw new ProviderOperationException(ProviderOperationError.InvalidInput, "The document type is not allowed.");
        if (expiresAt is { } expiry && expiry.ToUniversalTime() <= DateTimeOffset.UtcNow)
            throw new ProviderOperationException(ProviderOperationError.InvalidInput, "The document expiry must be in the future.");

        var providerId = await repository.RequireDocumentUploadAllowedAsync(authenticatedUserId, expectedProfileVersion,
            cancellationToken);
        var (bytes, contentType) = await ProviderUploadPolicy.ReadVerifiedAsync(upload, policy.MaxDocumentBytes,
            policy.DocumentContentTypes, cancellationToken);
        await ScanAsync(bytes, cancellationToken);
        var key = $"providers/{providerId:N}/documents/{Guid.NewGuid():N}";
        return await StoreThenCommitAsync(key, bytes, contentType, () =>
            repository.AddDocumentAsync(authenticatedUserId, expectedProfileVersion, documentType, expiresAt, key,
                cancellationToken), cancellationToken);
    }

    private void RequireUploadsAvailable()
    {
        if (!policy.IsConfigured)
            throw new ProviderOperationException(ProviderOperationError.PolicyPending, "Upload policy awaits approval.");
        if (policy.RequireMalwareScan && !scanner.IsConfigured)
            throw new ProviderOperationException(ProviderOperationError.PolicyPending, "Malware scanning is required but not configured.");
        if (!storage.IsConfigured)
            throw new ProviderOperationException(ProviderOperationError.Unavailable, "Provider file storage is unavailable.");
    }

    private async Task ScanAsync(byte[] bytes, CancellationToken cancellationToken)
    {
        if (!policy.RequireMalwareScan) return;
        using var stream = new MemoryStream(bytes, writable: false);
        switch (await scanner.ScanAsync(stream, cancellationToken))
        {
            case ProviderFileScanVerdict.Clean: return;
            case ProviderFileScanVerdict.Infected:
                throw new ProviderOperationException(ProviderOperationError.InvalidInput, "The file failed the safety check.");
            default:
                throw new ProviderOperationException(ProviderOperationError.Unavailable, "File scanning is unavailable.");
        }
    }

    private async Task<T> StoreThenCommitAsync<T>(string key, byte[] bytes, string contentType, Func<Task<T>> commit,
        CancellationToken cancellationToken)
    {
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            await storage.PutAsync(key, stream, contentType, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Provider file storage write failed: {Error}", exception.GetType().Name);
            throw new ProviderOperationException(ProviderOperationError.Unavailable, "Provider file storage is unavailable.");
        }

        try
        {
            return await commit();
        }
        catch
        {
            // Never leave an unreferenced object behind (Task 08: delete unsafe/temporary objects).
            try { await storage.DeleteAsync(key, CancellationToken.None); }
            catch (Exception cleanup) { logger.LogWarning("Provider orphan cleanup deferred: {Error}", cleanup.GetType().Name); }
            throw;
        }
    }
}

public static class ProviderAssetRegistration
{
    /// <summary>Fail-closed defaults registered by AddServiceProviderModule.</summary>
    public static void AddProviderAssetDefaults(IServiceCollection services)
    {
        services.TryAddSingleton(ProviderUploadPolicy.NotConfigured);
        services.TryAddSingleton<IProviderFileStorage, UnconfiguredProviderFileStorage>();
        services.TryAddSingleton<IProviderFileScanner, UnconfiguredProviderFileScanner>();
        services.TryAddScoped<IProviderAssetMutationRepository, ProviderAssetMutationRepository>();
        services.TryAddScoped<IProviderAssetService, ProviderAssetService>();
    }

    /// <summary>
    /// Applies the approved upload policy from ServiceProviders:Uploads. Storage and scanner
    /// implementations are registered separately once a provider is chosen (B-6).
    /// </summary>
    public static IServiceCollection AddProviderAssetUploads(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection("ServiceProviders:Uploads");
        if (!section.Exists()) return services;
        long Required(string key) => section.GetValue<long?>(key)
            ?? throw new InvalidOperationException($"ServiceProviders:Uploads:{key} is required.");
        var scan = section.GetValue<bool?>("RequireMalwareScan")
            ?? throw new InvalidOperationException("ServiceProviders:Uploads:RequireMalwareScan must be set explicitly.");
        var policy = new ProviderUploadPolicy(Required("MaxMediaBytes"), Required("MaxDocumentBytes"),
            section.GetSection("MediaContentTypes").Get<string[]>() ?? Array.Empty<string>(),
            section.GetSection("DocumentContentTypes").Get<string[]>() ?? Array.Empty<string>(),
            section.GetSection("DocumentTypes").Get<string[]>() ?? Array.Empty<string>(),
            (int)Required("MaxMediaPerListing"), scan);
        services.Replace(ServiceDescriptor.Singleton(policy));
        return services;
    }
}

using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>Reads a stored provider file back (used to serve a published listing image).</summary>
public interface IProviderFileReader
{
    /// <summary>Opens the object, or returns null when it does not exist.</summary>
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
}

/// <summary>
/// DEVELOPMENT-ONLY private file storage on the local disk. Registered only
/// when the host is Development and ServiceProviders:Uploads:LocalDirectory is
/// set. It exists so the provider image flow can be exercised locally; the
/// production storage provider is still an open decision (B-6) and nothing here
/// is a recommendation for it. Keys are server-generated and never leave the
/// server; a key that tries to leave the root directory is refused.
/// </summary>
public sealed class LocalDiskProviderFileStorage : IProviderFileStorage, IProviderFileReader
{
    private readonly string _root;

    public LocalDiskProviderFileStorage(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
            throw new ArgumentException("A directory is required.", nameof(rootDirectory));

        _root = Path.GetFullPath(rootDirectory);
        Directory.CreateDirectory(_root);
    }

    public bool IsConfigured => true;

    private string PathFor(string storageKey)
    {
        // Keys look like providers/{guid}/listings/{guid}/media/{guid}; allow only those characters.
        if (string.IsNullOrWhiteSpace(storageKey) || storageKey.Length > 300 ||
            !storageKey.All(c => char.IsAsciiLetterOrDigit(c) || c == '/'))
            throw new InvalidOperationException("Invalid storage key.");

        var full = Path.GetFullPath(Path.Combine(_root, storageKey.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid storage key.");

        return full;
    }

    public async Task PutAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var path = PathFor(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(file, cancellationToken);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = PathFor(storageKey);
        if (File.Exists(path)) File.Delete(path);

        return Task.CompletedTask;
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = PathFor(storageKey);

        return Task.FromResult<Stream?>(
            File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null);
    }
}

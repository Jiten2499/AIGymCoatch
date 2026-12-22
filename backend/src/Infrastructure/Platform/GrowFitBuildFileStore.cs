using LifeFitAI.Application.Platform;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Infrastructure.Platform;

public sealed class GrowFitBuildFileStore : IGrowFitBuildFileStore
{
    private readonly string _root;

    public GrowFitBuildFileStore(IOptions<StorageOptions> options)
    {
        var root = string.IsNullOrWhiteSpace(options.Value.RootPath) ? "storage" : options.Value.RootPath;
        _root = Path.GetFullPath(root);
    }

    public async Task SaveAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        var path = Resolve(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        if (content.CanSeek)
        {
            content.Position = 0;
        }

        await content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryResolve(key, out var path) || !File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    private string Resolve(string key) => TryResolve(key, out var path) ? path : throw new InvalidOperationException("The storage key is not valid.");

    private bool TryResolve(string key, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(key) || key.Length > 200 || key.Contains("..", StringComparison.Ordinal) || key.Contains(':', StringComparison.Ordinal) || key.Contains("://", StringComparison.Ordinal))
        {
            return false;
        }

        var combined = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        var root = _root.EndsWith(Path.DirectorySeparatorChar) ? _root : _root + Path.DirectorySeparatorChar;
        if (!combined.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        path = combined;
        return true;
    }
}

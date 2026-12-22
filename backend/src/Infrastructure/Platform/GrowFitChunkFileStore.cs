using LifeFitAI.Application.Platform;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Infrastructure.Platform;

public sealed class GrowFitChunkFileStore : IGrowFitChunkFiles
{
    private readonly string _root;

    public GrowFitChunkFileStore(IOptions<StorageOptions> options)
    {
        var root = string.IsNullOrWhiteSpace(options.Value.RootPath) ? "storage" : options.Value.RootPath;
        _root = Path.GetFullPath(Path.Combine(root, "growfit-uploads"));
    }

    public async Task WriteAsync(Guid uploadId, int index, Stream content, CancellationToken cancellationToken)
    {
        var directory = SessionDirectory(uploadId);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"{index:D5}.part");
        await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        if (content.CanSeek)
        {
            content.Position = 0;
        }

        await content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Stream> OpenAssembledAsync(Guid uploadId, int chunkCount, CancellationToken cancellationToken)
    {
        var directory = SessionDirectory(uploadId);
        var assembled = Path.Combine(directory, "package.bin");
        await using (var output = new FileStream(assembled, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            for (var index = 0; index < chunkCount; index++)
            {
                var part = Path.Combine(directory, $"{index:D5}.part");
                if (!File.Exists(part))
                {
                    throw new FileNotFoundException("A GrowFit upload piece is missing.", part);
                }

                await using var input = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
                await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
            }
        }

        return new FileStream(assembled, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
    }

    public void Delete(Guid uploadId)
    {
        var directory = SessionDirectory(uploadId);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private string SessionDirectory(Guid uploadId) => Path.Combine(_root, uploadId.ToString("N"));
}

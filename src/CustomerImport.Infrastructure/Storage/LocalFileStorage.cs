using System.ComponentModel.DataAnnotations;
using CustomerImport.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Storage;

public sealed class FileStorageOptions
{
    public const string SectionName = "Storage";

    [Required]
    public string RootPath { get; init; } = "uploads";
}

/// <summary>Uploads on the local disk (a Docker volume). An object store would be another IFileStorage.</summary>
public sealed class LocalFileStorage(IOptions<FileStorageOptions> options) : IFileStorage
{
    private const int BufferSize = 81_920;
    private readonly string _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Value.RootPath));

    public async Task<string> SaveTempAsync(Stream content, CancellationToken cancellationToken)
    {
        var name = Path.Combine("tmp", Guid.NewGuid().ToString("N"));
        var path = Resolve(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
            await content.CopyToAsync(file, BufferSize, cancellationToken);
        }
        catch
        {
            File.Delete(path);
            throw;
        }

        return name;
    }

    public Task PromoteAsync(string tempName, string storedName, CancellationToken cancellationToken)
    {
        File.Move(Resolve(tempName), Resolve(storedName));
        return Task.CompletedTask;
    }

    public Stream OpenRead(string name) =>
        new FileStream(Resolve(name), FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true);

    public long GetSize(string name)
    {
        var file = new FileInfo(Resolve(name));
        return file.Exists ? file.Length : throw new FileNotFoundException("Stored upload is missing.", name);
    }

    public Task DeleteAsync(string name, CancellationToken cancellationToken)
    {
        File.Delete(Resolve(name));
        return Task.CompletedTask;
    }

    private string Resolve(string name)
    {
        var path = Path.GetFullPath(Path.Combine(_root, name));
        if (Path.IsPathRooted(name) || !path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("File name must stay inside the storage root.", nameof(name));
        }

        return path;
    }
}

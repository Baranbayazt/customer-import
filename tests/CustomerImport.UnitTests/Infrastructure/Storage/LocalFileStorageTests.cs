using CustomerImport.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace CustomerImport.UnitTests.Infrastructure.Storage;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "storage-test-" + Guid.NewGuid().ToString("N"));
    private readonly LocalFileStorage _sut;

    public LocalFileStorageTests() =>
        _sut = new LocalFileStorage(Options.Create(new FileStorageOptions { RootPath = _root }));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task Saves_to_a_temp_name_then_promotes_and_reads_back()
    {
        var temp = await _sut.SaveTempAsync(new MemoryStream([1, 2, 3]), CancellationToken.None);
        await _sut.PromoteAsync(temp, "job.csv", CancellationToken.None);

        await using var read = _sut.OpenRead("job.csv");
        var buffer = new MemoryStream();
        await read.CopyToAsync(buffer);

        buffer.ToArray().ShouldBe([1, 2, 3]);
        File.Exists(Path.Combine(_root, temp)).ShouldBeFalse();
    }

    [Fact]
    public async Task Partial_file_is_removed_when_the_source_fails()
    {
        await Should.ThrowAsync<IOException>(() => _sut.SaveTempAsync(new FailingStream(), CancellationToken.None));

        Directory.GetFiles(_root, "*", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    [Fact]
    public async Task Delete_is_idempotent_and_missing_files_cannot_be_opened()
    {
        var temp = await _sut.SaveTempAsync(new MemoryStream([1]), CancellationToken.None);

        await _sut.DeleteAsync(temp, CancellationToken.None);
        await _sut.DeleteAsync(temp, CancellationToken.None);

        Should.Throw<FileNotFoundException>(() => _sut.OpenRead(temp));
    }

    [Fact]
    public async Task Root_path_with_a_trailing_separator_works()
    {
        var storage = new LocalFileStorage(Options.Create(new FileStorageOptions { RootPath = _root + Path.DirectorySeparatorChar }));

        var temp = await storage.SaveTempAsync(new MemoryStream([1]), CancellationToken.None);

        storage.OpenRead(temp).Dispose();
    }

    [Theory]
    [InlineData("../escape.csv")]
    [InlineData("/etc/passwd")]
    public void Names_cannot_escape_the_root(string name)
    {
        Should.Throw<ArgumentException>(() => _sut.OpenRead(name));
    }

    private sealed class FailingStream : MemoryStream
    {
        private int _reads;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _reads++ == 0 ? ValueTask.FromResult(1) : throw new IOException("connection reset");
    }
}

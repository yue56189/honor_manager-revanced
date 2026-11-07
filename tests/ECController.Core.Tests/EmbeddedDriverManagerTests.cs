using System.Security.Cryptography;
using ECController.Core.Driver;

namespace ECController.Core.Tests;

public class EmbeddedDriverManagerTests
{
    private static readonly byte[] DriverBytes = [0x01, 0x02, 0x03, 0x04];

    private static string Sha256(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    [Fact]
    public void Prepare_writes_file_when_target_missing()
    {
        var fs = new FakeFileSystem("C:\\test");
        var manager = new EmbeddedDriverManager("driver.sys", Sha256(DriverBytes), "C:\\test");

        string path = manager.Prepare(new FakeDriverResource(DriverBytes), fs);

        Assert.True(fs.FileExists(path));
        Assert.Equal(DriverBytes, fs.ReadAllBytes(path));
    }

    [Fact]
    public void Prepare_does_not_rewrite_when_existing_hash_matches()
    {
        var fs = new FakeFileSystem("C:\\test");
        string existing = fs.Combine(fs.Combine("C:\\test", "1.2.0.5"), "WinRing0x64.sys");
        fs.CreateDirectory(Path.GetDirectoryName(existing)!);
        fs.WriteAllBytes(existing, DriverBytes);
        var manager = new EmbeddedDriverManager("driver.sys", Sha256(DriverBytes), "C:\\test");

        string path = manager.Prepare(new FakeDriverResource(DriverBytes), fs);

        Assert.Equal(existing, path);
        Assert.Equal(1, fs.WriteCount(existing));
    }

    [Fact]
    public void Prepare_throws_when_existing_hash_differs()
    {
        var fs = new FakeFileSystem("C:\\test");
        string existing = fs.Combine(fs.Combine("C:\\test", "1.2.0.5"), "WinRing0x64.sys");
        fs.CreateDirectory(Path.GetDirectoryName(existing)!);
        fs.WriteAllBytes(existing, [0xAA, 0xBB]);
        var manager = new EmbeddedDriverManager("driver.sys", Sha256(DriverBytes), "C:\\test");

        Assert.Throws<InvalidOperationException>(() =>
            manager.Prepare(new FakeDriverResource(DriverBytes), fs));
    }

    [Fact]
    public void Prepare_creates_parent_directory()
    {
        var fs = new FakeFileSystem("C:\\test");
        var manager = new EmbeddedDriverManager("driver.sys", Sha256(DriverBytes), "C:\\test");

        string path = manager.Prepare(new FakeDriverResource(DriverBytes), fs);

        Assert.True(fs.DirectoryExists(Path.GetDirectoryName(path)!));
    }

    private sealed class FakeDriverResource(byte[] bytes) : IDriverResource
    {
        public byte[] ReadAllBytes(string name) => bytes;
    }

    private sealed class FakeFileSystem(string root) : IFileSystem
    {
        private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _writeCounts = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase) { root };

        public bool FileExists(string path) => _files.ContainsKey(path);

        public bool DirectoryExists(string path) => _directories.Contains(path);

        public int WriteCount(string path) => _writeCounts.GetValueOrDefault(path);

        public byte[] ReadAllBytes(string path)
        {
            return _files.TryGetValue(path, out byte[]? bytes)
                ? bytes
                : throw new FileNotFoundException(path);
        }

        public void WriteAllBytes(string path, byte[] data)
        {
            _files[path] = data;
            _writeCounts[path] = _writeCounts.GetValueOrDefault(path) + 1;
        }

        public void CreateDirectory(string path)
        {
            string current = path;

            while (!string.IsNullOrEmpty(current) && !_directories.Contains(current))
            {
                _directories.Add(current);
                current = Path.GetDirectoryName(current)!;
            }
        }

        public string Combine(string path1, string path2) => Path.Combine(path1, path2);
    }
}

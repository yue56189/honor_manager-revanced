namespace ECController.Core.Driver;

public sealed class FileSystem : IFileSystem
{
    public bool FileExists(string path) => File.Exists(path);

    public byte[] ReadAllBytes(string path) => File.ReadAllBytes(path);

    public void WriteAllBytes(string path, byte[] data) => File.WriteAllBytes(path, data);

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public string Combine(string path1, string path2) => Path.Combine(path1, path2);
}

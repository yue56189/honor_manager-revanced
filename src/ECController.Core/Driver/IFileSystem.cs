namespace ECController.Core.Driver;

public interface IFileSystem
{
    bool FileExists(string path);

    byte[] ReadAllBytes(string path);

    void WriteAllBytes(string path, byte[] data);

    void CreateDirectory(string path);

    string Combine(string path1, string path2);
}

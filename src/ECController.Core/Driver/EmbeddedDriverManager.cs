using System.Security.Cryptography;

namespace ECController.Core.Driver;

public sealed class EmbeddedDriverManager
{
    public const string ResourceName = "ECController.Core.Drivers.WinRing0x64.sys";
    public const string ExpectedSha256 = "11BD2C9F9E2397C9A16E0990E4ED2CF0679498FE0FD418A3DFDAC60B5C160EE5";
    private const string VersionFolder = "1.2.0.5";
    private const string DriverFileName = "WinRing0x64.sys";

    private readonly string _resourceName;
    private readonly string _expectedSha256;
    private readonly string _installRoot;

    public EmbeddedDriverManager(string resourceName, string expectedSha256, string? installRoot = null)
    {
        _resourceName = resourceName;
        _expectedSha256 = expectedSha256;
        _installRoot = installRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "ECController",
            "Drivers");
    }

    public string Prepare(IDriverResource resource, IFileSystem fileSystem)
    {
        byte[] bytes = resource.ReadAllBytes(_resourceName);
        string actualSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        if (!string.Equals(actualSha256, _expectedSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"驱动资源哈希校验失败：预期 {_expectedSha256}，实际 {actualSha256}。");
        }

        string directory = fileSystem.Combine(_installRoot, VersionFolder);
        fileSystem.CreateDirectory(directory);

        string path = fileSystem.Combine(directory, DriverFileName);

        if (fileSystem.FileExists(path))
        {
            byte[] existing = fileSystem.ReadAllBytes(path);
            string existingSha256 = Convert.ToHexString(SHA256.HashData(existing)).ToLowerInvariant();

            if (!string.Equals(existingSha256, _expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"已释放的驱动文件哈希不一致：{path}。");
            }

            return path;
        }

        fileSystem.WriteAllBytes(path, bytes);
        return path;
    }
}

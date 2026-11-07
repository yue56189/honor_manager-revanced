using System.Reflection;
using System.IO;
using ECController.Core.Driver;

namespace ECController.App;

public sealed class AssemblyDriverResource : IDriverResource
{
    private readonly Assembly _assembly;

    public AssemblyDriverResource()
    {
        _assembly = typeof(EmbeddedDriverManager).Assembly;
    }

    public byte[] ReadAllBytes(string name)
    {
        using Stream? stream = _assembly.GetManifestResourceStream(name);

        if (stream is null)
            throw new FileNotFoundException($"找不到嵌入资源：{name}");

        using MemoryStream buffer = new();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}

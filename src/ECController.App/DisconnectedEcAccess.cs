using ECController.Core.Services;

namespace ECController.App;

public sealed class DisconnectedEcAccess : IEcAccess
{
    public bool IsReady => false;

    public void Initialize()
    {
        throw new InvalidOperationException("EC 驱动未连接。");
    }

    public byte Read(byte address, int waitMs)
    {
        throw new InvalidOperationException("EC 驱动未连接。");
    }

    public void Write(byte address, byte value, int waitMs)
    {
        throw new InvalidOperationException("EC 驱动未连接。");
    }

    public void Dispose()
    {
    }
}

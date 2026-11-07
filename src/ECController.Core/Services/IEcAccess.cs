namespace ECController.Core.Services;

public interface IEcAccess
{
    bool IsReady { get; }

    void Initialize();

    byte Read(byte address, int waitMs);

    void Write(byte address, byte value, int waitMs);

    void Dispose();
}

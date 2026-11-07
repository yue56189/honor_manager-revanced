namespace ECController.Core.Services;

public interface IEcPort
{
    bool IsOpen { get; }

    void Initialize();

    byte ReadPort(byte port, int waitMs);

    void WritePort(byte port, byte value, int waitMs);

    void Dispose();
}

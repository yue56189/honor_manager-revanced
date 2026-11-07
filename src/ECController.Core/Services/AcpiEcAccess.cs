namespace ECController.Core.Services;

public sealed class AcpiEcAccess : IEcAccess
{
    private const byte EcStatus = 0x66;
    private const byte EcData = 0x62;
    private const byte WriteCommand = 0x81;
    private const byte ReadCommand = 0x80;
    private const int StatusRetry = 100;
    private const int PollDelayMs = 5;

    private readonly IEcPort _port;

    public AcpiEcAccess(IEcPort port)
    {
        _port = port ?? throw new ArgumentNullException(nameof(port));
    }

    public bool IsReady => _port.IsOpen;

    public void Initialize()
    {
        _port.Initialize();
    }

    public byte Read(byte address, int waitMs)
    {
        WaitIbfClear(waitMs);
        _port.WritePort(EcStatus, ReadCommand, waitMs);
        Sleep(waitMs);

        WaitIbfClear(waitMs);
        _port.WritePort(EcData, address, waitMs);
        Sleep(waitMs);

        WaitObf(waitMs);
        return _port.ReadPort(EcData, waitMs);
    }

    public void Write(byte address, byte value, int waitMs)
    {
        WaitIbfClear(waitMs);
        _port.WritePort(EcStatus, WriteCommand, waitMs);
        Sleep(waitMs);

        WaitIbfClear(waitMs);
        _port.WritePort(EcData, address, waitMs);
        Sleep(waitMs);

        WaitIbfClear(waitMs);
        _port.WritePort(EcData, value, waitMs);
        Sleep(waitMs);

        WaitIbfClear(waitMs);
    }

    public void Dispose()
    {
        _port.Dispose();
    }

    private void WaitIbfClear(int waitMs)
    {
        for (int i = 0; i < StatusRetry; i++)
        {
            byte status = _port.ReadPort(EcStatus, waitMs);

            if ((status & 0x02) == 0)
            {
                Sleep(waitMs);
                return;
            }

            Thread.Sleep(PollDelayMs);
        }

        throw new InvalidOperationException("等待 EC 输入缓冲区清空（IBF）超时。");
    }

    private void WaitObf(int waitMs)
    {
        for (int i = 0; i < StatusRetry; i++)
        {
            byte status = _port.ReadPort(EcStatus, waitMs);

            if ((status & 0x01) != 0)
                return;

            Thread.Sleep(PollDelayMs);
        }
    }

    private static void Sleep(int waitMs)
    {
        if (waitMs > 0)
            Thread.Sleep(waitMs);
    }
}

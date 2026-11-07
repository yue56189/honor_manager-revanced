using ECController.Core.Models;

namespace ECController.Core.Services;

public sealed class EcService
{
    private const int WriteSettleDelayMs = 200;
    private const int StableReadCount = 2;
    private const int StableReadAttempts = 10;
    private const int VerifyRetryDelayMs = 30;

    private readonly IEcAccess _access;
    private readonly int _waitMs;

    public EcService(IEcAccess access, int waitMs)
    {
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _waitMs = Math.Max(0, waitMs);
    }

    public ApplyResult Apply(EcMode mode)
    {
        if (mode is null)
            return new ApplyResult { Success = false, Message = "未指定要应用的模式。" };

        List<EcItemResult> items = new();

        foreach (EcItem item in mode.Items)
        {
            EcItemResult itemResult = new()
            {
                Address = item.Address,
                Target = item.Value
            };

            try
            {
                _access.Write(item.Address, item.Value, _waitMs);
            }
            catch (Exception ex)
            {
                itemResult = new EcItemResult
                {
                    Address = item.Address,
                    Target = item.Value,
                    Error = ex.Message
                };
            }

            items.Add(itemResult);
        }

        Thread.Sleep(WriteSettleDelayMs);

        int mismatch = 0;
        int failed = 0;

        for (int i = 0; i < items.Count; i++)
        {
            EcItemResult item = items[i];

            if (item.Error.Length > 0)
            {
                failed++;
                continue;
            }

            byte actual = ReadStable(item.Address, out bool hasValue);

            if (!hasValue)
            {
                items[i] = new EcItemResult
                {
                    Address = item.Address,
                    Target = item.Target,
                    Error = "读取不稳定"
                };
                failed++;
                continue;
            }

            items[i] = new EcItemResult
            {
                Address = item.Address,
                Target = item.Target,
                Actual = actual
            };

            if (actual != item.Target)
                mismatch++;
        }

        bool success = failed == 0 && mismatch == 0;

        string message = success
            ? $"已应用 {mode.Name}，{mode.Items.Count} 个地址全部校验通过。"
            : $"应用 {mode.Name} 未完全成功：{mismatch} 个地址校验不一致，{failed} 个地址读写失败或读取不稳定。";

        return new ApplyResult
        {
            Success = success,
            Items = items,
            Message = message
        };
    }

    public IReadOnlyList<EcItemResult> ReadCurrent(EcMode mode)
    {
        if (mode is null)
            return Array.Empty<EcItemResult>();

        List<EcItemResult> results = new();

        foreach (EcItem item in mode.Items)
        {
            try
            {
                byte actual = ReadStable(item.Address, out bool hasValue);

                results.Add(new EcItemResult
                {
                    Address = item.Address,
                    Target = item.Value,
                    Actual = hasValue ? actual : null,
                    Error = hasValue ? string.Empty : "读取不稳定"
                });
            }
            catch (Exception ex)
            {
                results.Add(new EcItemResult
                {
                    Address = item.Address,
                    Target = item.Value,
                    Error = ex.Message
                });
            }
        }

        return results;
    }

    private byte ReadStable(byte address, out bool hasValue)
    {
        hasValue = false;
        byte candidate = 0;
        byte lastSeen = 0;
        int consecutive = 0;

        for (int attempt = 0; attempt < StableReadAttempts; attempt++)
        {
            byte value = _access.Read(address, _waitMs);
            lastSeen = value;

            if (consecutive > 0 && value == candidate)
            {
                consecutive++;

                if (consecutive >= StableReadCount)
                {
                    hasValue = true;
                    return candidate;
                }
            }
            else
            {
                candidate = value;
                consecutive = 1;
            }

            if (attempt < StableReadAttempts - 1)
                Thread.Sleep(VerifyRetryDelayMs);
        }

        return lastSeen;
    }
}

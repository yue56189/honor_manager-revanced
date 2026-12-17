using ECController.Core.Models;

namespace ECController.Core.Services;

/// <summary>
/// 负责把模式写入 EC，并在调用方要求时回读校验。
/// </summary>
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

    /// <summary>
    /// 应用模式。<paramref name="verify"/> 为 true 时写完后回读校验；为 false 时只写不校验。
    /// </summary>
    /// <param name="mode">要应用的模式。</param>
    /// <param name="verify">是否在写入完成后回读校验（无默认值，由调用方显式决定）。</param>
    public ApplyResult Apply(EcMode mode, bool verify)
    {
        if (mode is null)
            return new ApplyResult { Success = false, Message = "未指定要应用的模式。" };

        // 空模式：没有地址可写也没有地址可读，直接返回，不做无意义的写入稳定等待。
        if (mode.Items.Count == 0)
            return new ApplyResult
            {
                Success = true,
                Message = $"模式 {mode.Name} 未包含任何地址，已跳过写入与校验。"
            };

        List<EcItemResult> items = WriteAll(mode);

        return verify ? VerifyAll(mode, items) : BuildUnverifiedResult(mode, items);
    }

    /// <summary>
    /// 读取模式中每个地址的当前值（稳定读取，不做任何写入）。
    /// </summary>
    public IReadOnlyList<EcItemResult> ReadCurrent(EcMode mode)
    {
        if (mode is null)
            return Array.Empty<EcItemResult>();

        List<EcItemResult> results = new(mode.Items.Count);

        foreach (EcItem item in mode.Items)
        {
            try
            {
                bool hasValue = TryReadStable(item.Address, out byte actual);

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

    /// <summary>
    /// 顺序写入全部地址；单个地址写失败只记录错误，不中断后续写入。
    /// </summary>
    private List<EcItemResult> WriteAll(EcMode mode)
    {
        List<EcItemResult> items = new(mode.Items.Count);

        foreach (EcItem item in mode.Items)
            items.Add(WriteItem(item));

        return items;
    }

    /// <summary>
    /// 写入单个地址；成功返回只含 Address/Target 的结果，失败则在 Error 中记录原因。
    /// </summary>
    private EcItemResult WriteItem(EcItem item)
    {
        try
        {
            _access.Write(item.Address, item.Value, _waitMs);

            return new EcItemResult
            {
                Address = item.Address,
                Target = item.Value
            };
        }
        catch (Exception ex)
        {
            return new EcItemResult
            {
                Address = item.Address,
                Target = item.Value,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// 未校验路径：只统计写入失败数，完全不做回读。
    /// </summary>
    private static ApplyResult BuildUnverifiedResult(EcMode mode, List<EcItemResult> items)
    {
        int failed = items.Count(item => item.Failed);
        bool success = failed == 0;

        string message = success
            ? $"已应用 {mode.Name}，{mode.Items.Count} 个地址已写入（未校验）。"
            : $"应用 {mode.Name} 未完全成功：{failed} 个地址写入失败（未校验）。";

        return new ApplyResult
        {
            Success = success,
            Items = items,
            Message = message
        };
    }

    /// <summary>
    /// 校验路径：等待写入生效后，仅对写入成功的地址做稳定回读。
    /// </summary>
    private ApplyResult VerifyAll(EcMode mode, List<EcItemResult> items)
    {
        Thread.Sleep(WriteSettleDelayMs);

        int mismatch = 0;
        int failed = 0;

        for (int i = 0; i < items.Count; i++)
        {
            EcItemResult item = items[i];

            // 写失败的地址不回读，直接计为失败项。
            if (item.Failed)
            {
                failed++;
                continue;
            }

            EcItemResult verified = VerifyItem(item);
            items[i] = verified;

            if (verified.Failed)
                failed++;
            else if (verified.Actual != verified.Target)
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

    /// <summary>
    /// 回读单个已写入的地址；读数不稳定时不计 Actual，只记录错误。
    /// </summary>
    private EcItemResult VerifyItem(EcItemResult written)
    {
        if (!TryReadStable(written.Address, out byte actual))
        {
            return new EcItemResult
            {
                Address = written.Address,
                Target = written.Target,
                Error = "读取不稳定"
            };
        }

        return new EcItemResult
        {
            Address = written.Address,
            Target = written.Target,
            Actual = actual
        };
    }

    /// <summary>
    /// 稳定读取：必须连续 <see cref="StableReadCount"/> 次读到同一个值才认可。
    /// 仅在读数发生变化、需要重读时才退避等待，前两次一致时不产生任何额外延迟。
    /// </summary>
    /// <returns>读数稳定返回 true，并通过 <paramref name="value"/> 输出该值。</returns>
    private bool TryReadStable(byte address, out byte value)
    {
        value = 0;

        byte candidate = _access.Read(address, _waitMs);
        int consecutive = 1;

        for (int attempt = 1; attempt < StableReadAttempts; attempt++)
        {
            byte current = _access.Read(address, _waitMs);

            if (current == candidate)
            {
                consecutive++;

                if (consecutive >= StableReadCount)
                {
                    value = candidate;
                    return true;
                }
            }
            else
            {
                candidate = current;
                consecutive = 1;

                // 读数跳变，需要重试：仅在还有下一次尝试时等待，避免无谓的延迟。
                if (attempt < StableReadAttempts - 1)
                    Thread.Sleep(VerifyRetryDelayMs);
            }
        }

        value = candidate;
        return false;
    }
}

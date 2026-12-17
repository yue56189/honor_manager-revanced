namespace ECController.Core.Services;

public sealed class EcItemResult
{
    public byte Address { get; init; }

    public byte Target { get; init; }

    public byte? Actual { get; init; }

    public bool HasActual => Actual.HasValue;

    /// <summary>「实际值」列的显示文本：无读数（未校验 / 读写失败）时显示占位符，而不是半截的 0x。</summary>
    public string ActualText => Actual.HasValue ? $"0x{Actual.Value:X2}" : "—";

    public bool Matches => HasActual && Actual == Target;

    public string Error { get; init; } = string.Empty;

    /// <summary>该地址读写是否出错（写入失败、回读失败或读取不稳定）。</summary>
    public bool Failed => Error.Length > 0;
}

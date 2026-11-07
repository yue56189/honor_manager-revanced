using System.Globalization;
using System.Text;
using ECController.Core.Models;

namespace ECController.Core.Config;

public static class AddressParser
{
    public static ParseResult Parse(string text)
    {
        ParseResult result = new();

        if (string.IsNullOrEmpty(text))
            return result;

        EcGroup? currentGroup = null;
        EcMode? currentMode = null;
        string[] lines = text.Split(['\r', '\n'], StringSplitOptions.None);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();

            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("//"))
                continue;

            if (line.StartsWith('[') && line.EndsWith(']') && line.Length > 2)
            {
                string name = line[1..^1].Trim();

                if (name.Length == 0)
                {
                    result.Warnings.Add($"第 {i + 1} 行：功能组名为空，已跳过。");
                    continue;
                }

                currentGroup = new EcGroup { Name = name };
                result.Groups.Add(currentGroup);
                currentMode = null;
                continue;
            }

            if (line.Contains('='))
            {
                if (currentMode is null)
                {
                    result.Warnings.Add($"第 {i + 1} 行：'{line}' 出现在任何模式之前，已忽略。");
                    continue;
                }

                if (TryParseItem(line, out EcItem? item, out string? itemError))
                {
                    currentMode.Items.Add(item);
                }
                else
                {
                    result.Warnings.Add($"第 {i + 1} 行：'{line}' 格式错误（{itemError}），已忽略。");
                }

                continue;
            }

            if (currentGroup is null)
            {
                result.Warnings.Add($"第 {i + 1} 行：'{line}' 出现在任何 [功能组] 之前，已忽略。");
                continue;
            }

            currentMode = new EcMode { Name = line };
            currentGroup.Modes.Add(currentMode);
        }

        return result;
    }

    public static ParseResult ParseFile(string path)
    {
        ParseResult result = new();

        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            result.FileFound = false;
            return result;
        }

        try
        {
            result = Parse(File.ReadAllText(path, Encoding.UTF8));
            result.FileFound = true;
        }
        catch (Exception ex)
        {
            result.Warnings.Add("读取配置文件失败：" + ex.Message);
            result.FileFound = false;
        }

        return result;
    }

    private static bool TryParseItem(string line, out EcItem item, out string error)
    {
        item = new EcItem();
        error = string.Empty;

        int eq = line.IndexOf('=');

        if (eq <= 0)
        {
            error = "地址为空";
            return false;
        }

        string left = line[..eq].Trim();
        string right = line[(eq + 1)..].Trim();

        if (!TryParseHexByte(left, out byte address))
        {
            error = $"地址 '{left}' 不是合法的两位十六进制";
            return false;
        }

        if (!TryParseHexByte(right, out byte value))
        {
            error = $"数据 '{right}' 不是合法的两位十六进制";
            return false;
        }

        item = new EcItem { Address = address, Value = value };
        return true;
    }

    private static bool TryParseHexByte(string text, out byte value)
    {
        value = 0;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        string hex = text.Trim();

        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            hex = hex[2..];

        return hex.Length is > 0 and <= 2
            && byte.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }
}

using ECController.Core.Config;
using ECController.Core.Models;

namespace ECController.Core.Tests;

public class AddressParserTests
{
    [Fact]
    public void Parse_reads_groups_modes_and_items()
    {
        const string text = """
            # comment
            [性能模式]
            智能模式
            78=00
            79=A0
            [电池管理]
            100%
            E4=5F
            E5=64
            """;

        ParseResult result = AddressParser.Parse(text);

        Assert.Equal(2, result.Groups.Count);
        Assert.Equal("性能模式", result.Groups[0].Name);
        Assert.Equal("智能模式", result.Groups[0].Modes[0].Name);
        Assert.Equal(0x78, result.Groups[0].Modes[0].Items[0].Address);
        Assert.Equal(0x00, result.Groups[0].Modes[0].Items[0].Value);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Parse_reports_invalid_hex_instead_of_crashing()
    {
        ParseResult result = AddressParser.Parse("[性能模式]\n智能模式\nGG=00\n");

        Assert.NotEmpty(result.Warnings);
        Assert.Empty(result.Groups[0].Modes[0].Items);
    }
}

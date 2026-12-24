using System.Text.RegularExpressions;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// prototype 底下的程式會開視窗，測試不跑它們；這裡只讀原始碼，釘住「入口收得下自己說要收的參數」這種
/// 不開視窗也看得出來的約定。
/// </summary>
public class PrototypeContractTests
{
    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([ActionContractTests.RepoRoot(), .. parts])).Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>
    /// `uiaoracle export-screen` 有四個選項（`--focus`、`--colours`、`--text`、`--lookups`，各最多一次），
    /// 由 <c>ExportScreens</c> 自己驗。⚠ 0.6.0 的 Program.cs 在分派前寫死 <c>args.Length is &gt;= 4 and &lt;= 6</c>：
    /// 三個位置參數之後只收得下兩個選項，第三個就掉到 usage、exit 2 —— 四個選項永遠湊不齊。
    /// 這裡把分派那一行的上限（有的話）跟選項數對起來，usage 也要列出每一個選項。
    /// </summary>
    [Fact]
    public void Export_screen_takes_every_option_it_documents()
    {
        var export = Read("prototype", "UiaOracle", "ScreenExport.cs");
        var program = Read("prototype", "UiaOracle", "Program.cs");
        var allowed = Regex.Match(export, @"extra\.Any\(a => a is not \((?<list>[^)]+)\)\)");
        Assert.True(allowed.Success, "ScreenExport.cs 驗選項的那一行換了寫法，這條測試要跟著改");
        var options = Regex.Matches(allowed.Groups["list"].Value, "\"(--[a-z]+)\"").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(["--focus", "--colours", "--text", "--lookups"], options);

        var guard = Regex.Match(program, "case \"export-screen\" when (?<cond>[^:]+):");
        Assert.True(guard.Success);
        if (Regex.Match(guard.Groups["cond"].Value, @"<=\s*(?<max>\d+)") is { Success: true } max)
            Assert.True(int.Parse(max.Groups["max"].Value, System.Globalization.CultureInfo.InvariantCulture) >= 4 + options.Length,
                $"export-screen 的分派只收 {max.Groups["max"].Value} 個參數，收不下模式 ＋ 三個位置參數 ＋ {options.Length} 個選項");

        var usage = Regex.Match(program, "\"usage: uiaoracle export-screen [^\"]+\"").Value;
        Assert.All(options, o => Assert.Contains($"[{o}]", usage, StringComparison.Ordinal));
    }
}

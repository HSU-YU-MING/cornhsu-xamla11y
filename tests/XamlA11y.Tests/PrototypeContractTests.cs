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

/// <summary>公開的文件不帶維護者本機的東西。</summary>
public class PublicDocsTests
{
    /// <summary>
    /// repo 根目錄與 docs/ 底下的 Markdown 不能有磁碟機路徑（<c>D:\…</c>）—— 那是某一台機器上的位置，別人打不開，
    /// 而且洩漏維護者的資料夾結構。⚠ 0.6.0 的 RELEASING.md 寫著維護者的本機路徑與兩個私人 skill 的名字。
    /// </summary>
    [Fact]
    public void No_public_document_names_a_local_drive_path()
    {
        var root = ActionContractTests.RepoRoot();
        var files = Directory.GetFiles(root, "*.md").Concat(Directory.GetFiles(Path.Combine(root, "docs"), "*.md"));
        Assert.All(files, f => Assert.DoesNotMatch(@"(?<![A-Za-z])[A-Za-z]:\\[^\s`]", File.ReadAllText(f)));
        var releasing = File.ReadAllText(Path.Combine(root, "RELEASING.md"));
        Assert.DoesNotContain("portfolio-release-update", releasing, StringComparison.Ordinal);
        Assert.DoesNotContain("nuget-packages", releasing, StringComparison.Ordinal);
    }
}

/// <summary>這台機器建不了符號連結（Windows 沒開開發人員模式、不是系統管理員）就略過並寫明原因，不讓測試默默 return 算通過。</summary>
internal sealed class SymlinkFactAttribute : FactAttribute
{
    private static readonly string? Why = Probe();

    public SymlinkFactAttribute()
    {
        if (Why is not null) Skip = "cannot create a symbolic link on this machine (" + Why + "); not checked here";
    }

    private static string? Probe()
    {
        var dir = Directory.CreateTempSubdirectory("xamla11y-link-probe-");
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, "a"), "");
            File.CreateSymbolicLink(Path.Combine(dir.FullName, "b"), Path.Combine(dir.FullName, "a"));
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message.ReplaceLineEndings(" "); }
        finally { try { dir.Delete(true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}

using System.Globalization;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;

namespace XamlA11y.Cli;

internal sealed class Options
{
    public string? Root, Json, Sarif, Md, Html, Baseline, WriteBaseline, Config, Standard, Level, Language, Title;

    /// <summary>
    /// 第二個入口的三個輸入。⚠ 它們只有 <c>recording</c>／<c>--screen</c> 收
    /// （<c>RecordingCommand.Supported</c> 的白名單把別的指令擋掉），所以
    /// <c>audit --screen x</c> 照舊是用法錯誤，不是默默忽略。
    /// </summary>
    public string? ExpectFingerprint, Expectations;

    /// <summary><c>--screen</c> 可以給好幾次（同一個情境的不同組合，例如每個主題一份），各自判、合起來回最糟的退出碼。</summary>
    public readonly List<string> Screens = [];
    public Severity FailOn = Severity.Fail;
    public double MinCoverage = 60;

    /// <summary><see cref="MinCoverage"/> 是設定檔的 <c>minCoverage</c> 給的（<c>Setup.Load</c> 設）：exit 3 的那句話不能說是 <c>--min-coverage</c>。</summary>
    public bool MinCoverageFromConfig;
    public bool MsBuild, PruneBaseline, Write, Guess;
    public readonly List<string> Exclude = [];

    /// <summary>只看這些檔案或資料夾（相對於現在的位置）。空的是全部。</summary>
    public readonly List<string> Only = [];
    public readonly HashSet<string> Given = new(StringComparer.Ordinal);

    /// <summary>
    /// 第二個入口的三個旗標被用在別的指令上時，回那一句話；沒有就回 null。
    ///
    /// ⚠ 一處定義、三處呼叫，因為 <c>audit</c> 沒有旗標白名單（<c>walk</c> 與 <c>fix</c> 有），
    /// 而 <c>fix</c> 的通用訊息說「belongs to 'xamla11y audit'」—— 對這三個是錯的指路，
    /// <c>audit</c> 也不收它們。各寫一句的話，下一個人改了其中一句，另外兩句就開始說謊。
    /// </summary>
    public static string? RecordingFlag(Options o) =>
        o.Given.FirstOrDefault(g => g is "--screen" or "--expect-fingerprint" or "--expectations") is { } f
            ? f + " reads recorded screen data: run 'xamla11y --screen <file> --expect-fingerprint <file> --expectations <file>'"
            : null;

    /// <summary>這個旗標後面接一個值。<see cref="Parse"/> 與 <see cref="AsksForHelp"/> 共用，免得兩邊對「誰是值」意見不同。</summary>
    private static bool TakesValue(string a) =>
        a is "--json" or "--sarif" or "--md" or "--html" or "--standard" or "--level" or "--lang" or "--baseline" or "--write-baseline" or "--config" or "--fail-on" or "--min-coverage" or "--exclude" or "--only" or "--title"
            or "--screen" or "--expect-fingerprint" or "--expectations";

    /// <summary>
    /// 有沒有人要看說明：<c>-h</c>／<c>--help</c> **站在旗標的位置**才算 —— 在 <c>--</c> 之前，而且不是某個要值的旗標的值。
    ///
    /// ⚠ 以前是 <c>args.Contains("--help")</c>：<c>audit . --exclude -h</c>、<c>audit -- --help</c>（一個叫 --help 的資料夾）
    ///   都印說明、exit 0、**什麼都沒稽核** —— 一個假綠燈。另外三支也是在剖析迴圈裡認這兩個字，所以只有旗標位置算。
    /// ⚠ 要值的旗標後面不管接什麼都跳過（連 <c>--title --help</c> 也是）：那一個交給 <see cref="Parse"/> 說「needs a value」（exit 2），
    ///   往安全的方向錯，不往 exit 0 錯。
    /// </summary>
    public static bool AsksForHelp(IEnumerable<string> args)
    {
        var value = false;
        foreach (var a in args)
        {
            if (value) { value = false; continue; }
            if (a == "--") return false;
            if (a is "-h" or "--help") return true;
            value = TakesValue(a);
        }
        return false;
    }

    public static (Options Options, string? Error) Parse(string[] args)
    {
        var o = new Options();
        var paths = false;      // 「--」之後的都是路徑：叫 --version 的資料夾也不會被當成旗標
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (!paths && a == "--") { paths = true; continue; }
            if (paths || !a.StartsWith('-'))
            {
                if (a.Length == 0) return (o, "the root directory is an empty string");
                if (o.Root is not null) return (o, $"unexpected extra argument: {a}");
                o.Root = a;
                continue;
            }

            if (!o.Given.Add(a) && a is not ("--exclude" or "--only" or "--screen")) return (o, $"{a} was given twice");
            string? value = null;
            if (TakesValue(a))
            {
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal) || args[i + 1].Length == 0) return (o, $"{a} needs a value");
                value = args[++i];
            }

            switch (a)
            {
                case "--json": o.Json = value; break;
                case "--sarif": o.Sarif = value; break;
                case "--md": o.Md = value; break;
                case "--html": o.Html = value; break;
                case "--standard":
                    if (Core.Analysis.Standard.ById(value!) is null) return (o, "--standard takes one of: " + A11yConfig.StandardIds);
                    o.Standard = value;
                    break;
                case "--level":
                    if (value is not ("A" or "AA")) return (o, "--level takes 'A' or 'AA'");
                    o.Level = value;
                    break;
                case "--lang":
                    if (Lang.ById(value!) is null) return (o, "--lang takes one of: " + Lang.Ids);
                    o.Language = value;
                    break;
                case "--baseline": o.Baseline = value; break;
                case "--write-baseline": o.WriteBaseline = value; break;
                case "--config": o.Config = value; break;
                case "--exclude": o.Exclude.Add(value!); break;
                case "--only": o.Only.Add(value!); break;
                case "--title": o.Title = value; break;
                case "--screen": o.Screens.Add(value!); break;
                case "--expect-fingerprint": o.ExpectFingerprint = value; break;
                case "--expectations": o.Expectations = value; break;
                case "--prune-baseline": o.PruneBaseline = true; break;
                case "--write": o.Write = true; break;
                case "--guess": o.Guess = true; break;
                case "--msbuild": o.MsBuild = true; break;
                case "--fail-on":
                    if (value is not ("fail" or "warn")) return (o, "--fail-on takes 'fail' or 'warn'");
                    o.FailOn = value == "warn" ? Severity.Warn : Severity.Fail;
                    break;
                case "--min-coverage":
                    if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var mc) || !double.IsFinite(mc) || mc < 0 || mc > 100)
                        return (o, "--min-coverage takes a number between 0 and 100");
                    o.MinCoverage = mc;
                    break;
                default: return (o, $"unknown argument: {a}");
            }
        }
        return (o, null);
    }
}

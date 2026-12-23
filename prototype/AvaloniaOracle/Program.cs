// AvaloniaOracle（XamlA11y）—— 用法：dotnet run -c Release
// Fluent 主題、headless 平台。印出每個案例的 AutomationControlType、GetName()、能不能用鍵盤到、算不算控制項元素。
using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

internal sealed class OracleApp : Application
{
    /// <summary>
    /// 第七輪（2026-12-23）：AVALONIA_ORACLE_THEME=simple|semi 換主題重量同一批探針，不給就是 FluentTheme（前六輪的真值）。
    /// 凍結表第一行（註解）寫的就是這個名字。⚠ 比對時註解行不比，所以 Main 另外查那一行：拿 Simple 去比 Fluent 的表 exit 2，
    /// 不然兩份幾乎一樣的表會「乾淨地通過」。
    /// </summary>
    /// 第九輪：「主題+附屬+附屬」（semi+ursa、semi+aedit+dialoghost、fluent+suki）。凍結表的第一行只寫第一個（主題），
    /// 所以疊了附屬主題的拿那個主題的表 recheck：exit 0 就是「疊上去，量過的探針一列都沒變」。
    private static readonly string[] Spec = (Environment.GetEnvironmentVariable("AVALONIA_ORACLE_THEME") ?? "fluent").Trim().ToLowerInvariant().Split('+');

    public static string ThemeName { get; } = Spec[0] switch
    {
        "simple" => "SimpleTheme",
        "semi" => "SemiTheme",
        "fluentavalonia" => "FluentAvaloniaTheme",
        "suki" => "SukiTheme",
        "fluent" or "" => "FluentTheme",
        var other => throw new ArgumentException("AVALONIA_ORACLE_THEME: " + other),
    };

    public static IReadOnlyList<string> Companions { get; } = Spec.Skip(1).Select(c => c switch
    {
        "ursa" => "UrsaSemiTheme",
        "aedit" => "AvaloniaEditSemiTheme",
        "dialoghost" => "DialogHostStyles",
        "suki" => "SukiTheme",
        var other => throw new ArgumentException("AVALONIA_ORACLE_THEME companion: " + other),
    }).ToArray();

    internal static Avalonia.Styling.IStyle Create(string name) => name switch
    {
        "SimpleTheme" => new Avalonia.Themes.Simple.SimpleTheme(),
        "SemiTheme" => new Semi.Avalonia.SemiTheme(),
        "FluentAvaloniaTheme" => new FluentAvalonia.Styling.FluentAvaloniaTheme(),
        "SukiTheme" => new SukiUI.SukiTheme(),
        "UrsaSemiTheme" => new Ursa.Themes.Semi.UrsaSemiTheme(),
        "AvaloniaEditSemiTheme" => new Semi.Avalonia.AvaloniaEdit.AvaloniaEditSemiTheme(),
        "DialogHostStyles" => new DialogHostAvalonia.DialogHostStyles(),
        _ => new FluentTheme(),
    };

    public override void Initialize()
    {
        Styles.Add(Create(ThemeName));
        foreach (var c in Companions)
        {
            Styles.Add(Create(c));
        }
    }
}

internal static class Entry
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<OracleApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

internal static class Program
{
    // 不帶參數：第一輪（A11y.cs，程式碼建的控制項）。
    // --names [<facts>]：第二輪的 XAML 探針，印出來；給了凍結表就比對（--update 改成重寫那份表）。
    // --sizes [<facts>]：第三輪，明寫的大小排出來是多大（target-size），同一套比對。
    // --keys [<facts>]：第五輪，Tab 停在哪、停到了在不在樹上、Enter／空白鍵會不會觸發滑鼠的處理器（鍵盤三組），同一套比對。
    // --focus [<facts>]：第六輪，用鍵盤把焦點移進來，那一格的像素有沒有變（focus-not-visible），同一套比對。
    // --texts [<facts>]：第四輪，畫面上畫出哪段字、按 Tab 停在哪裡（name-differs、same-name），同一套比對。
    private static int Main(string[] args)
    {
        // 凍結表是哪一套主題量的：第一行註解寫著，對不上就不比（--update 例外，那是要重寫它）
        var factsArg = args.Skip(1).FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
        if (factsArg is not null && !args.Contains("--update") && File.Exists(factsArg)
            && File.ReadLines(factsArg).FirstOrDefault() is { } header && !header.Contains($", {OracleApp.ThemeName},", StringComparison.Ordinal))
        {
            Console.Error.WriteLine($"{factsArg} was not measured with {OracleApp.ThemeName}: {header}");
            return 2;
        }
        using var session = HeadlessUnitTestSession.StartNew(typeof(Entry));
        if (args.Length > 0 && args[0] == "--names")
        {
            var update = args.Contains("--update");
            var facts = args.Skip(1).FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
            return session.Dispatch(() => Probes.Run(!update, facts), CancellationToken.None).GetAwaiter().GetResult();
        }
        if (args.Length > 0 && args[0] == "--texts")
        {
            var update = args.Contains("--update");
            var facts = args.Skip(1).FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
            return session.Dispatch(() => Texts.Run(!update, facts), CancellationToken.None).GetAwaiter().GetResult();
        }
        if (args.Length > 0 && args[0] == "--keys")
        {
            var update = args.Contains("--update");
            var facts = args.Skip(1).FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
            return session.Dispatch(() => Keys.Run(!update, facts), CancellationToken.None).GetAwaiter().GetResult();
        }
        if (args.Length > 0 && args[0] == "--focus")
        {
            var update = args.Contains("--update");
            var facts = args.Skip(1).FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
            return session.Dispatch(() => Focus.Run(!update, facts), CancellationToken.None).GetAwaiter().GetResult();
        }
        if (args.Length > 0 && args[0] == "--sizes")
        {
            var update = args.Contains("--update");
            var facts = args.Skip(1).FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
            return session.Dispatch(() => Sizes.Run(!update, facts), CancellationToken.None).GetAwaiter().GetResult();
        }
        if (args.Length > 0 && args[0] == "--grid-hits")
            return session.Dispatch(GridHits.Run, CancellationToken.None).GetAwaiter().GetResult();
        if (args.Length > 0 && args[0] == "--styles")
        {
            return session.Dispatch(StyleDump.Run, CancellationToken.None).GetAwaiter().GetResult();
        }
        return session.Dispatch(A11y.Run, CancellationToken.None).GetAwaiter().GetResult();
    }
}

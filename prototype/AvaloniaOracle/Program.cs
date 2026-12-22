// AvaloniaOracle（XamlA11y）—— 用法：dotnet run -c Release
// Fluent 主題、headless 平台。印出每個案例的 AutomationControlType、GetName()、能不能用鍵盤到、算不算控制項元素。
using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

internal sealed class OracleApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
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
        return session.Dispatch(A11y.Run, CancellationToken.None).GetAwaiter().GetResult();
    }
}

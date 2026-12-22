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
    private static int Main()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(Entry));
        return session.Dispatch(A11y.Run, CancellationToken.None).GetAwaiter().GetResult();
    }
}

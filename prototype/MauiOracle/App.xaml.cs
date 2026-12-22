using Microsoft.Maui.Hosting;
using Microsoft.Maui.LifecycleEvents;
using Windows.Graphics;

namespace MauiOracle;

/// <summary>
/// 跟真的 MAUI App 一樣的啟動方式（<see cref="MauiWinUIApplication"/>）：一個 MAUI 的 Window，裡面是 NavigationPage，
/// 頁面是 <see cref="BarProbes"/>（標題列的探針），內容是 <see cref="Probes"/>。
/// ⚠ 第一版用嵌入 API（ToPlatformEmbedded）把 Probes 放進一個 WinUI 視窗；那樣 ToolbarItem 與 MenuBarItem
///   根本畫不出來（2026-12-22 實測：標題列那一頁的 Label 讀得到，工具列與選單列一個節點都沒有）。
///   改成這個方式之後，原本的 181 列一列都沒變 —— 也就是嵌入模式量到的就是真 App 的答案。
/// ⚠ 例外寫進 %TEMP%\mauioracle-error.txt：啟動時丟的例外只會讓視窗不出現，腳本看不出原因。
/// </summary>
public partial class App : MauiWinUIApplication
{
    public static string ErrorPath { get; } = Path.Combine(Path.GetTempPath(), "mauioracle-error.txt");

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => File.WriteAllText(ErrorPath, e.Exception.ToString());
    }

    protected override MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<OracleApp>();
        // 視窗開在螢幕外：不擋使用者的畫面。UIA 的名稱照樣讀得到；⚠ 但 BoundingRectangle 讀不到（WinUiOracle 坑 125），這支不量尺寸。
        builder.ConfigureLifecycleEvents(events => events.AddWindows(w => w.OnWindowCreated(window =>
            window.AppWindow.MoveAndResize(new RectInt32(-3000, -3000, 1000, 3200)))));
        return builder.Build();
    }
}

/// <summary>
/// MAUI 那一邊的 Application：一個視窗、一個 NavigationPage。
/// 環境變數 <c>MAUIORACLE_SHELL=1</c> 時改放進 Shell —— 只用來對照「Shell 底下的工具列項目是不是同一個答案」，
/// read-names.ps1 不用它（凍結檔是 NavigationPage 的）。
/// </summary>
public class OracleApp : Microsoft.Maui.Controls.Application
{
    protected override Microsoft.Maui.Controls.Window CreateWindow(Microsoft.Maui.IActivationState? activationState)
    {
        // MAUIORACLE_MEASURE=1：名稱以外那七組的量測頁（measure.ps1），不放 NavigationPage —— 量的是頁面裡的控制項
        if (Environment.GetEnvironmentVariable("MAUIORACLE_MEASURE") == "1") return new(new Measure()) { Title = "mauioracle-measure" };
        // MAUIORACLE_SHELLMENU=<locked/flyout/disabled/template/template-desc>：Shell 側邊選單裡的 MenuItem（shell-menu.ps1）
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MAUIORACLE_SHELLMENU"))) return new(new ShellProbes()) { Title = "mauioracle-shell" };
        Microsoft.Maui.Controls.Page root = Environment.GetEnvironmentVariable("MAUIORACLE_SHELL") == "1"
            ? new Microsoft.Maui.Controls.Shell { Items = { new Microsoft.Maui.Controls.ShellContent { Content = new BarProbes() } } }
            : new Microsoft.Maui.Controls.NavigationPage(new BarProbes());
        return new(root) { Title = "mauioracle" };
    }
}

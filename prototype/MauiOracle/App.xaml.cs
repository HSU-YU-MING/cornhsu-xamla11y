using Microsoft.Maui.Controls.Embedding;
using Microsoft.Maui.Embedding;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;
using Windows.Graphics;

namespace MauiOracle;

/// <summary>
/// 一個 WinUI 3 視窗，內容是 MAUI 的 <see cref="Probes"/> 轉成的 WinUI 元素。
/// ⚠ 例外寫進 %TEMP%\mauioracle-error.txt 再結束：OnLaunched 裡丟出去的例外只會讓視窗不出現，
///   腳本那邊看到的是「20 秒內沒有視窗」，看不出原因（WinUiOracle 坑 199 同一類）。
/// </summary>
public partial class App : Microsoft.UI.Xaml.Application
{
    public static string ErrorPath { get; } = Path.Combine(Path.GetTempPath(), "mauioracle-error.txt");
    private Microsoft.UI.Xaml.Window? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        try
        {
            var builder = MauiApp.CreateBuilder();
            builder.UseMauiEmbeddedApp<Microsoft.Maui.Controls.Application>();
            var mauiApp = builder.Build();
            _window = new Microsoft.UI.Xaml.Window { Title = "mauioracle" };
            var context = mauiApp.CreateEmbeddedWindowContext(_window);
            _window.Content = new Probes().ToPlatformEmbedded(context);
            // 視窗開在螢幕外：不擋使用者的畫面。UIA 的名稱照樣讀得到（WinUiOracle 也是這樣），
            // ⚠ 但 BoundingRectangle 讀不到（WinUiOracle 坑 125），這支不量尺寸。
            _window.AppWindow.MoveAndResize(new RectInt32(-3000, -3000, 900, 3200));
            _window.Activate();
        }
        catch (Exception ex)
        {
            File.WriteAllText(ErrorPath, ex.ToString());
            Exit();
        }
    }
}

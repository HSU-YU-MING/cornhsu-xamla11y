using Microsoft.Maui.Controls;

namespace MauiOracle;

/// <summary>
/// 探針頁。內容全在 Probes.xaml；這裡只做一件量測需要的事：載入之後把「關著就不實體化」的東西打開
/// （SwipeView 的項目、右鍵選單），然後寫 %TEMP%\mauioracle-ready.txt。
/// ⚠ 腳本等那個檔案才開始讀：沒有它的話，「還沒打開」跟「打開了也不在樹上」長得一模一樣（坑 98 的形狀）。
/// </summary>
public partial class Probes : ContentView
{
    public static string ReadyPath { get; } = Path.Combine(Path.GetTempPath(), "mauioracle-ready.txt");

    public Probes()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            await Task.Delay(1500);
            try
            {
                var all = this.GetVisualTreeDescendants().OfType<Element>().ToList();
                foreach (var sw in all.OfType<SwipeView>())
                {
                    if (sw.AutomationId == "P_SwOpenLeft") sw.Open(OpenSwipeItem.LeftItems, false);
                    if (sw.AutomationId == "P_SwOpenRight") sw.Open(OpenSwipeItem.RightItems, false);
                }
                await Task.Delay(500);
                var host = all.OfType<Button>().Single(b => b.AutomationId == "P_CtxHost");
                if (host.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement fe || fe.ContextFlyout is null)
                    throw new InvalidOperationException("P_CtxHost has no platform ContextFlyout");
                fe.ContextFlyout.ShowAt(fe);
                await Task.Delay(1000);
                File.WriteAllText(ReadyPath, "opened");
            }
            catch (Exception ex)
            {
                File.WriteAllText(App.ErrorPath, ex.ToString());
            }
        };
    }
}

/// <summary>專案自己的 ContentView 子類別（語料上 ItemTemplate 的最外層有這種：`local:PersonView`、`controls:ProjectCardView`）。</summary>
public class Card : ContentView
{
    public Card()
    {
        var label = new Label();
        label.SetBinding(Label.TextProperty, new Binding("."));
        Content = label;
    }
}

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
                await OpenCellMenuWhenAskedAsync();
            }
            catch (Exception ex)
            {
                File.WriteAllText(App.ErrorPath, ex.ToString());
            }
        };
    }

    public static string CellGoPath { get; } = Path.Combine(Path.GetTempPath(), "mauioracle-cell-go.txt");
    public static string CellReadyPath { get; } = Path.Combine(Path.GetTempPath(), "mauioracle-cell-ready.txt");

    /// <summary>
    /// 格子的 ContextActions 只有右鍵才打開，而它一打開，上面那個右鍵選單就關了 —— 所以等腳本把別的都讀完
    /// （寫 <see cref="CellGoPath"/>）才打開 C_CtxCells 第一格的，寫 <see cref="CellReadyPath"/>（內容是從哪個平台元素打開的）。
    /// </summary>
    private async Task OpenCellMenuWhenAskedAsync()
    {
        for (var i = 0; i < 600 && !File.Exists(CellGoPath); i++) await Task.Delay(200);
        if (!File.Exists(CellGoPath)) return;
        var list = this.GetVisualTreeDescendants().OfType<ListView>().Single(l => l.AutomationId == "C_CtxCells");
        if (list.Handler?.PlatformView is not Microsoft.UI.Xaml.DependencyObject root)
            throw new InvalidOperationException("C_CtxCells has no platform view");
        var stack = new Stack<Microsoft.UI.Xaml.DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            // ⚠ 只認 MenuFlyout：WinUI 的 TextBlock 自己就帶一個複製用的 ContextFlyout（第一版打開的是那個）。
            if (node is Microsoft.UI.Xaml.FrameworkElement fe)
            {
                // MAUI 的 CellControl 平常不掛選單，右鍵（RightTapped）時才由 OpenContextMenu(Point) 現做一個 MenuFlyout 打開。
                // 這裡呼叫的就是右鍵走的那一個方法（反射，它不是 public），所以打開的是使用者右鍵會看到的那一份。
                if (fe.GetType().Name == "CellControl")
                {
                    var open = fe.GetType().GetMethod("OpenContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                        ?? throw new InvalidOperationException("CellControl has no OpenContextMenu");
                    open.Invoke(fe, [new Windows.Foundation.Point(10, 10)]);
                    await Task.Delay(1000);
                    File.WriteAllText(CellReadyPath, "OpenContextMenu on " + fe.GetType().FullName);
                    return;
                }
                if (fe.ContextFlyout is Microsoft.UI.Xaml.Controls.MenuFlyout flyout)
                {
                    flyout.ShowAt(fe);
                    await Task.Delay(1000);
                    File.WriteAllText(CellReadyPath, "ContextFlyout on " + fe.GetType().FullName);
                    return;
                }
                if (Microsoft.UI.Xaml.Controls.Primitives.FlyoutBase.GetAttachedFlyout(fe) is Microsoft.UI.Xaml.Controls.MenuFlyout)
                {
                    Microsoft.UI.Xaml.Controls.Primitives.FlyoutBase.ShowAttachedFlyout(fe);
                    await Task.Delay(1000);
                    File.WriteAllText(CellReadyPath, "attached flyout on " + fe.GetType().FullName);
                    return;
                }
            }
            var n = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
            for (var c = n - 1; c >= 0; c--) stack.Push(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, c));
        }
        File.WriteAllText(CellReadyPath, "none");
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

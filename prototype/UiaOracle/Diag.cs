using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UiaOracle;

internal static class Diag
{
    /// <summary>真的跑起來的 App：Axe-Windows 掃它的視窗，一行一筆。</summary>
    public static void AxePid(int pid)
    {
        var config = global::Axe.Windows.Automation.Config.Builder.ForProcessId(pid).WithOutputFileFormat(global::Axe.Windows.Automation.OutputFileFormat.None).Build();
        foreach (var w in global::Axe.Windows.Automation.ScannerFactory.CreateScanner(config).Scan(null).WindowScanOutputs)
            foreach (var e in w.Errors)
            {
                string P(string k) => e.Element.Properties is { } p && p.TryGetValue(k, out var v) ? v ?? "" : "";
                string Up() => e.Element.Parent?.Properties is { } p ? $"{(p.TryGetValue("ControlType", out var t) ? t : "")}#{(p.TryGetValue("AutomationId", out var i) ? i : "")}" : "";
                Console.WriteLine($"{e.Rule.ID} | {P("ControlType")} | id={P("AutomationId")} | name={P("Name")} | class={P("ClassName")} | help={P("HelpText")} | parent={Up()} | {P("BoundingRectangle")}");
            }
    }

    /// <summary>Label.Target 有沒有真的設上、peer 怎麼回答（行程內）、UIA client 怎麼回答。</summary>
    public static void LabelTarget()
    {
        using var shown = Host.Show("<Label x:Name=\"lab\" Content=\"_Name:\" Target=\"{Binding ElementName=p}\"/><TextBox x:Name=\"p\"/><TextBox x:Name=\"q\" AutomationProperties.LabeledBy=\"{Binding ElementName=lab}\"/>");
        var lab = (Label)shown.Find("lab")!;
        var p = (TextBox)shown.Find("p")!;
        Console.WriteLine($"Label.Target          = {Host.NameOf(lab.Target)}");
        var peer = UIElementAutomationPeer.CreatePeerForElement(p);
        Console.WriteLine($"peer                  = {peer.GetType().FullName}  name='{peer.GetName()}'  labeledBy={peer.GetLabeledBy()?.GetType().Name ?? "null"}");
        Console.WriteLine($"AutomationProperties.GetLabeledBy(p) = {Host.NameOf(System.Windows.Automation.AutomationProperties.GetLabeledBy(p))}");
        var prop = typeof(Label).GetField("LabeledByProperty", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as DependencyProperty;
        Console.WriteLine($"Label.LabeledByProperty (internal)   = {(prop is null ? "no such field" : Host.NameOf(p.GetValue(prop)))}");
        foreach (var n in Host.Tree(shown.Handle)) Console.WriteLine($"  {n.Type,-10} id={n.Id,-4} name={n.NameShown}");
        Console.WriteLine($"runtime {Environment.Version}  wpf {typeof(Label).Assembly.GetName().Version}  {typeof(Label).Assembly.Location}");
        foreach (var f in typeof(Label).GetFields(BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly)) Console.WriteLine($"  field {f.Name}");
    }

    public static void ShowFocusVisuals()
    {
        var prop = typeof(KeyboardNavigation).GetProperty("AlwaysShowFocusVisual", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public)
                   ?? throw new InvalidOperationException("KeyboardNavigation.AlwaysShowFocusVisual not found");
        prop.SetValue(null, true);
    }

    /// <summary>
    /// 固定大小的 Grid 格子比元素明寫的大小還小時，WPF 實際給多大：ActualWidth、版面裁切、UIA 的框、
    /// 以及格子外面那一段點不點得到（hit test）。給 SizeRule 的 Slot 那一段用（WinUI、Avalonia、MAUI 量過格子卡不住明寫的大小）。
    /// </summary>
    public static void GridSlot()
    {
        (string Title, string Body, bool Horizontal, double Cell)[] cases =
        [
            ("Button W20 in 10 col", "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='10'/><ColumnDefinition/></Grid.ColumnDefinitions><Button x:Name='p' Width='20' Height='30' HorizontalAlignment='Left'/></Grid>", true, 10),
            ("Button W30 in 10 col", "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='10'/><ColumnDefinition/></Grid.ColumnDefinitions><Button x:Name='p' Width='30' Height='30' HorizontalAlignment='Left'/></Grid>", true, 10),
            ("Button W30 in 10 col, centred", "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='10'/><ColumnDefinition/></Grid.ColumnDefinitions><Button x:Name='p' Width='30' Height='30'/></Grid>", true, 10),
            ("CheckBox W30 in 10 col", "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='10'/><ColumnDefinition/></Grid.ColumnDefinitions><CheckBox x:Name='p' Width='30' Height='30' HorizontalAlignment='Left'/></Grid>", true, 10),
            ("Button H30 in 10 row", "<Grid><Grid.RowDefinitions><RowDefinition Height='10'/><RowDefinition/></Grid.RowDefinitions><Button x:Name='p' Width='30' Height='30' VerticalAlignment='Top'/></Grid>", false, 10),
            ("Button no size in 10 col", "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='10'/><ColumnDefinition/></Grid.ColumnDefinitions><Button x:Name='p' Content='wide text' Height='30' HorizontalAlignment='Left'/></Grid>", true, 10),
        ];
        foreach (var (title, body, horizontal, cell) in cases)
        {
            using var shown = Host.Show(body.Replace('\'', '"'));
            var p = shown.Find("p")!;
            var root = (UIElement)shown.Window.Content;
            var clip = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(p);
            var dpi = VisualTreeHelper.GetDpi(shown.Window).DpiScaleX;
            var n = Host.Tree(shown.Handle).First(x => x.Id == "p");
            var origin = p.TranslatePoint(new Point(0, 0), root);
            var size = horizontal ? p.ActualWidth : p.ActualHeight;
            // 沿著那個方向每 1 DIP 打一次 hit test，數幾個點落在 p（或它的子孫）上
            var hits = 0;
            for (var d = 0.5; d < size; d += 1)
            {
                var pt = horizontal ? new Point(origin.X + d, origin.Y + p.ActualHeight / 2) : new Point(origin.X + p.ActualWidth / 2, origin.Y + d);
                if (root.InputHitTest(pt) is DependencyObject hit && (hit == p || IsUnder(hit, p))) hits++;
            }
            var clipText = clip is null ? "none" : $"{clip.Bounds.Width:0.#}x{clip.Bounds.Height:0.#}";
            Console.WriteLine($"{title} | cell {cell} | actual {p.ActualWidth:0.#}x{p.ActualHeight:0.#} | layoutClip {clipText} | uia {n.Width / dpi:0.#}x{n.Height / dpi:0.#} | hit {hits} of {Math.Ceiling(size)} DIP along the axis");
        }

        static bool IsUnder(DependencyObject d, DependencyObject ancestor)
        {
            for (var x = d; x is not null; x = VisualTreeHelper.GetParent(x)) if (x == ancestor) return true;
            return false;
        }
    }
}

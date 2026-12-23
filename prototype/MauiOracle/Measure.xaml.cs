using System.Runtime.InteropServices;
using Microsoft.Maui.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WAuto = Microsoft.UI.Xaml.Automation.AutomationProperties;
using WControl = Microsoft.UI.Xaml.Controls.Control;
using WElement = Microsoft.UI.Xaml.FrameworkElement;
using WTextBlock = Microsoft.UI.Xaml.Controls.TextBlock;

namespace MauiOracle;

/// <summary>
/// 名稱以外那七組的量測頁（<c>MAUIORACLE_MEASURE=1</c> 時視窗只放這一頁，measure.ps1 開它）。
/// 在 App **裡面**量的有四件，全部寫進 <see cref="OutPath"/>：
///   size|   平台控制項排出來的 ActualWidth／Height（⚠ 不能從 UIA 讀：視窗開在螢幕外，WinUiOracle 坑 125）
///   drawn|  平台視覺樹裡看得見的每一段 TextBlock（名稱含畫面的字要比的那一段）
///   tab|    從 Kb_Start 真的按 Tab，焦點落在哪
///   act|    焦點放上去按 Enter／空白鍵，點擊與手勢的處理器跑幾次
///   focus|  焦點放進來前後，那一格差多少像素（RenderTargetBitmap，同 WinUiOracle 第十輪）
/// UIA 那一半（在不在樹上、名稱）由腳本從外面讀。
/// ⚠ 按鍵那一段要等腳本建 <see cref="GoPath"/> 才開始（腳本先讀完 UIA：焦點移動會捲動），
///   而且每一下之前都確認自己是前景視窗 —— 不是的話按鍵會落在使用者正在用的 App 上。
/// ⚠ 腳本先刪掉 OutPath：檔案不在 = 這一段沒跑到，不是「沒有探針」（坑 98）。
/// </summary>
public partial class Measure : ContentPage
{
    public static string OutPath { get; } = Path.Combine(Path.GetTempPath(), "mauioracle-measure.txt");
    public static string GoPath { get; } = Path.Combine(Path.GetTempPath(), "mauioracle-measure-go.txt");
    public static string SizesReadyPath { get; } = Path.Combine(Path.GetTempPath(), "mauioracle-measure-ready.txt");

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    private const byte VkTab = 0x09, VkReturn = 0x0D, VkSpace = 0x20;
    private const uint KeyUp = 0x0002;

    private readonly Dictionary<string, int> _hits = new(StringComparer.Ordinal);
    private readonly List<string> _lines = [];

    public Measure()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            try { await RunAsync(); }
            catch (Exception ex) { _lines.Add($"measure|error|{ex.GetType().Name}: {ex.Message.ReplaceLineEndings(" ")}"); }
            File.WriteAllLines(OutPath, _lines);
        };
    }

    private void OnTapped(object? sender, TappedEventArgs e) => Hit(sender, "tapped");
    private void OnPointer(object? sender, PointerEventArgs e) => Hit(sender, "pointer");
    private void OnClicked(object? sender, EventArgs e) => Hit(sender, "click");
    private void Hit(object? sender, string kind)
    {
        var id = (sender as VisualElement)?.AutomationId ?? "?";
        _hits[id + "|" + kind] = _hits.GetValueOrDefault(id + "|" + kind) + 1;
    }

    private IEnumerable<VisualElement> Probes(string prefix) =>
        Root.GetVisualTreeDescendants().OfType<VisualElement>().Where(v => v.AutomationId?.StartsWith(prefix, StringComparison.Ordinal) == true);

    private static WElement? Platform(VisualElement v) => v.Handler?.PlatformView as WElement;

    private async Task RunAsync()
    {
        await Task.Delay(2000);
        foreach (var v in Probes("Sz"))
        {
            if (Platform(v) is not { } fe) { _lines.Add($"size|{v.AutomationId}|no-platform-view"); continue; }
            _lines.Add($"size|{v.AutomationId}|{fe.ActualWidth:0.##}x{fe.ActualHeight:0.##}|{fe.GetType().Name}");
        }
        // 診斷用（MAUIORACLE_GRIDHITS=<檔案>，不進凍結表）：SzGrid_* 排出來跟沒有格子一樣大，
        // 這裡回答「10 寬的格子外面那一段點不點得到」—— WPF 與 WinUI 量到點不到（版面裁切）。
        if (Environment.GetEnvironmentVariable("MAUIORACLE_GRIDHITS") is { Length: > 0 } hitsPath)
        {
            var hitLines = new List<string>();
            // 格子比主題下限大的那一格（200×40）：下限撐得開嗎
            foreach (var (id, view) in new (string, View)[]
            {
                ("Hb_CheckBox", new CheckBox { WidthRequest = 20, HeightRequest = 20 }),
                ("Hb_RadioButton", new RadioButton { Content = "R", WidthRequest = 20, HeightRequest = 20 }),
                ("Hb_Entry", new Entry { WidthRequest = 20, HeightRequest = 20 }),
            })
            {
                view.AutomationId = id;
                view.HorizontalOptions = LayoutOptions.Start;
                view.VerticalOptions = LayoutOptions.Start;
                var g = new Grid { ColumnDefinitions = new ColumnDefinitionCollection(new ColumnDefinition(200)), RowDefinitions = new RowDefinitionCollection(new RowDefinition(40)) };
                g.Add(view);
                Root.Add(g);
            }
            await Task.Delay(1500);
            foreach (var v in Probes("Sz").Concat(Probes("Hb_")).Where(p => !p.AutomationId.StartsWith("SzBare_", StringComparison.Ordinal)))
            {
                if (Platform(v) is not { XamlRoot.Content: Microsoft.UI.Xaml.UIElement root } fe) { hitLines.Add($"{v.AutomationId}|no-platform-view"); continue; }
                var origin = fe.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(0, 0));
                int Span(bool horizontal)
                {
                    // 沿這個方向每 1 DIP 打一次，另一個方向取「點得到最多」的那一條線（控制項的字或框不一定在正中間）
                    var best = 0;
                    var (len, cross) = horizontal ? (fe.ActualWidth, fe.ActualHeight) : (fe.ActualHeight, fe.ActualWidth);
                    for (var c = 0.5; c < cross; c += 2)
                    {
                        var n = 0;
                        for (var d = 0.5; d < len; d += 1)
                        {
                            var pt = horizontal ? new Windows.Foundation.Point(origin.X + d, origin.Y + c) : new Windows.Foundation.Point(origin.X + c, origin.Y + d);
                            var top = VisualTreeHelper.FindElementsInHostCoordinates(pt, root).FirstOrDefault();
                            for (Microsoft.UI.Xaml.DependencyObject? x = top; x is not null; x = VisualTreeHelper.GetParent(x))
                                if (x == fe) { n++; break; }
                        }
                        best = Math.Max(best, n);
                    }
                    return best;
                }
                hitLines.Add($"{v.AutomationId}|actual={fe.ActualWidth:0.##}x{fe.ActualHeight:0.##}|hit={Span(true)}x{Span(false)}");
            }
            File.WriteAllLines(hitsPath, hitLines);
        }
        foreach (var v in Probes("Gap_"))
            _lines.Add($"pos|{v.AutomationId}|{v.Frame.X:0.##},{v.Frame.Y:0.##}|{v.Frame.Width:0.##}x{v.Frame.Height:0.##}");
        foreach (var v in Probes("Vt_"))
        {
            if (Platform(v) is not { } fe) { _lines.Add($"drawn|{v.AutomationId}|no-platform-view"); continue; }
            var texts = DrawnTexts(fe).ToList();
            _lines.Add($"drawn|{v.AutomationId}|{(texts.Count == 0 ? "[none]" : string.Join(" / ", texts))}");
        }
        File.WriteAllText(SizesReadyPath, "ready");

        for (var i = 0; i < 600 && !File.Exists(GoPath); i++) await Task.Delay(200);
        if (!File.Exists(GoPath)) { _lines.Add("keys|not-asked"); return; }
        File.Delete(GoPath);
        await RunKeysAsync();
    }

    /// <summary>視覺樹裡看得見的 TextBlock（跟 WinUiOracle 的 DrawnTexts 同一個做法）。</summary>
    private static IEnumerable<string> DrawnTexts(Microsoft.UI.Xaml.DependencyObject root)
    {
        var stack = new Stack<Microsoft.UI.Xaml.DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            if (d is WElement { Visibility: Microsoft.UI.Xaml.Visibility.Collapsed }) continue;
            if (d is Microsoft.UI.Xaml.UIElement { Opacity: 0 }) continue;
            if (d is WTextBlock tb && !string.IsNullOrEmpty(tb.Text) && tb.ActualWidth > 0) yield return tb.Text.ReplaceLineEndings("\\n");
            var n = VisualTreeHelper.GetChildrenCount(d);
            for (var i = n - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(d, i));
        }
    }

    /// <summary>焦點落在哪一支探針：往上找最近一個帶我們 AutomationId 的平台元素。</summary>
    private static string IdOf(object? o)
    {
        if (o is not Microsoft.UI.Xaml.DependencyObject d) return o is null ? "(none)" : o.GetType().Name;
        var self = d.GetType().Name;
        for (var p = d; p is not null; p = VisualTreeHelper.GetParent(p))
            if (WAuto.GetAutomationId(p) is { Length: > 0 } id && (id.StartsWith("Kb", StringComparison.Ordinal) || id.StartsWith("Fc", StringComparison.Ordinal)))
                return ReferenceEquals(p, d) ? id : $"{id}:{self}";
        return self;
    }

    private async Task RunKeysAsync()
    {
        var window = (Microsoft.UI.Xaml.Window?)Window?.Handler?.PlatformView ?? throw new InvalidOperationException("no platform window");
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var xamlRoot = Platform(KbStart)?.XamlRoot ?? throw new InvalidOperationException("no XamlRoot");
        SetForegroundWindow(hwnd);
        await Task.Delay(400);
        bool Foreground() => GetForegroundWindow() == hwnd;
        if (!Foreground()) { _lines.Add("keys|notForeground"); return; }
        string Focused() => IdOf(FocusManager.GetFocusedElement(xamlRoot));

        async Task<bool> Press(byte vk)
        {
            if (!Foreground()) return false;
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KeyUp, UIntPtr.Zero);
            await Task.Delay(150);
            return true;
        }

        // 一、真的按 Tab
        if (Platform(KbStart) is not WControl start) throw new InvalidOperationException("Kb_Start is not a platform control");
        start.Focus(Microsoft.UI.Xaml.FocusState.Keyboard);
        await Task.Delay(200);
        for (var i = 0; i < 120; i++)
        {
            if (!await Press(VkTab)) { _lines.Add("keys|notForeground"); return; }
            var id = Focused();
            _lines.Add($"tab|{i:000}|{id}");
            if (id.StartsWith("Kb_End", StringComparison.Ordinal) || !id.StartsWith("Kb", StringComparison.Ordinal)) break;
        }

        // 二、焦點放上去按 Enter／空白鍵：手勢的處理器跑不跑（正向對照是 Kb_ActButton 的 Clicked）
        foreach (var v in Probes("Kb").Where(v => v.AutomationId.StartsWith("KbOn_", StringComparison.Ordinal) || v.AutomationId.StartsWith("Kb_Act", StringComparison.Ordinal) || v.AutomationId.StartsWith("Kb_Tap", StringComparison.Ordinal) || v.AutomationId == "Kb_PointerBorder"))
        {
            var id = v.AutomationId;
            if (Platform(v) is not WControl c) { _lines.Add($"act|{id}|focus|not-a-control|{Platform(v)?.GetType().Name}"); continue; }
            foreach (var (key, vk) in new (string, byte)[] { ("enter", VkReturn), ("space", VkSpace) })
            {
                c.Focus(Microsoft.UI.Xaml.FocusState.Keyboard);
                await Task.Delay(200);
                if (!Focused().StartsWith(id, StringComparison.Ordinal)) { _lines.Add($"act|{id}|{key}|not-focused|{Focused()}"); continue; }
                _hits.Clear();
                if (!await Press(vk)) { _lines.Add("keys|notForeground"); return; }
                await Task.Delay(200);
                _lines.Add($"act|{id}|{key}|tapped={_hits.GetValueOrDefault(id + "|tapped")}|pointer={_hits.GetValueOrDefault(id + "|pointer")}|click={_hits.GetValueOrDefault(id + "|click")}");
            }
        }

        // 三、焦點框：每一支包在自己的 Border 裡，焦點放在 FcNeutral 拍一次、放進來再拍一次
        if (Platform(FcNeutral) is not WControl neutral) throw new InvalidOperationException("Fc_Neutral is not a platform control");
        var dump = Environment.GetEnvironmentVariable("MAUIORACLE_DUMP");
        foreach (var cellView in FcHost.Children.OfType<Border>())
        {
            if (cellView.Content is not VisualElement probe || Platform(cellView) is not { } cell) continue;
            var id = probe.AutomationId;
            neutral.Focus(Microsoft.UI.Xaml.FocusState.Keyboard);
            await Task.Delay(400);
            if (!Foreground()) { _lines.Add("keys|notForeground"); return; }
            var before = await PixelsAsync(cell);
            if (Platform(probe) is not WControl c) { _lines.Add($"focus|{id}|not-a-control|{Platform(probe)?.GetType().Name}"); continue; }
            c.Focus(Microsoft.UI.Xaml.FocusState.Keyboard);
            await Task.Delay(400);
            if (!Focused().StartsWith(id, StringComparison.Ordinal)) { _lines.Add($"focus|{id}|not-focused|{Focused()}"); continue; }
            var after = await PixelsAsync(cell);
            if (dump is { Length: > 0 })
            {
                Directory.CreateDirectory(dump);
                Bmp(Path.Combine(dump, id + "-before.bmp"), before.Pixels, before.Width, before.Height);
                Bmp(Path.Combine(dump, id + "-after.bmp"), after.Pixels, after.Width, after.Height);
            }
            _lines.Add(before.Width != after.Width || before.Height != after.Height
                ? $"focus|{id}|size-changed|{before.Width}x{before.Height}->{after.Width}x{after.Height}"
                : $"focus|{id}|changed={Changed(before.Pixels, after.Pixels)}|of={before.Width * before.Height}");
        }
    }

    private static int Changed(byte[] a, byte[] b)
    {
        var n = 0;
        for (var i = 0; i + 3 < a.Length && i + 3 < b.Length; i += 4)
            if (Math.Abs(a[i] - b[i]) > 24 || Math.Abs(a[i + 1] - b[i + 1]) > 24 || Math.Abs(a[i + 2] - b[i + 2]) > 24) n++;
        return n;
    }

    private static async Task<(byte[] Pixels, int Width, int Height)> PixelsAsync(Microsoft.UI.Xaml.UIElement cell)
    {
        var rtb = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
        await rtb.RenderAsync(cell);
        var buf = await rtb.GetPixelsAsync();
        var bytes = new byte[buf.Length];
        using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(buf)) reader.ReadBytes(bytes);
        return (bytes, rtb.PixelWidth, rtb.PixelHeight);
    }

    private static void Bmp(string path, byte[] bgra, int w, int h)
    {
        using var f = new BinaryWriter(File.Create(path));
        f.Write((ushort)0x4D42); f.Write(54 + bgra.Length); f.Write(0); f.Write(54);
        f.Write(40); f.Write(w); f.Write(-h); f.Write((ushort)1); f.Write((ushort)32); f.Write(0); f.Write(bgra.Length);
        f.Write(2835); f.Write(2835); f.Write(0); f.Write(0);
        f.Write(bgra);
    }
}

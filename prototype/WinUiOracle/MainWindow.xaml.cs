using System.IO;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinUiOracle;

/// <summary>
/// 綁給 ListView 的資料。⚠ 四個類別刻意不同，為的是分開四件事：
/// 字串、有覆寫 ToString、**沒有**覆寫 ToString、以及 DisplayMemberPath 指路。
/// </summary>
public sealed class WithToString
{
    public string Label { get; init; } = "";
    public override string ToString() => Label;
}

/// <summary>⚠ 刻意**不**覆寫 ToString —— 要量的就是這種物件在 UIA 樹上叫什麼。</summary>
public sealed class NoToString
{
    public string Label { get; init; } = "";
}

public sealed partial class MainWindow : Window
{
    /// <summary>read-names.ps1 先刪掉這個檔再開視窗，所以「檔案不在」= 這一段沒跑到，
    /// 而不是「沒有探針」—— 那是這個 repo 一再踩到的同一個形狀（坑 98）。</summary>
    public static string SizesPath { get; } = Path.Combine(Path.GetTempPath(), "winuioracle-sizes.txt");

    /// <summary>樹下所有的 FrameworkElement。WinUI 沒有 LogicalTreeHelper，所以自己走。</summary>
    private static IEnumerable<FrameworkElement> Descendants(Panel root)
    {
        foreach (var child in root.Children.OfType<FrameworkElement>())
        {
            yield return child;
            if (child is Panel p)
                foreach (var g in Descendants(p))
                    yield return g;
        }
    }

    public MainWindow()
    {
        InitializeComponent();

        // 第九輪：只計數。Button 的 Click 是正向對照（見 MainWindow.xaml 那一段的註解）。
        foreach (var id in (string[])["P_KbActBorder", "P_KbActContentControl", "P_KbActUserControl", "P_KbActControl", "P_KbActButton"])
            if (Root.FindName(id) is UIElement u) { var k = id; u.Tapped += (_, _) => Hit(k + "|tapped"); }
        P_KbActContentControlPointer.PointerPressed += (_, _) => Hit("P_KbActContentControlPointer|pointer");
        P_KbActButton.Click += (_, _) => Hit("P_KbActButton|click");
        P_KbAccessKey.Click += (_, _) => Hit("P_KbAccessKey|click");
        P_KbAccel.Click += (_, _) => Hit("P_KbAccel|click");
        Activated += async (_, e) =>
        {
            if (_keysStarted || e.WindowActivationState == WindowActivationState.Deactivated) return;
            _keysStarted = true;
            // ⚠ async void 裡的例外會直接把 App 弄掉，腳本那邊只看得到「沒寫檔」。寫出來，讓它分得開。
            try { await RunKeysAsync(); }
            catch (Exception ex) { File.WriteAllLines(KeysPath, [$"keys|error|{ex.GetType().Name}: {ex.Message.ReplaceLineEndings(" ")}"]); }
        };

        // ⚠ 這四組的字串每一個都不一樣，所以從 UIA 讀回什麼就看得出它走的是哪一條路。
        C_BoundStrings.ItemsSource = new List<string> { "綁字串一", "綁字串二" };
        C_BoundWithToString.ItemsSource = new List<WithToString>
        {
            new() { Label = "有ToString一" },
            new() { Label = "有ToString二" },
        };
        C_BoundNoToString.ItemsSource = new List<NoToString>
        {
            new() { Label = "沒ToString一" },
            new() { Label = "沒ToString二" },
        };
        C_BoundDisplayMember.ItemsSource = new List<NoToString>
        {
            new() { Label = "顯示成員一" },
            new() { Label = "顯示成員二" },
        };
        // ⚠ 第七輪：TreeViewItem。每一棵都只餵**一個**項目 —— 餵多個的話
        //   同一個 ItemTemplate 會長出多個實例、AutomationId 重複，量到的就分不出是哪一個。
        P_TviHostBare.ItemsSource = new List<NoToString> { new() { Label = "裸的" } };
        P_TviHostContent.ItemsSource = new List<NoToString> { new() { Label = "有內容" } };
        P_TviHostGrid.ItemsSource = new List<NoToString> { new() { Label = "包格子" } };
        P_TviHostIcon.ItemsSource = new List<NoToString> { new() { Label = "只有圖示" } };
        P_TviHostDeep.ItemsSource = new List<NoToString> { new() { Label = "深三層" } };
        P_TviHostTwo.ItemsSource = new List<NoToString> { new() { Label = "兩段字" } };
        P_TviHostReal.ItemsSource = new List<NoToString> { new() { Label = "圖加字" } };
        P_TviHostNamed.ItemsSource = new List<NoToString> { new() { Label = "有名稱" } };
        P_TviHostBound.ItemsSource = new List<NoToString> { new() { Label = "綁進來的字" } };

        // ⚠⚠ **尺寸要從 App 裡面讀，不能從 UIA 讀。** 第一版拿 UIA 的 BoundingRectangle 量，
        //   12 支裡 10 支回 `offscreen` —— 這支 oracle 的視窗**刻意開在螢幕外**（y = -3953），
        //   而畫面外的元素 UIA 回報的矩形是空的（`IsOffscreen=True`、w/h 是 -Infinity）。
        //   兩個 ComboBox 剛好讀得到，所以第一眼看起來像「只有這兩種量得出來」，
        //   那個誤讀比全部失敗還危險。
        //   `ActualWidth`／`ActualHeight` 是版面排完的結果、**本來就是 DIP**，不必換算縮放，
        //   也不管視窗在哪裡 —— 而 target-size 要比的正是版面排出來的大小。
        SzHost.Loaded += (_, _) =>
        {
            SzHost.UpdateLayout();
            var lines = new List<string>();
            // ⚠ 走 descendants 不走 Children：格子那組探針包在 Grid 裡。
            //   只收 P_Sz 開頭的，所以那個 Grid 跟它的 ColumnDefinition 不會跟著出現。
            foreach (var child in Descendants(SzHost))
                if (child.Name is { Length: > 0 } id && id.StartsWith("P_Sz", StringComparison.Ordinal))
                    lines.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                        $"{id}|{child.ActualWidth:0.#}x{child.ActualHeight:0.#}"));
            File.WriteAllLines(SizesPath, lines);
        };
    }
    // ══ 第九輪：鍵盤 ══════════════════════════════════════════════════════════════
    /// <summary>read-names.ps1 讀完 UIA 樹之後建這個檔，App 看到它才開始動鍵盤。
    /// ⚠ 先動鍵盤的話，外層 ScrollViewer 會跟著焦點捲，清單項目實體化的位置一變，上面的 item| 列就漂了。</summary>
    public static string KeysGoPath { get; } = Path.Combine(Path.GetTempPath(), "winuioracle-keys-go.txt");

    /// <summary>量完寫這裡。跟 SizesPath 同一個規矩：腳本先刪掉它，「檔案不在」= 這一段沒跑到。</summary>
    public static string KeysPath { get; } = Path.Combine(Path.GetTempPath(), "winuioracle-keys.txt");

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    private const byte VkTab = 0x09, VkReturn = 0x0D, VkSpace = 0x20, VkMenu = 0x12, VkControl = 0x11, VkQ = 0x51, VkJ = 0x4A;
    private const uint KeyUp = 0x0002;

    private readonly Dictionary<string, int> _hits = new(StringComparer.Ordinal);
    private bool _keysStarted;

    private void Hit(string key) => _hits[key] = _hits.GetValueOrDefault(key) + 1;

    /// <summary>
    /// 焦點落在哪一支探針。⚠ 清單項目、文字裡的連結沒有自己的 P_ 名字，所以往上找最近的具名祖先，
    /// 寫成 <c>in:P_KbListView:ListViewItem</c> —— 只寫型別名的話，「停在清單項目」跟「停在不知道哪裡」長得一樣。
    /// </summary>
    private static string IdOf(object? o)
    {
        switch (o)
        {
            case null: return "(none)";
            case Microsoft.UI.Xaml.Documents.TextElement te:
                return te.Name is { Length: > 0 } tn ? tn : te.GetType().Name;
            case FrameworkElement fe:
                if (IsProbe(fe.Name)) return fe.Name;
                for (var p = VisualTreeHelper.GetParent(fe); p is not null; p = VisualTreeHelper.GetParent(p))
                    if (p is FrameworkElement pf && IsProbe(pf.Name)) return $"in:{pf.Name}:{fe.GetType().Name}";
                return fe.GetType().Name;
            default: return o.GetType().Name;
        }

        static bool IsProbe(string n) => n.StartsWith("P_Kb", StringComparison.Ordinal) || n is "KbStart" or "KbEnd";
    }

    private async Task RunKeysAsync()
    {
        // 腳本沒建信號檔就是沒有人要量鍵盤（直接開 exe 看的時候）：什麼都不做，也不寫檔。
        for (var i = 0; i < 600 && !File.Exists(KeysGoPath); i++) await Task.Delay(200);
        if (!File.Exists(KeysGoPath)) return;
        File.Delete(KeysGoPath);

        var lines = new List<string>();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SetForegroundWindow(hwnd);
        await Task.Delay(400);
        // ⚠ 按鍵送給前景視窗。不是我們的話，送出去的 Tab／Enter 會落在使用者正在用的 App 上，
        //   所以每一下之前都查，不是只查一次。
        bool Foreground() => GetForegroundWindow() == hwnd;
        if (!Foreground()) { File.WriteAllLines(KeysPath, ["keys|notForeground"]); return; }

        async Task<bool> Press(byte vk)
        {
            if (!Foreground()) return false;
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KeyUp, UIntPtr.Zero);
            await Task.Delay(150);
            return true;
        }

        string Focused() => IdOf(FocusManager.GetFocusedElement(Content.XamlRoot));

        // ⚠ 原本先用 FocusManager.TryMoveFocus 走一遍當對照，**WinUI 桌面版做不到**（實測）：
        //   不帶 FindNextElementOptions 的那個多載丟 COMException（桌面 App 一定要給 SearchRoot），
        //   帶了又丟 ArgumentException（Next／Previous 不收 options）。所以只有真的按 Tab 這一份 ——
        //   而那本來就是比較強的那一份：使用者按得到的就是它。

        // 一、真的按 Tab
        KbStart.Focus(FocusState.Keyboard);
        await Task.Delay(150);
        for (var i = 0; i < 80; i++)
        {
            if (!await Press(VkTab)) { lines.Add("keys|notForeground"); break; }
            var id = Focused();
            lines.Add($"walk|tab|{i:00}|{id}");
            if (id == "KbEnd" || !(id.StartsWith("P_Kb", StringComparison.Ordinal) || id.StartsWith("in:", StringComparison.Ordinal))) break;
        }

        // 二、Tab 停到了，Enter／空白鍵觸不觸發滑鼠那一類的處理器
        foreach (var id in (string[])["P_KbActBorder", "P_KbActContentControl", "P_KbActContentControlPointer", "P_KbActUserControl", "P_KbActControl", "P_KbActButton"])
        {
            if (Root.FindName(id) is not Control c) { lines.Add($"act|{id}|focus|not-a-control"); continue; }
            foreach (var (key, vk) in new (string, byte)[] { ("enter", VkReturn), ("space", VkSpace) })
            {
                c.Focus(FocusState.Keyboard);
                await Task.Delay(150);
                if (Focused() != id) { lines.Add($"act|{id}|{key}|not-focused"); continue; }
                _hits.Clear();
                if (!await Press(vk)) { lines.Add("keys|notForeground"); break; }
                await Task.Delay(150);
                lines.Add($"act|{id}|{key}|tapped={_hits.GetValueOrDefault(id + "|tapped")}|pointer={_hits.GetValueOrDefault(id + "|pointer")}|click={_hits.GetValueOrDefault(id + "|click")}");
            }
        }
        // 三、不進 Tab、但有別的鍵盤入口的：焦點先放在起點（它們自己拿不到焦點），再按那組鍵。
        //   存取鍵是兩段式：先按一下 Alt 叫出提示，再按字母（Alt 不放開同時按的話是另一回事）。
        KbStart.Focus(FocusState.Keyboard);
        await Task.Delay(150);
        _hits.Clear();
        if (await Press(VkMenu)) { await Task.Delay(300); await Press(VkQ); await Task.Delay(300); }
        lines.Add($"act|P_KbAccessKey|alt-q|click={_hits.GetValueOrDefault("P_KbAccessKey|click")}");
        // 存取鍵的提示萬一還開著，Esc 關掉它，不要讓下一組鍵落在提示上。
        if (Foreground()) { keybd_event(0x1B, 0, 0, UIntPtr.Zero); keybd_event(0x1B, 0, KeyUp, UIntPtr.Zero); await Task.Delay(200); }
        KbStart.Focus(FocusState.Keyboard);
        await Task.Delay(150);
        _hits.Clear();
        if (Foreground())
        {
            keybd_event(VkControl, 0, 0, UIntPtr.Zero);
            keybd_event(VkJ, 0, 0, UIntPtr.Zero);
            keybd_event(VkJ, 0, KeyUp, UIntPtr.Zero);
            keybd_event(VkControl, 0, KeyUp, UIntPtr.Zero);
            await Task.Delay(300);
        }
        lines.Add($"act|P_KbAccel|ctrl-j|click={_hits.GetValueOrDefault("P_KbAccel|click")}");
        File.WriteAllLines(KeysPath, lines);
    }
}

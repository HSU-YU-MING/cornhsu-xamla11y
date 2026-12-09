using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace UiaOracle;

/// <summary>
/// 產出端的第三段：焦點框看不看得見。把焦點用程式移到每一個判過的控制項上，拍一張，跟「沒有焦點」
/// 那一張比像素 —— 有變就是畫了什麼，沒變就是什麼都沒畫。
///
/// 為什麼不送真的 Tab 鍵：<see cref="Diag.ShowFocusVisuals"/> 會把 KeyboardNavigation.AlwaysShowFocusVisual
/// 打開，焦點框就不再要求「最後一個輸入裝置是鍵盤」（坑 2），所以 <c>Keyboard.Focus</c> 就夠。實測在
/// 螢幕外、沒有 Activate 的視窗上也量得到（有沒有 Activate 都是同樣的 485 像素），所以這一段**不搶焦點**。
///
/// **沒有正向對照的量測不能用**（坑 2）。這裡的正向對照是同一個視窗裡第一個真的看得到焦點框的控制項：
/// 它證明「這個視窗的焦點框畫得出來、而且我們拍得到」。一個視窗裡沒有任何控制項看得到焦點框的時候，
/// 「沒變」就分不出是「真的沒畫」還是「我們看不到」—— 那一整個畫面的 focus 全部記 readFailed，不記
/// notObserved 也不記 false。實查為什麼需要這條：沙箱的 Adorner 層原本不確定畫不畫得出來，拿
/// 「範本換成光禿禿的 Border、FocusVisualStyle 留預設」試出來是 496 像素（畫得出來），
/// 「同上但 FocusVisualStyle={x:Null}」是 0 像素（真的沒畫）—— 兩個都對，所以「沒變」可信。
/// 但那是在 Host.Show 的視窗上試的，專案自己的視窗是另一條載入路徑，所以每個視窗都要自己的對照。
/// </summary>
internal static partial class WindowCheck
{
    /// <summary>焦點框畫在元素外緣，所以比對的範圍要比元素大一點。</summary>
    private const int FocusMargin = 8;

    /// <summary>佈景的焦點常常是動畫，拍太早會看起來沒變（坑 14）。</summary>
    private const int FocusSettleMs = 600;

    private sealed record Shot(string Id, string? Path, bool Visible, string? Why, bool CaretOnly = false, int Changed = 0);

    /// <summary>每個 id 對應到 focus 那一段的 JSON。沒有量到的 id 不在裡面（那一段整段不寫，格式 1.9）。</summary>
    private static Dictionary<string, JsonObject> CaptureFocus(Loaded loaded, Dictionary<XElement, string> ids,
        string outDir, string scenario, ExportTally t)
    {
        var result = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var window = loaded.Window;
        Diag.ShowFocusVisuals();

        var byId = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);
        foreach (var d in VisualDescendants(window))
            if (d is FrameworkElement fe && AutomationProperties.GetAutomationId(fe) is { Length: > 0 } id)
                byId.TryAdd(id, fe);

        Keyboard.ClearFocus();
        UiaOracle.Host.Pump();
        var clock = Stopwatch.StartNew();
        Settle();
        var (baseline, width) = UiaOracle.Host.Render(window);
        var height = baseline.Length / 4 / Math.Max(1, width);
        var waited = clock.Elapsed.TotalMilliseconds;

        var dir = Path.Combine(outDir, "focus");
        var shots = new List<Shot>();
        foreach (var id in ids.Values.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
        {
            if (!byId.TryGetValue(id, out var target)) { shots.Add(new Shot(id, null, false, "not in the visual tree")); continue; }
            if (!target.Focusable) { shots.Add(new Shot(id, null, false, "not focusable")); continue; }
            if (!target.IsVisible) { shots.Add(new Shot(id, null, false, "not rendered")); continue; }
            if (Box(window, target, width, height) is not { } box) { shots.Add(new Shot(id, null, false, "no bounds on screen")); continue; }

            Keyboard.ClearFocus();
            UiaOracle.Host.Pump();
            Keyboard.Focus(target);
            UiaOracle.Host.Pump();
            Settle();
            // 焦點常常落在範本的零件上（可編輯的 ComboBox 是 PART_EditableTextBox）：那對使用者來說
            // 就是焦點在這個控制項上，所以看 IsKeyboardFocusWithin，不是 IsKeyboardFocused。
            if (!target.IsKeyboardFocusWithin) { shots.Add(new Shot(id, null, false, "focus did not land on it")); continue; }
            var (focused, _) = UiaOracle.Host.Render(window);

            var changed = Changed(baseline, focused, width, box);
            // 文字輸入框的焦點指示常常只有閃動的插入點，而 RenderTargetBitmap 拍不到它
            // （插入點不在保留的視覺樹裡）。一個像素都沒變的時候，我們分不出「真的沒畫」
            // 跟「畫的是我們拍不到的插入點」—— 那就是沒讀到，不是沒有。
            // 實查：Cornea 的兩個可編輯 ComboBox 與 Kindling 的三個 TextBox 原本都被記成
            // indicatorVisible: false，七筆裡有五筆是這一類 —— 當成 finding 就是捏造。
            var caret = changed == 0 && IsTextEntry(Keyboard.FocusedElement as DependencyObject);
            // 截的是焦點框那一塊，不是整個視窗：這些是真 App 的畫面、會進 CI 的 artifact，
            // 而要判斷的是「焦點框看不看得見」，框加一點邊距就夠。
            Directory.CreateDirectory(dir);
            var name = $"{scenario}-{id}.png";
            WriteCrop(Path.Combine(dir, name), focused, width, box);
            shots.Add(new Shot(id, "focus/" + name, changed > 0, null, caret, changed));
        }

        // 正向對照：同一個視窗裡焦點框畫得最明顯的那一個（改了最多像素）。取最明顯的而不是第一個，
        // 是因為它要證明的是「這個視窗的焦點框畫得出來、而且我們拍得到」—— 拿邊緣案例當對照，
        // 等於拿一個自己都快看不見的東西去保證看得見。同分時按 id 排，結果才固定。
        var positive = shots.Where(s => s is { Visible: true, Path: not null })
            .OrderByDescending(s => s.Changed).ThenBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault();
        if (positive is null)
        {
            // 一個都看不到 —— 分不出「真的沒畫」還是「我們看不到」。整個畫面的 focus 都不可信。
            foreach (var shot in shots) result[shot.Id] = new JsonObject { ["state"] = "readFailed" };
            if (shots.Count > 0) t.FocusBlind++;
            t.FocusRead += shots.Count;
            return result;
        }

        var positiveCapture = new JsonObject
        {
            ["focusedControl"] = positive.Id,
            ["screenshot"] = positive.Path,
            ["indicatorVisible"] = true,
        };

        foreach (var shot in shots)
        {
            if (shot.CaretOnly)
            {
                result[shot.Id] = new JsonObject { ["state"] = "readFailed" };
                t.FocusCaret++;
                continue;
            }
            if (shot.Path is null)
            {
                // 沒拍到任何東西（沒畫出來、不能聚焦、焦點沒落在它身上）就**整段不寫**。
                // 消費端把 state 不是 observed 的一律當採集失敗，整份結果因此不可信 —— 一個本來就
                // 不該被判的控制項不應該有那個效果。「這一段不在」才是「產出端沒量它」（格式 1.9）。
                t.FocusNotObserved++;
                continue;
            }
            result[shot.Id] = new JsonObject
            {
                ["state"] = "observed",
                ["capture"] = new JsonObject
                {
                    ["focusedControl"] = shot.Id,
                    ["screenshot"] = shot.Path,
                    ["indicatorVisible"] = shot.Visible,
                },
                ["positiveControl"] = new JsonObject
                {
                    ["expectedVisible"] = true,
                    ["capture"] = (JsonNode)positiveCapture.DeepClone(),
                },
                ["wait"] = new JsonObject
                {
                    ["condition"] = "the focus indicator settled",
                    ["elapsedMs"] = waited,
                },
            };
            t.FocusObserved++;
            if (!shot.Visible) t.FocusInvisible++;
        }
        return result;

        // 焦點落在文字輸入上（可編輯的 ComboBox 會落在範本裡的 TextBox）。
        static bool IsTextEntry(DependencyObject? focused)
        {
            for (var o = focused; o is not null; o = VisualTreeHelper.GetParent(o) ?? LogicalTreeHelper.GetParent(o))
                if (o is System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.PasswordBox) return true;
            return false;
        }

        static void Settle()
        {
            var until = Environment.TickCount64 + FocusSettleMs;
            while (Environment.TickCount64 < until) { UiaOracle.Host.Pump(); Thread.Sleep(15); }
        }
    }

    private static IEnumerable<DependencyObject> VisualDescendants(DependencyObject root)
    {
        var n = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < n; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var d in VisualDescendants(child)) yield return d;
        }
    }

    /// <summary>元素在畫面上的位置，加上邊距、夾進畫布裡。量不到或整個在畫布外就是 null。</summary>
    private static (int X, int Y, int W, int H)? Box(Window window, FrameworkElement element, int width, int height)
    {
        Rect bounds;
        try
        {
            var root = (Visual)VisualTreeHelper.GetChild(window, 0);
            bounds = element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
        }
        catch (Exception) { return null; }
        if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return null;

        var x0 = Math.Max(0, (int)bounds.X - FocusMargin);
        var y0 = Math.Max(0, (int)bounds.Y - FocusMargin);
        var x1 = Math.Min(width - 1, (int)Math.Ceiling(bounds.Right) + FocusMargin);
        var y1 = Math.Min(height - 1, (int)Math.Ceiling(bounds.Bottom) + FocusMargin);
        return x1 < x0 || y1 < y0 ? null : (x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    private static int Changed(byte[] before, byte[] after, int width, (int X, int Y, int W, int H) box)
    {
        var n = 0;
        for (var y = box.Y; y < box.Y + box.H; y++)
            for (var x = box.X; x < box.X + box.W; x++)
            {
                var i = (y * width + x) * 4;
                if (i + 3 >= before.Length || i + 3 >= after.Length) continue;
                if (before[i] != after[i] || before[i + 1] != after[i + 1]
                    || before[i + 2] != after[i + 2] || before[i + 3] != after[i + 3]) n++;
            }
        return n;
    }

    private static void WriteCrop(string file, byte[] pixels, int width, (int X, int Y, int W, int H) box)
    {
        var crop = new byte[box.W * box.H * 4];
        for (var y = 0; y < box.H; y++)
            Array.Copy(pixels, ((box.Y + y) * width + box.X) * 4, crop, y * box.W * 4, box.W * 4);
        var bitmap = BitmapSource.Create(box.W, box.H, 96, 96, PixelFormats.Pbgra32, null, crop, box.W * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(file);
        encoder.Save(stream);
    }
}

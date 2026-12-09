// 畫面上的字，實際合成出來是什麼顏色疊在什麼顏色上。
//
// 為什麼值得量：靜態掃描看得到的是「這個樣式說字是什麼色」，看不到「這個色最後畫在什麼上面」。
// ZeroCel 2026-11-25 回報的那一筆就是這樣——XamlContrast 說 757 組全過，真 App 裡是黑字疊紫底 2.66。
// 工具沒算錯，它是拿一個畫不上去的顏色在評分。
//
// 背景怎麼量：把字設成透明再拍一張，在字自己的框裡取樣。
//   * 不從已經畫好的字邊緣取色——那裡是反鋸齒混出來的顏色，兩邊都不是，而且會讓深字淺底看起來比實際更合格
//     （共用格式第 1.10 條的 backgroundFromTextHiddenCapture 就是在要求這件事）。
//   * 設成透明而不是把元素藏起來：藏起來版面會重排，取樣框就對不上了。實量三個 App 的 40 個畫面，
//     設成透明之後沒有一個畫面的版面動過。
//   * 框用字自己的框，不加邊距。焦點框那一段加了 8 像素（焦點框畫在元素外緣），顏色不能跟著加——
//     那 8 像素會把控制項的邊框吃進來，實量單一背景的比率從 87% 掉到 45%。
//
// 前景怎麼算：讀活的視覺樹上的 Foreground（樣式、佈景、觸發器都已經生效了），需要的時候自己用 alpha
// 與不透明度鏈合成到量到的背景上。實量 955 個字，每一個的 Foreground 都是不透明純色筆刷，
// 所以合成這一步目前都不必做——但還是做了，因為格式保證的是「這個值合成過了」。
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace UiaOracle;

internal static partial class WindowCheck
{
    /// <summary>一個控制項的字量出來是什麼。Path 為 null 表示這一段沒有顏色值可以寫。</summary>
    private sealed record Ink(string Owner, Color? Foreground, Color? Background, (int X, int Y, int W, int H) Box, string? Why);

    private static Dictionary<string, JsonObject> CaptureColours(Loaded loaded, ExportTally t)
    {
        var window = loaded.Window;
        var result = new Dictionary<string, JsonObject>(StringComparer.Ordinal);

        // 螢幕層的正向對照：這個畫面有任何一個畫色的資源鍵查不到，畫出來的顏色就不是這個專案的（坑 9）。
        // QuillNest 的 CalendarView 就是這樣：Tag="Active" 的觸發器把 Background 設成 {DynamicResource PrimaryButtonBrush}、
        // Foreground 設成 White，而那個筆刷在沙箱裡查不到 —— 白字留著、底色沒了，量出來是白疊白 1.00:1，
        // 55 個控制項一起變成憑空捏造的 finding。一個都不能留：挑哪些還能用就是在猜。
        if (loaded.DroppedColours.Count > 0)
        {
            t.ColourThemeless++;
            foreach (var id in VisualDescendants(window).Select(OwnerId).Where(x => x.Length > 0).Distinct(StringComparer.Ordinal))
            {
                t.ColourUnresolved++;
                result[id] = new JsonObject { ["state"] = "readFailed" };
            }
            return result;
        }

        var texts = VisualDescendants(window).OfType<TextBlock>()
            .Where(x => !string.IsNullOrWhiteSpace(x.Text)).ToList();
        if (texts.Count == 0) return result;

        var (lit, width) = UiaOracle.Host.Render(window);
        var height = width == 0 ? 0 : lit.Length / 4 / width;
        var boxes = texts.Select(x => Tight(window, x, width, height)).ToList();

        var was = texts.Select(x => x.Foreground).ToList();
        foreach (var x in texts) x.Foreground = Brushes.Transparent;
        UiaOracle.Host.Pump();
        var (hidden, _) = UiaOracle.Host.Render(window);
        var after = texts.Select(x => Tight(window, x, width, height)).ToList();
        for (var i = 0; i < texts.Count; i++) texts[i].Foreground = was[i];
        UiaOracle.Host.Pump();

        var inks = new List<Ink>();
        for (var i = 0; i < texts.Count; i++)
        {
            var text = texts[i];
            var owner = OwnerId(text);
            if (owner.Length == 0) { t.ColourUnowned++; continue; }
            if (boxes[i] is not { } box) { inks.Add(new Ink(owner, null, null, default, "not laid out")); continue; }
            // 版面在隱去文字之後跑掉了，取樣框就不是同一塊畫面。
            if (!box.Equals(after[i])) { inks.Add(new Ink(owner, null, null, box, "hiding the text moved it")); continue; }

            var background = OneColour(hidden, width, box);
            if (background is null) { inks.Add(new Ink(owner, null, null, box, "background is not one colour")); continue; }
            // 視窗在這一塊沒有畫底：字後面是什麼不在這張圖裡，不是「黑色」。
            if (background.Value.A != 255) { t.ColourSeeThrough++; inks.Add(new Ink(owner, null, null, box, "the window painted no background there")); continue; }

            if (text.Foreground is not SolidColorBrush brush) { inks.Add(new Ink(owner, null, null, box, "the foreground is not a solid colour")); continue; }
            var opacity = brush.Opacity;
            for (DependencyObject? o = text; o is not null; o = VisualTreeHelper.GetParent(o))
                if (o is UIElement u) opacity *= u.Opacity;
            var foreground = Over(brush.Color, background.Value, opacity);
            // 正向對照：算出來的這一組顏色要解釋得了畫面。亮的那一張、框裡的每一個像素都得落在
            // 「背景 → 前景」之間（反鋸齒就是這條線上的混色），而且要有一個像素真的靠到前景那一端。
            // 抓得到三件事，三件都是實查遇到的：
            //   * 彩色的 emoji（📅、⚙️）不是用 Foreground 畫的，顏色不在這條線上
            //   * 隔壁的字壓進這個框（框是會重疊的），它的顏色也不在這條線上
            //   * 字跟底一模一樣：那條線縮成一個點，什麼都驗不了
            // 最後那種是 QuillNest 的 55 個控制項：Tag="Active" 的觸發器把 Foreground 設成 White、
            // Background 設成 {DynamicResource PrimaryButtonBrush}，而那個筆刷在沙箱裡解析成 #00FFFFFF
            // （全透明），於是白字留著、底色沒了，量出來是白疊白 1.00:1。分不出「這個 App 真的這樣畫」
            // 跟「沙箱沒照 App 的樣子畫」，所以記未解析 —— 捏造 55 筆比漏報 1 筆糟。
            if (!Explains(lit, width, box, foreground, background.Value))
            {
                t.ColourUnexplained++;
                inks.Add(new Ink(owner, null, null, box, "the pair does not explain the picture"));
                continue;
            }
            inks.Add(new Ink(owner, foreground, background.Value, box, null));
        }

        foreach (var group in inks.GroupBy(k => k.Owner, StringComparer.Ordinal))
        {
            var box = group.Select(k => k.Box).FirstOrDefault(b => b.W > 0);
            var measured = group.Where(k => k.Why is null).ToList();
            var pairs = measured.Select(k => (k.Foreground, k.Background)).Distinct().ToList();

            JsonObject section;
            if (measured.Count != group.Count() || pairs.Count > 1)
            {
                // 同一個控制項裡的字講不同的話，或其中一段量不到：格式一個控制項只放一組值，
                // 挑一組就是在替別人做判斷。
                t.ColourDisagree += pairs.Count > 1 ? 1 : 0;
                // 只有「背景真的不是單一顏色」才叫 backgroundNotUniform。其餘的讀不到就是讀不到：
                // 把它們寫成 backgroundNotUniform 等於替別人說明一個我們沒查證的原因。
                var why = pairs.Count > 1 ? "runsDisagree"
                    : group.All(k => k.Why is "background is not one colour") ? "backgroundNotUniform"
                    : "readFailed";
                t.ColourUnresolved++;
                section = why == "readFailed"
                    ? new JsonObject { ["state"] = "readFailed" }
                    : Sampled(why, box);
            }
            else
            {
                t.ColourMeasured++;
                section = Sampled("measured", box);
                section["foreground"] = Hex(measured[0].Foreground!.Value);
                section["background"] = Hex(measured[0].Background!.Value);
            }
            result[group.Key] = section;
        }
        return result;

        static JsonObject Sampled(string state, (int X, int Y, int W, int H) box) => new()
        {
            ["state"] = state,
            ["composited"] = true,
            ["backgroundFromTextHiddenCapture"] = true,
            ["sample"] = new JsonObject { ["x"] = box.X, ["y"] = box.Y, ["width"] = box.W, ["height"] = box.H },
        };
    }

    /// <summary>
    /// 亮的那一張、框裡的每一個像素疊在量到的背景上之後，都要落在「背景 → 前景」之間，
    /// 而且要有一個像素靠到前景那一端。
    ///
    /// 字的像素在 RenderTargetBitmap 裡是**預乘過而且不滿 alpha** 的（實量：229×15 的一行字裡
    /// 有 932 個像素 alpha 不是 255，底色那一塊是 255）。所以要先疊回背景才比得了：
    /// 畫面上看到的 = 預乘值 + 背景 ×（1 − alpha）。少了這一步，一整行正常的字會被判成「解釋不了」。
    ///
    /// 一個通道一個通道看，不綁同一個混色比例：字緣每個通道的比例本來就可以不一樣。
    /// </summary>
    private static bool Explains(byte[] pixels, int width, (int X, int Y, int W, int H) box, Color fore, Color back)
    {
        // 字跟底一模一樣（或差在四捨五入之內）的時候不必另外擋：下面的 reached 只在某個通道
        // 差距到 24 以上才可能成立，所以那種畫面一定過不了，而且理由是對的 —— 沒有東西可以驗。
        const double Slack = 3;     // 四捨五入與 gamma
        var reached = false;
        for (var y = box.Y; y < box.Y + box.H; y++)
            for (var x = box.X; x < box.X + box.W; x++)
            {
                var i = (y * width + x) * 4;
                if (i + 3 >= pixels.Length) continue;
                var clear = 1 - pixels[i + 3] / 255.0;
                foreach (var (premultiplied, f, b) in (ReadOnlySpan<(byte, byte, byte)>)
                    [(pixels[i + 2], fore.R, back.R), (pixels[i + 1], fore.G, back.G), (pixels[i], fore.B, back.B)])
                {
                    var onScreen = premultiplied + b * clear;
                    if (onScreen < Math.Min(f, b) - Slack || onScreen > Math.Max(f, b) + Slack) return false;
                    if (Math.Abs(f - b) >= 24 && Math.Abs(onScreen - f) <= Math.Abs(f - b) / 4.0) reached = true;
                }
            }
        return reached;
    }

    /// <summary>框裡只有一種顏色就回它，不只一種回 null。</summary>
    private static Color? OneColour(byte[] pixels, int width, (int X, int Y, int W, int H) box)
    {
        int? first = null;
        for (var y = box.Y; y < box.Y + box.H; y++)
            for (var x = box.X; x < box.X + box.W; x++)
            {
                var i = (y * width + x) * 4;
                if (i + 3 >= pixels.Length) continue;
                var packed = pixels[i] | pixels[i + 1] << 8 | pixels[i + 2] << 16 | pixels[i + 3] << 24;
                if (first is null) first = packed;
                else if (first != packed) return null;
            }
        if (first is not { } only) return null;
        // Pbgra32：預乘過的 BGRA。A 是 255 的時候 B、G、R 就是原值。
        return Color.FromArgb((byte)(only >> 24 & 0xFF), (byte)(only >> 16 & 0xFF), (byte)(only >> 8 & 0xFF), (byte)(only & 0xFF));
    }

    /// <summary>把前景照 alpha 與不透明度合成到背景上。背景在這裡一定是不透明的。</summary>
    private static Color Over(Color front, Color back, double opacity)
    {
        var a = front.A / 255.0 * Math.Clamp(opacity, 0, 1);
        return Color.FromRgb(
            (byte)Math.Round(front.R * a + back.R * (1 - a)),
            (byte)Math.Round(front.G * a + back.G * (1 - a)),
            (byte)Math.Round(front.B * a + back.B * (1 - a)));
    }

    private static string Hex(Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

    /// <summary>最近一個有 AutomationId 的祖先。焦點落在範本零件上時也要算回控制項自己。</summary>
    private static string OwnerId(DependencyObject? o)
    {
        for (var n = 0; o is not null && n < 40; n++, o = VisualTreeHelper.GetParent(o) ?? LogicalTreeHelper.GetParent(o))
            if (AutomationProperties.GetAutomationId(o) is { Length: > 0 } id) return id;
        return "";
    }

    /// <summary>元素自己的框，不加邊距。</summary>
    private static (int X, int Y, int W, int H)? Tight(Window window, FrameworkElement element, int width, int height)
    {
        Rect bounds;
        try
        {
            var root = (Visual)VisualTreeHelper.GetChild(window, 0);
            bounds = element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
        }
        catch (Exception) { return null; }
        if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return null;

        var x0 = Math.Max(0, (int)Math.Ceiling(bounds.X));
        var y0 = Math.Max(0, (int)Math.Ceiling(bounds.Y));
        var x1 = Math.Min(width - 1, (int)bounds.Right - 1);
        var y1 = Math.Min(height - 1, (int)bounds.Bottom - 1);
        return x1 < x0 || y1 < y0 ? null : (x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }
}

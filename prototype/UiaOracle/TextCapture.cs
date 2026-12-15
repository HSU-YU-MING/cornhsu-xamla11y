// 畫面上的字，實際排版出來佔多寬、有沒有被切掉。
//
// 為什麼值得量：靜態掃描算的是「這段字照字型度量表應該多寬」，看不到「它在這個畫面上真的被排成什麼樣」。
// XamlFit 的畫面入口（xamlfit screen）早就寫好，但到今天沒有任何產出端寫過 text 那一段，
// 所以它一筆真資料都沒讀過。
//
// 實查過、反過來做就會說謊的四件事（固定案例 fixtures/text，期望在 facts/export-text.txt）：
//
//   1. 字型一定要帶到畫面上。Cleaner 原本把所有 *FontFamily 整個丟掉（註解寫「字型跟名稱無關」——
//      那在只匯出名稱的時候是對的）。實查：固定案例宣告 Segoe UI／Consolas／NoSuchFontFamily，
//      載進視窗之後全部是 Microsoft JhengHei UI，這台機器的系統預設。那樣量出來的每一筆寬度都是
//      錯字型的，而消費端會拿同一個錯字型重算、跟自己對上、然後說「放得下」。
//      現在家族名單帶過去，帶不過去的（路徑、pack://）記進 DroppedFonts，那個畫面整個不量。
//
//   2. 「被切掉」是觀測，不是推論。這一版 WPF 沒有 IsTextTrimmed 可以問（實查過，只有 TextTrimming）。
//      觀測的方式是：畫出來的 glyph run 字數加起來少於字串長度 —— 固定案例 cut 的 15 個字只畫了 8 個
//      （7 個字加一個省略號的字）。「需要的寬度 > 可用寬度」是另一件事，那是消費端要判的
//      （XamlFit 的坑 72：沒被切但比框還寬，照樣是 finding），不是匯出端該先替它判的。
//
//   3. 可用寬度不是元素自己的寬度，也不是版面配給它的槽。三種量法在固定案例上各自錯在不同格：
//        cut     自己 60 ✓   槽 345.6 ✗（那是面板的寬）  交集 60 ✓
//        narrow  自己 97.5 ✗（它溢出去了）  槽 60 ✓       交集 60 ✓
//      一路往上把每一層祖先的框交集起來，六個案例才全對。
//      ⚠ 高度走**同一趟**（availableHeight）。actualHeight 不是它的對應物 —— 那是文字自己的高度，
//      lineCount × 行高 恆等於它，所以相減永遠是 0。少了 availableHeight，消費端對換行的字
//      只能說「判不出來」（XamlFit 的 unverified-height），而「沒被切」完全不代表最後一行看得見。
//
//   4. 一個控制項只放一組字型值，所以字型不一樣的好幾段字、或一個控制項裡好幾個 TextBlock，
//      整段不量 —— 挑一組就是替別人做判斷（跟顏色那邊的 runsDisagree 同一條）。
//      而且 Inlines 拼出來的 TextBlock 的 .Text 是空字串（實查：固定案例 runs），
//      硬量會寫出「需要 0 像素」—— 那個控制項從此永遠放得下。
using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace UiaOracle;

internal static partial class WindowCheck
{
    /// <summary>一段 glyph run：WPF 真正拿去畫的家族、畫了幾個 UTF-16 字元、多寬、基線在哪。</summary>
    private sealed record Glyphs(string Family, int Chars, string Drawn, double Width, double Baseline);

    /// <summary>量不到的原因。Measured 以外都不寫 text 那一段（格式第 1.9 條：缺的那一段代表「沒量」）。</summary>
    private enum TextWhy { Measured, Several, Inlines, Tainted, NotDrawn, LineBreak, Disagree, Runs }

    /// <summary>每一個控制項的字量出來是什麼。只回量到的那些 —— 量不到的整段不寫，不寫空殼。</summary>
    private static Dictionary<string, JsonObject> CaptureText(Loaded loaded, ExportTally t)
    {
        var window = loaded.Window;
        var result = new Dictionary<string, JsonObject>(StringComparer.Ordinal);

        // 螢幕層的正向對照：這個畫面有任何一個字型宣告帶不過來，畫出來的字就可能是別的字型
        // （WPF 載不到會默默換一個）。分不出「專案真的用這個字型」跟「沙箱換了一個」，所以整個畫面不量。
        if (loaded.DroppedFonts.Count > 0)
        {
            t.TextFontless++;
            return result;
        }

        // 一個 owner 底下好幾個 TextBlock 的時候，兩段都不能要：格式一個控制項只放一組值。
        var byOwner = new Dictionary<string, List<TextBlock>>(StringComparer.Ordinal);
        foreach (var block in VisualDescendants(window).OfType<TextBlock>())
        {
            var owner = OwnerId(block);
            if (owner.Length == 0) { t.TextUnowned++; continue; }
            if (!byOwner.TryGetValue(owner, out var list)) byOwner[owner] = list = [];
            list.Add(block);
        }

        foreach (var (owner, blocks) in byOwner)
        {
            var (measured, why) = blocks.Count > 1 ? (null, TextWhy.Several) : Measure(loaded, owner, blocks[0]);
            switch (why)
            {
                case TextWhy.Measured: t.TextMeasured++; result[owner] = measured!; break;
                case TextWhy.Several: t.TextSeveral++; break;
                case TextWhy.Inlines: t.TextInlines++; break;
                case TextWhy.Tainted: t.TextTainted++; break;
                case TextWhy.NotDrawn: t.TextNotDrawn++; break;
                case TextWhy.LineBreak: t.TextLineBreaks++; break;
                case TextWhy.Disagree: t.TextDisagree++; break;
                case TextWhy.Runs: t.TextRuns++; break;
            }
        }
        return result;
    }

    private static (JsonObject? Measured, TextWhy Why) Measure(Loaded loaded, string owner, TextBlock block)
    {
        // 清理塞過字面值的，量到的是我們塞的字，不是這個專案的。
        if (loaded.Substituted.Contains(owner) || loaded.Tainted.Contains(owner)) return (null, TextWhy.Tainted);

        // Inlines 拼出來的 .Text 是空字串，而且一個控制項放不下好幾組字型值。
        if (block.Inlines.Count > 1 || (block.Inlines.Count == 1 && block.Inlines.FirstInline is not System.Windows.Documents.Run))
            return (null, TextWhy.Inlines);

        var text = block.Text;
        if (text.Length == 0) return (null, TextWhy.Inlines);
        // 格式的 singleLineText 放不下斷行。續行要用 continuation，這一版還沒做。
        if (text.Any(c => c is '\r' or '\n')) return (null, TextWhy.LineBreak);
        if (block.RenderSize.Width <= 0 || block.RenderSize.Height <= 0) return (null, TextWhy.NotDrawn);

        var runs = GlyphRuns(block).ToList();
        if (runs.Count == 0) return (null, TextWhy.NotDrawn);

        // 真正那一次渲染是用來觀測的：畫出來的字不等於整個字串，就是真的被切掉了。
        var clipped = string.Concat(runs.Select(r => r.Drawn)) != text;
        var lineCount = runs.Select(r => Math.Round(r.Baseline, 1)).Distinct().Count();

        // 但 resolvedFontRuns 要的是「哪個字型畫哪幾個字」，而且格式用程式碼要求它剛好切完整個字串
        // （ScreenSchema.CheckFontRuns）。被切掉的時候畫出來的 glyph 只有可見的前綴加一個省略號，
        // 而省略號不是字串裡的字 —— 從那一次讀就湊不滿。所以關掉裁切與換行再渲染一次，只從那一次
        // 讀家族與字數（寬度、行數、可用寬度都還是用真正那一次的）。跟顏色那邊「把字設成透明再拍一張」同一招。
        var fullRuns = runs;
        if (clipped || lineCount > 1)
        {
            var (wasTrim, wasWrap) = (block.TextTrimming, block.TextWrapping);
            block.TextTrimming = TextTrimming.None;
            block.TextWrapping = TextWrapping.NoWrap;
            UiaOracle.Host.Pump();
            fullRuns = [.. GlyphRuns(block)];
            (block.TextTrimming, block.TextWrapping) = (wasTrim, wasWrap);
            UiaOracle.Host.Pump();
        }
        // 湊不滿整個字串就不交：格式會擋，而湊數就是在替別人填答案。
        if (fullRuns.Sum(r => r.Chars) != text.Length) return (null, TextWhy.Runs);

        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch),
            block.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(block).PixelsPerDip);

        // 正向對照：沒被切、只有一行的時候，畫出來的 glyph 寬度加起來要跟算出來的需要寬度對得上
        // （實查六個案例都在 0.05 以內，連字型被默默替代的那一格也是 —— FormattedText 走同一條替代）。
        // 對不上表示這兩個量測不是在量同一件事，硬交出去就是交一個解釋不了畫面的數字。
        if (!clipped && lineCount == 1 && Math.Abs(runs.Sum(r => r.Width) - formatted.Width) > 1.0)
            return (null, TextWhy.Disagree);

        var resolved = new JsonArray();
        foreach (var run in fullRuns.Where(r => r.Chars > 0))
            resolved.Add(new JsonObject { ["family"] = run.Family, ["utf16Length"] = run.Chars });

        // 寬與高同一趟量（見 VisibleBox）。actualWidth 已經是「看得到多寬」，availableHeight 是它
        // 垂直的對應物 —— actualHeight 不是（那是文字自己的高度，lineCount × 行高 恆等於它）。
        var box = VisibleBox(block);

        return (new JsonObject
        {
            ["text"] = text,
            ["fontFamily"] = block.FontFamily.Source,
            ["fontSize"] = Round(block.FontSize),
            ["fontWeight"] = block.FontWeight.ToOpenTypeWeight(),
            ["resolvedFontRuns"] = resolved,
            ["requiredWidth"] = Round(formatted.Width),
            ["actualWidth"] = Round(box.Width),
            ["actualHeight"] = Round(block.ActualHeight),
            ["availableHeight"] = Round(box.Height),
            ["lineCount"] = lineCount,
            ["clipped"] = clipped,
        }, TextWhy.Measured);
    }

    private static double Round(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// 一路往上，把每一層祖先的框交集起來：螢幕上這段字真正看得到多寬、多高。
    /// 不用元素自己的尺寸（它可以溢出框外）、也不用版面配給它的槽（那是面板的尺寸），見檔頭第 3 點。
    ///
    /// ⚠ 寬與高一定要走**同一趟**。分兩個函式各走一次的話，兩個數字可以悄悄建立在不同的祖先集合上，
    ///   而那種不一致沒有任何東西會紅 —— 消費端拿這兩個數字判同一段字，它們必須講同一個畫面。
    /// </summary>
    private static (double Width, double Height) VisibleBox(FrameworkElement element)
    {
        var width = element.RenderSize.Width;
        var height = element.RenderSize.Height;
        for (DependencyObject? o = VisualTreeHelper.GetParent(element); o is not null; o = VisualTreeHelper.GetParent(o))
        {
            if (o is not FrameworkElement ancestor) continue;
            var there = element.TransformToAncestor(ancestor).TransformBounds(new Rect(element.RenderSize));
            there.Intersect(new Rect(ancestor.RenderSize));
            if (there.IsEmpty) return (0, 0);
            width = Math.Min(width, there.Width);
            height = Math.Min(height, there.Height);
            if (ancestor is Window) break;
        }
        return (width, height);
    }

    /// <summary>元素自己畫出來的 glyph run：那是 WPF 真正拿去畫的字型，不是宣告的那個。</summary>
    private static IEnumerable<Glyphs> GlyphRuns(Visual visual)
    {
        var drawing = VisualTreeHelper.GetDrawing(visual);
        return drawing is null ? [] : Walk(drawing);

        static IEnumerable<Glyphs> Walk(Drawing drawing)
        {
            switch (drawing)
            {
                case DrawingGroup group:
                    foreach (var child in group.Children)
                        foreach (var run in Walk(child)) yield return run;
                    break;
                case GlyphRunDrawing { GlyphRun: { } run }:
                    var face = run.GlyphTypeface;
                    var family = face?.FamilyNames.TryGetValue(CultureInfo.GetCultureInfo("en-us"), out var en) == true
                        ? en
                        : face?.FamilyNames.Values.FirstOrDefault() ?? "(unknown)";
                    yield return new Glyphs(family, run.Characters?.Count ?? 0,
                        run.Characters is null ? "" : new string([.. run.Characters]),
                        run.AdvanceWidths?.Sum() ?? 0, run.BaselineOrigin.Y);
                    break;
            }
        }
    }
}

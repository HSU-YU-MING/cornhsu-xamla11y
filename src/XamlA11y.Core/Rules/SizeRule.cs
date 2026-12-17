using System.Globalization;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// small-target：點擊範圍小於 24×24（WCAG 2.5.8）。
///
/// 只判**作者自己設的**大小：沒設的是平台預設，2.5.8 有「使用者代理決定」的例外（WPF 預設的 Button 本來就約 20 高）。
/// 間距例外要知道鄰居在哪：只有在同一個 StackPanel／WrapPanel／ToolBar 裡緊鄰另一個可點的元素、算得出距離時才報；
/// 其餘說不知道（不進分母 —— 靜態不可能知道鄰居的位置）。
/// </summary>
internal static class SizeRule
{
    private const double Min = 24;

    internal static readonly HashSet<string> Targets = new(StringComparer.Ordinal)
    { "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "ComboBox", "TextBox", "PasswordBox" };

    public static void Check(Context ctx, XamlDoc doc, XElement e, bool winUi = false)
    {
        if (ControlOf(ctx, e, winUi) is not { } control || !Targets.Contains(control) || e.Parent is null) return;

        // ⚠ WinUI：**只判量過默認最小尺寸的那幾種。** 這一道跟名稱那支的
        //   WinUi.Measured 是同一個理由（憲法第 3 條），但量的是另一件事：
        //   名稱那張表回答「名稱從哪來」，這張回答「明寫的尺寸會不會被主題撞大」。
        if (winUi && !WinUi.SizeMeasured.Contains(control))
        {
            ctx.Blocked(Checks.TargetSize, e, "a WinUI control whose default minimum size no oracle probe has measured yet", control);
            return;
        }

        var w = Bound(ctx, e, horizontal: true, winUi);
        var h = Bound(ctx, e, horizontal: false, winUi);
        if (w is null && h is null) return;                    // 大小沒設：平台預設，不是候選
        if (!(w < Min) && !(h < Min))
        {
            // 上界夠大不等於真的夠大：兩個方向都確定至少 24 才算沒問題
            if (AtLeast(ctx, e, true, winUi) && AtLeast(ctx, e, false, winUi)) ctx.Pass(Checks.TargetSize, e);
            else ctx.NotJudged(Checks.TargetSize, e, "only part of its size is set in the XAML");
            return;
        }

        if (Context.ControlTemplateOf(e) is not null) { ctx.NotJudged(Checks.TargetSize, e, "a template part"); return; }
        if (Scaled(e)) { ctx.NotJudged(Checks.TargetSize, e, "it is inside a Viewbox or has a transform"); return; }

        var (panel, horizontal) = PanelOf(ctx, e);
        if (panel is null) { ctx.NotJudged(Checks.TargetSize, e, "its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)"); return; }

        var size = horizontal ? w : h;
        if (size is not { } own || own >= Min) { ctx.NotJudged(Checks.TargetSize, e, "its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)"); return; }

        foreach (var (neighbour, before) in Neighbours(e))
        {
            if (ControlOf(ctx, neighbour, winUi) is not { } nc || !(Targets.Contains(nc) || nc is "Hyperlink" or "Slider")) continue;
            if (Margin(ctx, e) is not { } mine || Margin(ctx, neighbour) is not { } theirs) continue;
            var gap = horizontal
                ? before ? mine.Left + theirs.Right : mine.Right + theirs.Left
                : before ? mine.Top + theirs.Bottom : mine.Bottom + theirs.Top;

            var nw = Bound(ctx, neighbour, true, winUi);
            var nh = Bound(ctx, neighbour, false, winUi);
            var nAlong = horizontal ? nw : nh;
            var small = nw < Min || nh < Min;

            // 24 px 的圓：跟鄰居本身（一般大小）或鄰居的圓（也太小）碰到就沒有間距例外
            var edge = own / 2 + gap;
            var tooClose = edge < Min / 2 || (small && nAlong is { } na && edge + na / 2 < Min);
            if (!tooClose) continue;

            var axis = horizontal ? "wide" : "high";
            ctx.Report(Kinds.SmallTarget, e,
                string.Create(CultureInfo.InvariantCulture, $"<{e.Name.LocalName}> is {own:0.#} DIP {axis} and {Math.Max(0, gap):0.#} DIP away from <{neighbour.Name.LocalName}>{NameOf(neighbour)}; targets under 24 need more space around them"));
            return;
        }
        ctx.NotJudged(Checks.TargetSize, e, "its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)");
    }

    /// <summary>這個方向確定至少 24：明寫的大小（沒被 Max 夾小）或 Min，而且不在更小的固定格子裡。</summary>
    private static bool AtLeast(Context ctx, XElement e, bool horizontal, bool winUi = false)
    {
        var styles = ctx.Project.Styles;
        double? Read(string p) => styles.Resolve(e, p) is { IsValue: true, Value: { } v } && Number(v) is { } n ? n : null;
        bool Unreadable(string p) => styles.Resolve(e, p) is var r && (r.IsUnreadable || (r.IsValue && Markup.IsMarkup(r.Value)));
        var (sizeName, minName, maxName) = horizontal ? ("Width", "MinWidth", "MaxWidth") : ("Height", "MinHeight", "MaxHeight");
        var low = Read(minName) ?? 0;
        if (Read(sizeName) is { } size && !Unreadable(maxName)) low = Math.Max(low, Math.Min(size, Read(maxName) ?? double.PositiveInfinity));
        // ⚠⚠ **下限越過 24 的時候，格子卡不住它。** 量過：10 寬的格子裡寫
        //   `Width="20"` 的 CheckBox，排出來是 **120x32**（`size|P_SzGridCheckBox`）—— 它溢出格子，
        //   不是被格子壓回去。所以下限到位的時候要把 Slot 那一項跳掉，
        //   不然會回「它的尺寸只有一半寫在 XAML 裡」—— 而我們兩個方向都知道。
        // ⚠ 順手量到、**刻意沒有拿來改 `Slot`** 的一件事：同一個格子裡
        //   `Width="20"` 的 Button 排出來也是 **20**（`size|P_SzGridButton`），
        //   所以「格子會把明寫的大小卡成上界」這句話在 WinUI 上本身就站不住。
        //   那是 `Slot` 全域的行為、WPF 那條路也在用，動它會搬整份語料基準，
        //   而且 WPF 那邊沒有量過 —— 一支探針不夠改兩個框架共用的那一段。見「沒做的、知道的」。
        if (Floor(ctx, e, horizontal, winUi) is { } floor)
        {
            low = Math.Max(low, floor);
            if (low >= Min) return true;
        }

        return low >= Min && !(Slot(ctx, e, horizontal) < Min);
    }

    private static string NameOf(XElement e) => Markup.NameOf(e) is { } n ? $" '{n}'" : "";

    /// <summary>
    /// 這個方向上的大小上界：明寫的 Width／Height（被 Min 撐大、被 Max 夾住），以及放進固定大小的 Grid 格子。
    /// 沒有明寫、也不在固定格子裡 → null。讀不出來 → null（不猜）。
    /// </summary>
    internal static double? Bound(Context ctx, XElement e, bool horizontal, bool winUi = false)
    {
        var styles = ctx.Project.Styles;
        double? Read(string p) => styles.Resolve(e, p) is { IsValue: true, Value: { } v } && Number(v) is { } n ? n : null;
        bool Unreadable(string p) => styles.Resolve(e, p) is { } r && (r.IsUnreadable || (r.IsValue && Markup.IsMarkup(r.Value)));

        var (sizeName, minName, maxName) = horizontal ? ("Width", "MinWidth", "MaxWidth") : ("Height", "MinHeight", "MaxHeight");
        if (Unreadable(minName) || Unreadable(sizeName) && !double.IsNaN(Read(sizeName) ?? double.NaN)) return null;
        var min = Read(minName) ?? 0;
        double? bound = Read(sizeName);
        if (Read(maxName) is { } max) bound = bound is { } b ? Math.Min(b, max) : max;
        if (bound is { } v2) bound = Math.Max(v2, min);

        if (Slot(ctx, e, horizontal) is { } slot) bound = bound is { } b2 ? Math.Min(b2, slot) : slot;

        // ⚠⚠ **下限要擺在 Slot 之後。** 格子是上界（Math.Min），主題的最小尺寸是下界；
        //   Grid 預設不裁切，所以被撞到 120 寬的 CheckBox 會溢出 10 寬的格子，
        //   而不是被格子壓回去。先做下限再做上界的話，這種位置會回到 10，就是假紅燈。
        // ⚠ **沒設大小的仍然不是候選**：bound 是 null 就留 null。把下限填進去的話，
        //   每一個沒寫尺寸的 CheckBox 都會變成候選，而「沒設 = 平台預設」正是
        //   WCAG 2.5.8 的例外（這条規則的全部前提）。
        if (bound is { } b3 && Floor(ctx, e, horizontal, winUi) is { } floor) bound = Math.Max(b3, floor);
        return bound;
    }

    /// <summary>
    /// WinUI 預設樣式撐大的下限（實量，見 <see cref="WinUi.ThemeMinimum"/>）。WPF 沒有這種東西。
    ///
    /// ⚠⚠ **專案自己寫了 `MinWidth`／`MinHeight` 就沒有下限。** 那是**本地值贏過樣式 Setter**，
    /// 而主題的最小尺寸就是預設樣式的一個 Setter。量過：
    /// `<CheckBox Width="20" Height="20" MinWidth="32" MinHeight="26"/>` 排出來是
    /// **32x26**，不是 120x32（`size|P_SzMinCheckBox`）。
    ///
    /// ⚠ **沒有這一道的話錯的方向是假綠燈**：`<CheckBox Width="20" MinWidth="16"/>` 會被算成
    /// 120 寬而 Pass，實際上排出來是 20 —— 該進候選的反而拿到通過證明。
    /// 語料裡真的有寫 `MinWidth` 的（nugetpe 的 `TreeViewItem.xaml:124` 寫 `MinWidth="32"`），
    /// 只是它 32 ≥ 24，兩種算法都 Pass，所以**那一筆看不出這個錯**。
    ///
    /// ⚠ 讀不出來（`Unreadable`）的時候照樣套下限：`Bound` 碰到讀不出來的 `MinWidth` 早就回 null 了，
    /// 走不到這裡；`AtLeast` 那條路讀不出來就是 0，而下限只會把它往上抬 —— 抬過頭的風險
    /// 由上面那一道擋著（專案真的寫了就看得到）。
    /// </summary>
    private static double? Floor(Context ctx, XElement e, bool horizontal, bool winUi)
    {
        if (!winUi || WinUi.ThemeMinimum(e.Name.LocalName) is not { } m) return null;
        var minName = horizontal ? "MinWidth" : "MinHeight";
        if (ctx.Project.Styles.Resolve(e, minName) is { IsValue: true, Value: { } v } && Number(v) is not null) return null;
        return horizontal ? m.Width : m.Height;
    }

    private static string? ControlOf(Context ctx, XElement e, bool winUi) =>
        winUi ? e.Name.LocalName : ctx.Project.BaseOf(e);

    /// <summary>放在固定大小的 Grid 格子裡（單格）：那一格的大小扣掉自己的 Margin。</summary>
    private static double? Slot(Context ctx, XElement e, bool horizontal)
    {
        if (e.Parent is not { } grid || grid.Name.LocalName != "Grid") return null;
        var (defs, def, index, span, size) = horizontal
            ? ("ColumnDefinitions", "ColumnDefinition", "Grid.Column", "Grid.ColumnSpan", "Width")
            : ("RowDefinitions", "RowDefinition", "Grid.Row", "Grid.RowSpan", "Height");
        var list = grid.Elements().FirstOrDefault(x => x.Name.LocalName == "Grid." + defs)?.Elements().Where(x => x.Name.LocalName == def).ToList();
        if (list is null || list.Count == 0) return null;
        if (e.Attribute(span) is not null) return null;
        if (!int.TryParse((string?)e.Attribute(index) ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) || i < 0) return null;
        i = Math.Min(i, list.Count - 1);
        if (Number((string?)list[i].Attribute(size)) is not { } cell || Margin(ctx, e) is not { } m) return null;
        return Math.Max(0, cell - (horizontal ? m.Left + m.Right : m.Top + m.Bottom));
    }

    private static (XElement? Panel, bool Horizontal) PanelOf(Context ctx, XElement e)
    {
        if (e.Parent is not { } p || Markup.IsPropertyElement(p)) return (null, false);
        return p.Name.LocalName switch
        {
            "StackPanel" => ctx.Project.Styles.Resolve(p, "Orientation") is { IsValue: true, Value: "Horizontal" } ? (p, true)
                : ctx.Project.Styles.Resolve(p, "Orientation").IsUnreadable ? (null, false) : (p, false),
            "WrapPanel" => ctx.Project.Styles.Resolve(p, "Orientation").IsSet || ctx.Project.Styles.Resolve(p, "ItemWidth").IsSet ? (null, false) : (p, true),
            "ToolBar" => p.Attribute("Orientation") is null && !p.Ancestors().Any(a => (string?)a.Attribute("Orientation") == "Vertical") ? (p, true) : (null, false),
            _ => (null, false),
        };
    }

    /// <summary>緊鄰的兄弟（文件順序就是排列順序）。收合的跳過。</summary>
    private static IEnumerable<(XElement Element, bool Before)> Neighbours(XElement e)
    {
        static bool Visual(XElement x) => !Markup.IsPropertyElement(x) && (string?)x.Attribute("Visibility") is not "Collapsed";
        if (e.ElementsBeforeSelf().LastOrDefault(Visual) is { } prev) yield return (prev, true);
        if (e.ElementsAfterSelf().FirstOrDefault(Visual) is { } next) yield return (next, false);
    }

    private static bool Scaled(XElement e) =>
        e.AncestorsAndSelf().Any(a => a.Name.LocalName == "Viewbox" || a.Attribute("LayoutTransform") is not null || a.Attribute("RenderTransform") is not null
                                      || a.Elements().Any(c => c.Name.LocalName.EndsWith(".LayoutTransform", StringComparison.Ordinal) || c.Name.LocalName.EndsWith(".RenderTransform", StringComparison.Ordinal)));

    internal readonly record struct Thickness(double Left, double Top, double Right, double Bottom);

    internal static Thickness? Margin(Context ctx, XElement e)
    {
        var r = ctx.Project.Styles.Resolve(e, "Margin");
        if (!r.IsSet) return default(Thickness);
        if (!r.IsValue || r.Value is not { } v || Markup.IsMarkup(v)) return null;
        var parts = v.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var n = new double[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (Number(parts[i]) is not { } d) return null;
            n[i] = d;
        }
        return n.Length switch
        {
            1 => new Thickness(n[0], n[0], n[0], n[0]),
            2 => new Thickness(n[0], n[1], n[0], n[1]),
            4 => new Thickness(n[0], n[1], n[2], n[3]),
            _ => null,
        };
    }

    /// <summary>「24」「24px」「0.25in」；Auto、星號 → null。</summary>
    internal static double? Number(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var t = raw.Trim().ToLowerInvariant();
        var factor = 1.0;
        foreach (var (unit, f) in (ReadOnlySpan<(string, double)>)[("px", 1), ("in", 96), ("cm", 96 / 2.54), ("pt", 96 / 72.0)])
            if (t.EndsWith(unit, StringComparison.Ordinal)) { t = t[..^2].Trim(); factor = f; break; }
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d) ? d * factor : null;
    }
}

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

    /// <summary>
    /// 這一份檔是哪個框架的。幾個框架的差別只有三件：型別名從哪裡讀、主題會不會撐大明寫的大小（<see cref="Floor"/>）、
    /// 以及屬性值從哪裡讀 —— Avalonia 的檔**只讀本地值**：WPF 的樣式索引不認得 Avalonia 的選擇器樣式，
    /// 拿它去解會把混用 repo 裡 WPF 的隱含樣式套到 Avalonia 的元素上。專案的 Avalonia 樣式可能設的屬性一律讀不準，
    /// 主題、密度、範本與 ControlTheme 由 <see cref="AvaloniaNameRule.SizeGate"/> 擋（AvaloniaOracle 第三輪量的）。
    /// ⚠ .NET MAUI（第四個）一樣只讀本地值（<see cref="MauiNameRule.SizeValue"/>，屬性名是 *Request），
    /// 下限是 <see cref="MauiNames.ThemeMinimum"/>（MauiOracle 的 Measure.xaml，facts/maui-measure.txt 的 size| 列，只量了 Windows）。
    /// </summary>
    internal enum Fw { Wpf, WinUi, Avalonia, Maui }

    private static Resolved Get(Context ctx, XElement e, string property, Fw fw) => fw switch
    {
        Fw.Avalonia => AvaloniaNameRule.SizeValue(ctx, e, property),
        Fw.Maui => MauiNameRule.SizeValue(ctx, e, property),
        _ => ctx.Project.Styles.Resolve(e, property),
    };

    /// <summary>候選的型別：MAUI 用自己量過的那張（Button、Entry、Picker…），其餘三個框架共用 <see cref="Targets"/>。</summary>
    private static bool IsTarget(string control, Fw fw) => fw == Fw.Maui ? MauiNames.SizeTargets.Contains(control) : Targets.Contains(control);

    internal static readonly HashSet<string> Targets = new(StringComparer.Ordinal)
    { "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "ComboBox", "TextBox", "PasswordBox" };

    public static void Check(Context ctx, XamlDoc doc, XElement e, Fw fw = Fw.Wpf)
    {
        if (ControlOf(ctx, e, fw) is not { } control || !IsTarget(control, fw) || e.Parent is null) return;

        // ⚠ WinUI：**只判量過默認最小尺寸的那幾種。** 這一道跟名稱那支的
        //   WinUi.Measured 是同一個理由（憲法第 3 條），但量的是另一件事：
        //   名稱那張表回答「名稱從哪來」，這張回答「明寫的尺寸會不會被主題撞大」。
        if (fw == Fw.WinUi && !WinUi.SizeMeasured.Contains(control))
        {
            ctx.Blocked(Checks.TargetSize, e, "a WinUI control whose default minimum size no oracle probe has measured yet", control);
            return;
        }

        var w = Bound(ctx, e, horizontal: true, fw);
        var h = Bound(ctx, e, horizontal: false, fw);
        if (w is null && h is null) return;                    // 大小沒設：平台預設，不是候選

        // Avalonia：主題、密度、範本、專案自己的 ControlTheme（量的是 FluentTheme 的預設）
        if (fw == Fw.Avalonia && AvaloniaNameRule.SizeGate(ctx, doc.File, e) is { } gate)
        {
            if (gate.Blocked) ctx.Blocked(Checks.TargetSize, e, gate.Why);
            else ctx.NotJudged(Checks.TargetSize, e, gate.Why);
            return;
        }
        // MAUI：範本與樣式裡的、自己換 ControlTemplate 的（量的是預設的外觀）
        if (fw == Fw.Maui && MauiNameRule.SizeGate(e) is { } mauiGate)
        {
            if (mauiGate.Blocked) ctx.Blocked(Checks.TargetSize, e, mauiGate.Why);
            else ctx.NotJudged(Checks.TargetSize, e, mauiGate.Why);
            return;
        }
        if (!(w < Min) && !(h < Min))
        {
            // 上界夠大不等於真的夠大：兩個方向都確定至少 24 才算沒問題
            if (AtLeast(ctx, e, true, fw) && AtLeast(ctx, e, false, fw)) ctx.Pass(Checks.TargetSize, e);
            else ctx.NotJudged(Checks.TargetSize, e, "only part of its size is set in the XAML");
            return;
        }

        if (Context.ControlTemplateOf(e) is not null) { ctx.NotJudged(Checks.TargetSize, e, "a template part"); return; }
        if (Scaled(e) || (fw == Fw.Maui && MauiNameRule.Transformed(e))) { ctx.NotJudged(Checks.TargetSize, e, "it is inside a Viewbox or has a transform"); return; }

        var (panel, horizontal, spacing) = PanelOf(ctx, e, fw);
        if (panel is null) { ctx.NotJudged(Checks.TargetSize, e, "its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)"); return; }

        var size = horizontal ? w : h;
        if (size is not { } own || own >= Min) { ctx.NotJudged(Checks.TargetSize, e, "its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)"); return; }

        foreach (var (neighbour, before) in Neighbours(e))
        {
            if (ControlOf(ctx, neighbour, fw) is not { } nc || !(IsTarget(nc, fw) || nc is "Hyperlink" or "Slider")) continue;
            if (Margin(ctx, e, fw) is not { } mine || Margin(ctx, neighbour, fw) is not { } theirs) continue;
            // Avalonia 的 StackPanel 有 Spacing：兄弟之間多出來的那一段（WPF／WinUI 是 0）
            var gap = spacing + (horizontal
                ? before ? mine.Left + theirs.Right : mine.Right + theirs.Left
                : before ? mine.Top + theirs.Bottom : mine.Bottom + theirs.Top);

            var nw = Bound(ctx, neighbour, true, fw);
            var nh = Bound(ctx, neighbour, false, fw);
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
    private static bool AtLeast(Context ctx, XElement e, bool horizontal, Fw fw = Fw.Wpf)
    {
        double? Read(string p) => Get(ctx, e, p, fw) is { IsValue: true, Value: { } v } && Number(v) is { } n ? n : null;
        bool Unreadable(string p) => Get(ctx, e, p, fw) is var r && (r.IsUnreadable || (r.IsValue && Markup.IsMarkup(r.Value)));
        var (sizeName, minName, maxName) = horizontal ? ("Width", "MinWidth", "MaxWidth") : ("Height", "MinHeight", "MaxHeight");
        var low = Read(minName) ?? 0;
        if (Read(sizeName) is { } size && !Unreadable(maxName)) low = Math.Max(low, Math.Min(size, Read(maxName) ?? double.PositiveInfinity));
        // ⚠⚠ **下限先抬、格子後裁**（2026-12-24 四個框架各量一次「點不點得到」，不只量 ActualWidth）：
        //   WPF 與 WinUI：固定大小的格子**裁掉**超出去的那一段 —— 10 寬格子裡 Width=20 的 Button 只點得到 10，
        //     WinUI 被主題撐到 120 的 CheckBox 也只點得到 10，而 ActualWidth 照樣報 20／120。
        //     第八輪只量 ActualWidth，於是寫成「格子卡不住下限」、讓這裡下限到位就直接回 true —— 那是假綠燈。
        //   MAUI：格子不裁明寫的大小，但小格子裡主題的下限撐不開（EffectiveFloor）。Avalonia：完全不裁（Slot 回 null）。
        //   真值：UiaOracle grid-slot、WinUiOracle／MauiOracle 的 *_GRIDHITS、AvaloniaOracle --grid-hits，凍在各自的 facts/*grid-hits*。
        if (EffectiveFloor(ctx, e, horizontal, fw) is { } floor) low = Math.Max(low, floor);
        return low >= Min && !(Slot(ctx, e, horizontal, fw) < Min);
    }

    private static string NameOf(XElement e) => Markup.NameOf(e) is { } n ? $" '{n}'" : "";

    /// <summary>
    /// 這個方向上的大小上界：明寫的 Width／Height（被 Min 撐大、被 Max 夾住），以及放進固定大小的 Grid 格子。
    /// 沒有明寫、也不在固定格子裡 → null。讀不出來 → null（不猜）。
    /// </summary>
    internal static double? Bound(Context ctx, XElement e, bool horizontal, Fw fw = Fw.Wpf)
    {
        double? Read(string p) => Get(ctx, e, p, fw) is { IsValue: true, Value: { } v } && Number(v) is { } n ? n : null;
        bool Unreadable(string p) => Get(ctx, e, p, fw) is { } r && (r.IsUnreadable || (r.IsValue && Markup.IsMarkup(r.Value)));

        var (sizeName, minName, maxName) = horizontal ? ("Width", "MinWidth", "MaxWidth") : ("Height", "MinHeight", "MaxHeight");
        if (Unreadable(minName) || Unreadable(sizeName) && !double.IsNaN(Read(sizeName) ?? double.NaN)) return null;
        var min = Read(minName) ?? 0;
        double? bound = Read(sizeName);
        if (Read(maxName) is { } max) bound = bound is { } b ? Math.Min(b, max) : max;
        if (bound is { } v2) bound = Math.Max(v2, min);

        // ⚠⚠ **下限先抬、格子後裁**（理由與量測見 AtLeast）。第八輪寫的是反過來（「下限要擺在 Slot 之後」），
        //   依據是 ActualWidth 量到 120 —— 但 10 寬的格子把它裁到只點得到 10。先套下限再套上界才對。
        // ⚠ **沒設大小的仍然不是候選**：bound 是 null 就不套下限。把下限填進去的話，
        //   每一個沒寫尺寸的 CheckBox 都會變成候選，而「沒設 = 平台預設」正是
        //   WCAG 2.5.8 的例外（這條規則的全部前提）。沒寫大小、放進固定格子的照舊以格子為上界。
        if (bound is { } b3 && EffectiveFloor(ctx, e, horizontal, fw) is { } floor) bound = Math.Max(b3, floor);
        if (Slot(ctx, e, horizontal, fw) is { } slot) bound = bound is { } b2 ? Math.Min(b2, slot) : slot;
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
    private static double? Floor(Context ctx, XElement e, bool horizontal, Fw fw)
    {
        var theme = fw switch
        {
            Fw.WinUi => WinUi.ThemeMinimum(e.Name.LocalName),
            Fw.Avalonia => AvaloniaNames.ThemeMinimum(e.Name.LocalName, AvaloniaNameRule.ThemeOf(ctx, e)),
            Fw.Maui => MauiNames.ThemeMinimum(e.Name.LocalName),
            _ => null,
        };
        if (theme is not { } m) return null;
        var minName = horizontal ? "MinWidth" : "MinHeight";
        // ⚠ Avalonia：樣式可能設 Min*（讀不準）也不套 —— 套了會把可能被樣式壓回 0 的下限當成事實（假綠燈）
        // MAUI 同一條：樣式可能設 Minimum*Request 就不套（量到本地的 Minimum*Request 贏過下限，SzMin_*）
        if (fw is Fw.Avalonia or Fw.Maui && Get(ctx, e, minName, fw).IsSet) return null;
        if (Get(ctx, e, minName, fw) is { IsValue: true, Value: { } v } && Number(v) is not null) return null;
        return horizontal ? m.Width : m.Height;
    }

    private static string? ControlOf(Context ctx, XElement e, Fw fw) => fw switch
    {
        Fw.Wpf => ctx.Project.BaseOf(e),
        // Avalonia：只認 Avalonia 命名空間的（別的命名空間的同名控制項不是量過的那一個）；設計期預覽執行時不存在
        Fw.Avalonia => e.Name.Namespace == AvaloniaNames.Namespace
                       && !e.Ancestors().Any(a => a.Name.LocalName.StartsWith("Design.", StringComparison.Ordinal))
            ? e.Name.LocalName : null,
        // MAUI：只認 MAUI 命名空間的
        Fw.Maui => e.Name.Namespace == MauiNames.Ns ? e.Name.LocalName : null,
        _ => e.Name.LocalName,
    };

    /// <summary>
    /// 主題的下限，MAUI 再被固定格子卡住：max(明寫, min(下限, 格子))。量到（MauiOracle 的 MAUIORACLE_GRIDHITS）：
    /// WidthRequest=20 的 CheckBox／RadioButton／Entry 擺在 10 寬的格子裡只點得到 20（ActualWidth 照樣 120／64），
    /// 擺在 200 寬的格子裡下限照撐。介於中間的格子沒量過，照這個式子算。
    /// </summary>
    private static double? EffectiveFloor(Context ctx, XElement e, bool horizontal, Fw fw)
    {
        if (Floor(ctx, e, horizontal, fw) is not { } floor) return null;
        return fw == Fw.Maui && Cell(ctx, e, horizontal, fw) is { } cell ? Math.Min(floor, cell) : floor;
    }

    /// <summary>
    /// 格子當上界（裁掉超出去的那一段）：WPF 與 WinUI。
    /// ⚠ Avalonia 量到不裁（10 寬的格子裡 30 寬的 Button 整段點得到），MAUI 量到不裁明寫的大小 —— 兩個都不當上界。
    /// </summary>
    private static double? Slot(Context ctx, XElement e, bool horizontal, Fw fw) =>
        fw is Fw.Avalonia or Fw.Maui ? null : Cell(ctx, e, horizontal, fw);

    /// <summary>放在固定大小的 Grid 格子裡（單格）：那一格的大小扣掉自己的 Margin。MAUI 也收屬性寫法（<c>ColumnDefinitions="10,*"</c>）。</summary>
    private static double? Cell(Context ctx, XElement e, bool horizontal, Fw fw)
    {
        if (e.Parent is not { } grid || grid.Name.LocalName != "Grid") return null;
        var (defs, def, index, span, size) = horizontal
            ? ("ColumnDefinitions", "ColumnDefinition", "Grid.Column", "Grid.ColumnSpan", "Width")
            : ("RowDefinitions", "RowDefinition", "Grid.Row", "Grid.RowSpan", "Height");
        var list = Markup.PropertyChildren(grid).FirstOrDefault(x => x.Name.LocalName == "Grid." + defs)?.Elements().Where(x => x.Name.LocalName == def).Select(x => (string?)x.Attribute(size)).ToList();
        if (list is null && fw == Fw.Maui && (string?)grid.Attribute(defs) is { } text) list = text.Split(',').Select(x => (string?)x.Trim()).ToList();
        if (list is null || list.Count == 0) return null;
        if (e.Attribute(span) is not null) return null;
        if (!int.TryParse((string?)e.Attribute(index) ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) || i < 0) return null;
        i = Math.Min(i, list.Count - 1);
        if (Number(list[i]) is not { } cell || Margin(ctx, e, fw) is not { } m) return null;
        return Math.Max(0, cell - (horizontal ? m.Left + m.Right : m.Top + m.Bottom));
    }

    /// <summary>
    /// 排得出鄰居位置的面板、沿哪個方向排、兄弟之間多出來的間距。
    /// ⚠ Avalonia 的 StackPanel 有 <c>Spacing</c>（WPF 沒有）：讀得出來就加進間距，讀不出來（綁定、資源）就說不知道 ——
    ///   當成 0 的話，寫了 <c>Spacing="8"</c> 的一排小按鈕會被報成擠在一起（假紅燈）。
    ///   WrapPanel 的 <c>ItemSpacing</c>／<c>LineSpacing</c> 同一個理由，有寫就不判。
    /// </summary>
    private static (XElement? Panel, bool Horizontal, double Spacing) PanelOf(Context ctx, XElement e, Fw fw)
    {
        if (e.Parent is not { } p || Markup.IsPropertyElement(p)) return (null, false, 0);
        double spacing = 0;
        if (fw == Fw.Avalonia && p.Name.LocalName is "StackPanel" && Get(ctx, p, "Spacing", fw) is { IsSet: true } sp)
        {
            if (sp is not { IsValue: true, Value: { } sv } || Number(sv) is not { } n) return (null, false, 0);
            spacing = n;
        }
        // MAUI 的 StackLayout 家族也有 Spacing（量到預設 0、寫了就加進去：pos|Gap_HmB）
        if (fw == Fw.Maui && p.Name.LocalName is "StackLayout" or "HorizontalStackLayout" or "VerticalStackLayout" && Get(ctx, p, "Spacing", fw) is { IsSet: true } msp)
        {
            if (msp is not { IsValue: true, Value: { } mv } || Number(mv) is not { } mn) return (null, false, 0);
            spacing = mn;
        }
        if (fw == Fw.Maui)
        {
            // 量過的三種：StackLayout（預設直排）、HorizontalStackLayout、VerticalStackLayout。FlexLayout 會換方向、換行，不算
            var mauiPanel = p.Name.Namespace != MauiNames.Ns ? ((XElement?)null, false)
                : p.Name.LocalName switch
                {
                    "HorizontalStackLayout" => (p, true),
                    "VerticalStackLayout" => (p, false),
                    "StackLayout" => Get(ctx, p, "Orientation", fw) is { IsValue: true, Value: "Horizontal" } ? (p, true)
                        : Get(ctx, p, "Orientation", fw).IsUnreadable ? (null, false) : (p, false),
                    _ => ((XElement?)null, false),
                };
            return (mauiPanel.Item1, mauiPanel.Item2, spacing);
        }
        if (fw == Fw.Avalonia && p.Name.LocalName is "WrapPanel"
            && (Get(ctx, p, "ItemSpacing", fw).IsSet || Get(ctx, p, "LineSpacing", fw).IsSet)) return (null, false, 0);
        var (panel, horizontal) = p.Name.LocalName switch
        {
            "StackPanel" => Get(ctx, p, "Orientation", fw) is { IsValue: true, Value: "Horizontal" } ? (p, true)
                : Get(ctx, p, "Orientation", fw).IsUnreadable ? (null, false) : (p, false),
            "WrapPanel" => Get(ctx, p, "Orientation", fw).IsSet || Get(ctx, p, "ItemWidth", fw).IsSet ? (null, false) : (p, true),
            "ToolBar" when fw != Fw.Avalonia => p.Attribute("Orientation") is null && !p.Ancestors().Any(a => (string?)a.Attribute("Orientation") == "Vertical") ? (p, true) : (null, false),
            _ => ((XElement?)null, false),
        };
        return (panel, horizontal, spacing);
    }

    /// <summary>緊鄰的兄弟（文件順序就是排列順序）。收合的跳過。</summary>
    private static IEnumerable<(XElement Element, bool Before)> Neighbours(XElement e)
    {
        static bool Visual(XElement x) => !Markup.IsPropertyElement(x) && (string?)x.Attribute("Visibility") is not "Collapsed";
        // 往前一個一個退（Markup.Previous 有索引）：ElementsBeforeSelf().LastOrDefault 會把前面的兄弟全走一遍，
        // 一個很寬的面板就是 兄弟 × 兄弟（自動安全審查抓到的；坑 40 同一個形狀）
        XElement? prev = null;
        for (var node = Markup.Previous(e); node is not null; node = Markup.Previous(node))
            if (node is XElement x && Visual(x)) { prev = x; break; }
        if (prev is not null) yield return (prev, true);
        if (e.ElementsAfterSelf().FirstOrDefault(Visual) is { } next) yield return (next, false);
    }

    private static bool Scaled(XElement e) =>
        e.AncestorsAndSelf().Any(a => a.Name.LocalName == "Viewbox" || a.Attribute("LayoutTransform") is not null || a.Attribute("RenderTransform") is not null
                                      || Markup.PropertyChildren(a).Any(c => c.Name.LocalName.EndsWith(".LayoutTransform", StringComparison.Ordinal) || c.Name.LocalName.EndsWith(".RenderTransform", StringComparison.Ordinal)));

    internal readonly record struct Thickness(double Left, double Top, double Right, double Bottom);

    internal static Thickness? Margin(Context ctx, XElement e, Fw fw = Fw.Wpf)
    {
        var r = Get(ctx, e, "Margin", fw);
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

using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// Avalonia 的 focus-not-visible：有人把 <c>FocusAdorner</c> 關掉（<c>{x:Null}</c>、或換成一個什麼都不畫的範本），
/// 而那個型別自己不畫焦點。
///
/// ⚠ **不是把 WPF 或 WinUI 那支套過來。** 三個框架的焦點框畫在不同的地方（AvaloniaOracle 第六輪，facts/avalonia-focus.txt）：
/// <list type="bullet">
/// <item>Avalonia 的焦點框是 FluentTheme 給的 <c>AdornerLayer.DefaultFocusAdorner</c>，畫在控制項**外面** ——
///   所以**換範本、換 Theme 照樣看得見**（跟 WinUI 一樣、跟 WPF 相反）。</item>
/// <item>**寫了 Focusable="True" 的 Border、自己的 TemplatedControl 預設也看得見**（WPF、WinUI 的自訂控制項預設都看不見）。</item>
/// <item>關掉之後 TextBox、ComboBox、NumericUpDown 自己的框線還是會變色，看得見（<see cref="AvaloniaNames.FocusOwnLook"/>）。</item>
/// <item><c>FocusAdorner</c> **不會往下傳**：寫在外層容器上，裡面的按鈕照樣看得見（Fc_InheritNoAdorner）。</item>
/// </list>
///
/// 只判**有人寫了**「關掉」的元素（本地值或專案裡的樣式）：沒寫的就是預設，而預設的每一種都量到看得見。
/// 換成另一個**看得見**的焦點框（imageglass 那種兩層實色框線）也不是候選 —— 跟 WinUI 那支同一個理由（坑 134）：
/// 那不是「關掉」，算成通過只會把可解析率灌水。
/// </summary>
internal static class AvaloniaFocusRule
{
    private static readonly XNamespace Ava = AvaloniaNames.Namespace;

    // ── 理由（每一句都要在 Zh 裡有對應，AvaloniaFocusTests 從原始碼抽出來查）──
    private const string UnmeasuredHint = "this kind has not been measured on Avalonia";
    private const string ThemeHint = "the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the focus visual was measured with those five";
    private const string NoAppHint = "no App.axaml above it says which theme applies, and the focus visual was measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme";
    private const string SimpleFaintHint = "under SimpleTheme this kind barely shows focus even when nothing turns it off (measured), so turning it off is not what hides it";
    private const string SukiFaintHint = "under SukiTheme this kind barely shows focus even when nothing turns it off (measured), so turning it off is not what hides it";
    private const string SemiNoFocusHint = "under SemiTheme a SplitButton never takes keyboard focus itself (measured); focus stops on its inner buttons";
    private const string MayStyleHint = "a style or control theme in this project may turn off its focus adorner (whether it applies here is not read)";
    private const string UnreadableHint = "the focus visual is set to something this tool cannot read";
    private const string FocusStyleHint = "a :focus style in this project may draw focus";

    private enum Look { Visible, Hidden, Unreadable }

    public static void Check(Context ctx, string file, XElement e, HashSet<XElement> reported)
    {
        if (e.Parent is null || Markup.IsPropertyElement(e)) return;   // 根元素是類別的定義，不是畫面上的一個控制項
        if (e.Ancestors().Any(a => a.Name.LocalName.StartsWith("Design.", StringComparison.Ordinal))) return;

        // 誰關的：本地值贏過樣式（Avalonia 的優先序），本地沒寫才看樣式
        XElement? site = null;
        string? why = null;
        Look look;
        var styles = new List<(XElement Setter, XElement Owner, bool Certain)>();
        if (Local(e) is { } local)
        {
            (look, why) = local;
            if (look == Look.Visible) return;                            // 換成另一個看得見的框：不是候選
        }
        else
        {
            styles = AvaloniaNameRule.AdornersFor(ctx, e);
            if (styles.Count == 0) return;                              // 沒人寫 → 預設（量過，看得見）
            var looks = styles.Select(s => Of(s.Setter)).ToList();
            if (looks.All(l => l.Look == Look.Visible)) return;          // 套不套得到都一樣看得見
            look = looks.Any(l => l.Look == Look.Unreadable) ? Look.Unreadable : Look.Hidden;
            var off = styles.Zip(looks).FirstOrDefault(p => p.Second.Look == Look.Hidden);
            site = off.First.Setter;
            why = off.Second.Why;
        }

        if (IsTemplated(e)) { ctx.NotJudged(Checks.Focus, e, "a template part"); return; }
        if (AvaloniaNameRule.ThemeReason(ctx, file) is { } theme)
        {
            ctx.NotJudged(Checks.Focus, e, theme == AvaloniaNameRule.OutsideStylesHint ? theme : theme.Contains("no App.axaml", StringComparison.Ordinal) ? NoAppHint : ThemeHint);
            return;
        }

        var (control, own) = Resolve(ctx, e);
        if (!CanFocus(e, control)) { ctx.NotJudged(Checks.Focus, e, "it cannot take keyboard focus"); return; }
        if (look == Look.Unreadable) { ctx.Blocked(Checks.Focus, e, UnreadableHint); return; }
        // 樣式只是「可能」套得到：讀到的是「關掉」，但不知道它真的落在這個元素上（Matches 只看選擇器最後一段）
        if (styles.Count > 0 && styles.Any(s => !s.Certain)) { ctx.NotJudged(Checks.Focus, e, MayStyleHint); return; }

        if (control is null) { ctx.Blocked(Checks.Focus, e, "a control this tool does not know (declare it in treatAs)", e.Name.LocalName); return; }
        var themeName = AvaloniaNameRule.ThemeOf(ctx, file);
        var (ownLook, offHides) = AvaloniaNames.FocusTables(themeName);
        if (ownLook.Contains(control)) { ctx.Pass(Checks.Focus, e, "it shows focus by itself"); return; }
        if (AvaloniaNames.FocusFaint(themeName).Contains(control)) { ctx.NotJudged(Checks.Focus, e, themeName == "SukiTheme" ? SukiFaintHint : SimpleFaintHint); return; }
        if (themeName == "SemiTheme" && AvaloniaNames.SemiNoFocus.Contains(control)) { ctx.NotJudged(Checks.Focus, e, SemiNoFocusHint); return; }
        if (!offHides.Contains(control)) { ctx.Blocked(Checks.Focus, e, UnmeasuredHint); return; }

        // 關掉了，而這種型別自己不畫。剩下的問題是「專案有沒有自己畫」—— 下面每一道都是「也許有」，都不能報
        if (AvaloniaNameRule.FocusStyleMayApply(ctx, e)) { ctx.Blocked(Checks.Focus, e, FocusStyleHint); return; }
        if (e.Attributes().Any(a => a.Name.LocalName is "GotFocus" or "LostFocus"))
        {
            ctx.NotJudged(Checks.Focus, e, "a focus handler may draw focus");
            return;
        }
        if (ctx.Project.CodeSets(e, "FocusAdorner", "BorderBrush", "Background", "Classes")
            || own && ctx.Project.Code.TouchesFocus(e.Name.LocalName))
        {
            ctx.Blocked(Checks.Focus, e, "the code-behind changes how it looks");
            return;
        }

        // 報在關掉它的那一行。樣式的話只報一次：修的地方只有一個（WPF、WinUI 那兩支同一條設計）
        if (site is not null && !reported.Add(site)) { ctx.NotJudged(Checks.Focus, e, "the same style, reported once"); return; }
        ctx.Report(Kinds.FocusNotVisible, e, site is null
            ? $"<{e.Name.LocalName}> has {why}, so keyboard focus is not visible"
            : $"The style {Describe(site)} sets {why} for <{e.Name.LocalName}>, so keyboard focus is not visible", at: site ?? e);
    }

    /// <summary>本地寫的 FocusAdorner：屬性或屬性元素。沒寫回 null。</summary>
    private static (Look, string?)? Local(XElement e)
    {
        if ((string?)e.Attribute("FocusAdorner") is { } v) return Value(v);
        var element = e.Elements().FirstOrDefault(c => c.Name.LocalName.EndsWith(".FocusAdorner", StringComparison.Ordinal)
                                                         && c.Name.LocalName[..c.Name.LocalName.IndexOf('.')] == e.Name.LocalName);
        return element is null ? null : Template(element);
    }

    private static (Look Look, string? Why) Of(XElement setter) =>
        (string?)setter.Attribute("Value") is { } v ? Value(v) : Template(setter);

    private static (Look, string?) Value(string v) =>
        IsNull(v) ? (Look.Hidden, "FocusAdorner=\"{x:Null}\"") : (Look.Unreadable, null);

    /// <summary>
    /// <c>&lt;FocusAdornerTemplate&gt;</c>：量到的是「Border 框線透明 → 看不見、紅色 → 看得見」。
    /// 只認 Border（框線要有粗細才畫得出來），框線或底色是字面的透明就是什麼都不畫；
    /// 是資源、繫結、實色都當成看得見（那份換掉的框不是候選）；其餘讀不準。
    /// </summary>
    private static (Look, string?) Template(XElement holder)
    {
        var template = holder.Elements().FirstOrDefault(c => c.Name.LocalName == "FocusAdornerTemplate");
        if (template is null) return (Look.Unreadable, null);
        var parts = template.Descendants().Where(d => !Markup.IsPropertyElement(d)).ToList();
        if (parts.Count == 0) return (Look.Hidden, "a FocusAdorner that draws nothing");
        if (parts.Any(p => p.Name.LocalName != "Border")) return (Look.Unreadable, null);
        foreach (var b in parts)
        {
            var thick = (string?)b.Attribute("BorderThickness");
            if (Draws((string?)b.Attribute("Background"))) return (Look.Visible, null);
            if (Draws((string?)b.Attribute("BorderBrush")) && thick is not null && !Zero(thick)) return (Look.Visible, null);
            if (b.Elements().Any(Markup.IsPropertyElement)) return (Look.Unreadable, null);
        }
        return (Look.Hidden, "a FocusAdorner that draws nothing");
    }

    /// <summary>這個筆刷畫得出東西嗎：沒寫、字面的透明 → 不畫；其餘（實色、資源、繫結）→ 畫。</summary>
    private static bool Draws(string? brush)
    {
        var t = brush?.Trim();
        if (string.IsNullOrEmpty(t)) return false;
        if (string.Equals(t, "Transparent", StringComparison.OrdinalIgnoreCase)) return false;
        if (t is { Length: 9 } && t.StartsWith("#00", StringComparison.Ordinal)) return false;
        return !IsNull(t);
    }

    /// <summary><c>{x:Null}</c>（前綴不一定是 x）。</summary>
    private static bool IsNull(string v) =>
        System.Text.RegularExpressions.Regex.IsMatch(v.Trim(), @"^\{\s*([A-Za-z_][\w]*:)?Null\s*\}$");

    private static bool Zero(string v) =>
        v.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } parts
        && parts.All(p => double.TryParse(p, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) && d == 0);

    private static (string? Control, bool Own) Resolve(Context ctx, XElement e)
    {
        if (e.Name.Namespace == Ava) return (e.Name.LocalName, false);
        return (ctx.Project.AvaloniaBaseOf(e.Name.LocalName, AvaloniaNames.FocusKnown).Base, true);
    }

    /// <summary>
    /// 拿得到鍵盤焦點嗎：停用、藏起來、<c>Focusable="False"</c> 的拿不到；預設停不到的型別（Border、ContentControl…）要明寫
    /// <c>Focusable="True"</c>（第五輪量到的）。拿不到焦點，關掉焦點框什麼都沒改變。
    /// </summary>
    private static bool CanFocus(XElement e, string? control)
    {
        if (e.AncestorsAndSelf().Any(a => IsFalse((string?)a.Attribute("IsEnabled")) || IsFalse((string?)a.Attribute("IsVisible")))) return false;
        var focusable = (string?)e.Attribute("Focusable");
        if (IsFalse(focusable)) return false;
        return control is null || !AvaloniaNames.NotTabStops.Contains(control) || IsTrue(focusable) || Markup.IsMarkup(focusable);
    }

    private static string Describe(XElement setter)
    {
        var owner = setter.Ancestors().FirstOrDefault(a => a.Name.LocalName is "Style" or "ControlTheme");
        if (owner?.Name.LocalName == "Style") return $"'{(string?)owner.Attribute("Selector")}'";
        return $"for {Markup.TypeName((string?)owner?.Attribute("TargetType")) ?? "?"}";
    }

    private static bool IsTemplated(XElement e) =>
        e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "ControlTheme" or "Styles" or "FocusAdornerTemplate");

    private static bool IsFalse(string? v) => string.Equals(v?.Trim(), "False", StringComparison.OrdinalIgnoreCase);

    private static bool IsTrue(string? v) => string.Equals(v?.Trim(), "True", StringComparison.OrdinalIgnoreCase);
}

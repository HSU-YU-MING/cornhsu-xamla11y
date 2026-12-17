using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// WinUI／UWP 的 focus-not-visible：有人把系統焦點框關掉、或把它畫成看不見，而那個型別自己不畫焦點。
///
/// ⚠ **不是把 WPF 那支套過來。** WPF 的焦點框是 <c>FocusVisualStyle</c>，跟著樣式走；WinUI 的是框架在
/// 控制項**外面**另外畫的那兩圈（<c>UseSystemFocusVisuals</c>、<c>FocusVisualPrimary*</c>／<c>Secondary*</c>），
/// 第十輪量到的事實（facts/winui-names.txt 的 focus| 列）有兩條跟 WPF 的直覺相反：
/// <list type="bullet">
/// <item>**換掉範本不會讓焦點框消失**（P_FcButtonTemplate／KeyedStyle／ToggleImplicit 都看得見）。</item>
/// <item>**只動內圈（Secondary）不會**，深淺兩種主題都量過；外圈（Primary）透明或 0 粗就看不見。</item>
/// </list>
///
/// 只判**有人明寫了**開關的元素（本地值或專案裡的樣式）—— 沒設的就是系統預設，而預設的每一種都量到看得見。
/// 跟 tab-order 那一組同一個理由：不然每個控制項都自動通過，可解析率被灌水（坑 26）。
///
/// ⚠ 自己的 <c>Control</c> 子類別預設**也是**看不見（P_FcControl、P_FcUserControl、P_FcContentControl），
/// 但那一類不在這裡判：真的自訂控制項幾乎都在程式碼裡 <c>GoToState("Focused")</c>，而那段程式碼
/// 靜態看不到（P_FcControlStates 有 Focused 狀態、沒有程式碼，量到看不見 —— 證明的是「沒人切狀態就沒有」，
/// 不是「真實的控制項沒有」）。停到了卻什麼都不念的那一半由 silent-stops 那一組報。
/// </summary>
internal static class WinUiFocusRule
{
    public static void Check(Context ctx, XElement e, HashSet<XElement> reported)
    {
        if (e.Parent is null) return;                     // 根元素是類別的定義，不是畫面上的一個控制項
        var sys = SystemValue(ctx, WinUiStyles.Find(ctx, e, "UseSystemFocusVisuals"));
        var brush = WinUiStyles.Find(ctx, e, "FocusVisualPrimaryBrush");
        var thick = WinUiStyles.Find(ctx, e, "FocusVisualPrimaryThickness");
        // 沒人寫 → 系統預設（量過，看得見）。⚠ 樣式在專案外也算沒人寫：不然每一個套外部樣式的元素都變成「讀不出來」，
        //   而那份樣式改不改焦點框跟 WPF 那邊一樣看不到 —— 那一類交給它自己的 Style（這支不猜）。
        if (sys.From is null && brush.From is null && thick.From is null) return;
        // 只有 UseSystemFocusVisuals 是 True、外圈沒人動 = 系統預設（量過看得見）。也不是候選：
        // ⚠ 抄系統樣式抄來的那一行（字面的 Value="True" 或 {StaticResource UseSystemFocusVisuals}）在語料上有幾百處，
        //   算成 Pass 就是坑 26 那種灌水 —— 第一版讓 powertoys 焦點那一組平白多 244 筆通過（可解析率 32.2% → 44.9%）。
        if (brush.From is null && thick.From is null && !IsFalse(sys.Value) && !sys.Unreadable && !Markup.IsMarkup(sys.Value ?? "")) return;
        if (Ignorable(e)) return;                         // mc:Ignorable 的前綴：這個平台上根本沒有這個元素（nugetpe 的 todo:、macos:）

        if (NeverReached(e)) return;
        if (Context.ControlTemplateOf(e) is not null) { ctx.NotJudged(Checks.Focus, e, "a template part"); return; }
        if (IsFalse(WinUiStyles.ValueOf(ctx, e, "IsTabStop").Value) || IsFalse((string?)e.Attribute("IsEnabled")))
        {
            ctx.NotJudged(Checks.Focus, e, "it cannot take keyboard focus");
            return;
        }
        if (e.AncestorsAndSelf().Any(a => (string?)a.Attribute("Visibility") == "Collapsed")) return;

        var control = Markup.IsWpf(e) ? e.Name.LocalName : ctx.Project.BaseOf(e);
        // ContentControl／UserControl／自己的 Control：預設就沒有焦點框（P_FcContentControl、P_FcUserControl、P_FcControl 都是 none），
        // 關掉它什麼都沒改變；要畫焦點得靠範本與程式碼。停到了卻什麼都不念的那一半由 silent-stops 報（powertoys 的 FocusSink）
        if (control is "ContentControl" or "UserControl" or "Control")
        {
            ctx.NotJudged(Checks.Focus, e, "it never shows a focus visual by itself, so turning it off changes nothing");
            return;
        }
        if (control is null) { ctx.Blocked(Checks.Focus, e, "a control this tool does not know (declare it in treatAs)", e.Name.LocalName); return; }

        // 先看「關掉了沒」。三個開關任何一個讀不出來就整個不知道：讀得出來的那兩個是好的，不代表第三個也是
        foreach (var (value, unreadable, _) in (ReadOnlySpan<(string?, bool, XElement?)>)[sys, brush, thick])
            if (unreadable || value is not null && Markup.IsMarkup(value))
            {
                ctx.Blocked(Checks.Focus, e, "the focus visual is set to something this tool cannot read");
                return;
            }

        string? why = null;
        XElement? from = null;
        if (IsFalse(sys.Value))
        {
            if (WinUi.FocusOwnLook.Contains(control)) { ctx.Pass(Checks.Focus, e, "it shows focus by itself"); return; }
            if (!WinUi.FocusOffHides.Contains(control)) { ctx.Blocked(Checks.Focus, e, "this kind has not been measured on WinUI"); return; }
            (why, from) = ("UseSystemFocusVisuals=\"False\"", sys.From);
        }
        else if (Clear(brush.Value) || Zero(thick.Value))
        {
            if (!WinUi.FocusRingMeasured.Contains(control)) { ctx.Blocked(Checks.Focus, e, "this kind has not been measured on WinUI"); return; }
            (why, from) = Clear(brush.Value) ? ("a transparent FocusVisualPrimaryBrush", brush.From) : ("FocusVisualPrimaryThickness=\"0\"", thick.From);
        }
        if (why is null) { ctx.Pass(Checks.Focus, e); return; }

        // 關掉了：剩下的問題是「它自己有沒有畫焦點」。下面每一道都是「也許有」，都不能報
        if (HasFocusedState(ctx, e))
        {
            ctx.Blocked(Checks.Focus, e, "its template has a Focused visual state (whether the control goes to it is not visible)");
            return;
        }
        if (e.Attributes().Any(a => a.Name.LocalName is "GotFocus" or "LostFocus"))
        {
            ctx.NotJudged(Checks.Focus, e, "a focus handler may draw focus");
            return;
        }
        if (ctx.Project.CodeSets(e, "UseSystemFocusVisuals", "FocusVisualPrimaryBrush", "FocusVisualPrimaryThickness", "BorderBrush", "Background"))
        {
            ctx.Blocked(Checks.Focus, e, "the code-behind changes how it looks");
            return;
        }

        // 報在關掉它的那一行。樣式的話只報一次：修的地方只有一個（WPF 那支同一條設計）
        var site = from ?? e;
        if (site != e && !reported.Add(site)) { ctx.NotJudged(Checks.Focus, e, "the same style, reported once"); return; }
        ctx.Report(Kinds.FocusNotVisible, e, site == e
            ? $"<{e.Name.LocalName}> has {why}, so keyboard focus is not visible"
            : $"The style {Describe(site)} sets {why} for <{e.Name.LocalName}>, so keyboard focus is not visible", at: site);
    }

    /// <summary><c>{StaticResource UseSystemFocusVisuals}</c> 這種系統主題的資源 → 量到的值（<see cref="WinUi.FocusSystemResources"/>）。</summary>
    private static (string? Value, bool Unreadable, XElement? From) SystemValue(Context ctx, (string? Value, bool Unreadable, XElement? From) found)
    {
        if (WinUiStyles.KeyOf(found.Value) is not { } key || !WinUi.FocusSystemResources.TryGetValue(key, out var value)) return found;
        var own = ctx.Project.Docs.Concat(ctx.Project.NamesOnlyDocs).Any(d => d.Root.DescendantsAndSelf().Any(x => (string?)x.Attribute(Markup.XKey) == key));
        if (own) return found;
        return (value, false, found.From);
    }

    private static string Describe(XElement setter)
    {
        var style = setter.Ancestors().FirstOrDefault(a => a.Name.LocalName == "Style");
        return style?.Attribute(Markup.XKey) is { } key ? $"'{key.Value}'" : $"for {WinUiStyles.Local((string?)style?.Attribute("TargetType")) ?? "?"}";
    }

    /// <summary>
    /// 元素自己的範本、或它套到的樣式裡的範本，有沒有一個 <c>Focused</c>／<c>PointerFocused</c> 狀態。
    /// ⚠ 沒量過「框架會不會自己切到那個狀態」—— P_FcControlStates 證明的只是自己的 Control 不會。
    ///   Button 這一類在 WinUI 上會不會，沒有探針，所以有那個狀態就是不知道。
    /// </summary>
    private static bool HasFocusedState(Context ctx, XElement e)
    {
        var places = new List<XElement>(e.Elements().Where(c => c.Name.LocalName.EndsWith(".Template", StringComparison.Ordinal)));
        var keys = new List<string>();
        if (WinUiStyles.KeyOf((string?)e.Attribute("Template")) is { } k) keys.Add(k);
        foreach (var s in WinUiStyles.ChainOf(ctx, e))
        {
            places.Add(s.Element);
            if (s.Setters.TryGetValue("Template", out var t) && WinUiStyles.KeyOf((string?)t.Attribute("Value")) is { } tk) keys.Add(tk);
        }
        foreach (var key in keys)
            places.AddRange(ctx.Project.NamesOnlyDocs.SelectMany(d => d.Root.Descendants())
                .Where(t => t.Name.LocalName == "ControlTemplate" && (string?)t.Attribute(Markup.XKey) == key));
        return places.SelectMany(p => p.Descendants()).Any(d => d.Name.LocalName == "VisualState"
            && (string?)d.Attribute(Markup.XName_) is "Focused" or "PointerFocused" or "KeyboardFocused");
    }

    private static bool Clear(string? v)
    {
        var t = v?.Trim();
        return string.Equals(t, "Transparent", StringComparison.OrdinalIgnoreCase)
            || t is { Length: 9 } && t.StartsWith("#00", StringComparison.Ordinal);
    }

    /// <summary>粗細全部是 0（「0」「0,0,0,0」「0 0」都算）。</summary>
    private static bool Zero(string? v) =>
        v is { Length: > 0 } && v.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } parts
        && parts.All(p => double.TryParse(p, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) && d == 0);

    private static bool Ignorable(XElement e)
    {
        var prefix = e.GetPrefixOfNamespace(e.Name.Namespace);
        if (string.IsNullOrEmpty(prefix)) return false;
        var ignorable = e.Document?.Root?.Attributes().FirstOrDefault(a => a.Name.LocalName == "Ignorable")?.Value;
        return ignorable is not null && ignorable.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(prefix, StringComparer.Ordinal);
    }

    private static bool IsFalse(string? v) => string.Equals(v?.Trim(), "False", StringComparison.OrdinalIgnoreCase);

    /// <summary>不在 Tab 走得到的畫面上：提示裡的、放在資源裡等人拿的（跟鍵盤那支同一個判法）。</summary>
    private static bool NeverReached(XElement e)
    {
        foreach (var a in e.AncestorsAndSelf())
        {
            var local = a.Name.LocalName;
            if (local is "ToolTip" || local.EndsWith(".ToolTip", StringComparison.Ordinal)) return true;
            if (local is "ControlTemplate" or "DataTemplate" or "ItemsPanelTemplate" or "Style") return false;
            if (a.Attribute(Markup.XKey) is not null) return true;
        }
        return false;
    }
}

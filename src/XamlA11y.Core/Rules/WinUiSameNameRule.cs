using System.Globalization;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// same-name 的 WinUI 版：同一個容器裡、同一種控制項、名稱一樣、做的事不一樣。跟 WPF 那支（<see cref="SameNameRule"/>）
/// 同一個判斷、同一句話、同一個鍵，只是 info。不同的是三個「從哪裡讀」：
///
/// - **名稱**：照 WinUI 量到的順序（明寫的 Name 贏過 LabeledBy 也贏過內容，空的 Name 退回內容；
///   <c>facts/winui-names.txt</c> 的 <c>P_TipAndName</c>、<c>P_Vt*</c>、<c>P_UidEmptyName</c>）。
///   有 <c>x:Uid</c> 的**每一種語言各算一次**，每一種都一樣才算同名 —— 只看挑中的那一份，
///   就是 WPF 那支註解裡「好幾種語言的資源，這裡看到的只是其中一份」那句話擋的事。
/// - **會不會輪流出現**：WinUI 沒有樣式觸發器，換字、藏起來是 VisualState 的 <c>Setter Target="名字.屬性"</c>，
///   或程式碼。兩種都算「不一定同時在」。
/// - **停不停得到**：<c>IsTabStop="False"</c>（WPF 是 Focusable）。
///
/// ⚠ 語料上這一組是 **0 組**（2026-12-17：706 個讀得到名稱的元素，同容器、同型別、同名的一組都沒有，
///   連不加「做的事不同」這個條件都是 0）。做它的理由跟第十輪焦點那組一樣：這一組在 WinUI 上原本**根本不跑**，
///   而 0 是讀得到 .resw 之後量出來的 0，不是讀不到。別因為語料是 0 就拿掉。
/// </summary>
internal static class WinUiSameNameRule
{
    private static readonly HashSet<string> Changing = new(StringComparer.Ordinal) { "Visibility", "IsEnabled", "Content", "Header", "Label", "AutomationProperties.Name", "Opacity" };

    public static void Check(Context ctx, XElement parent)
    {
        if (Markup.IsPropertyElement(parent) && !parent.Name.LocalName.EndsWith(".Children", StringComparison.Ordinal)) return;
        Dictionary<(string Control, string Name, string Group), List<(XElement Element, string Action)>>? groups = null;
        foreach (var e in parent.Elements())
        {
            if (Markup.IsPropertyElement(e)) continue;
            var control = e.Name.LocalName;
            if (WinUiNameRule.CheckOf(control) is not (Checks.ControlNames or Checks.InputNames) || !WinUi.Measured.Contains(control)) continue;
            if (Context.ControlTemplateOf(e) is not null || ctx.IsFalse(e, "IsTabStop") || (string?)e.Attribute("AutomationProperties.AccessibilityView") == "Raw") continue;
            if (ActionOf(e) is not { } action || Varies(ctx, e) || Source(ctx, e, control) is not { } source) continue;
            groups ??= [];
            var key = (control, source, (string?)e.Attribute("GroupName") ?? "");
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = [];
            list.Add((e, action));
        }
        if (groups is null) return;
        foreach (var ((control, source, _), list) in groups)
        {
            if (list.Select(x => x.Action).Distinct(StringComparer.Ordinal).Count() < 2) continue;
            var shown = Shown(source);
            var lines = string.Join(", ", list.Take(6).Select(x => Context.LineOf(x.Element).ToString(CultureInfo.InvariantCulture))) + (list.Count > 6 ? ", …" : "");
            ctx.Report(Kinds.SameName, list[1].Element,
                $"{list.Count.ToString(CultureInfo.InvariantCulture)} <{list[1].Element.Name.LocalName}> here may sound alike: the accessible name \"{Context.Show(shown)}\" at lines {lines}, and they do different things",
                identity: $"{control}={Context.Cut(shown, 80)}", check: Checks.SameNames);
        }
    }

    /// <summary>
    /// 名稱的寫法。沒有 x:Uid：那一段字。有 x:Uid：每一種語言的名稱接起來（語言標在前面），
    /// 所以兩個元素要每一種語言都同名才會落在同一組。任何一種讀不到、是綁定、是 LabeledBy 指的字 → null（不比）。
    /// </summary>
    private static string? Source(Context ctx, XElement e, string control)
    {
        var uid = WinUiUid.Of(ctx, e);
        if (uid is { Blocked: not null }) return null;
        if (uid is null) return NameOf(ctx, e, control, null);
        var languages = WinUiUid.Languages(ctx, e);
        if (languages is not { Count: > 0 }) return null;
        var parts = new List<string>(languages.Count);
        foreach (var (language, values) in languages)
        {
            if (NameOf(ctx, e, control, values) is not { } name) return null;
            parts.Add(language + "\u0001" + name);
        }
        return string.Join("\u0002", parts);
    }

    /// <summary>訊息裡印的那一段：挑中的那一種語言（排第一的）。</summary>
    private static string Shown(string source)
    {
        var first = source.Split('\u0002')[0];
        var at = first.IndexOf('\u0001');
        return at < 0 ? first : first[(at + 1)..];
    }

    private static string? NameOf(Context ctx, XElement e, string control, IReadOnlyDictionary<string, string>? values)
    {
        var named = values?.GetValueOrDefault("AutomationProperties.Name") ?? (string?)e.Attribute("AutomationProperties.Name");
        string? text;
        if (WinUi.NameAttributeCounts(named)) text = named;
        else if (e.Attribute("AutomationProperties.LabeledBy") is not null) return null;
        else text = WinUi.NameSourceOf(control) switch
        {
            NameSource.Content => WinUiNameRule.TextAt(ctx, e, "Content", values),
            NameSource.Header => WinUiNameRule.TextAt(ctx, e, WinUiNameRule.HeaderOf(control), values),
            _ => null,
        };
        if (text is null || ReferenceEquals(text, WinUiNameRule.InnerUidUnreadable) || Markup.IsMarkup(text)) return null;
        var t = text.Trim();
        return t.Length > 0 && NameResolver.Judge(t, null).Kind is NameKind.Named or NameKind.SymbolOnly ? t : null;
    }

    /// <summary>會藏起來、停用、換字的：兩個不一定同時在。</summary>
    private static bool Varies(Context ctx, XElement e)
    {
        if (e.Attribute("Visibility") is not null || string.Equals((string?)e.Attribute("IsEnabled"), "False", StringComparison.OrdinalIgnoreCase)) return true;
        if (WinUiStyles.Find(ctx, e, "Visibility", sameProject: true) is { } v && (v.Value is not null || v.Unreadable)) return true;
        if (Markup.NameOf(e) is { } name)
        {
            // VisualState 的 Setter：Target="名字.屬性"（也有 Target="名字.(AutomationProperties.Name)" 的寫法）
            if (e.Document?.Root?.Descendants().Any(d => d.Name.LocalName == "Setter" && (string?)d.Attribute("Target") is { } target
                    && target.StartsWith(name + ".", StringComparison.Ordinal) && Changing.Contains(target[(name.Length + 1)..].Trim('(', ')'))) == true) return true;
            if (e.Document?.Root?.Descendants().Any(d => d.Name.LocalName.EndsWith("Animation", StringComparison.Ordinal) && (string?)d.Attribute(XName.Get("TargetName", Markup.XamlNamespace)) == name
                    || (string?)d.Attribute("Storyboard.TargetName") == name) == true) return true;
        }
        return ctx.Project.CodeSets(e, "Visibility", "IsEnabled", "Content", "Header", "Label", "AutomationProperties.Name");
    }

    private static string? ActionOf(XElement e)
    {
        var extra = $"|{(string?)e.Attribute("CommandParameter")}|{(string?)e.Attribute("Tag")}";
        if ((string?)e.Attribute("Command") is { } command) return command + extra;
        foreach (var a in (ReadOnlySpan<string>)["Click", "Toggled", "Checked", "NavigateUri", "IsChecked", "IsOn", "Text", "SelectedItem", "SelectedValue", "SelectedIndex", "Value", "Date"])
            if ((string?)e.Attribute(a) is { } v && (a is "Click" or "Toggled" or "Checked" or "NavigateUri" || Markup.IsMarkup(v))) return a + "=" + v + extra;
        return null;
    }
}

using System.Globalization;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// same-name 的 Avalonia 版：同一個容器裡、同一種控制項、名稱一樣、做的事不一樣。跟 WPF、WinUI 那兩支
/// 同一個判斷、同一句話、同一個鍵，只是 info。不同的是三個「從哪裡讀」：
///
/// - **名稱**：照名稱那支量到的順序（Name 贏過 LabeledBy、LabeledBy 贏過內容、只有空白的 Name 算沒寫；
///   內容往下找深度優先的第一段字 —— facts/avalonia-names.txt）。
/// - **停不停得到**：真的按 Tab 量的（facts/avalonia-texts.txt 的 tab| 那幾列）：<c>IsTabStop="False"</c>、
///   <c>KeyboardNavigation.IsTabStop="False"</c>、<c>Focusable="False"</c>、<c>IsEnabled="False"</c>、
///   <c>IsVisible="False"</c> 都會被跳過；<c>Opacity="0"</c> **照樣停**（Tb_Transparent）。
/// - **會不會輪流出現**：Avalonia 沒有 VisualState 的 Setter，藏起來、停用是 <c>IsVisible</c>／<c>IsEnabled</c>
///   的綁定、條件式的 <c>Classes.X</c>、選擇器樣式，或程式碼。都算「不一定同時在」。
/// </summary>
internal static class AvaloniaSameNameRule
{
    public static void Check(Context ctx, XDocument doc, string file, XElement parent)
    {
        if (Markup.IsPropertyElement(parent) && !parent.Name.LocalName.EndsWith(".Children", StringComparison.Ordinal)) return;
        Dictionary<(string Control, string Name, string Group), List<(XElement Element, string Action)>>? groups = null;
        foreach (var e in parent.Elements())
        {
            if (Markup.IsPropertyElement(e)) continue;
            var control = e.Name.LocalName;
            if (AvaloniaNameRule.CheckOf(control) is not (Checks.ControlNames or Checks.InputNames) || AvaloniaNames.SourceOf(control) is null) continue;
            if (Skipped(e) || !AvaloniaNameRule.Comparable(ctx, file, e)) continue;
            if (ActionOf(e) is not { } action || Varies(ctx, e) || NameOf(doc, e) is not { } name) continue;
            groups ??= [];
            var key = (control, name, (string?)e.Attribute("GroupName") ?? "");
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = [];
            list.Add((e, action));
        }
        if (groups is null) return;
        foreach (var ((control, name, _), list) in groups)
        {
            if (list.Select(x => x.Action).Distinct(StringComparer.Ordinal).Count() < 2) continue;
            var lines = string.Join(", ", list.Take(6).Select(x => Context.LineOf(x.Element).ToString(CultureInfo.InvariantCulture))) + (list.Count > 6 ? ", …" : "");
            ctx.Report(Kinds.SameName, list[1].Element,
                $"{list.Count.ToString(CultureInfo.InvariantCulture)} <{list[1].Element.Name.LocalName}> here may sound alike: the accessible name \"{Context.Show(name)}\" at lines {lines}, and they do different things",
                identity: $"{control}={Context.Cut(name, 80)}", check: Checks.SameNames);
        }
    }

    /// <summary>Tab 停不到的（量到的那四個開關，只認字面的 False）。</summary>
    private static bool Skipped(XElement e)
    {
        foreach (var p in (ReadOnlySpan<string>)["IsTabStop", "KeyboardNavigation.IsTabStop", "Focusable", "IsEnabled", "IsVisible"])
            if (string.Equals(((string?)e.Attribute(p))?.Trim(), "False", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static string? NameOf(XDocument doc, XElement e)
    {
        var t = AvaloniaNameRule.SpokenName(doc, e)?.Trim();
        return t is { Length: > 0 } && NameResolver.Judge(t, null).Kind is NameKind.Named or NameKind.SymbolOnly ? t : null;
    }

    /// <summary>會藏起來、停用、換字的：兩個不一定同時在。</summary>
    private static bool Varies(Context ctx, XElement e)
    {
        // 寫死 True 的不算會變；綁定、其他值都算（False 的在 Skipped 就走了）
        foreach (var p in (ReadOnlySpan<string>)["IsVisible", "IsEnabled"])
            if ((string?)e.Attribute(p) is { } v && !string.Equals(v.Trim(), "True", StringComparison.OrdinalIgnoreCase)) return true;
        // 條件式的 class（Classes.hidden="{Binding …}"）、綁定的 Classes：樣式跟著變
        if (e.Attributes().Any(a => a.Name.LocalName.StartsWith("Classes.", StringComparison.Ordinal))) return true;
        if ((string?)e.Attribute("Classes") is { } classes && Markup.IsMarkup(classes)) return true;
        if (AvaloniaNameRule.StyleMayHide(ctx, e)) return true;
        return ctx.Project.CodeSets(e, "IsVisible", "IsEnabled", "Content", "AutomationProperties.Name", "Classes");
    }

    private static string? ActionOf(XElement e)
    {
        var extra = $"|{(string?)e.Attribute("CommandParameter")}|{(string?)e.Attribute("Tag")}";
        if ((string?)e.Attribute("Command") is { } command) return command + extra;
        // 事件名任何值都算；其餘要是綁定才算「做一件事」
        foreach (var a in (ReadOnlySpan<string>)["Click", "Tapped", "IsCheckedChanged", "Checked", "Unchecked", "NavigateUri",
                     "IsChecked", "Text", "SelectedItem", "SelectedValue", "SelectedIndex", "Value", "SelectedDate", "SelectedTime"])
            if ((string?)e.Attribute(a) is { } v && (a is "Click" or "Tapped" or "IsCheckedChanged" or "Checked" or "Unchecked" or "NavigateUri" || Markup.IsMarkup(v))) return a + "=" + v + extra;
        return null;
    }
}

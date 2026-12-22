using System.Globalization;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// same-name 的 .NET MAUI 版（只量了 Windows）：同一個容器裡、同一種控制項、名稱一樣、做的事不一樣。
/// 跟 WPF、WinUI、Avalonia 同一個判斷、同一句話、同一個鍵，只是 info。不同的是三個「從哪裡讀」：
///
/// - **名稱**：照名稱那支量到的順序（Description 贏過一切，沒有才看那個型別自己的那一格 —— facts/maui-names.txt）。
/// - **停不停得到**：真的按 Tab 量的（facts/maui-measure.txt 的 tab|）：<c>IsEnabled="False"</c> 跳過；
///   <c>IsVisible="False"</c> 與 <c>IsInAccessibleTree="False"</c> 不在樹上（名稱那一輪量的）。
/// - **會不會輪流出現**：<c>IsVisible</c>／<c>IsEnabled</c> 不是寫死 True、觸發器、視覺狀態、專案樣式設了那兩個、程式碼會改。
/// </summary>
internal static class MauiSameNameRule
{
    private static readonly IReadOnlySet<string> VaryProps = new HashSet<string>(StringComparer.Ordinal)
        { "IsVisible", "IsEnabled", "Text", "Content", "Placeholder", "Title", "SemanticProperties.Description" };

    public static void Check(Context ctx, XElement parent)
    {
        if (Markup.IsPropertyElement(parent)) return;
        Dictionary<(string Control, string Name, string Group), List<(XElement Element, string Action)>>? groups = null;
        foreach (var e in parent.Elements())
        {
            if (Markup.IsPropertyElement(e) || e.Name.Namespace != MauiNames.Ns) continue;
            var control = e.Name.LocalName;
            if (MauiNameRule.CheckOf(control) is not (Checks.ControlNames or Checks.InputNames)) continue;
            if (Skipped(e) || !MauiNameRule.Comparable(ctx, e)) continue;
            if (ActionOf(e) is not { } action || Varies(ctx, e) || NameOf(e) is not { } name) continue;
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

    private static bool Skipped(XElement e)
    {
        foreach (var p in (ReadOnlySpan<string>)["IsEnabled", "IsVisible"])
            if (string.Equals(((string?)e.Attribute(p))?.Trim(), "False", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static string? NameOf(XElement e)
    {
        var t = MauiNameRule.SpokenName(e)?.Trim();
        return t is { Length: > 0 } && NameResolver.Judge(t, null).Kind is NameKind.Named or NameKind.SymbolOnly ? t : null;
    }

    /// <summary>元素自己寫了觸發器或視覺狀態（執行時會換字、藏起來、停用）。</summary>
    internal static bool ChangesLocally(XElement e) =>
        e.Elements().Any(c => c.Name.LocalName.EndsWith(".Triggers", StringComparison.Ordinal)
            || c.Name.LocalName.EndsWith("VisualStateManager.VisualStateGroups", StringComparison.Ordinal))
        || e.Attribute("VisualStateManager.VisualStateGroups") is not null;

    private static bool Varies(Context ctx, XElement e)
    {
        foreach (var p in (ReadOnlySpan<string>)["IsVisible", "IsEnabled"])
            if ((string?)e.Attribute(p) is { } v && !string.Equals(v.Trim(), "True", StringComparison.OrdinalIgnoreCase)) return true;
        if (ChangesLocally(e)) return true;
        if (MauiNameRule.StyleMaySet(ctx, e, VaryProps)) return true;
        return ctx.Project.CodeSets(e, "IsVisible", "IsEnabled", "Text", "Content", "Placeholder", "Title", "SemanticProperties.Description");
    }

    private static readonly HashSet<string> Events = new(StringComparer.Ordinal)
        { "Clicked", "Pressed", "Released", "CheckedChanged", "Toggled", "ValueChanged", "TextChanged", "Completed",
          "SearchButtonPressed", "SelectedIndexChanged", "DateSelected", "TimeSelected" };

    private static string? ActionOf(XElement e)
    {
        var extra = $"|{(string?)e.Attribute("CommandParameter")}";
        if ((string?)e.Attribute("Command") is { } command) return command + extra;
        // 事件名任何值都算；其餘要是綁定才算「做一件事」
        foreach (var a in (ReadOnlySpan<string>)["Clicked", "Pressed", "Released", "CheckedChanged", "Toggled", "ValueChanged", "TextChanged", "Completed",
                     "SearchButtonPressed", "SelectedIndexChanged", "DateSelected", "TimeSelected",
                     "IsChecked", "IsToggled", "Text", "SelectedItem", "SelectedIndex", "Value", "Date", "Time"])
            if ((string?)e.Attribute(a) is { } v && (Events.Contains(a) || Markup.IsMarkup(v))) return a + "=" + v + extra;
        return null;
    }
}

using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// name-differs 的 WinUI 版：畫面上寫一句、名稱是另一句（WCAG 2.5.3）。比法跟 WPF 那支（<see cref="LabelRule"/>）
/// **共用**：名稱要包含畫面的字、整個字才算、括號裡的補充不算、至少兩個字母、最長 60 字。不同的只有「兩段字從哪裡讀」。
///
/// 量到的（facts/winui-names.txt）：
///   name|P_TipAndName|Button|明寫的名稱              明寫 Name 時名稱就是它，畫面照樣顯示 Content
///   name|P_VtNameAndLabeled|Button|明寫的名稱勝       Name 與 LabeledBy 都寫，Name 贏
///   name|P_VtUidNameAndLabeled|Button|資源給的名稱勝   .resw 給的 Name 也贏 LabeledBy
///   name|P_VtContentAndLabeled|Button|被指的那段字      只有 LabeledBy 的時候它贏過 Content（被指元素的字這支不解析，不比）
///
/// ⚠⚠ **WPF 那支遇到資源就不比**（「好幾種語言的資源，這裡看到的只是其中一份」），而 WinUI 的語料候選
///   **12 個全部**來自 .resw —— 照抄那道門，這組在 WinUI 上就等於沒跑。WinUI 這邊每一種語言的 .resw 都讀得到，
///   所以改成**每一種語言各比一次**：兩段字只在同一種語言裡比（拿英文名稱比德文按鈕字是假紅燈），
///   任何一種對不上就報，並說是哪一種。
/// ⚠ 只比兩邊都讀得到的：綁定、範本換掉、程式碼會改、裡面那段字有自己的 x:Uid 又有好幾種語言的，都不是候選。
///   這一組不在可解析率的分母裡（跟 WPF 一樣），所以「不是候選」不會讓任何數字變好看。
/// </summary>
internal static class WinUiVisibleTextRule
{
    public static void Check(Context ctx, XElement e)
    {
        if (e.Parent is null) return;
        var control = e.Name.LocalName;
        // 跟 WPF 那支同一個範圍：使用者會操作、會用說的叫它的控制項（按鈕家族與輸入框）
        if (WinUiNameRule.CheckOf(control) is not (Checks.ControlNames or Checks.InputNames)) return;
        if (!WinUi.Measured.Contains(control) || WinUi.SelfNaming.Contains(control)) return;
        if ((string?)e.Attribute("AutomationProperties.AccessibilityView") == "Raw" || Context.ControlTemplateOf(e) is not null) return;
        var property = WinUi.NameSourceOf(control) switch
        {
            NameSource.Content => "Content",
            NameSource.Header => WinUiNameRule.HeaderOf(control),
            _ => null,
        };
        if (property is null) return;

        // 內容畫在哪裡看範本：換了範本（或 ContentTemplate）的，畫面上那段字不一定是 Content。
        // Find 先看本地值、再看具名樣式與隱含樣式；樣式在專案外（讀不準）也不比
        // ⚠ 量過的系統樣式（AccentButtonStyle…）換了範本，但量到畫出來的就是 Content（第十三輪）：那一種照比
        foreach (var p in (ReadOnlySpan<string>)["Template", property + "Template"])
            if (WinUiStyles.Find(ctx, e, p, sameProject: true) is var s && (s.Value is not null && s.Value != WinUi.SystemTemplate || s.Unreadable)) return;
        if (ctx.Project.CodeSets(e, "Content", "Header", "Label", "AutomationProperties.Name")) return;

        var uid = WinUiUid.Of(ctx, e);
        if (uid is { Blocked: not null }) return;
        IReadOnlyList<(string Language, IReadOnlyDictionary<string, string>? Values)> variants =
            uid is null ? [("", null)] : [.. (WinUiUid.Languages(ctx, e) ?? []).Select(l => (l.Language, (IReadOnlyDictionary<string, string>?)l.Values))];
        if (variants.Count == 0) return;
        // 裡面那段字有自己的 x:Uid：它只照挑中的那一種語言讀，好幾種語言時配不成同一種語言的一對
        if (variants.Count > 1 && Markup.ContentElements(e).Any(c => c.DescendantsAndSelf().Any(d => d.Attribute(WinUiUid.Uid) is not null))) return;

        string? failed = null;
        (string Name, string Shown)? first = null;
        foreach (var (language, values) in variants)
        {
            if (Pair(ctx, e, property, values) is not { } pair) return;   // 有一種語言讀不到就整個不比
            if (LabelRule.Covers(pair.Name, LabelRule.WithoutParentheses(pair.Shown))) continue;
            if (first is null) { first = pair; failed = language; }
        }
        if (first is not { } bad) { ctx.Pass(Checks.VisibleText, e); return; }
        var where = variants.Count > 1 ? $" (in the {failed} .resw)" : "";
        ctx.Report(Kinds.NameDiffers, e, $"<{control}> shows \"{Context.Show(bad.Shown)}\" but its accessible name is \"{Context.Show(bad.Name)}\", which does not contain it{where}", check: Checks.VisibleText, control: control);
    }

    /// <summary>一種語言下的（名稱, 畫面的字）；任何一邊讀不到、不是一段像標籤的字就回 null。</summary>
    private static (string Name, string Shown)? Pair(Context ctx, XElement e, string property, IReadOnlyDictionary<string, string>? values)
    {
        var name = values?.GetValueOrDefault("AutomationProperties.Name") ?? (string?)e.Attribute("AutomationProperties.Name");
        // 空的會退回內容（量過），那就沒有「兩段字」可比
        if (name is null || name.Trim().Length == 0 || Markup.IsMarkup(name) || NameResolver.Judge(name, null).Kind != NameKind.Named) return null;
        var shown = WinUiNameRule.TextAt(ctx, e, property, values);
        if (shown is null || ReferenceEquals(shown, WinUiNameRule.InnerUidUnreadable) || Markup.IsMarkup(shown)) return null;
        // ⚠ 底線**不拿掉**：WPF 的 AccessText 把 `_File` 畫成 File，WinUI 沒有這回事（存取鍵是 AccessKey 屬性），畫面上就是 _File
        shown = shown.Trim();
        if (shown.Length == 0 || shown.Length > LabelRule.LongestLabel || NameResolver.Judge(shown, null).Kind != NameKind.Named) return null;
        if (LabelRule.Normalize(LabelRule.WithoutParentheses(shown)).Count(char.IsLetter) < 2) return null;
        return (name.Trim(), shown);
    }
}

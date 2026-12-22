using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// name-differs 的 Avalonia 版：畫面上寫一句、名稱是另一句（WCAG 2.5.3）。比法跟 WPF、WinUI 那兩支**共用**
/// （<see cref="LabelRule.Covers"/>：名稱要包含畫面的字、整個字才算、括號裡的補充不算、至少兩個字母、最長 60 字），
/// 不同的只有「兩段字從哪裡讀」。
///
/// 量到的（AvaloniaOracle 第四輪，facts/avalonia-texts.txt）：
///   name|V_NameContent|Close   drawn|V_NameContent|Save    明寫 Name 時名稱是它，畫面照樣畫 Content
///   name|V_LabeledBy|Phone     drawn|V_LabeledBy|Save      LabeledBy 也贏過 Content（WinUI 那支不解析被指的字，這裡解析得到）
///   name|V_Access|_Save        drawn|V_Access|Save         ⚠ 存取鍵的底線：名稱留著、畫面拿掉
///   drawn|V_AccessRepeat|_More                             ⚠ RepeatButton 不拿
///
/// ⚠ 只比**字串內容**：內容是元素（StackPanel 裡圖示加字、兩段字、藏起來的字）時畫面上那一段說不準 ——
///   V_HiddenFirst 的名稱是藏起來的那段「Hidden」、畫面是「Save」。跟 WPF 那支的「字在元素裡的不比」同一條。
/// ⚠ 只比按鈕家族（control-names、input-names 裡走內容的那幾種）：輸入框的 Text 是使用者打的字，不是標籤。
/// </summary>
internal static class AvaloniaVisibleTextRule
{
    public static void Check(Context ctx, XDocument doc, string file, XElement e)
    {
        var control = e.Name.LocalName;
        if (AvaloniaNameRule.CheckOf(control) is not (Checks.ControlNames or Checks.InputNames)) return;
        if (AvaloniaNames.SourceOf(control) != AvaloniaSource.DeepContent) return;
        if (!AvaloniaNameRule.Comparable(ctx, file, e)) return;
        if (ctx.Project.CodeSets(e, "Content", "AutomationProperties.Name", "AutomationProperties.LabeledBy")) return;

        // 空的、只有空白的 Name 會退回內容（量過），那就沒有「兩段字」可比
        var name = AvaloniaNameRule.WrittenName(doc, e)?.Trim();
        if (name is not { Length: > 0 } || NameResolver.Judge(name, null).Kind != NameKind.Named) return;
        if (AvaloniaNameRule.StringContent(e) is not { } raw || AvaloniaNames.Drawn(control, raw, AvaloniaNameRule.ThemeOf(ctx, file)) is not { } drawn) return;
        var shown = drawn.Trim();
        if (shown.Length == 0 || shown.Length > LabelRule.LongestLabel || NameResolver.Judge(shown, null).Kind != NameKind.Named) return;
        if (LabelRule.Normalize(LabelRule.WithoutParentheses(shown)).Count(char.IsLetter) < 2) return;

        if (LabelRule.Covers(name, LabelRule.WithoutParentheses(shown))) { ctx.Pass(Checks.VisibleText, e); return; }
        ctx.Report(Kinds.NameDiffers, e, $"<{control}> shows \"{Context.Show(shown)}\" but its accessible name is \"{Context.Show(name)}\", which does not contain it", check: Checks.VisibleText, control: control);
    }
}

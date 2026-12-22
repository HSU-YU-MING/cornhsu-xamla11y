using System.Xml.Linq;
using XamlA11y.Core.Analysis;

namespace XamlA11y.Core.Rules;

/// <summary>
/// name-differs 的 .NET MAUI 版（只量了 Windows）。比法跟 WPF、WinUI、Avalonia 共用（<see cref="LabelRule.Covers"/>），
/// 不同的只有「兩段字從哪裡讀」。
///
/// 量到的（MauiOracle 的 Measure.xaml，facts/maui-measure.txt 的 name|Vt_／drawn|Vt_ 列）：
///   drawn|Vt_ButtonDesc|存檔        name|Vt_ButtonDesc|存成新檔     Description 是名稱，畫面照樣畫 Text
///   drawn|Vt_RadioDesc|綠色         name|Vt_RadioDesc|選綠色        RadioButton 一樣
///   drawn|Vt_ButtonUpper|SAVE       name|Vt_ButtonUpper|SAVE        TextTransform 兩邊都套 —— 比的時候本來就不分大小寫
///   drawn|Vt_ButtonUnderscore|_Save name|…|_Save                    ⚠ 底線不拿掉（MAUI 沒有存取鍵）
/// ⚠ 只比按鈕家族（Button 的 Text、RadioButton 的字串 Content）：輸入框畫的是使用者打的字或預留字，不是標籤
///   （drawn|Vt_EntryDesc 是打進去的字）。圖加字的 Button 畫的也是 Text（Vt_ButtonImageText），照比。
/// </summary>
internal static class MauiVisibleTextRule
{
    public static void Check(Context ctx, XElement e)
    {
        var control = e.Name.LocalName;
        if (control is not ("Button" or "RadioButton")) return;
        if (!MauiNameRule.Comparable(ctx, e)) return;
        if (MauiSameNameRule.ChangesLocally(e)) return;
        if (ctx.Project.CodeSets(e, "Text", "Content", "SemanticProperties.Description")) return;

        var name = MauiNameRule.WrittenDescription(e)?.Trim();
        if (name is not { Length: > 0 } || NameResolver.Judge(name, null).Kind != NameKind.Named) return;
        if (MauiNameRule.DrawnText(e) is not { } drawn) return;
        var shown = drawn.Trim();
        if (shown.Length == 0 || shown.Length > LabelRule.LongestLabel || NameResolver.Judge(shown, null).Kind != NameKind.Named) return;
        if (LabelRule.Normalize(LabelRule.WithoutParentheses(shown)).Count(char.IsLetter) < 2) return;

        if (LabelRule.Covers(name, LabelRule.WithoutParentheses(shown))) { ctx.Pass(Checks.VisibleText, e); return; }
        ctx.Report(Kinds.NameDiffers, e, $"<{control}> shows \"{Context.Show(shown)}\" but its accessible name is \"{Context.Show(name)}\", which does not contain it", check: Checks.VisibleText, control: control);
    }
}

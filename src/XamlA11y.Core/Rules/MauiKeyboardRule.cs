using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// 鍵盤三組的 .NET MAUI 版（只量了 Windows，MauiOracle 的 Measure.xaml，facts/maui-measure.txt 的 tab|／act| 列）。
///
/// 量到的：
///   - Tab 停得到的只有真的控制項（<see cref="MauiNames.TabStops"/>）。掛了 TapGestureRecognizer 的
///     Label、Image、Border、Grid、各種 Layout、Frame、BoxView、ContentView、專案自己的 ContentView 子類別、Span，
///     以及 PointerGestureRecognizer 的 Border —— **一個都停不到**（act| 那幾列是 not-a-control 或 not-focused）。
///   - MAUI 10 沒有 IsTabStop、TabIndex（Microsoft.Maui.Controls.dll 裡沒有那兩個屬性，探針寫了編不過 XC0009），
///     所以作者**寫不出**「讓它停」或「讓它不停」：tab-order 只剩舊版 MAUI 寫的 IsTabStop（沒量過，擋著），
///     silent-stops 沒有候選（Stepper 那個多出來的停留點是框架的，不是作者寫的）。
/// </summary>
internal static class MauiKeyboardRule
{
    private static readonly XNamespace Maui = MauiNames.Ns;
    private const string UnmeasuredHint = "this kind has not been measured on .NET MAUI";
    private const string TabStopHint = "IsTabStop and TabIndex were not measured: .NET MAUI 10, which was measured, no longer has them";

    private static readonly string[] Taps = ["TapGestureRecognizer", "PointerGestureRecognizer"];
    private static readonly string[] Drags = ["DragGestureRecognizer", "DropGestureRecognizer", "PanGestureRecognizer", "SwipeGestureRecognizer", "PinchGestureRecognizer"];

    public static void Check(Context ctx, XElement e)
    {
        Mouse(ctx, e);
        Tab(ctx, e);
    }

    /// <summary>MAUI 的型別照名字；專案自己的類別沿 C# 基底往上找。回 (型別, 是不是專案自己的類別)。</summary>
    private static (string? Control, bool Own) Resolve(Context ctx, XElement e)
    {
        if (e.Name.Namespace == Maui) return (e.Name.LocalName, false);
        var (b, _) = ctx.Project.AvaloniaBaseOf(e.Name.LocalName, MauiNames.KeyboardKnown);
        return (b, true);
    }

    private static bool IsRealControl(string control) => MauiNames.TabStops.Contains(control);

    // ───────────────────────── mouse-only ─────────────────────────

    private static void Mouse(Context ctx, XElement e)
    {
        var recognizers = Recognizers(e);
        if (recognizers.Count == 0) return;
        var tap = recognizers.FirstOrDefault(r => Taps.Contains(r.Name.LocalName));
        if (tap is null) return;
        var local = e.Name.LocalName;
        var (control, _) = Resolve(ctx, e);

        // 真的控制項本來就按得到（ImageButton 上掛 PointerGestureRecognizer 是順便）
        if (control is not null && IsRealControl(control)) return;
        if (control is not null && !MauiNames.NotTabStops.Contains(control)) { ctx.Blocked(Checks.Mouse, e, UnmeasuredHint); return; }
        // 停用、藏起來的：滑鼠也點不到
        if (IsFalse((string?)e.Attribute("IsEnabled")) || IsFalse((string?)e.Attribute("IsVisible"))) return;

        if (e.Parent is null) { ctx.NotJudged(Checks.Mouse, e, "a handler on the root element"); return; }
        if (recognizers.Any(r => Drags.Contains(r.Name.LocalName)))
        {
            ctx.NotJudged(Checks.Mouse, e, "looks like a drag gesture (it also handles mouse movement)");
            return;
        }
        if (HasControls(ctx, e)) { ctx.NotJudged(Checks.Mouse, e, "a container around real controls"); return; }
        if (e.Ancestors().Any(a => a.Name.LocalName is "DataTemplate" || a.Name.LocalName.EndsWith(".ItemTemplate", StringComparison.Ordinal)))
        {
            ctx.NotJudged(Checks.Mouse, e, "inside a list item template (the list may handle Enter or Space)");
            return;
        }
        if (e.Ancestors().Any(a => !Markup.IsPropertyElement(a) && a.Name.Namespace == Maui && IsRealControl(a.Name.LocalName)))
        {
            ctx.NotJudged(Checks.Mouse, e, "inside a control that the keyboard reaches (whether both do the same is not visible)");
            return;
        }
        if (e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "Setter"))
        {
            ctx.NotJudged(Checks.Mouse, e, "a part of a control template (the control may handle the keyboard itself)");
            return;
        }

        var handler = (string?)tap.Attribute("Tapped") ?? (string?)tap.Attribute("PointerPressed") ?? (string?)tap.Attribute("Command");
        if (handler is { Length: > 0 } && SameAction(e, handler))
        {
            ctx.NotJudged(Checks.Mouse, e, "a control in the same file that the keyboard reaches has the same action");
            return;
        }
        if (ctx.Project.CodeSets(e, "KeyDown", "KeyUp", "KeyboardAccelerators", "HandlerChanged", "PlatformView"))
        {
            ctx.Blocked(Checks.Mouse, e, "the code-behind handles keys for it");
            return;
        }
        if (control is null) { ctx.Blocked(Checks.Mouse, e, "a control this tool does not know (declare it in treatAs)", local); return; }

        ctx.Report(Kinds.MouseOnly, e, $"<{local}> reacts to {tap.Name.LocalName}{(handler is null ? "" : $" ({Context.Show(handler)})")} but the keyboard cannot reach it");
    }

    /// <summary><c>&lt;X.GestureRecognizers&gt;</c> 裡的辨識器。</summary>
    private static List<XElement> Recognizers(XElement e) =>
        [.. e.Elements().Where(c => c.Name.LocalName.EndsWith(".GestureRecognizers", StringComparison.Ordinal)).SelectMany(c => c.Elements())];

    private static bool HasControls(Context ctx, XElement e) =>
        e.Descendants().Any(d => !Markup.IsPropertyElement(d) && !d.Ancestors().TakeWhile(a => a != e).Any(Markup.IsPropertyElement)
            && Resolve(ctx, d).Control is { } c && IsRealControl(c));

    private sealed class KeyboardActions : ActionIndex;

    /// <summary>同一份檔案裡停得到的控制項做同一件事：Clicked／Command 一樣。每份文件只建一次表（<see cref="ActionIndex"/>），以前是每個候選掃整份。</summary>
    private static bool SameAction(XElement e, string action) =>
        ActionIndex.Of<KeyboardActions>(e.Document!, static (index, d) =>
        {
            if (d.Name.Namespace != Maui || !IsRealControl(d.Name.LocalName)) return;
            index.AddValue(d, (string?)d.Attribute("Clicked"));
            index.AddValue(d, (string?)d.Attribute("Command"));
        }).OtherThan(e, action);

    private static bool IsFalse(string? v) => string.Equals(v?.Trim(), "False", StringComparison.OrdinalIgnoreCase);

    // ───────────────────────── not-in-tab-order ─────────────────────────

    /// <summary>舊版 MAUI 的 <c>IsTabStop="False"</c>：量的那一版沒有這個屬性，擋著。其餘沒有候選。</summary>
    private static void Tab(Context ctx, XElement e)
    {
        if (e.Name.Namespace != Maui) return;
        if (!IsFalse((string?)e.Attribute("IsTabStop"))) return;
        if (e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "Setter")) return;
        ctx.Blocked(Checks.TabOrder, e, TabStopHint);
    }
}

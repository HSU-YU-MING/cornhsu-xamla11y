using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// Avalonia 的鍵盤三組：mouse（只能用滑鼠）、tab-order（Tab 到不了）、silent-stops（停到了卻沒聲音）。
///
/// ⚠ **不是把 WPF 或 WinUI 那幾支套過來。** 三個框架在這三組的前提上各有不一樣的答案（AvaloniaOracle 第五輪，
/// facts/avalonia-keys.txt）：
///   - <c>ContentControl</c>、<c>UserControl</c> 預設**停不到** Tab（WPF 停得到；WinUI 的 ContentControl 停得到）
///   - 寫了 <c>AutomationProperties.Name</c>、停得到的 ContentControl／Border **還是不在**自動化樹上（跟 WPF 一樣、跟 WinUI 相反）；
///     放回樹上的是 <c>AutomationProperties.AccessibilityView="Control"</c>
///   - 停得到的 <c>UserControl</c> **在**樹上（WinUI 的不在）
///   - 寫 <c>Focusable="True"</c> 才停得到；只寫 <c>IsTabStop="True"</c> 不夠；Label 兩個都要寫
/// 每一個判斷都對應 <see cref="AvaloniaNames"/> 裡一張量過的表；表上沒有的型別不判。
///
/// ⚠ 跟另外兩支**一樣**的只有「作者的意圖」那幾道門（拖曳、容器包著真的控制項、清單項目範本、範本零件、
/// 同一份檔案裡有同一個動作的按鈕）—— 那些講的是程式怎麼寫，不是框架怎麼動。
/// ⚠ 量的是跨平台共用的那一層（AutomationPeer 的 IsControlElement、headless 的鍵盤輸入）；
/// 各平台的橋接（Windows UIA、AT-SPI、NSAccessibility）沒量過，跟名稱那一支同一個但書。
/// </summary>
internal static class AvaloniaKeyboardRule
{
    private static readonly XNamespace Ava = AvaloniaNames.Namespace;

    /// <summary>滑鼠（指標）那一類的「按這裡」。</summary>
    private static readonly string[] Clicks = ["Tapped", "DoubleTapped", "PointerPressed", "PointerReleased"];

    private static readonly string[] KeyEvents = ["KeyDown", "KeyUp", "TextInput"];

    private static readonly string[] DragEvents = ["PointerMoved", "PointerCaptureLost", "DragDrop.Drop", "DragDrop.DragOver", "DragDrop.DragEnter"];

    // ── 理由（每一句都要在 Zh 裡有對應，AvaloniaKeyboardTests 從原始碼抽出來查）──
    private const string UnmeasuredHint = "this kind has not been measured on Avalonia";
    private const string FocusStyleHint = "a style or control theme in this project may change whether it can take focus";
    private const string KeyThemeHint = "the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the keyboard was measured with those five";
    private const string KeyNoAppHint = "no App.axaml above it says which theme applies, and the keyboard was measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme";
    private const string DefaultHint = "IsDefault or IsCancel may press it (not measured on Avalonia)";
    private const string HotKeyHint = "it has a HotKey, which has not been measured on this kind";
    private const string ViewControlHint = "AutomationProperties.AccessibilityView=\"Control\" puts it in the automation tree";
    private const string ViewOtherHint = "AutomationProperties.AccessibilityView is set to a value whose effect on a Tab stop has not been measured";

    public static void Check(Context ctx, XDocument doc, string file, XElement e)
    {
        if (e.Ancestors().Any(a => a.Name.LocalName.StartsWith("Design.", StringComparison.Ordinal))) return;
        Mouse(ctx, file, e);
        Tab(ctx, e);
        Silent(ctx, e);
    }

    /// <summary>
    /// 這個元素在鍵盤三組裡算哪一種：Avalonia 的型別照名字；專案自己的類別沿 C# 的基底往上找
    /// （<see cref="Project.AvaloniaBaseOf"/>）。回 (型別, 是不是專案自己的類別, 類別自己處理 AutomationPeer)。
    /// 第三方函式庫（Semi、FluentAvalonia…）的型別找不到 → 型別是 null。
    /// </summary>
    private static (string? Control, bool Own, bool OwnPeer) Resolve(Context ctx, XElement e)
    {
        if (e.Name.Namespace == Ava) return (e.Name.LocalName, false, false);
        var (b, ownPeer) = ctx.Project.AvaloniaBaseOf(e.Name.LocalName, AvaloniaNames.KeyboardKnown);
        return (b, true, ownPeer);
    }

    /// <summary>鍵盤到得了、而且 Enter／空白鍵按得下去的（或按鍵由它自己處理的清單、項目）。</summary>
    private static bool IsRealControl(string control) =>
        AvaloniaNames.TabStops.Contains(control) && control != "SelectableTextBlock"
        || AvaloniaNames.Items.Contains(control) || control == "MenuItem";

    private static bool IsTemplated(XElement e) =>
        e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "ControlTheme" or "Styles");

    // ───────────────────────── mouse-only ─────────────────────────

    private static void Mouse(Context ctx, string file, XElement e)
    {
        var (gesture, handler) = ClickOn(e);
        if (gesture is null) return;
        var local = e.Name.LocalName;
        var (control, own, _) = Resolve(ctx, e);

        // 真的控制項本來就按得到（Button 上掛 PointerPressed 是順便）
        if (control is not null && IsRealControl(control)) return;
        if (control is not null && !AvaloniaNames.NotTabStops.Contains(control)) { ctx.Blocked(Checks.Mouse, e, UnmeasuredHint); return; }

        if (e.Parent is null) { ctx.NotJudged(Checks.Mouse, e, "a handler on the root element"); return; }
        if (Any(e, DragEvents) || IsTrue((string?)e.Attribute("DragDrop.AllowDrop")))
        {
            ctx.NotJudged(Checks.Mouse, e, "looks like a drag gesture (it also handles mouse movement)");
            return;
        }
        if (HasControls(ctx, e)) { ctx.NotJudged(Checks.Mouse, e, "a container around real controls"); return; }
        if (InItemTemplate(e)) { ctx.NotJudged(Checks.Mouse, e, "inside a list item template (the list may handle Enter or Space)"); return; }
        if (e.Ancestors().Any(a => !Markup.IsPropertyElement(a) && a.Name.Namespace == Ava && IsRealControl(a.Name.LocalName)))
        {
            ctx.NotJudged(Checks.Mouse, e, "inside a control that the keyboard reaches (whether both do the same is not visible)");
            return;
        }
        if (IsTemplated(e)) { ctx.NotJudged(Checks.Mouse, e, "a part of a control template (the control may handle the keyboard itself)"); return; }

        // ⚠ 「預設停不停得到」是在 FluentTheme 底下量的，主題可以改 Focusable／IsTabStop（跟名稱那支同一條，坑 144）
        if (AvaloniaNameRule.ThemeReason(ctx, file) is { } theme)
        {
            ctx.NotJudged(Checks.Mouse, e, theme == AvaloniaNameRule.OutsideStylesHint ? theme : theme.Contains("no App.axaml", StringComparison.Ordinal) ? KeyNoAppHint : KeyThemeHint);
            return;
        }

        var focusable = (string?)e.Attribute("Focusable");
        var tabStop = (string?)e.Attribute("IsTabStop") ?? (string?)e.Attribute("KeyboardNavigation.IsTabStop");
        if (Markup.IsMarkup(focusable) || Markup.IsMarkup(tabStop)) { ctx.NotJudged(Checks.Mouse, e, "Focusable or IsTabStop is bound"); return; }
        if (e.Attribute("Theme") is not null || AvaloniaNameRule.StyleMaySet(ctx, e, "Focusable", "IsTabStop", "KeyboardNavigation.IsTabStop", "Theme"))
        {
            ctx.NotJudged(Checks.Mouse, e, FocusStyleHint);
            return;
        }
        if (own && ctx.Project.Code.TouchesFocus(local)) { ctx.NotJudged(Checks.Mouse, e, "the code sets whether it can take focus"); return; }

        var canFocus = control is not null && StopsOnTab(control, focusable, tabStop);
        if (canFocus && (Any(e, KeyEvents) || HasKeyBindings(e)))
        {
            ctx.NotJudged(Checks.Mouse, e, "has its own keyboard handler (which keys it handles is not visible)");
            return;
        }
        if (canFocus && !AvaloniaNames.KeysDoNotTap.Contains(control!)) { ctx.Blocked(Checks.Mouse, e, UnmeasuredHint); return; }
        if (handler is not null && SameAction(e, handler))
        {
            ctx.NotJudged(Checks.Mouse, e, "a control in the same file that the keyboard reaches has the same action");
            return;
        }
        if (ctx.Project.CodeSets(e, "KeyDown", "KeyUp", "Focusable", "IsTabStop", "KeyBindings"))
        {
            ctx.Blocked(Checks.Mouse, e, "the code-behind handles keys for it");
            return;
        }
        if (control is null) { ctx.Blocked(Checks.Mouse, e, "a control this tool does not know (declare it in treatAs)", local); return; }

        ctx.Report(Kinds.MouseOnly, e, $"<{local}> reacts to {gesture}{(handler is null ? "" : $" ({Context.Show(handler)})")} but the keyboard "
            + (canFocus ? "can only focus it, not activate it" : "cannot reach it"));
    }

    /// <summary>量到的：FocusableStops 寫 Focusable="True" 就停（IsTabStop="False" 擋得掉）；Label 還要 IsTabStop="True"。</summary>
    private static bool StopsOnTab(string control, string? focusable, string? tabStop)
    {
        if (!IsTrue(focusable) || IsFalse(tabStop)) return false;
        return AvaloniaNames.FocusableStops.Contains(control) || control == "Label" && IsTrue(tabStop);
    }

    private static (string? Gesture, string? Handler) ClickOn(XElement e)
    {
        foreach (var c in Clicks)
            if (Handler(e, c) is { } h) return (c, h);
        // Avalonia.Xaml.Interactivity：<Interaction.Behaviors><EventTriggerBehavior EventName="PointerPressed">
        foreach (var b in e.Elements().Where(x => x.Name.LocalName.EndsWith("Interaction.Behaviors", StringComparison.Ordinal)).SelectMany(x => x.Elements()))
            if (b.Name.LocalName == "EventTriggerBehavior" && (string?)b.Attribute("EventName") is { } ev && Clicks.Contains(ev))
                return (ev, b.Elements().FirstOrDefault(a => a.Name.LocalName == "InvokeCommandAction")?.Attribute("Command")?.Value);
        return (null, null);
    }

    private static string? Handler(XElement e, string ev) =>
        e.Attributes().FirstOrDefault(a => !a.IsNamespaceDeclaration && a.Value.Length > 0
            && (a.Name.LocalName == ev || a.Name.LocalName == "InputElement." + ev || a.Name.LocalName == "Gestures." + ev))?.Value;

    private static bool Any(XElement e, string[] events) => events.Any(ev => Handler(e, ev) is not null);

    private static bool HasKeyBindings(XElement e) =>
        e.Elements().Any(c => c.Name.LocalName.EndsWith(".KeyBindings", StringComparison.Ordinal) && c.Elements().Any());

    /// <summary>裡面有真的控制項：框架的，**或專案自己的控制項類別**（WinUI 那支第一版只認框架的，powertoys 一筆假紅燈）。</summary>
    private static bool HasControls(Context ctx, XElement root)
    {
        foreach (var d in root.Elements())
        {
            if (Markup.IsPropertyElement(d))
            {
                var name = d.Name.LocalName[(d.Name.LocalName.IndexOf('.') + 1)..];
                if (name is "ContextMenu" or "ContextFlyout" or "Flyout" or "Resources" or "Styles" or "KeyBindings" or "Behaviors" or "ToolTip.Tip") continue;
            }
            else if (d.Name.Namespace == Ava ? IsRealControl(d.Name.LocalName)
                     : ctx.Project.AvaloniaBaseOf(d.Name.LocalName, AvaloniaNames.KeyboardKnown).Base is { } b
                       && (IsRealControl(b) || b is "UserControl" or "TemplatedControl" or "ContentControl"))
                return true;
            if (HasControls(ctx, d)) return true;
        }
        return false;
    }

    /// <summary>清單項目的範本裡：項目自己停得到，Enter 可能由清單處理。沒量過，不判。</summary>
    private static bool InItemTemplate(XElement e) =>
        e.Ancestors().FirstOrDefault(a => a.Name.LocalName is "DataTemplate" or "TreeDataTemplate") is { } t
        && (t.Parent?.Name.LocalName.EndsWith(".ItemTemplate", StringComparison.Ordinal) == true || t.Attribute(Markup.XKey) is not null
            || t.Attributes().Any(a => a.Name.LocalName == "DataType"));

    private sealed class KeyboardActions : ActionIndex;

    /// <summary>
    /// 同一份檔案裡鍵盤到得了的控制項（或 KeyBinding）做同一件事：Click／Command 一樣。
    /// 每份文件只建一次表（<see cref="ActionIndex"/>）：以前每個候選都把整份文件掃一遍，是二次方。
    /// </summary>
    private static bool SameAction(XElement e, string action) =>
        ActionIndex.Of<KeyboardActions>(e.Document!, static (index, d) =>
        {
            if (d.Name.Namespace == Ava && IsRealControl(d.Name.LocalName)
                && !IsFalse((string?)d.Attribute("IsTabStop")) && !IsFalse((string?)d.Attribute("Focusable")))
            {
                index.AddValue(d, (string?)d.Attribute("Click"));
                index.AddValue(d, (string?)d.Attribute("Command"));
            }
            if (d.Name.LocalName == "KeyBinding") index.AddValue(d, (string?)d.Attribute("Command"));
        }).OtherThan(e, action);

    private static bool IsFalse(string? v) => string.Equals(v?.Trim(), "False", StringComparison.OrdinalIgnoreCase);

    private static bool IsTrue(string? v) => string.Equals(v?.Trim(), "True", StringComparison.OrdinalIgnoreCase);

    // ───────────────────────── not-in-tab-order ─────────────────────────

    private static void Tab(Context ctx, XElement e)
    {
        var control = e.Name.LocalName;
        if (e.Name.Namespace != Ava || e.Parent is null) return;
        var theme = AvaloniaNameRule.ThemeOf(ctx, e);
        if (!AvaloniaNames.TabStopFalseFor(theme).Contains(control)) return;

        string? property = null, value = null;
        foreach (var p in (ReadOnlySpan<string>)["IsTabStop", "KeyboardNavigation.IsTabStop", "Focusable"])
            if ((string?)e.Attribute(p) is { } v)
            {
                if (Markup.IsMarkup(v)) { ctx.NotJudged(Checks.TabOrder, e, "Focusable or IsTabStop is bound"); return; }
                if (IsFalse(v)) { property = p; value = v; break; }
                property ??= p;
                value ??= v;
            }
        if (property is null) return;                      // 沒設的不算「檢查過」：不然每個控制項都自動通過
        // 停用、藏起來的本來就停不到（第四輪量到 IsEnabled／IsVisible 是 False 的 Tab 跳過），再關掉 Tab 什麼都沒改變。
        // ⚠ 語料抓到的：imageglass 的 QuickSetup 摘要用 IsEnabled="False" 的勾選框當唯讀顯示，報它是假紅燈
        if (e.AncestorsAndSelf().Any(a => IsFalse((string?)a.Attribute("IsEnabled")) || IsFalse((string?)a.Attribute("IsVisible")))) return;
        if (!IsFalse(value)) { ctx.Pass(Checks.TabOrder, e); return; }

        if (IsTemplated(e)) { ctx.NotJudged(Checks.TabOrder, e, "a template part"); return; }
        if (control == "TextBox" && IsTrue((string?)e.Attribute("IsReadOnly"))) { ctx.NotJudged(Checks.TabOrder, e, "read-only text"); return; }
        // 量過：存取鍵（按住 Alt 再按字母）與 HotKey 連 Focusable="False" 都按得下去
        if (AvaloniaNames.AccessKeyWorksFor(theme).Contains(control) && AvaloniaNameRule.StringContent(e) is { } content && HasAccessKey(control, content, theme))
        {
            ctx.Pass(Checks.TabOrder, e, "it has an access key");
            return;
        }
        if ((string?)e.Attribute("HotKey") is { Length: > 0 })
        {
            if (AvaloniaNames.HotKeyWorks.Contains(control)) { ctx.Pass(Checks.TabOrder, e, "it has a keyboard shortcut (HotKey)"); return; }
            ctx.NotJudged(Checks.TabOrder, e, HotKeyHint);
            return;
        }
        if (IsTrue((string?)e.Attribute("IsDefault")) || IsTrue((string?)e.Attribute("IsCancel"))) { ctx.NotJudged(Checks.TabOrder, e, DefaultHint); return; }
        if (((string?)e.Attribute("Command") ?? (string?)e.Attribute("Click")) is { } action && SameAction(e, action))
        {
            ctx.Pass(Checks.TabOrder, e, "a key binding or another control in the same file runs the same command");
            return;
        }
        if (InItemTemplate(e)) { ctx.NotJudged(Checks.TabOrder, e, "inside a list item template (the list may handle the keys)"); return; }

        ctx.Report(Kinds.NotInTabOrder, e, $"<{control}> has {property}=\"False\", so Tab never reaches it");
    }

    /// <summary>字串內容裡有一個存取鍵：畫出來的字跟寫的不一樣（底線被拿掉）就是有。</summary>
    private static bool HasAccessKey(string control, string content, string? theme) =>
        AvaloniaNames.Drawn(control, content, theme) is { } drawn && drawn != content.Replace("__", "_", StringComparison.Ordinal);

    // ───────────────────────── silent-tab-stop ─────────────────────────

    private static void Silent(Context ctx, XElement e)
    {
        if (e.Parent is null) return;
        var (control, own, ownPeer) = Resolve(ctx, e);
        if (control is null || ownPeer || !AvaloniaNames.SilentStops.Contains(control)) return;

        // 停得到的條件是量到的：明寫 Focusable="True"。沒寫的（類別的程式碼或樣式可能設）看不出來，不是候選
        var focusable = (string?)e.Attribute("Focusable");
        if (focusable is null) return;
        if (ctx.IsMouseOnly(e)) return;                    // 同一個元素已經報了只能用滑鼠，不再報一次
        var tabStop = (string?)e.Attribute("IsTabStop") ?? (string?)e.Attribute("KeyboardNavigation.IsTabStop");
        if (Markup.IsMarkup(focusable) || Markup.IsMarkup(tabStop)) { ctx.NotJudged(Checks.SilentStops, e, "Focusable or IsTabStop is bound"); return; }
        if (!StopsOnTab(control, focusable, tabStop)) return;
        if (e.AncestorsAndSelf().Any(a => IsFalse((string?)a.Attribute("IsVisible")) || IsFalse((string?)a.Attribute("IsEnabled")))) return;

        if ((string?)e.Attribute("AutomationProperties.AccessibilityView") is { } view)
        {
            if (view.Trim() == "Control") ctx.Pass(Checks.SilentStops, e, ViewControlHint);
            else ctx.NotJudged(Checks.SilentStops, e, ViewOtherHint);
            return;
        }
        if (IsTemplated(e)) { ctx.NotJudged(Checks.SilentStops, e, "a template part"); return; }
        if (InItemTemplate(e)) { ctx.NotJudged(Checks.SilentStops, e, "inside a list item template (the list may handle the keys)"); return; }
        if (e.Ancestors().Any(a => (string?)a.Attribute("KeyboardNavigation.TabNavigation") is "None" or "Once"))
        {
            ctx.NotJudged(Checks.SilentStops, e, "inside a container that limits Tab");
            return;
        }
        if (e.Attributes().Any(a => a.Name.LocalName is "GotFocus")) { ctx.NotJudged(Checks.SilentStops, e, "a focus handler may pass the focus on"); return; }
        if (ctx.Project.CodeSets(e, "Focusable", "IsTabStop") || own && ctx.Project.Code.TouchesFocus(e.Name.LocalName))
        {
            ctx.NotJudged(Checks.SilentStops, e, "the code sets whether it can take focus");
            return;
        }
        if (e.Attribute("Theme") is not null || AvaloniaNameRule.StyleMaySet(ctx, e, "IsTabStop", "KeyboardNavigation.IsTabStop", "AutomationProperties.AccessibilityView", "Theme"))
        {
            ctx.NotJudged(Checks.SilentStops, e, FocusStyleHint);
            return;
        }

        var named = AvaloniaNames.NameAttributeCounts((string?)e.Attribute("AutomationProperties.Name")) ? "; its AutomationProperties.Name does not change that" : "";
        if (own)
        {
            // 自己的類別：要改的是類別，報一次（跟 WPF、WinUI 那兩支同一個形狀）
            ctx.Later(Checks.SilentStops + ":" + e.Name.LocalName, e, () => ctx.Report(Kinds.SilentTabStop, e,
                $"<{e.Name.LocalName}> takes a Tab stop but is not a control element in Avalonia's automation tree (it derives from {control}), so a screen reader says nothing there",
                identity: e.Name.LocalName, keyFile: "(class)"));
            return;
        }
        ctx.Report(Kinds.SilentTabStop, e, $"<{e.Name.LocalName}> takes a Tab stop but is not a control element in Avalonia's automation tree, so a screen reader says nothing there{named}");
    }
}

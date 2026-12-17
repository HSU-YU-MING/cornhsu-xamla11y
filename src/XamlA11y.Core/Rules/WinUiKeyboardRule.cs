using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// WinUI／UWP 的鍵盤三組：mouse（只能用滑鼠）、tab-order（Tab 到不了）、silent-stops（停到了卻沒聲音）。
///
/// ⚠ **不是把 WPF 那三支套過來。** 那三支的前提（誰預設停得到 Tab、Enter 會不會觸發點擊、誰在 UIA 樹上）
/// 全是對 WPF 量的，而 WinUI 至少有兩條答案不一樣（第九輪，facts/winui-names.txt 的 tab|／act|／peer| 列）：
/// <c>UserControl</c> 預設**停不到** Tab，以及明寫 <c>AutomationProperties.Name</c> **會**讓 ContentControl 進 UIA 樹。
/// 每一個判斷都對應 <see cref="WinUi"/> 裡一張量過的表；表上沒有的型別不判。
///
/// ⚠ 跟 WPF 那三支**一樣**的部分只有「作者的意圖」那幾道門（拖曳、容器包著真的控制項、清單項目範本、
/// 範本零件、同一份檔案裡有同一個動作的按鈕）—— 那些講的是程式怎麼寫，不是框架怎麼動。
/// </summary>
internal static class WinUiKeyboardRule
{
    /// <summary>滑鼠（指標）那一類的「按這裡」。⚠ RightTapped／Holding 不算：那是叫出選單，鍵盤有自己的路（Shift+F10）。</summary>
    private static readonly string[] Clicks = ["Tapped", "DoubleTapped", "PointerPressed", "PointerReleased"];

    private static readonly string[] KeyEvents = ["KeyDown", "KeyUp", "PreviewKeyDown", "PreviewKeyUp", "CharacterReceived", "AccessKeyInvoked", "ProcessKeyboardAccelerators"];

    private static readonly string[] DragEvents = ["PointerMoved", "ManipulationDelta", "ManipulationStarted", "DragStarting", "DragOver", "Drop"];

    /// <summary>真的控制項：鍵盤停得到而且按得下去的（量到停得到的那張表，扣掉兩個只停不按的）。</summary>
    private static bool IsRealControl(string control) =>
        WinUi.TabStops.Contains(control) && !WinUi.KeysDoNotTap.Contains(control)
        || control is "ListView" or "GridView" or "ListViewItem" or "GridViewItem" or "TreeView" or "TreeViewItem" or "NavigationViewItem" or "MenuFlyoutItem" or "AppBarToggleButton" or "DropDownButton" or "SplitButton";

    public static void Check(Context ctx, XElement e)
    {
        Mouse(ctx, e);
        Tab(ctx, e);
        Silent(ctx, e);
    }

    // ───────────────────────── mouse-only ─────────────────────────

    private static void Mouse(Context ctx, XElement e)
    {
        var (gesture, handler) = ClickOn(e);
        if (gesture is null) return;
        var local = e.Name.LocalName;
        var control = Markup.IsWpf(e) ? local : ctx.Project.BaseOf(e);

        // 真的控制項本來就按得到（Button 上掛 Tapped 是順便）；只判量過「停不到」或「停到了按不下去」的
        if (control is not null && IsRealControl(control)) return;
        if (control is not null && !WinUi.NotTabStops.Contains(control) && !WinUi.KeysDoNotTap.Contains(control))
        {
            ctx.Blocked(Checks.Mouse, e, "this kind has not been measured on WinUI");
            return;
        }

        if (e.Parent is null) { ctx.NotJudged(Checks.Mouse, e, "a handler on the root element"); return; }
        if (Any(e, DragEvents) || (string?)e.Attribute("CanDrag") == "True")
        {
            ctx.NotJudged(Checks.Mouse, e, "looks like a drag gesture (it also handles mouse movement)");
            return;
        }
        if (HasControls(ctx, e))
        {
            ctx.NotJudged(Checks.Mouse, e, "a container around real controls");
            return;
        }
        // 清單項目範本要先問：它的祖先一定是那個清單，而「Enter 由清單處理」比「在控制項裡面」講得準
        if (InItemTemplate(e))
        {
            ctx.NotJudged(Checks.Mouse, e, "inside a list item template (the list may handle Enter or Space)");
            return;
        }
        if (e.Ancestors().Any(a => !Markup.IsPropertyElement(a) && IsRealControl(a.Name.LocalName)))
        {
            ctx.NotJudged(Checks.Mouse, e, "inside a control that the keyboard reaches (whether both do the same is not visible)");
            return;
        }

        // 能不能停到：量到的表。UserControl 明寫 IsTabStop="True" 才停（P_KbUserControlTab）
        var (tabStop, _) = TabStopOf(ctx, e);
        var canFocus = control is not null && WinUi.KeysDoNotTap.Contains(control)
                       && !IsFalse(tabStop) && (control != "UserControl" || IsTrue(tabStop));
        // 自己的鍵盤入口：鍵盤事件（要停得到才收得到）、存取鍵與快速鍵（不必停得到，第九輪量到兩條都會按下去）
        if (HasKeyboardEntry(e) || (canFocus && Any(e, KeyEvents)))
        {
            ctx.NotJudged(Checks.Mouse, e, "has its own keyboard handler (which keys it handles is not visible)");
            return;
        }
        if (Context.ControlTemplateOf(e) is not null)
        {
            ctx.NotJudged(Checks.Mouse, e, "a part of a control template (the control may handle the keyboard itself)");
            return;
        }
        if (handler is not null && SameAction(e, handler))
        {
            ctx.NotJudged(Checks.Mouse, e, "a control in the same file that the keyboard reaches has the same action");
            return;
        }
        if (ctx.Project.CodeSets(e, "KeyDown", "KeyUp", "PreviewKeyDown", "IsTabStop"))
        {
            ctx.Blocked(Checks.Mouse, e, "the code-behind handles keys for it");
            return;
        }
        if (control is null) { ctx.Blocked(Checks.Mouse, e, "a control this tool does not know (declare it in treatAs)", local); return; }

        ctx.Report(Kinds.MouseOnly, e, $"<{local}> reacts to {gesture}{(handler is null ? "" : $" ({Context.Show(handler)})")} but the keyboard "
            + (canFocus ? "can only focus it, not activate it" : "cannot reach it"));
    }

    private static (string? Gesture, string? Handler) ClickOn(XElement e)
    {
        foreach (var c in Clicks)
            if (Handler(e, c) is { } h) return (c, h);
        // Microsoft.Xaml.Interactivity：<i:Interaction.Behaviors><core:EventTriggerBehavior EventName="Tapped">
        foreach (var b in e.Elements().Where(x => x.Name.LocalName.EndsWith("Interaction.Behaviors", StringComparison.Ordinal)).SelectMany(x => x.Elements()))
            if (b.Name.LocalName == "EventTriggerBehavior" && (string?)b.Attribute("EventName") is { } ev && Clicks.Contains(ev))
                return (ev, b.Elements().FirstOrDefault(a => a.Name.LocalName == "InvokeCommandAction")?.Attribute("Command")?.Value);
        return (null, null);
    }

    private static string? Handler(XElement e, string ev) =>
        e.Attributes().FirstOrDefault(a => !a.IsNamespaceDeclaration && a.Value.Length > 0
            && (a.Name.LocalName == ev || a.Name.LocalName == "UIElement." + ev))?.Value;

    private static bool Any(XElement e, string[] events) => events.Any(ev => Handler(e, ev) is not null);

    /// <summary>存取鍵或 KeyboardAccelerator：不必停得到 Tab 也按得到（act|P_KbAccessKey、act|P_KbAccel）。</summary>
    private static bool HasKeyboardEntry(XElement e) =>
        (string?)e.Attribute("AccessKey") is { Length: > 0 }
        || e.Elements().Any(c => c.Name.LocalName.EndsWith(".KeyboardAccelerators", StringComparison.Ordinal) && c.Elements().Any());

    /// <summary>
    /// 裡面有真的控制項：框架的，**或專案自己的控制項類別**（UserControl／Control 的子類別）。
    /// ⚠ 第一版只認框架的型別名，於是 powertoys ShortcutGuide 那個「點外面就關閉」的 Grid 被報成只能用滑鼠 ——
    ///   它包著兩個專案自己的面板，而 Esc 在 code-behind 的 PreviewKeyDown 裡處理（語料實查）。
    /// </summary>
    private static bool HasControls(Context ctx, XElement root)
    {
        foreach (var d in root.Elements())
        {
            if (Markup.IsPropertyElement(d))
            {
                var name = d.Name.LocalName[(d.Name.LocalName.IndexOf('.') + 1)..];
                if (name is "ContextFlyout" or "Flyout" or "Resources" or "Style" or "KeyboardAccelerators" or "Behaviors") continue;
            }
            else if (IsRealControl(d.Name.LocalName)
                     || !Markup.IsWpf(d) && ctx.Project.BaseOf(d) is { } b && (IsRealControl(b) || b is "UserControl" or "Control" or "ContentControl"))
                return true;
            if (HasControls(ctx, d)) return true;
        }
        return false;
    }

    /// <summary>清單項目的範本裡：項目自己停得到，Enter 可能由清單處理（ItemClick）。沒量過，不判。</summary>
    private static bool InItemTemplate(XElement e) =>
        e.Ancestors().FirstOrDefault(a => a.Name.LocalName == "DataTemplate") is { } t
        && (t.Parent?.Name.LocalName.EndsWith(".ItemTemplate", StringComparison.Ordinal) == true || t.Attribute(Markup.XKey) is not null || t.Attribute("DataType") is not null || t.Attributes().Any(a => a.Name.LocalName == "DataType"));

    /// <summary>同一份檔案裡停得到的控制項（或快速鍵）做同一件事：Click／Command／Invoked 一樣。</summary>
    private static bool SameAction(XElement e, string action)
    {
        var a = string.Concat(action.Where(c => !char.IsWhiteSpace(c)));
        return e.Document!.Root!.Descendants().Any(d => d != e
            && (IsRealControl(d.Name.LocalName) && (Same(d, "Click") || Same(d, "Command")) && (string?)d.Attribute("IsTabStop") != "False"
                || d.Name.LocalName == "KeyboardAccelerator" && Same(d, "Invoked")));

        bool Same(XElement d, string attr) => (string?)d.Attribute(attr) is { } v && string.Concat(v.Where(c => !char.IsWhiteSpace(c))) == a;
    }

    // ───────────────────────── 樣式 ─────────────────────────
    //
    // ⚠ WinUI 的檔**不進** Project.Styles（那張索引是 WPF 的，Project.Load 的註解寫著）。
    //   第一版因此完全沒看樣式，語料上立刻有假紅燈：powertoys 的 TransientSurface 自己的預設樣式
    //   寫著 <Setter Property="IsTabStop" Value="False"/>，被報成「停得到卻沒聲音」。
    //   這裡只回答一個問題 —— **樣式有沒有設 IsTabStop、設成什麼** —— 而且讀不準的時候一律說讀不準，
    //   不猜：那個方向的錯是假紅燈。

    private sealed record StyleInfo(string? Key, string? Target, string? BasedOn, string? TabStop);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Project, List<StyleInfo>> Index = [];

    private static List<StyleInfo> StylesOf(Project p) => Index.GetValue(p, project =>
    [
        .. project.NamesOnlyDocs.SelectMany(d => d.Root.Descendants()).Where(s => s.Name.LocalName == "Style").Select(s => new StyleInfo(
            (string?)s.Attribute(Markup.XKey),
            Local((string?)s.Attribute("TargetType")),
            KeyOf((string?)s.Attribute("BasedOn")),
            // ⚠ 只認樣式**自己的** Setter：Descendants 會撈到範本裡 VisualState 的 Setter 與巢狀樣式
            s.Elements().SelectMany(x => x.Name.LocalName == "Style.Setters" ? x.Elements() : [x])
                .FirstOrDefault(x => x.Name.LocalName == "Setter" && Local((string?)x.Attribute("Property")) == "IsTabStop") is { } setter
                ? (string?)setter.Attribute("Value") ?? "{}" : null)),
    ]);

    private static string? Local(string? type) => type is null ? null : type[(type.LastIndexOf(':') + 1)..].Trim();

    /// <summary><c>{StaticResource K}</c>／<c>{ThemeResource K}</c> → K；其餘寫法 null。</summary>
    private static string? KeyOf(string? markup)
    {
        if (markup is null) return null;
        var t = markup.Trim();
        foreach (var head in (ReadOnlySpan<string>)["{StaticResource ", "{ThemeResource "])
            if (t.StartsWith(head, StringComparison.Ordinal) && t.EndsWith('}'))
                return t[head.Length..^1].Trim() is { Length: > 0 } k && !k.Contains('=') ? k : null;
        return null;
    }

    /// <summary>
    /// 這個元素的 IsTabStop 是什麼：本地值優先，再看它的具名樣式（跟著 BasedOn），再看隱含樣式。
    /// 回 <c>(null, false)</c> = 沒有人設；<c>(_, true)</c> = 讀不準（樣式在專案外、好幾份說法不一）。
    /// </summary>
    private static (string? Value, bool Unreadable) TabStopOf(Context ctx, XElement e)
    {
        if ((string?)e.Attribute("IsTabStop") is { } local) return (local, false);
        var styles = StylesOf(ctx.Project);
        if ((string?)e.Attribute("Style") is { } style)
        {
            var key = KeyOf(style);
            if (key is null) return (null, true);
            var found = styles.Where(s => s.Key == key).ToList();
            if (found.Count == 0) return (null, true);                     // 樣式在專案外（函式庫、系統主題）
            return Chain(styles, found);
        }
        // 隱含樣式：哪一份套得到它，這裡不算範圍 —— 只要有任何一份同型別的隱含樣式設了就照它，說法不一就讀不準。
        // ⚠ 隱含樣式常常只寫 BasedOn，Setter 在具名的那一份（powertoys 的 TransientSurface 就是）—— 一定要跟著走
        var implicits = styles.Where(s => s.Key is null && s.Target == e.Name.LocalName).ToList();
        return implicits.Count == 0 ? (null, false) : Chain(styles, implicits);
    }

    /// <summary>沿著 BasedOn 往上找第一個設了 IsTabStop 的。BasedOn 指到專案外的鍵 = 鏈到此為止（那是系統的樣式，量的就是它）。</summary>
    private static (string? Value, bool Unreadable) Chain(List<StyleInfo> styles, List<StyleInfo> start)
    {
        var values = new HashSet<string?>();
        foreach (var first in start)
        {
            var cur = first;
            for (var depth = 0; depth < 16; depth++)
            {
                if (cur.TabStop is { } v) { values.Add(v); break; }
                if (cur.BasedOn is not { } b) break;
                var next = styles.Where(s => s.Key == b).ToList();
                if (next.Count == 0) break;
                if (next.Select(s => s.TabStop).Distinct().Count() > 1) return (null, true);
                cur = next[0];
            }
        }
        return values.Count switch { 0 => (null, false), 1 => (values.First(), false), _ => (null, true) };
    }

    private static bool IsFalse(string? v) => string.Equals(v?.Trim(), "False", StringComparison.OrdinalIgnoreCase);

    private static bool IsTrue(string? v) => string.Equals(v?.Trim(), "True", StringComparison.OrdinalIgnoreCase);

    /// <summary>不在 Tab 走得到的畫面上：提示裡的、放在資源裡等人拿的（跟 WPF 那支 SilentRule 同一個判法）。</summary>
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

    // ───────────────────────── not-in-tab-order ─────────────────────────

    private static void Tab(Context ctx, XElement e)
    {
        var control = e.Name.LocalName;
        if (!Markup.IsWpf(e) || !WinUi.TabStopFalseMeasured.Contains(control) || e.Parent is null) return;
        var tabStop = (string?)e.Attribute("IsTabStop");
        if (tabStop is null) return;                       // 沒設的不算「檢查過」：不然每個控制項都自動通過
        if (Markup.IsMarkup(tabStop)) { ctx.NotJudged(Checks.TabOrder, e, "Focusable or IsTabStop is bound"); return; }
        if (!string.Equals(tabStop, "False", StringComparison.OrdinalIgnoreCase)) { ctx.Pass(Checks.TabOrder, e); return; }

        if (Context.ControlTemplateOf(e) is not null) { ctx.NotJudged(Checks.TabOrder, e, "a template part"); return; }
        if (control is "TextBox" or "PasswordBox" && (string?)e.Attribute("IsReadOnly") == "True") { ctx.NotJudged(Checks.TabOrder, e, "read-only text"); return; }
        // 量過：存取鍵與快速鍵都按得下去（act|P_KbAccessKey|alt-q|click=1、act|P_KbAccel|ctrl-j|click=1）
        if ((string?)e.Attribute("AccessKey") is { Length: > 0 }) { ctx.Pass(Checks.TabOrder, e, "it has an access key"); return; }
        if (e.Elements().Any(c => c.Name.LocalName.EndsWith(".KeyboardAccelerators", StringComparison.Ordinal) && c.Elements().Any()))
        {
            ctx.Pass(Checks.TabOrder, e, "it has a keyboard accelerator");
            return;
        }
        if (((string?)e.Attribute("Click") ?? (string?)e.Attribute("Command")) is { } action && SameAction(e, action))
        {
            ctx.Pass(Checks.TabOrder, e, "another control in the same file has the same action");
            return;
        }
        if (InItemTemplate(e)) { ctx.NotJudged(Checks.TabOrder, e, "inside a list item template (the list may handle the keys)"); return; }

        ctx.Report(Kinds.NotInTabOrder, e, $"<{control}> has IsTabStop=\"False\", so Tab never reaches it");
    }

    // ───────────────────────── silent-tab-stop ─────────────────────────

    private static void Silent(Context ctx, XElement e)
    {
        if (e.Parent is null) return;
        var own = !Markup.IsWpf(e);
        // 專案自己的類別：ControlOf 在類別自己換了 AutomationPeer 的時候回 null —— 那種有節點，不是候選
        var control = own ? ctx.Project.ControlOf(e) : e.Name.LocalName;
        if (control is null || !WinUi.SilentStops.Contains(control)) return;

        if (ctx.IsMouseOnly(e)) return;                    // 同一個元素已經報了只能用滑鼠，不再報一次
        var (tabStop, unreadable) = TabStopOf(ctx, e);
        if (IsFalse(tabStop)) return;
        // UserControl 預設停不到（P_KbUserControl 不在 tab| 列裡），明寫 True 才停
        if (control == "UserControl" && !IsTrue(tabStop) && !unreadable) return;
        // ⚠ 跟 WPF 相反：WinUI 上寫了 Name 就進樹（P_KbNamedContentControl 量到 Group）
        if ((string?)e.Attribute("AutomationProperties.Name") is { Length: > 0 }) { ctx.Pass(Checks.SilentStops, e, "AutomationProperties.Name puts it in the UI Automation tree"); return; }
        if (e.AncestorsAndSelf().Any(a => (string?)a.Attribute("Visibility") == "Collapsed" || string.Equals((string?)a.Attribute("IsEnabled"), "False", StringComparison.OrdinalIgnoreCase))) return;

        if (NeverReached(e)) return;
        if (unreadable) { ctx.NotJudged(Checks.SilentStops, e, "its style is outside the project"); return; }
        if (Markup.IsMarkup(tabStop)) { ctx.NotJudged(Checks.SilentStops, e, "Focusable or IsTabStop is bound"); return; }
        // ⚠ 自己的類別：建構式裡寫 IsTabStop = false 很常見（powertoys 的 IconBox 就是），那一行在 .cs 裡
        if (ctx.Project.CodeSets(e, "IsTabStop") || own && ctx.Project.Code.TouchesFocus(e.Name.LocalName))
        {
            ctx.NotJudged(Checks.SilentStops, e, "the code sets whether it can take focus");
            return;
        }
        if (e.Attributes().Any(a => a.Name.LocalName is "GotFocus")) { ctx.NotJudged(Checks.SilentStops, e, "a focus handler may pass the focus on"); return; }
        if (Context.ControlTemplateOf(e) is not null) { ctx.NotJudged(Checks.SilentStops, e, "a template part"); return; }
        if (InItemTemplate(e)) { ctx.NotJudged(Checks.SilentStops, e, "inside a list item template (the list may handle the keys)"); return; }
        if (e.Ancestors().Any(a => (string?)a.Attribute("TabFocusNavigation") is "Once")) { ctx.NotJudged(Checks.SilentStops, e, "inside a container that limits Tab"); return; }

        if (own)
        {
            // 自己的類別：要改的是類別，報一次（跟 WPF 那支同一個形狀）
            ctx.Later(Checks.SilentStops + ":" + e.Name.LocalName, e, () => ctx.Report(Kinds.SilentTabStop, e,
                $"<{e.Name.LocalName}> takes a Tab stop but is not in the UI Automation tree (it derives from {control} and has no AutomationPeer), so a screen reader says nothing there",
                identity: e.Name.LocalName, keyFile: "(class)"));
            return;
        }
        ctx.Report(Kinds.SilentTabStop, e, $"<{e.Name.LocalName}> takes a Tab stop but is not in the UI Automation tree, so a screen reader says nothing there");
    }
}

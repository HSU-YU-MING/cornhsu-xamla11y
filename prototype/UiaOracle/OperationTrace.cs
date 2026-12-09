using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Walk;

namespace UiaOracle;

/// <summary>
/// 產出端的第二段：操作軌跡（共用格式的 <c>operation</c>）。沒有這一段，每一份匯出在
/// <c>xamla11y recording</c> 都會記一筆「鍵盤走訪不完整」的採集失敗，兩條鍵盤規則一條都跑不到。
///
/// 走的是 WPF 自己的焦點走訪（<see cref="FrameworkElement.MoveFocus"/> —— 按下 Tab 時
/// KeyboardNavigation 做的就是這件事），**不是**注入真的按鍵事件。差別要說清楚：自己處理 Tab 的
/// KeyDown 的控制項（AcceptsTab 的 TextBox、DataGrid）實際行為會跟這裡量到的不一樣，那是這一段的盲區。
/// 換成注入按鍵要先把視窗變成前景，等於在建置中途搶走使用者的鍵盤。
///
/// ⚠ **只記 navigate，不記 activate 與對話框，這是刻意的。** 沙箱載的是清理過的 XAML：沒有 code-behind、
/// 沒有命令、沒有事件處理器（`SafeMarkup` 是白名單）。所以在這裡按空白鍵什麼都不會發生 —— 記成
/// <c>activate</c> + <c>succeeded: false</c> 的話，消費端會報「The focused node did not activate.」，
/// 而那個 App 真的跑起來按得動。**那是編造出來的 finding**，比不記更糟（憲法第 2 條）。
/// 不記的那兩種在消費端不會變成「通過」：`DialogFocusRule` 一筆判定都不會產生。
/// </summary>
internal static partial class WindowCheck
{
    /// <summary>一次走訪：寫進畫面資料的 operation，加上焦點實際停過的順序（給靜態走訪對照用）。</summary>
    private sealed record FocusTrace(JsonObject Operation, List<string> Order, bool Complete, bool Hoisted);

    private enum WalkMatch { Same, Differs, StaticPartial }

    private const int MaxStops = 200;

    private static FocusTrace TraceFocus(Loaded loaded, HashSet<string> used, ExportTally t)
    {
        var window = loaded.Window;
        var map = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        var focusOnly = 0;
        var hoisted = false;

        string IdOf(DependencyObject o)
        {
            if (map.TryGetValue(o, out var cached)) return cached;
            // 判過的控制項載入時已經被塞了 AutomationId（Cleaner 做的），兩段用同一個 id 才串得起來。
            // 焦點常常落在範本的零件上（可編輯的 ComboBox 是 PART_EditableTextBox）：那對使用者與螢幕閱讀器
            // 來說就是「焦點在那個 ComboBox 上」，所以往上找第一個有我們 id 的祖先，不要另外發一個 id。
            var auto = Owner(o);
            string id;
            if (auto.Length > 0 && NodeIdRegex().IsMatch(auto)) id = auto;
            else
            {
                // 焦點停在靜態掃描沒判過的東西上（範本的零件、沒名字的按鈕）。那是真的停了，所以要記下來；
                // 但它沒有任何量測，所以不會進 controls —— 一段量測都沒有的控制項是輸入錯誤。
                var name = o is FrameworkElement { Name: { } n } ? n : "";
                id = name.Length > 0 && NodeIdRegex().IsMatch(name) && used.Add(name)
                    ? name
                    : Unique("f" + focusOnly++, used);
                t.FocusOnly++;
            }
            map[o] = id;
            if (loaded.Hoisted.Contains(id)) hoisted = true;
            return id;
        }

        // 焦點可能跑進巢狀的焦點範圍（Menu、ToolBar 各自是一個範圍）：那時候 window 這一層的
        // FocusManager.GetFocusedElement 回 null，而真的焦點在 Keyboard.FocusedElement 上。
        // 兩個都讀不到就是讀不到，不要寫成「沒有焦點」。
        static DependencyObject? Focused(Window w) =>
            w.IsKeyboardFocusWithin && Keyboard.FocusedElement is DependencyObject k
                ? k
                : FocusManager.GetFocusedElement(w) as DependencyObject;

        static string Owner(DependencyObject? o)
        {
            for (var n = 0; o is not null && n < 40; n++, o = VisualTreeHelper.GetParent(o) ?? LogicalTreeHelper.GetParent(o))
                if (AutomationProperties.GetAutomationId(o) is { Length: > 0 } id) return id;
            return "";
        }

        var clock = Stopwatch.StartNew();
        var started = window.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        UiaOracle.Host.Pump();
        var first = Focused(window);
        var elapsed = clock.Elapsed.TotalMilliseconds;

        var steps = new JsonArray();
        var order = new List<string>();
        var complete = false;
        if (started && first is not null)
        {
            var seen = new HashSet<object>(ReferenceEqualityComparer.Instance) { first };
            order.Add(IdOf(first));
            var current = first;
            for (var i = 0; i < MaxStops; i++)
            {
                var beforeId = IdOf(current);
                var moved = current switch
                {
                    UIElement u => u.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)),
                    ContentElement ce => ce.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)),
                    _ => false,
                };
                UiaOracle.Host.Pump();
                var after = Focused(window);
                var afterId = after is null ? null : IdOf(after);
                steps.Add(new JsonObject
                {
                    ["id"] = "s" + (i + 1),
                    ["key"] = "Tab",
                    ["action"] = "navigate",
                    ["state"] = "observed",
                    ["succeeded"] = moved && afterId != beforeId,
                    ["focusBefore"] = new JsonObject { ["state"] = "observed", ["focusedControl"] = beforeId },
                    // 讀不到焦點在哪（視窗被搶走、焦點跑進讀不到的範圍）是「沒讀到」，不是「沒有焦點」。
                    ["focusAfter"] = afterId is null
                        ? new JsonObject { ["state"] = moved ? "readFailed" : "noFocus" }
                        : new JsonObject { ["state"] = "observed", ["focusedControl"] = afterId },
                });
                t.Steps++;
                // 走不下去（焦點陷阱）或焦點掉了：這一圈沒走完，所以不能說 complete ——
                // 說了的話消費端會拿「每個必要節點都到過」當結論，把陷阱藏起來。
                if (!moved || after is null) break;
                if (!seen.Add(after)) { complete = true; break; }
                order.Add(afterId!);
                current = after;
            }
        }

        var operation = new JsonObject
        {
            // complete 的意思是「整圈焦點走完了」：繞回已經停過的元素才算。撞到上限、走不下去、
            // 第一站就沒落下來都是 incomplete，消費端看到就不信這份軌跡，那是對的。
            ["state"] = complete && !hoisted ? "complete" : "incomplete",
            ["steps"] = steps,
            ["wait"] = new JsonObject
            {
                ["state"] = "observed",
                ["condition"] = "the window moved focus to its first tab stop",
                ["elapsedMs"] = elapsed,
                ["satisfied"] = started && first is not null,
            },
        };
        return new FocusTrace(operation, order, complete && !hoisted, hoisted);
    }

    /// <summary>
    /// 靜態走訪（<see cref="TabWalk"/>）預測的順序，跟實際停過的順序比 —— 只比兩邊都認得的那些元素。
    ///
    /// ⚠ 這是對照，不是閘門，而且**靜態走訪自己說它沒走完的時候不拿它當對照**：它會回報走訪被截斷、
    /// 撞到焦點陷阱、幾站一開始是藏起來的、幾站在快顯裡要另外走。那幾種情況下報「不一致」就是把
    /// 「我沒看到」寫成「看到了不一樣」—— 憲法第 2 條擋的正是這個，而且那種雜訊會讓人把對照關掉。
    /// </summary>
    private static (WalkMatch Match, string? Why, string Predicted, string Observed) CompareCycle(
        Project project, XamlDoc doc, Dictionary<XElement, string> ids, List<string> order)
    {
        var controlIds = ids.Values.ToHashSet(StringComparer.Ordinal);
        var observed = string.Join(" > ", order.Where(controlIds.Contains));
        WalkResult walk;
        try { walk = TabWalk.Of(project, doc); }
        catch (Exception ex)
        {
            return (WalkMatch.StaticPartial, "the static walk threw: " + ex.GetBaseException().Message.Split((char)10)[0], "", observed);
        }

        var predictedIds = walk.Stops.Where(s => ids.ContainsKey(s.Element)).Select(s => ids[s.Element]).ToList();
        var predicted = string.Join(" > ", predictedIds);
        var why = walk switch
        {
            { Cut: true } => "the static walk did not finish (too large)",
            { Trap: not null } => "the static walk stopped at a focus trap",
            { After: > 0 } => $"the static walk left {walk.After} stop(s) after it",
            { LeftOut: > 0 } => $"{walk.LeftOut} stop(s) start hidden or disabled",
            { InPopups: > 0 } => $"{walk.InPopups} stop(s) are in popups, walked separately",
            _ => walk.Stops.Any(s => s.Kind != WalkKind.Stop) ? "the static walk is unsure about some stops" : null,
        };
        if (why is not null) return (WalkMatch.StaticPartial, why, predicted, observed);

        var observedIds = order.Where(controlIds.Contains).ToList();
        if (observedIds.Count != predictedIds.Count) return (WalkMatch.Differs, null, predicted, observed);
        if (observedIds.Count == 0) return (WalkMatch.Same, null, predicted, observed);
        // 一圈的起點不固定（實際走訪從 MoveFocus(First) 開始），所以比的是「轉一轉是不是同一圈」。
        for (var shift = 0; shift < predictedIds.Count; shift++)
            if (!observedIds.Where((id, i) => id != predictedIds[(i + shift) % predictedIds.Count]).Any())
                return (WalkMatch.Same, null, predicted, observed);
        return (WalkMatch.Differs, null, predicted, observed);
    }
}

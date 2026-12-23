// 用法：winuia <pid> <輸出檔>（另有兩個給 nvda-avalonia.mjs 用的：winuia front <pid> 把那個視窗叫到前景；winuia focus 印目前焦點）。
// winuia <pid> <輸出檔>：從 Windows 的 UI Automation 讀那個程式的視窗樹（Raw view）：
// AutomationId 以 P_ 開頭的元素（= Avalonia 探針的 Name）各印一列，底下 4 層也印。欄位跟 MacAX 對得上：
// 類型、Name、HelpText、Value（ValuePattern）、LabeledBy 的名稱、能不能用鍵盤到、算不算控制項元素。
using System.Windows.Automation;

if (args is ["focus"])
{
    // 印「程序 ID|最近的探針（AutomationId 以 P_ 開頭的祖先，含自己）|自己的 AutomationId|類型|名稱」
    var f = Get2(() => AutomationElement.FocusedElement);
    if (f is null) { Console.WriteLine("-|-|-|-|-"); return 0; }
    var probe = "-";
    for (var e = f; e is not null && e != AutomationElement.RootElement; e = TreeWalker.RawViewWalker.GetParent(e))
    {
        var aid = Get(() => e.Current.AutomationId);
        if (aid is not null && aid.StartsWith("P_", StringComparison.Ordinal)) { probe = aid; break; }
    }
    Console.WriteLine(string.Join('|', Get(() => f.Current.ProcessId.ToString()) ?? "-", probe, Show(Get(() => f.Current.AutomationId)),
        Get(() => f.Current.ControlType.ProgrammaticName.Replace("ControlType.", "")) ?? "-", Show(Get(() => f.Current.Name))));
    return 0;
}
if (args is ["front", var fp] && int.TryParse(fp, out var frontPid))
{
    var w = AutomationElement.RootElement.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, frontPid));
    if (w is null) { Console.Error.WriteLine("window not found"); return 3; }
    try { w.SetFocus(); } catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 4; }
    return 0;
}
if (args.Length != 2 || !int.TryParse(args[0], out var pid)) { Console.Error.WriteLine("usage: winuia <pid> <out>"); return 2; }
var lines = new List<string>();
var walker = TreeWalker.RawViewWalker;
var window = AutomationElement.RootElement.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
if (window is null) { Console.Error.WriteLine("window not found"); return 3; }
lines.Add($"# winuia pid {pid}");
var visited = 0;
Walk(window, 0);
lines.Add($"# visited {visited}");
System.IO.File.WriteAllLines(args[1], lines);
return 0;

void Walk(AutomationElement e, int depth)
{
    visited++;
    if (depth > 80) return;
    var id = Get(() => e.Current.AutomationId);
    if (id is not null && id.StartsWith("P_", StringComparison.Ordinal))
    {
        lines.Add(Row(e, "uia", id, 0));
        Sub(e, id, 1);
    }
    for (var c = walker.GetFirstChild(e); c is not null; c = walker.GetNextSibling(c)) Walk(c, depth + 1);
}

void Sub(AutomationElement e, string id, int depth)
{
    if (depth > 4) return;
    for (var c = walker.GetFirstChild(e); c is not null; c = walker.GetNextSibling(c)) { lines.Add(Row(c, "sub", id, depth)); Sub(c, id, depth + 1); }
}

string Row(AutomationElement e, string tag, string id, int depth)
{
    var cur = e.Current;
    var value = e.TryGetCurrentPattern(ValuePattern.Pattern, out var vp) ? Get(() => ((ValuePattern)vp).Current.Value) : null;
    var toggle = e.TryGetCurrentPattern(TogglePattern.Pattern, out var tp) ? Get(() => ((TogglePattern)tp).Current.ToggleState.ToString()) : null;
    var labeledBy = Get(() => cur.LabeledBy?.Current.Name);
    return string.Join('|', tag, id, depth.ToString(),
        Get(() => cur.ControlType.ProgrammaticName.Replace("ControlType.", "")) ?? "-",
        "name=" + Show(Get(() => cur.Name)), "help=" + Show(Get(() => cur.HelpText)), "value=" + Show(value),
        "toggle=" + Show(toggle), "labeledby=" + Show(labeledBy),
        "focusable=" + (Get(() => cur.IsKeyboardFocusable.ToString().ToLowerInvariant()) ?? "-"),
        "ctrl=" + (Get(() => cur.IsControlElement.ToString().ToLowerInvariant()) ?? "-"),
        "content=" + (Get(() => cur.IsContentElement.ToString().ToLowerInvariant()) ?? "-"),
        "uiaid=" + Show(Get(() => cur.AutomationId)));
}

static string? Get(Func<string?> f) { try { return f(); } catch { return null; } }

static T? Get2<T>(Func<T> f) where T : class { try { return f(); } catch { return null; } }

static string Show(string? s)
{
    if (string.IsNullOrEmpty(s)) return "-";
    var sb = new System.Text.StringBuilder();
    foreach (var ch in s) sb.Append(ch < 0x21 || ch > 0x7E || ch == '|' ? $"U+{(int)ch:X4}" : ch.ToString());
    return sb.ToString();
}

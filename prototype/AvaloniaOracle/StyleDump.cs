// 第九輪（2026-12-23）：--styles 印出主題（與疊上去的附屬主題）實際帶了哪些全域樣式與隱含 ControlTheme。
// 用途：附屬主題的套件只有編譯過的 dll，讀不到 .axaml 原始碼；載進來之後直接問它的物件，答案就是那一版真的帶的東西。
// style|<所屬主題>|<選擇器>|<設了哪些屬性>    —— 全域樣式（巢狀的照父選擇器接起來印）
// theme|<所屬主題>|<鍵>|<TargetType>         —— 資源裡的 ControlTheme；鍵是型別的那些會自動套到那個型別上
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;

internal static class StyleDump
{
    public static int Run()
    {
        var lines = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var style in Application.Current!.Styles)
        {
            var owner = style.GetType().Name;
            Walk(style, owner, null, lines, 0);
        }
        foreach (var l in lines)
        {
            Console.WriteLine(l);
        }
        Console.Error.WriteLine($"{lines.Count} line(s)");
        return 0;
    }

    private static void Walk(IStyle s, string owner, string? parent, ISet<string> lines, int depth)
    {
        if (depth > 40)
        {
            return;
        }
        switch (s)
        {
            case StyleInclude inc:
                if (inc.Loaded is { } loaded)
                {
                    Walk(loaded, owner, parent, lines, depth + 1);
                }
                break;
            case Style st:
                var sel = st.Selector?.ToString() ?? "";
                var full = parent is null ? sel : sel.Replace("^", parent, StringComparison.Ordinal);
                var props = string.Join(",", st.Setters.OfType<Setter>().Select(x => x.Property?.Name).Where(x => x is not null).Distinct().OrderBy(x => x, StringComparer.Ordinal));
                lines.Add($"style|{owner}|{full}|{props}");
                Resources(st.Resources, owner, lines, depth + 1);
                foreach (var c in st.Children)
                {
                    Walk(c, owner, full, lines, depth + 1);
                }
                break;
            case Styles ss:
                Resources(ss.Resources, owner, lines, depth + 1);
                foreach (var c in ss)
                {
                    Walk(c, owner, parent, lines, depth + 1);
                }
                break;
        }
    }

    private static void Resources(IResourceDictionary? d, string owner, ISet<string> lines, int depth)
    {
        if (d is null || depth > 40)
        {
            return;
        }
        foreach (var key in d.Keys.ToArray())
        {
            if (d.TryGetResource(key, null, out var v) && v is ControlTheme ct)
            {
                var k = key is Type t ? "{x:Type " + t.FullName + "}" : key.ToString();
                lines.Add($"theme|{owner}|{k}|{ct.TargetType?.FullName}");
            }
        }
        foreach (var m in d.MergedDictionaries)
        {
            switch (m)
            {
                case ResourceInclude ri when ri.Loaded is IResourceDictionary rd:
                    Resources(rd, owner, lines, depth + 1);
                    break;
                case IResourceDictionary rd:
                    Resources(rd, owner, lines, depth + 1);
                    break;
            }
        }
        foreach (var td in d.ThemeDictionaries.Values)
        {
            if (td is IResourceDictionary rd)
            {
                Resources(rd, owner, lines, depth + 1);
            }
            else if (td is ResourceInclude ri && ri.Loaded is IResourceDictionary rl)
            {
                Resources(rl, owner, lines, depth + 1);
            }
        }
    }
}

using System.Runtime.CompilerServices;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// WinUI 檔裡的樣式，只回答一個問題：**某個屬性被樣式設成什麼**。鍵盤規則問 IsTabStop、焦點規則問
/// UseSystemFocusVisuals 與 FocusVisualPrimary*，共用這一份（第一版只在鍵盤規則裡、只認 IsTabStop）。
///
/// ⚠ WinUI 的檔**不進** Project.Styles（那張索引是 WPF 的，Project.Load 的註解寫著）。
///   第一版的鍵盤規則因此完全沒看樣式，語料上立刻有假紅燈：powertoys 的 TransientSurface 自己的預設樣式
///   寫著 <c>&lt;Setter Property="IsTabStop" Value="False"/&gt;</c>，被報成「停得到卻沒聲音」。
///   讀不準的時候一律說讀不準，不猜：那個方向的錯是假紅燈。
/// </summary>
internal static class WinUiStyles
{
    internal sealed record Info(XElement Element, string? Key, string? Target, string? BasedOn, IReadOnlyDictionary<string, XElement> Setters);

    /// <summary>
    /// 一個專案的 WinUI 樣式，照鍵、照型別（隱含樣式）分好，另外記住查過的答案。
    /// ⚠ 以前只有一張清單，每一次「這個鍵是哪幾份」「這個型別的隱含樣式是哪幾份」都把全部樣式掃一遍，
    ///   而每個元素、每一段 BasedOn 都要問 —— 樣式 × 元素 × BasedOn（自動安全審查抓到的）。
    ///   兩張表的每一格都照原本清單的順序，所以 <c>Where(…).ToList()</c> 換成查表答案一樣。
    /// </summary>
    internal sealed class Table
    {
        public required List<Info> All { get; init; }
        public Dictionary<string, List<Info>> ByKey { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<Info>> Implicit { get; } = new(StringComparer.Ordinal);
        public Dictionary<(string Kind, string Id, string Property, string? Owner), (string? Value, bool Unreadable, XElement? From)> Found { get; } = [];
        public Dictionary<(bool Keyed, string Id), List<Info>> Chains { get; } = [];
        public Dictionary<XElement, string?> OwnerOf { get; } = new(ReferenceEqualityComparer.Instance);

        public List<Info> Keyed(string key) => ByKey.GetValueOrDefault(key) ?? [];
        public List<Info> ImplicitFor(string type) => Implicit.GetValueOrDefault(type) ?? [];
    }

    private static readonly ConditionalWeakTable<Project, Table> Index = [];

    public static Table Of(Project p) => Index.GetValue(p, project =>
    {
        var table = new Table
        {
            All =
            [
                .. project.NamesOnlyDocs.SelectMany(d => d.Root.Descendants()).Where(s => s.Name.LocalName == "Style").Select(s =>
                {
                    var setters = new Dictionary<string, XElement>(StringComparer.Ordinal);
                    // ⚠ 只認樣式**自己的** Setter：Descendants 會撈到範本裡 VisualState 的 Setter 與巢狀樣式
                    foreach (var x in s.Elements().SelectMany(x => x.Name.LocalName == "Style.Setters" ? x.Elements() : [x]))
                        if (x.Name.LocalName == "Setter" && Local((string?)x.Attribute("Property")) is { Length: > 0 } p)
                            setters[p] = x;
                    return new Info(s, (string?)s.Attribute(Markup.XKey), Local((string?)s.Attribute("TargetType")), KeyOf((string?)s.Attribute("BasedOn")), setters);
                }),
            ],
        };
        foreach (var info in table.All)
        {
            if (info.Key is { } key)
            {
                if (!table.ByKey.TryGetValue(key, out var list)) table.ByKey[key] = list = [];
                list.Add(info);
            }
            else if (info.Target is { } target)
            {
                if (!table.Implicit.TryGetValue(target, out var list)) table.Implicit[target] = list = [];
                list.Add(info);
            }
        }
        return table;
    });

    public static string? Local(string? type) => type is null ? null : type[(type.LastIndexOf(':') + 1)..].Trim();

    /// <summary><c>{StaticResource K}</c>／<c>{ThemeResource K}</c> → K；其餘寫法 null。</summary>
    public static string? KeyOf(string? markup)
    {
        if (markup is null) return null;
        var t = markup.Trim();
        foreach (var head in (ReadOnlySpan<string>)["{StaticResource ", "{ThemeResource "])
            if (t.StartsWith(head, StringComparison.Ordinal) && t.EndsWith('}'))
                return t[head.Length..^1].Trim() is { Length: > 0 } k && !k.Contains('=') ? k : null;
        return null;
    }

    /// <summary>
    /// 這個元素的 <paramref name="property"/> 是什麼：本地值優先，再看它的具名樣式（跟著 BasedOn），再看隱含樣式。
    /// 回 <c>(null, false)</c> = 沒有人設；<c>(_, true)</c> = 讀不準（樣式在專案外、好幾份說法不一）。
    /// </summary>
    public static (string? Value, bool Unreadable) ValueOf(Context ctx, XElement e, string property)
    {
        var (value, unreadable, _) = Find(ctx, e, property);
        return (value, unreadable);
    }

    /// <summary>
    /// 跟 <see cref="ValueOf"/> 一樣，另外回**是哪一行設的**：本地值是元素自己，樣式的是那個 Setter。
    /// 焦點規則要報在那一行 —— 修的地方只有一個（跟 WPF 那支 FocusRule 同一條設計）。
    /// </summary>
    /// <param name="sameProject">
    /// 隱含樣式只算**同一個專案**（往上最近的專案檔）裡的。⚠ 預設關：鍵盤與焦點兩支是用整個資料夾凍過語料的。
    /// 第十二輪「名稱含畫面的字」要它 —— powertoys 的 PowerRename 在自己的 App.xaml 換掉了 Button 的範本，
    /// 不分專案的話整個 repo 的 Button 都被當成「範本換了、不比」，EnvironmentVariables 那個真問題就被藏掉。
    /// </param>
    public static (string? Value, bool Unreadable, XElement? From) Find(Context ctx, XElement e, string property, bool sameProject = false)
    {
        if ((string?)e.Attribute(property) is { } local) return (local, false, e);
        var styles = Of(ctx.Project);
        if ((string?)e.Attribute("Style") is { } style)
        {
            var key = KeyOf(style);
            if (key is null) return (null, true, null);
            var found = styles.Keyed(key);
            if (found.Count == 0) return FromSystem(key, e.Name.LocalName, property);   // 樣式在專案外：量過的系統樣式照量到的答，其餘讀不準
            // 答案只看（鍵, 屬性）：同一份樣式的每個使用者都問同一句
            var memoKeyed = ("key", key, property, (string?)null);
            if (!styles.Found.TryGetValue(memoKeyed, out var keyed)) styles.Found[memoKeyed] = keyed = Chain(styles, found, property);
            return keyed;
        }
        // 隱含樣式：哪一份套得到它，這裡不算範圍 —— 只要有任何一份同型別的隱含樣式設了就照它，說法不一就讀不準。
        // ⚠ 隱含樣式常常只寫 BasedOn，Setter 在具名的那一份（powertoys 的 TransientSurface 就是）—— 一定要跟著走
        var owner = sameProject ? ctx.Project.Resw.ProjectOf(StyleIndex.FileOf(e)) : null;
        // 答案只看（型別, 屬性, 要不要同專案, 哪個專案）
        var memo = (sameProject ? "implicit-same" : "implicit", e.Name.LocalName, property, owner);
        if (styles.Found.TryGetValue(memo, out var answer)) return answer;
        var implicits = styles.ImplicitFor(e.Name.LocalName).Where(s =>
            !sameProject || string.Equals(OwnerOf(ctx, styles, s), owner, StringComparison.OrdinalIgnoreCase)).ToList();
        return styles.Found[memo] = implicits.Count == 0 ? (null, false, null) : Chain(styles, implicits, property);
    }

    private static string? OwnerOf(Context ctx, Table styles, Info s)
    {
        if (!styles.OwnerOf.TryGetValue(s.Element, out var owner)) styles.OwnerOf[s.Element] = owner = ctx.Project.Resw.ProjectOf(StyleIndex.FileOf(s.Element));
        return owner;
    }

    /// <summary>沿著 BasedOn 往上找第一個設了這個屬性的。BasedOn 指到專案外的鍵 = 鏈到此為止（那是系統的樣式，量的就是它）。</summary>
    public static (string? Value, bool Unreadable, XElement? From) Chain(Table styles, List<Info> start, string property)
    {
        var values = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var first in start)
        {
            var cur = first;
            for (var depth = 0; depth < 16; depth++)
            {
                if (cur.Setters.TryGetValue(property, out var setter)) { values.TryAdd(ValueOfSetter(setter), setter); break; }
                if (cur.BasedOn is not { } b) break;
                var next = styles.Keyed(b);
                if (next.Count == 0)
                {
                    // ⚠ BasedOn 指到量過的系統樣式：照量到的答（範本那一格不能當成「沒人設」）。其餘專案外的鍵照舊到此為止
                    if (WinUi.SystemStyles.ContainsKey(b) && cur.Target is { } target)
                    {
                        var sys = FromSystem(b, target, property);
                        if (sys.Unreadable) return sys;
                        if (sys.Value is { } v) values.TryAdd(v, cur.Element);
                    }
                    break;
                }
                if (next.Select(s => s.Setters.TryGetValue(property, out var x) ? ValueOfSetter(x) : null).Distinct().Count() > 1) return (null, true, null);
                cur = next[0];
            }
        }
        return values.Count switch { 0 => (null, false, null), 1 => (values.First().Key, false, values.First().Value), _ => (null, true, null) };
    }

    /// <summary>
    /// 量過的系統樣式（<see cref="WinUi.SystemStyles"/>）上這個屬性是什麼。不在表上、套錯型別、或這個屬性沒量過 → 讀不準。
    /// </summary>
    public static (string? Value, bool Unreadable, XElement? From) FromSystem(string key, string control, string property)
    {
        if (!WinUi.SystemStyles.TryGetValue(key, out var style) || style.Target != control) return (null, true, null);
        if (property == "Template") return (WinUi.SystemTemplate, false, null);
        if (property == "Content") return (style.Content, false, null);
        return WinUi.SystemStyleDefaults.Contains(property) ? (null, false, null) : (null, true, null);
    }

    /// <summary>Setter 的值；寫成 <c>&lt;Setter.Value&gt;</c> 元素的回 <c>{}</c>（讀不準，當標記處理）。</summary>
    public static string ValueOfSetter(XElement setter) => (string?)setter.Attribute("Value") ?? "{}";

    /// <summary>這個元素套得到的每一份樣式（具名的跟著 BasedOn、或同型別的隱含樣式）。找不到的不算。</summary>
    public static List<Info> ChainOf(Context ctx, XElement e)
    {
        var styles = Of(ctx.Project);
        // 答案只看（明寫的鍵，或型別）：記住，回複本
        (bool, string)? memo = (string?)e.Attribute("Style") is { } written
            ? KeyOf(written) is { } k ? (true, k) : null
            : (false, e.Name.LocalName);
        if (memo is null) return [];
        if (!styles.Chains.TryGetValue(memo.Value, out var chain)) styles.Chains[memo.Value] = chain = Walk(styles, memo.Value.Item1 ? styles.Keyed(memo.Value.Item2) : styles.ImplicitFor(memo.Value.Item2));
        return [.. chain];
    }

    private static List<Info> Walk(Table styles, List<Info> start)
    {
        var all = new List<Info>();
        var queue = new Queue<Info>(start);
        while (queue.Count > 0 && all.Count < 64)
        {
            var cur = queue.Dequeue();
            if (all.Contains(cur)) continue;
            all.Add(cur);
            if (cur.BasedOn is { } b) foreach (var n in styles.Keyed(b)) queue.Enqueue(n);
        }
        return all;
    }
}

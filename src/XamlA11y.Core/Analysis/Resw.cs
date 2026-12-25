using System.Text.RegularExpressions;
using System.Xml.Linq;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Analysis;

/// <summary>
/// WinUI 的 <c>x:Uid</c> 從 <c>.resw</c> 帶進來的屬性值（第十一輪量過，<c>facts/winui-names.txt</c> 的 <c>P_Uid*</c>）。
///
/// 量到的規則，每一條都是這裡的一行：
/// <list type="bullet">
///   <item>資源蓋過 XAML（<c>P_UidOverride</c>）；資源裡沒有那個鍵就退回 XAML（<c>P_UidMissing</c>）。</item>
///   <item>鍵不分大小寫（<c>uidcase.Content</c> 套到 <c>x:Uid="UidCase"</c>）。</item>
///   <item>屬性可以寫完整的 <c>[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name</c> 或短的
///     <c>AutomationProperties.Name</c>，兩種都有效。</item>
///   <item><c>x:Uid="/Other/Key"</c> 讀 <c>Other.resw</c>，不寫就是 <c>Resources.resw</c>。</item>
/// </list>
///
/// ⚠ **哪一份 .resw 算數**：XAML 往上最近的專案檔（<c>.csproj</c>／<c>.vbproj</c>／<c>.vcxproj</c>）那個資料夾底下的，
///   但不含更深一層的另一個專案。往上找不到專案檔就**不猜**（語料的 powertoys 一個資料夾樹裡有 21 個專案，
///   猜錯一份就是拿別人的字串去判 —— 鍵找不到會退回 XAML，於是報「沒有名稱」，而那是假紅燈）。
/// ⚠ **語言**：en-US，沒有就 en、中性（不在語言資料夾裡的）、再來是字母序第一個。
///   實際念哪一種看使用者的語言，所以各語言對「這個鍵有沒有給名稱」說法不一致的時候，規則要擋著，
///   不能只看挑中的那一份（<see cref="Entry.Disagrees"/>）。
/// </summary>
internal sealed partial class Resw
{
    /// <summary>一份 .resw：<c>Key.Property</c>（小寫、去掉 <c>[using:…]</c>）→ 值。</summary>
    private sealed record Sheet(string File, string Name, string Language, Dictionary<string, Dictionary<string, string>> Keys);

    private readonly Dictionary<string, List<Sheet>> _byProject = new(StringComparer.Ordinal);

    /// <summary>
    /// 往上找不到專案檔的 .resw 放這裡：誰的都不是，但「這個鍵在別的地方有沒有」要看得到它們。
    /// ⚠ 語料的 powertoys 實際踩到：PowerRenameUILib 是 C++ 專案（.vcxproj），它的 .resw 原本整份沒進索引，
    ///   於是 Settings.UI 裡同名的 <c>FileCreationButton</c> 被當成「哪裡都沒有」照判，而那個鍵在 PowerRename 有。
    /// </summary>
    private const string NoOwner = "\0";
    private readonly List<string> _projectDirs;

    public enum Status { Found, NoProject, NoResw, NoSuchFile, Unreadable, ElsewhereOnly }

    /// <summary>查一個 x:Uid 的結果。<see cref="Values"/> 的鍵是屬性名（不分大小寫）。</summary>
    /// <summary>
    /// <c>Languages</c>：同一份 .resw 的每一種語言各給了這個鍵什麼（照挑選的順序，第一個就是 <c>Values</c> 那一份；
    /// 沒有這個鍵的語言給空的 —— 那一種語言退回 XAML）。⚠ 只有「名稱含畫面的字」要它：兩段字**在同一種語言裡**
    /// 才比得起來，拿英文的名稱去比德文的按鈕字會是假紅燈。
    /// </summary>
    public sealed record Entry(Status Status, IReadOnlyDictionary<string, string> Values, IReadOnlySet<string> Disagrees)
    {
        public IReadOnlyList<(string Language, IReadOnlyDictionary<string, string> Values)> Languages { get; init; } = [];
    }

    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();
    private static readonly IReadOnlySet<string> NoDisagreement = new HashSet<string>();

    private Resw(List<string> projectDirs) => _projectDirs = projectDirs;

    public static Resw Load(string root, IReadOnlyList<string> exclude)
    {
        var projects = XamlFiles.Enumerate(root, [".csproj", ".vbproj", ".vcxproj"], exclude)
            .Select(f => XamlFiles.DirOf(XamlFiles.Relative(root, f))).Distinct().ToList();
        var index = new Resw(projects);
        foreach (var file in XamlFiles.Enumerate(root, ".resw", exclude))
        {
            var rel = XamlFiles.Relative(root, file);
            var project = index.ProjectOf(rel) ?? NoOwner;
            XDocument doc;
            try { doc = SafeXml.Load(file); }
            catch (Exception) { continue; }                        // 讀不了的那一份不算有（那個鍵會照「沒有」走，下面另外擋）
            var keys = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var data in doc.Root?.Elements("data") ?? [])
            {
                if ((string?)data.Attribute("name") is not { } name) continue;
                var dot = name.IndexOf('.');
                if (dot <= 0) continue;                            // 沒有屬性段的是給程式碼 GetString 用的，x:Uid 用不到
                var property = StripPrefix(name[(dot + 1)..]);
                if (!keys.TryGetValue(name[..dot], out var props))
                    keys[name[..dot]] = props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                props[property] = data.Element("value")?.Value ?? "";
            }
            var dir = XamlFiles.DirOf(rel);
            var parent = Path.GetFileName(dir.TrimEnd('/'));
            var language = project != NoOwner && dir.Length > project.Length && LanguageTag().IsMatch(parent) ? parent.ToLowerInvariant() : "";
            if (!index._byProject.TryGetValue(project, out var list)) index._byProject[project] = list = [];
            list.Add(new Sheet(rel, Path.GetFileNameWithoutExtension(rel), language, keys));
        }
        return index;
    }

    /// <summary>XAML 檔（相對路徑）上的一個 x:Uid。</summary>
    /// <remarks>
    /// 答案只看（這個檔歸哪個專案, x:Uid），所以記住：WinUI 的規則對同一個元素會問好幾次，而每一次都要把各語言的那一份比一遍、
    /// 找不到的還要掃過每一個別的專案（自動安全審查抓到的）。索引在建好之後不再改。
    /// </remarks>
    public Entry Find(string file, string uid)
    {
        var trimmed = uid.Trim();
        var memo = (ProjectOf(file), trimmed);
        if (_found.TryGetValue(memo, out var known)) return known;
        return _found[memo] = FindIn(memo.Item1, trimmed);
    }

    private readonly Dictionary<(string? Project, string Uid), Entry> _found = [];

    private Entry FindIn(string? owner, string uid)
    {
        var (sheetName, key) = Parse(uid);
        if (key is null) return new(Status.Unreadable, None, NoDisagreement);
        if (owner is not { } project) return new(Status.NoProject, None, NoDisagreement);
        var all = _byProject.GetValueOrDefault(project) ?? [];
        if (all.Count == 0) return new(Status.NoResw, None, NoDisagreement);
        var sheets = all.Where(s => s.Name.Equals(sheetName, StringComparison.OrdinalIgnoreCase)).ToList();
        if (sheets.Count == 0) return new(Status.NoSuchFile, None, NoDisagreement);

        var ordered = sheets.OrderBy(s => Rank(s.Language)).ThenBy(s => s.Language, StringComparer.Ordinal).ThenBy(s => s.File, StringComparer.Ordinal).ToList();
        var chosen = ordered[0];
        var values = chosen.Keys.GetValueOrDefault(key);
        if (values is null && sheets.All(s => !s.Keys.ContainsKey(key))
            && _byProject.Where(p => p.Key != project).Any(p => p.Value.Any(s => s.Keys.ContainsKey(key))))
            return new(Status.ElsewhereOnly, None, NoDisagreement);

        // 各語言對同一個屬性「有沒有」不一致：哪一種會贏看使用者的語言，這裡看不到
        var disagrees = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var properties = sheets.SelectMany(s => s.Keys.GetValueOrDefault(key)?.Keys ?? Enumerable.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var p in properties)
            if (sheets.Select(s => s.Keys.GetValueOrDefault(key)?.ContainsKey(p) == true).Distinct().Count() > 1) disagrees.Add(p);
        return new(Status.Found, values ?? None, disagrees)
        {
            Languages = [.. ordered.Select(s => (s.Language, (IReadOnlyDictionary<string, string>)(s.Keys.GetValueOrDefault(key) ?? None)))],
        };
    }

    /// <summary><c>Key</c> → (Resources, Key)；<c>/File/Key</c> → (File, Key)；其他形狀 → 讀不懂。</summary>
    private static (string Sheet, string? Key) Parse(string uid)
    {
        if (!uid.StartsWith('/')) return uid.Length > 0 && !uid.Contains('/') ? ("Resources", uid) : ("", null);
        var parts = uid.Split('/');
        return parts is ["", { Length: > 0 } sheet, { Length: > 0 } key] ? (sheet, key) : ("", null);
    }

    /// <summary>去掉 <c>[using:Microsoft.UI.Xaml.Automation]</c> 這種前綴（量到完整與短的兩種寫法都有效）。</summary>
    private static string StripPrefix(string property)
    {
        if (!property.StartsWith('[')) return property;
        var close = property.IndexOf(']');
        return close < 0 ? property : property[(close + 1)..];
    }

    private static int Rank(string language) => language switch
    {
        "en-us" => 0,
        "en" => 1,
        "" => 2,
        _ => 3,
    };

    /// <summary>最近的、是這個檔祖先的專案資料夾（最長的那個）。</summary>
    internal string? ProjectOf(string file)
    {
        // 每個檔只算一次：以前每一次查詢都把全部的專案資料夾走一遍，而 WinUI 的規則對每個元素、每份樣式都問
        if (_projectOf.TryGetValue(file, out var known)) return known;
        string? best = null;
        foreach (var dir in _projectDirs)
            if (file.StartsWith(dir, StringComparison.OrdinalIgnoreCase) && (best is null || dir.Length > best.Length)) best = dir;
        return _projectOf[file] = best;
    }

    private readonly Dictionary<string, string?> _projectOf = new(StringComparer.Ordinal);

    /// <summary>語言資料夾：<c>en-us</c>、<c>zh-hant</c>、<c>pt-br</c>、<c>lang-en-US</c>。<c>Strings</c> 不是（第一段最多三個字母）。</summary>
    [GeneratedRegex("^(lang-)?[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$")]
    private static partial Regex LanguageTag();
}

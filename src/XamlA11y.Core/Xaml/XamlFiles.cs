using System.Xml;
using System.Xml.Linq;

namespace XamlA11y.Core.Xaml;

/// <summary>讀 XML 的唯一入口（不解外部實體、限制深度）。沿用 XamlFit。</summary>
public static class SafeXml
{
    /// <summary>超過這個深度當成解析錯誤：十萬層巢狀的檔案會讓整條 CI 卡到逾時。</summary>
    public const int MaxDepth = 512;

    /// <summary>
    /// 超過這個大小當成解析錯誤（讀不懂的那一種，會算進 parseErrors、結果可能 exit 3），不載入。
    /// 為什麼是 8 MiB：公開語料 55 個專案、8,321 份 .xaml／.axaml（2026-12-24 量）最大的一份是 HandyControl 產生的
    /// <c>Themes/Theme.xaml</c>，1,047,962 位元組（約 1 MiB），其次是 FluentAvalonia 的 <c>Fluentv2.axaml</c> 約 0.55 MiB。
    /// 8 倍的餘裕留給更大的產生出來的資源字典；跟紀錄入口每份輸入的上限同一個數字。
    /// ⚠ 以前沒有上限：一份幾 GB 的檔（PR 放的、或連到 /dev/zero 之外的大檔）會整份讀進記憶體，XDocument 又是原文的好幾倍。
    ///   深度上限擋不了它 —— 一層的大檔一樣大。
    /// </summary>
    public const long MaxBytes = 8 * 1024 * 1024;

    /// <summary>宣告 gb2312、windows-1252 的檔案（wpfsamples 就有）：.NET 預設不認這些編碼。</summary>
    static SafeXml() => System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

    private static XmlReaderSettings Settings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
    };

    /// <remarks>開檔案流，不要把路徑交給 XmlReader：它會當成 URI 解（<c>A%41.xaml</c> 讀成 <c>AA.xaml</c>）。</remarks>
    public static XDocument Load(string path)
    {
        if (new FileInfo(path).Length > MaxBytes) throw TooLarge();
        using (var s = File.OpenRead(path))
        using (var probe = XmlReader.Create(s, Settings())) CheckDepth(probe);
        using var stream = File.OpenRead(path);
        using var reader = XmlReader.Create(stream, Settings());
        return Normalize(XDocument.Load(reader, LoadOptions.SetLineInfo));
    }

    public static XDocument Parse(string xml)
    {
        if (xml.Length > MaxBytes) throw TooLarge();
        using (var probe = XmlReader.Create(new StringReader(xml), Settings())) CheckDepth(probe);
        using var reader = XmlReader.Create(new StringReader(xml), Settings());
        return Normalize(XDocument.Load(reader, LoadOptions.SetLineInfo));
    }

    private const string BlendPrefix = "http://schemas.microsoft.com/expression/blend/";

    /// <summary>
    /// 1. 設計期的屬性與元素（<c>d:Content="Save"</c>）執行時不存在，拿掉 —— 當成真的會把沒名稱的按鈕說成有名稱。
    /// 2. XAML 命名空間的前綴不叫 x 時（<c>xmlns:xaml=…</c>），標記延伸裡的前綴改寫成 x，後面的判斷只認一種。
    /// </summary>
    private static XDocument Normalize(XDocument doc)
    {
        if (doc.Root is null) return doc;
        foreach (var e in doc.Root.Descendants().Where(e => e.Name.NamespaceName.StartsWith(BlendPrefix, StringComparison.Ordinal)).ToList()) e.Remove();

        var aliases = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in doc.Root.DescendantsAndSelf())
            foreach (var a in e.Attributes().ToList())
            {
                if (a.IsNamespaceDeclaration)
                {
                    if (a.Value == Markup.XamlNamespace && a.Name.LocalName is not ("x" or "xmlns")) aliases.Add(a.Name.LocalName);
                    continue;
                }
                if (a.Name.NamespaceName.StartsWith(BlendPrefix, StringComparison.Ordinal)) a.Remove();
            }

        if (aliases.Count > 0)
            foreach (var a in doc.Root.DescendantsAndSelf().SelectMany(e => e.Attributes()).Where(a => !a.IsNamespaceDeclaration && a.Value.Contains('{', StringComparison.Ordinal)).ToList())
                if (RewriteAliases(a.Value, aliases) is { } rewritten) a.Value = rewritten;
        return doc;
    }

    /// <summary>
    /// 比這個長的別名不換（`{` 到 `:` 那一段超過這個長度就不去查表、不切字串）。真的專案的前綴是幾個字（自動安全審查第二輪）。
    /// </summary>
    internal const int MaxAliasLength = 256;

    private static readonly char[] BraceOrColon = ['{', ':'];

    /// <summary>
    /// 屬性值裡每一個 <c>{別名:</c> 換成 <c>{x:</c>；沒有要換的回 null（不去碰 <c>a.Value</c>）。
    /// ⚠ 以前是每一個別名各 Replace 一次、而且不管有沒有換都寫回去：別名 × 含 <c>{</c> 的屬性 × 深度（寫值會往上通知每一層祖先），
    ///   一份塞了幾千個別名的檔就能讓 CI 卡好幾個小時（自動安全審查抓到的）。現在每個值走一趟：
    ///   在 <c>{</c> 後面讀到下一個 <c>:</c> 或 <c>{</c> 為止，停在 <c>:</c> 而且那一段是別名就換。
    ///   答案跟以前一樣：別名不含 <c>:</c>、<c>{</c>，換上去的 <c>x</c> 不是別名，所以換完不會生出新的可換的地方，順序也無關。
    /// ⚠ 不要改回「往後看最長的別名那麼長」：別名是被掃的檔案定的，一個幾 MB 的別名讓每一個 <c>{</c> 都往後看幾 MB（自動安全審查第二輪）。
    ///   遇到下一個 <c>{</c> 就停，每個字元最多被看一次。
    /// </summary>
    private static string? RewriteAliases(string value, HashSet<string> aliases)
    {
        System.Text.StringBuilder? sb = null;
        var copied = 0;
        for (var i = value.IndexOf('{'); i >= 0 && i < value.Length; i = value.IndexOf('{', i + 1))
        {
            var colon = value.IndexOfAny(BraceOrColon, i + 1);
            if (colon < 0) break;
            if (value[colon] != ':' || colon - (i + 1) > MaxAliasLength) continue;
            var prefix = value[(i + 1)..colon];
            if (!aliases.Contains(prefix)) continue;
            sb ??= new System.Text.StringBuilder(value.Length);
            sb.Append(value, copied, i + 1 - copied).Append('x');
            copied = colon;
        }
        if (sb is null) return null;
        sb.Append(value, copied, value.Length - copied);
        return sb.ToString();
    }

    private static XmlException TooLarge() => new($"the file is larger than {MaxBytes / 1024 / 1024} MiB, so it was not read");

    private static void CheckDepth(XmlReader probe)
    {
        while (probe.Read())
            if (probe.Depth > MaxDepth)
                throw new XmlException($"elements are nested more than {MaxDepth} deep");
    }
}

/// <summary>掃描時沒看的東西：要講出來，不能默默變少。</summary>
public sealed class ScanGaps
{
    public int Excluded { get; set; }
    public List<string> Unreadable { get; } = [];
}

/// <summary>檔案列舉與方言判斷。沿用 XamlFit（每一條排除規則都是它踩過的坑）。</summary>
public static class XamlFiles
{
    /// <summary>
    /// 列舉指定副檔名的檔案。比對相對路徑（掃描根位在 bin 或點開頭的目錄底下時不能全被排除）、
    /// 副檔名不分大小寫（Linux 的萬用字元分大小寫）、目錄剪枝、不進連結、排序。
    /// </summary>
    /// <summary>
    /// XAML 檔的兩種副檔名。
    ///
    /// ⚠ **".axaml" 是 Avalonia 的慣用副檔名**（它的範本產生的就是這個），而這支工具只讀 WPF ——
    ///   所以收它不是為了分析，是為了**看得見**。只收 ".xaml" 的時候，一個真正的 Avalonia 專案
    ///   在這支工具眼裡是「找不到 .xaml 檔」，而那句話跟「掃描根目錄打錯了」長得一模一樣。
    ///   收進來之後走既有的 <see cref="DialectOf"/> 那條路：不稽核、點名、整份都是這樣就不可信 ——
    ///   使用者看到的是「這 12 個檔是 Avalonia，我只讀 WPF」，那是一句可以行動的話。
    ///   **憲法第 2 條要分開的兩件事裡，「工具沒看到」也包括「工具沒去找」。**
    ///
    /// ⚠ 一個 WPF 專案不會有 <c>.axaml</c>，所以這是純粒的「多收一種副檔名」：檔案清單逐位元組
    ///   相同，結果不可能變。測試釘著這一點。**沒有拿語料跑過**（語料不在 repo 裡）—— 那句話是
    ///   從改動的形狀推的，不是量的。
    /// </summary>
    public static readonly string[] XamlExtensions = [".xaml", ".axaml"];

    /// <summary>⚠ 這個字串是報告裡的方言名，也是「只查名稱」那條路的判斷依據 —— 兩邊要對得起來。</summary>
    public const string WinUiDialect = "WinUI/UWP";
    public const string AvaloniaDialect = "Avalonia";
    public const string MauiDialect = ".NET MAUI";

    public static List<string> Enumerate(string root, string extension, IReadOnlyList<string> exclude, ScanGaps? gaps = null)
        => Enumerate(root, [extension], exclude, gaps);

    /// <summary>
    /// 同上，一次收好幾種副檔名、走**一趟**。
    ///
    /// ⚠ 不要改成「每種副檔名各走一趟再接起來」：排序是在列舉的最後一次做的（檔案系統的順序
    ///   在 Windows 與 Linux 不一樣，而報告與 baseline 不該隨機器變），分兩趟會得到兩段各自
    ///   排好的清單。
    /// </summary>
    public static List<string> Enumerate(
        string root, IReadOnlyList<string> extensions, IReadOnlyList<string> exclude, ScanGaps? gaps = null)
    {
        exclude = [.. exclude.Select(NormalizeExclude)];
        var stack = new Stack<string>();
        stack.Push(root);
        var visited = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var found = new List<string>();

        while (stack.Count > 0)
        {
            var dir = stack.Pop();
            string[] subdirs, files;
            try
            {
                if (!visited.Add(Path.GetFullPath(dir))) continue;
                subdirs = Directory.GetDirectories(dir);
                files = Directory.GetFiles(dir);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                gaps?.Unreadable.Add(Relative(root, dir));
                continue;
            }

            foreach (var f in files)
            {
                // ⚠ 比的是整個副檔名，不是「結尾符合任一個」。兩種寫法在 .xaml／.axaml 上答案相同
                //   （"x.axaml" 不以 ".xaml" 結尾），但結尾比對在以後加第三種時會默默出錯
                var ext = Path.GetExtension(f);
                if (!extensions.Any(e => ext.Equals(e, StringComparison.OrdinalIgnoreCase))) continue;
                // 連結的檔案不讀：公開 repo 的 PR 可以放 a.cs -> /dev/zero，或指到 repo 外面
                if (IsFileLink(f)) continue;
                var rel = "/" + Relative(root, f);
                if (exclude.Any(g => rel.Contains(g, StringComparison.OrdinalIgnoreCase)))
                {
                    if (gaps is not null) gaps.Excluded++;
                    continue;
                }
                found.Add(f);
            }

            foreach (var sub in subdirs)
            {
                var name = Path.GetFileName(sub);
                if (IsExcludedDirectory(name) || IsLink(sub) || IsNuGetPackages(sub)) continue;
                stack.Push(sub);
            }
        }

        // 列舉順序在 Windows 與 Linux 不一樣；報告與 baseline 不該隨機器而變
        found.Sort(StringComparer.Ordinal);
        return found;
    }

    /// <summary>「Views\Old」「./Views/Old」都要對得上「/Views/Old/…」。</summary>
    private static string NormalizeExclude(string e)
    {
        var t = e.Replace('\\', '/');
        return t.StartsWith("./", StringComparison.Ordinal) ? t[1..] : t;
    }

    public static string Relative(string root, string file) => Path.GetRelativePath(root, file).Replace('\\', '/');

    /// <summary>檔案是符號連結。只看 LinkTarget：OneDrive 的檔案也有 ReparsePoint 屬性，那不是連結。</summary>
    public static bool IsFileLink(string file)
    {
        try
        {
            var info = new FileInfo(file);
            return info.Attributes.HasFlag(FileAttributes.ReparsePoint) && info.LinkTarget is not null;
        }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    /// <summary>App.xaml：根叫 …Application，或是專案自己的子類別（&lt;local:BootApp x:Class="App.App"&gt;）放在 App.xaml 裡。</summary>
    public static bool IsApplication(XElement root, string file) =>
        root.Name.LocalName.EndsWith("Application", StringComparison.Ordinal) || root.Attribute("StartupUri") is not null
        || (!Markup.IsWpf(root) && root.Name.LocalName != "ResourceDictionary" && file[(file.LastIndexOfAny(['/', '\\']) + 1)..].Equals("App.xaml", StringComparison.OrdinalIgnoreCase));

    private static bool IsLink(string dir)
    {
        try
        {
            var info = new DirectoryInfo(dir);
            return info.LinkTarget is not null || info.Attributes.HasFlag(FileAttributes.ReparsePoint);
        }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    private static bool IsExcludedDirectory(string name) =>
        name.StartsWith('.')
        || name.Equals("bin", StringComparison.OrdinalIgnoreCase)
        || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
        || name.Equals("node_modules", StringComparison.OrdinalIgnoreCase);

    /// <summary>packages.config 時代的 NuGet 資料夾：底下的資料夾裡有 .nupkg。只看名字會把原始碼的 Views/Packages 一起跳過。</summary>
    private static bool IsNuGetPackages(string dir)
    {
        if (!Path.GetFileName(dir).Equals("packages", StringComparison.OrdinalIgnoreCase)) return false;
        try { return Directory.EnumerateDirectories(dir).Any(d => Directory.EnumerateFiles(d, "*.nupkg").Any()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    // ───────────────────────── 方言 ─────────────────────────

    /// <summary>(方言或 null = WPF, 有沒有明確的記號)。WinUI 與 WPF 的預設 xmlns 是同一個 URI，唯一可靠的記號是 using: 對 clr-namespace:。</summary>
    public static (string? Dialect, bool Marked) DialectOf(XElement root)
    {
        // ⚠ 坑 99：根元素**自己**的命名空間不一定說得出這個檔屬於哪個框架。
        //   <cont:BaseWindow xmlns="https://github.com/avaloniaui" xmlns:cont="clr-namespace:…">
        //   的根元素住在 clr-namespace: 那個命名空間裡，所以只讀 root.Name.NamespaceName 的話
        //   三個比對一個都不中 → 判成 WPF，而且因為掃到 clr-namespace: 還被標上記號；
        //   有記號就不進 ResolveAmbiguous，所以鄰居全是 Avalonia 也救不回來。
        //   宣告的預設命名空間才是「這個檔裡沒有前綴的元素屬於哪個框架」。
        //   自訂根元素（UserControl 的子類別當基底頁面）在 Avalonia 很常見，不是邊角案例。
        if (FrameworkOf(root.Name.NamespaceName) is { } own) return (own, true);
        if (FrameworkOf(root.GetDefaultNamespace().NamespaceName) is { } declared) return (declared, true);

        bool sawUsing = false, sawClr = false;
        foreach (var el in root.DescendantsAndSelf())
            foreach (var a in el.Attributes())
            {
                if (!a.IsNamespaceDeclaration) continue;
                if (a.Value.StartsWith("using:", StringComparison.Ordinal)) sawUsing = true;
                else if (a.Value.StartsWith("clr-namespace:", StringComparison.Ordinal)) sawClr = true;
            }

        if (sawUsing && !sawClr) return (WinUiDialect, true);

        // ⚠ 坑 106：**兩種記號都有的時候，答案不是 WPF，是「說不出來」。**
        //
        //   舊的寫法把 `sawUsing && sawClr` 丟給最後那一行，於是回 (null, true) ——
        //   也就是「這是 WPF，而且有記號」。有記號就不進 ResolveAmbiguous，所以鄰居全是
        //   WinUI 也救不回來。這跟坑 99 是**同一個形狀**：一個說不出框架的檔被當成 WPF，
        //   還順便被鎖住不讓鄰居投票。
        //
        //   實查（2026-12-16，55 個語料專案裡有 13 個檔兩種都有）：
        //     powertoys src/settings-ui/…/Views/NewPlusPage.xaml
        //       —— 貨真價實的 WinUI 頁（`using:` 五個、根元素是 NavigablePage），只因為
        //       多宣告了一個沒在用的 `xmlns:local="clr-namespace:…ViewModels"` 就被判成 WPF。
        //       它上面**真的開了兩筆火**，而兩筆都是誤報：一筆拿 WPF 的
        //       「ContentControl 沒有 AutomationPeer」去講一個 WinUI 自訂控制項，
        //       另一筆報 `<Button x:Uid="FileCreationButton">` 的名稱是圖示字元 ——
        //       而 `x:Uid` 正是 WinUI 從 .resw 帶名稱進來的那條路，我們看不到那份資源。
        //     avalonia 的 10 個檔都在清一色 Avalonia 的目錄裡 → 投票判成 Avalonia（對）
        //     modernwpf 的 2 個檔所在目錄一個 Avalonia 檔都沒有 → 投票留在 WPF（對）
        //
        //   所以兩種都有就**不要標記號**，讓既有的鄰居投票去決定。沒有鄰居可問的時候
        //   它仍然是 WPF —— 那是「預設」，不是「判定」。
        if (sawUsing && sawClr) return (null, false);

        return (null, sawClr);
    }

    /// <summary>一個命名空間 URI 說得出哪個框架嗎（說不出 = null，也就是 WPF 或 WinUI —— 那兩個共用同一個 URI）。</summary>
    private static string? FrameworkOf(string ns) =>
        ns.Contains("avaloniaui", StringComparison.OrdinalIgnoreCase) ? AvaloniaDialect
        : ns.Contains("/dotnet/2021/maui", StringComparison.OrdinalIgnoreCase) ? MauiDialect
        : ns.Contains("xamarin.com/schemas", StringComparison.OrdinalIgnoreCase) ? "Xamarin.Forms"
        : null;

    /// <summary>沒有記號的檔案：往上找最近一個「底下有帶記號的檔案」的目錄，跟那裡的多數一樣。</summary>
    public static void ResolveAmbiguous(IReadOnlyList<string> rels, string?[] dialects, bool[] marked)
    {
        var votes = new Dictionary<string, (int Wpf, int Foreign, string? Dialect)>(StringComparer.Ordinal);
        for (var i = 0; i < rels.Count; i++)
        {
            if (!marked[i]) continue;
            for (var dir = DirOf(rels[i]); ; dir = ParentDir(dir))
            {
                var v = votes.GetValueOrDefault(dir);
                votes[dir] = dialects[i] is null ? (v.Wpf + 1, v.Foreign, v.Dialect) : (v.Wpf, v.Foreign + 1, v.Dialect ?? dialects[i]);
                if (dir.Length == 0) break;
            }
        }

        for (var i = 0; i < rels.Count; i++)
        {
            if (marked[i]) continue;
            for (var dir = DirOf(rels[i]); ; dir = ParentDir(dir))
            {
                if (votes.TryGetValue(dir, out var v) && v.Wpf + v.Foreign > 0)
                {
                    if (v.Foreign > v.Wpf) dialects[i] = v.Dialect;
                    break;
                }
                if (dir.Length == 0) break;
            }
        }
    }

    public static string DirOf(string rel)
    {
        var slash = rel.LastIndexOf('/');
        return slash < 0 ? "" : rel[..(slash + 1)];
    }

    private static string ParentDir(string dir)
    {
        if (dir.Length == 0) return "";
        var slash = dir.LastIndexOf('/', dir.Length - 2);
        return slash < 0 ? "" : dir[..(slash + 1)];
    }
}

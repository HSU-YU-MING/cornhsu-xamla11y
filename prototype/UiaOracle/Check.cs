using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Rules;
using XamlMarkup = XamlA11y.Core.Xaml.Markup;

namespace UiaOracle;

/// <summary>
/// 同一段 XAML：工具的判定 vs. 真的 WPF。任何一案「工具說錯」→ 回 1。
/// 工具說「不知道」（Blocked／NotJudged）不算錯，但要數出來：全部都不知道的比對等於沒比。
/// </summary>
internal static class Check
{
    private sealed class Tally
    {
        public int Ok, Unknown, Wrong;
        public readonly Dictionary<string, int> Why = new(StringComparer.Ordinal);
        public void Skip(string? why) { Unknown++; Why[why ?? ""] = Why.GetValueOrDefault(why ?? "") + 1; }
        public void Print(string title)
        {
            Console.WriteLine($"{title}: ok {Ok}, unknown {Unknown}, WRONG {Wrong}");
            foreach (var (w, n) in Why.OrderByDescending(x => x.Value).Take(12)) Console.WriteLine($"    unknown {n,4}  {w}");
        }
    }

    /// <summary>寫進暫存資料夾、照正式流程載入（App.xaml 合併佈景、csproj 寫套件版本）。</summary>
    private static AuditResult Audit(string windowXaml, string? theme, string? code = null)
    {
        var dir = Directory.CreateTempSubdirectory("xamla11y-oracle-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "Main.xaml"), windowXaml);
            if (theme is not null)
            {
                File.WriteAllText(Path.Combine(dir, "App.xaml"),
                    $"<Application {Host.Ns}><Application.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries>{Parts.Themes[theme].Replace('\'', '"')}</ResourceDictionary.MergedDictionaries></ResourceDictionary></Application.Resources></Application>");
                File.WriteAllText(Path.Combine(dir, "App.csproj"),
                    "<Project><ItemGroup><PackageReference Include=\"MahApps.Metro\" Version=\"2.4.11\"/><PackageReference Include=\"MaterialDesignThemes\" Version=\"5.3.0\"/><PackageReference Include=\"HandyControl\" Version=\"3.5.1\"/><PackageReference Include=\"WPF-UI\" Version=\"4.3.0\"/><PackageReference Include=\"ModernWpfUI\" Version=\"0.9.6\"/></ItemGroup></Project>");
            }
            if (code is not null) File.WriteAllText(Path.Combine(dir, "Code.cs"), code);
            return Auditor.Run(Project.Load(dir, []));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static string WindowXaml(string body, string resources) =>
        $"<Window {Host.Ns} Title=\"UiaOracle\"><Window.Resources><ResourceDictionary>{resources}</ResourceDictionary></Window.Resources><StackPanel x:Name=\"host\">{body}</StackPanel></Window>";

    /// <summary>UIA 的名稱念得出意思嗎。</summary>
    private static bool Meaningful(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"^(?:\w+\.){1,6}\w+( |$)") && (name.StartsWith("System.Windows.", StringComparison.Ordinal) || name.Contains(".Controls.", StringComparison.Ordinal))) return false;      // 型別名
        if (name.EnumerateRunes().All(r => Rune.GetUnicodeCategory(r) == System.Globalization.UnicodeCategory.PrivateUse)) return false;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, "^#[0-9A-F]{8}$")) return false;      // 筆刷的 ToString()
        return !System.Text.RegularExpressions.Regex.IsMatch(name, @"^[MF]\s*-?\d+(\.\d+)?[ ,]");
    }

    private static void CompareName(Tally t, string title, Judgement j, Node? node)
    {
        if (Show) Console.WriteLine($"  {title,-52} UIA {node?.NameShown ?? "(not in tree)",-24} tool {j.Verdict} {j.Kind?.Slug}");
        if (j.Verdict is Verdict.Blocked or Verdict.NotJudged or Verdict.Suppressed) { t.Skip($"{j.Verdict}: {j.Reason}"); return; }
        if (node is null)
        {
            // UIA 樹上沒有：工具說有名稱或沒名稱都沒得比
            t.Skip("not in the UIA tree");
            return;
        }
        if (Agrees(j, node)) { t.Ok++; return; }
        t.Wrong++;
        Console.WriteLine($"  WRONG {title}: tool {j.Verdict} {j.Kind?.Slug} — UIA name {node.NameShown} ({node.Type})\n        {j.Element.ToString(System.Xml.Linq.SaveOptions.DisableFormatting)[..Math.Min(300, j.Element.ToString(System.Xml.Linq.SaveOptions.DisableFormatting).Length)]}");
    }

    internal static bool Agrees(Judgement j, Node node) => j.Kind?.Slug switch
    {
        null or "symbol-name" => Meaningful(node.Name),
        // 頁籤、清單項目、超連結：名稱不是空的，是型別名或一個空白
        "text-not-in-name" when j.Reason?.Contains("unreadable", StringComparison.Ordinal) == true => !Meaningful(node.Name),
        "missing-name" or "text-not-in-name" or "input-no-name" => string.IsNullOrWhiteSpace(node.Name),
        "list-no-name" or "widget-no-name" => !Meaningful(node.Name),
        "meaningless-name" => !Meaningful(node.Name) || j.Reason?.Contains("font", StringComparison.Ordinal) == true,
        _ => true,
    };

    private static IEnumerable<Judgement> NameJudgements(AuditResult r) => r.Judgements.Where(j => j.Check is "control-names" or "input-names" or "list-names");

    public static int Run()
    {
        var wrong = 0;
        wrong += Facts();
        wrong += Themes();
        wrong += Generated();
        wrong += Tabs();
        wrong += FocusCases("focus.txt", null);
        wrong += ThemeFocusCases();
        wrong += Sizes();
        wrong += ItemCases();
        wrong += SilentCases();
        wrong += Walk();
        wrong += MouseCases();
        wrong += Labels();
        Console.WriteLine(wrong == 0 ? "\nOK — the tool never contradicts WPF" : $"\n{wrong} WRONG");
        return wrong == 0 ? 0 : 1;
    }

    /// <summary>名稱的案例檔；指令列可以只跑一份（check-names round3-names.txt）。</summary>
    internal static bool Show;
    internal static string[] NameFiles = ["names.txt", "templates.txt", "more-names.txt", "round3-names.txt", "lists.txt", "uid.txt"];

    public static int Facts()
    {
        var t = new Tally();
        foreach (var file in NameFiles)
            foreach (var c in Probe.Load(file))
            {
                try
                {
                    var result = Audit(WindowXaml(c.Body, c.Resources), null);
                    using var shown = Host.Show(c.Body, c.Resources);
                    var tree = Host.Tree(shown.Handle);
                    foreach (var j in NameJudgements(result))
                        if (XamlMarkup.NameOf(j.Element) is { } id && id is "p" or "t")
                            CompareName(t, c.Title, j, tree.FirstOrDefault(n => n.Id == XamlMarkup.NameOf(j.Element)));
                }
                catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
            }
        t.Print("facts (names, templates)");
        return t.Wrong;
    }

    /// <summary>
    /// 把 facts 的 XAML 與 WPF 的答案錄成 JSON，給跨平台的單元測試比（CI 沒有 WPF）。
    /// 工具的答案**不**錄進去：錄的是真值，測試自己跑工具。
    /// </summary>
    public static void Record(string path)
    {
        var list = new List<object>();
        foreach (var file in NameFiles)
            foreach (var c in Probe.Load(file))
            {
                using var shown = Host.Show(c.Body, c.Resources);
                var names = Host.Tree(shown.Handle).Where(n => n.Id is "p" or "t").GroupBy(n => n.Id)
                    .ToDictionary(g => g.Key, g => new { name = g.First().Name, type = g.First().Type, control = g.First().Control });
                list.Add(new { file, title = c.Title, xaml = WindowXaml(c.Body, c.Resources), uia = names });
            }
        Diag.ShowFocusVisuals();
        var focus = new List<object>();
        foreach (var c in Probe.Load("focus.txt"))
        {
            var body = "<Button x:Name=\"first\" Content=\"first\"/><Border Height=\"10\"/>" + c.Body;
            using var shown = Host.Show(body, c.Resources);
            Probe.Measure(shown);
            if (Probe.ReachedTarget) focus.Add(new { title = c.Title, xaml = WindowXaml(body, c.Resources), visible = Probe.ChangedPixels > 0 });
        }
        var tabs = new List<object>();
        foreach (var c in Probe.Load("tabs.txt").Concat(Probe.Load("more-tabs.txt")))
        {
            var body = "<Button x:Name=\"a\"/>" + c.Body + "<Button x:Name=\"z\"/>";
            using var shown = Host.Show(body, c.Resources);
            tabs.Add(new { title = c.Title, xaml = WindowXaml(body, c.Resources), stops = Host.TabStops(shown) });
        }
        var walk = new List<object>();
        foreach (var c in Probe.Load("walk.txt"))
        {
            var body = "<Button x:Name=\"a\"/>" + c.Body + "<Button x:Name=\"z\"/>";
            using var shown = Host.Show(body, c.Resources);
            walk.Add(new { title = c.Title, xaml = WindowXaml(body, c.Resources), stops = Host.TabStops(shown) });
        }
        var labels = new List<object>();
        foreach (var c in Probe.Load("labels.txt"))
        {
            using var shown = Host.Show(c.Body, c.Resources);
            labels.Add(new { title = c.Title, xaml = WindowXaml(c.Body, c.Resources), name = Host.Tree(shown.Handle).FirstOrDefault(n => n.Id == "p")?.Name, shows = Host.ShownTexts(shown, "p") });
        }
        var items = new List<object>();
        foreach (var c in Probe.Load("items.txt"))
        {
            using var shown = Host.Show(c.Body.Replace("[O]", Items.O), c.Resources);
            items.Add(new { title = c.Title, xaml = WindowXaml(Items.ToolXaml(c.Body.Replace("[O]", Items.O)), c.Resources), name = Items.ItemName(Host.Tree(shown.Handle), c.Title) });
        }
        var silent = new List<object>();
        foreach (var c in Probe.Load("silent.txt"))
        {
            var body = "<Button x:Name=\"a\"/>" + c.Body.Replace("[O]", Items.O) + "<Button x:Name=\"z\"/>";
            using var shown = Host.Show(body, c.Resources);
            var inTree = Host.Tree(shown.Handle).Any(n => n.Id == "p");
            silent.Add(new { title = c.Title, xaml = WindowXaml(body, c.Resources), stop = Host.TabStops(shown).Contains("p"), inTree });
        }
        var options = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new
        {
            recordedWith = $".NET {Environment.Version}, Windows {Environment.OSVersion.Version}, UI language {System.Globalization.CultureInfo.CurrentUICulture.Name}",
            names = list, focus, tabs, walk, labels, code = Items.Code.Replace("\r\n", "\n"), items, silent,
        }, options).Replace("\r\n", "\n") + "\n");
        Console.WriteLine($"recorded {list.Count} names, {focus.Count} focus, {tabs.Count} tab, {walk.Count} walk, {labels.Count} label, {items.Count} item, {silent.Count} silent cases → {path}");
    }

    public static int Themes()
    {
        var t = new Tally();
        foreach (var group in Probe.Load("themes.txt").GroupBy(x => x.Group))
        {
            Parts.UseTheme(group.Key);
            foreach (var c in group)
            {
                try
                {
                    var result = Audit(WindowXaml(c.Body, c.Resources), group.Key);
                    using var shown = Host.Show(c.Body, c.Resources);
                    var tree = Host.Tree(shown.Handle);
                    foreach (var j in NameJudgements(result))
                        if (XamlMarkup.NameOf(j.Element) == "p") CompareName(t, $"{group.Key}/{c.Title}", j, tree.FirstOrDefault(n => n.Id == "p"));
                }
                catch (Exception ex) { Console.WriteLine($"  !! {group.Key}/{c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
            }
        }
        Parts.UseTheme(null);
        t.Print("themes");
        return t.Wrong;
    }

    // ───────────────────────── 窮舉 ─────────────────────────

    private static readonly (string Tag, string Open, string Close, string Property)[] Controls =
    [
        ("Button", "", "", "Content"), ("ToggleButton", "", "", "Content"), ("RepeatButton", "", "", "Content"), ("CheckBox", "", "", "Content"), ("RadioButton", "", "", "Content"),
        ("MenuItem", "<Menu>", "</Menu>", "Header"), ("TabItem", "<TabControl>", "</TabControl>", "Header"), ("Expander", "", "", "Header"),
        ("ListBoxItem", "<ListBox>", "</ListBox>", "Content"), ("ListViewItem", "<ListView>", "</ListView>", "Content"), ("TreeViewItem", "<TreeView>", "</TreeView>", "Header"),
    ];

    /// <summary>內容：屬性寫法（Attr）或元素寫法（Body）。</summary>
    private static readonly (string Title, string? Attr, string? Body)[] Contents =
    [
        ("none", null, null),
        ("text", "Save", null), ("access", "_Save", null), ("empty", "", null), ("space", "  ", null), ("symbol", "×", null), ("glyph", "&#xE74D;", null), ("digits", "42", null),
        ("text+glyph", "&#xE74D; Save", null), ("escaped", "{}{Save}", null), ("underscores", "a__b", null), ("cjk", "儲存", null),
        ("textblock", null, "<TextBlock Text='Save'/>"), ("textblock-body", null, "<TextBlock>Save</TextBlock>"), ("runs", null, "<TextBlock><Run Text='Sa'/><Bold>ve</Bold></TextBlock>"),
        ("textblock-empty", null, "<TextBlock/>"), ("textblock-glyph", null, "<TextBlock FontFamily='Segoe MDL2 Assets' Text='&#xE74D;'/>"), ("textblock-marlett", null, "<TextBlock FontFamily='Marlett' Text='r'/>"),
        ("textblock-image", null, "<TextBlock><InlineUIContainer><Image Width='9'/></InlineUIContainer></TextBlock>"), ("accesstext", null, "<AccessText Text='_Save'/>"),
        ("label", null, "<Label Content='Save'/>"), ("label-panel", null, "<Label><StackPanel><TextBlock Text='Save'/></StackPanel></Label>"), ("contentcontrol-empty", null, "<ContentControl/>"),
        ("contentcontrol-image", null, "<ContentControl><Image Width='9'/></ContentControl>"), ("usercontrol", null, "<UserControl><TextBlock Text='Save'/></UserControl>"),
        ("groupbox", null, "<GroupBox Header='Save'/>"), ("checkbox", null, "<CheckBox Content='Save'/>"),
        ("panel", null, "<StackPanel><Image Width='9'/><TextBlock Text='Save'/></StackPanel>"), ("panel-icon", null, "<StackPanel><Image Width='9'/></StackPanel>"), ("border", null, "<Border><TextBlock Text='Save'/></Border>"),
        ("viewbox", null, "<Viewbox Height='9'><Path Data='M0,0 L9,9 Z' Fill='Black'/></Viewbox>"), ("path", null, "<Path Data='M0,0 L9,9 Z' Fill='Black'/>"), ("image", null, "<Image Width='9'/>"), ("ellipse", null, "<Ellipse Width='9' Height='9'/>"),
        ("image-named", null, "<Image Width='9' AutomationProperties.Name='Save'/>"), ("textblock-named", null, "<TextBlock AutomationProperties.Name='Delete' Text='Save'/>"), ("textbox", null, "<TextBox Text='Save'/>"),
        ("string", null, "<sys:String>Save</sys:String>"), ("int", null, "<sys:Int32>5</sys:Int32>"), ("geometry", null, "<PathGeometry Figures='M0,0 L9,9 Z'/>"), ("drawingimage", null, "<DrawingImage/>"), ("brush", null, "<SolidColorBrush Color='Red'/>"),
        ("res-string", "{StaticResource s}", null), ("res-image", "{StaticResource i}", null), ("res-geometry", "{StaticResource g}", null), ("res-textblock", "{StaticResource t}", null), ("res-dynamic", "{DynamicResource s}", null),
        ("xnull", "{x:Null}", null), ("bound-self-tag", "{Binding Tag, RelativeSource={RelativeSource Self}}", null),
    ];

    private static readonly (string Title, string Attr, string Extra)[] Namings =
    [
        ("plain", "", ""),
        ("name", "AutomationProperties.Name='Named'", ""),
        ("name-empty", "AutomationProperties.Name=''", ""),
        ("name-glyph", "AutomationProperties.Name='&#xE74D;'", ""),
        ("name-res", "AutomationProperties.Name='{DynamicResource s}'", ""),
        ("name-tooltip", "ToolTip='Tip' AutomationProperties.Name='{Binding ToolTip, RelativeSource={RelativeSource Self}}'", ""),
        ("name-no-tooltip", "AutomationProperties.Name='{Binding ToolTip, RelativeSource={RelativeSource Self}}'", ""),
        ("tooltip", "ToolTip='Tip'", ""),
        ("labeled", "AutomationProperties.LabeledBy='{Binding ElementName=lab~}'", "<TextBlock x:Name='lab~' Text='Label'/>"),
        ("labeled-empty", "AutomationProperties.LabeledBy='{Binding ElementName=lab~}'", "<StackPanel x:Name='lab~'/>"),
        ("labeled-label", "AutomationProperties.LabeledBy='{Binding ElementName=lab~}'", "<Label x:Name='lab~'><TextBlock Text='Label'/></Label>"),
        ("target", "", "<Label Content='Label' Target='{Binding ElementName=p~}'/>"),
        ("command", "Command='ApplicationCommands.Copy'", ""),
        ("command-name", "Command='ApplicationCommands.Copy' AutomationProperties.Name='Named'", ""),
        ("style-name", "Style='{StaticResource named}'", ""),
        ("style-trigger", "Style='{StaticResource trig}'", ""),
    ];

    private static readonly string[] InputTags = ["TextBox", "PasswordBox", "RichTextBox", "ComboBox", "Slider", "DatePicker"];

    public static int Generated()
    {
        var t = new Tally();
        var cases = new List<(string Title, string Xaml)>();
        var id = 0;
        foreach (var c in Controls)
            foreach (var content in Contents)
                foreach (var naming in Namings)
                {
                    if (naming.Title.StartsWith("command") && c.Tag is "TabItem" or "Expander" or "ListBoxItem" or "ListViewItem" or "TreeViewItem" && naming.Title.StartsWith("command")) continue;
                    id++;
                    var attr = (naming.Attr + (content.Attr is { } a ? $" {c.Property}='{a}'" : "")).Replace("~", id.ToString());
                    // 樣式的 TargetType 是 FrameworkElement：任何控制項都能套
                    var body = content.Body is null ? "" : c.Property == "Content" ? content.Body : $"<{c.Tag}.Header>{content.Body}</{c.Tag}.Header>";
                    var el = $"<{c.Tag} x:Name='p{id}' {attr}>{body}</{c.Tag}>";
                    cases.Add(($"{c.Tag}/{content.Title}/{naming.Title}",
                        $"<StackPanel><StackPanel.Resources><sys:String x:Key='s'>Res</sys:String><Image x:Key='i' Width='9'/><Geometry x:Key='g'>M0,0 L9,9 Z</Geometry><TextBlock x:Key='t' Text='ResText'/>" +
                        $"<Style x:Key='named' TargetType='FrameworkElement'><Setter Property='AutomationProperties.Name' Value='Styled'/></Style>" +
                        $"<Style x:Key='trig' TargetType='FrameworkElement'><Style.Triggers><Trigger Property='IsEnabled' Value='True'><Setter Property='AutomationProperties.Name' Value='Trig'/></Trigger></Style.Triggers></Style></StackPanel.Resources>" +
                        $"{naming.Extra.Replace("~", id.ToString())}{c.Open}{el}{c.Close}</StackPanel>"));
                }
        foreach (var tag in InputTags)
            foreach (var naming in Namings)
            {
                if (naming.Title.StartsWith("command")) continue;
                id++;
                cases.Add(($"{tag}/{naming.Title}",
                    $"<StackPanel><StackPanel.Resources><sys:String x:Key='s'>Res</sys:String><Style x:Key='named' TargetType='FrameworkElement'><Setter Property='AutomationProperties.Name' Value='Styled'/></Style><Style x:Key='trig' TargetType='FrameworkElement'><Style.Triggers><Trigger Property='IsEnabled' Value='True'><Setter Property='AutomationProperties.Name' Value='Trig'/></Trigger></Style.Triggers></Style></StackPanel.Resources>" +
                    $"{naming.Extra.Replace("~", id.ToString())}<{tag} x:Name='p{id}' {naming.Attr.Replace("~", id.ToString())}/></StackPanel>"));
            }

        const int perWindow = 60;
        for (var start = 0; start < cases.Count; start += perWindow)
        {
            var batch = cases.Skip(start).Take(perWindow).ToList();
            var body = string.Concat(batch.Select(b => b.Xaml)).Replace('\'', '"');
            var result = Audit(WindowXaml(body, ""), null);
            var titles = batch.SelectMany((b, i) => new[] { (Id: "p" + (start + i + 1), b.Title) }).ToDictionary(x => x.Id, x => x.Title);
            using var shown = Host.Show(body, "", 420, 300);
            var tree = Host.Tree(shown.Handle).Where(n => n.Id.Length > 0).GroupBy(n => n.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var j in NameJudgements(result))
                if (XamlMarkup.NameOf(j.Element) is { } name && titles.TryGetValue(name, out var title))
                    CompareName(t, title, j, tree.GetValueOrDefault(name));
        }
        t.Print($"generated ({cases.Count} cases)");
        return t.Wrong;
    }

    // ───────────────────────── 鍵盤、焦點、大小 ─────────────────────────

    public static int Tabs()
    {
        var t = new Tally();
        foreach (var c in Probe.Load("tabs.txt").Concat(Probe.Load("more-tabs.txt")))
        {
            try
            {
                var body = "<Button x:Name=\"a\"/>" + c.Body + "<Button x:Name=\"z\"/>";
                var result = Audit(WindowXaml(body, c.Resources), null);
                using var shown = Host.Show(body, c.Resources);
                var stops = Host.TabStops(shown);
                foreach (var j in result.Judgements.Where(x => x.Check is "tab-order" or "mouse" && XamlMarkup.NameOf(x.Element) == "p"))
                {
                    if (j.Verdict is Verdict.Blocked or Verdict.NotJudged) { t.Skip($"{j.Check} {j.Reason}"); continue; }
                    // PART_EditableTextBox 之類的內部零件算到得了
                    var reached = stops.Contains("p") || stops.Any(s => s.StartsWith("PART_", StringComparison.Ordinal));
                    var excused = j.Verdict == Verdict.Pass && j.Reason is not null;      // Enter／Esc、存取鍵：不靠 Tab
                    var ok = j.Verdict == Verdict.Finding ? !reached : j.Check == "mouse" || reached || excused || NotLive(c.Body);
                    if (ok) t.Ok++;
                    else { t.Wrong++; Console.WriteLine($"  WRONG {c.Title}: tool {j.Check} {j.Verdict}; stops {string.Join(" → ", stops)}"); }
                }
            }
            catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
        }
        t.Print("tab order");
        return t.Wrong;

        // 停用、收合、容器的 TabNavigation=None：只判元素自己明寫的 False，這些刻意不管
        static bool NotLive(string body) => body.Contains("IsEnabled=\"False\"") || body.Contains("Collapsed") || body.Contains("TabNavigation=");
    }

    /// <summary>整個順序：工具列的站 vs. 真的按 Tab。「不確定」的站兩種都算對。</summary>
    public static int Walk()
    {
        var t = new Tally();
        foreach (var c in Probe.Load("walk.txt"))
        {
            try
            {
                var body = "<Button x:Name=\"a\"/>" + c.Body + "<Button x:Name=\"z\"/>";
                var project = Project.FromText(WindowXaml(body, c.Resources));
                using var shown = Host.Show(body, c.Resources);
                var real = Host.TabStops(shown).Select(Part).ToList();
                var walk = XamlA11y.Core.Walk.TabWalk.Of(project, project.Docs[0]);
                var stops = walk.Stops.Where(s => s.Kind == XamlA11y.Core.Walk.WalkKind.Stop).Select(s => s.Control is "Expander" or "DatePicker" or "Calendar" || s.Control == "ComboBox" && (string?)s.Element.Attribute("IsEditable") == "True" ? "*" : XamlMarkup.NameOf(s.Element) ?? s.Control).ToList();
                if (walk.Stops.Any(s => s.Kind != XamlA11y.Core.Walk.WalkKind.Stop)) { t.Skip(string.Join(", ", walk.Stops.Select(s => s.Note).OfType<string>().Distinct())); continue; }
                if (real.SequenceEqual(stops)) t.Ok++;
                else { t.Wrong++; Console.WriteLine($"  WRONG {c.Title}: Tab {string.Join(" → ", real)}; tool {string.Join(" → ", stops)}"); }
            }
            catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
        }
        t.Print("tab walk");
        return t.Wrong;

        static string Part(string s) => s is "HeaderSite" or "PART_TextBox" or "PART_EditableTextBox" or "CalendarDayButton" ? "*" : s;
    }

    /// <summary>畫面的字與名稱：工具說名稱不包含畫面的字，真的 UIA 名稱也不包含；說有，真的有。比法另外寫一份。</summary>
    public static int Labels()
    {
        var t = new Tally();
        foreach (var c in Probe.Load("labels.txt"))
        {
            try
            {
                var result = Audit(WindowXaml(c.Body, c.Resources), null);
                using var shown = Host.Show(c.Body, c.Resources);
                var node = Host.Tree(shown.Handle).FirstOrDefault(n => n.Id == "p");
                var judged = result.Judgements.Where(j => j.Check == "visible-text" && XamlMarkup.NameOf(j.Element) == "p").ToList();
                var texts = Host.ShownTexts(shown, "p");
                var contains = node is not null && Words(node.Name).Contains(Words(string.Join(" ", texts)), StringComparison.Ordinal);
                if (judged.Count == 0 || texts.Count == 0) { t.Skip("not compared"); Console.WriteLine($"    not compared {c.Title}: UIA {node?.NameShown}, shows {string.Join(" | ", texts)}"); continue; }
                if (judged.Any(j => j.Verdict == Verdict.Finding) == !contains) t.Ok++;
                else { t.Wrong++; Console.WriteLine($"  WRONG {c.Title}: tool {judged[0].Verdict}; UIA name {node?.NameShown}; shows {string.Join(" | ", texts)}"); }
            }
            catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
        }
        t.Print("visible text in the name");
        return t.Wrong;

        // 中文沒有空格：前後不用是字的邊界
        static string Words(string s) => s.Any(c => c >= 0x2E80) ? string.Concat(s.Where(char.IsLetterOrDigit)) : " " + string.Join(" ", System.Text.RegularExpressions.Regex.Matches(s.ToLowerInvariant(), @"[\p{L}\p{N}]+").Select(m => m.Value)) + " ";
    }

    public static int FocusCases(string file, string? theme)
    {
        Diag.ShowFocusVisuals();
        var t = new Tally();
        foreach (var c in Probe.Load(file))
        {
            try
            {
                var body = "<Button x:Name=\"first\" Content=\"first\"/><Border Height=\"10\"/>" + c.Body;
                var result = Audit(WindowXaml(body, c.Resources), theme);
                using var shown = Host.Show(body, c.Resources);
                var measured = Probe.Measure(shown);
                var judged = result.Judgements.Where(x => x.Check == "focus").ToList();
                if (judged.Count == 0) continue;
                if (!Probe.ReachedTarget) { t.Skip("Tab did not reach it in the oracle"); continue; }
                foreach (var j in judged)
                {
                    if (j.Verdict is Verdict.Blocked or Verdict.NotJudged) { t.Skip(j.Reason); continue; }
                    var ok = (j.Verdict == Verdict.Finding) == (Probe.ChangedPixels == 0);
                    if (ok) t.Ok++;
                    else { t.Wrong++; Console.WriteLine($"  WRONG {c.Title}: tool {j.Verdict} ({j.Reason}); {measured}"); }
                }
            }
            catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
        }
        t.Print("focus visible");
        return t.Wrong;
    }

    /// <summary>佈景底下的焦點：每個佈景一組（等動畫跑完再比）。</summary>
    public static int ThemeFocusCases()
    {
        var wrong = 0;
        Probe.SettleMilliseconds = 600;
        foreach (var theme in (string[])["mahapps", "materialdesign", "hc", "wpfui", "fluent"])
        {
            Parts.UseTheme(theme);
            Console.WriteLine($"[{theme}]");
            wrong += FocusCases("focus-themed.txt", theme);
        }
        Probe.SettleMilliseconds = 0;
        Parts.UseTheme(null);
        return wrong;
    }

    /// <summary>item-type-name：資料產生的項目念出來是不是型別名。</summary>
    public static int ItemCases()
    {
        var t = new Tally();
        foreach (var c in Probe.Load("items.txt"))
        {
            try
            {
                var body = c.Body.Replace("[O]", Items.O);
                var result = Audit(WindowXaml(Items.ToolXaml(body), c.Resources), null, Items.Code);
                using var shown = Host.Show(body, c.Resources);
                var name = Items.ItemName(Host.Tree(shown.Handle), c.Title) ?? "";
                foreach (var j in result.Judgements.Where(x => x.Check == "item-names" && XamlMarkup.NameOf(x.Element) == "p"))
                {
                    if (j.Verdict is Verdict.Blocked or Verdict.NotJudged) { t.Skip(j.Reason); continue; }
                    var ok = (j.Verdict == Verdict.Finding) == name.StartsWith("UiaOracle.", StringComparison.Ordinal);
                    if (ok) t.Ok++;
                    else { t.Wrong++; Console.WriteLine($"  WRONG {c.Title}: tool {j.Verdict} ({j.Reason}); WPF '{name}'"); }
                }
            }
            catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
        }
        t.Print("items from data");
        return t.Wrong;
    }

    /// <summary>silent-tab-stop：Tab 停得到、UIA 樹上沒有。</summary>
    /// <summary>
    /// mouse-only：工具說「滑鼠按得到、鍵盤按不到」，WPF 的 tab 序裡真的沒有它嗎。
    ///
    /// 這一條是六條 Fail 級裡最後一條進 oracle 的（2026-12-15）。在那之前它**只有單元測試**，
    /// 測的是這支工具自己的邏輯；而它宣稱的「鍵盤到不了」是執行期的事。規則本身防誤報防了九道
    /// （拖曳、容器裡有真控制項、裝在按鈕裡、自己有鍵盤處理、範本、項目範本、只有 Preview、
    /// 同一個動作別處也有、code-behind 動過 Focusable），所以問題不是「它大概會誤報」，
    /// 是**沒有人驗過它不會**。
    ///
    /// ⚠ 給 WPF 的那份 XAML **不帶事件屬性** —— `XamlReader` 沒有 code-behind 類別會丟。
    ///   處理器只加在工具那一邊（<see cref="WithHandlers"/>）。那個替換成立的前提是
    ///   「掛處理器不會改變 focusability」，`attach` 那一組用程式真的掛上去再量一次，把它釘住。
    ///
    /// ⚠ 兩件事分開問，因為修法建議靠的是第二件：
    ///   (1) 工具報 mouse-only ⟺ WPF 的 tab 序裡沒有它；
    ///   (2) Border 到底在不在 UIA 樹裡 —— 規則的修法寫「把 Border 設成 focusable 可以修好 Tab，
    ///       但 Border 永遠不在 UI Automation 樹裡」。那是比 (1) 更強的宣稱，錯的話工具就是在叫人
    ///       做比必要更大的改動（坑 56 的同一類）。
    /// </summary>
    public static int MouseCases()
    {
        var t = new Tally();
        foreach (var c in Probe.Load("mouse.txt"))
        {
            try
            {
                if (c.Group == "attach") { AttachCase(c, t); continue; }

                // 範本那一案的 x:Name="p" 在資源裡，不在 body 裡
                var inBody = c.Body.Contains("x:Name=\"p\"", StringComparison.Ordinal);
                var toolXaml = WindowXaml(inBody ? WithHandlers(c.Body, c.Title) : c.Body,
                    inBody ? c.Resources : WithHandlers(c.Resources, c.Title));
                var result = Audit(toolXaml, null);
                var judged = result.Judgements
                    .Where(x => x.Check == "mouse" && XamlMarkup.NameOf(x.Element) == "p")
                    .ToList();
                if (judged.Count == 0) { t.Skip("the rule never reached it"); continue; }
                if (judged.Any(j => j.Verdict is Verdict.NotJudged or Verdict.Blocked)) { t.Skip(judged[0].Reason); continue; }

                using var shown = Host.Show(c.Body, c.Resources);
                var reachable = Host.TabStops(shown).Contains("p");
                var inTree = Host.Tree(shown.Handle).Any(n => n.Id == "p");
                var finding = judged.FirstOrDefault(j => j.Verdict == Verdict.Finding);
                var found = finding is not null;

                // 比的是**訊息說了什麼**，不只是報不報。判定本身用 Tab 推翻不了：規則已經跳掉所有
                // 自己有鍵盤處理的元素，所以報出來的那些必然沒有鍵盤路徑可以做同一件事，不管 Tab 到不到得了。
                // 會說謊的是那句話 —— 2026-12-15 第一次跑就抓到六案（焦點進得去卻說「鍵盤到不了」）。
                var saysUnreachable = finding?.Reason?.Contains("cannot reach it", StringComparison.Ordinal) == true;
                var saysFocusOnly = finding?.Reason?.Contains("can only focus it", StringComparison.Ordinal) == true;

                if (found && saysUnreachable == saysFocusOnly)
                {
                    t.Wrong++;
                    Console.WriteLine($"  WRONG {c.Title}: the message says neither (or both): {finding!.Reason}");
                }
                else if (found && saysUnreachable && reachable)
                {
                    t.Wrong++;
                    Console.WriteLine($"  WRONG {c.Title}: the tool says the keyboard cannot reach it, but Tab does");
                }
                else if (found && saysFocusOnly && !reachable)
                {
                    t.Wrong++;
                    Console.WriteLine($"  WRONG {c.Title}: the tool says the keyboard can focus it, but Tab never gets there");
                }
                else if (!found)
                {
                    t.Wrong++;
                    Console.WriteLine($"  WRONG {c.Title}: the rule reached a verdict but did not report it");
                }
                else if (c.Title.StartsWith("Border", StringComparison.Ordinal) && inTree)
                {
                    // 修法建議說「Border 永遠不在 UIA 樹裡」。在的話那句話要改。
                    t.Wrong++;
                    Console.WriteLine($"  WRONG {c.Title}: the fix advice says a Border is never in the UIA tree, but it is");
                }
                else t.Ok++;

                Console.WriteLine($"    {c.Title,-42} tool={(found ? "mouse-only" : "-"),-10} tab={(reachable ? 1 : 0)} uia={(inTree ? 1 : 0)}");
            }
            catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
        }
        t.Print("mouse-only");
        return t.Wrong;
    }

    /// <summary>工具那一邊才有的滑鼠處理器（WPF 那一邊不能有，見 <see cref="MouseCases"/> 的檔頭）。</summary>
    private static string WithHandlers(string body, string title)
    {
        var attrs = " MouseUp=\"OnTap\"" + (title.Contains("KeyDown", StringComparison.Ordinal) ? " KeyDown=\"OnKey\"" : "");
        var at = body.IndexOf("x:Name=\"p\"", StringComparison.Ordinal);
        if (at < 0) throw new InvalidOperationException("案例裡沒有 x:Name=\"p\"");
        return body[..at] + attrs.TrimStart() + " " + body[at..];
    }

    /// <summary>用程式把處理器掛上去，確認 tab 序沒變 —— <see cref="WithHandlers"/> 的替換靠這個成立。</summary>
    private static void AttachCase(Probe.Fact c, Tally t)
    {
        using var shown = Host.Show(c.Body, c.Resources);
        var before = Host.TabStops(shown);
        if (shown.Find("p") is not { } element) { t.Skip("not in the visual tree"); return; }
        element.MouseUp += (_, _) => { };
        var after = Host.TabStops(shown);
        if (before.SequenceEqual(after, StringComparer.Ordinal)) t.Ok++;
        else
        {
            t.Wrong++;
            Console.WriteLine($"  WRONG {c.Title}: attaching a handler changed the tab order "
                + $"({string.Join(",", before)} → {string.Join(",", after)})");
        }
    }

    public static int SilentCases()
    {
        var t = new Tally();
        foreach (var c in Probe.Load("silent.txt"))
        {
            try
            {
                var body = "<Button x:Name=\"a\"/>" + c.Body.Replace("[O]", Items.O) + "<Button x:Name=\"z\"/>";
                var result = Audit(WindowXaml(body, c.Resources), null, Items.Code);
                using var shown = Host.Show(body, c.Resources);
                var silent = !Host.Tree(shown.Handle).Any(n => n.Id == "p") && Host.TabStops(shown).Contains("p");
                var judged = result.Judgements.Where(x => x.Check == "silent-stops" && XamlMarkup.NameOf(x.Element) == "p").ToList();
                var found = judged.Any(j => j.Verdict == Verdict.Finding);
                if (judged.Any(j => j.Verdict is Verdict.NotJudged or Verdict.Blocked)) t.Skip(judged[0].Reason);
                else if (found == silent) t.Ok++;
                else { t.Wrong++; Console.WriteLine($"  WRONG {c.Title}: tool {(found ? "finding" : "nothing")}; WPF {(silent ? "silent" : "not silent")}"); }
            }
            catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
        }
        t.Print("silent tab stops");
        return t.Wrong;
    }

    /// <summary>small-target：工具算的上界 ≥ 真的大小（BoundingRectangle），而且工具報的真的小於 24。</summary>
    public static int Sizes()
    {
        var t = new Tally();
        foreach (var c in Probe.Load("sizes.txt"))
        {
            try
            {
                var result = Audit(WindowXaml(c.Body, c.Resources), null);
                using var shown = Host.Show(c.Body, c.Resources);
                var dpi = VisualTreeHelper.GetDpi(shown.Window).DpiScaleX;
                var tree = Host.Tree(shown.Handle);
                foreach (var j in result.Judgements.Where(x => x.Check == "target-size" && XamlMarkup.NameOf(x.Element) == "p"))
                {
                    var n = tree.First(x => x.Id == "p");
                    double w = n.Width / dpi, h = n.Height / dpi;
                    if (j.Verdict is Verdict.NotJudged or Verdict.Blocked) { t.Skip(j.Reason); continue; }
                    var small = w < 23.6 || h < 23.6;
                    var expectFinding = c.Group == "fail";
                    var ok = j.Verdict == Verdict.Finding ? small && expectFinding : !expectFinding;
                    if (ok) t.Ok++;
                    else { t.Wrong++; Console.WriteLine($"  WRONG {c.Title}: tool {j.Verdict} ({j.Reason}); WPF {w:0.#}×{h:0.#}"); }
                }
            }
            catch (Exception ex) { Console.WriteLine($"  !! {c.Title}: {ex.GetBaseException().Message.Split('\n')[0]}"); t.Wrong++; }
        }
        t.Print("target size");
        return t.Wrong;
    }
}

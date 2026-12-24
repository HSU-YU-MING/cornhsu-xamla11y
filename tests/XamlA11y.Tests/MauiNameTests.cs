using System.Text.RegularExpressions;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Rules;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// .NET MAUI 的名稱判定（只量了 Windows）。真值是 <c>prototype/MauiOracle</c> 量到、凍在 <c>facts/maui-names.txt</c> 的那一份
/// （MAUI 10.0.130、Windows App SDK 1.8，真的開一個 WinUI 3 視窗、從外面讀 UIA）。
/// ⚠ 最重要的是 <see cref="Every_probe_agrees_with_the_oracle"/>：它把 <c>Probes.xaml</c> 整份原樣交給規則，
/// 規則說「沒有名稱」的，oracle 必須也量到空的；說「通過」的，oracle 必須量到有字。
/// </summary>
public class MauiNameTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"";

    private static AuditResult Maui(string body, params (string File, string Xaml)[] more)
    {
        var f = new Folder().Add("A/P.xaml", $"<ContentPage {Ns}><VerticalStackLayout>{body}</VerticalStackLayout></ContentPage>");
        foreach (var (file, xaml) in more) f.Add(file, xaml);
        return f.Audit();
    }

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static readonly string[] NameChecks = [Checks.ControlNames, Checks.InputNames, Checks.ListNames];

    // ── 真值 ──

    private sealed record Facts(
        Dictionary<string, string> Names, Dictionary<string, string> Inner,
        HashSet<string> Absent, Dictionary<string, List<string>> Items, Dictionary<string, List<string>> Menus);

    private static Facts ReadFacts()
    {
        var rows = File.ReadAllLines(Root("prototype", "MauiOracle", "facts", "maui-names.txt"))
            .Where(l => l.Length > 0 && !l.StartsWith('#')).Select(l => l.Split('|')).ToList();
        string Text(string s) => s == "[empty]" ? "" : s;
        return new Facts(
            rows.Where(p => p[0] == "name").ToDictionary(p => p[1], p => Text(p[3]), StringComparer.Ordinal),
            rows.Where(p => p[0] == "inner").ToDictionary(p => p[1], p => Text(p[3]), StringComparer.Ordinal),
            [.. rows.Where(p => p[0] == "peer" && p[2] == "absent").Select(p => p[1])],
            rows.Where(p => p[0] == "item").GroupBy(p => p[1][..p[1].IndexOf('[')])
                .ToDictionary(g => g.Key, g => g.Select(p => p[3]).ToList(), StringComparer.Ordinal),
            rows.Where(p => p[0] == "menu" && !p[1].StartsWith('[')).GroupBy(p => p[1][..p[1].IndexOf('[')])
                .ToDictionary(g => g.Key, g => g.Select(p => Text(p[3])).ToList(), StringComparer.Ordinal));
    }

    private static string ProbesPath => Root("prototype", "MauiOracle", "Probes.xaml");

    /// <summary>標題列那一頁（ToolbarItem、MenuBarItem）：第二輪起探針分兩個檔，兩個都要交給規則。</summary>
    private static string BarProbesPath => Root("prototype", "MauiOracle", "BarProbes.xaml");

    private static AuditResult AuditProbes() =>
        new Folder().Add("Probes.xaml", File.ReadAllText(ProbesPath)).Add("BarProbes.xaml", File.ReadAllText(BarProbesPath)).Audit();

    private static IEnumerable<XElement> ProbeElements(LoadOptions o = LoadOptions.None) =>
        XDocument.Load(ProbesPath, o).Descendants().Concat(XDocument.Load(BarProbesPath, o).Descendants());

    private static List<string> DeclaredProbes() =>
        [.. ProbeElements().Select(e => (string?)e.Attribute("AutomationId"))
            .OfType<string>().Where(id => id.StartsWith("P_", StringComparison.Ordinal) || id.StartsWith("C_", StringComparison.Ordinal))];

    /// <summary>報出來的那一筆說螢幕閱讀器念什麼（念型別名的那幾種不是空的）；空名稱是 null。</summary>
    private static string? Spoken(AuditResult r, Judgement j) =>
        r.Findings.FirstOrDefault(f => f.File == j.File && f.Line == j.Line && f.Kind == j.Kind)?.SpokenName;

    /// <summary>
    /// ⚠ 每一支探針：規則報「沒有名稱」→ oracle 量到的必須是空的（或只有空白）；規則說通過 → oracle 量到的必須有字。
    /// 擋著的不算數（那是規則說「不知道」），但擋著的支數有上限，不然這一條可以靠全部擋著而永遠綠。
    /// ⚠ SearchBar 的焦點落在它裡面那個 Edit，所以比的是 <c>inner|</c> 那一列（Group 自己那一列永遠是空的）。
    /// ⚠ 裸的 Stepper 自己不在 UIA 樹上，焦點停的兩顆鈕叫「-」「+」—— 規則報它沒有名稱是對的，那是唯一允許「absent 卻報」的一種。
    /// </summary>
    [Fact]
    public void Every_probe_agrees_with_the_oracle()
    {
        var facts = ReadFacts();
        var declared = DeclaredProbes();
        Assert.True(declared.Count >= 90, $"只從 Probes.xaml 抽到 {declared.Count} 支探針，抽取式壞了");
        // 宣告的每一支都在凍結表上（量到名稱，或量到不在樹上）
        Assert.DoesNotContain(declared, id => !facts.Names.ContainsKey(id) && !facts.Absent.Contains(id));

        var r = AuditProbes();
        var agreed = 0;
        var blocked = new List<string>();
        var wrong = new List<string>();
        var unrealized = 0;
        foreach (var id in declared)
        {
            var mine = r.Judgements.Where(j => (string?)j.Element.Attribute("AutomationId") == id && NameChecks.Contains(j.Check)).ToList();
            if (mine.Count == 0)
            {
                // 不是候選（Label、Image、不在樹上的…）：不在樹上的本來就不該被判
                continue;
            }
            var j = Assert.Single(mine);
            var control = j.Element.Name.LocalName;
            var absent = facts.Absent.Contains(id);
            var heard = facts.Inner.TryGetValue(id, out var inner) ? inner : facts.Names.GetValueOrDefault(id, "");
            switch (j.Verdict)
            {
                case Verdict.Finding when Spoken(r, j) is { } spoken:
                    // 念型別名的那幾種（TableView、EntryCell）：報的那段字要跟 oracle 量到的一模一樣
                    if (absent || heard != spoken) wrong.Add($"{id}: 規則說念「{spoken}」，oracle 量到「{heard}」");
                    else agreed++;
                    break;
                case Verdict.Finding:
                    if (absent ? control != "Stepper" : heard.Trim().Length > 0)
                        wrong.Add($"{id}: 規則說沒有名稱，oracle 量到「{heard}」{(absent ? "（不在樹上）" : "")}");
                    else agreed++;
                    break;
                case Verdict.Blocked when j.Reason == "a .NET MAUI control the oracle probed but could not get onto the UIA tree on Windows":
                    // 「量了而量到的是上不了樹」：oracle 那一列必須真的是 absent，不然這句話是假的
                    if (!absent) wrong.Add($"{id}: 規則說上不了樹，oracle 量到「{heard}」");
                    else unrealized++;
                    break;
                case Verdict.Pass:
                    if (absent || heard.Trim().Length == 0) wrong.Add($"{id}: 規則說通過，oracle 量到{(absent ? "不在樹上" : "空的")}");
                    else agreed++;
                    break;
                default:
                    blocked.Add($"{id}: {j.Verdict} {j.Reason}");
                    break;
            }
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.True(agreed >= 75, $"只比到 {agreed} 支");
        Assert.True(unrealized >= 7, $"上不了樹的只比到 {unrealized} 支（SwipeItem ×5、SwipeItemView ×2、次要的 ToolbarItem）");
        // 擋著的：探針裡刻意放的綁定（Description="{Binding}" 那種在項目範本裡，不在這一層）不該有；上限寫死
        Assert.True(blocked.Count <= 2, "擋著的太多：\n" + string.Join("\n", blocked));
    }

    /// <summary>
    /// 項目那一組：用 ItemTemplate 的 CollectionView／CarouselView，報「念成型別名」↔ oracle 的第一個項目真的是型別名；
    /// 說通過 ↔ 不是型別名、也不是空的。
    /// </summary>
    [Fact]
    public void Every_list_probe_agrees_with_the_oracle_about_its_items()
    {
        var facts = ReadFacts();
        var r = AuditProbes();
        var agreed = 0;
        var wrong = new List<string>();
        foreach (var j in r.Judgements.Where(j => j.Check == Checks.ItemNames))
        {
            var id = (string)j.Element.Attribute("AutomationId")!;
            var first = Assert.Contains(id, (IDictionary<string, List<string>>)facts.Items)[0];
            var typeName = first == MauiNames.ItemTypeName || first.StartsWith(MauiNames.CellTypePrefix, StringComparison.Ordinal);
            if (j.Verdict == Verdict.Finding && first != Spoken(r, j)) wrong.Add($"{id}: 規則說念「{Spoken(r, j)}」，oracle 量到「{first}」");
            else if (j.Verdict == Verdict.Pass && (typeName || first is "[none]" or "")) wrong.Add($"{id}: 規則說通過，oracle 量到「{first}」");
            else if (j.Verdict is Verdict.Finding or Verdict.Pass) agreed++;
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.True(agreed >= 15, $"只比到 {agreed} 支");
        // 反方向：oracle 量到型別名的每一支，規則都要報（不能靠不判漏掉）
        // ⚠ 唯一的例外是專案自己的控制項當最外層（C_RootCustom）：量到的是型別名，但那個類別可以在自己身上設 Description，
        //   這支不跟類別，所以擋著 —— 而且理由必須講這一件，不是「沒量過」
        var reported = r.Findings.Where(f => f.Kind == Kinds.ItemTypeName).Select(f => f.Line).ToHashSet();
        var doc = XDocument.Load(ProbesPath, LoadOptions.SetLineInfo);
        foreach (var (id, items) in facts.Items.Where(p => p.Value[0] == MauiNames.ItemTypeName || p.Value[0].StartsWith(MauiNames.CellTypePrefix, StringComparison.Ordinal)))
        {
            var e = doc.Descendants().Single(d => (string?)d.Attribute("AutomationId") == id);
            var line = ((System.Xml.IXmlLineInfo)e).LineNumber;
            if (id == "C_RootCustom")
            {
                Assert.Contains(r.Judgements, j => j.Line == line && j.Check == Checks.ItemNames && j.Verdict == Verdict.Blocked && j.Reason!.Contains("a control of its own", StringComparison.Ordinal));
                continue;
            }
            Assert.True(reported.Contains(line), $"{id} 量到型別名，規則沒報");
        }
    }

    // ── 表 ──

    [Fact]
    public void Every_type_in_the_table_has_a_probe_behind_it()
    {
        var probed = ProbeElements()
            .Where(e => ((string?)e.Attribute("AutomationId"))?.StartsWith("P_", StringComparison.Ordinal) == true
                        || ((string?)e.Attribute("AutomationId"))?.StartsWith("C_", StringComparison.Ordinal) == true)
            .Select(e => e.Name.LocalName).ToHashSet(StringComparer.Ordinal);
        // 選單的項目 MAUI 不交 AutomationId，探針是照順序讀的那幾列（Every_menu_probe_agrees_with_the_oracle）
        probed.UnionWith(MenuProbes().SelectMany(m => m.Value).Select(e => e.Name.LocalName));
        Assert.DoesNotContain(MauiNames.Sources.Keys, k => !probed.Contains(k));
        // 沒量過的那一組真的沒有探針：有了就該進表
        Assert.DoesNotContain(MauiNames.Unmeasured, probed.Contains);
        // 上不了樹的那一組：每一種都有一支探針，而且凍結表上它真的是 absent（不然這個分類是想擋什麼就寫什麼）
        var absent = ReadFacts().Absent;
        foreach (var kind in MauiNames.Unrealizable)
            Assert.Contains(ProbeElements(), e => e.Name.LocalName == kind && (string?)e.Attribute("AutomationId") is { } id && absent.Contains(id));
        // TableView 的格子：量過的每一種都真的寫在 C_Table 裡
        var table = ProbeElements().Single(e => (string?)e.Attribute("AutomationId") == "C_Table");
        Assert.DoesNotContain(MauiNames.Cells, k => !table.Descendants().Any(d => d.Name.LocalName == k));
        // 項目範本最外層：表上每一種都有一支 C_Root 探針（或既有的 Template 探針）
        var roots = ProbeElements()
            .Where(e => e.Name.LocalName == "DataTemplate")
            .Select(t => t.Elements().First().Name.LocalName).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(MauiNames.TypeNameRoots, k => !roots.Contains(k));
        Assert.DoesNotContain(MauiNames.DataRoots, k => !roots.Contains(k));
    }

    /// <summary>
    /// 選單的探針照順序：右鍵選單（menu|flyout）、選單列（menu|bar）、打開的第一個選單列項目（menu|baropen）、
    /// C_CtxCells 第一格右鍵打開的 ContextActions（menu|cell）。
    /// 子選單裡的項目沒打開，不算。
    /// </summary>
    private static Dictionary<string, List<XElement>> MenuProbes()
    {
        var page = XDocument.Load(ProbesPath, LoadOptions.SetLineInfo);
        var bar = XDocument.Load(BarProbesPath, LoadOptions.SetLineInfo);
        var bars = bar.Descendants().Where(e => e.Name.LocalName == "MenuBarItem").ToList();
        return new(StringComparer.Ordinal)
        {
            ["flyout"] = [.. page.Descendants().Single(e => e.Name.LocalName == "MenuFlyout").Elements()],
            ["bar"] = bars,
            ["baropen"] = [.. bars[0].Elements()],
            ["cell"] = [.. page.Descendants().Single(e => e.Name.LocalName == "TextCell.ContextActions").Elements()],
        };
    }

    /// <summary>
    /// 選單的項目 MAUI 不把 AutomationId 交給 UIA，所以凍結表照順序記（menu|…[i]）。這裡照同一個順序一支一支對：
    /// 規則說沒有名稱 ↔ oracle 量到空的；說通過 ↔ 有字。兩邊的支數也要一樣，不然順序對不上。
    /// </summary>
    [Fact]
    public void Every_menu_probe_agrees_with_the_oracle()
    {
        var facts = ReadFacts();
        var r = AuditProbes();
        var compared = 0;
        foreach (var (kind, elements) in MenuProbes())
        {
            var heard = Assert.Contains(kind, (IDictionary<string, List<string>>)facts.Menus);
            Assert.Equal(elements.Count, heard.Count);
            var file = kind is "flyout" or "cell" ? "Probes.xaml" : "BarProbes.xaml";
            for (var i = 0; i < elements.Count; i++)
            {
                var line = ((System.Xml.IXmlLineInfo)elements[i]).LineNumber;
                var j = Assert.Single(r.Judgements, j => j.File == file && j.Line == line && j.Check == Checks.ControlNames);
                if (j.Verdict == Verdict.Finding) Assert.True(heard[i].Trim().Length == 0, $"{kind}[{i}]: 規則說沒有名稱，oracle 量到「{heard[i]}」");
                else if (j.Verdict == Verdict.Pass) Assert.True(heard[i].Trim().Length > 0, $"{kind}[{i}]: 規則說通過，oracle 量到空的");
                else Assert.Fail($"{kind}[{i}]: {j.Verdict} {j.Reason}");
                compared++;
            }
        }
        Assert.True(compared >= 21, $"只比到 {compared} 支");
    }

    /// <summary>
    /// 格子的 ContextActions（menu|cell）與 Shell 的側邊選單（maui-shell.txt）量的是兩條路，答案不一樣：
    /// 格子裡沒有字的是空的，Shell 裡沒有字的念型別名。細節在 MauiShellTests。
    /// </summary>
    [Fact]
    public void A_shell_menu_item_is_not_judged_with_the_cell_measurement()
    {
        var r = new Folder().Add("A/AppShell.xaml", $"<Shell {Ns}><MenuItem Text=\"Help\"/><MenuItem IconImageSource=\"a.png\"/></Shell>").Audit();
        Assert.Equal(MauiNames.ShellItemTypeName, Assert.Single(r.Findings).SpokenName);
        Assert.Single(r.Judgements, j => j.Check == Checks.ControlNames && j.Verdict == Verdict.Pass);
    }

    /// <summary>名稱四組（maui-names.txt）加其餘七組（maui-measure.txt）：十一組都跑。少一組，Trust 那句會自己退回「N 組跑了、M 組沒跑」。</summary>
    [Fact]
    public void Every_group_runs_on_maui() =>
        Assert.Equal(Kinds.StaticChecks.Select(c => c.Id).Order(StringComparer.Ordinal), MauiRules.Ran.Order(StringComparer.Ordinal));

    // ── 規則 ──

    private static string Verdicts(AuditResult r) => string.Join(",", r.Judgements.Where(j => NameChecks.Contains(j.Check) || j.Check == Checks.ItemNames).Select(j => $"{j.Check}:{j.Verdict}"));

    [Theory]
    [InlineData("<Button Text=\"Save\"/>", "control-names:Pass")]
    [InlineData("<Button ImageSource=\"a.png\"/>", "control-names:Finding")]
    [InlineData("<Button ImageSource=\"a.png\" SemanticProperties.Description=\"Save\"/>", "control-names:Pass")]
    [InlineData("<Button ImageSource=\"a.png\" SemanticProperties.Description=\"\"/>", "control-names:Finding")] // 空字串＝沒寫
    [InlineData("<Button ImageSource=\"a.png\" AutomationProperties.Name=\"Save\"/>", "control-names:Finding")] // 舊的屬性沒作用
    [InlineData("<Button ImageSource=\"a.png\" ToolTipProperties.Text=\"Save\"/>", "control-names:Finding")]
    [InlineData("<Button ImageSource=\"a.png\" SemanticProperties.Hint=\"Save\"/>", "control-names:Finding")]
    [InlineData("<Button Text=\"{Binding Title}\"/>", "control-names:Blocked")]
    [InlineData("<Button ImageSource=\"a.png\" AutomationProperties.IsInAccessibleTree=\"False\"/>", "")] // 不在樹上：不是候選
    [InlineData("<CheckBox/>", "control-names:Finding")]
    [InlineData("<Switch SemanticProperties.Description=\"Wi-Fi\"/>", "control-names:Pass")]
    [InlineData("<TimePicker/>", "control-names:Pass")] // 框架自己的「時間選擇器」
    [InlineData("<DatePicker/>", "control-names:Finding")]
    [InlineData("<Stepper/>", "control-names:Finding")]
    [InlineData("<RadioButton Content=\"Red\"/>", "control-names:Pass")]
    [InlineData("<RadioButton><Label Text=\"Red\"/></RadioButton>", "control-names:Pass")]
    [InlineData("<RadioButton><HorizontalStackLayout><Image Source=\"a.png\"/><Label Text=\"Red\"/></HorizontalStackLayout></RadioButton>", "control-names:Finding")]
    [InlineData("<RadioButton><Image Source=\"a.png\"/></RadioButton>", "control-names:Blocked")] // 沒量過的元素
    [InlineData("<Entry Placeholder=\"Name\"/>", "input-names:Pass")]
    [InlineData("<Entry Text=\"typed\"/>", "input-names:Finding")]
    [InlineData("<Picker Title=\"Colour\"/>", "input-names:Pass")]
    [InlineData("<SearchBar Placeholder=\"Search\"/>", "input-names:Pass")]
    [InlineData("<ToolbarItem Text=\"Save\"/>", "control-names:Pass")]
    [InlineData("<ToolbarItem IconImageSource=\"a.png\"/>", "control-names:Finding")]
    [InlineData("<ToolbarItem IconImageSource=\"a.png\" SemanticProperties.Description=\"Save\"/>", "control-names:Finding")] // 工具列上 Description 也不算（P_TbIconDesc）
    [InlineData("<ToolbarItem Text=\"Save\" Order=\"Secondary\"/>", "control-names:Blocked")] // 收在「其他選項」裡，沒實體化
    [InlineData("<MenuFlyoutItem IconImageSource=\"a.png\" SemanticProperties.Description=\"Open\"/>", "control-names:Finding")]
    // 格子的 ContextActions（menu|cell）：只有 Text；Description、舊的 AutomationProperties.Name 都沒作用
    [InlineData("<ListView><ListView.ItemTemplate><DataTemplate><TextCell Text=\"a\"><TextCell.ContextActions><MenuItem Text=\"Delete\"/></TextCell.ContextActions></TextCell></DataTemplate></ListView.ItemTemplate></ListView>", "list-names:Finding,item-names:NotJudged,control-names:Pass")]
    [InlineData("<ListView><ListView.ItemTemplate><DataTemplate><ViewCell><ViewCell.ContextActions><MenuItem IconImageSource=\"a.png\" SemanticProperties.Description=\"Delete\"/></ViewCell.ContextActions><Label Text=\"a\"/></ViewCell></DataTemplate></ListView.ItemTemplate></ListView>", "list-names:Finding,item-names:NotJudged,control-names:Finding")]
    [InlineData("<ListView><ListView.ItemTemplate><DataTemplate><ViewCell><ViewCell.ContextActions><MenuItem AutomationProperties.Name=\"Delete\"/></ViewCell.ContextActions><Label Text=\"a\"/></ViewCell></DataTemplate></ListView.ItemTemplate></ListView>", "list-names:Finding,item-names:NotJudged,control-names:Finding")]
    [InlineData("<MenuBarItem Text=\"File\"/>", "control-names:Pass")]
    [InlineData("<SwipeItem Text=\"Delete\"/>", "control-names:Blocked")] // 量了，上不了樹
    [InlineData("<MenuItem Text=\"Delete\"/>", "control-names:Blocked")] // 沒量過
    [InlineData("<IndicatorView/>", "")] // 沒有 Description 就不在樹上：不是候選
    [InlineData("<TableView><TableRoot><TableSection><TextCell Text=\"A\"/></TableSection></TableRoot></TableView>", "list-names:Finding,item-names:Finding")]
    [InlineData("<TableView SemanticProperties.Description=\"Settings\"><TableRoot><TableSection><TextCell Text=\"A\" SemanticProperties.Description=\"A\"/></TableSection></TableRoot></TableView>", "list-names:Pass,item-names:Finding")]
    [InlineData("<TableView><TableRoot><TableSection><EntryCell Label=\"Name\"/></TableSection></TableRoot></TableView>", "list-names:Finding,item-names:Finding,input-names:Finding")]
    [InlineData("<ListView><ListView.ItemTemplate><DataTemplate><EntryCell Label=\"Name\"/></DataTemplate></ListView.ItemTemplate></ListView>", "list-names:Finding,item-names:NotJudged,input-names:Blocked")] // TableView 以外的格子沒量過
    public void Judges_what_was_measured(string body, string expected) => Assert.Equal(expected, Verdicts(Maui(body)));

    [Fact]
    public void An_item_template_without_a_description_on_its_root_reads_the_type_name()
    {
        const string list = "<CollectionView ItemsSource=\"{{Binding Items}}\" SemanticProperties.Description=\"People\"><CollectionView.ItemTemplate><DataTemplate>{0}</DataTemplate></CollectionView.ItemTemplate></CollectionView>";
        Assert.Equal("list-names:Pass,item-names:Finding", Verdicts(Maui(string.Format(list, "<Grid><Label Text=\"{Binding Name}\"/></Grid>"))));
        Assert.Equal("list-names:Pass,item-names:Pass", Verdicts(Maui(string.Format(list, "<Grid SemanticProperties.Description=\"{Binding Name}\"><Label Text=\"{Binding Name}\"/></Grid>"))));
        // 裡面的 Label 有描述救不了（C_CollectionTemplateInnerDesc）
        Assert.Equal("list-names:Pass,item-names:Finding", Verdicts(Maui(string.Format(list, "<Grid><Label SemanticProperties.Description=\"{Binding Name}\"/></Grid>"))));
        // SwipeView 最外層念資料自己（C_RootSwipe）
        Assert.Equal("list-names:Pass,item-names:NotJudged", Verdicts(Maui(string.Format(list, "<SwipeView><Label Text=\"{Binding Name}\"/></SwipeView>"))));
        // 第二輪量的最外層（C_RootFlex）
        Assert.Equal("list-names:Pass,item-names:Finding", Verdicts(Maui(string.Format(list, "<FlexLayout><Label Text=\"{Binding Name}\"/></FlexLayout>"))));
        // 專案自己的控制項：沒有 Description 擋著（類別可能自己設），寫在用的地方的 Description 是本地值、贏（C_RootCustomDesc）
        Assert.Equal("list-names:Pass,item-names:Blocked", Verdicts(Maui(string.Format(list, "<l:Card xmlns:l=\"clr-namespace:A\"/>"))));
        Assert.Equal("list-names:Pass,item-names:Pass", Verdicts(Maui(string.Format(list, "<l:Card xmlns:l=\"clr-namespace:A\" SemanticProperties.Description=\"{Binding Name}\"/>"))));
        // 沒量過的最外層
        Assert.Equal("list-names:Pass,item-names:Blocked", Verdicts(Maui(string.Format(list, "<RefreshView><Label Text=\"{Binding Name}\"/></RefreshView>"))));
    }

    [Fact]
    public void An_item_template_from_a_resource_is_followed_in_the_same_file()
    {
        var r = Maui("<VerticalStackLayout.Resources><DataTemplate x:Key=\"Row\"><Border><Label Text=\"{Binding .}\"/></Border></DataTemplate></VerticalStackLayout.Resources>"
                     + "<CollectionView ItemTemplate=\"{StaticResource Row}\" SemanticProperties.Description=\"People\"/>");
        Assert.Equal("list-names:Pass,item-names:Finding", Verdicts(r));
        Assert.Equal("list-names:Pass,item-names:Blocked", Verdicts(Maui("<CollectionView ItemTemplate=\"{StaticResource Elsewhere}\" SemanticProperties.Description=\"People\"/>")));
    }

    [Fact]
    public void A_style_that_may_set_the_name_blocks_it()
    {
        Assert.Equal("control-names:Blocked", Verdicts(Maui("<VerticalStackLayout.Resources><Style TargetType=\"Button\"><Setter Property=\"Text\" Value=\"Go\"/></Style></VerticalStackLayout.Resources><Button/>")));
        // 樣式只動顏色：照判
        Assert.Equal("control-names:Finding", Verdicts(Maui("<VerticalStackLayout.Resources><Style TargetType=\"Button\"><Setter Property=\"TextColor\" Value=\"Red\"/></Style></VerticalStackLayout.Resources><Button/>")));
        // 具名樣式不在掃描的檔案裡
        Assert.Equal("control-names:Blocked", Verdicts(Maui("<Button Style=\"{StaticResource Nowhere}\"/>")));
        // BasedOn 的那一份設了
        Assert.Equal("control-names:Blocked", Verdicts(Maui("<VerticalStackLayout.Resources><Style x:Key=\"B\" TargetType=\"Button\"><Setter Property=\"SemanticProperties.Description\" Value=\"Go\"/></Style><Style x:Key=\"C\" TargetType=\"Button\" BasedOn=\"{StaticResource B}\"/></VerticalStackLayout.Resources><Button Style=\"{StaticResource C}\"/>")));
    }

    [Fact]
    public void A_page_style_only_reaches_that_page_and_an_app_style_reaches_its_project()
    {
        const string page = "<ContentPage " + Ns + ">{0}<VerticalStackLayout><Button ImageSource=\"a.png\"/></VerticalStackLayout></ContentPage>";
        const string sets = "<Style TargetType=\"Button\"><Setter Property=\"Text\" Value=\"Go\"/></Style>";
        // 別的頁面的隱含樣式管不到這一頁（dotnet/maui 的 Maui34039.xaml 那一種）
        var r = new Folder()
            .Add("A/A.xaml", string.Format(page, "<ContentPage.Resources>" + sets + "</ContentPage.Resources>"))
            .Add("A/B.xaml", string.Format(page, "")).Audit();
        Assert.Equal(["A/A.xaml:Blocked", "A/B.xaml:Finding"],
            r.Judgements.Where(j => j.Check == Checks.ControlNames).Select(j => $"{j.File}:{j.Verdict}").Order(StringComparer.Ordinal));
        // App.xaml 的管整個專案，但管不到隔壁專案
        var app = "<Application " + Ns + "><Application.Resources>" + sets + "</Application.Resources></Application>";
        var p = new Folder()
            .Add("A/A.csproj", "<Project/>").Add("A/App.xaml", app).Add("A/Views/V.xaml", string.Format(page, ""))
            .Add("B/B.csproj", "<Project/>").Add("B/V.xaml", string.Format(page, "")).Audit();
        Assert.Equal(["A/Views/V.xaml:Blocked", "B/V.xaml:Finding"],
            p.Judgements.Where(j => j.Check == Checks.ControlNames).Select(j => $"{j.File}:{j.Verdict}").Order(StringComparer.Ordinal));
        // 寫在 <Button.Style> 裡的只屬於那一顆（dotnet/maui 的 Maui34039.xaml）
        var own = Maui("<Button><Button.Style><Style TargetType=\"Button\"><Setter Property=\"ImageSource\" Value=\"a.png\"/></Style></Button.Style></Button><Button ImageSource=\"b.png\"/>");
        Assert.Equal("control-names:Blocked,control-names:Finding", Verdicts(own));
        // 觸發器裡改字也算
        Assert.Equal("control-names:Blocked", Verdicts(Maui("<VerticalStackLayout.Resources><Style TargetType=\"Button\"><Style.Triggers><Trigger TargetType=\"Button\" Property=\"IsEnabled\" Value=\"False\"><Setter Property=\"Text\" Value=\"Off\"/></Trigger></Style.Triggers></Style></VerticalStackLayout.Resources><Button/>")));
    }

    /// <summary>
    /// 同一個鍵有好幾份樣式、一路 BasedOn 下去：只限深度的話是 10^9 次（5 份的時候只有 5^9，舊的寫法 2 秒跑完、這條抓不到 —— 變異驗過）。
    /// ⚠ 時鐘在這裡是觀測手段：修好之後是幾毫秒，壞掉是好幾分鐘，餘裕千倍以上（不是牆鐘預算，見「不看時鐘怎麼守複雜度」）。
    /// </summary>
    [Fact]
    public void Many_styles_with_the_same_key_do_not_multiply()
    {
        var f = new Folder();
        for (var copy = 0; copy < 10; copy++)
        {
            var styles = string.Concat(Enumerable.Range(0, 10).Select(i =>
                $"<Style x:Key=\"S{i}\" TargetType=\"Button\"" + (i < 9 ? $" BasedOn=\"{{StaticResource S{i + 1}}}\"" : "") + "><Setter Property=\"Padding\" Value=\"1\"/></Style>"));
            f.Add($"R{copy}.xaml", "<ResourceDictionary " + Ns + ">" + styles + "</ResourceDictionary>");
        }
        f.Add("P.xaml", "<ContentPage " + Ns + "><VerticalStackLayout><Button Style=\"{StaticResource S0}\"/></VerticalStackLayout></ContentPage>");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var r = f.Audit();
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), clock.Elapsed.ToString());
        Assert.Equal(["Finding"], r.Judgements.Where(j => j.Check == Checks.ControlNames).Select(j => j.Verdict.ToString()));
    }

    [Fact]
    public void A_maui_page_is_named_in_the_trust_message()
    {
        var r = Maui("<Button Text=\"Save\"/>");
        var why = XamlA11y.Core.Report.Trust.Why(r, 0, XamlA11y.Core.Report.Lang.En);
        Assert.NotNull(why);
        Assert.Contains(".NET MAUI", why, StringComparison.Ordinal);
        Assert.Contains("Windows", why, StringComparison.Ordinal);
        // 十一組都跑了：不准再說「其餘 0 組沒跑」，要講為什麼還不算進去（只量了 Windows）
        Assert.Contains($"all {MauiRules.Ran.Length} rule groups ran on them", why, StringComparison.Ordinal);
        Assert.Contains("do not count toward the share", why, StringComparison.Ordinal);
        // 這一頁上面沒有專案檔：照實講是哪一件事讓它不算
        Assert.Contains("does not target Windows", why, StringComparison.Ordinal);
        Assert.DoesNotContain("did not run at all", why, StringComparison.Ordinal);
        Assert.Equal(["A/P.xaml"], r.MauiNamed);
        Assert.Empty(r.MauiMeasured);
    }

    private const string MauiTemplateProject = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFrameworks>net10.0-android;net10.0-ios</TargetFrameworks>"
        + "<TargetFrameworks Condition=\"$([MSBuild]::IsOSPlatform('windows'))\">$(TargetFrameworks);net10.0-windows10.0.19041.0</TargetFrameworks><UseMaui>true</UseMaui></PropertyGroup></Project>";
    private const string MauiPhoneProject = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFrameworks>net10.0-android;net10.0-ios</TargetFrameworks><UseMaui>true</UseMaui></PropertyGroup></Project>";

    /// <summary>
    /// 連結的專案檔不算：只出手機的專案旁邊放一個連到 repo 外面、寫了 <c>-windows</c> 的 <c>Win.csproj</c>，
    /// 不能讓那六頁算進分母（假綠燈，跟上面那一條同一個形狀）。⚠ 0.6.0 跟著連結讀，回 exit 0。
    /// 這台機器建不了符號連結（Windows 沒開開發人員模式）時明講略過，不算通過（CI 的兩種 runner 都建得了）。
    /// </summary>
    [SymlinkFact]
    public void A_linked_project_file_does_not_make_a_maui_project_target_windows()
    {
        using var outside = new Folder().Add("Win.csproj", MauiTemplateProject);
        using var phone = MauiProject(MauiPhoneProject);
        File.CreateSymbolicLink(phone.At("App/Win.csproj"), outside.At("Win.csproj"));
        var r = phone.Audit();
        Assert.Empty(r.MauiMeasured);
        Assert.Equal(3, phone.Run("audit", phone.Root).Exit);
        // 同一份檔案真的放在那裡（不是連結）就算 —— 擋的是連結，不是那份內容
        using var real = MauiProject(MauiPhoneProject);
        real.Add("App/Win.csproj", MauiTemplateProject);
        Assert.Equal(0, real.Run("audit", real.Root).Exit);
    }

    private static Folder MauiProject(string? project, string body = "<Button Text=\"Save\"/>", string dir = "App/")
    {
        var f = new Folder();
        if (project is not null) f.Add(dir + "App.csproj", project);
        for (var i = 0; i < 6; i++) f.Add($"{dir}P{i}.xaml", $"<ContentPage {Ns}><VerticalStackLayout>{body}</VerticalStackLayout></ContentPage>");
        return f;
    }

    /// <summary>
    /// 分母（2026-12-23，使用者照建議定的）：十一組只量了 Windows，所以**往上最近的專案檔把 Windows 當目標**的 MAUI 檔才算進分析得到的那一份。
    /// 範本那種寫法（Windows 目標掛在 <c>IsOSPlatform('windows')</c> 條件上）算；只出手機的、找不到專案檔的、最近那一份沒寫的都不算，照舊 exit 3。
    /// ⚠ 線的另一側才是重點：只出 Android／iOS 的專案拿 Windows 的量測發 exit 0，是假綠燈（Avalonia 套 Semi 那一條同一個形狀）。
    /// </summary>
    [Fact]
    public void Maui_files_count_as_analysed_only_when_their_project_targets_windows()
    {
        using var windows = MauiProject(MauiTemplateProject);
        var w = windows.Run("audit", windows.Root);
        Assert.Equal(0, w.Exit);
        Assert.DoesNotContain("not trustworthy", w.Out + w.Err, StringComparison.Ordinal);
        // 算進去之後就照判：沒有名稱的照樣 exit 1
        using var bad = MauiProject(MauiTemplateProject, "<Button ImageSource=\"a.png\"/>");
        var b = bad.Run("audit", bad.Root);
        Assert.Equal(1, b.Exit);
        Assert.Contains("missing-name", b.Out + b.Err, StringComparison.Ordinal);

        foreach (var (why, folder) in new (string, Folder)[]
        {
            ("phone only", MauiProject(MauiPhoneProject)),
            ("no project file", MauiProject(null)),
        })
            using (folder)
            {
                var r = folder.Run("audit", folder.Root, "--min-coverage", "0");
                Assert.True(r.Exit == 3, why);
                Assert.Contains("the project of 6 of them does not target Windows", r.Out + r.Err, StringComparison.Ordinal);
            }
    }

    /// <summary>看的是**往上最近的**專案檔（跟 .resw 同一條）：外層的專案出 Windows，不代表裡面那個只出手機的也出。</summary>
    [Fact]
    public void The_nearest_project_file_decides()
    {
        using var f = MauiProject(MauiPhoneProject, dir: "Mobile/App/");
        f.Add("Mobile/Host.csproj", MauiTemplateProject);
        Assert.Equal(3, f.Run("audit", f.Root, "--min-coverage", "0").Exit);
        var r = f.Audit();
        Assert.Equal(6, r.MauiNamed.Count);
        Assert.Empty(r.MauiMeasured);
        // 只差那一份專案檔：換成出 Windows 的，六個都算
        f.Add("Mobile/App/App.csproj", MauiTemplateProject);
        Assert.Equal(6, f.Audit().MauiMeasured.Count);
    }

    /// <summary>混用：沒以 Windows 為目標的那些 MAUI 檔要在句子裡講出來，而且是講「專案沒以 Windows 為目標」，不是「只查了部分組」。</summary>
    [Fact]
    public void A_mostly_maui_project_says_which_maui_files_were_not_counted()
    {
        using var f = MauiProject(MauiPhoneProject);
        for (var i = 0; i < 13; i++) f.Add($"App/More{i}.xaml", $"<ContentPage {Ns}><Button Text=\"Save\"/></ContentPage>");
        // clr-namespace: 是 WPF 的記號：沒有記號的檔會被鄰居投票判成 MAUI
        f.Add("W/Main.xaml", "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:l=\"clr-namespace:A\"><Button Content=\"OK\"/></Window>");
        var r = f.Run("audit", f.Root);
        Assert.Equal(3, r.Exit);
        Assert.Contains("(19 .NET MAUI file(s) were checked for every group, but no project file above them targets Windows", r.Out + r.Err, StringComparison.Ordinal);
        Assert.DoesNotContain("checked for some groups only", r.Out + r.Err, StringComparison.Ordinal);

        // 算進去的那一份要講出來：再加一頁出 Windows 的 MAUI，句子講的是「WPF 或以 Windows 為目標的 .NET MAUI」
        using var g = MauiProject(MauiPhoneProject);
        for (var i = 0; i < 13; i++) g.Add($"App/More{i}.xaml", $"<ContentPage {Ns}><Button Text=\"Save\"/></ContentPage>");
        g.Add("W/Main.xaml", "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:l=\"clr-namespace:A\"><Button Content=\"OK\"/></Window>");
        g.Add("Desk/Desk.csproj", MauiTemplateProject).Add("Desk/Main.xaml", $"<ContentPage {Ns}><Button Text=\"OK\"/></ContentPage>");
        var s = g.Run("audit", g.Root);
        Assert.Equal(3, s.Exit);
        Assert.Contains("only 9.5% of the 21 XAML file(s) is WPF or .NET MAUI targeting Windows (19 .NET MAUI file(s)", s.Out + s.Err, StringComparison.Ordinal);
    }

    /// <summary>
    /// 工具列與選單只認 Text：別的元素「沒有名稱」後面那句是「去用 Description」，對它們是錯的指路（P_TbIconName、P_TbIconDesc 量過沒用）。
    /// </summary>
    [Fact]
    public void A_toolbar_item_is_never_told_to_use_a_description()
    {
        foreach (var attr in new[] { "AutomationProperties.Name=\"Save\"", "ToolTipProperties.Text=\"Save\"", "SemanticProperties.Description=\"Save\"" })
        {
            var f = Assert.Single(Maui($"<ToolbarItem IconImageSource=\"a.png\" {attr}/>").Findings);
            Assert.Contains("only Text names it", f.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("use SemanticProperties.Description", f.Message, StringComparison.Ordinal);
        }
        Assert.Contains("an icon is not a name; set Text", Assert.Single(Maui("<MenuFlyoutItem IconImageSource=\"a.png\"/>").Findings).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Nvda_wording_is_not_guessed_on_maui()
    {
        var f = Assert.Single(Maui("<Button ImageSource=\"a.png\"/>").Findings);
        Assert.Null(XamlA11y.Core.Report.Nvda.Says(f, XamlA11y.Core.Report.Lang.En));
    }

    // ── 中文 ──

    [Fact]
    public void Every_reason_this_rule_gives_has_a_chinese_translation()
    {
        // 名稱那支加鍵盤那支（target-size 的理由也寫在 MauiNameRule 裡，有 internal 的）
        var src = File.ReadAllText(Root("src", "XamlA11y.Core", "Rules", "MauiNameRule.cs")) + File.ReadAllText(Root("src", "XamlA11y.Core", "Rules", "MauiKeyboardRule.cs"));
        var reasons = Regex.Matches(src, @"(?:private|internal) const string \w*Hint\s*=\s*""(?<r>(?:[^""\\]|\\.){20,})""")
            .Select(m => Regex.Unescape(m.Groups["r"].Value))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Assert.True(reasons.Count >= 20, $"只從原始碼抽到 {reasons.Count} 句理由，抽取式壞了");
        foreach (var r in reasons)
            Assert.True(XamlA11y.Core.Report.Zh.TryReason(r, out _), $"「{r}」沒有中文對應");
    }

    [Fact]
    public void Every_finding_on_the_probes_reads_in_chinese()
    {
        var r = AuditProbes();
        Assert.NotEmpty(r.Findings);
        foreach (var f in r.Findings)
            Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out _), $"「{f.Message}」沒進 Zh，中文模式會印英文");
    }
}

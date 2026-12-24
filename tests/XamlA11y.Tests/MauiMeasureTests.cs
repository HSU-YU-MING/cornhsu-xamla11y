using System.Globalization;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Rules;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// .NET MAUI 的其餘七組（只量了 Windows）。真值是 <c>prototype/MauiOracle</c> 的 <c>Measure.xaml</c>，
/// 凍在 <c>facts/maui-measure.txt</c>（<c>measure.ps1</c> 比對、<c>-Update</c> 重貼）：
/// <c>size|</c> 平台排出來的大小、<c>pos|</c> 兩顆鈕的位置、<c>tab|</c> 真的按 Tab 停在哪、<c>act|</c> 按 Enter／空白鍵有沒有反應、
/// <c>focus|</c> 焦點移進來前後的像素、<c>name|</c>／<c>drawn|</c> 名稱與畫出來的字。
/// 表與規則都拿這一份對，兩個方向都釘：表多寫一種、少寫一種都會紅。
/// </summary>
public class MauiMeasureTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"";

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static string MeasurePath => Root("prototype", "MauiOracle", "Measure.xaml");

    private static List<string[]> Rows(string kind) =>
        [.. File.ReadAllLines(Root("prototype", "MauiOracle", "facts", "maui-measure.txt"))
            .Where(l => l.Length > 0 && !l.StartsWith('#')).Select(l => l.Split('|')).Where(p => p[0] == kind)];

    private static Dictionary<string, XElement> Probes() =>
        XDocument.Load(MeasurePath).Descendants().Where(e => e.Attribute("AutomationId") is not null)
            .ToDictionary(e => (string)e.Attribute("AutomationId")!, StringComparer.Ordinal);

    private static AuditResult Maui(string body) =>
        new Folder().Add("A/P.xaml", $"<ContentPage {Ns}><VerticalStackLayout>{body}</VerticalStackLayout></ContentPage>").Audit();

    /// <summary>Measure.xaml 原樣交給規則；<c>local:Card</c> 是 ContentView 的子類別（跟 Probes.xaml.cs 那個一樣）。</summary>
    private static AuditResult AuditMeasure() =>
        new Folder().Add("Measure.xaml", File.ReadAllText(MeasurePath))
            .Add("Card.cs", "namespace MauiOracle; public class Card : ContentView { }").Audit();

    private static (double W, double H) Size(string s)
    {
        var p = s.Split('x');
        return (double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture));
    }

    // ── target-size ──

    /// <summary>明寫 20 之後排出來多大（Sz_）就是 max(20, 下限)；寫了 Minimum*Request 就沒有下限（SzMin_）；排版上格子卡不住（SzGrid_，ActualWidth）—— ⚠ 但點得到的範圍在小格子裡停在明寫的 20，見 maui-grid-hits.txt 與下面那條格子的測試。</summary>
    [Fact]
    public void Every_size_floor_matches_the_measurement()
    {
        var rows = Rows("size").ToDictionary(p => p[1], p => Size(p[2]), StringComparer.Ordinal);
        var types = rows.Keys.Where(k => k.StartsWith("Sz_", StringComparison.Ordinal)).Select(k => k[3..]).ToList();
        Assert.True(types.Count >= 13, $"只讀到 {types.Count} 種");
        foreach (var t in types)
        {
            var floor = MauiNames.ThemeMinimum(t);
            var expected = (Math.Max(20, floor?.Width ?? 0), Math.Max(20, floor?.Height ?? 0));
            Assert.True(expected == rows["Sz_" + t], $"{t}: 表說 {expected}，量到 {rows["Sz_" + t]}");
            Assert.True(rows["SzMin_" + t] == (32, 26), $"{t}: 寫了 Minimum*Request 量到 {rows["SzMin_" + t]}");
            Assert.True(rows["SzGrid_" + t] == rows["Sz_" + t], $"{t}: 格子裡 {rows["SzGrid_" + t]}，外面 {rows["Sz_" + t]}");
        }
    }

    /// <summary>候選的型別每一種都有探針；量了而不是候選的只有 Slider（跟其他三個框架一樣只當鄰居）。</summary>
    [Fact]
    public void Every_size_target_was_measured()
    {
        var measured = Rows("size").Select(p => p[1]).Where(k => k.StartsWith("Sz_", StringComparison.Ordinal)).Select(k => k[3..]).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(MauiNames.SizeTargets.Except(measured));
        Assert.Equal(["Slider"], measured.Except(MauiNames.SizeTargets));
    }

    /// <summary>
    /// 每一種候選擺在橫排與直排裡、旁邊貼一顆大的：沿著面板那一軸**量到的**大小小於 24 才報，其餘不報。
    /// ⚠ 拿的是凍結表的數字，不是規則自己的表 —— 表抄錯（例如 Entry 抄成沒有下限）這一條會紅。
    /// </summary>
    [Fact]
    public void The_rule_reports_exactly_the_probes_that_lay_out_too_small()
    {
        var compared = 0;
        foreach (var p in Rows("size").Where(p => p[1].StartsWith("Sz_", StringComparison.Ordinal)))
        {
            var t = p[1][3..];
            if (!MauiNames.SizeTargets.Contains(t)) continue;
            var (w, h) = Size(p[2]);
            foreach (var (panel, axis) in new[] { ("HorizontalStackLayout", w), ("VerticalStackLayout", h) })
            {
                var r = Maui($"<{panel}><{t} WidthRequest=\"20\" HeightRequest=\"20\"/><Button Text=\"大\" WidthRequest=\"40\" HeightRequest=\"40\"/></{panel}>");
                var j = Assert.Single(r.Judgements, j => j.Check == Checks.TargetSize && j.Element.Name.LocalName == t && (string?)j.Element.Attribute("Text") != "大");
                Assert.True(axis < 24 == (j.Verdict == Verdict.Finding), $"{t} 在 {panel}：量到 {axis}，規則 {j.Verdict} {j.Reason}");
                compared++;
            }
        }
        Assert.True(compared >= 24, $"只比到 {compared} 次");
    }

    /// <summary>⚠ 錯的方向是假綠燈：寫了 MinimumWidthRequest="16" 的 CheckBox 排出來就是 20，不是 120。</summary>
    [Fact]
    public void A_minimum_request_turns_the_floor_off()
    {
        var r = Maui("<HorizontalStackLayout><CheckBox WidthRequest=\"20\" HeightRequest=\"20\" MinimumWidthRequest=\"16\"/><Button Text=\"大\" WidthRequest=\"40\" HeightRequest=\"40\"/></HorizontalStackLayout>");
        Assert.Equal(Verdict.Finding, Assert.Single(r.Judgements, j => j.Check == Checks.TargetSize && j.Element.Name.LocalName == "CheckBox").Verdict);
    }

    /// <summary>
    /// 小格子裡主題的下限撐不開（`prototype/MauiOracle/facts/maui-grid-hits.txt`：`SzGrid_Entry` 排成 64×32、只點得到 20×20），
    /// 200 寬的格子裡撐得開（`Hb_Entry` 64×32 全點得到）。⚠ ActualWidth 兩格都是 64 —— 只看它的話小格子那一格會被算成 64 然後通過（假綠燈）。
    /// Grid 裡排不出鄰居位置，所以太小的那一格是 NotJudged。屬性寫法與元素寫法都認。
    /// </summary>
    [Theory]
    [InlineData("<Grid ColumnDefinitions=\"10\">{0}</Grid>", "NotJudged")]
    [InlineData("<Grid><Grid.ColumnDefinitions><ColumnDefinition Width=\"10\"/></Grid.ColumnDefinitions>{0}</Grid>", "NotJudged")]
    [InlineData("<Grid ColumnDefinitions=\"200\">{0}</Grid>", "Pass")]
    public void A_narrow_grid_cell_keeps_the_theme_minimum_from_opening(string grid, string verdict)
    {
        foreach (var control in new[] { "CheckBox", "Entry" })
        {
            var r = Maui(string.Format(CultureInfo.InvariantCulture, grid, $"<{control} WidthRequest=\"20\" HeightRequest=\"40\"/>"));
            Assert.Equal(verdict, Assert.Single(r.Judgements, j => j.Check == Checks.TargetSize && j.Element.Name.LocalName == control).Verdict.ToString());
        }
    }

    /// <summary>-1 是 MAUI 的「沒設」；樣式可能設大小的讀不準；綁定讀不準。</summary>
    [Theory]
    [InlineData("<Button Text=\"a\" WidthRequest=\"-1\" HeightRequest=\"-1\"/>", null)]
    [InlineData("<Button Text=\"a\" WidthRequest=\"{Binding W}\" HeightRequest=\"20\"/>", "NotJudged")]
    [InlineData("<Button Text=\"a\" WidthRequest=\"20\" HeightRequest=\"20\" Scale=\"2\"/>", "NotJudged")]
    [InlineData("<Button Text=\"a\" WidthRequest=\"20\" HeightRequest=\"20\" ControlTemplate=\"{StaticResource T}\"/>", "Blocked")]
    public void Sizes_it_cannot_read(string button, string? verdict)
    {
        var r = Maui($"<HorizontalStackLayout>{button}<Button Text=\"大\" WidthRequest=\"40\" HeightRequest=\"40\"/></HorizontalStackLayout>");
        var j = r.Judgements.Where(j => j.Check == Checks.TargetSize && j.Line == 1 && (string?)j.Element.Attribute("Text") == "a").Select(j => j.Verdict.ToString()).SingleOrDefault();
        Assert.Equal(verdict, j);
    }

    /// <summary>
    /// 樣式可能設 Minimum*Request 的時候不套下限（跟 Avalonia 那一支同一條）：套了的話 20 寬的 CheckBox 會被算成 120 然後放過，
    /// 而樣式設的可能是 16（排出來 20）。讀不準的 Min* 讓那個方向的大小變成不知道，所以是判不了，不是通過。
    /// </summary>
    [Fact]
    public void A_style_that_may_set_the_minimum_makes_the_size_unknown()
    {
        string Page(string setter) => $"<ContentPage {Ns}><ContentPage.Resources><Style TargetType=\"CheckBox\">{setter}</Style></ContentPage.Resources>"
            + "<HorizontalStackLayout><CheckBox WidthRequest=\"20\" HeightRequest=\"20\"/><Button Text=\"大\" WidthRequest=\"40\" HeightRequest=\"40\"/></HorizontalStackLayout></ContentPage>";
        Verdict Of(string setter) => Assert.Single(new Folder().Add("A/P.xaml", Page(setter)).Audit().Judgements, j => j.Check == Checks.TargetSize && j.Element.Name.LocalName == "CheckBox").Verdict;
        Assert.Equal(Verdict.NotJudged, Of("<Setter Property=\"MinimumWidthRequest\" Value=\"16\"/>"));
        Assert.Equal(Verdict.Pass, Of("<Setter Property=\"TextColor\" Value=\"Red\"/>"));
    }

    /// <summary>兩顆鈕之間的距離照量到的算：StackLayout 家族的 Spacing 預設 0、寫了就加、Margin 也加；FlexLayout 說不知道。</summary>
    [Fact]
    public void Gaps_match_the_measured_positions()
    {
        var pos = Rows("pos").ToDictionary(p => p[1], p => (At: p[2].Split(',').Select(double.Parse).ToArray(), Size: Size(p[3])), StringComparer.Ordinal);
        var probes = Probes();
        var compared = 0;
        foreach (var a in pos.Keys.Where(k => k.EndsWith('A')))
        {
            var b = a[..^1] + "B";
            var parent = probes[a].Parent!;
            var horizontal = pos[a].At[1] == pos[b].At[1];
            var gap = horizontal ? pos[b].At[0] - pos[a].At[0] - pos[a].Size.W : pos[b].At[1] - pos[a].At[1] - pos[a].Size.H;
            var r = Maui(parent.ToString(SaveOptions.DisableFormatting).Replace(" xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\"", "", StringComparison.Ordinal));
            var j = r.Judgements.First(j => j.Check == Checks.TargetSize && (string?)j.Element.Attribute("AutomationId") == a);
            if (parent.Name.LocalName == "FlexLayout") { Assert.Equal(Verdict.NotJudged, j.Verdict); continue; }
            // 20 寬的兩顆：24 的圓碰到鄰居的圓 ⇔ 10 + gap + 10 < 24
            if (gap >= 4) { Assert.NotEqual(Verdict.Finding, j.Verdict); compared++; continue; }
            Assert.Equal(Verdict.Finding, j.Verdict);
            var f = r.Findings.First(f => f.Line == j.Line && f.Message.Contains("DIP away", StringComparison.Ordinal));
            Assert.Contains($"and {gap.ToString(CultureInfo.InvariantCulture)} DIP away", f.Message, StringComparison.Ordinal);
            compared++;
        }
        Assert.Equal(5, compared);

        // 量到 Spacing 與兩邊的 Margin 是相加的（Gap_HmB：5 + 3 + 2 = 10）。上面那一對夠遠、不報，所以相加這件事另外釘：
        // 1 + 1 + 1 = 3 要報「3 DIP away」，2 + 1 + 1 = 4 就不報。少加任何一項，兩條至少錯一條。
        string Row(int spacing) => $"<HorizontalStackLayout Spacing=\"{spacing}\"><Button Text=\"甲\" WidthRequest=\"20\" HeightRequest=\"20\" Margin=\"0,0,1,0\"/><Button Text=\"乙\" WidthRequest=\"20\" HeightRequest=\"20\" Margin=\"1,0,0,0\"/></HorizontalStackLayout>";
        Assert.Contains(Maui(Row(1)).Findings, f => f.Message.Contains("and 3 DIP away", StringComparison.Ordinal));
        Assert.DoesNotContain(Maui(Row(2)).Findings, f => f.Kind == Kinds.SmallTarget);
    }

    // ── 鍵盤 ──

    /// <summary>真的按 Tab 停到的型別 = <see cref="MauiNames.TabStops"/>（兩個方向）。</summary>
    [Fact]
    public void The_tab_stop_table_is_the_walk()
    {
        var probes = Probes();
        var walked = Rows("tab").Select(p => p[2].Split(':')[0]).Where(probes.ContainsKey)
            .Where(id => id is not ("Kb_Start" or "Kb_End") && !id.StartsWith("Kb_Act", StringComparison.Ordinal))
            .Select(id => probes[id].Name.LocalName).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(MauiNames.TabStops.Order(StringComparer.Ordinal), walked.Order(StringComparer.Ordinal));
        // 每一種都真的擺了一支 Kb_ 探針（停不到的就不會在上面那一串，所以另外確認有探針）
        foreach (var t in MauiNames.TabStops) Assert.True(probes.ContainsKey("Kb_" + t), t);
    }

    /// <summary>掛了點擊辨識器、真的停不到的型別 = <see cref="MauiNames.NotTabStops"/>（兩個方向）。</summary>
    [Fact]
    public void The_not_a_tab_stop_table_is_what_was_tapped()
    {
        var probes = Probes();
        var walked = Rows("tab").Select(p => p[2].Split(':')[0]).ToHashSet(StringComparer.Ordinal);
        var tapped = Rows("act").Select(p => p[1]).Where(id => !id.StartsWith("Kb_Act", StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        Assert.True(tapped.Count >= 20, $"只讀到 {tapped.Count} 支");
        Assert.Empty(tapped.Intersect(walked));
        var types = tapped.Select(id => Target(probes[id])).Select(e => e.Name.LocalName == "Card" ? "ContentView" : e.Name.LocalName).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(MauiNames.NotTabStops.Order(StringComparer.Ordinal), types.Order(StringComparer.Ordinal));
    }

    /// <summary>掛辨識器的那一個（Kb_TapSpan 的辨識器在裡面的 Span 上）。</summary>
    private static XElement Target(XElement probe) =>
        probe.DescendantsAndSelf().First(e => e.Elements().Any(c => c.Name.LocalName.EndsWith(".GestureRecognizers", StringComparison.Ordinal)));

    /// <summary>Measure.xaml 原樣交給規則：每一支量到停不到的點擊探針都要報 mouse-only，量到按得下去的兩顆不報。</summary>
    [Fact]
    public void Every_tapped_probe_is_reported()
    {
        var r = AuditMeasure();
        var probes = Probes();
        foreach (var id in Rows("act").Select(p => p[1]).Distinct(StringComparer.Ordinal).Where(id => !id.StartsWith("Kb_Act", StringComparison.Ordinal)))
        {
            var target = Target(probes.TryGetValue(id, out var p) ? p : throw new InvalidOperationException(id));
            var line = ((System.Xml.IXmlLineInfo)XDocument.Load(MeasurePath, LoadOptions.SetLineInfo).Descendants()
                .First(e => (string?)e.Attribute("AutomationId") == id).DescendantsAndSelf().First(e => e.Elements().Any(c => c.Name.LocalName.EndsWith(".GestureRecognizers", StringComparison.Ordinal)))).LineNumber;
            var verdicts = r.Judgements.Where(j => j.Check == Checks.Mouse && j.Line == line && j.Element.Name.LocalName == target.Name.LocalName).Select(j => j.Verdict).ToList();
            Assert.True(verdicts.SequenceEqual([Verdict.Finding]), $"{id}: {string.Join(",", verdicts)}");
        }
        Assert.DoesNotContain(r.Judgements, j => j.Check == Checks.Mouse && ((string?)j.Element.Attribute("AutomationId"))?.StartsWith("Kb_Act", StringComparison.Ordinal) == true);
    }

    [Theory]
    [InlineData("<Grid><Button Text=\"a\"/><Grid.GestureRecognizers><TapGestureRecognizer Tapped=\"T\"/></Grid.GestureRecognizers></Grid>", "NotJudged")]
    [InlineData("<Label Text=\"a\"><Label.GestureRecognizers><TapGestureRecognizer Tapped=\"Go\"/></Label.GestureRecognizers></Label><Button Text=\"Go\" Clicked=\"Go\"/>", "NotJudged")]
    [InlineData("<Label Text=\"a\"><Label.GestureRecognizers><TapGestureRecognizer Command=\"{Binding Go}\"/></Label.GestureRecognizers></Label><Button Text=\"Go\" Command=\"{Binding Go}\"/>", "NotJudged")]
    [InlineData("<CollectionView><CollectionView.ItemTemplate><DataTemplate><Label Text=\"a\"><Label.GestureRecognizers><TapGestureRecognizer Tapped=\"T\"/></Label.GestureRecognizers></Label></DataTemplate></CollectionView.ItemTemplate></CollectionView>", "NotJudged")]
    [InlineData("<Image><Image.GestureRecognizers><TapGestureRecognizer Tapped=\"T\"/><PanGestureRecognizer PanUpdated=\"P\"/></Image.GestureRecognizers></Image>", "NotJudged")]
    [InlineData("<Label Text=\"a\" IsEnabled=\"False\"><Label.GestureRecognizers><TapGestureRecognizer Tapped=\"T\"/></Label.GestureRecognizers></Label>", null)]
    [InlineData("<ImageButton Source=\"a.png\"><ImageButton.GestureRecognizers><PointerGestureRecognizer PointerPressed=\"P\"/></ImageButton.GestureRecognizers></ImageButton>", null)]
    [InlineData("<Label Text=\"a\"><Label.GestureRecognizers><SwipeGestureRecognizer Swiped=\"S\"/></Label.GestureRecognizers></Label>", null)]
    [InlineData("<Label Text=\"a\"><Label.GestureRecognizers><TapGestureRecognizer Tapped=\"T\"/></Label.GestureRecognizers></Label>", "Finding")]
    [InlineData("<Border><Label Text=\"a\"/><Border.GestureRecognizers><PointerGestureRecognizer PointerPressed=\"P\"/></Border.GestureRecognizers></Border>", "Finding")]
    public void Mouse_only_gates(string body, string? verdict) =>
        Assert.Equal(verdict, Maui(body).Judgements.Where(j => j.Check == Checks.Mouse).Select(j => j.Verdict.ToString()).SingleOrDefault());

    [Fact]
    public void An_unknown_control_is_blocked_and_named()
    {
        var j = Assert.Single(new Folder().Add("A/P.xaml", $"<ContentPage {Ns} xmlns:l=\"clr-namespace:X;assembly=Lib\"><l:Thing><l:Thing.GestureRecognizers><TapGestureRecognizer Tapped=\"T\"/></l:Thing.GestureRecognizers></l:Thing></ContentPage>").Audit().Judgements, j => j.Check == Checks.Mouse);
        Assert.Equal(Verdict.Blocked, j.Verdict);
        Assert.Equal("Thing", j.Control);
    }

    [Fact]
    public void The_code_behind_may_handle_keys()
    {
        var r = new Folder().Add("A/P.xaml", $"<ContentPage {Ns} x:Class=\"A.P\"><Label x:Name=\"Tile\" Text=\"a\"><Label.GestureRecognizers><TapGestureRecognizer Tapped=\"T\"/></Label.GestureRecognizers></Label></ContentPage>")
            .Add("A/P.xaml.cs", "namespace A; partial class P { void Hook() { Tile.HandlerChanged += (s, e) => { }; } }").Audit();
        Assert.Equal(Verdict.Blocked, Assert.Single(r.Judgements, j => j.Check == Checks.Mouse).Verdict);
    }

    /// <summary>MAUI 10 沒有 IsTabStop：舊版寫的那個沒量過，擋著；沒寫的不是候選（坑 26）。</summary>
    [Fact]
    public void Tab_order_only_has_old_is_tab_stop()
    {
        Assert.Equal(["Blocked"], Maui("<Button Text=\"a\" IsTabStop=\"False\"/>").Judgements.Where(j => j.Check == Checks.TabOrder).Select(j => j.Verdict.ToString()));
        Assert.DoesNotContain(Maui("<Button Text=\"a\"/><Entry Placeholder=\"b\"/>").Judgements, j => j.Check is Checks.TabOrder or Checks.SilentStops or Checks.Focus);
    }

    // ── 焦點 ──

    /// <summary>
    /// 除了 Stepper 外框那一格（量到不變，框架自己畫的，專案關不掉也開不了），每一種都看得見焦點；MAUI 沒有關掉的開關，所以規則沒有候選。
    /// Stepper 那一列也釘住：它哪天變成看得見，README、Usage、CHANGELOG 那句「只有 Stepper 的外框不變」就要改。
    /// </summary>
    [Fact]
    public void Focus_is_visible_except_the_stepper_frame_and_none_is_a_candidate()
    {
        var rows = Rows("focus");
        Assert.True(rows.Count >= 15, $"只讀到 {rows.Count} 支");
        Assert.All(rows.Where(p => p[1] != "Fc_Stepper"), p => Assert.Equal("visible", p[2]));
        Assert.Equal("none", Assert.Single(rows, p => p[1] == "Fc_Stepper")[2]);
        Assert.DoesNotContain(AuditMeasure().Judgements, j => j.Check == Checks.Focus);
    }

    // ── 名稱含畫面的字 ──

    /// <summary>規則讀的兩段字 = 量到的兩段字（名稱、畫出來的）。比法跟其他框架共用，這裡釘的是「從哪裡讀」。</summary>
    [Fact]
    public void Visible_text_reads_the_same_two_strings_as_the_oracle()
    {
        var names = Rows("name").ToDictionary(p => p[1], p => p[3], StringComparer.Ordinal);
        var drawn = Rows("drawn").ToDictionary(p => p[1], p => p[2], StringComparer.Ordinal);
        var compared = 0;
        foreach (var (id, e) in Probes().Where(x => x.Key.StartsWith("Vt_", StringComparison.Ordinal) && x.Value.Name.LocalName is "Button" or "RadioButton"))
        {
            Assert.True(string.Equals(MauiNameRule.DrawnText(e), drawn[id], StringComparison.OrdinalIgnoreCase), $"{id}: 規則讀到畫的是「{MauiNameRule.DrawnText(e)}」，量到「{drawn[id]}」");
            Assert.True(string.Equals(MauiNameRule.SpokenName(e), names[id], StringComparison.OrdinalIgnoreCase), $"{id}: 規則讀到名稱是「{MauiNameRule.SpokenName(e)}」，量到「{names[id]}」");
            compared++;
        }
        Assert.True(compared >= 10, $"只比到 {compared} 支");
    }

    [Fact]
    public void Visible_text_on_the_measured_page()
    {
        var r = AuditMeasure();
        string? Of(string id) => r.Judgements.Where(j => j.Check == Checks.VisibleText && (string?)j.Element.Attribute("AutomationId") == id).Select(j => j.Verdict.ToString()).SingleOrDefault();
        Assert.Equal("Finding", Of("Vt_ButtonDesc"));
        Assert.Null(Of("Vt_ButtonText"));   // 沒有明寫的名稱：沒有兩段字可比
        Assert.Null(Of("Vt_EntryDesc"));    // 輸入框畫的是打進去的字，不是標籤
    }

    [Theory]
    [InlineData("<Button Text=\"Save\" SemanticProperties.Description=\"Save file\"/>", "Pass")]
    [InlineData("<Button Text=\"Save\" SemanticProperties.Description=\"Close\"/>", "Finding")]
    [InlineData("<Button Text=\"save\" TextTransform=\"Uppercase\" SemanticProperties.Description=\"Save\"/>", "Pass")]
    [InlineData("<RadioButton Content=\"Red\" SemanticProperties.Description=\"Blue\"/>", "Finding")]
    [InlineData("<Button Text=\"{Binding T}\" SemanticProperties.Description=\"Close\"/>", null)]
    [InlineData("<Button Text=\"Save\" SemanticProperties.Description=\"{Binding D}\"/>", null)]
    [InlineData("<Button Text=\"Save\" SemanticProperties.Description=\"Close\"><Button.Triggers><Trigger TargetType=\"Button\" Property=\"IsPressed\" Value=\"True\"><Setter Property=\"Text\" Value=\"Close\"/></Trigger></Button.Triggers></Button>", null)]
    [InlineData("<Button Text=\"Save\" SemanticProperties.Description=\"Close\" ControlTemplate=\"{StaticResource T}\"/>", null)]
    public void Visible_text_cases(string body, string? verdict) =>
        Assert.Equal(verdict, Maui(body).Judgements.Where(j => j.Check == Checks.VisibleText).Select(j => j.Verdict.ToString()).SingleOrDefault());

    // ── 名稱一樣 ──

    [Theory]
    [InlineData("<Button Text=\"Delete\" Clicked=\"A\"/><Button Text=\"Delete\" Clicked=\"B\"/>", 1)]
    [InlineData("<Button Text=\"Delete\" Clicked=\"A\"/><Button Text=\"Delete\" Clicked=\"A\"/>", 0)]
    [InlineData("<Button Text=\"Delete\" Clicked=\"A\"/><Button Text=\"Delete\" Clicked=\"B\" IsEnabled=\"False\"/>", 0)]
    [InlineData("<Button Text=\"Delete\" Clicked=\"A\"/><Button Text=\"Delete\" Clicked=\"B\" IsVisible=\"{Binding Two}\"/>", 0)]
    [InlineData("<Button Text=\"Delete\" Clicked=\"A\"/><Button Text=\"Delete\" Clicked=\"B\" AutomationProperties.IsInAccessibleTree=\"False\"/>", 0)]
    [InlineData("<Button Text=\"One\" SemanticProperties.Description=\"Delete\" Clicked=\"A\"/><Button Text=\"Two\" SemanticProperties.Description=\"Delete\" Clicked=\"B\"/>", 1)]
    [InlineData("<Button Text=\"Delete\" SemanticProperties.Description=\"Delete one\" Clicked=\"A\"/><Button Text=\"Delete\" SemanticProperties.Description=\"Delete two\" Clicked=\"B\"/>", 0)]
    [InlineData("<Entry Placeholder=\"Name\" Text=\"{Binding A}\"/><Entry Placeholder=\"Name\" Text=\"{Binding B}\"/>", 1)]
    [InlineData("<Button Text=\"Delete\" Command=\"{Binding D}\" CommandParameter=\"1\"/><Button Text=\"Delete\" Command=\"{Binding D}\" CommandParameter=\"2\"/>", 1)]
    [InlineData("<CheckBox IsChecked=\"{Binding A}\"/><CheckBox IsChecked=\"{Binding B}\"/>", 0)]
    public void Same_names(string body, int findings) =>
        Assert.Equal(findings, Maui(body).Findings.Count(f => f.Kind == Kinds.SameName));

    [Fact]
    public void A_visual_state_or_code_may_tell_them_apart()
    {
        Assert.DoesNotContain(Maui("<Button Text=\"Delete\" Clicked=\"A\"/><Button Text=\"Delete\" Clicked=\"B\"><VisualStateManager.VisualStateGroups><VisualStateGroup/></VisualStateManager.VisualStateGroups></Button>").Findings, f => f.Kind == Kinds.SameName);
        var r = new Folder().Add("A/P.xaml", $"<ContentPage {Ns} x:Class=\"A.P\"><VerticalStackLayout><Button x:Name=\"One\" Text=\"Delete\" Clicked=\"A\"/><Button Text=\"Delete\" Clicked=\"B\"/></VerticalStackLayout></ContentPage>")
            .Add("A/P.xaml.cs", "namespace A; partial class P { void S() { One.Text = \"Remove\"; } }").Audit();
        Assert.DoesNotContain(r.Findings, f => f.Kind == Kinds.SameName);
    }

    /// <summary>
    /// README 那一列與那一段講的是 MAUI 跑幾組：十一組都跑之後，「只跑名稱四組」那句不准還在（0.3.0 的 WinUI 那段漂過，坑 127 同一類）。
    /// 少一組的話這一條會要求句子退回去 —— 那正是它的用途。
    /// </summary>
    [Theory]
    [InlineData("README.md", "four name groups", "every group, measured on .NET MAUI")]
    [InlineData("README.zh-Hant.md", "名稱四組", "每一組都查 .NET MAUI")]
    public void The_readme_says_how_many_groups_run_on_maui(string file, string old, string now)
    {
        var text = File.ReadAllText(Root(file));
        var all = Kinds.StaticChecks.All(c => MauiRules.Ran.Contains(c.Id));
        Assert.True(all, "MauiRules.Ran 少了一組：README 那一列要改回講跑了哪幾組");
        Assert.DoesNotContain(old, text, StringComparison.Ordinal);
        Assert.Contains(now, text, StringComparison.Ordinal);
    }

    /// <summary>
    /// README ×2 與 `rules` 答應「MAUI 的每一筆 finding 都說 on Windows」。名稱那幾組的句子本來就帶，其餘幾組以前沒有：
    /// 小目標、名稱跟畫面的字不一樣、只能用滑鼠，在 MAUI 的頁上一個字都沒提 Windows。中文也要說「在 Windows 上」。
    /// 同一段放進 WPF 的視窗不能多出這一句（它量的就是 WPF）。
    /// </summary>
    [Fact]
    public void Every_maui_finding_says_on_windows()
    {
        const string body = "<HorizontalStackLayout><Button Text=\"A\" WidthRequest=\"16\" HeightRequest=\"16\"/><Button Text=\"B\" WidthRequest=\"16\" HeightRequest=\"16\"/>"
            + "<Button Text=\"Save\" SemanticProperties.Description=\"Store the document\"/>"
            + "<Label Text=\"Open\"><Label.GestureRecognizers><TapGestureRecognizer Tapped=\"OnOpen\"/></Label.GestureRecognizers></Label>"
            + "<ImageButton/></HorizontalStackLayout>";
        var r = Maui(body);
        var kinds = r.Findings.Select(f => f.Kind.Slug).ToHashSet(StringComparer.Ordinal);
        foreach (var slug in (string[])["small-target", "name-differs", "mouse-only", "missing-name"])
            Assert.Contains(slug, kinds);
        Assert.All(r.Findings, f => Assert.Contains("on Windows", f.Message, StringComparison.Ordinal));
        Assert.All(r.Findings, f => Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out var zh) && zh.Contains("在 Windows 上", StringComparison.Ordinal), f.Message));
        // 句子本來就帶 on Windows 的不重複接
        Assert.All(r.Findings, f => Assert.DoesNotContain("on Windows (measured on Windows)", f.Message, StringComparison.Ordinal));
        var wpf = Kit.Audit("<StackPanel Orientation=\"Horizontal\"><Button Content=\"A\" Width=\"16\" Height=\"16\"/><Button Content=\"B\" Width=\"16\" Height=\"16\"/></StackPanel>");
        Assert.NotEmpty(wpf.Findings);
        Assert.All(wpf.Findings, f => Assert.DoesNotContain("Windows", f.Message, StringComparison.Ordinal));
    }
}

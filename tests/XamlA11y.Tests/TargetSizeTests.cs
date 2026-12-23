using XamlA11y.Core.Analysis;
using XamlA11y.Core.Rules;

namespace XamlA11y.Tests;

/// <summary>點擊範圍小於 24 × 24。</summary>
public sealed class TargetSizeTests
{
    [Theory]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><Button Content=\"a\" Width=\"20\" Height=\"20\"/><Button Content=\"b\" Width=\"20\" Height=\"20\"/></StackPanel>", 2)]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><Button Content=\"a\" Width=\"20\" Height=\"20\" Margin=\"4\"/><Button Content=\"b\" Width=\"20\" Height=\"20\" Margin=\"4\"/></StackPanel>", 0)]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><Button Content=\"a\" Width=\"20\" Height=\"20\"/><TextBlock Text=\"b\"/></StackPanel>", 0)]
    [InlineData("<Button Content=\"default size\"/>", 0)]
    [InlineData("<Grid><Button Content=\"a\" Width=\"10\"/><Button Content=\"b\" Width=\"10\"/></Grid>", 0)]
    public void Small_targets(string xaml, int count) => Assert.Equal(count, Kit.Kinds(xaml).Count(k => k == "small-target"));

    /// <summary>附加屬性不是元素自己的屬性（語料：HandyControl 166 筆誤報）。</summary>
    [Fact]
    public void An_attached_height_is_not_the_controls_height() =>
        Assert.DoesNotContain("small-target", Kit.Kinds(
            "<StackPanel><Button Content=\"a\" Style=\"{StaticResource s}\"/><Button Content=\"b\" Style=\"{StaticResource s}\"/></StackPanel>",
            "<Style x:Key=\"s\" TargetType=\"Button\"><Setter Property=\"hc:IconElement.Height\" Value=\"12\"/></Style>"));

    [Theory]
    [InlineData("<WrapPanel ItemWidth=\"60\"><Button Content=\"a\" Width=\"16\"/><Button Content=\"b\" Width=\"16\"/></WrapPanel>", "NotJudged,NotJudged")]
    [InlineData("<Button Content=\"a\" Width=\"40\" Height=\"{DynamicResource Missing}\"/>", "NotJudged")]
    [InlineData("<Button Content=\"a\" MaxWidth=\"300\" MaxHeight=\"300\"/>", "NotJudged")]
    [InlineData("<Button Content=\"a\" Width=\"40\" MinHeight=\"30\"/>", "Pass")]
    public void Sizes_that_are_only_partly_known(string xaml, string expected) => Assert.Equal(expected, Kit.Verdicts(Kit.Audit(xaml), "target-size"));

    [Theory]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><Button Width=\"16\" Height=\"30\" Content=\"a\"/><Button Width=\"16\" Height=\"30\" Content=\"b\"/></StackPanel>", "small-target,small-target")]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><ComboBox Width=\"16\" Height=\"30\" AutomationProperties.Name=\"a\"/><Button Width=\"16\" Height=\"30\" Content=\"b\"/></StackPanel>", "small-target,small-target")]
    [InlineData("<ToolBar><Button Width=\"16\" Height=\"30\" Content=\"a\"/><Button Width=\"16\" Height=\"30\" Content=\"b\"/></ToolBar>", "small-target,small-target")]
    [InlineData("<ToolBarTray Orientation=\"Vertical\"><ToolBar><Button Width=\"16\" Height=\"30\" Content=\"a\"/><Button Width=\"16\" Height=\"30\" Content=\"b\"/></ToolBar></ToolBarTray>", "NotJudged,NotJudged")]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><Button Width=\"16\" Height=\"30\" Content=\"a\"/><Button Width=\"16\" Height=\"30\" Content=\"b\" Visibility=\"Collapsed\"/></StackPanel>", "NotJudged,small-target")]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><StackPanel.LayoutTransform><ScaleTransform/></StackPanel.LayoutTransform><Button Width=\"16\" Height=\"30\" Content=\"a\"/><Button Width=\"16\" Height=\"30\" Content=\"b\"/></StackPanel>", "NotJudged,NotJudged")]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><StackPanel.RenderTransform><ScaleTransform/></StackPanel.RenderTransform><Button Width=\"16\" Height=\"30\" Content=\"a\"/><Button Width=\"16\" Height=\"30\" Content=\"b\"/></StackPanel>", "NotJudged,NotJudged")]
    [InlineData("<StackPanel Orientation=\"Horizontal\"><Button Width=\"30\" Height=\"30\" Content=\"a\"/><Button Width=\"30\" Height=\"30\" Content=\"b\"/></StackPanel>", "Pass,Pass")]
    public void Target_size(string xaml, string expected) => Assert.Equal(expected, Kit.Verdict("target-size", xaml).Replace("Passed", "Pass", StringComparison.Ordinal));
    // ══ WinUI：量過的最小尺寸（第八輪）═══════════════════════════════════════
    //
    // ⚠⚠ 這一組才是「規則真的用了那張表」的把關。`WinUiTableTests` 那兩條比的是
    //    `WinUi.ThemeMinimum` 跟真值對不對得上，**它們管不到規則有沒有去用它** ——
    //    把 `SizeRule.Bound` 裡套下限的那一行刪掉，那兩條照樣綠（變異驗過）。

    private const string WinUiNs = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                                   "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";

    private static string WinUiVerdict(string body) =>
        Kit.Verdicts(new Folder().Add("U/Page.xaml", $"<Page {WinUiNs}>{body}</Page>").Audit(), "target-size")
           .Replace("Passed", "Pass", StringComparison.Ordinal);

    /// <summary>
    /// **量到的下限贏過明寫的小尺寸**（`facts/winui-names.txt` 的 `size|` 那幾列）。
    ///
    /// 一模一樣的 20×20，在 WinUI 上答案逐型別不同 —— 這正是 WPF 那支規則不能直接套過來的理由：
    /// WPF 的 CheckBox／RadioButton／TextBox 一個最小尺寸都沒有。
    /// </summary>
    [Theory]
    // CheckBox：量到 120×32，兩個方向都 ≥24 → **永遠不可能太小**
    [InlineData("<StackPanel Orientation=\"Horizontal\"><CheckBox Width=\"20\" Height=\"20\"/><CheckBox Width=\"20\" Height=\"20\"/></StackPanel>", "Pass,Pass")]
    // TextBox：量到 64×32，同上
    [InlineData("<StackPanel Orientation=\"Horizontal\"><TextBox Width=\"20\" Height=\"20\"/><TextBox Width=\"20\" Height=\"20\"/></StackPanel>", "Pass,Pass")]
    // Button：量到 20×20，明寫的贏 → 照樣報
    [InlineData("<StackPanel Orientation=\"Horizontal\"><Button Width=\"20\" Height=\"20\"/><Button Width=\"20\" Height=\"20\"/></StackPanel>", "small-target,small-target")]
    // ⚠ PasswordBox 跟 TextBox **不一樣**（量到 20×20，沒有下限）—— 這一格是整張表最容易抄錯的
    [InlineData("<StackPanel Orientation=\"Horizontal\"><PasswordBox Width=\"20\" Height=\"20\"/><PasswordBox Width=\"20\" Height=\"20\"/></StackPanel>", "small-target,small-target")]
    // ⚠ ComboBox：主題裡有 ComboBoxThemeMinWidth／ComboBoxMinHeight 兩個常數，但樣式沒拿它們當 Setter，
    //   所以明寫的贏。**讀常數名字會猜錯，量過才知道。**
    [InlineData("<StackPanel Orientation=\"Horizontal\"><ComboBox Width=\"20\" Height=\"20\"/><ComboBox Width=\"20\" Height=\"20\"/></StackPanel>", "small-target,small-target")]
    public void The_measured_winui_minimum_decides_who_gets_reported(string body, string expected) =>
        Assert.Equal(expected, WinUiVerdict(body));

    /// <summary>
    /// ⚠ **RadioButton 只有寬被撐大（120），高沒有** —— 這一條釘的是那個不對稱真的走進判定裡。
    ///
    /// ⚠⚠ **兩格答案都不是 Pass，而我一開始兩格都寫錯。** 規則只沿著**面板自己的軸**報
    /// （`size = horizontal ? w : h`），因為 WCAG 2.5.8 的間距例外看的是「鄰居往哪個方向擠」：
    ///
    /// <code>
    /// 橫著  寬 20 → **120**（下限撐的）→ 沿軸的那一邊 ≥24 → 不報，但高 20 讓它進不了 Pass → NotJudged
    /// 直著  高 20（沒有下限）→ 沿軸的那一邊 &lt;24 → 鄰居貼著 → small-target
    /// </code>
    ///
    /// **WPF 的同一份標記兩格都是 small-target**（它的 RadioButton 一個最小尺寸都沒有，
    /// 所以橫著的時候寬就是 20）—— 那就是這整輪在擋的那一批假紅燈，下面那條對照組釘著它。
    /// </summary>
    [Theory]
    [InlineData("Horizontal", "NotJudged")]
    [InlineData("Vertical", "small-target,small-target")]
    public void A_radio_buttons_width_is_raised_but_its_height_is_not(string orientation, string expected) =>
        Assert.Equal(expected, Kit.Verdicts(new Folder().Add("U/Page.xaml",
            $"<Page {WinUiNs}><StackPanel Orientation=\"{orientation}\"><RadioButton Width=\"20\" Height=\"20\"/><RadioButton Width=\"20\" Height=\"20\"/></StackPanel></Page>").Audit(), "target-size")
            .Replace("Passed", "Pass", StringComparison.Ordinal).Replace("NotJudged,NotJudged", "NotJudged", StringComparison.Ordinal));

    /// <summary>
    /// ⚠ **同一份標記在 WPF 上兩筆都報。** 這條是上面那條的對照組，而它是整輪的重點：
    /// 不是「WinUI 的門檻比較鬆」，是**排出來的大小真的不一樣**。
    /// 沒有這一條，上面那條的 `NotJudged` 看起來只像規則判不出來。
    /// </summary>
    [Fact]
    public void The_same_markup_really_does_report_twice_on_wpf() =>
        Assert.Equal("small-target,small-target", Kit.Verdict("target-size",
            "<StackPanel Orientation=\"Horizontal\"><RadioButton Width=\"20\" Height=\"20\"/><RadioButton Width=\"20\" Height=\"20\"/></StackPanel>"));

    /// <summary>
    /// ⚠ **沒設大小的仍然不是候選。** 下限是「有寫大小的時候把它撐上去」，不是「沒寫就當 120」——
    /// 填進去的話每一個光禿的 CheckBox 都會變成候選，而「沒設 = 平台預設」正是 WCAG 2.5.8 的例外，
    /// 也是這條規則的全部前提。
    /// </summary>
    [Fact]
    public void An_unset_size_is_still_not_a_candidate() =>
        Assert.Equal("", WinUiVerdict("<StackPanel Orientation=\"Horizontal\"><CheckBox/><CheckBox/></StackPanel>"));

    /// <summary>
    /// **10 寬的格子裁掉主題撐出來的那一段**（`prototype/WinUiOracle/facts/winui-grid-hits.txt`：
    /// `H_CheckBox20` 排成 120×32，沿寬度只有 10 個點點得到）。
    ///
    /// ⚠⚠ 第八輪這一條叫 `A_grid_cell_cannot_cap_the_measured_minimum`、寫 `Pass,Pass`，依據是
    /// `size|P_SzGridCheckBox` = 120x32 —— 那是 `ActualWidth`，不是畫面上剩下的大小。**那是假綠燈**。
    /// Grid 裡排不出鄰居位置，所以答案是 `NotJudged`（說不準），不是 small-target。
    /// </summary>
    [Fact]
    public void A_narrow_grid_cell_clips_the_theme_minimum()
    {
        var r = new Folder().Add("U/Page.xaml", $"<Page {WinUiNs}><Grid><Grid.ColumnDefinitions><ColumnDefinition Width=\"10\"/><ColumnDefinition Width=\"10\"/></Grid.ColumnDefinitions>"
            + "<CheckBox Grid.Column=\"0\" Width=\"20\" Height=\"20\"/><CheckBox Grid.Column=\"1\" Width=\"20\" Height=\"20\"/></Grid></Page>").Audit();
        var judged = r.Judgements.Where(j => j.Check == Checks.TargetSize).ToList();
        Assert.Equal(2, judged.Count);
        // ⚠ 理由也要對：下限擺在格子之後的話，判定一樣是 NotJudged，但理由變成「它的尺寸只有一半寫在 XAML 裡」——
        //   兩個方向我們都知道，那是假話。對的理由是排不出鄰居位置（它真的只剩 10 寬）。
        Assert.All(judged, j => { Assert.Equal(Verdict.NotJudged, j.Verdict); Assert.Contains("neighbours' positions are not known", j.Reason, StringComparison.Ordinal); });
    }

    /// <summary>對照：格子比下限寬的時候下限照撐（120 寬的 CheckBox 放得進 200 寬的格子），所以照舊通過。</summary>
    [Fact]
    public void A_wide_grid_cell_keeps_the_theme_minimum() =>
        Assert.Equal("Pass,Pass", WinUiVerdict(
            "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width=\"200\"/><ColumnDefinition Width=\"200\"/></Grid.ColumnDefinitions>"
            + "<CheckBox Grid.Column=\"0\" Width=\"20\" Height=\"20\"/><CheckBox Grid.Column=\"1\" Width=\"20\" Height=\"20\"/></Grid>"));

    /// <summary>
    /// 格子當不當上界，四個框架是量出來的四種答案（2026-12-24，各自的 `facts/*grid-hits*`），`SizeRule` 照它們分：
    /// WPF、WinUI 裁到格子；Avalonia 不裁；MAUI 不裁明寫的大小、但小格子裡主題的下限撐不開。
    /// 這一條釘住那四份檔裡撐著規則的那幾列 —— 重量之後答案變了，這裡先紅，規則與這段話要一起回頭看。
    /// </summary>
    [Fact]
    public void The_grid_answers_the_rule_relies_on_are_the_measured_ones()
    {
        static string[] Facts(string oracle, string file) =>
            File.ReadAllLines(Path.Combine(ActionContractTests.RepoRoot(), "prototype", oracle, "facts", file));
        Assert.Contains(Facts("UiaOracle", "grid-hits.txt"), l => l.StartsWith("Button W20 in 10 col |", StringComparison.Ordinal) && l.EndsWith("hit 10 of 20 DIP along the axis", StringComparison.Ordinal));
        Assert.Contains("H_CheckBox20|cell=10|actual=120x32|hit=10of120", Facts("WinUiOracle", "winui-grid-hits.txt"));
        Assert.Contains(Facts("AvaloniaOracle", "avalonia-grid-hits.txt"), l => l.StartsWith("H_Button30|cell=10|actual=30x30|hit=30of30", StringComparison.Ordinal));
        var maui = Facts("MauiOracle", "maui-grid-hits.txt");
        Assert.Contains("SzGrid_Button|actual=20x20|hit=20x20", maui);   // 格子不裁明寫的 20
        Assert.Contains("SzGrid_Entry|actual=64x32|hit=20x20", maui);    // 小格子裡下限撐不開
        Assert.Contains("Hb_Entry|actual=64x32|hit=64x32", maui);        // 200 寬的格子裡撐得開
    }

    /// <summary>
    /// `SizeRule` 會判的每一種，WinUI 這邊都要有量過的最小尺寸。
    ///
    /// ⚠ 規則裡那道 `!WinUi.SizeMeasured.Contains(control)` 目前**走不到**（兩個集合剛好一樣），
    /// 它是給「以後往 Targets 加型別卻忘了量」的人的安全網 —— 而這一條會先紅。
    /// 沒有它，那道門就只是看起來有在守。
    /// </summary>
    [Fact]
    public void Every_kind_target_size_judges_has_a_measured_winui_minimum() =>
        Assert.Equal(
            SizeRule.Targets.OrderBy(x => x, StringComparer.Ordinal),
            WinUi.SizeMeasured.OrderBy(x => x, StringComparer.Ordinal));
    /// <summary>
    /// ⚠⚠ **專案自己寫了 `MinWidth` 就沒有下限** —— 本地值贏過樣式 Setter，而主題的最小尺寸
    /// 就是預設樣式的一個 Setter。量過：`MinWidth="32" MinHeight="26"` 的 CheckBox 排出來是
    /// **32x26**，不是 120x32（`size|P_SzMinCheckBox`）。
    ///
    /// ⚠ **沒有這一道的話錯的方向是假綠燈**，這一條就是那個情形：`MinWidth="16"` 的 CheckBox
    /// 實際排出來是 20 寬，該進候選；無條件套下限會算成 120 然後發通過證明。
    /// **語料裡沒有這種寫法**（唯一寫 `MinWidth` 的那筆是 32，兩種算法都 Pass），
    /// 所以這個錯只有測試抓得到。
    /// </summary>
    [Theory]
    [InlineData("MinWidth=\"16\"", "small-target,small-target")]   // 排出來 20 寬 → 候選
    [InlineData("MinWidth=\"32\"", "Pass,Pass")]                   // 排出來 32 寬 → 夠大（語料那一筆的形狀）
    [InlineData("", "Pass,Pass")]                                  // 沒寫 → 主題的 120 接手
    public void An_explicit_minimum_beats_the_theme_minimum(string min, string expected) =>
        Assert.Equal(expected, WinUiVerdict(
            $"<StackPanel Orientation=\"Horizontal\"><CheckBox Width=\"20\" Height=\"30\" {min}/><CheckBox Width=\"20\" Height=\"30\" {min}/></StackPanel>"));

    /// <summary>
    /// ⚠ 高也一樣，而且 `RadioButton` 只有寬有下限，所以它的高**從來**沒有下限可言 ——
    /// 這一條確認那個不對稱沒有被 `MinHeight` 那一道弄反。
    /// </summary>
    [Fact]
    public void An_explicit_minimum_height_beats_the_theme_minimum() =>
        Assert.Equal("small-target,small-target", WinUiVerdict(
            "<StackPanel Orientation=\"Vertical\"><TextBox Width=\"80\" Height=\"20\" MinHeight=\"16\"/><TextBox Width=\"80\" Height=\"20\" MinHeight=\"16\"/></StackPanel>"));
}

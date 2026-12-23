using XamlA11y.Core.Analysis;

namespace XamlA11y.Tests;

/// <summary>
/// target-size 在 Avalonia 的檔上（AvaloniaOracle 第三輪，<c>prototype/AvaloniaOracle/facts/avalonia-sizes.txt</c>）。
///
/// ⚠ 三個框架對同一份 <c>Width="20" Height="20"</c> 給三種答案：WPF 一個下限都沒有；WinUI 的 CheckBox 撐到 120×32、
/// RadioButton 寬撐到 120；Avalonia 的 CheckBox **只有高**撐到 32、RadioButton 一點都沒撐。照抄哪一邊都會錯。
/// </summary>
public sealed class AvaloniaTargetSizeTests
{
    private const string Ns = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
    private const string App = "<Application " + Ns + "><Application.Styles><FluentTheme/></Application.Styles></Application>";

    private static string Verdict(string body, string app = App, params (string File, string Xaml)[] more)
    {
        var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl {Ns}>{body}</UserControl>");
        foreach (var (file, xaml) in more) f.Add(file, xaml);
        return Kit.Why(f.Audit(), "target-size").Replace("Passed", "Pass", StringComparison.Ordinal);
    }

    private static string Pair(string control, string orientation = "Horizontal", string extra = "") =>
        $"<StackPanel Orientation=\"{orientation}\"><{control} Width=\"20\" Height=\"20\"{extra}/><{control} Width=\"20\" Height=\"20\"{extra}/></StackPanel>";

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    // ── 真值：表跟凍結檔逐列對 ──

    /// <summary>
    /// <see cref="AvaloniaNames.ThemeMinimum"/> 每一列都要解釋得了 <c>Sz_*</c>（明寫 20×20）量到的大小；
    /// <c>SzMin_*</c>（另寫 MinWidth 32、MinHeight 26）全部是 32x26 —— 本地的 Min* 贏過主題，所以規則看到 Min* 就不套下限；
    /// <c>SzGrid_*</c>（10×10 的格子）跟 <c>Sz_*</c> 一樣 —— 格子不是上界，所以 Avalonia 不套 <c>Slot</c>。
    /// </summary>
    [Fact]
    public void The_table_matches_the_frozen_measurements()
    {
        var rows = File.ReadAllLines(Root("prototype", "AvaloniaOracle", "facts", "avalonia-sizes.txt"))
            .Where(l => l.StartsWith("size|", StringComparison.Ordinal))
            .Select(l => l.Split('|'))
            .ToDictionary(p => p[1], p => p[2], StringComparer.Ordinal);
        Assert.Equal(60, rows.Count);
        var types = rows.Keys.Where(k => k.StartsWith("Sz_", StringComparison.Ordinal)).Select(k => k[3..]).ToArray();
        Assert.Equal(AvaloniaNames.SizeMeasured.Order(StringComparer.Ordinal), types.Order(StringComparer.Ordinal));
        foreach (var t in types)
        {
            var min = AvaloniaNames.ThemeMinimum(t);
            var expected = $"{Math.Max(20, min?.Width ?? 0)}x{Math.Max(20, min?.Height ?? 0)}";
            Assert.True(rows[$"Sz_{t}"] == expected, $"{t}: measured {rows[$"Sz_{t}"]}, table says {expected}");
            Assert.True(rows[$"SzMin_{t}"] == "32x26", $"{t}: a local Min* should win, measured {rows[$"SzMin_{t}"]}");
            Assert.True(rows[$"SzGrid_{t}"] == rows[$"Sz_{t}"], $"{t}: the grid cell clamped it ({rows[$"SzGrid_{t}"]})");
        }
    }

    // ── 下限真的進了判定 ──

    [Theory]
    // Button：量到 20×20，明寫的贏 → 照報
    [InlineData("Button", "Horizontal", "small-target,small-target")]
    // RadioButton：量到 20×20 —— ⚠ WinUI 把寬撐到 120，Avalonia 沒有
    [InlineData("RadioButton", "Horizontal", "small-target,small-target")]
    // TextBox：量到 64×32，兩個方向都 ≥24
    [InlineData("TextBox", "Horizontal", "Pass,Pass")]
    // ⚠ CheckBox：只有高撐到 32。橫著排看寬（20）→ 報；直著排看高（32）→ 沿軸那邊夠大、不報，而寬 20 讓它進不了 Pass → 判不了
    [InlineData("CheckBox", "Horizontal", "small-target,small-target")]
    [InlineData("CheckBox", "Vertical", "NotJudged: its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them),NotJudged: its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)")]
    // ComboBox 同 CheckBox（WinUI 上是明寫的贏）
    [InlineData("ComboBox", "Vertical", "NotJudged: its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them),NotJudged: its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)")]
    public void The_measured_avalonia_minimum_decides_who_gets_reported(string control, string orientation, string expected) =>
        Assert.Equal(expected, Verdict(Pair(control, orientation)));

    /// <summary>
    /// ⚠⚠ **專案自己寫了 MinHeight 就沒有下限**（<c>SzMin_CheckBox</c> = 32x26：本地值贏過主題的 Setter）。
    /// 漏掉這一道是假綠燈：<c>MinHeight="16"</c> 的 CheckBox 會被算成 32 高然後放過，實際排出來是 20。
    /// </summary>
    [Fact]
    public void A_local_min_height_turns_the_theme_floor_off() =>
        Assert.Equal("small-target,small-target", Verdict(Pair("CheckBox", "Vertical", " MinHeight=\"16\"")));

    [Fact]
    public void An_unset_size_is_still_not_a_candidate() =>
        Assert.Equal("", Verdict("<StackPanel Orientation=\"Horizontal\"><CheckBox/><CheckBox/></StackPanel>"));

    /// <summary>StackPanel 的 Spacing 是兄弟之間多出來的距離（WPF 沒有這個屬性）。</summary>
    [Theory]
    [InlineData("Spacing=\"30\"", "NotJudged: its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them),NotJudged: its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)")]
    [InlineData("Spacing=\"2\"", "small-target,small-target")]
    [InlineData("Spacing=\"{Binding Gap}\"", "NotJudged: its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them),NotJudged: its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)")]
    public void Stack_panel_spacing_counts_as_space(string spacing, string expected) =>
        Assert.Equal(expected, Verdict($"<StackPanel Orientation=\"Horizontal\" {spacing}><Button Width=\"20\" Height=\"20\"/><Button Width=\"20\" Height=\"20\"/></StackPanel>"));

    /// <summary>
    /// 10×10 的格子卡不住明寫的大小（<c>SzGrid_*</c> 跟 <c>Sz_*</c> 逐列相同），所以 30×30 的按鈕就是 30×30。
    /// ⚠ WPF 那條路會把格子當上界、判不了（那一段 WPF 沒量過，刻意沒動）。
    /// </summary>
    [Fact]
    public void A_grid_cell_does_not_clamp_an_explicit_size()
    {
        const string body = "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width=\"10\"/></Grid.ColumnDefinitions><Grid.RowDefinitions><RowDefinition Height=\"10\"/></Grid.RowDefinitions><Button Width=\"30\" Height=\"30\"/></Grid>";
        Assert.Equal("Pass", Verdict(body));
        Assert.Equal("NotJudged", Kit.Verdict("target-size", body));
    }

    // ── 門 ──

    [Fact]
    public void Another_theme_is_not_judged() =>
        Assert.StartsWith("NotJudged: the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the sizes were measured with those five",
            Verdict(Pair("Button"), "<Application " + Ns + "><Application.Styles><ct:ContosoTheme xmlns:ct=\"clr-namespace:Contoso.Themes;assembly=Contoso\"/></Application.Styles></Application>"), StringComparison.Ordinal);

    [Fact]
    public void No_app_is_not_judged()
    {
        var f = new Folder().Add("A/V.axaml", $"<UserControl {Ns}>{Pair("Button")}</UserControl>");
        Assert.StartsWith("NotJudged: no App.axaml above it says which theme applies, and the sizes were measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme",
            Kit.Why(f.Audit(), "target-size"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_compact_density_is_not_judged() =>
        Assert.StartsWith("NotJudged: the App.axaml above it sets FluentTheme's DensityStyle",
            Verdict(Pair("Button"), "<Application " + Ns + "><Application.Styles><FluentTheme DensityStyle=\"Compact\"/></Application.Styles></Application>"), StringComparison.Ordinal);

    [Fact]
    public void Its_own_theme_is_blocked() =>
        Assert.StartsWith("Blocked: it sets its own Theme or Template",
            Verdict(Pair("Button", extra: " Theme=\"{StaticResource Flat}\"")), StringComparison.Ordinal);

    [Fact]
    public void A_typed_control_theme_in_the_project_is_blocked() =>
        Assert.StartsWith("Blocked: a ControlTheme in this project replaces the look the theme gives this control",
            Verdict(Pair("Button"), more: ("A/Themes.axaml",
                $"<ResourceDictionary {Ns}><ControlTheme x:Key=\"{{x:Type Button}}\" TargetType=\"Button\"><Setter Property=\"Padding\" Value=\"2\"/></ControlTheme></ResourceDictionary>")), StringComparison.Ordinal);

    /// <summary>樣式可能設大小 → 讀不準，不是「沒設」（Avalonia 的選擇器樣式不住在 WPF 那張索引裡）。</summary>
    [Fact]
    public void A_style_that_may_set_the_size_makes_it_unreadable() =>
        Assert.DoesNotContain("small-target",
            Verdict($"<UserControl.Styles><Style Selector=\"Button\"><Setter Property=\"MinWidth\" Value=\"40\"/></Style></UserControl.Styles>{Pair("Button")}"), StringComparison.Ordinal);

    /// <summary>
    /// ⚠ 樣式**可能**設 MinWidth 的時候也不套主題的下限：TextBox 明寫 20 寬，主題會撐到 64 —— 除非專案的樣式把 MinWidth 換掉了。
    /// 照套的話是 Pass（假綠燈）；讀不準就只能說判不了。
    /// </summary>
    [Fact]
    public void A_style_that_may_set_min_width_turns_the_floor_off() =>
        Assert.Equal("NotJudged: only part of its size is set in the XAML,NotJudged: only part of its size is set in the XAML",
            Verdict($"<UserControl.Styles><Style Selector=\"TextBox\"><Setter Property=\"MinWidth\" Value=\"0\"/></Style></UserControl.Styles>{Pair("TextBox")}"));

    [Fact]
    public void A_template_part_is_not_judged() =>
        Assert.StartsWith("NotJudged: a part of a control template or a style; sizes were not measured there on Avalonia",
            Verdict($"<UserControl.Resources><ControlTheme x:Key=\"T\" TargetType=\"ContentControl\"><Setter Property=\"Template\"><ControlTemplate>{Pair("Button")}</ControlTemplate></Setter></ControlTheme></UserControl.Resources>"), StringComparison.Ordinal);

    [Fact]
    public void Design_previews_and_foreign_controls_are_skipped()
    {
        Assert.Equal("", Verdict($"<Design.PreviewWith>{Pair("Button")}</Design.PreviewWith>"));
        Assert.Equal("", Verdict($"<StackPanel Orientation=\"Horizontal\" xmlns:o=\"using:Other\"><o:Button Width=\"20\" Height=\"20\"/><o:Button Width=\"20\" Height=\"20\"/></StackPanel>"));
    }

    /// <summary>WPF 的同一份標記：RadioButton 兩筆都報、CheckBox 直著排也報（WPF 沒有下限）—— 上面那幾格是 Avalonia 自己的答案。</summary>
    [Fact]
    public void The_same_markup_on_wpf_has_no_floor() =>
        Assert.Equal("small-target,small-target", Kit.Verdict("target-size", Pair("CheckBox", "Vertical")));
}

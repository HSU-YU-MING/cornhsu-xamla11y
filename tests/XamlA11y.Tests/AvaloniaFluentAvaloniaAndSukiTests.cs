using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// FluentAvaloniaTheme 與 SukiTheme（AvaloniaOracle 第九輪，2026-12-23）：同一批探針換 <c>AVALONIA_ORACLE_THEME=fluentavalonia</c>／<c>suki</c> 重量，
/// 凍在 <c>prototype/AvaloniaOracle/facts/fluentavalonia/</c>、<c>facts/suki/</c>（FluentAvaloniaUI 3.1.0、SukiUI 7.0.1）。
/// SukiTheme 疊在 FluentTheme 上（<c>fluent+suki</c>，SukiUI 的範例就這樣寫）五份表跟單獨的逐列相同；兩套再疊 DialogHostStyles 也逐列相同。
/// 前幾條把「跟 FluentTheme 只差這幾列」釘死 —— 哪天重量多出差異會紅，那時候其餘照 FluentTheme 判就不成立了。
/// </summary>
public class AvaloniaFluentAvaloniaAndSukiTests
{
    private const string Ns = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";
    private const string Fa = "<Application " + Ns + " xmlns:sty=\"using:FluentAvalonia.Styling\"><Application.Styles><sty:FluentAvaloniaTheme PreferSystemTheme=\"True\"/></Application.Styles></Application>";
    private const string Suki = "<Application " + Ns + " xmlns:suki=\"https://github.com/kikipoulet/SukiUI\"><Application.Styles><FluentTheme/><suki:SukiTheme ThemeColor=\"Blue\"/></Application.Styles></Application>";
    private const string Fluent = "<Application " + Ns + "><Application.Styles><FluentTheme/></Application.Styles></Application>";
    private const string Null = "FocusAdorner=\"{x:Null}\"";

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static string[] Rows(string? theme, string file) =>
        [.. File.ReadAllLines(Root(["prototype", "AvaloniaOracle", "facts", .. theme is null ? Array.Empty<string>() : [theme], file]))
            .Where(l => l.Length > 0 && !l.StartsWith('#'))];

    private static AuditResult Ava(string body, string app, params (string File, string Content)[] more)
    {
        using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl x:Class=\"A.V\" {Ns}><StackPanel>{body}</StackPanel></UserControl>");
        foreach (var (file, content) in more) f.Add(file, content);
        return f.Audit();
    }

    private static string Why(string check, string body, string app) => Kit.Why(Ava(body, app), check).Replace("Passed", "Pass", StringComparison.Ordinal);

    private static void OnlyDiffers(string theme, string file, string[] onlyFluent, string[] onlyTheme, Func<string, bool>? skip = null)
    {
        var fluent = Rows(null, file).Where(l => skip?.Invoke(l) != true).ToArray();
        var other = Rows(theme, file).Where(l => skip?.Invoke(l) != true).ToArray();
        Assert.Equal(onlyFluent.Order(StringComparer.Ordinal), fluent.Except(other).Order(StringComparer.Ordinal));
        Assert.Equal(onlyTheme.Order(StringComparer.Ordinal), other.Except(fluent).Order(StringComparer.Ordinal));
    }

    // ── 真值：跟 FluentTheme 只差這幾列 ──

    [Fact]
    public void The_frozen_files_say_which_theme_they_measured()
    {
        foreach (var file in (string[])["avalonia-names.txt", "avalonia-sizes.txt", "avalonia-keys.txt", "avalonia-focus.txt", "avalonia-texts.txt"])
        {
            Assert.Contains(", FluentAvaloniaTheme,", File.ReadLines(Root("prototype", "AvaloniaOracle", "facts", "fluentavalonia", file)).First(), StringComparison.Ordinal);
            Assert.Contains(", SukiTheme,", File.ReadLines(Root("prototype", "AvaloniaOracle", "facts", "suki", file)).First(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// 名稱：FluentAvaloniaTheme 逐列相同。SukiTheme 的 TabItem 跟 SemiTheme 一樣（Header 不是名稱、字串的 Content 才是）；
    /// ListBox 的 <c>stop|</c> 是空的，因為 Suki 的 ListBox 範本自己帶了一個空的 ListBoxItem（傾印過），量法挑到它 ——
    /// 專案寫的項目照樣念自己的內容（<c>name|P_ListBoxItem|ListItem|Row</c> 沒變），Tab 序也跟 FluentTheme 一樣；
    /// ComboBox 裡沒有 FluentTheme 範本那個文字框（<c>inner|</c>），規則用不到。
    /// </summary>
    [Fact]
    public void Names_differ_from_fluent_only_where_measured()
    {
        OnlyDiffers("fluentavalonia", "avalonia-names.txt", [], []);
        OnlyDiffers("suki", "avalonia-names.txt",
            [
                "inner|P_ComboBare|Edit|-|focus=True", "inner|P_ComboNamed|Edit|-|focus=True", "inner|P_ComboPlaceholder|Edit|-|focus=True",
                "inner|P_ComboSelected|Edit|-|focus=True",
                "name|P_TabItemAccess|TabItem|_General", "name|P_TabItemHeaderContent|TabItem|General", "name|P_TabItemLabel|TabItem|General",
                "name|P_TabItemTextBlock|TabItem|General", "name|P_TabItem|TabItem|General", "stop|P_TabControlBare|TabItem|TabItem|General",
                "stop|P_ListBoxBare|ListBoxItem|ListItem|Row", "stop|P_ListBoxNamed|ListBoxItem|ListItem|Row",
            ],
            [
                "name|P_TabItemAccess|TabItem|-", "name|P_TabItemHeaderContent|TabItem|Body", "name|P_TabItemLabel|TabItem|-",
                "name|P_TabItemTextBlock|TabItem|-", "name|P_TabItem|TabItem|-", "stop|P_TabControlBare|TabItem|TabItem|-",
                "stop|P_ListBoxBare|ListBoxItem|ListItem|-", "stop|P_ListBoxNamed|ListBoxItem|ListItem|-",
            ]);
        // 那六列 TabItem 跟 SemiTheme 逐列相同：同一條判法
        var tabs = (string? t) => Rows(t, "avalonia-names.txt").Where(l => l.Contains("P_TabItem", StringComparison.Ordinal) || l.Contains("P_TabControl", StringComparison.Ordinal)).ToArray();
        Assert.Equal(tabs("semi"), tabs("suki"));
    }

    /// <summary>畫面的字：FluentAvaloniaTheme 的 CheckBox、HyperlinkButton 照寫的畫、RepeatButton 拿掉底線；SukiTheme 的 RepeatButton 拿掉底線（ToggleSwitch 規則只比 Content，用不到）。</summary>
    [Fact]
    public void Texts_differ_from_fluent_only_where_measured()
    {
        OnlyDiffers("fluentavalonia", "avalonia-texts.txt",
            ["drawn|V_AccessCheck|Remember", "drawn|V_AccessLink|Docs", "drawn|V_AccessRepeat|_More"],
            ["drawn|V_AccessCheck|_Remember", "drawn|V_AccessLink|_Docs", "drawn|V_AccessRepeat|More"]);
        OnlyDiffers("suki", "avalonia-texts.txt",
            ["drawn|V_AccessRepeat|_More", "drawn|V_AccessSwitch|Wifi|Off|On", "drawn|V_SwitchDefault|Wifi|Off|On", "drawn|V_SwitchOnOff|Wifi|Off|On"],
            ["drawn|V_AccessRepeat|More", "drawn|V_AccessSwitch|U+0020|U+0020|Wifi", "drawn|V_SwitchDefault|U+0020|U+0020|Wifi", "drawn|V_SwitchOnOff|Off|On|Wifi"]);
    }

    [Fact]
    public void Focus_differs_from_fluent_only_where_measured()
    {
        OnlyDiffers("fluentavalonia", "avalonia-focus.txt", ["focus|Fc_NoAdornerComboBox|visible"], ["focus|Fc_NoAdornerComboBox|none"]);
        OnlyDiffers("suki", "avalonia-focus.txt",
            [
                "focus|Fc_ContentControl|visible", "focus|Fc_HyperlinkButton|visible", "focus|Fc_NoAdornerComboBox|visible",
                "focus|Fc_NoAdornerNumericUpDown|visible", "focus|Fc_NoAdornerTextBox|visible", "focus|Fc_NumericUpDown|visible", "focus|Fc_TextBlock|visible",
            ],
            [
                "focus|Fc_ContentControl|faint=83", "focus|Fc_HyperlinkButton|trace", "focus|Fc_NoAdornerComboBox|none",
                "focus|Fc_NoAdornerNumericUpDown|trace", "focus|Fc_NoAdornerTextBox|trace", "focus|Fc_NumericUpDown|trace", "focus|Fc_TextBlock|faint=50",
            ]);
    }

    /// <summary>
    /// 鍵盤：FluentAvaloniaTheme 的 CheckBox、HyperlinkButton 存取鍵按不下去、RepeatButton 按得下去；Tab 序只差 Slider 與 NumericUpDown
    /// 多停兩顆 RepeatButton（Slider 寫了 IsTabStop、KeyboardNavigation.IsTabStop、Focusable 是 False 也照樣停）。SukiTheme 只差 RepeatButton 的存取鍵。
    /// </summary>
    [Fact]
    public void Keys_differ_from_fluent_only_where_measured()
    {
        OnlyDiffers("fluentavalonia", "avalonia-keys.txt",
            [
                "act|Ka_AccessCheck|alt-w-held|tapped=0|pointer=0|click=1", "act|Ka_AccessHyperlink|alt-d-held|tapped=0|pointer=0|click=1",
                "act|Ka_AccessRepeat|alt-m-held|tapped=0|pointer=0|click=0",
            ],
            [
                "act|Ka_AccessCheck|alt-w-held|tapped=0|pointer=0|click=0", "act|Ka_AccessHyperlink|alt-d-held|tapped=0|pointer=0|click=0",
                "act|Ka_AccessRepeat|alt-m-held|tapped=0|pointer=0|click=1",
            ],
            skip: l => l.StartsWith("tab|", StringComparison.Ordinal));
        OnlyDiffers("suki", "avalonia-keys.txt",
            ["act|Ka_AccessRepeat|alt-m-held|tapped=0|pointer=0|click=0"], ["act|Ka_AccessRepeat|alt-m-held|tapped=0|pointer=0|click=1"]);

        static string[] Tabs(string? theme) =>
            [.. Rows(theme, "avalonia-keys.txt").Where(l => l.StartsWith("tab|", StringComparison.Ordinal)).Select(l => l.Split('|')[2])];
        var fa = Tabs("fluentavalonia").Where(t => !(t.StartsWith("in:", StringComparison.Ordinal) && t.EndsWith(":RepeatButton", StringComparison.Ordinal)));
        Assert.Equal(Tabs(null), fa);
        foreach (var t in (string[])["Kt_NoTabSlider", "Kt_KbNoTabSlider", "Kt_NotFocusableSlider"])
            Assert.Contains($"in:{t}:RepeatButton", Tabs("fluentavalonia"));
    }

    /// <summary>兩張下限表解釋得了各自的 <c>Sz_*</c>；<c>SzMin_*</c> 32x26、<c>SzGrid_*</c> 同 <c>Sz_*</c>（跟 FluentTheme 同兩件）。</summary>
    [Theory]
    [InlineData("fluentavalonia", "FluentAvaloniaTheme")]
    [InlineData("suki", "SukiTheme")]
    public void The_size_table_matches_the_frozen_measurements(string folder, string theme)
    {
        var rows = Rows(folder, "avalonia-sizes.txt").Where(l => l.StartsWith("size|", StringComparison.Ordinal))
            .Select(l => l.Split('|')).ToDictionary(p => p[1], p => p[2], StringComparer.Ordinal);
        Assert.Equal(60, rows.Count);
        foreach (var t in AvaloniaNames.SizeMeasured)
        {
            var min = AvaloniaNames.ThemeMinimum(t, theme);
            var expected = $"{Math.Max(20, min?.Width ?? 0)}x{Math.Max(20, min?.Height ?? 0)}";
            Assert.True(rows[$"Sz_{t}"] == expected, $"{t}: measured {rows[$"Sz_{t}"]}, table says {expected}");
            Assert.True(rows[$"SzMin_{t}"] == "32x26", $"{t}: a local Min* should win, measured {rows[$"SzMin_{t}"]}");
            Assert.True(rows[$"SzGrid_{t}"] == rows[$"Sz_{t}"], $"{t}: the grid cell clamped it ({rows[$"SzGrid_{t}"]})");
        }
    }

    private static string Seen(string folder, string id) =>
        Assert.Single(Rows(folder, "avalonia-focus.txt"), l => l.StartsWith($"focus|{id}|", StringComparison.Ordinal)).Split('|')[2];

    /// <summary>
    /// 關掉之後量到的就是那兩張表，兩個方向都釘。<c>trace</c>（只動幾個像素）算看不見 —— 除非那一種沒人關也是 trace（<see cref="AvaloniaNames.FocusFaint"/>）。
    /// </summary>
    [Theory]
    [InlineData("fluentavalonia", "FluentAvaloniaTheme")]
    [InlineData("suki", "SukiTheme")]
    public void The_focus_tables_are_what_turning_the_adorner_off_did(string folder, string theme)
    {
        Assert.Equal("visible", Seen(folder, "Fc_Button"));
        var (ownLook, offHides) = AvaloniaNames.FocusTables(theme);
        var faint = AvaloniaNames.FocusFaint(theme);
        foreach (var l in Rows(folder, "avalonia-focus.txt").Where(l => l.StartsWith("focus|Fc_NoAdorner", StringComparison.Ordinal)))
        {
            var type = l.Split('|')[1]["Fc_NoAdorner".Length..];
            if (faint.Contains(type)) { Assert.Equal("trace", Seen(folder, "Fc_" + type)); continue; }
            var table = l.Split('|')[2] switch
            {
                "none" or "trace" => offHides,
                "visible" => ownLook,
                var other => throw new InvalidOperationException(l + " " + other),
            };
            Assert.True(table.Contains(type), l);
        }
        foreach (var t in offHides.Where(t => Rows(folder, "avalonia-focus.txt").Any(l => l.StartsWith($"focus|Fc_NoAdorner{t}|", StringComparison.Ordinal))))
            Assert.Contains(Seen(folder, "Fc_NoAdorner" + t), (string[])["none", "trace"]);
        foreach (var t in ownLook) Assert.Equal("visible", Seen(folder, "Fc_NoAdorner" + t));
    }

    [Fact]
    public void The_keyboard_tables_match_the_frozen_measurements()
    {
        var keys = Rows("fluentavalonia", "avalonia-keys.txt");
        var tabs = keys.Where(l => l.StartsWith("tab|", StringComparison.Ordinal)).Select(l => l.Split('|')[2]).ToArray();
        foreach (var t in AvaloniaNames.FluentAvaloniaTabStopFalseMeasured)
            Assert.DoesNotContain(tabs, s => s == "Kt_NoTab" + t || s.StartsWith($"in:Kt_NoTab{t}:", StringComparison.Ordinal));
        Assert.Equal(["Slider"], AvaloniaNames.TabStopFalseMeasured.Except(AvaloniaNames.FluentAvaloniaTabStopFalseMeasured));
        // 存取鍵：每一支 Ka_Access* 按住 Alt 的那一列，按得下去 ⇔ 在表上
        var probes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Ka_Access"] = "Button",
            ["Ka_AccessToggle"] = "ToggleButton",
            ["Ka_AccessCheck"] = "CheckBox",
            ["Ka_AccessRadio"] = "RadioButton",
            ["Ka_AccessRepeat"] = "RepeatButton",
            ["Ka_AccessHyperlink"] = "HyperlinkButton",
        };
        foreach (var (folder, theme) in (ReadOnlySpan<(string, string)>)[("fluentavalonia", "FluentAvaloniaTheme"), ("suki", "SukiTheme")])
            foreach (var (id, type) in probes)
            {
                var row = Assert.Single(Rows(folder, "avalonia-keys.txt"), l => l.StartsWith($"act|{id}|", StringComparison.Ordinal) && l.Contains("-held|", StringComparison.Ordinal));
                Assert.True(row.EndsWith("click=1", StringComparison.Ordinal) == AvaloniaNames.AccessKeyWorksFor(theme).Contains(type), $"{theme}: {row}");
            }
    }

    [Theory]
    [InlineData("fluentavalonia", "FluentAvaloniaTheme")]
    [InlineData("suki", "SukiTheme")]
    public void The_drawn_tables_match_the_frozen_measurements(string folder, string theme)
    {
        var probes = new Dictionary<string, (string Type, string Content)>(StringComparer.Ordinal)
        {
            ["V_AccessCheck"] = ("CheckBox", "_Remember"),
            ["V_AccessLink"] = ("HyperlinkButton", "_Docs"),
            ["V_AccessRepeat"] = ("RepeatButton", "_More"),
        };
        foreach (var (id, (type, content)) in probes)
        {
            var drawn = Assert.Single(Rows(folder, "avalonia-texts.txt"), l => l.StartsWith($"drawn|{id}|", StringComparison.Ordinal)).Split('|')[2];
            Assert.Equal(drawn, AvaloniaNames.Drawn(type, content, theme));
        }
    }

    /// <summary>名稱那支的探針原樣交給規則，對兩份 <c>avalonia-names.txt</c>。</summary>
    [Fact]
    public void Every_name_probe_agrees_with_the_oracle()
    {
        AvaloniaNameTests.AgreesWithOracle(Fa, "fluentavalonia", 117, 3);
        AvaloniaNameTests.AgreesWithOracle(Suki, "suki", 117, 5);
    }

    /// <summary>每一支焦點探針原樣交給規則：量到看不見（none，或那一種沒人關也看得見時的 trace）的要報，其餘不能報。</summary>
    [Theory]
    [InlineData("fluentavalonia", Fa)]
    [InlineData("suki", Suki)]
    public void Every_focus_probe_agrees_with_the_oracle(string folder, string app)
    {
        var classes = ("A/Probe.cs", "namespace A; public class ProbeUserControl : Avalonia.Controls.UserControl { } public class ProbeControl : Avalonia.Controls.Primitives.TemplatedControl { }");
        var faint = AvaloniaNames.FocusFaint(folder == "suki" ? "SukiTheme" : "FluentAvaloniaTheme");
        var reported = 0;
        foreach (var (id, xaml) in AvaloniaFocusTests.Probes())
        {
            var r = Ava(xaml.Replace("<o:", "<l:", StringComparison.Ordinal), app, classes);
            var hit = r.Findings.Any(f => f.Kind == Kinds.FocusNotVisible);
            var seen = Seen(folder, id);
            // 沒人關也幾乎看不見的那幾種（Suki 的 HyperlinkButton 預設是 trace、關掉是 none）不判：看不見不是關掉的那一行造成的
            var isFaint = id.StartsWith("Fc_NoAdorner", StringComparison.Ordinal) && faint.Contains(id["Fc_NoAdorner".Length..]);
            var hidden = !isFaint && (seen == "none" || seen == "trace" && id.StartsWith("Fc_NoAdorner", StringComparison.Ordinal));
            if (!hidden) Assert.False(hit, $"{id} 量到 {seen}，規則卻報了");
            else
            {
                Assert.True(hit, $"{id} 量到 {seen}，規則沒報：{Kit.Why(r, Checks.Focus)}");
                reported++;
            }
        }
        Assert.True(reported >= 20, $"只有 {reported} 支看不見的探針被比到");
    }

    // ── 規則 ──

    [Theory]
    [InlineData("<sty:FluentAvaloniaTheme/>", true)]
    [InlineData("<fa:FluentAvaloniaTheme xmlns:fa=\"clr-namespace:FluentAvalonia.Styling;assembly=FluentAvalonia\"/>", true)]
    [InlineData("<suki:SukiTheme/>", true)]
    [InlineData("<FluentTheme/><suki:SukiTheme/>", true)]
    [InlineData("<s:SukiTheme xmlns:s=\"clr-namespace:SukiUI;assembly=SukiUI\"/>", true)]
    [InlineData("<sty:FluentAvaloniaTheme/><dh:DialogHostStyles/>", true)]
    [InlineData("<suki:SukiTheme/><dh:DialogHostStyles/>", true)]
    [InlineData("<SimpleTheme/><suki:SukiTheme/>", false)]
    [InlineData("<FluentTheme/><sty:FluentAvaloniaTheme/>", false)]
    [InlineData("<sty:FluentAvaloniaTheme/><suki:SukiTheme/>", false)]
    [InlineData("<s:SukiTheme xmlns:s=\"clr-namespace:SukiUI.Controls;assembly=SukiUI\"/>", false)]
    [InlineData("<s:FluentAvaloniaTheme xmlns:s=\"using:Contoso.Styling\"/>", false)]
    [InlineData("<s:SukiTheme xmlns:s=\"using:SukiUI.Controls\"/>", false)]
    [InlineData("<s:SukiTheme xmlns:s=\"using:SukiUI\"/>", true)]
    public void Which_apps_are_judged(string styles, bool judged)
    {
        var app = $"<Application {Ns} xmlns:sty=\"using:FluentAvalonia.Styling\" xmlns:suki=\"https://github.com/kikipoulet/SukiUI\" "
                  + $"xmlns:dh=\"clr-namespace:DialogHostAvalonia;assembly=DialogHost.Avalonia\"><Application.Styles>{styles}</Application.Styles></Application>";
        var why = Why(Checks.ControlNames, "<Button/>", app);
        if (judged) Assert.Equal("missing-name", why);
        else Assert.StartsWith("NotJudged: the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme", why, StringComparison.Ordinal);
    }

    /// <summary>SukiTheme 疊在 FluentTheme 上照 SukiTheme 判：TabItem 的 Header 不是名稱。FluentAvaloniaTheme 的名稱跟 FluentTheme 一樣。</summary>
    [Fact]
    public void A_tab_header_is_not_a_name_under_suki()
    {
        const string tab = "<TabControl><TabItem Header=\"General\"/></TabControl>";
        Assert.Equal("Pass", Why(Checks.ItemNames, tab, Fluent)[..4]);
        Assert.Equal("Pass", Why(Checks.ItemNames, tab, Fa)[..4]);
        Assert.Equal("item-type-name", Why(Checks.ItemNames, tab, Suki));
        Assert.Equal("Pass", Why(Checks.ItemNames, "<TabControl><TabItem Header=\"General\" Content=\"Body\"/></TabControl>", Suki)[..4]);
    }

    [Fact]
    public void Sizes_use_each_themes_minimum()
    {
        static string Size(string body, string app)
        {
            using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl {Ns}>{body}</UserControl>");
            return Kit.Why(f.Audit(), Checks.TargetSize).Replace("Passed", "Pass", StringComparison.Ordinal);
        }
        static string Pair(string c, string o) => $"<StackPanel Orientation=\"{o}\"><{c} Width=\"20\" Height=\"20\"/><{c} Width=\"20\" Height=\"20\"/></StackPanel>";
        // ComboBox 直排：FluentTheme 高撐到 32；FluentAvaloniaTheme 沒有下限 → 報；SukiTheme 撐到 45
        Assert.DoesNotContain("small-target", Size(Pair("ComboBox", "Vertical"), Fluent), StringComparison.Ordinal);
        Assert.Equal("small-target,small-target", Size(Pair("ComboBox", "Vertical"), Fa));
        Assert.DoesNotContain("small-target", Size(Pair("ComboBox", "Vertical"), Suki), StringComparison.Ordinal);
        // TextBox 橫排：FluentTheme、FluentAvaloniaTheme 寬撐到 64；SukiTheme 寬沒有下限 → 報
        Assert.Equal("Pass,Pass", Size(Pair("TextBox", "Horizontal"), Fa));
        Assert.Equal("small-target,small-target", Size(Pair("TextBox", "Horizontal"), Suki));
        // CheckBox 直排：FluentTheme、FluentAvaloniaTheme 高撐到 32（寬 20 → 判不了）；SukiTheme 沒有下限 → 報
        Assert.StartsWith("NotJudged", Size(Pair("CheckBox", "Vertical"), Fa), StringComparison.Ordinal);
        Assert.Equal("small-target,small-target", Size(Pair("CheckBox", "Vertical"), Suki));
    }

    [Fact]
    public void Keyboard_uses_each_themes_tables()
    {
        // IsTabStop="False" 的 Slider：FluentTheme 上真的跳過 → 報；FluentAvaloniaTheme 上兩顆 RepeatButton 照樣停 → 不是候選
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<Slider IsTabStop=\"False\"/>", Fluent));
        Assert.Equal("", Why(Checks.TabOrder, "<Slider IsTabStop=\"False\"/>", Fa));
        // CheckBox 的存取鍵：FluentTheme 上按得下去；FluentAvaloniaTheme 上按不下去 → 報
        Assert.Equal("Pass", Why(Checks.TabOrder, "<CheckBox IsTabStop=\"False\" Content=\"_Remember\"/>", Fluent)[..4]);
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<CheckBox IsTabStop=\"False\" Content=\"_Remember\"/>", Fa));
        // RepeatButton 的存取鍵：FluentAvaloniaTheme、SukiTheme 上都按得下去
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<RepeatButton IsTabStop=\"False\" Content=\"_More\"/>", Fluent));
        Assert.Equal("Pass", Why(Checks.TabOrder, "<RepeatButton IsTabStop=\"False\" Content=\"_More\"/>", Fa)[..4]);
        Assert.Equal("Pass", Why(Checks.TabOrder, "<RepeatButton IsTabStop=\"False\" Content=\"_More\"/>", Suki)[..4]);
    }

    [Fact]
    public void Drawn_text_uses_each_themes_access_keys()
    {
        // CheckBox Content="Sa_ve"：FluentTheme 畫 Save；FluentAvaloniaTheme 照寫的畫（"Sa_ve"，跟名稱 Save 對不上）
        Assert.Equal("Pass", Kit.Verdicts(Ava("<CheckBox Content=\"Sa_ve\" AutomationProperties.Name=\"Save\"/>", Fluent), Checks.VisibleText).Replace("Passed", "Pass", StringComparison.Ordinal));
        Assert.Equal("name-differs", Kit.Verdicts(Ava("<CheckBox Content=\"Sa_ve\" AutomationProperties.Name=\"Save\"/>", Fa), Checks.VisibleText));
        Assert.Equal("Pass", Kit.Verdicts(Ava("<RepeatButton Content=\"Sa_ve\" AutomationProperties.Name=\"Save\"/>", Suki), Checks.VisibleText).Replace("Passed", "Pass", StringComparison.Ordinal));
    }

    [Fact]
    public void Focus_uses_each_themes_tables()
    {
        Assert.Equal("Pass", Why(Checks.Focus, $"<ComboBox {Null}/>", Fluent)[..4]);
        Assert.Equal("focus-not-visible", Why(Checks.Focus, $"<ComboBox {Null}/>", Fa));
        Assert.Equal("focus-not-visible", Why(Checks.Focus, $"<TextBox {Null}/>", Suki));
        Assert.Equal("Pass", Why(Checks.Focus, $"<ListBox {Null}/>", Suki)[..4]);
        Assert.StartsWith("NotJudged: under SukiTheme this kind barely shows focus", Why(Checks.Focus, $"<HyperlinkButton {Null}/>", Suki), StringComparison.Ordinal);
        Assert.Equal("focus-not-visible", Why(Checks.Focus, $"<HyperlinkButton {Null}/>", Fa));
    }

    /// <summary>
    /// SukiUI 的範例 App.axaml 是 FluentTheme ＋ SukiTheme 再引一串範圍外的樣式。卡住它的是後者，所以每一組講的都要是那一句 ——
    /// 鍵盤與焦點兩組以前一律講成「套了別的主題」，主題量過之後那句是假話。
    /// </summary>
    [Fact]
    public void Outside_styles_are_named_as_the_reason_in_every_group()
    {
        var app = "<Application " + Ns + " xmlns:suki=\"https://github.com/kikipoulet/SukiUI\"><Application.Styles><FluentTheme/>"
                  + "<StyleInclude Source=\"avares://SukiUI.Dock/Index.axaml\"/><suki:SukiTheme/></Application.Styles></Application>";
        const string outside = "NotJudged: the App.axaml above it includes styles from outside the scanned files";
        Assert.StartsWith(outside, Why(Checks.ControlNames, "<Button/>", app), StringComparison.Ordinal);
        Assert.StartsWith(outside, Why(Checks.Mouse, "<Border PointerPressed=\"Go\"/>", app), StringComparison.Ordinal);
        Assert.StartsWith(outside, Why(Checks.Focus, $"<Button {Null}/>", app), StringComparison.Ordinal);
    }

    [Fact]
    public void Files_under_both_themes_count_toward_the_analysed_share()
    {
        foreach (var app in (string[])[Fa, Suki])
        {
            using var f = new Folder().Add("App.axaml", app);
            for (var i = 0; i < 6; i++) f.Add($"Av{i}.axaml", $"<UserControl {Ns}><StackPanel><Button Content=\"Save\"/></StackPanel></UserControl>");
            Assert.Equal(7, f.Audit().AvaloniaMeasured.Count);
        }
    }
}

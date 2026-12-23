using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// SemiTheme（AvaloniaOracle 第八輪，2026-12-23）：同一批探針換 <c>AVALONIA_ORACLE_THEME=semi</c> 重量，凍在
/// <c>prototype/AvaloniaOracle/facts/semi/</c>。Semi.Avalonia 12.0.1、12.1.0.1、12.2.0 三版五份表逐列相同
/// （語料上 ursa 釘 12.0.1、v2rayN 釘 12.1.0.1；凍的是 12.2.0 那一份，另外兩版拿它 recheck 都是 exit 0）。
/// 跟 FluentTheme 不一樣的地方各有自己的表（<see cref="AvaloniaNames.SemiThemeMinimum"/>、<see cref="AvaloniaNames.SemiNoFocus"/>…），
/// 下面前幾條把「只差這幾列」釘死 —— 哪天重量多出差異會紅，那時候其餘照 FluentTheme 判就不成立了。
/// </summary>
public class AvaloniaSemiThemeTests
{
    private const string Ns = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";
    private const string SemiNs = "xmlns:semi=\"https://irihi.tech/semi\"";
    private const string Semi = "<Application " + Ns + " " + SemiNs + "><Application.Styles><semi:SemiTheme Locale=\"zh-CN\"/></Application.Styles></Application>";
    private const string Fluent = "<Application " + Ns + "><Application.Styles><FluentTheme/></Application.Styles></Application>";
    private const string Null = "FocusAdorner=\"{x:Null}\"";

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static string[] Rows(string? theme, string file) =>
        [.. File.ReadAllLines(Root(["prototype", "AvaloniaOracle", "facts", .. theme is null ? Array.Empty<string>() : [theme], file]))
            .Where(l => l.Length > 0 && !l.StartsWith('#'))];

    private static AuditResult Ava(string body, string app = Semi, params (string File, string Content)[] more)
    {
        using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl x:Class=\"A.V\" {Ns}><StackPanel>{body}</StackPanel></UserControl>");
        foreach (var (file, content) in more) f.Add(file, content);
        return f.Audit();
    }

    private static string Why(string check, string body, string app = Semi) => Kit.Why(Ava(body, app), check);

    private static void OnlyDiffers(string file, string[] onlyFluent, string[] onlySemi, Func<string, bool>? skip = null)
    {
        var fluent = Rows(null, file).Where(l => skip?.Invoke(l) != true).ToArray();
        var semi = Rows("semi", file).Where(l => skip?.Invoke(l) != true).ToArray();
        Assert.Equal(onlyFluent.Order(StringComparer.Ordinal), fluent.Except(semi).Order(StringComparer.Ordinal));
        Assert.Equal(onlySemi.Order(StringComparer.Ordinal), semi.Except(fluent).Order(StringComparer.Ordinal));
        Assert.Contains(", SemiTheme,", File.ReadLines(Root("prototype", "AvaloniaOracle", "facts", "semi", file)).First(), StringComparison.Ordinal);
    }

    // ── 真值：跟 FluentTheme 只差這幾列 ──

    /// <summary>
    /// 名稱：TabItem 的 Header 不是名稱、SplitButton／ToggleSplitButton 自己拿不到焦點（Tab 停在裡面那顆鈕上，那顆鈕念內容）、
    /// DatePicker／TimePicker 的欄位名照系統語言給（日、时 —— 那兩種自己有名稱，不比字串）。
    /// </summary>
    [Fact]
    public void Names_differ_from_fluent_only_where_measured() => OnlyDiffers("avalonia-names.txt",
        [
            "name|P_TabItemLabel|TabItem|General", "name|P_TabItemAccess|TabItem|_General", "name|P_TabItem|TabItem|General",
            "name|P_TabItemTextBlock|TabItem|General", "stop|P_TabControlBare|TabItem|TabItem|General", "name|P_TabItemHeaderContent|TabItem|General",
            "stop|P_DatePickerNamed|Button|Button|day", "stop|P_DatePickerBare|Button|Button|day", "stop|P_TimePickerBare|Button|Button|hour",
            "view|P_SplitButton|ctrl=True|focus=True", "view|P_ToggleSplitButton|ctrl=True|focus=True",
        ],
        [
            "name|P_TabItemLabel|TabItem|-", "name|P_TabItemAccess|TabItem|-", "name|P_TabItem|TabItem|-",
            "name|P_TabItemTextBlock|TabItem|-", "stop|P_TabControlBare|TabItem|TabItem|-", "name|P_TabItemHeaderContent|TabItem|Body",
            "stop|P_DatePickerNamed|Button|Button|U+65E5", "stop|P_DatePickerBare|Button|Button|U+65E5", "stop|P_TimePickerBare|Button|Button|U+65F6",
            "view|P_SplitButton|ctrl=True|focus=False", "stop|P_SplitButton|Button|Button|Paste",
            "view|P_ToggleSplitButton|ctrl=True|focus=False", "stop|P_ToggleSplitButton|Button|Button|Bold",
        ]);

    /// <summary>畫面的字：RepeatButton 拿掉底線；ToggleSwitch 只畫目前那一邊（規則只比 Content，用不到）。</summary>
    [Fact]
    public void Texts_differ_from_fluent_only_where_measured() => OnlyDiffers("avalonia-texts.txt",
        ["drawn|V_AccessRepeat|_More", "drawn|V_AccessSwitch|Wifi|Off|On", "drawn|V_SwitchOnOff|Wifi|Off|On", "drawn|V_SwitchDefault|Wifi|Off|On"],
        ["drawn|V_AccessRepeat|More", "drawn|V_AccessSwitch|Wifi|Off", "drawn|V_SwitchOnOff|Wifi|Off", "drawn|V_SwitchDefault|Wifi|Off"]);

    [Fact]
    public void Focus_differs_from_fluent_only_where_measured() => OnlyDiffers("avalonia-focus.txt",
        ["focus|Fc_SplitButton|visible", "focus|Fc_NoAdornerSplitButton|none"],
        ["focus|Fc_SplitButton|nofocus", "focus|Fc_NoAdornerSplitButton|nofocus"]);

    /// <summary>
    /// 鍵盤：Tab 序以外只差 SplitButton 拿不到焦點與 RepeatButton 的存取鍵按得下去；Tab 序本身只差
    /// SplitButton 換成裡面那兩顆鈕（寫了 IsTabStop／Focusable False 的也照樣停）、NumericUpDown 多停兩顆 RepeatButton。
    /// </summary>
    [Fact]
    public void Keys_differ_from_fluent_only_where_measured()
    {
        OnlyDiffers("avalonia-keys.txt",
            [
                "view|Kt_SplitButton|ctrl=True|focus=True", "view|Kt_NoTabSplitButton|ctrl=True|focus=True",
                "view|Kt_KbNoTabSplitButton|ctrl=True|focus=True", "act|Ka_AccessRepeat|alt-m-held|tapped=0|pointer=0|click=0",
            ],
            [
                "view|Kt_SplitButton|ctrl=True|focus=False", "view|Kt_NoTabSplitButton|ctrl=True|focus=False",
                "view|Kt_KbNoTabSplitButton|ctrl=True|focus=False", "act|Ka_AccessRepeat|alt-m-held|tapped=0|pointer=0|click=1",
            ],
            skip: l => l.StartsWith("tab|", StringComparison.Ordinal));

        static string[] Tabs(string? theme) =>
            [.. Rows(theme, "avalonia-keys.txt").Where(l => l.StartsWith("tab|", StringComparison.Ordinal)).Select(l => l.Split('|')[2])];
        var fluent = Tabs(null).Where(t => t != "Kt_SplitButton");
        var semi = Tabs("semi").Where(t => !(t.StartsWith("in:", StringComparison.Ordinal)
                                             && (t.EndsWith("SplitButton:Button", StringComparison.Ordinal) || t.EndsWith("NumericUpDown:RepeatButton", StringComparison.Ordinal))));
        Assert.Equal(fluent, semi);
    }

    /// <summary><see cref="AvaloniaNames.SemiThemeMinimum"/> 解釋得了 <c>Sz_*</c>；<c>SzMin_*</c> 32x26、<c>SzGrid_*</c> 同 <c>Sz_*</c>（跟 FluentTheme 同兩件）。</summary>
    [Fact]
    public void The_size_table_matches_the_frozen_measurements()
    {
        var rows = Rows("semi", "avalonia-sizes.txt").Where(l => l.StartsWith("size|", StringComparison.Ordinal))
            .Select(l => l.Split('|')).ToDictionary(p => p[1], p => p[2], StringComparer.Ordinal);
        Assert.Equal(60, rows.Count);
        foreach (var t in AvaloniaNames.SizeMeasured)
        {
            var min = AvaloniaNames.SemiThemeMinimum(t);
            var expected = $"{Math.Max(20, min?.Width ?? 0)}x{Math.Max(20, min?.Height ?? 0)}";
            Assert.True(rows[$"Sz_{t}"] == expected, $"{t}: measured {rows[$"Sz_{t}"]}, table says {expected}");
            Assert.True(rows[$"SzMin_{t}"] == "32x26", $"{t}: a local Min* should win, measured {rows[$"SzMin_{t}"]}");
            Assert.True(rows[$"SzGrid_{t}"] == rows[$"Sz_{t}"], $"{t}: the grid cell clamped it ({rows[$"SzGrid_{t}"]})");
        }
    }

    private static string Seen(string id) =>
        Assert.Single(Rows("semi", "avalonia-focus.txt"), l => l.StartsWith($"focus|{id}|", StringComparison.Ordinal)).Split('|')[2];

    /// <summary>關掉之後量到的 none／visible／nofocus 就是三張表，兩個方向都釘。</summary>
    [Fact]
    public void The_focus_tables_are_what_turning_the_adorner_off_did()
    {
        Assert.Equal("visible", Seen("Fc_Button"));
        var (ownLook, offHides) = AvaloniaNames.FocusTables("SemiTheme");
        foreach (var l in Rows("semi", "avalonia-focus.txt").Where(l => l.StartsWith("focus|Fc_NoAdorner", StringComparison.Ordinal)))
        {
            var type = l.Split('|')[1]["Fc_NoAdorner".Length..];
            var table = l.Split('|')[2] switch
            {
                "none" => offHides,
                "visible" => ownLook,
                "nofocus" => AvaloniaNames.SemiNoFocus,
                var other => throw new InvalidOperationException(l + " " + other),
            };
            Assert.True(table.Contains(type), l);
        }
        foreach (var t in offHides) Assert.Equal("none", Seen("Fc_NoAdorner" + t));
        foreach (var t in ownLook) Assert.Equal("visible", Seen("Fc_NoAdorner" + t));
    }

    /// <summary>鍵盤兩張換主題的表跟凍結表：IsTabStop="False" 的 SplitButton 照樣停在裡面，RepeatButton 的存取鍵按得下去。</summary>
    [Fact]
    public void The_keyboard_tables_match_the_frozen_measurements()
    {
        var tabs = Rows("semi", "avalonia-keys.txt").Where(l => l.StartsWith("tab|", StringComparison.Ordinal)).Select(l => l.Split('|')[2]).ToArray();
        foreach (var t in AvaloniaNames.SemiTabStopFalseMeasured)
            Assert.DoesNotContain(tabs, s => s == "Kt_NoTab" + t || s.StartsWith($"in:Kt_NoTab{t}:", StringComparison.Ordinal));
        Assert.Contains("in:Kt_NoTabSplitButton:Button", tabs);
        Assert.Contains("in:Kt_NotFocusableSplitButton:Button", tabs);
        Assert.Contains("act|Ka_AccessRepeat|alt-m-held|tapped=0|pointer=0|click=1", Rows("semi", "avalonia-keys.txt"));
        Assert.Equal(["RepeatButton"], AvaloniaNames.SemiAccessKeyWorks.Except(AvaloniaNames.AccessKeyWorks));
        Assert.Equal(["SplitButton"], AvaloniaNames.TabStopFalseMeasured.Except(AvaloniaNames.SemiTabStopFalseMeasured));
    }

    /// <summary>名稱那支的探針原樣交給規則、套 SemiTheme，對 <c>facts/semi/avalonia-names.txt</c>。</summary>
    [Fact]
    public void Every_name_probe_agrees_with_the_oracle() => AvaloniaNameTests.AgreesWithOracle(Semi, "semi", 117, 5);

    /// <summary>每一支焦點探針原樣交給規則（套 SemiTheme）：量到 none 的要報，其餘不能報。</summary>
    [Fact]
    public void Every_focus_probe_agrees_with_the_oracle()
    {
        var classes = ("A/Probe.cs", "namespace A; public class ProbeUserControl : Avalonia.Controls.UserControl { } public class ProbeControl : Avalonia.Controls.Primitives.TemplatedControl { }");
        var reported = 0;
        foreach (var (id, xaml) in AvaloniaFocusTests.Probes())
        {
            var r = Ava(xaml.Replace("<o:", "<l:", StringComparison.Ordinal), Semi, classes);
            var hit = r.Findings.Any(f => f.Kind == Kinds.FocusNotVisible);
            if (Seen(id) != "none") Assert.False(hit, $"{id} 量到 {Seen(id)}，規則卻報了");
            else
            {
                Assert.True(hit, $"{id} 量到看不見，規則沒報：{Kit.Why(r, Checks.Focus)}");
                reported++;
            }
        }
        Assert.True(reported >= 20, $"只有 {reported} 支看不見的探針被比到");
    }

    // ── 規則：SemiTheme 照判，而跟 FluentTheme 不一樣的地方各照各的 ──

    [Fact]
    public void A_tab_header_is_not_a_name()
    {
        Assert.Equal("Pass", Why(Checks.ItemNames, "<TabControl><TabItem Header=\"General\"/></TabControl>", Fluent)[..4]);
        Assert.Equal("item-type-name", Why(Checks.ItemNames, "<TabControl><TabItem Header=\"General\"/></TabControl>"));
        Assert.Equal("item-type-name", Why(Checks.ItemNames, "<TabControl><TabItem><TabItem.Header><TextBlock Text=\"General\"/></TabItem.Header></TabItem></TabControl>"));
        Assert.Contains("under SemiTheme and SukiTheme a TabItem's Header does not become its name",
            Ava("<TabControl><TabItem Header=\"General\"/></TabControl>").Findings.Single().Message, StringComparison.Ordinal);
        // 字串的 Content、明寫的名稱照樣是名稱 —— 有 Header 也一樣（P_TabItemHeaderContent 量到 Body；FluentTheme 上是 Header）
        Assert.Equal("Pass", Why(Checks.ItemNames, "<TabControl><TabItem Content=\"Body\"/></TabControl>")[..4]);
        Assert.Equal("Pass", Why(Checks.ItemNames, "<TabControl><TabItem Header=\"General\" Content=\"Body\"/></TabControl>")[..4]);
        Assert.Equal("item-type-name", Why(Checks.ItemNames, "<TabControl><TabItem/></TabControl>"));
        Assert.StartsWith("Blocked: under SemiTheme and SukiTheme a TabItem's name comes from its Content, and an element as Content has not been measured",
            Why(Checks.ItemNames, "<TabControl><TabItem Header=\"General\"><Grid/></TabItem></TabControl>"), StringComparison.Ordinal);
        Assert.Equal("Pass", Why(Checks.ItemNames, "<TabControl><TabItem Header=\"General\" AutomationProperties.Name=\"General\"/></TabControl>")[..4]);
    }

    /// <summary>
    /// 外層換了外觀的不判：Semi 的 <c>LineTabControl</c> 把 <c>ItemContainerTheme</c> 換成 <c>LineTabItem</c>，量的是預設那一份。
    /// 語料（semi-avalonia 的示範頁）36 個分頁全是這種，沒有這道門就是 36 筆沒量過的 finding。
    /// </summary>
    [Theory]
    [InlineData("<TabControl Theme=\"{DynamicResource LineTabControl}\"><TabItem Header=\"General\"/></TabControl>")]
    [InlineData("<TabControl ItemContainerTheme=\"{StaticResource CardTabItem}\"><TabItem Header=\"General\"/></TabControl>")]
    [InlineData("<TabControl Theme=\"{DynamicResource LineTabControl}\"><TabControl.Items><TabItem Header=\"General\"/></TabControl.Items></TabControl>")]
    public void A_list_that_changes_its_items_theme_is_not_judged(string body)
    {
        Assert.StartsWith("Blocked: the list around it sets its Theme or ItemContainerTheme", Why(Checks.ItemNames, body), StringComparison.Ordinal);
        Assert.StartsWith("Blocked: the list around it sets its Theme or ItemContainerTheme", Why(Checks.ItemNames, body, Fluent), StringComparison.Ordinal);
    }

    [Fact]
    public void A_name_written_on_a_split_button_is_not_judged()
    {
        // 內容給的名稱：Tab 停的那顆鈕念的就是它（stop|P_SplitButton|Button|Button|Paste）
        Assert.Equal("Pass", Why(Checks.ControlNames, "<SplitButton Content=\"Paste\"/>")[..4]);
        Assert.Equal("missing-name", Why(Checks.ControlNames, "<SplitButton/>"));
        Assert.StartsWith("Blocked: under SemiTheme keyboard focus stops on the SplitButton's inner button",
            Why(Checks.ControlNames, "<SplitButton AutomationProperties.Name=\"Paste\"><PathIcon/></SplitButton>"), StringComparison.Ordinal);
        Assert.Equal("Pass", Why(Checks.ControlNames, "<SplitButton AutomationProperties.Name=\"Paste\"><PathIcon/></SplitButton>", Fluent)[..4]);
        // 名稱含畫面的字也不比寫在它上面的名稱
        Assert.Equal("", Kit.Verdicts(Ava("<SplitButton Content=\"Save\" AutomationProperties.Name=\"Store the file\"/>"), Checks.VisibleText));
        Assert.Equal("name-differs", Kit.Verdicts(Ava("<SplitButton Content=\"Save\" AutomationProperties.Name=\"Store the file\"/>", Fluent), Checks.VisibleText));
    }

    [Fact]
    public void Sizes_use_the_semi_minimum()
    {
        static string Size(string body, string app)
        {
            using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl {Ns}>{body}</UserControl>");
            return Kit.Why(f.Audit(), Checks.TargetSize).Replace("Passed", "Pass", StringComparison.Ordinal);
        }
        static string Pair(string c, string o) => $"<StackPanel Orientation=\"{o}\"><{c} Width=\"20\" Height=\"20\"/><{c} Width=\"20\" Height=\"20\"/></StackPanel>";
        // Button 直排：FluentTheme 沒有下限 → 報；SemiTheme 高撐到 32 → 沿軸那邊夠大
        Assert.Equal("small-target,small-target", Size(Pair("Button", "Vertical"), Fluent));
        Assert.DoesNotContain("small-target", Size(Pair("Button", "Vertical"), Semi), StringComparison.Ordinal);
        // CheckBox 直排：FluentTheme 高撐到 32，SemiTheme 沒有下限 → 報
        Assert.DoesNotContain("small-target", Size(Pair("CheckBox", "Vertical"), Fluent), StringComparison.Ordinal);
        Assert.Equal("small-target,small-target", Size(Pair("CheckBox", "Vertical"), Semi));
        // TextBox 橫排：FluentTheme 寬撐到 64，SemiTheme 寬沒有下限 → 報
        Assert.Equal("Pass,Pass", Size(Pair("TextBox", "Horizontal"), Fluent));
        Assert.Equal("small-target,small-target", Size(Pair("TextBox", "Horizontal"), Semi));
    }

    [Fact]
    public void Keyboard_uses_the_semi_tables()
    {
        // IsTabStop="False" 的 SplitButton：FluentTheme 上真的跳過 → 報；SemiTheme 上裡面那兩顆鈕照樣停 → 不是候選
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<SplitButton IsTabStop=\"False\" Content=\"Paste\"/>", Fluent));
        Assert.Equal("", Why(Checks.TabOrder, "<SplitButton IsTabStop=\"False\" Content=\"Paste\"/>"));
        // RepeatButton 的存取鍵：FluentTheme 上按不下去 → 報；SemiTheme 上按得下去
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<RepeatButton IsTabStop=\"False\" Content=\"_More\"/>", Fluent));
        Assert.Equal("Pass", Why(Checks.TabOrder, "<RepeatButton IsTabStop=\"False\" Content=\"_More\"/>").Replace("Passed", "Pass", StringComparison.Ordinal)[..4]);
        Assert.Equal("mouse-only", Why(Checks.Mouse, "<Border PointerPressed=\"Go\"/>"));
    }

    [Fact]
    public void Drawn_text_uses_the_semi_access_keys()
    {
        // RepeatButton Content="Sa_ve"：FluentTheme 照寫的畫（"Sa_ve"，跟名稱 Save 對不上），SemiTheme 畫 Save
        Assert.Equal("name-differs", Kit.Verdicts(Ava("<RepeatButton Content=\"Sa_ve\" AutomationProperties.Name=\"Save\"/>", Fluent), Checks.VisibleText));
        Assert.Equal("Pass", Kit.Verdicts(Ava("<RepeatButton Content=\"Sa_ve\" AutomationProperties.Name=\"Save\"/>"), Checks.VisibleText).Replace("Passed", "Pass", StringComparison.Ordinal));
    }

    [Fact]
    public void Focus_uses_the_semi_tables()
    {
        Assert.Equal("focus-not-visible", Why(Checks.Focus, $"<SplitButton {Null} Content=\"Paste\"/>", Fluent));
        Assert.StartsWith("NotJudged: under SemiTheme a SplitButton never takes keyboard focus itself", Why(Checks.Focus, $"<SplitButton {Null} Content=\"Paste\"/>"), StringComparison.Ordinal);
        Assert.Equal("focus-not-visible", Why(Checks.Focus, $"<Button {Null}/>"));
        Assert.Equal("Pass", Why(Checks.Focus, $"<ComboBox {Null}/>").Replace("Passed", "Pass", StringComparison.Ordinal)[..4]);
    }

    /// <summary>
    /// Semi 自己那一家、不碰量過那幾種的附屬主題可以一起擺（第九輪加 UrsaSemiTheme、AvaloniaEditSemiTheme 與 StyleInclude 的寫法：
    /// 疊上去重量，五份表逐列相同）；DialogHostStyles 三套主題都可以；跟 FluentTheme 疊在一起的、只寫附屬主題沒寫 SemiTheme 的照舊不判。
    /// </summary>
    [Theory]
    [InlineData("<semi:SemiTheme/><semi:SemiPopupAnimations/><semi:ColorPickerSemiTheme/><semi:DataGridSemiTheme/>", true)]
    [InlineData("<semi:SemiTheme/><semi:UrsaSemiTheme/>", true)]
    [InlineData("<semi:SemiTheme/><semi:AvaloniaEditSemiTheme/><StyleInclude Source=\"avares://Semi.Avalonia.DataGrid/Index.axaml\"/><dh:DialogHostStyles/>", true)]
    [InlineData("<FluentTheme/><dh:DialogHostStyles/>", true)]
    [InlineData("<SimpleTheme/><dh:DialogHostStyles/>", true)]
    [InlineData("<FluentTheme/><semi:SemiTheme/>", false)]
    [InlineData("<FluentTheme/><semi:UrsaSemiTheme/>", false)]
    [InlineData("<FluentTheme/><semi:SemiPopupAnimations/>", false)]
    [InlineData("<FluentTheme/><StyleInclude Source=\"avares://Semi.Avalonia.DataGrid/Index.axaml\"/>", false)]
    [InlineData("<semi:SemiPopupAnimations/>", false)]
    [InlineData("<semi:UrsaSemiTheme/>", false)]
    public void Which_semi_apps_are_judged(string styles, bool judged)
    {
        var app = $"<Application {Ns} {SemiNs} xmlns:dh=\"clr-namespace:DialogHostAvalonia;assembly=DialogHost.Avalonia\"><Application.Styles>{styles}</Application.Styles></Application>";
        var why = Why(Checks.ControlNames, "<Button/>", app);
        if (judged) Assert.Equal("missing-name", why);
        else Assert.StartsWith("NotJudged: the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme", why, StringComparison.Ordinal);
    }

    private const string Ursa = "<Application " + Ns + " " + SemiNs + "><Application.Styles><semi:SemiTheme/><semi:UrsaSemiTheme/></Application.Styles></Application>";
    private const string UNs = "xmlns:u=\"https://irihi.tech/ursa\"";

    /// <summary>
    /// UrsaSemiTheme 只有幾份樣式碰得到一般控制項，而且都只在它的 ToolBar、ButtonGroup 裡（AvaloniaOracle <c>--styles</c>）：
    /// ToolBar 裡的 Button 換成 BorderlessButton（名稱、畫面的字、大小都擋著），ButtonGroup 裡的 Button 設 MinHeight（大小擋著、名稱照判）。
    /// 外面的、沒套 Ursa 的、專案自己同名的 ToolBar 照判。
    /// </summary>
    [Fact]
    public void Ursa_restyles_only_inside_its_toolbar_and_button_group()
    {
        const string blocked = "Blocked: UrsaSemiTheme restyles this kind inside its ToolBar or ButtonGroup, and that look was not measured";
        Assert.Equal(blocked, Why(Checks.ControlNames, $"<u:ToolBar {UNs}><Button/></u:ToolBar>", Ursa));
        Assert.Equal("missing-name", Why(Checks.ControlNames, "<Button/>", Ursa));
        Assert.Equal("missing-name", Why(Checks.ControlNames, $"<u:ButtonGroup {UNs}><Button/></u:ButtonGroup>", Ursa));
        Assert.Equal("missing-name", Why(Checks.ControlNames, $"<u:ToolBar {UNs}><Button/></u:ToolBar>"));
        Assert.Equal("missing-name", Why(Checks.ControlNames, "<l:ToolBar><Button/></l:ToolBar>", Ursa));
        // 名稱含畫面的字：ToolBar 裡的不比
        Assert.Equal("", Kit.Verdicts(Ava($"<u:ToolBar {UNs}><Button Content=\"Save\" AutomationProperties.Name=\"Store the file\"/></u:ToolBar>", Ursa), Checks.VisibleText));
        Assert.Equal("name-differs", Kit.Verdicts(Ava("<Button Content=\"Save\" AutomationProperties.Name=\"Store the file\"/>", Ursa), Checks.VisibleText));
        // 大小：ButtonGroup 設 MinHeight → 擋著；外面照 Semi 的下限
        const string pair = "<StackPanel><CheckBox Width=\"20\" Height=\"20\"/><CheckBox Width=\"20\" Height=\"20\"/></StackPanel>";
        Assert.Equal("small-target,small-target", Why(Checks.TargetSize, pair, Ursa));
        Assert.Equal($"{blocked},{blocked}", Why(Checks.TargetSize, $"<u:ToolBar {UNs}>{pair}</u:ToolBar>", Ursa));
        Assert.Equal($"{blocked},{blocked}", Why(Checks.TargetSize, $"<u:ButtonGroup {UNs}><StackPanel><Button Width=\"20\" Height=\"20\"/><Button Width=\"20\" Height=\"20\"/></StackPanel></u:ButtonGroup>", Ursa));
    }

    /// <summary>套 SemiTheme 的檔算進「這支工具分析得到的那一份」：十一組都照量過的表跑（跟 FluentTheme 同一條）。</summary>
    [Fact]
    public void Semi_files_count_toward_the_analysed_share()
    {
        using var f = new Folder().Add("App.axaml", Semi);
        for (var i = 0; i < 6; i++) f.Add($"Av{i}.axaml", $"<UserControl {Ns}><StackPanel><Button Content=\"Save\"/></StackPanel></UserControl>");
        Assert.Equal(7, f.Audit().AvaloniaMeasured.Count);
    }
}

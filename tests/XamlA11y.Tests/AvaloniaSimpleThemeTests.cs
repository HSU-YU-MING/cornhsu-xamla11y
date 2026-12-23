using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// SimpleTheme（AvaloniaOracle 第七輪，2026-12-23）：同一批探針換 <c>AVALONIA_ORACLE_THEME=simple</c> 重量，凍在
/// <c>prototype/AvaloniaOracle/facts/simple/</c>。名稱、鍵盤、畫面的字跟 FluentTheme 一樣（下面第一條釘著），所以那幾組照 FluentTheme 的表判；
/// 尺寸的下限與焦點框不一樣，各有自己的表（<see cref="AvaloniaNames.SimpleThemeMinimum"/>、<see cref="AvaloniaNames.SimpleFocusOwnLook"/>…）。
/// </summary>
public class AvaloniaSimpleThemeTests
{
    private const string Ns = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";
    private const string Simple = "<Application " + Ns + "><Application.Styles><SimpleTheme/></Application.Styles></Application>";
    private const string Fluent = "<Application " + Ns + "><Application.Styles><FluentTheme/></Application.Styles></Application>";
    private const string Null = "FocusAdorner=\"{x:Null}\"";

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static string[] Rows(string theme, string file) =>
        [.. File.ReadAllLines(Root(["prototype", "AvaloniaOracle", "facts", .. theme == "simple" ? ["simple"] : Array.Empty<string>(), file]))
            .Where(l => l.Length > 0 && !l.StartsWith('#'))];

    private static AuditResult Ava(string body, string app = Simple, params (string File, string Content)[] more)
    {
        using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl x:Class=\"A.V\" {Ns}><StackPanel>{body}</StackPanel></UserControl>");
        foreach (var (file, content) in more) f.Add(file, content);
        return f.Audit();
    }

    private static string Why(string check, string body, string app = Simple) => Kit.Why(Ava(body, app), check);

    // ── 真值：凍結表 ──

    /// <summary>
    /// 名稱、鍵盤、畫面的字三份表**逐列相同**，只差一列：SimpleTheme 的 Calendar 裡面 Tab 停不進去（沒有 <c>stop|P_CalendarBare</c>）。
    /// 那一列沒有任何一張表用到（Calendar 不在名稱與鍵盤的表上）。⚠ 哪天重量多出差異，這一條會紅 —— 那時候照 FluentTheme 判就不成立了。
    /// </summary>
    [Theory]
    [InlineData("avalonia-names.txt", "stop|P_CalendarBare|CalendarDayButton|Button|29")]
    [InlineData("avalonia-keys.txt", "")]
    [InlineData("avalonia-texts.txt", "")]
    public void Names_keys_and_texts_measured_the_same_as_fluent(string file, string onlyFluent)
    {
        var fluent = Rows("fluent", file);
        var simple = Rows("simple", file);
        Assert.Equal(onlyFluent.Length == 0 ? [] : [onlyFluent], fluent.Except(simple));
        Assert.Empty(simple.Except(fluent));
        Assert.Contains("SimpleTheme", File.ReadLines(Root("prototype", "AvaloniaOracle", "facts", "simple", file)).First(), StringComparison.Ordinal);
    }

    /// <summary><see cref="AvaloniaNames.SimpleThemeMinimum"/> 解釋得了 <c>Sz_*</c>；<c>SzMin_*</c> 32x26、<c>SzGrid_*</c> 同 <c>Sz_*</c>（跟 FluentTheme 同兩件）。</summary>
    [Fact]
    public void The_size_table_matches_the_frozen_measurements()
    {
        var rows = Rows("simple", "avalonia-sizes.txt").Where(l => l.StartsWith("size|", StringComparison.Ordinal))
            .Select(l => l.Split('|')).ToDictionary(p => p[1], p => p[2], StringComparer.Ordinal);
        Assert.Equal(60, rows.Count);
        foreach (var t in AvaloniaNames.SizeMeasured)
        {
            var min = AvaloniaNames.SimpleThemeMinimum(t);
            var expected = $"{Math.Max(20, min?.Width ?? 0)}x{Math.Max(20, min?.Height ?? 0)}";
            Assert.True(rows[$"Sz_{t}"] == expected, $"{t}: measured {rows[$"Sz_{t}"]}, table says {expected}");
            Assert.True(rows[$"SzMin_{t}"] == "32x26", $"{t}: a local Min* should win, measured {rows[$"SzMin_{t}"]}");
            Assert.True(rows[$"SzGrid_{t}"] == rows[$"Sz_{t}"], $"{t}: the grid cell clamped it ({rows[$"SzGrid_{t}"]})");
        }
    }

    private static string Seen(string id) =>
        Assert.Single(Rows("simple", "avalonia-focus.txt"), l => l.StartsWith($"focus|{id}|", StringComparison.Ordinal)).Split('|')[2];

    /// <summary>
    /// 正向對照收 faint（細虛線，83～99 個像素）；三張表就是關掉之後量到的 none／visible／trace，兩個方向都釘。
    /// </summary>
    [Fact]
    public void The_focus_tables_are_what_turning_the_adorner_off_did()
    {
        Assert.StartsWith("faint=", Seen("Fc_Button"), StringComparison.Ordinal);
        Assert.DoesNotContain(Rows("simple", "avalonia-focus.txt"), l => l.EndsWith("|nofocus", StringComparison.Ordinal) || l.StartsWith("error|", StringComparison.Ordinal));
        foreach (var t in AvaloniaNames.SimpleFocusOffHides) Assert.Equal("none", Seen("Fc_NoAdorner" + t));
        foreach (var t in AvaloniaNames.SimpleFocusOwnLook) Assert.Equal("visible", Seen("Fc_NoAdorner" + t));
        foreach (var t in AvaloniaNames.SimpleFocusFaint) { Assert.Equal("trace", Seen("Fc_NoAdorner" + t)); Assert.Equal("trace", Seen("Fc_" + t)); }
        foreach (var l in Rows("simple", "avalonia-focus.txt").Where(l => l.StartsWith("focus|Fc_NoAdorner", StringComparison.Ordinal)))
        {
            var type = l.Split('|')[1]["Fc_NoAdorner".Length..];
            var table = l.Split('|')[2] switch
            {
                "none" => AvaloniaNames.SimpleFocusOffHides,
                "visible" => AvaloniaNames.SimpleFocusOwnLook,
                _ => AvaloniaNames.SimpleFocusFaint,
            };
            Assert.True(table.Contains(type), l);
        }
    }

    /// <summary>每一支焦點探針原樣交給規則（套 SimpleTheme）：量到 none 的要報，其餘不能報。</summary>
    [Fact]
    public void Every_focus_probe_agrees_with_the_oracle()
    {
        var classes = ("A/Probe.cs", "namespace A; public class ProbeUserControl : Avalonia.Controls.UserControl { } public class ProbeControl : Avalonia.Controls.Primitives.TemplatedControl { }");
        var reported = 0;
        foreach (var (id, xaml) in AvaloniaFocusTests.Probes())
        {
            var r = Ava(xaml.Replace("<o:", "<l:", StringComparison.Ordinal), Simple, classes);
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

    // ── 規則：SimpleTheme 照判，而兩套不一樣的地方各照各的 ──

    [Fact]
    public void Names_keyboard_and_drawn_text_are_judged_like_fluent()
    {
        foreach (var app in (string[])[Simple, Fluent])
        {
            Assert.Equal("missing-name", Why(Checks.ControlNames, "<Button/>", app));
            Assert.Equal("mouse-only", Why(Checks.Mouse, "<Border PointerPressed=\"Go\"/>", app));
            Assert.Equal("name-differs", Why(Checks.VisibleText, "<Button Content=\"Save\" AutomationProperties.Name=\"Store the file\"/>", app));
        }
    }

    [Fact]
    public void Sizes_use_the_simple_minimum()
    {
        static string Size(string body, string app)
        {
            using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl {Ns}>{body}</UserControl>");
            return Kit.Why(f.Audit(), Checks.TargetSize).Replace("Passed", "Pass", StringComparison.Ordinal);
        }
        static string Pair(string c, string o) => $"<StackPanel Orientation=\"{o}\"><{c} Width=\"20\" Height=\"20\"/><{c} Width=\"20\" Height=\"20\"/></StackPanel>";
        // TextBox：FluentTheme 撐到 64×32，SimpleTheme 沒有下限 → 一樣的標記一邊 Pass、一邊報
        Assert.Equal("Pass,Pass", Size(Pair("TextBox", "Horizontal"), Fluent));
        Assert.Equal("small-target,small-target", Size(Pair("TextBox", "Horizontal"), Simple));
        // CheckBox 直排：FluentTheme 高撐到 32（沿軸那邊夠大，寬 20 → 判不了），SimpleTheme 沒有下限 → 報
        Assert.StartsWith("NotJudged", Size(Pair("CheckBox", "Vertical"), Fluent), StringComparison.Ordinal);
        Assert.Equal("small-target,small-target", Size(Pair("CheckBox", "Vertical"), Simple));
        // SplitButton：SimpleTheme 高撐到 24，直排沿軸那邊夠大
        Assert.DoesNotContain("small-target", Size(Pair("SplitButton", "Vertical"), Simple), StringComparison.Ordinal);
    }

    [Fact]
    public void Focus_uses_the_simple_tables()
    {
        // ComboBox：FluentTheme 上自己的框會變色（Pass），SimpleTheme 上關掉就看不見
        Assert.Equal("Pass", Why(Checks.Focus, $"<ComboBox {Null}/>", Fluent).Replace("Passed", "Pass", StringComparison.Ordinal)[..4]);
        Assert.Equal("focus-not-visible", Why(Checks.Focus, $"<ComboBox {Null}/>"));
        // NumericUpDown：SimpleTheme 上開著關著都只動幾個像素，不是那一行的錯
        Assert.StartsWith("NotJudged: under SimpleTheme this kind barely shows focus", Why(Checks.Focus, $"<NumericUpDown {Null}/>"), StringComparison.Ordinal);
        Assert.Equal("focus-not-visible", Why(Checks.Focus, $"<Button {Null}/>"));
    }

    [Fact]
    public void Two_themes_at_once_or_an_unmeasured_one_are_not_judged()
    {
        var both = "<Application " + Ns + "><Application.Styles><FluentTheme/><SimpleTheme/></Application.Styles></Application>";
        Assert.StartsWith("NotJudged: the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme", Why(Checks.ControlNames, "<Button/>", both), StringComparison.Ordinal);
    }

    /// <summary>套 SimpleTheme 的檔算進「這支工具分析得到的那一份」：十一組都照量過的表跑（跟 FluentTheme 同一條）。</summary>
    [Fact]
    public void Simple_files_count_toward_the_analysed_share()
    {
        using var f = new Folder().Add("App.axaml", Simple);
        for (var i = 0; i < 6; i++) f.Add($"Av{i}.axaml", $"<UserControl {Ns}><StackPanel><Button Content=\"Save\"/></StackPanel></UserControl>");
        var r = f.Audit();
        Assert.Equal(7, r.AvaloniaMeasured.Count);
    }
}

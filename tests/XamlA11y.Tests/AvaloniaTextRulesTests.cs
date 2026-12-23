using System.Text.RegularExpressions;
using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// Avalonia 的名稱含畫面的字（name-differs）與名稱一樣（same-name）。判斷、訊息、鍵跟 WPF、WinUI 共用；
/// 這裡守 Avalonia 自己量到的事，真值在 <c>prototype/AvaloniaOracle/facts/avalonia-texts.txt</c>（第四輪）：
/// 畫面上真的畫出哪段字（存取鍵的底線）、按 Tab 停在哪裡。
/// </summary>
public class AvaloniaTextRulesTests
{
    private const string Ns = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
    private const string App = "<Application " + Ns + "><Application.Styles><FluentTheme/></Application.Styles></Application>";

    private static AuditResult Ava(string body, string app = App, params (string File, string Xaml)[] more)
    {
        using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl x:Class=\"A.V\" {Ns}><StackPanel>{body}</StackPanel></UserControl>");
        foreach (var (file, xaml) in more) f.Add(file, xaml);
        return f.Audit();
    }

    private static string Differs(string body, string app = App, params (string File, string Xaml)[] more) =>
        Kit.Verdicts(Ava(body, app, more), Checks.VisibleText);

    private static Finding[] Same(string body, params (string File, string Xaml)[] more) =>
        [.. Ava(body, App, more).Findings.Where(x => x.Kind == Kinds.SameName)];

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static string[] TextFacts(string? theme = null) =>
        File.ReadAllLines(Root(["prototype", "AvaloniaOracle", "facts", .. theme is null ? Array.Empty<string>() : [theme], "avalonia-texts.txt"]));

    /// <summary>Texts.cs 裡的探針（id → XAML）。</summary>
    private static Dictionary<string, string> TextProbes()
    {
        var src = File.ReadAllText(Root("prototype", "AvaloniaOracle", "Texts.cs"));
        return Regex.Matches(src, """\("(?<id>(?:V|Tb)_\w+)",\s*\$?"(?<x>(?:[^"\\]|\\.)*)"\)""")
            .ToDictionary(m => m.Groups["id"].Value, m => Regex.Unescape(m.Groups["x"].Value), StringComparer.Ordinal);
    }

    // ── 真值 ──

    /// <summary>
    /// ⚠ 每一支「字串內容」的探針：<see cref="AvaloniaNames.Drawn"/> 算出來的字必須等於 oracle 排版之後真的畫的那一段。
    /// ToggleSwitch 另外畫 Off／On，所以比第一段。SemiTheme 那一份（RepeatButton 也拿掉底線）一起比。
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("semi")]
    public void Drawn_text_agrees_with_the_oracle(string? theme)
    {
        var drawn = TextFacts(theme).Where(l => l.StartsWith("drawn|", StringComparison.Ordinal)).Select(l => l.Split('|'))
            .ToDictionary(p => p[1], p => p[2], StringComparer.Ordinal);
        var compared = 0;
        foreach (var (id, xaml) in TextProbes().Where(p => p.Key.StartsWith("V_", StringComparison.Ordinal)))
        {
            var m = Regex.Match(xaml, """^<(?<t>\w+) Name="[^"]+"(?: AutomationProperties\.\w+="[^"]*")? Content="(?<c>[^"]*)"[^>]*/>$""");
            if (!m.Success) continue;
            compared++;
            Assert.Equal(drawn[id], AvaloniaNames.Drawn(m.Groups["t"].Value, m.Groups["c"].Value, theme == "semi" ? "SemiTheme" : null));
        }
        Assert.True(compared >= 15, $"只比到 {compared} 支，探針的抽取式壞了");
    }

    /// <summary>兩張「底線拿不拿」的表上，每一種都要有探針撐著（加了沒量過的會紅）。</summary>
    [Fact]
    public void Every_access_key_type_has_a_probe()
    {
        var probed = TextProbes().Values.Select(x => Regex.Match(x, @"^<(\w+)").Groups[1].Value)
            .Zip(TextProbes().Values, (t, x) => (t, x)).Where(p => p.x.Contains("Content=\"_", StringComparison.Ordinal)).Select(p => p.t).ToHashSet();
        foreach (var t in AvaloniaNames.AccessKeyContent.Concat(AvaloniaNames.LiteralContent)) Assert.Contains(t, probed);
    }

    /// <summary>
    /// ⚠ 停不停得到：每一支 Tab 探針複製兩份（做不同的事），oracle 真的停到的要報、跳過的不報。
    /// </summary>
    [Fact]
    public void Tab_stops_agree_with_the_oracle()
    {
        var stops = TextFacts().Where(l => l.StartsWith("tab|", StringComparison.Ordinal) && !l.StartsWith("tab|end", StringComparison.Ordinal))
            .Select(l => l.Split('|')[2]).ToHashSet(StringComparer.Ordinal);
        stops.Add("Tb_Start");   // 起點：焦點從它出發，走完一圈回到它
        var compared = 0;
        foreach (var (id, xaml) in TextProbes().Where(p => p.Key.StartsWith("Tb_", StringComparison.Ordinal)))
        {
            if (!xaml.Contains("Content=", StringComparison.Ordinal)) continue;   // 文字框沒有名稱可比
            var one = xaml.Replace($"Name=\"{id}\"", "Click=\"A\"", StringComparison.Ordinal);
            var two = xaml.Replace($"Name=\"{id}\"", "Click=\"B\"", StringComparison.Ordinal);
            compared++;
            Assert.True(stops.Contains(id) == (Same(one + two).Length == 1), $"{id}: oracle {(stops.Contains(id) ? "stops" : "skips")}");
        }
        Assert.True(compared >= 12, $"只比到 {compared} 支");
    }

    // ── 名稱含畫面的字 ──

    [Fact]
    public void A_name_that_does_not_contain_the_text_is_reported()
    {
        var r = Ava("<Button AutomationProperties.Name=\"Close\" Content=\"Save\"/>");
        var f = Assert.Single(r.Findings, x => x.Kind == Kinds.NameDiffers);
        Assert.Equal("<Button> shows \"Save\" but its accessible name is \"Close\", which does not contain it", f.Message);
        Assert.Equal("pass", Differs("<Button AutomationProperties.Name=\"Save file\" Content=\"Save\"/>").ToLowerInvariant());
    }

    /// <summary>量到 LabeledBy 贏過 Content（V_LabeledBy）；被指的是空的就退回內容（沒有兩段字）。</summary>
    [Fact]
    public void Labeled_by_is_compared()
    {
        Assert.Equal("name-differs", Differs("<TextBlock x:Name=\"L\" Text=\"Phone\"/><Button AutomationProperties.LabeledBy=\"{Binding #L}\" Content=\"Save\"/>"));
        Assert.Equal("", Differs("<TextBlock x:Name=\"L\" Text=\"\"/><Button AutomationProperties.LabeledBy=\"{Binding #L}\" Content=\"Save\"/>"));
    }

    /// <summary>⚠ 名稱留著底線、畫面拿掉（V_Access、V_AccessMid）：比的是畫面那一段。</summary>
    [Fact]
    public void The_access_key_underscore_is_not_drawn()
    {
        Assert.Equal("Pass", Differs("<Button AutomationProperties.Name=\"Save\" Content=\"Sa_ve\"/>"));
        Assert.Equal("name-differs", Differs("<RepeatButton AutomationProperties.Name=\"Save\" Content=\"Sa_ve\"/>"));
        Assert.Equal("", Differs("<ToggleSplitButton AutomationProperties.Name=\"Save\" Content=\"Sa_ve\"/>"));   // 沒量過
    }

    [Theory]
    [InlineData("<Button AutomationProperties.Name=\"Close\"><StackPanel><TextBlock Text=\"Save\"/></StackPanel></Button>")]   // 字在元素裡
    [InlineData("<Button AutomationProperties.Name=\"Close\" Content=\"{Binding Label}\"/>")]                                    // 綁定
    [InlineData("<Button AutomationProperties.Name=\"   \" Content=\"Save\"/>")]                                                 // 只有空白的 Name 算沒寫
    [InlineData("<Button AutomationProperties.Name=\"Close\" Content=\"OK\" ContentTemplate=\"{StaticResource T}\"/>")]          // 範本畫的
    [InlineData("<Button AutomationProperties.Name=\"Close\" Content=\"x\"/>")]                                                  // 不到兩個字母
    [InlineData("<TextBox AutomationProperties.Name=\"Close\" Text=\"Save\"/>")]                                                 // 輸入框的字是使用者打的
    public void Not_compared(string body) => Assert.Equal("", Differs(body));

    [Fact]
    public void Another_theme_or_a_style_that_changes_the_content_is_not_compared()
    {
        const string body = "<Button AutomationProperties.Name=\"Close\" Content=\"Save\"/>";
        Assert.Equal("", Differs(body, "<Application " + Ns + "><Application.Styles><ct:ContosoTheme xmlns:ct=\"clr-namespace:Contoso.Themes;assembly=Contoso\"/></Application.Styles></Application>"));
        Assert.Equal("", Differs(body, App, ("A/S.axaml", $"<Styles {Ns}><Style Selector=\"Button\"><Setter Property=\"Template\" Value=\"{{x:Null}}\"/></Style></Styles>")));
    }

    [Fact]
    public void Code_that_sets_the_content_is_not_compared()
    {
        using var f = new Folder().Add("A/App.axaml", App)
            .Add("A/V.axaml", $"<UserControl x:Class=\"A.V\" {Ns}><Button x:Name=\"Go\" AutomationProperties.Name=\"Close\" Content=\"Save\"/></UserControl>")
            .Add("A/V.axaml.cs", "class V { void F() { Go.Content = \"Close\"; } }");
        Assert.Equal("", Kit.Verdicts(f.Audit(), Checks.VisibleText));
    }

    // ── 名稱一樣 ──

    [Fact]
    public void Two_buttons_with_the_same_text_that_do_different_things()
    {
        var f = Assert.Single(Same("<Button Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));
        Assert.Equal("這裡 2 個 <Button> 念起來可能一樣：名稱都是「Edit」（第 1, 1 行），做的事卻不同", Core.Report.Zh.Message(f.Message));
        Assert.Empty(Same("<Button Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"A\"/>"));
    }

    /// <summary>名稱照名稱那支量到的讀：深度優先的第一段字（P_BtnStackIconText）、Name 贏過內容。</summary>
    [Fact]
    public void The_name_is_read_the_avalonia_way()
    {
        Assert.Single(Same("<Button Click=\"A\"><StackPanel><PathIcon/><TextBlock Text=\"Edit\"/></StackPanel></Button><Button Content=\"Edit\" Click=\"B\"/>"));
        Assert.Empty(Same("<Button AutomationProperties.Name=\"Edit row\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));
        Assert.Single(Same("<Button AutomationProperties.Name=\" \" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));
    }

    [Theory]
    [InlineData("IsVisible=\"{Binding Shown}\"")]
    [InlineData("IsEnabled=\"{Binding CanEdit}\"")]
    [InlineData("Classes.hidden=\"{Binding Hide}\"")]
    [InlineData("Classes=\"{Binding Look}\"")]
    public void One_that_may_not_be_there_is_not_compared(string attr) =>
        Assert.Empty(Same($"<Button Content=\"Edit\" Click=\"A\" {attr}/><Button Content=\"Edit\" Click=\"B\"/>"));

    [Fact]
    public void A_style_or_code_that_hides_it_is_not_compared()
    {
        Assert.Empty(Same("<Button Classes=\"x\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>",
            ("A/S.axaml", $"<Styles {Ns}><Style Selector=\"Button.x\"><Setter Property=\"IsVisible\" Value=\"False\"/></Style></Styles>")));
        Assert.Single(Same("<Button Classes=\"y\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>",
            ("A/S.axaml", $"<Styles {Ns}><Style Selector=\"Button.x\"><Setter Property=\"IsVisible\" Value=\"False\"/></Style></Styles>")));
        Assert.Empty(Same("<Button x:Name=\"Go\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>",
            ("A/V.axaml.cs", "class V { void F() { Go.IsVisible = false; } }")));
    }

    [Fact]
    public void Radio_groups_are_separate() =>
        Assert.Empty(Same("<RadioButton GroupName=\"a\" Content=\"Yes\" IsChecked=\"{Binding A}\"/><RadioButton GroupName=\"b\" Content=\"Yes\" IsChecked=\"{Binding B}\"/>"));
}

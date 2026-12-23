using System.Text.RegularExpressions;
using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// Avalonia 的 focus-not-visible。真值在 <c>prototype/AvaloniaOracle/facts/avalonia-focus.txt</c>（第六輪，<c>--focus</c> 重量）：
/// 每一支探針焦點移進來前後，那一格的像素有沒有變（visible／none）。
/// 前半段拿凍結表對 <see cref="AvaloniaNames"/> 那兩張表、把 <c>Focus.cs</c> 的每一支探針原樣交給規則對答案，後半段是規則的門。
/// </summary>
public class AvaloniaFocusTests
{
    private const string Ns = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";
    private const string App = "<Application " + Ns + "><Application.Styles><FluentTheme/></Application.Styles></Application>";
    private const string Null = "FocusAdorner=\"{x:Null}\"";

    private static AuditResult Ava(string body, string app = App, params (string File, string Content)[] more)
    {
        using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl x:Class=\"A.V\" {Ns}><StackPanel>{body}</StackPanel></UserControl>");
        foreach (var (file, content) in more) f.Add(file, content);
        return f.Audit();
    }

    private static string Why(string body, string app = App, params (string File, string Content)[] more) => Kit.Why(Ava(body, app, more), Checks.Focus);

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static string[] Facts() => File.ReadAllLines(Root("prototype", "AvaloniaOracle", "facts", "avalonia-focus.txt"));

    private static string Seen(string id) => Assert.Single(Facts(), l => l.StartsWith($"focus|{id}|", StringComparison.Ordinal)).Split('|')[2];

    /// <summary><c>Focus.cs</c> 的探針（id、XAML），字串常數接起來的也還原。</summary>
    internal static List<(string Id, string Xaml)> Probes()
    {
        var src = File.ReadAllText(Root("prototype", "AvaloniaOracle", "Focus.cs"));
        var consts = Regex.Matches(src, @"private const string (?<n>\w+)\s*=\s*""(?<v>(?:[^""\\]|\\.)*)"";")
            .ToDictionary(m => m.Groups["n"].Value, m => Regex.Unescape(m.Groups["v"].Value), StringComparer.Ordinal);
        var probes = new List<(string, string)>();
        foreach (Match m in Regex.Matches(src, @"^\s*\(""(?<id>Fc_\w+)"", (?<x>.+)\),\s*$", RegexOptions.Multiline))
        {
            var xaml = string.Concat(Regex.Matches(m.Groups["x"].Value, @"""(?<s>(?:[^""\\]|\\.)*)""|\b(?<c>[A-Z]\w+)\b")
                .Select(p => p.Groups["s"].Success ? Regex.Unescape(p.Groups["s"].Value) : consts[p.Groups["c"].Value]));
            probes.Add((m.Groups["id"].Value, xaml));
        }
        return probes;
    }

    // ── 真值：凍結表 ──

    [Fact]
    public void The_oracle_saw_its_positive_control_and_every_probe_took_focus()
    {
        Assert.Contains("focus|Fc_Button|visible", Facts());
        Assert.Contains("focus|Fc_TabPressed|visible", Facts());   // 真的按 Tab 走進來的那一支，跟 Focus(Tab) 一樣
        // 沒聚焦、讀到一點點、介於中間的，都代表量測本身有問題，不是答案
        Assert.DoesNotContain(Facts(), l => l.StartsWith("error|", StringComparison.Ordinal) || l.StartsWith("absent|", StringComparison.Ordinal)
                                            || l.EndsWith("|nofocus", StringComparison.Ordinal) || l.EndsWith("|trace", StringComparison.Ordinal) || l.Contains("|faint=", StringComparison.Ordinal));
        Assert.Equal(Probes().Count, Facts().Count(l => l.StartsWith("focus|", StringComparison.Ordinal)));
    }

    [Fact]
    public void Nothing_written_means_visible_even_for_a_replaced_template_or_a_focusable_border()
    {
        foreach (var id in (string[])["Fc_Button", "Fc_TemplateButton", "Fc_ThemeButton", "Fc_Border", "Fc_Grid", "Fc_TextBlock",
                     "Fc_ContentControl", "Fc_UserControl", "Fc_TemplatedControl", "Fc_InheritNoAdorner", "Fc_CustomAdorner", "Fc_FocusVisibleStyle"])
            Assert.Equal("visible", Seen(id));
        Assert.Equal("none", Seen("Fc_TransparentAdorner"));
        Assert.Equal("none", Seen("Fc_StyleNoAdorner"));
        Assert.Equal("none", Seen("Fc_TemplateNoAdorner"));
    }

    [Fact]
    public void The_two_tables_are_what_turning_the_adorner_off_did()
    {
        foreach (var t in AvaloniaNames.FocusOffHides) Assert.Equal("none", Seen("Fc_NoAdorner" + t));
        foreach (var t in AvaloniaNames.FocusOwnLook) Assert.Equal("visible", Seen("Fc_NoAdorner" + t));
        // 反方向：量到的每一支 Fc_NoAdorner<型別> 都在其中一張表上
        foreach (var l in Facts().Where(l => l.StartsWith("focus|Fc_NoAdorner", StringComparison.Ordinal)))
        {
            var type = l.Split('|')[1]["Fc_NoAdorner".Length..];
            Assert.True(l.EndsWith("|none", StringComparison.Ordinal) ? AvaloniaNames.FocusOffHides.Contains(type) : AvaloniaNames.FocusOwnLook.Contains(type), l);
        }
    }

    /// <summary>每一支探針原樣交給規則：量到 none 的要報，量到 visible 的不能報。</summary>
    [Fact]
    public void Every_probe_agrees_with_the_oracle()
    {
        var classes = ("A/Probe.cs", "namespace A; public class ProbeUserControl : Avalonia.Controls.UserControl { } public class ProbeControl : Avalonia.Controls.Primitives.TemplatedControl { }");
        var reported = 0;
        foreach (var (id, xaml) in Probes())
        {
            var r = Ava(xaml.Replace("<o:", "<l:", StringComparison.Ordinal), App, classes);
            var hit = r.Findings.Any(f => f.Kind == Kinds.FocusNotVisible);
            if (Seen(id) == "visible") Assert.False(hit, $"{id} 量到看得見，規則卻報了");
            else
            {
                Assert.True(hit, $"{id} 量到看不見，規則沒報：{Kit.Why(r, Checks.Focus)}");
                reported++;
            }
        }
        Assert.True(reported >= 20, $"只有 {reported} 支看不見的探針被比到");
    }

    // ── 規則 ──

    [Fact]
    public void Turning_the_adorner_off_on_a_button_is_reported()
    {
        var r = Ava($"<Button {Null} Content=\"Save\"/>");
        var f = Assert.Single(r.Findings, x => x.Kind == Kinds.FocusNotVisible);
        Assert.Equal("<Button> has FocusAdorner=\"{x:Null}\", so keyboard focus is not visible", f.Message);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out var zh));
        Assert.Contains("看不到鍵盤焦點", zh, StringComparison.Ordinal);
    }

    [Fact]
    public void Not_written_or_replaced_with_a_visible_one_is_not_a_candidate()
    {
        Assert.Equal("", Why("<Button Content=\"Save\"/>"));
        Assert.Equal("", Why("<Button Content=\"x\"><Button.Template><ControlTemplate><Border/></ControlTemplate></Button.Template></Button>"));
        const string red = "<Button Content=\"x\"><Button.FocusAdorner><FocusAdornerTemplate><Border BorderBrush=\"Red\" BorderThickness=\"2\"/></FocusAdornerTemplate></Button.FocusAdorner></Button>";
        Assert.Equal("", Why(red));
        // imageglass 的寫法：資源給的筆刷、有粗細 → 換了另一個框，不是關掉
        Assert.Equal("", Why("<Button Content=\"x\"><Button.FocusAdorner><FocusAdornerTemplate><Border BorderBrush=\"{DynamicResource Ring}\" BorderThickness=\"2\"/></FocusAdornerTemplate></Button.FocusAdorner></Button>"));
    }

    [Fact]
    public void An_adorner_that_draws_nothing_is_reported()
    {
        const string clear = "<Button Content=\"x\"><Button.FocusAdorner><FocusAdornerTemplate><Border BorderBrush=\"Transparent\" BorderThickness=\"2\"/></FocusAdornerTemplate></Button.FocusAdorner></Button>";
        var f = Assert.Single(Ava(clear).Findings, x => x.Kind == Kinds.FocusNotVisible);
        Assert.Contains("a FocusAdorner that draws nothing", f.Message, StringComparison.Ordinal);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out _));
        // 框線有顏色、沒有粗細：Border 預設粗細是 0，畫不出來
        Assert.Equal("focus-not-visible", Why("<Button Content=\"x\"><Button.FocusAdorner><FocusAdornerTemplate><Border BorderBrush=\"Red\"/></FocusAdornerTemplate></Button.FocusAdorner></Button>"));
        // 讀不懂的範本（不是 Border）
        Assert.StartsWith("Blocked: the focus visual is set to something",
            Why("<Button Content=\"x\"><Button.FocusAdorner><FocusAdornerTemplate><Rectangle Stroke=\"Transparent\"/></FocusAdornerTemplate></Button.FocusAdorner></Button>"), StringComparison.Ordinal);
    }

    [Fact]
    public void Kinds_that_show_focus_themselves_pass_and_unmeasured_ones_are_blocked()
    {
        Assert.Equal("Pass: it shows focus by itself", Why($"<TextBox {Null}/>"));
        Assert.Equal("Pass: it shows focus by itself", Why($"<NumericUpDown {Null}/>"));
        Assert.StartsWith("Blocked: this kind has not been measured on Avalonia", Why($"<Expander {Null} Header=\"x\"/>"), StringComparison.Ordinal);
        Assert.StartsWith("Blocked: a control this tool does not know", Why($"<l:Unknown {Null}/>"), StringComparison.Ordinal);
    }

    [Fact]
    public void Only_what_can_take_focus_is_judged()
    {
        // Border 預設停不到 Tab（第五輪）：關掉焦點框沒有差別
        Assert.Equal("NotJudged: it cannot take keyboard focus", Why($"<Border {Null}/>"));
        Assert.Equal("focus-not-visible", Why($"<Border Focusable=\"True\" {Null} Width=\"40\" Height=\"40\"/>"));
        Assert.Equal("NotJudged: it cannot take keyboard focus", Why($"<Button IsEnabled=\"False\" {Null}/>"));
        Assert.Equal("NotJudged: it cannot take keyboard focus", Why($"<StackPanel IsVisible=\"False\"><Button {Null}/></StackPanel>"));
        Assert.Equal("NotJudged: it cannot take keyboard focus", Why($"<Button Focusable=\"False\" {Null}/>"));
        // 量到的：FocusAdorner 不往下傳，寫在容器上裡面的按鈕照樣看得見
        Assert.DoesNotContain(Ava($"<StackPanel {Null}><Button Content=\"x\"/></StackPanel>").Findings, x => x.Kind == Kinds.FocusNotVisible);
    }

    [Fact]
    public void A_project_class_follows_its_csharp_base()
    {
        var card = ("A/Card.cs", "namespace A; public class Card : Avalonia.Controls.ContentControl { }");
        Assert.Equal("focus-not-visible", Why($"<l:Card Focusable=\"True\" {Null}/>", App, card));
        Assert.Equal("NotJudged: it cannot take keyboard focus", Why($"<l:Card {Null}/>", App, card));
    }

    [Fact]
    public void A_style_around_the_element_is_reported_once_at_its_setter()
    {
        var styles = $"<StackPanel.Styles><Style Selector=\"Button\"><Setter Property=\"FocusAdorner\" Value=\"{{x:Null}}\"/></Style></StackPanel.Styles>";
        var r = Ava($"<StackPanel>{styles}<Button Content=\"a\"/><Button Content=\"b\"/></StackPanel>");
        var f = Assert.Single(r.Findings, x => x.Kind == Kinds.FocusNotVisible);
        Assert.Equal("The style 'Button' sets FocusAdorner=\"{x:Null}\" for <Button>, so keyboard focus is not visible", f.Message);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out _));
        Assert.Contains("NotJudged: the same style, reported once", Kit.Why(r, Checks.Focus), StringComparison.Ordinal);
        // 本地值贏過樣式
        Assert.DoesNotContain(Ava($"<StackPanel>{styles}<Button Content=\"a\"><Button.FocusAdorner><FocusAdornerTemplate><Border BorderBrush=\"Red\" BorderThickness=\"2\"/></FocusAdornerTemplate></Button.FocusAdorner></Button></StackPanel>").Findings,
            x => x.Kind == Kinds.FocusNotVisible);
    }

    [Fact]
    public void A_style_that_only_may_apply_is_not_judged()
    {
        const string may = "NotJudged: a style or control theme in this project may turn off its focus adorner";
        // 別的檔
        Assert.StartsWith(may, Why("<Button Content=\"a\"/>", App,
            ("A/S.axaml", $"<Styles {Ns}><Style Selector=\"Button\"><Setter Property=\"FocusAdorner\" Value=\"{{x:Null}}\"/></Style></Styles>")), StringComparison.Ordinal);
        // 帶 class、後代選擇器：Matches 只看最後一段，讀得比實際寬
        Assert.StartsWith(may, Why("<StackPanel><StackPanel.Styles><Style Selector=\"Button.flat\"><Setter Property=\"FocusAdorner\" Value=\"{x:Null}\"/></Style></StackPanel.Styles><Button Classes=\"flat\"/></StackPanel>"), StringComparison.Ordinal);
        Assert.StartsWith(may, Why("<StackPanel><StackPanel.Styles><Style Selector=\"Grid Button\"><Setter Property=\"FocusAdorner\" Value=\"{x:Null}\"/></Style></StackPanel.Styles><Button/></StackPanel>"), StringComparison.Ordinal);
        // 以型別為鍵的 ControlTheme
        Assert.StartsWith(may, Why("<Button/>", App,
            ("A/T.axaml", $"<ResourceDictionary {Ns}><ControlTheme x:Key=\"{{x:Type Button}}\" TargetType=\"Button\"><Setter Property=\"FocusAdorner\" Value=\"{{x:Null}}\"/></ControlTheme></ResourceDictionary>")), StringComparison.Ordinal);
        // 樣式換的是看得見的框：套不套得到都一樣，不是候選
        Assert.Equal("", Why("<Button/>", App,
            ("A/S.axaml", $"<Styles {Ns}><Style Selector=\"Button\"><Setter Property=\"FocusAdorner\"><FocusAdornerTemplate><Border BorderBrush=\"Red\" BorderThickness=\"2\"/></FocusAdornerTemplate></Setter></Style></Styles>")));
    }

    [Fact]
    public void Things_that_may_draw_focus_another_way_are_not_reported()
    {
        // 量到的：關掉之後用 :focus-visible 自己畫，看得見
        Assert.StartsWith("Blocked: a :focus style in this project may draw focus",
            Why($"<StackPanel><StackPanel.Styles><Style Selector=\"Button:focus-visible /template/ ContentPresenter\"><Setter Property=\"BorderBrush\" Value=\"Red\"/></Style></StackPanel.Styles><Button {Null}/></StackPanel>"), StringComparison.Ordinal);
        Assert.Equal("NotJudged: a focus handler may draw focus", Why($"<Button {Null} GotFocus=\"Glow\"/>"));
        var code = ("A/V.axaml.cs", "namespace A; public partial class V { void M() { Save.BorderBrush = null; } }");
        Assert.StartsWith("Blocked: the code-behind changes how it looks", Why($"<Button x:Name=\"Save\" {Null}/>", App, code), StringComparison.Ordinal);
        Assert.StartsWith("Blocked: the focus visual is set to something", Why("<Button FocusAdorner=\"{StaticResource NoRing}\"/>"), StringComparison.Ordinal);
    }

    [Fact]
    public void Templates_and_other_themes_are_not_guessed()
    {
        Assert.Equal("NotJudged: a template part",
            Why($"<Button><Button.Template><ControlTemplate><Button {Null}/></ControlTemplate></Button.Template></Button>"));
        const string semi = "<Application " + Ns + "><Application.Styles><StyleInclude Source=\"avares://Semi.Avalonia/Index.axaml\"/></Application.Styles></Application>";
        Assert.StartsWith("NotJudged: the App.axaml above it includes styles from outside the scanned files",
            Why($"<Button {Null}/>", semi), StringComparison.Ordinal);
        const string other = "<Application " + Ns + "><Application.Styles><ct:ContosoTheme xmlns:ct=\"clr-namespace:Contoso.Themes;assembly=Contoso\"/></Application.Styles></Application>";
        Assert.StartsWith("NotJudged: the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the focus visual",
            Why($"<Button {Null}/>", other), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_reason_this_rule_gives_has_a_chinese_translation()
    {
        var src = File.ReadAllText(Root("src", "XamlA11y.Core", "Rules", "AvaloniaFocusRule.cs"));
        var reasons = Regex.Matches(src, @"private const string \w*Hint\s*=\s*""(?<r>(?:[^""\\]|\\.){20,})""").Select(m => Regex.Unescape(m.Groups["r"].Value))
            .Concat(Regex.Matches(src, @"ctx\.(?:Pass|NotJudged|Blocked)\(Checks\.\w+, e, ""(?<r>[^""]{10,})""").Select(m => m.Groups["r"].Value))
            .Distinct(StringComparer.Ordinal).ToList();
        Assert.True(reasons.Count >= 12, $"只從原始碼抽到 {reasons.Count} 句理由，抽取式壞了");
        foreach (var r in reasons)
            Assert.True(XamlA11y.Core.Report.Zh.TryReason(r, out _), $"「{r}」沒有中文對應");
    }
}

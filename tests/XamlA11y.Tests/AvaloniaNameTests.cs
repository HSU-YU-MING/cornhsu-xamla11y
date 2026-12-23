using System.Text.RegularExpressions;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// Avalonia 的名稱判定。真值是 <c>prototype/AvaloniaOracle</c> 量到、凍在 <c>facts/avalonia-names.txt</c> 的那一份
/// （Avalonia 12.2.2、FluentTheme、headless，直接問 AutomationPeer）。
/// ⚠ 這裡最重要的一條是 <see cref="Every_probe_agrees_with_the_oracle"/>：它把 oracle 的每一支探針原樣交給規則，
/// 規則說「沒有名稱」的，oracle 必須也量到沒有；規則說「通過」的，oracle 必須量到有。
/// </summary>
public class AvaloniaNameTests
{
    private const string Ns = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
    private const string App = "<Application " + Ns + "><Application.Styles><FluentTheme/></Application.Styles></Application>";

    private static AuditResult Ava(string body, string app = App, params (string File, string Xaml)[] more)
    {
        var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl {Ns}>{body}</UserControl>");
        foreach (var (file, xaml) in more) f.Add(file, xaml);
        return f.Audit();
    }

    private static string Why(string body) => Kit.Why(Ava(body), Checks.ControlNames);

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    // ── 真值：探針原樣交給規則 ──

    private static readonly Regex Probe = new("""\("(?<id>P_\w+)",\s*(?<i>\$?)"(?<x>(?:[^"\\]|\\.)*)"\)""", RegexOptions.Compiled);

    internal static Dictionary<string, string> Probes()
    {
        var src = File.ReadAllText(Root("prototype", "AvaloniaOracle", "Probes.cs"));
        var icon = Regex.Match(src, """const string Icon = "(?<x>(?:[^"\\]|\\.)*)";""").Groups["x"].Value;
        Assert.NotEmpty(icon);
        return Probe.Matches(src).ToDictionary(
            m => m.Groups["id"].Value,
            // ⚠ 插值字串（$"…"）裡的 {{ }} 是跳脫過的大括號：不還原的話 {{Binding #L1}} 讀不懂，LabeledBy 那幾支會被擋著而沒比到
            m => m.Groups["i"].Value.Length == 0
                ? Regex.Unescape(m.Groups["x"].Value)
                : Regex.Unescape(m.Groups["x"].Value).Replace("{Icon}", Regex.Unescape(icon), StringComparison.Ordinal)
                    .Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal),
            StringComparer.Ordinal);
    }

    private static Dictionary<string, (string Name, string? Stop)> Facts(string? theme = null)
    {
        var lines = File.ReadAllLines(Root(["prototype", "AvaloniaOracle", "facts", .. theme is null ? Array.Empty<string>() : [theme], "avalonia-names.txt"]));
        var names = lines.Where(l => l.StartsWith("name|", StringComparison.Ordinal)).Select(l => l.Split('|'))
            .ToDictionary(p => p[1], p => p[3], StringComparer.Ordinal);
        var stops = lines.Where(l => l.StartsWith("stop|", StringComparison.Ordinal)).Select(l => l.Split('|'))
            .ToDictionary(p => p[1], p => p[4], StringComparer.Ordinal);
        return names.ToDictionary(n => n.Key, n => (n.Value, stops.GetValueOrDefault(n.Key)), StringComparer.Ordinal);
    }

    /// <summary>
    /// ⚠ 每一支探針：規則報「沒有名稱」→ oracle 量到的必須是空的；規則說通過 → oracle 量到的必須有字。
    /// 擋著的不算數（那是規則說「不知道」），但擋著的支數有上限，不然這一條可以靠全部擋著而永遠綠。
    /// ⚠ Expander、DatePicker、TimePicker 自己拿不到焦點，比的是 Tab 停的那一個（<c>stop|</c> 那幾列）。
    /// </summary>
    [Fact]
    public void Every_probe_agrees_with_the_oracle() => AgreesWithOracle(App, null, 117, 3);

    /// <summary>
    /// 探針原樣交給規則、套 <paramref name="app"/>，對 <c>facts/<paramref name="theme"/>/avalonia-names.txt</c>。
    /// SemiTheme 的 SplitButton 自己拿不到焦點，比的也是 Tab 停的那一個。
    /// </summary>
    internal static void AgreesWithOracle(string app, string? theme, int minAgreed, int maxBlocked)
    {
        var probes = Probes();
        var facts = Facts(theme);
        Assert.True(probes.Count >= 140, $"只從 Probes.cs 抽到 {probes.Count} 支探針，抽取式壞了");
        Assert.Equal(facts.Keys.Order(StringComparer.Ordinal), probes.Keys.Order(StringComparer.Ordinal));

        var agreed = 0;
        var blocked = new List<string>();
        var wrong = new List<string>();
        foreach (var (id, xaml) in probes)
        {
            var r = Ava(xaml, app);
            var j = r.Judgements.FirstOrDefault(j => Markup.NameOf(j.Element) == id);
            if (j is null) continue;   // 不是候選（TextBlock、Label…）
            var (own, stop) = facts[id];
            var focusStop = (j.Element.Name.LocalName is "Expander" or "DatePicker" or "TimePicker"
                             || theme == "semi" && AvaloniaNames.SemiNoFocus.Contains(j.Element.Name.LocalName)) && stop is not null;
            var named = (focusStop ? stop : own) != "-";
            var missing = j.Kind is { } k && k != Kinds.MeaninglessName;
            if (j.Verdict == Verdict.Pass || j.Kind == Kinds.MeaninglessName)
            {
                if (named) agreed++;
                else wrong.Add($"{id}: tool says named, oracle '-'");
            }
            else if (missing)
            {
                if (!named) agreed++;
                else wrong.Add($"{id}: tool says {j.Kind!.Slug}, oracle '{(focusStop ? stop : own)}'");
            }
            else blocked.Add($"{id}: {j.Reason}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.True(agreed >= minAgreed, $"只有 {agreed} 支探針真的被比到\n" + string.Join("\n", blocked));
        Assert.True(blocked.Count <= maxBlocked, $"{blocked.Count} 支擋著：\n" + string.Join("\n", blocked));
    }

    /// <summary>表上每一種「量過的」型別都真的有一支探針站在它上面，反方向也是。</summary>
    [Fact]
    public void Every_measured_type_has_a_probe_behind_it()
    {
        var probes = Probes();
        var probed = probes.SelectMany(p => System.Xml.Linq.XDocument.Parse($"<R {Ns}>{p.Value}</R>").Root!.Descendants()
                .Where(e => Markup.NameOf(e) == p.Key).Select(e => e.Name.LocalName))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var t in AvaloniaNames.Measured)
            Assert.True(probed.Contains(t), $"{t} 在表上，但沒有一支探針量過它");
    }

    // ── 量到的那幾件跟 WPF、WinUI 不一樣的事 ──

    [Theory]
    [InlineData("<Button><StackPanel><PathIcon Data=\"M0,0\"/><TextBlock Text=\"Save\"/></StackPanel></Button>", "Pass")]   // WinUI 是空的
    [InlineData("<Button><Border><Grid><TextBlock Text=\"Save\"/></Grid></Border></Button>", "Pass")]
    [InlineData("<Button><PathIcon Data=\"M0,0\"/></Button>", "missing-name")]
    [InlineData("<Button><TextBlock Text=\"\"/></Button>", "missing-name")]
    [InlineData("<Button><TextBox Text=\"Save\"/></Button>", "missing-name")]                                   // 量到：TextBox 的字不算
    [InlineData("<Button AutomationProperties.Name=\" \"><PathIcon Data=\"M0,0\"/></Button>", "missing-name")]  // 量到：只有空白 = 沒寫（WinUI 相反）
    [InlineData("<Button Content=\"{Binding Label}\"/>", "Blocked: the name comes from data at run time")]
    [InlineData("<Button><TextBlock Text=\"{Binding Label}\"/></Button>", "Blocked: the name comes from data at run time")]
    public void Button_content_is_read_deep(string body, string expected) => Assert.Equal(expected, Why(body));

    /// <summary>⚠ Label.Target 在 Avalonia 不給名稱（量過），訊息要講出來 —— 寫了它的人以為自己標好了。</summary>
    [Fact]
    public void A_label_target_does_not_name_a_textbox()
    {
        var r = Ava("<StackPanel><Label Content=\"Email\" Target=\"{Binding #Mail}\"/><TextBox Name=\"Mail\"/></StackPanel>");
        var f = Assert.Single(r.Findings);
        Assert.Equal("input-no-name", f.Kind.Slug);
        Assert.Contains("a Label's Target does not name it in Avalonia", f.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<StackPanel><TextBlock Name=\"L\" Text=\"Phone\"/><TextBox AutomationProperties.LabeledBy=\"{Binding #L}\"/></StackPanel>", "Pass")]
    [InlineData("<StackPanel><TextBlock Name=\"L\" Text=\"Phone\"/><TextBox AutomationProperties.LabeledBy=\"{Binding ElementName=L}\"/></StackPanel>", "Pass")]
    [InlineData("<StackPanel><Label Name=\"L\" Content=\"Phone\"/><TextBox AutomationProperties.LabeledBy=\"{Binding #L}\"/></StackPanel>", "Pass")]
    [InlineData("<StackPanel><TextBlock Name=\"L\" Text=\"\"/><Button AutomationProperties.LabeledBy=\"{Binding #L}\" Content=\"Save\"/></StackPanel>", "Pass")]   // 空的退回內容
    [InlineData("<TextBox AutomationProperties.LabeledBy=\"{Binding #Nope}\"/>", "Blocked: AutomationProperties.LabeledBy points at an element this tool cannot find")]
    public void Labeled_by_is_followed(string body, string expected) =>
        Assert.Equal(expected, Kit.Why(Ava(body), Checks.InputNames) is { Length: > 0 } s ? s : Kit.Why(Ava(body), Checks.ControlNames));

    /// <summary>
    /// ⚠ Expander 自己拿不到焦點，Tab 停在標題那顆切換鈕上（量過），那顆鈕念 Header 往下找到的字。
    /// 名稱只寫在 Expander 上的時候，那顆鈕是空的 —— 所以那一種擋著，不是通過。
    /// </summary>
    [Theory]
    [InlineData("<Expander Header=\"More\"/>", "Pass")]
    [InlineData("<Expander><Expander.Header><StackPanel><PathIcon Data=\"M0,0\"/><TextBlock Text=\"More\"/></StackPanel></Expander.Header></Expander>", "Pass")]
    [InlineData("<Expander/>", "missing-name")]
    [InlineData("<Expander AutomationProperties.Name=\"Details\"/>", "Blocked: the name is on the Expander, but keyboard focus stops on its header button, which stays unnamed; NVDA and Narrator speak the Expander's name when focus moves into it, but the button itself has no name")]
    public void An_expander_is_judged_by_its_header_button(string body, string expected) =>
        Assert.Equal(expected, Kit.Why(Ava(body), Checks.ControlNames));

    [Theory]
    [InlineData("<Menu><MenuItem Header=\"_Open\"/></Menu>", "Pass")]
    [InlineData("<Menu><MenuItem><MenuItem.Header><TextBlock Text=\"Open\"/></MenuItem.Header></MenuItem></Menu>", "missing-name")]   // 量到：只有字串算
    [InlineData("<Menu><MenuItem Header=\"-\"/></Menu>", "")]                                                                        // 分隔線不是候選
    public void A_menu_item_needs_a_text_header(string body, string expected) => Assert.Equal(expected, Kit.Why(Ava(body), Checks.ControlNames));

    [Theory]
    [InlineData("<TabControl><TabItem Header=\"General\"/></TabControl>", "Pass")]
    [InlineData("<TabControl><TabItem><TabItem.Header><Label Content=\"General\"/></TabItem.Header></TabItem></TabControl>", "Pass")]
    [InlineData("<TabControl><TabItem><TabItem.Header><StackPanel><TextBlock Text=\"General\"/></StackPanel></TabItem.Header></TabItem></TabControl>", "item-type-name")]
    [InlineData("<TabControl><TabItem Content=\"Body\"/></TabControl>", "Pass")]
    [InlineData("<TreeView><TreeViewItem Header=\"Folder\"/></TreeView>", "item-type-name")]                       // 量到：Header 不是名稱
    [InlineData("<TreeView><TreeViewItem AutomationProperties.Name=\"Folder\" Header=\"Folder\"/></TreeView>", "Pass")]
    public void Headered_items(string body, string expected) => Assert.Equal(expected, Kit.Why(Ava(body), Checks.ItemNames));

    [Theory]
    [InlineData("<ToggleSwitch Content=\"Wi-Fi\"/>", "Pass")]
    [InlineData("<ToggleSwitch OnContent=\"On\" OffContent=\"Off\"/>", "input-no-name")]   // WinUI 相反
    [InlineData("<TextBox Watermark=\"Search\"/>", "input-no-name")]
    [InlineData("<DatePicker/>", "Pass")]                                                  // Tab 停在框架自己的欄位鈕上，那幾顆有字
    [InlineData("<NumericUpDown/>", "input-no-name")]
    public void Inputs(string body, string expected) => Assert.Equal(expected, Kit.Why(Ava(body), Checks.InputNames));

    // ── 門 ──

    /// <summary>
    /// 名稱是 FluentTheme 底下量的：上面沒有 App.axaml、或 App 套別的主題，就不能拿那份答案講。
    /// ⚠ 是 NotJudged 不是 Blocked：專案不會為了這支工具換主題，進了可解析率的分母就是永遠開火的閘門。
    /// </summary>
    [Fact]
    public void The_theme_has_to_be_the_one_that_was_measured()
    {
        var none = new Folder().Add("Lib/V.axaml", $"<UserControl {Ns}><Button/></UserControl>").Audit();
        Assert.StartsWith("NotJudged: no App.axaml above it", Kit.Why(none, Checks.ControlNames), StringComparison.Ordinal);

        var semi = Ava("<Button/>", $"<Application {Ns}><Application.Styles><ct:ContosoTheme xmlns:ct=\"clr-namespace:Contoso.Themes;assembly=Contoso\"/></Application.Styles></Application>");
        Assert.StartsWith("NotJudged: the App.axaml above it applies a theme other than FluentTheme", Kit.Why(semi, Checks.ControlNames), StringComparison.Ordinal);

        var outside = Ava("<Button/>", $"<Application {Ns}><Application.Styles><FluentTheme/><StyleInclude Source=\"avares://Other/Styles.axaml\"/></Application.Styles></Application>");
        Assert.StartsWith("NotJudged: the App.axaml above it includes styles from outside", Kit.Why(outside, Checks.ControlNames), StringComparison.Ordinal);

        // 對照：同一份，套 FluentTheme 就照判
        Assert.Equal("missing-name", Kit.Why(Ava("<Button/>"), Checks.ControlNames));
    }

    /// <summary>名稱是從畫出來的樹找的，所以樣式改了內容、範本或名稱，答案就可能不一樣 —— 擋著。本地寫了的贏過樣式。</summary>
    [Theory]
    [InlineData("<Button/>", "<Style Selector=\"Button\"><Setter Property=\"Content\" Value=\"Hi\"/></Style>", "Blocked: a style or control theme in this project may change its content, template or name")]
    [InlineData("<Button Classes=\"x\"/>", "<Style Selector=\"Button.x\"><Setter Property=\"Template\" Value=\"{x:Null}\"/></Style>", "Blocked: a style or control theme in this project may change its content, template or name")]
    [InlineData("<Button/>", "<Style Selector=\"Button.x\"><Setter Property=\"Content\" Value=\"Hi\"/></Style>", "missing-name")]   // 沒有那個 class
    [InlineData("<Button Content=\"Save\"/>", "<Style Selector=\"Button\"><Setter Property=\"Content\" Value=\"Hi\"/></Style>", "Pass")]   // 本地值贏
    [InlineData("<Button/>", "<Style Selector=\"Button\"><Setter Property=\"Background\" Value=\"Red\"/></Style>", "missing-name")]  // 不碰名稱的不算
    [InlineData("<Button/>", "<Style Selector=\"Button /template/ ContentPresenter\"><Setter Property=\"Content\" Value=\"Hi\"/></Style>", "missing-name")]
    public void Styles_that_may_change_the_name_block_it(string body, string style, string expected)
    {
        var app = $"<Application {Ns} xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"><Application.Styles><FluentTheme/>{style}</Application.Styles></Application>";
        Assert.Equal(expected, Kit.Why(Ava(body, app.Replace(" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:x", " xmlns:x", StringComparison.Ordinal)), Checks.ControlNames));
    }

    /// <summary>
    /// ⚠ 巢狀樣式的 <c>^</c> 每一層都跟外層的選項相乘：八層各三個選項就是 3⁸ = 6561 條，
    /// 每一條還可以有好幾個 <c>^</c> 讓長度也翻倍 —— 幾 KB 的 XAML 就能讓展開跑不完（自動安全審查抓到的）。
    /// 超過上限就當成「什麼都可能選到」並擋著：沒有上限的話，這幾條展開成以 X／Y／Z 結尾的選擇器，
    /// 選不到 Button，於是會報 missing-name —— 所以這一條同時守「有上限」與「上限往保守那邊」。
    /// </summary>
    [Fact]
    public void A_selector_that_multiplies_past_the_cap_blocks_instead_of_expanding()
    {
        var style = "<Setter Property=\"Content\" Value=\"Hi\"/>";
        for (var i = 0; i < 8; i++) style = $"<Style Selector=\"^ X, ^ Y, ^ Z\">{style}</Style>";
        style = $"<Style Selector=\"UserControl\">{style}</Style>";
        var app = $"<Application {Ns}><Application.Styles><FluentTheme/>{style}</Application.Styles></Application>";
        Assert.Equal("Blocked: a style or control theme in this project may change its content, template or name",
            Kit.Why(Ava("<Button/>", app), Checks.ControlNames));
    }

    /// <summary>
    /// ⚠ 每一份都在單份上限以內，但很多份加起來超過總預算（20 份 × 約 20 萬字）—— 用完之後的那幾份要擋著，
    /// 不是照展開。沒有總預算的話全部展開成以 Q／R… 結尾的選擇器，選不到 Button，會報 missing-name。
    /// </summary>
    [Fact]
    public void Many_styles_under_the_cap_still_share_one_budget()
    {
        var styles = new System.Text.StringBuilder();
        for (var t = 0; t < 20; t++)
        {
            var outer = string.Join(", ", Enumerable.Range(0, 16).Select(i => $"UserControl.c{t}x{i}{new string('a', 190)}"));
            var inner = string.Join(", ", Enumerable.Range(0, 16).Select(i => $"^ ^ ^ ^ Q{i}"));
            styles.Append($"<Style Selector=\"{outer}\"><Style Selector=\"{inner}\"><Setter Property=\"Content\" Value=\"Hi\"/></Style></Style>");
        }
        var app = $"<Application {Ns}><Application.Styles><FluentTheme/>{styles}</Application.Styles></Application>";
        Assert.Equal("Blocked: a style or control theme in this project may change its content, template or name",
            Kit.Why(Ava("<Button/>", app), Checks.ControlNames));
    }

    /// <summary>上限以下照常展開：兩層各兩個選項（4 條）不擋不相干的元素。</summary>
    [Fact]
    public void A_small_nested_selector_still_expands_normally()
    {
        var style = "<Style Selector=\"UserControl\"><Style Selector=\"^ X, ^ Y\"><Style Selector=\"^ Z, ^ W\"><Setter Property=\"Content\" Value=\"Hi\"/></Style></Style></Style>";
        var app = $"<Application {Ns}><Application.Styles><FluentTheme/>{style}</Application.Styles></Application>";
        Assert.Equal("missing-name", Kit.Why(Ava("<Button/>", app), Checks.ControlNames));
    }

    [Fact]
    public void Its_own_theme_or_template_blocks_it() =>
        Assert.Equal("Blocked: it sets its own Theme or Template, which may draw different text",
            Kit.Why(Ava("<Button Theme=\"{StaticResource Mine}\" Content=\"Save\"/>"), Checks.ControlNames));

    /// <summary>設計器的預覽執行時不存在：不是候選，連分母都不進。</summary>
    [Fact]
    public void Design_previews_are_not_candidates() =>
        Assert.Empty(Ava("<Design.PreviewWith><Button/></Design.PreviewWith>").Judgements);

    [Fact]
    public void A_data_grid_is_not_measured_yet() =>
        Assert.Equal("Blocked: an Avalonia control no oracle probe has measured yet", Kit.Why(Ava("<DataGrid/>"), Checks.ListNames));

    /// <summary>⚠ 只有名稱那四組跑，而且 Avalonia 的檔照樣是外來檔（其餘幾組真的沒跑）。</summary>
    [Fact]
    public void Only_the_name_groups_run_and_the_file_stays_foreign()
    {
        var r = Ava("<StackPanel><Button/><Button Focusable=\"False\" PointerPressed=\"X\"/></StackPanel>");
        Assert.All(r.Judgements, j => Assert.Contains(j.Check, XamlA11y.Core.Rules.AvaloniaRules.Ran));
        Assert.Contains(("A/V.axaml", "Avalonia"), r.Foreign);
        Assert.Contains("A/V.axaml", r.AvaloniaNamed);
        Assert.Empty(r.NamesOnly);
    }

    /// <summary>⚠ 規則吐的每一句理由與提示都要有中文。直接從原始碼抽，不手列（WinUI 那邊手列過，抓不到新加的）。</summary>
    [Fact]
    public void Every_reason_this_rule_gives_has_a_chinese_translation()
    {
        var src = File.ReadAllText(Root("src", "XamlA11y.Core", "Rules", "AvaloniaNameRule.cs"));
        var reasons = Regex.Matches(src, @"private const string \w*Hint\s*=\s*(?:\r?\n\s*)?""(?<r>[^""]{20,})""")
            .Select(m => m.Groups["r"].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Assert.True(reasons.Count >= 25, $"只從原始碼抽到 {reasons.Count} 句理由，抽取式壞了");
        foreach (var r in reasons)
            Assert.True(XamlA11y.Core.Report.Zh.TryReason(r, out _), $"「{r}」沒有中文對應");
    }

    /// <summary>訊息裡的提示也要翻得到（中文報告走整句的樣式）。</summary>
    [Fact]
    public void A_missing_name_with_a_hint_reads_in_chinese()
    {
        var f = Assert.Single(Ava("<Expander/>").Findings);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out var zh), "這句沒進 Zh，中文模式會印英文");
        Assert.Contains("標題按鈕", zh, StringComparison.Ordinal);
        Assert.DoesNotContain("keyboard focus", zh, StringComparison.Ordinal);
    }
}

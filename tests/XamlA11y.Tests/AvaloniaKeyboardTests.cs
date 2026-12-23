using System.Text.RegularExpressions;
using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// Avalonia 的鍵盤三組：mouse-only、not-in-tab-order、silent-tab-stop。
/// 真值在 <c>prototype/AvaloniaOracle/facts/avalonia-keys.txt</c>（第五輪，<c>--keys</c> 重量）：
/// <c>tab|</c> 真的按 Tab 停在哪、<c>view|</c> 在不在自動化樹上（IsControlElement）、<c>act|</c> 按 Enter／空白鍵滑鼠的處理器跑幾次。
/// 前半段拿凍結表逐列對 <see cref="AvaloniaNames"/> 那幾張表，後半段是規則。
/// </summary>
public class AvaloniaKeyboardTests
{
    private const string Ns = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";
    private const string App = "<Application " + Ns + "><Application.Styles><FluentTheme/></Application.Styles></Application>";

    private static AuditResult Ava(string body, string app = App, params (string File, string Content)[] more)
    {
        using var f = new Folder().Add("A/App.axaml", app).Add("A/V.axaml", $"<UserControl x:Class=\"A.V\" {Ns}><StackPanel>{body}</StackPanel></UserControl>");
        foreach (var (file, content) in more) f.Add(file, content);
        return f.Audit();
    }

    private static string Why(string check, string body, string app = App, params (string File, string Content)[] more) =>
        Kit.Why(Ava(body, app, more), check);

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static string[] Facts() => File.ReadAllLines(Root("prototype", "AvaloniaOracle", "facts", "avalonia-keys.txt"));

    /// <summary>tab| 列裡真的停到的探針（含 in:探針:零件 的那個探針）。</summary>
    private static HashSet<string> Stopped() =>
        [.. Facts().Where(l => l.StartsWith("tab|", StringComparison.Ordinal) && !l.StartsWith("tab|end", StringComparison.Ordinal))
            .Select(l => l.Split('|')[2]).Select(w => w.StartsWith("in:", StringComparison.Ordinal) ? w.Split(':')[1] : w)];

    private static string View(string id) => Assert.Single(Facts(), l => l.StartsWith($"view|{id}|", StringComparison.Ordinal));

    private static string Probe(string type) => type == "TemplatedControl" ? "Kt_Control" : "Kt_" + type;

    // ── 真值：凍結表對那幾張表 ──

    [Fact]
    public void The_oracle_walked_the_whole_row_and_its_positive_control_clicked()
    {
        Assert.Contains("tab|end|reached Kt_End", Facts());
        Assert.Contains("act|Ka_Button|enter|tapped=0|pointer=0|click=1", Facts());
        Assert.Contains("act|Ka_Button|space|tapped=0|pointer=0|click=1", Facts());
        Assert.DoesNotContain(Facts(), l => l.StartsWith("error|", StringComparison.Ordinal) || l.StartsWith("absent|", StringComparison.Ordinal));
    }

    [Fact]
    public void Tab_stops_are_what_the_oracle_stopped_on()
    {
        var stopped = Stopped();
        foreach (var t in AvaloniaNames.TabStops) Assert.True(stopped.Contains(Probe(t)), $"{t} 在 TabStops，但 Tab 沒停到 {Probe(t)}");
        foreach (var t in AvaloniaNames.NotTabStops)
        {
            Assert.Contains(Facts(), l => l.StartsWith($"view|{Probe(t)}|", StringComparison.Ordinal));
            Assert.False(stopped.Contains(Probe(t)), $"{t} 在 NotTabStops，但 Tab 停到了 {Probe(t)}");
        }
    }

    [Fact]
    public void Focusable_makes_a_tab_stop_and_label_also_needs_is_tab_stop()
    {
        var stopped = Stopped();
        foreach (var t in AvaloniaNames.FocusableStops) Assert.True(stopped.Contains(Probe(t) + "Focusable"), $"{t} 寫 Focusable 應該停得到");
        Assert.DoesNotContain("Kt_LabelFocusable", stopped);
        Assert.Contains("Kt_LabelFocusableTabStop", stopped);
        Assert.DoesNotContain("Kt_BorderTabStopOnly", stopped);
    }

    /// <summary>兩個方向都釘：SilentStops 裡的停得到而不在樹上，FocusableStops 裡其餘的停得到而且在樹上。</summary>
    [Fact]
    public void Silent_stops_are_exactly_the_focusable_kinds_outside_the_tree()
    {
        foreach (var t in AvaloniaNames.FocusableStops)
        {
            var expected = AvaloniaNames.SilentStops.Contains(t) ? "ctrl=False|focus=True" : "ctrl=True|focus=True";
            Assert.EndsWith(expected, View(Probe(t) + "Focusable"), StringComparison.Ordinal);
        }
        Assert.Subset(AvaloniaNames.FocusableStops, AvaloniaNames.SilentStops);
    }

    [Fact]
    public void A_name_does_not_put_it_in_the_tree_but_accessibility_view_does()
    {
        Assert.EndsWith("ctrl=False|focus=True", View("Kt_ContentControlFocusableNamed"), StringComparison.Ordinal);
        Assert.EndsWith("ctrl=False|focus=True", View("Kt_BorderFocusableNamed"), StringComparison.Ordinal);
        Assert.EndsWith("ctrl=True|focus=True", View("Kt_ContentControlFocusableView"), StringComparison.Ordinal);
        Assert.EndsWith("ctrl=True|focus=True", View("Kt_BorderFocusableView"), StringComparison.Ordinal);
        Assert.EndsWith("ctrl=False|focus=True", View("Kt_OwnContentFocusable"), StringComparison.Ordinal);
    }

    [Fact]
    public void Enter_and_space_do_not_tap_the_kinds_that_say_so()
    {
        foreach (var t in AvaloniaNames.KeysDoNotTap)
            foreach (var key in (string[])["enter", "space"])
                Assert.Contains($"act|{(t == "TemplatedControl" ? "Ka_Control" : "Ka_" + t)}Focusable|{key}|tapped=0|pointer=0|click=0", Facts());
    }

    [Fact]
    public void Is_tab_stop_false_skips_the_measured_kinds_but_not_the_ones_with_inner_stops()
    {
        var stopped = Stopped();
        foreach (var t in AvaloniaNames.TabStopFalseMeasured)
            foreach (var probe in (string[])["Kt_NoTab", "Kt_KbNoTab", "Kt_NotFocusable"])
            {
                Assert.Contains(Facts(), l => l.StartsWith($"view|{probe}{t}|", StringComparison.Ordinal));
                Assert.DoesNotContain(probe + t, stopped);
            }
        Assert.Contains("Kt_NoTabNumericUpDown", stopped);
        Assert.Contains("Kt_NoTabListBox", stopped);
    }

    [Fact]
    public void Access_keys_and_hot_keys_press_what_the_tables_say()
    {
        var probes = new Dictionary<string, string>
        {
            ["Button"] = "Ka_Access",
            ["ToggleButton"] = "Ka_AccessToggle",
            ["CheckBox"] = "Ka_AccessCheck",
            ["RadioButton"] = "Ka_AccessRadio",
            ["HyperlinkButton"] = "Ka_AccessHyperlink",
            ["RepeatButton"] = "Ka_AccessRepeat",
        };
        foreach (var (type, id) in probes)
        {
            var held = Assert.Single(Facts(), l => l.StartsWith($"act|{id}|", StringComparison.Ordinal) && l.Contains("-held|", StringComparison.Ordinal));
            Assert.Equal(AvaloniaNames.AccessKeyWorks.Contains(type), held.EndsWith("click=1", StringComparison.Ordinal));
        }
        Assert.Contains("act|Ka_AccessNotFocusable|alt-z-held|tapped=0|pointer=0|click=1", Facts());
        Assert.Contains("act|Ka_HotKeyNotFocusable|ctrl-k|tapped=0|pointer=0|click=1", Facts());
    }

    // ── mouse-only ──

    [Fact]
    public void A_clickable_border_is_mouse_only()
    {
        var r = Ava("<Border PointerPressed=\"Go\" Width=\"40\" Height=\"40\"/>");
        var f = Assert.Single(r.Findings, x => x.Kind == Kinds.MouseOnly);
        Assert.Contains("cannot reach it", f.Message, StringComparison.Ordinal);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out _));
    }

    [Fact]
    public void A_focusable_border_can_only_be_focused()
    {
        var r = Ava("<Border Focusable=\"True\" Tapped=\"Go\"/>");
        var f = Assert.Single(r.Findings, x => x.Kind == Kinds.MouseOnly);
        Assert.Contains("can only focus it", f.Message, StringComparison.Ordinal);
        // 同一個元素不再報一次停到了沒聲音
        Assert.DoesNotContain(r.Findings, x => x.Kind == Kinds.SilentTabStop);
    }

    /// <summary>量到的：Label 只寫 Focusable 停不到（Kt_LabelFocusable 不在 tab| 列），還要 IsTabStop="True"。</summary>
    [Fact]
    public void A_label_needs_is_tab_stop_as_well_as_focusable()
    {
        static string Message(string body) => Assert.Single(Ava(body).Findings, x => x.Kind == Kinds.MouseOnly).Message;
        Assert.EndsWith("cannot reach it", Message("<Label Focusable=\"True\" Tapped=\"Go\" Content=\"x\"/>"), StringComparison.Ordinal);
        Assert.EndsWith("can only focus it, not activate it", Message("<Label Focusable=\"True\" IsTabStop=\"True\" Tapped=\"Go\" Content=\"x\"/>"), StringComparison.Ordinal);
    }

    [Fact]
    public void Real_controls_and_author_intent_are_left_alone()
    {
        Assert.Equal("", Why(Checks.Mouse, "<Button PointerPressed=\"Go\" Content=\"Go\"/>"));
        Assert.StartsWith("NotJudged: a container", Why(Checks.Mouse, "<Border PointerPressed=\"Go\"><Button Content=\"x\"/></Border>"), StringComparison.Ordinal);
        Assert.StartsWith("NotJudged: has its own keyboard handler", Why(Checks.Mouse, "<Border Focusable=\"True\" KeyDown=\"K\" PointerPressed=\"Go\"/>"), StringComparison.Ordinal);
        Assert.StartsWith("NotJudged: a control in the same file", Why(Checks.Mouse, "<Border Tapped=\"Go\"/><Button Click=\"Go\" Content=\"x\"/>"), StringComparison.Ordinal);
        Assert.StartsWith("NotJudged: looks like a drag", Why(Checks.Mouse, "<Border PointerPressed=\"Go\" PointerMoved=\"M\"/>"), StringComparison.Ordinal);
        Assert.StartsWith("NotJudged: inside a list item template",
            Why(Checks.Mouse, "<ListBox><ListBox.ItemTemplate><DataTemplate><Border Tapped=\"Go\"/></DataTemplate></ListBox.ItemTemplate></ListBox>"), StringComparison.Ordinal);
    }

    [Fact]
    public void Unmeasured_kinds_and_other_themes_are_not_guessed()
    {
        Assert.StartsWith("Blocked: this kind has not been measured", Why(Checks.Mouse, "<SelectableTextBlock Tapped=\"Go\" Text=\"x\"/>"), StringComparison.Ordinal);
        // 停得到，但 Enter 對它做什麼沒量過
        Assert.StartsWith("Blocked: this kind has not been measured", Why(Checks.Mouse, "<Rectangle Focusable=\"True\" Tapped=\"Go\"/>"), StringComparison.Ordinal);
        Assert.Equal("mouse-only", Why(Checks.Mouse, "<DockPanel PointerPressed=\"Go\"/>"));
        const string semi = "<Application " + Ns + "><Application.Styles><StyleInclude Source=\"avares://Semi.Avalonia/Index.axaml\"/></Application.Styles></Application>";
        // 樣式從範圍外引進來的講那一句（以前講成「別的主題」，坑 144 那一句的另一半）
        Assert.StartsWith("NotJudged: the App.axaml above it includes styles from outside the scanned files",
            Why(Checks.Mouse, "<Border PointerPressed=\"Go\"/>", semi), StringComparison.Ordinal);
        const string other = "<Application " + Ns + "><Application.Styles><ct:ContosoTheme xmlns:ct=\"clr-namespace:Contoso.Themes;assembly=Contoso\"/></Application.Styles></Application>";
        Assert.StartsWith("NotJudged: the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the keyboard",
            Why(Checks.Mouse, "<Border PointerPressed=\"Go\"/>", other), StringComparison.Ordinal);
        Assert.StartsWith("NotJudged: a style or control theme",
            Why(Checks.Mouse, "<Border Classes=\"card\" PointerPressed=\"Go\"/>", App,
                ("A/S.axaml", $"<Styles {Ns}><Style Selector=\"Border.card\"><Setter Property=\"Focusable\" Value=\"True\"/></Style></Styles>")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_project_class_follows_its_csharp_base()
    {
        var cs = ("A/Card.cs", "namespace A; public class Card : Avalonia.Controls.ContentControl { }");
        Assert.Equal("mouse-only", Why(Checks.Mouse, "<l:Card PointerPressed=\"Go\"/>", App, cs));
        // 不認得的（第三方函式庫）
        Assert.StartsWith("Blocked: a control this tool does not know", Why(Checks.Mouse, "<l:Unknown PointerPressed=\"Go\"/>"), StringComparison.Ordinal);
        // 包著專案自己的 UserControl：容器
        var panel = ("A/Pane.cs", "namespace A; public class Pane : Avalonia.Controls.UserControl { }");
        Assert.StartsWith("NotJudged: a container", Why(Checks.Mouse, "<Border PointerPressed=\"Go\"><l:Pane/></Border>", App, panel), StringComparison.Ordinal);
    }

    // ── not-in-tab-order ──

    [Fact]
    public void Is_tab_stop_false_on_a_measured_kind_is_reported()
    {
        var f = Assert.Single(Ava("<Button IsTabStop=\"False\" Content=\"Go\"/>").Findings, x => x.Kind == Kinds.NotInTabOrder);
        Assert.Equal("<Button> has IsTabStop=\"False\", so Tab never reaches it", f.Message);
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<Button Focusable=\"False\" Content=\"Go\"/>"));
        var kb = Assert.Single(Ava("<CheckBox KeyboardNavigation.IsTabStop=\"False\" Content=\"Go\"/>").Findings, x => x.Kind == Kinds.NotInTabOrder);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(kb.Message, out var zh));
        Assert.Contains("KeyboardNavigation.IsTabStop", zh, StringComparison.Ordinal);
        Assert.Equal("Pass", Why(Checks.TabOrder, "<Button IsTabStop=\"True\" Content=\"Go\"/>"));
    }

    [Fact]
    public void Inner_stops_unmeasured_switches_and_keyboard_entries()
    {
        // NumericUpDown、ListBox 裡面照樣停：不是候選
        Assert.Equal("", Why(Checks.TabOrder, "<NumericUpDown IsTabStop=\"False\"/><ListBox IsTabStop=\"False\"/>"));
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<Slider Focusable=\"False\"/><ToggleSwitch KeyboardNavigation.IsTabStop=\"False\"/>").Split(',').Distinct().Single());
        Assert.Equal("Pass: it has an access key", Why(Checks.TabOrder, "<Button IsTabStop=\"False\" Content=\"_Save\"/>"));
        // ⚠ RepeatButton 的存取鍵按不下去（量到的）
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<RepeatButton IsTabStop=\"False\" Content=\"_More\"/>"));
        Assert.Equal("not-in-tab-order", Why(Checks.TabOrder, "<Button IsTabStop=\"False\" Content=\"__Save\"/>"));
        Assert.Equal("Pass: it has a keyboard shortcut (HotKey)", Why(Checks.TabOrder, "<Button IsTabStop=\"False\" HotKey=\"Ctrl+S\" Content=\"Go\"/>"));
        Assert.StartsWith("NotJudged: it has a HotKey", Why(Checks.TabOrder, "<ToggleButton IsTabStop=\"False\" HotKey=\"Ctrl+B\" Content=\"B\"/>"), StringComparison.Ordinal);
        Assert.StartsWith("Pass: a key binding",
            Why(Checks.TabOrder, "<Button IsTabStop=\"False\" Command=\"{Binding Save}\" Content=\"Go\"/><Border><Border.KeyBindings><KeyBinding Gesture=\"Ctrl+S\" Command=\"{Binding Save}\"/></Border.KeyBindings></Border>"),
            StringComparison.Ordinal);
        Assert.StartsWith("NotJudged: IsDefault", Why(Checks.TabOrder, "<Button IsTabStop=\"False\" IsDefault=\"True\" Content=\"Go\"/>"), StringComparison.Ordinal);
        // 停用的本來就停不到（imageglass 的唯讀摘要那種寫法）
        Assert.Equal("", Why(Checks.TabOrder, "<CheckBox Focusable=\"False\" IsEnabled=\"False\" Content=\"x\"/><StackPanel IsVisible=\"False\"><Button IsTabStop=\"False\" Content=\"y\"/></StackPanel>"));
    }

    // ── silent-tab-stop ──

    [Fact]
    public void A_focusable_border_says_nothing_even_with_a_name()
    {
        var f = Assert.Single(Ava("<Border Focusable=\"True\" AutomationProperties.Name=\"Card\"/>").Findings, x => x.Kind == Kinds.SilentTabStop);
        Assert.EndsWith("; its AutomationProperties.Name does not change that", f.Message, StringComparison.Ordinal);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out _));
        Assert.Equal("silent-tab-stop", Why(Checks.SilentStops, "<ContentControl Focusable=\"True\" Content=\"x\"/>"));
    }

    [Fact]
    public void What_is_in_the_tree_or_not_a_stop_is_not_a_candidate()
    {
        Assert.Equal("Pass: AutomationProperties.AccessibilityView=\"Control\" puts it in the automation tree",
            Why(Checks.SilentStops, "<Border Focusable=\"True\" AutomationProperties.AccessibilityView=\"Control\"/>"));
        Assert.Equal("", Why(Checks.SilentStops, "<UserControl Focusable=\"True\"/><TextBlock Focusable=\"True\" Text=\"t\"/><Image Focusable=\"True\"/>"));
        Assert.Equal("", Why(Checks.SilentStops, "<Border Focusable=\"True\" IsTabStop=\"False\"/><Border IsTabStop=\"True\"/><Border/>"));
        Assert.Equal("", Why(Checks.SilentStops, "<Border Focusable=\"True\" IsVisible=\"False\"/>"));
        Assert.StartsWith("NotJudged: inside a container that limits Tab",
            Why(Checks.SilentStops, "<StackPanel KeyboardNavigation.TabNavigation=\"Once\"><Grid Focusable=\"True\"/></StackPanel>"), StringComparison.Ordinal);
        Assert.StartsWith("NotJudged: AutomationProperties.AccessibilityView is set",
            Why(Checks.SilentStops, "<Border Focusable=\"True\" AutomationProperties.AccessibilityView=\"Raw\"/>"), StringComparison.Ordinal);
        Assert.StartsWith("NotJudged: a style or control theme",
            Why(Checks.SilentStops, "<Border Classes=\"c\" Focusable=\"True\"/>", App,
                ("A/S.axaml", $"<Styles {Ns}><Style Selector=\"Border.c\"><Setter Property=\"AutomationProperties.AccessibilityView\" Value=\"Control\"/></Style></Styles>")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_project_class_is_reported_once_unless_it_has_its_own_peer()
    {
        var tile = ("A/Tile.cs", "namespace A; public class Tile : Avalonia.Controls.Primitives.TemplatedControl { }");
        var r = Ava("<l:Tile Focusable=\"True\"/><l:Tile Focusable=\"True\"/>", App, tile);
        var f = Assert.Single(r.Findings, x => x.Kind == Kinds.SilentTabStop);
        Assert.Contains("(it derives from TemplatedControl)", f.Message, StringComparison.Ordinal);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out _));
        var peer = ("A/Tile.cs", "namespace A; public class Tile : Avalonia.Controls.Primitives.TemplatedControl { protected override AutomationPeer OnCreateAutomationPeer() => null!; }");
        Assert.DoesNotContain(Ava("<l:Tile Focusable=\"True\"/>", App, peer).Findings, x => x.Kind == Kinds.SilentTabStop);
    }

    [Fact]
    public void Every_reason_this_rule_gives_has_a_chinese_translation()
    {
        var src = File.ReadAllText(Root("src", "XamlA11y.Core", "Rules", "AvaloniaKeyboardRule.cs"));
        var reasons = Regex.Matches(src, @"private const string \w*Hint\s*=\s*""(?<r>(?:[^""\\]|\\.){20,})""").Select(m => Regex.Unescape(m.Groups["r"].Value))
            .Concat(Regex.Matches(src, @"ctx\.(?:Pass|NotJudged|Blocked)\(Checks\.\w+, e, ""(?<r>[^""]{10,})""").Select(m => m.Groups["r"].Value))
            .Distinct(StringComparer.Ordinal).ToList();
        Assert.True(reasons.Count >= 25, $"只從原始碼抽到 {reasons.Count} 句理由，抽取式壞了");
        foreach (var r in reasons)
            Assert.True(XamlA11y.Core.Report.Zh.TryReason(r, out _), $"「{r}」沒有中文對應");
    }
}

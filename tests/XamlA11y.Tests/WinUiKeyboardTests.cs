using XamlA11y.Core.Analysis;

namespace XamlA11y.Tests;

/// <summary>
/// WinUI 的鍵盤三組（<c>WinUiKeyboardRule</c>）。每一條判斷背後是第九輪量到的哪一列，寫在測試旁邊；
/// 表本身跟真值的對帳在 <see cref="WinUiTableTests.The_keyboard_tables_match_the_tab_walk"/>。
/// </summary>
public class WinUiKeyboardTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                              "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";

    private static AuditResult WinUi(string body, string code = "")
    {
        var f = new Folder().Add("U/Page.xaml", $"<Page {Ns}><StackPanel>{body}</StackPanel></Page>");
        if (code.Length > 0) f.Add("U/Code.cs", code);
        return f.Audit();
    }

    private static string[] Kinds(AuditResult r, string check) =>
        [.. r.Findings.Where(f => f.Kind.Check == check).Select(f => f.Kind.Slug)];

    private static string? Reason(AuditResult r, string check) => r.Judgements.Single(j => j.Check == check).Reason;

    // ───────── mouse-only ─────────

    /// <summary>
    /// ⚠ code-behind 的門在 WinUI 上要真的開得了。第九輪的版本讀不到 WinUI 檔的 <c>.xaml.cs</c>（`CodeBehind` 只找 WPF 的檔），
    /// 所以這一條在當時會紅 —— 程式碼裡處理了按鍵，規則照樣報只能用滑鼠。
    /// </summary>
    [Fact]
    public void The_code_behind_gate_opens_on_winui_files()
    {
        var f = new Folder().Add("U/Page.xaml", $"<Page {Ns}><StackPanel><Border x:Name=\"Card\" Tapped=\"Go\" Width=\"40\" Height=\"40\"/></StackPanel></Page>")
            .Add("U/Page.xaml.cs", "class P { void F() { Card.KeyDown += (s, e) => { }; } }");
        var r = f.Audit();
        Assert.DoesNotContain(r.Findings, x => x.Kind.Slug == "mouse-only");
        Assert.Equal("the code-behind handles keys for it", Reason(r, Checks.Mouse));
    }

    /// <summary>Border 不是 Control，Tab 停不到（P_KbBorder 不在 tab| 列裡）。</summary>
    [Fact]
    public void A_tapped_border_cannot_be_reached()
    {
        var r = WinUi("<Border Tapped=\"Go\" Width=\"40\" Height=\"40\"/>");
        var f = Assert.Single(r.Findings, x => x.Kind.Slug == "mouse-only");
        Assert.Contains("the keyboard cannot reach it", f.Message, StringComparison.Ordinal);
    }

    /// <summary>ContentControl 停得到（tab|07），但 Enter／空白鍵不觸發 Tapped（act|P_KbActContentControl 全是 0）。</summary>
    [Fact]
    public void A_tapped_content_control_can_be_focused_but_not_activated()
    {
        var f = Assert.Single(WinUi("<ContentControl Tapped=\"Go\" AutomationProperties.Name=\"卡片\" Content=\"x\"/>").Findings, x => x.Kind.Slug == "mouse-only");
        Assert.Contains("can only focus it, not activate it", f.Message, StringComparison.Ordinal);
    }

    /// <summary>⚠ UserControl 預設停不到（跟 WPF 不一樣）；明寫 IsTabStop="True" 才停（P_KbUserControlTab）。</summary>
    [Fact]
    public void A_user_control_needs_is_tab_stop_before_it_can_be_focused()
    {
        Assert.Contains("cannot reach it", Assert.Single(WinUi("<UserControl Tapped=\"Go\"/>").Findings).Message, StringComparison.Ordinal);
        Assert.Contains("can only focus it", WinUi("<UserControl Tapped=\"Go\" IsTabStop=\"True\" AutomationProperties.Name=\"卡\"/>").Findings
            .Single(x => x.Kind.Slug == "mouse-only").Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_real_control_with_a_tap_handler_is_not_a_candidate()
    {
        var r = WinUi("<Button Tapped=\"Go\" Content=\"a\"/><CheckBox PointerPressed=\"Go\" Content=\"b\"/>");
        Assert.Empty(Kinds(r, Checks.Mouse));
        Assert.DoesNotContain(r.Judgements, j => j.Check == Checks.Mouse);
    }

    /// <summary>不進 Tab 也按得到：存取鍵（act|P_KbAccessKey|alt-q|click=1）與快速鍵（act|P_KbAccel|ctrl-j|click=1）。</summary>
    [Theory]
    [InlineData("<Border Tapped=\"Go\" AccessKey=\"G\"/>")]
    [InlineData("<Border Tapped=\"Go\"><Border.KeyboardAccelerators><KeyboardAccelerator Key=\"G\" Modifiers=\"Control\"/></Border.KeyboardAccelerators></Border>")]
    public void An_access_key_or_accelerator_is_a_keyboard_path(string xaml)
    {
        var r = WinUi(xaml);
        Assert.Empty(Kinds(r, Checks.Mouse));
        Assert.Equal("has its own keyboard handler (which keys it handles is not visible)", Reason(r, Checks.Mouse));
    }

    /// <summary>⚠ 鍵盤事件只有停得到才收得到：Border 上的 KeyDown 收不到任何鍵，所以不算鍵盤入口。</summary>
    [Fact]
    public void A_key_handler_counts_only_where_focus_can_go()
    {
        Assert.Single(WinUi("<Border Tapped=\"Go\" KeyDown=\"K\"/>").Findings, x => x.Kind.Slug == "mouse-only");
        Assert.Empty(Kinds(WinUi("<ContentControl Tapped=\"Go\" KeyDown=\"K\" AutomationProperties.Name=\"卡\"/>"), Checks.Mouse));
    }

    [Theory]
    [InlineData("<Border Tapped=\"Go\"><Button Content=\"a\"/></Border>", "a container around real controls")]
    [InlineData("<Border Tapped=\"Go\" PointerMoved=\"M\"/>", "looks like a drag gesture (it also handles mouse movement)")]
    [InlineData("<Button Click=\"Go\" Content=\"a\"/><Border Tapped=\"Go\"/>", "a control in the same file that the keyboard reaches has the same action")]
    [InlineData("<ListView><ListView.ItemTemplate><DataTemplate><Border Tapped=\"Go\"/></DataTemplate></ListView.ItemTemplate></ListView>", "inside a list item template (the list may handle Enter or Space)")]
    public void What_the_author_meant_is_not_judged(string xaml, string reason)
    {
        var r = WinUi(xaml);
        Assert.Empty(Kinds(r, Checks.Mouse));
        Assert.Equal(reason, Reason(r, Checks.Mouse));
    }

    /// <summary>表上沒有的型別不判：第九輪沒量過它停不停得到。</summary>
    [Fact]
    public void A_type_the_keyboard_round_never_measured_is_blocked()
    {
        var r = WinUi("<SwipeControl Tapped=\"Go\"/>");
        Assert.Empty(Kinds(r, Checks.Mouse));
        Assert.Equal("this kind has not been measured on WinUI", Reason(r, Checks.Mouse));
    }

    // ───────── not-in-tab-order ─────────

    [Fact]
    public void Is_tab_stop_false_takes_a_control_out_of_the_tab_order()
    {
        var f = Assert.Single(WinUi("<CheckBox IsTabStop=\"False\" Content=\"a\"/>").Findings);
        Assert.Equal("not-in-tab-order", f.Kind.Slug);
        Assert.Equal("<CheckBox> has IsTabStop=\"False\", so Tab never reaches it", f.Message);
    }

    [Theory]
    [InlineData("<Button IsTabStop=\"False\" AccessKey=\"Q\" Content=\"a\"/>", "it has an access key")]
    [InlineData("<Button IsTabStop=\"False\" Content=\"a\"><Button.KeyboardAccelerators><KeyboardAccelerator Key=\"J\" Modifiers=\"Control\"/></Button.KeyboardAccelerators></Button>", "it has a keyboard accelerator")]
    [InlineData("<Button IsTabStop=\"True\" Content=\"a\"/>", null)]
    public void Another_way_in_passes(string xaml, string? reason)
    {
        var r = WinUi(xaml);
        Assert.Empty(Kinds(r, Checks.TabOrder));
        var j = r.Judgements.Single(x => x.Check == Checks.TabOrder);
        Assert.Equal(Verdict.Pass, j.Verdict);
        Assert.Equal(reason, j.Reason);
    }

    [Fact]
    public void A_control_without_is_tab_stop_is_not_counted_as_checked()
    {
        Assert.DoesNotContain(WinUi("<Button Content=\"a\"/>").Judgements, j => j.Check == Checks.TabOrder);
    }

    /// <summary>IsTabStop="False" 只對量過的型別判（TabStopFalseMeasured）。</summary>
    [Fact]
    public void Is_tab_stop_false_on_an_unmeasured_type_is_not_a_candidate()
    {
        Assert.DoesNotContain(WinUi("<NumberBox IsTabStop=\"False\" Header=\"n\"/>").Judgements, j => j.Check == Checks.TabOrder);
    }

    // ───────── silent-tab-stop ─────────

    /// <summary>ContentControl 停得到（tab|07）而且不在 UIA 樹上（peer|P_KbContentControl|absent）。</summary>
    [Fact]
    public void A_content_control_is_a_silent_tab_stop()
    {
        var f = Assert.Single(WinUi("<ContentControl Content=\"x\"/>").Findings);
        Assert.Equal("silent-tab-stop", f.Kind.Slug);
    }

    /// <summary>⚠⚠ 跟 WPF 相反：WinUI 上明寫 Name 就進樹（P_KbNamedContentControl 量到 Group）。</summary>
    [Fact]
    public void A_name_puts_a_content_control_in_the_tree_on_winui()
    {
        var r = WinUi("<ContentControl AutomationProperties.Name=\"卡片\" Content=\"x\"/>");
        Assert.Empty(r.Findings);
        Assert.Equal("AutomationProperties.Name puts it in the UI Automation tree", Reason(r, Checks.SilentStops));
    }

    [Fact]
    public void A_user_control_is_silent_only_once_it_takes_a_tab_stop()
    {
        Assert.Empty(WinUi("<UserControl/>").Findings);
        Assert.Equal("silent-tab-stop", Assert.Single(WinUi("<UserControl IsTabStop=\"True\"/>").Findings).Kind.Slug);
    }

    [Theory]
    [InlineData("<ContentControl IsTabStop=\"False\" Content=\"x\"/>")]
    [InlineData("<ContentControl IsEnabled=\"False\" Content=\"x\"/>")]
    [InlineData("<ContentControl Visibility=\"Collapsed\" Content=\"x\"/>")]
    public void Out_of_reach_is_not_silent(string xaml) => Assert.Empty(WinUi(xaml).Findings);

    /// <summary>專案自己的類別：報一次、報在類別上（跟 WPF 那一支同一個形狀）。</summary>
    [Fact]
    public void An_own_control_class_is_reported_once()
    {
        var r = WinUi("<l:Card/><l:Card/>", "namespace A; public class Card : Microsoft.UI.Xaml.Controls.Control { }");
        var f = Assert.Single(r.Findings);
        Assert.Equal("silent-tab-stop", f.Kind.Slug);
        Assert.Contains("derives from Control", f.Message, StringComparison.Ordinal);
    }

    /// <summary>類別自己換了 AutomationPeer：它有節點，不是候選。</summary>
    [Fact]
    public void An_own_class_with_its_own_peer_is_not_silent()
    {
        Assert.Empty(WinUi("<l:Card/>", "namespace A; public class Card : Microsoft.UI.Xaml.Controls.Control { protected override object OnCreateAutomationPeer() => null; }").Findings);
    }
    // ───────── 語料抓到的四道門 ─────────

    /// <summary>
    /// ⚠ powertoys 的 TransientSurface：隱含樣式只寫 BasedOn，IsTabStop=False 在具名的那一份。
    /// WinUI 的檔不進 WPF 的樣式索引，第一版因此完全沒看樣式 —— 報成停得到卻沒聲音。
    /// </summary>
    [Fact]
    public void An_implicit_style_that_only_points_at_another_one_is_followed()
    {
        const string styles =
            "<StackPanel.Resources>" +
            "<Style BasedOn=\"{StaticResource BaseCard}\" TargetType=\"l:Card\"/>" +
            "<Style x:Key=\"BaseCard\" TargetType=\"l:Card\"><Setter Property=\"IsTabStop\" Value=\"False\"/></Style>" +
            "</StackPanel.Resources>";
        const string code = "namespace A; public class Card : Microsoft.UI.Xaml.Controls.ContentControl { }";
        Assert.Empty(WinUi(styles + "<l:Card/>", code).Findings);
        // 對照：拿掉那一行 Setter 就會報
        Assert.Single(WinUi(styles.Replace("<Setter Property=\"IsTabStop\" Value=\"False\"/>", "", StringComparison.Ordinal) + "<l:Card/>", code).Findings);
    }

    [Fact]
    public void A_named_style_that_sets_is_tab_stop_is_read()
    {
        const string styles = "<StackPanel.Resources><Style x:Key=\"Quiet\" TargetType=\"ContentControl\">" +
                              "<Style.Setters><Setter Property=\"IsTabStop\" Value=\"False\"/></Style.Setters></Style></StackPanel.Resources>";
        Assert.Empty(WinUi(styles + "<ContentControl Style=\"{StaticResource Quiet}\" Content=\"x\"/>").Findings);
    }

    /// <summary>具名樣式在專案外（系統主題、函式庫）：它有沒有設 IsTabStop 看不到，不判。</summary>
    [Fact]
    public void A_style_outside_the_project_is_not_judged()
    {
        var r = WinUi("<ContentControl Style=\"{StaticResource SomeThemeStyle}\" Content=\"x\"/>");
        Assert.Empty(r.Findings);
        Assert.Equal("its style is outside the project", Reason(r, Checks.SilentStops));
    }

    /// <summary>⚠ 範本裡 VisualState 的 Setter 不是樣式自己的 Setter，不能拿來當 IsTabStop 的答案。</summary>
    [Fact]
    public void A_setter_inside_the_template_is_not_the_style_s_own()
    {
        const string styles = "<StackPanel.Resources><Style TargetType=\"l:Card\"><Setter Property=\"Template\"><Setter.Value>" +
                              "<ControlTemplate TargetType=\"l:Card\"><Grid><VisualStateManager.VisualStateGroups><VisualStateGroup><VisualState>" +
                              "<VisualState.Setters><Setter Property=\"IsTabStop\" Value=\"False\"/></VisualState.Setters>" +
                              "</VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></Grid></ControlTemplate>" +
                              "</Setter.Value></Setter></Style></StackPanel.Resources>";
        Assert.Single(WinUi(styles + "<l:Card/>", "namespace A; public class Card : Microsoft.UI.Xaml.Controls.Control { }").Findings);
    }

    /// <summary>⚠ powertoys 的 IconBox：建構式裡寫 IsTabStop = false。</summary>
    [Fact]
    public void An_own_class_whose_code_sets_is_tab_stop_is_not_judged()
    {
        var r = WinUi("<l:Card/>", "namespace A; public class Card : Microsoft.UI.Xaml.Controls.ContentControl { public Card() { IsTabStop = false; } }");
        Assert.Empty(r.Findings);
        Assert.Equal("the code sets whether it can take focus", Reason(r, Checks.SilentStops));
    }

    /// <summary>
    /// ⚠ powertoys ShortcutGuide：「點外面就關閉」的 Grid 包著專案自己的面板（Esc 在 code-behind 處理）。
    /// 第一版只認框架型別，報成只能用滑鼠。
    /// </summary>
    [Fact]
    public void A_container_around_the_project_s_own_controls_is_not_judged()
    {
        var r = WinUi("<Grid PointerPressed=\"Close\"><l:Pane/></Grid>", "namespace A; public class Pane : Microsoft.UI.Xaml.Controls.UserControl { }");
        Assert.Empty(Kinds(r, Checks.Mouse));
        Assert.Equal("a container around real controls", Reason(r, Checks.Mouse));
    }

    /// <summary>
    /// ⚠ 包著真的控制項的 ContentControl **還是**多一個沒聲音的停留點（P_KbCcTemplate：tab|11 停在它自己，
    /// tab|12 才進到範本裡的按鈕）。語料上 powertoys AdvancedPastePage 的 8 筆就是這個形狀。
    /// </summary>
    [Fact]
    public void A_content_control_around_real_controls_still_takes_its_own_stop()
    {
        var f = Assert.Single(WinUi("<ContentControl><ContentControl.ContentTemplate><DataTemplate><ToggleSwitch/></DataTemplate></ContentControl.ContentTemplate></ContentControl>")
            .Findings, x => x.Kind.Slug == "silent-tab-stop");
        Assert.StartsWith("<ContentControl> takes a Tab stop", f.Message, StringComparison.Ordinal);
    }

    /// <summary>同一個元素已經是只能用滑鼠，就不再報一次沒聲音。</summary>
    [Fact]
    public void A_mouse_only_element_is_not_reported_twice()
    {
        Assert.Equal(["mouse-only"], WinUi("<ContentControl Tapped=\"Go\" Content=\"x\"/>").Findings.Select(f => f.Kind.Slug));
    }
}

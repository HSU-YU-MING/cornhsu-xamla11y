using XamlA11y.Core.Analysis;

namespace XamlA11y.Tests;

/// <summary>
/// WinUI 的 focus-not-visible（<c>WinUiFocusRule</c>）。每一條背後是第十輪量到的哪一列，寫在測試旁邊；
/// 表本身跟真值的對帳在 <see cref="WinUiTableTests.Every_focus_row_is_what_the_focus_tables_say"/>。
/// </summary>
public class WinUiFocusTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                              "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";

    /// <param name="code">寫成 <c>Page.xaml.cs</c>（CodeSets 讀的是那一份）；<paramref name="classes"/> 是別的 .cs（自己的控制項類別）。</param>
    private static AuditResult WinUi(string body, string resources = "", string code = "", string classes = "")
    {
        var f = new Folder().Add("U/Page.xaml", $"<Page {Ns}><Page.Resources>{resources}</Page.Resources><StackPanel>{body}</StackPanel></Page>");
        if (code.Length > 0) f.Add("U/Page.xaml.cs", code);
        if (classes.Length > 0) f.Add("U/Classes.cs", classes);
        return f.Audit();
    }

    private static Finding[] Focus(AuditResult r) => [.. r.Findings.Where(f => f.Kind.Slug == "focus-not-visible")];

    private static Judgement[] Judged(AuditResult r) => [.. r.Judgements.Where(j => j.Check == Checks.Focus)];

    /// <summary>focus|P_FcButtonNoSys|none、P_FcCheckBoxNoSys、P_FcSliderNoSys…：關掉系統焦點框就一個像素都不變。</summary>
    [Theory]
    [InlineData("Button"), InlineData("CheckBox"), InlineData("Slider"), InlineData("ToggleSwitch"), InlineData("RadioButton"),
     InlineData("HyperlinkButton"), InlineData("RepeatButton"), InlineData("AppBarButton")]
    public void Turning_the_system_focus_visual_off_hides_focus(string type)
    {
        var f = Assert.Single(Focus(WinUi($"<{type} UseSystemFocusVisuals=\"False\" Content=\"a\"/>")));
        Assert.Equal($"<{type}> has UseSystemFocusVisuals=\"False\", so keyboard focus is not visible", f.Message);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out _), "這句沒進 Zh，中文模式會印英文");
    }

    /// <summary>focus|P_FcTextBoxNoSys|visible、P_FcComboBoxNoSys、P_FcPasswordBoxNoSys：它們自己就看得出焦點。</summary>
    [Theory]
    [InlineData("TextBox"), InlineData("PasswordBox"), InlineData("ComboBox")]
    public void Inputs_show_focus_by_themselves(string type)
    {
        var r = WinUi($"<{type} UseSystemFocusVisuals=\"False\"/>");
        Assert.Empty(Focus(r));
        Assert.Equal("it shows focus by itself", Assert.Single(Judged(r)).Reason);
    }

    /// <summary>focus|P_FcButtonPrimaryClear|none、P_FcLightPrimaryThin|none、P_FcDarkPrimaryThin|none。</summary>
    [Fact]
    public void A_transparent_or_zero_outer_ring_hides_focus()
    {
        Assert.Equal("<Button> has a transparent FocusVisualPrimaryBrush, so keyboard focus is not visible",
            Assert.Single(Focus(WinUi("<Button FocusVisualPrimaryBrush=\"Transparent\" Content=\"a\"/>"))).Message);
        Assert.Single(Focus(WinUi("<CheckBox FocusVisualPrimaryBrush=\"#00FFFFFF\" Content=\"a\"/>")));
        var thin = Assert.Single(Focus(WinUi("<RadioButton FocusVisualPrimaryThickness=\"0\" Content=\"a\"/>")));
        Assert.Equal("<RadioButton> has FocusVisualPrimaryThickness=\"0\", so keyboard focus is not visible", thin.Message);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(thin.Message, out _), "這句沒進 Zh");
        Assert.Single(Focus(WinUi("<Button FocusVisualPrimaryThickness=\"0,0,0,0\" Content=\"a\"/>")));
        // ToggleSwitch 量到 trace（8 個像素）：算看不見
        Assert.Single(Focus(WinUi("<ToggleSwitch FocusVisualPrimaryThickness=\"0\"/>")));
    }

    /// <summary>⚠ 只動內圈照樣看得見（P_FcLightSecondaryClear、P_FcDarkSecondaryClear 都是 visible）。</summary>
    [Fact]
    public void Only_the_inner_ring_does_not_hide_focus()
    {
        var r = WinUi("<Button FocusVisualSecondaryBrush=\"Transparent\" FocusVisualSecondaryThickness=\"0\" Content=\"a\"/>");
        Assert.Empty(Focus(r));
        // 內圈不是這條規則的開關：沒寫外圈與 UseSystemFocusVisuals 的元素連候選都不是
        Assert.Empty(Judged(r));
        // 外圈寫了顏色、內圈透明：候選，而且通過（變異驗過：把內圈也當成開關，這一行會紅）
        var both = WinUi("<Button FocusVisualPrimaryBrush=\"Red\" FocusVisualSecondaryBrush=\"Transparent\" Content=\"a\"/>");
        Assert.Empty(Focus(both));
        Assert.Equal(Verdict.Pass, Assert.Single(Judged(both)).Verdict);
    }

    /// <summary>
    /// ⚠⚠ 跟 WPF 直覺相反：**換掉範本不會讓焦點框消失**（P_FcButtonTemplate、P_FcButtonKeyedStyle、P_FcToggleImplicit 都是 visible）。
    /// 所以換範本的元素連候選都不是，不要為了「保守」把它擋起來。
    /// </summary>
    [Fact]
    public void Replacing_the_template_does_not_hide_focus()
    {
        var r = WinUi("<Button Template=\"{StaticResource T}\" Content=\"a\"/>",
            "<ControlTemplate x:Key=\"T\" TargetType=\"Button\"><Border><ContentPresenter/></Border></ControlTemplate>");
        Assert.Empty(Focus(r));
        Assert.Empty(Judged(r));
    }

    [Fact]
    public void Leaving_it_on_passes_and_unset_is_not_a_candidate()
    {
        // True 就是系統預設：跟沒寫一樣，不是候選（抄系統樣式抄來的那一行，坑 26）
        Assert.Empty(Judged(WinUi("<Button UseSystemFocusVisuals=\"True\" Content=\"a\"/>")));
        // 外圈寫了、而且不是透明：判過了，通過
        Assert.Equal(Verdict.Pass, Assert.Single(Judged(WinUi("<Button FocusVisualPrimaryBrush=\"Red\" Content=\"a\"/>"))).Verdict);
        Assert.Empty(Judged(WinUi("<Button Content=\"a\"/><CheckBox Content=\"b\"/>")));
    }

    /// <summary>
    /// 系統主題的資源當值：<c>UseSystemFocusVisuals</c> 是 True（P_FcButtonSysResource 看得見），
    /// ⚠ <c>IsApplicationFocusVisualKindReveal</c> 是 **False**（P_FcButtonRevealResource 看不見）—— 抄 Reveal 樣式抄來的那一行等於關掉焦點框。
    /// 專案自己定義了同名的鍵就不是系統的值。
    /// </summary>
    [Fact]
    public void The_system_theme_resources_are_read_as_measured()
    {
        // 系統的預設值 = 沒人改：連候選都不是（不然抄系統樣式的專案會被灌一大堆 Pass，坑 26）
        Assert.Empty(Judged(WinUi("<Button UseSystemFocusVisuals=\"{StaticResource UseSystemFocusVisuals}\" Content=\"a\"/>")));
        Assert.Single(Focus(WinUi("<Button UseSystemFocusVisuals=\"{ThemeResource IsApplicationFocusVisualKindReveal}\" Content=\"a\"/>")));
        // TextBox 自己看得出焦點：Reveal 那一行在它身上沒事（powertoys cmdpal 的 TextBox 樣式就是這個形狀）
        Assert.Empty(Focus(WinUi("<TextBox UseSystemFocusVisuals=\"{ThemeResource IsApplicationFocusVisualKindReveal}\"/>")));
        // 專案自己定義了：不知道它是什麼
        Assert.Equal(Verdict.Blocked, Assert.Single(Judged(WinUi("<Button UseSystemFocusVisuals=\"{StaticResource UseSystemFocusVisuals}\" Content=\"a\"/>",
            "<x:Boolean x:Key=\"UseSystemFocusVisuals\">False</x:Boolean>"))).Verdict);
    }


    /// <summary>樣式關掉的：報在那個 Setter，而且只報一次（修的地方只有一個，跟 WPF 那支同一條設計）。</summary>
    [Fact]
    public void A_style_that_turns_it_off_is_reported_once_at_the_setter()
    {
        var r = WinUi("<Button Style=\"{StaticResource S}\" Content=\"a\"/><Button Style=\"{StaticResource S}\" Content=\"b\"/>",
            "<Style x:Key=\"S\" TargetType=\"Button\"><Setter Property=\"UseSystemFocusVisuals\" Value=\"False\"/></Style>");
        var f = Assert.Single(Focus(r));
        Assert.Equal("Setter", f.Element);
        Assert.Equal("The style 'S' sets UseSystemFocusVisuals=\"False\" for <Button>, so keyboard focus is not visible", f.Message);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(f.Message, out _), "這句沒進 Zh");
        Assert.Contains(Judged(r), j => j.Reason == "the same style, reported once");
    }

    /// <summary>隱含樣式只寫 BasedOn、Setter 在具名的那一份（鍵盤那支語料上踩過的形狀，坑 130）。</summary>
    [Fact]
    public void An_implicit_style_is_followed_through_based_on()
    {
        var r = WinUi("<CheckBox Content=\"a\"/>",
            "<Style x:Key=\"Base\" TargetType=\"CheckBox\"><Setter Property=\"UseSystemFocusVisuals\" Value=\"False\"/></Style>"
            + "<Style TargetType=\"CheckBox\" BasedOn=\"{StaticResource Base}\"/>");
        Assert.Contains("'Base'", Assert.Single(Focus(r)).Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 範本裡有 Focused 狀態：框架會不會切到那個狀態沒量過（P_FcControlStates 只證明自己的 Control 不會），所以不知道。
    /// </summary>
    [Fact]
    public void A_template_with_a_focused_state_is_unknown()
    {
        var r = WinUi("<Button UseSystemFocusVisuals=\"False\" Template=\"{StaticResource T}\" Content=\"a\"/>",
            "<ControlTemplate x:Key=\"T\" TargetType=\"Button\"><Border><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"FocusStates\">"
            + "<VisualState x:Name=\"Focused\"/></VisualStateGroup></VisualStateManager.VisualStateGroups><ContentPresenter/></Border></ControlTemplate>");
        Assert.Empty(Focus(r));
        Assert.Equal(Verdict.Blocked, Assert.Single(Judged(r)).Verdict);
    }

    [Fact]
    public void The_gates_that_make_it_not_judged()
    {
        // 停不到 Tab
        Assert.Equal("it cannot take keyboard focus", Assert.Single(Judged(WinUi("<Button UseSystemFocusVisuals=\"False\" IsTabStop=\"False\" Content=\"a\"/>"))).Reason);
        // 範本零件
        Assert.Equal("a template part", Assert.Single(Judged(WinUi("",
            "<ControlTemplate x:Key=\"T\" TargetType=\"l:X\"><Button UseSystemFocusVisuals=\"False\"/></ControlTemplate>"))).Reason);
        // 焦點處理器
        Assert.Equal("a focus handler may draw focus", Assert.Single(Judged(WinUi("<Button UseSystemFocusVisuals=\"False\" GotFocus=\"F\" Content=\"a\"/>"))).Reason);
        // 讀不出來
        Assert.Equal(Verdict.Blocked, Assert.Single(Judged(WinUi("<Button UseSystemFocusVisuals=\"{x:Bind Off}\" Content=\"a\"/>"))).Verdict);
        // 沒量過的型別
        Assert.Equal("this kind has not been measured on WinUI", Assert.Single(Judged(WinUi("<ListView UseSystemFocusVisuals=\"False\"/>"))).Reason);
    }

    /// <summary>程式碼也許改了它的樣子：不知道。</summary>
    [Fact]
    public void Code_that_changes_its_look_makes_it_unknown()
    {
        var r = WinUi("<Button x:Name=\"Go\" UseSystemFocusVisuals=\"False\" Content=\"a\"/>", code: "class P { void F() { Go.BorderBrush = null; } }");
        Assert.Empty(Focus(r));
        Assert.Equal("the code-behind changes how it looks", Assert.Single(Judged(r)).Reason);
    }

    /// <summary>
    /// 自己的 Control 子類別預設也看不見（P_FcControl），但**不在這裡判** —— 真的自訂控制項幾乎都在程式碼裡切 Focused 狀態。
    /// </summary>
    [Fact]
    public void Own_controls_are_not_judged_by_their_default()
    {
        Assert.Empty(Judged(WinUi("<l:Card IsTabStop=\"True\"/>", classes: "namespace A { class Card : Microsoft.UI.Xaml.Controls.Control { } }")));
    }

    /// <summary>mc:Ignorable 的前綴：這個平台上沒有那個元素（nugetpe 的 Uno 專案用 todo:、macos: 這樣寫）。</summary>
    [Fact]
    public void An_ignorable_element_is_not_there()
    {
        var f = new Folder().Add("U/Page.xaml", $"<Page {Ns} xmlns:mc=\"http://schemas.openxmlformats.org/markup-compatibility/2006\" xmlns:todo=\"what\" mc:Ignorable=\"todo\">"
            + "<StackPanel><todo:Button UseSystemFocusVisuals=\"False\"/></StackPanel></Page>");
        Assert.Empty(Judged(f.Audit()));
    }

    /// <summary>ContentControl 預設就沒有焦點框（P_FcContentControl 是 none）：關掉它沒有差別，不判（powertoys 的 FocusSink）。</summary>
    [Fact]
    public void A_content_control_turning_it_off_changes_nothing()
    {
        Assert.Equal("it never shows a focus visual by itself, so turning it off changes nothing",
            Assert.Single(Judged(WinUi("<ContentControl IsTabStop=\"True\" UseSystemFocusVisuals=\"False\"/>"))).Reason);
    }

    /// <summary>WPF 的檔不會跑這支（那邊是 FocusVisualStyle，FocusRule 管）。</summary>
    [Fact]
    public void Wpf_files_do_not_run_this_rule()
    {
        var r = Kit.Audit("<Button UseSystemFocusVisuals=\"False\" Content=\"a\"/>");
        Assert.Empty(Focus(r));
    }

    /// <summary>
    /// ⚠ 第九輪的鍵盤規則有五句理由沒進 Zh（`this kind has not been measured on WinUI` 等），
    /// 中文模式會印英文 —— 跟 PR #59 名稱規則那一次同一種漏。理由直接從原始碼抽，加了新理由忘了翻譯會自己紅。
    /// </summary>
    [Theory]
    [InlineData("WinUiKeyboardRule.cs", 15)]
    [InlineData("WinUiFocusRule.cs", 8)]
    public void Every_reason_the_rule_gives_has_a_chinese_translation(string file, int atLeast)
    {
        var src = File.ReadAllText(Path.Combine(ActionContractTests.RepoRoot(), "src", "XamlA11y.Core", "Rules", file));
        var reasons = System.Text.RegularExpressions.Regex.Matches(src, @"ctx\.(?:Blocked|NotJudged|Pass)\([^;]*?""(?<r>[a-zA-Z][^""]{8,})""")
            .Select(m => m.Groups["r"].Value).Distinct(StringComparer.Ordinal).ToList();
        // 抽不到就是正規表示式壞了：空的結果長得跟乾淨的結果一樣
        Assert.True(reasons.Count >= atLeast, $"只從 {file} 抽到 {reasons.Count} 句理由，抽取式壞了");
        foreach (var r in reasons)
            Assert.True(XamlA11y.Core.Report.Zh.TryReason(r, out _), $"{file}：「{r}」沒有中文對應");
    }
}

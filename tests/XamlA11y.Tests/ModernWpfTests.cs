using XamlA11y.Core.Analysis;
using XamlA11y.Core.Rules;

namespace XamlA11y.Tests;

/// <summary>
/// ModernWpf（ModernWpfUI 0.9.6）：每一條都對到 <c>prototype/UiaOracle/facts/themes.txt</c> 的 <c>modernwpf</c> 那一組，
/// 在真的 WPF 視窗、套著 ModernWpf 的佈景量的（<c>uiaoracle check-themes</c>，0 WRONG）。
/// </summary>
public sealed class ModernWpfTests
{
    private const string Ns = "xmlns:ui=\"http://schemas.modernwpf.com/2019\"";

    private static AuditResult Audit(string body, string version = "0.9.6")
    {
        using var p = new Folder().Add("Main.xaml", Kit.WindowNs(Ns, body, ""));
        if (version.Length > 0) p.Add("App.csproj", $"<Project><ItemGroup><PackageReference Include=\"ModernWpfUI\" Version=\"{version}\"/></ItemGroup></Project>");
        return p.Audit();
    }

    private static string Verdict(string body) => Kit.Verdicts(Audit(body), "control-names");

    [Theory]
    // 有 Header：名稱是「Header 目前那一邊」（量到 "Dark Off"、"Dark Light"）
    [InlineData("<ui:ToggleSwitch Header=\"Dark\"/>", "Pass")]
    [InlineData("<ui:ToggleSwitch Header=\"Dark\" OffContent=\"Light\"/>", "Pass")]
    // 沒有 Header：關著是 OffContent（bililive 那 21 個就是這樣把標籤寫在兩邊）
    [InlineData("<ui:ToggleSwitch OnContent=\"Lights on\" OffContent=\"Lights off\"/>", "Pass")]
    // ⚠ 開著是 OnContent：只寫了 OffContent 的話，開著那一邊是 ModernWpf 自己的「On」
    [InlineData("<ui:ToggleSwitch IsOn=\"True\" OnContent=\"Lights on\"/>", "Pass")]
    [InlineData("<ui:ToggleSwitch IsOn=\"True\" OffContent=\"Lights off\"/>", "Blocked")]
    // 什麼都沒寫：名稱是它自己的「Off」—— 只講狀態、而且是在地化的字，不下判斷
    [InlineData("<ui:ToggleSwitch/>", "Blocked")]
    // IsOn 是綁定：兩邊一樣才知道顯示的是什麼
    [InlineData("<ui:ToggleSwitch IsOn=\"{Binding On}\" OnContent=\"Wrap\" OffContent=\"Wrap\"/>", "Pass")]
    [InlineData("<ui:ToggleSwitch IsOn=\"{Binding On}\" OnContent=\"On\" OffContent=\"Off\"/>", "Blocked")]
    public void A_toggle_switch_is_named_by_its_header_or_the_side_showing(string body, string verdict) =>
        Assert.Equal(verdict, Verdict(body));

    [Fact]
    public void A_toggle_switch_with_no_header_and_no_side_is_not_reported_as_missing()
    {
        var r = Audit("<ui:ToggleSwitch/>");
        Assert.Empty(r.Findings);
        Assert.Empty(r.UnknownControls);
    }

    [Theory]
    // ⚠ 跟 WinUI 不一樣：ModernWpf 的 Label 不是名稱，在 CommandBar 裡也不是（量到 ∅）
    [InlineData("<ui:AppBarButton Label=\"Save\" Icon=\"Save\"/>", "missing-name")]
    [InlineData("<ui:CommandBar><ui:AppBarButton Label=\"Save\" Icon=\"Save\"/></ui:CommandBar>", "missing-name")]
    [InlineData("<ui:AppBarToggleButton Label=\"Bold\" Icon=\"Bold\"/>", "missing-name")]
    [InlineData("<ui:AppBarButton Content=\"Save\"/>", "Pass")]
    [InlineData("<ui:HyperlinkButton Content=\"Docs\"/>", "Pass")]
    [InlineData("<ui:DropDownButton Content=\"More\"/>", "Pass")]
    [InlineData("<ui:SplitButton Content=\"More\"/>", "Pass")]
    // 圖示照圖片算，不是「不認得的控制項」
    [InlineData("<Button><ui:FontIcon Glyph=\"&#xE74E;\"/></Button>", "missing-name")]
    [InlineData("<Button><ui:SymbolIcon Symbol=\"Save\"/></Button>", "missing-name")]
    [InlineData("<Button><ui:SimpleStackPanel><TextBlock Text=\"Save\"/></ui:SimpleStackPanel></Button>", "text-not-in-name")]
    public void Buttons_follow_the_wpf_button(string body, string verdict)
    {
        Assert.Equal(verdict, Verdict(body));
        Assert.Empty(Audit(body).UnknownControls);
    }

    [Fact]
    public void A_grid_view_needs_its_own_name()
    {
        Assert.Equal("list-no-name", Kit.Verdicts(Audit("<ui:GridView><ui:GridViewItem Content=\"One\"/></ui:GridView>"), "list-names"));
        Assert.Equal("Pass", Kit.Verdicts(Audit("<ui:GridView AutomationProperties.Name=\"Layouts\"/>"), "list-names"));
    }

    [Theory]
    // 直接放在 Menu 上量的（子選單關著量不到）：名稱看 Header，跟 WPF 的 MenuItem 一樣
    [InlineData("<Menu><ui:RadioMenuItem Header=\"Large\"/></Menu>", "Pass")]
    [InlineData("<Menu><ui:RadioMenuItem/></Menu>", "missing-name")]
    [InlineData("<Menu><ui:RadioMenuItem AutomationProperties.Name=\"Large\"/></Menu>", "Pass")]
    public void A_radio_menu_item_is_named_by_its_header(string body, string expected)
    {
        var r = Audit(body);
        Assert.Empty(r.UnknownControls);
        Assert.Equal(expected, Kit.Verdicts(r, "control-names"));
    }

    [Theory]
    // 量到的：Header 是名稱，PlaceholderText 不是（跟 WinUI 的 NumberBox 一樣）
    [InlineData("<ui:NumberBox Header=\"Age\"/>", "Pass")]
    [InlineData("<ui:NumberBox PlaceholderText=\"Age\"/>", "input-no-name")]
    [InlineData("<ui:NumberBox/>", "input-no-name")]
    [InlineData("<ui:NumberBox AutomationProperties.Name=\"Age\"/>", "Pass")]
    public void A_number_box_is_named_by_its_header(string box, string expected)
    {
        var r = Audit(box);
        Assert.Empty(r.UnknownControls);
        Assert.Equal(expected, expected == "Pass" ? Kit.Verdicts(r, "input-names") : string.Join(",", r.Findings.Select(f => f.Kind.Slug)));
    }

    [Theory]
    // ⚠ 1.0 的原始碼給 AppBarButton 加了自己的 AutomationPeer、拿 Label 當名稱：照 0.9 的表判就是假紅燈
    [InlineData("1.0.0-rc.1", "ModernWpfUI 0.9.6 was measured; the project uses 1.0.0-rc.1, which was not")]
    [InlineData("", "ModernWpfUI 0.9.6 was measured; the project's ModernWpfUI version was not found")]
    // 版本是 MSBuild 屬性：這支不展開它，所以是「沒找到」，不是「用的是 $(…)」
    [InlineData("$(ModernWpfPackageVersion)", "ModernWpfUI 0.9.6 was measured; the project's ModernWpfUI version was not found")]
    public void Another_version_is_not_judged_from_the_table(string version, string why)
    {
        var r = Audit("<ui:AppBarButton Label=\"Save\" Icon=\"Save\"/>", version);
        Assert.Empty(r.Findings);
        Assert.Equal("Blocked", Kit.Verdicts(r, "control-names"));
        Assert.Contains(r.Judgements, j => j.Reason == why);
    }

    [Fact]
    public void The_same_minor_version_counts_as_measured() =>
        // bililive 與 powertoys 用 0.9.4：跟 MaterialDesign 的 Hint 同一條版本規則（major.minor 一樣就算）
        Assert.Equal("missing-name", Kit.Verdicts(Audit("<ui:AppBarButton Label=\"Save\"/>", "0.9.4"), "control-names"));
}

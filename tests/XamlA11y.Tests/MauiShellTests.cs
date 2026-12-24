using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// .NET MAUI 的 Shell 側邊選單（只量了 Windows）。真值是 <c>prototype/MauiOracle/shell-menu.ps1</c> 量到、凍在
/// <c>facts/maui-shell.txt</c> 的那一份：<c>ShellProbes.xaml</c> 換五種畫法各開一次，照順序讀選單的項目。
/// ⚠ 最重要的是 <see cref="Every_shell_menu_probe_agrees_with_the_oracle"/>：它把 <c>ShellProbes.xaml</c> 原樣（加上換掉的範本）交給規則，
/// 一支一支跟凍結的那一列對。
/// </summary>
public class MauiShellTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"";

    private static string Root(params string[] parts) => Path.Combine([ActionContractTests.RepoRoot(), .. parts]);

    private static string ProbesXaml => File.ReadAllText(Root("prototype", "MauiOracle", "ShellProbes.xaml"));

    /// <summary>variant → 那一次讀到的名稱，照順序（第 0 個是 ShellContent 那個正向對照）。</summary>
    private static Dictionary<string, List<string>> Facts() =>
        File.ReadAllLines(Root("prototype", "MauiOracle", "facts", "maui-shell.txt"))
            .Where(l => l.Length > 0 && !l.StartsWith('#')).Select(l => l.Split('|'))
            .Where(p => p[0] == "shell" && !p[1].Contains("[count]", StringComparison.Ordinal))
            .GroupBy(p => p[1][..p[1].IndexOf('[')])
            .ToDictionary(g => g.Key, g => g.Select(p => p[3] == "[empty]" ? "" : p[3]).ToList(), StringComparer.Ordinal);

    /// <summary>ShellProbes.xaml.cs 那兩種範本的 XAML 寫法（Grid ＋ Image ＋ 綁 Text 的 Label；template-desc 在 Grid 上另外綁 Description）。</summary>
    private static string Template(bool describe) =>
        "<Shell.MenuItemTemplate><DataTemplate><Grid ColumnDefinitions=\"0.2*,0.8*\""
        + (describe ? " SemanticProperties.Description=\"{Binding Text}\"" : "")
        + "><Image Source=\"{Binding IconImageSource}\" HeightRequest=\"45\"/><Label Grid.Column=\"1\" Text=\"{Binding Text}\"/></Grid></DataTemplate></Shell.MenuItemTemplate>";

    private static string Variant(string variant) => variant switch
    {
        "locked" => ProbesXaml,
        "disabled" => ProbesXaml.Replace("FlyoutBehavior=\"Locked\"", "FlyoutBehavior=\"Disabled\"", StringComparison.Ordinal),
        "template" or "template-desc" => ProbesXaml.Replace("  <ShellContent ", Template(variant == "template-desc") + "\n  <ShellContent ", StringComparison.Ordinal),
        _ => throw new ArgumentException(variant),
    };

    private static string? Spoken(AuditResult r, Judgement j) =>
        r.Findings.FirstOrDefault(f => f.File == j.File && f.Line == j.Line && f.Kind == j.Kind)?.SpokenName;

    /// <summary>
    /// ⚠ 每一支 MenuItem：oracle 量到型別名 ↔ 規則報、而且說念出來的是那個型別名；量到空白 ↔ 規則報、念出來的是空的；
    /// 量到字 ↔ 規則說通過。擋著的一支都不准有 —— 這一頁每一種寫法都量過了。兩邊的支數也要一樣，不然順序對不上。
    /// </summary>
    [Theory]
    [InlineData("locked")]
    [InlineData("template")]
    [InlineData("template-desc")]
    public void Every_shell_menu_probe_agrees_with_the_oracle(string variant)
    {
        var heard = Facts()[variant];
        Assert.Equal(MauiNames.ShellItemTypeName, Assert.Single(heard.Distinct(), h => h.StartsWith("Microsoft.", StringComparison.Ordinal)));
        var xaml = Variant(variant);
        var items = XDocument.Parse(xaml, LoadOptions.SetLineInfo).Root!.Elements().Where(e => e.Name.LocalName == "MenuItem").ToList();
        Assert.Equal(items.Count + 1, heard.Count);
        var r = new Folder().Add("A/AppShell.xaml", xaml).Audit();
        for (var i = 0; i < items.Count; i++)
        {
            var line = ((System.Xml.IXmlLineInfo)items[i]).LineNumber;
            var j = Assert.Single(r.Judgements, j => j.Line == line && j.Check == Checks.ControlNames);
            var said = heard[i + 1];
            if (said == MauiNames.ShellItemTypeName)
            {
                Assert.True(j.Verdict == Verdict.Finding, $"{variant}[{i + 1}]: oracle 念型別名，規則 {j.Verdict} {j.Reason}");
                Assert.Equal(MauiNames.ShellItemTypeName, Spoken(r, j));
            }
            else if (said.Trim().Length == 0)
            {
                Assert.True(j.Verdict == Verdict.Finding, $"{variant}[{i + 1}]: oracle 量到空白，規則 {j.Verdict} {j.Reason}");
            }
            else Assert.True(j.Verdict == Verdict.Pass, $"{variant}[{i + 1}]: oracle 量到「{said}」，規則 {j.Verdict} {j.Reason}");
        }
    }

    /// <summary>平常的樣子（腳本按開）跟一直開著那一種逐列相同 —— 所以 <c>FlyoutBehavior</c> 寫什麼都照同一張表判（Disabled 除外）。</summary>
    [Fact]
    public void Opening_the_flyout_reads_the_same_as_keeping_it_open() => Assert.Equal(Facts()["locked"], Facts()["flyout"]);

    /// <summary>FlyoutBehavior="Disabled"：一個項目都不在樹上（凍結的是 0 items），所以那些 MenuItem 不是候選。</summary>
    [Fact]
    public void A_disabled_flyout_has_no_candidates()
    {
        Assert.Contains("shell|disabled[count]|0 items", File.ReadAllLines(Root("prototype", "MauiOracle", "facts", "maui-shell.txt")));
        Assert.False(Facts().ContainsKey("disabled"));
        var r = new Folder().Add("A/AppShell.xaml", Variant("disabled")).Audit();
        Assert.DoesNotContain(r.Judgements, j => j.Check == Checks.ControlNames);
    }

    // ── 規則 ──

    private static AuditResult Shell(string body, string shellAttrs = "") =>
        new Folder().Add("A/AppShell.xaml", $"<Shell {Ns}{shellAttrs}><ShellContent Title=\"Home\"/>{body}</Shell>").Audit();

    private static string Verdicts(AuditResult r) =>
        string.Join(",", r.Judgements.Where(j => j.Check == Checks.ControlNames).Select(j => j.Verdict.ToString()));

    private static string Reason(AuditResult r) => Assert.Single(r.Judgements, j => j.Check == Checks.ControlNames).Reason ?? "";

    private static string Message(AuditResult r) => Assert.Single(r.Findings).Message;

    [Theory]
    [InlineData("<MenuItem Text=\"Logout\"/>", "Pass")]
    [InlineData("<MenuItem Text=\"Logout\" IsEnabled=\"False\"/>", "Pass")] // 停用的照樣在樹上（shell|locked[8]）
    [InlineData("<MenuItem Text=\"{Binding Label}\"/>", "Blocked")]
    [InlineData("<MenuItem IconImageSource=\"help.png\"/>", "Finding")]
    [InlineData("<MenuItem Text=\"Logout\" IsVisible=\"False\"/>", "")]
    [InlineData("<Shell.Items><MenuItem Text=\"Logout\"/></Shell.Items>", "Pass")]
    public void Shell_menu_items(string body, string expected) => Assert.Equal(expected, Verdicts(Shell(body)));

    [Theory]
    [InlineData("<MenuItem SemanticProperties.Description=\"Help\"/>", "only Text names it")]
    [InlineData("<MenuItem AutomationProperties.Name=\"Help\"/>", "only Text names it")]
    [InlineData("<MenuItem IconImageSource=\"help.png\"/>", "an icon is not a name")]
    [InlineData("<MenuItem/>", "only Text names a Shell flyout item")]
    public void An_item_with_no_text_is_read_as_its_type_name(string body, string hint)
    {
        var r = Shell(body);
        var f = Assert.Single(r.Findings);
        Assert.Equal(MauiNames.ShellItemTypeName, f.SpokenName);
        Assert.Contains($"is read as its type name ({MauiNames.ShellItemTypeName})", f.Message, StringComparison.Ordinal);
        Assert.Contains(hint, f.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(" FlyoutBehavior=\"Disabled\"", "")]
    [InlineData(" Shell.FlyoutBehavior=\"disabled\"", "")]
    [InlineData(" FlyoutBehavior=\"Flyout\"", "Finding")]
    [InlineData(" FlyoutBehavior=\"{Binding Behavior}\"", "Finding")] // 出現的時候就要有名稱
    public void A_disabled_flyout_hides_its_items(string attrs, string expected) =>
        Assert.Equal(expected, Verdicts(Shell("<MenuItem IconImageSource=\"a.png\"/>", attrs)));

    [Fact]
    public void A_template_without_a_description_reads_every_item_as_its_type_name()
    {
        var r = Shell(Template(false) + "<MenuItem Text=\"Logout\"/>");
        Assert.Equal(MauiNames.ShellItemTypeName, Assert.Single(r.Findings).SpokenName);
        Assert.Contains("Shell.MenuItemTemplate", Message(r), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<Shell.MenuItemTemplate><DataTemplate><VerticalStackLayout><Label Text=\"{Binding Text}\"/></VerticalStackLayout></DataTemplate></Shell.MenuItemTemplate>", "", "root of its Shell.MenuItemTemplate")]
    [InlineData("", " MenuItemTemplate=\"{Binding MenuItemTemplate}\"", "binding, a resource or a selector")]
    [InlineData("", " MenuItemTemplate=\"{StaticResource MenuTemplate}\"", "binding, a resource or a selector")]
    public void A_template_this_tool_cannot_read_is_blocked(string template, string attrs, string reason)
    {
        var r = Shell(template + "<MenuItem Text=\"Logout\"/>", attrs);
        Assert.Equal("Blocked", Verdicts(r));
        Assert.Contains(reason, Reason(r), StringComparison.Ordinal);
    }

    /// <summary>最外層寫了 Description（本地值）就念它，最外層是什麼都一樣 —— 跟清單的項目範本同一條（C_RootCustomDesc）。</summary>
    [Fact]
    public void A_template_whose_root_has_a_description_passes() =>
        Assert.Equal("Pass", Verdicts(Shell("<Shell.MenuItemTemplate><DataTemplate><l:MenuRow xmlns:l=\"clr-namespace:A\" SemanticProperties.Description=\"{Binding Text}\"/></DataTemplate></Shell.MenuItemTemplate><MenuItem Text=\"Logout\"/>")));

    /// <summary>範本的資料就是 MenuItem 自己：綁 Text 的 Description 照那一項的 Text 判（shell|template-desc[3] 沒有字，念回型別名）；綁別的擋著。</summary>
    [Theory]
    [InlineData("{Binding Text}", "<MenuItem Text=\"Logout\"/>", "Pass")]
    [InlineData("{Binding Path=Text}", "<MenuItem Text=\"Logout\"/>", "Pass")]
    [InlineData("{Binding Text}", "<MenuItem IconImageSource=\"a.png\"/>", "Finding")]
    [InlineData("{Binding Text}", "<MenuItem Text=\"{Binding Label}\"/>", "Blocked")]
    [InlineData("{Binding CommandParameter}", "<MenuItem Text=\"Logout\"/>", "Blocked")]
    [InlineData("Menu", "<MenuItem IconImageSource=\"a.png\"/>", "Pass")]
    public void A_bound_description_follows_the_item(string desc, string item, string expected) =>
        Assert.Equal(expected, Verdicts(Shell($"<Shell.MenuItemTemplate><DataTemplate><Grid SemanticProperties.Description=\"{desc}\"><Label Text=\"{{Binding Text}}\"/></Grid></DataTemplate></Shell.MenuItemTemplate>{item}")));

    /// <summary>沒量過的地方照舊擋著：頁面上的 MenuItem、專案自己的 Shell 子類別當根元素。</summary>
    [Theory]
    [InlineData("<ContentPage xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\"><MenuItem Text=\"Logout\"/></ContentPage>")]
    [InlineData("<l:AppShell xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\" xmlns:l=\"clr-namespace:A\"><MenuItem Text=\"Logout\"/></l:AppShell>")]
    public void A_menu_item_elsewhere_is_still_blocked(string xaml)
    {
        var r = new Folder().Add("A/P.xaml", xaml).Audit();
        Assert.Contains("outside a cell's ContextActions or a Shell's flyout", Reason(r), StringComparison.Ordinal);
    }

    /// <summary>三種提示句都要翻得到（翻不到的話 --lang zh-Hant 會整句印英文）。</summary>
    [Theory]
    [InlineData("<MenuItem/>")]
    [InlineData("<MenuItem IconImageSource=\"a.png\"/>")]
    [InlineData("<MenuItem SemanticProperties.Description=\"Help\"/>")]
    public void The_chinese_report_says_it_too(string body) =>
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(Assert.Single(Shell(body).Findings).Message, out _));
}

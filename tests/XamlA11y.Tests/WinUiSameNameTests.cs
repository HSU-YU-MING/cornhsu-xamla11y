using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// 名稱一樣（<c>same-name</c>）的 WinUI 版。判斷與訊息跟 WPF 共用（<c>SameNameTests</c>），
/// 這裡守 WinUI 自己的三件事：名稱照 WinUI 量到的順序讀、<c>.resw</c> 每一種語言都同名才算、
/// 會輪流出現的看 VisualState 不看觸發器。
/// </summary>
public class WinUiSameNameTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                              "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";

    private static string Resw(params (string Key, string Value)[] rows) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?><root>"
        + string.Concat(rows.Select(r => $"<data name=\"{r.Key}\" xml:space=\"preserve\"><value>{r.Value}</value></data>"))
        + "</root>";

    private static Folder Project(string body, params (string Path, string Content)[] files)
    {
        var f = new Folder().Add("U/App.csproj", "<Project/>").Add("U/Page.xaml", $"<Page x:Class=\"A.Page\" {Ns}><StackPanel>{body}</StackPanel></Page>");
        foreach (var (path, content) in files) f.Add("U/" + path, content);
        return f;
    }

    private static Finding[] Same(string body, params (string Path, string Content)[] files)
    {
        using var f = Project(body, files);
        return [.. f.Audit().Findings.Where(x => x.Kind == Kinds.SameName)];
    }

    [Fact]
    public void Two_buttons_with_the_same_text_that_do_different_things()
    {
        var f = Assert.Single(Same("<Button Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));
        Assert.Equal("2 <Button> here may sound alike: the accessible name \"Edit\" at lines 1, 1, and they do different things", f.Message);
        Assert.Equal("這裡 2 個 <Button> 念起來可能一樣：名稱都是「Edit」（第 1, 1 行），做的事卻不同", Core.Report.Zh.Message(f.Message));
    }

    [Fact]
    public void The_same_action_twice_is_not_reported() =>
        Assert.Empty(Same("<Button Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"A\"/>"));

    /// <summary>量到明寫的 Name 贏過內容（P_TipAndName）：名稱是 Name，不是畫面上的字。</summary>
    [Fact]
    public void The_explicit_name_is_what_is_compared()
    {
        Assert.Single(Same("<Button AutomationProperties.Name=\"Edit\" Content=\"Pen\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));
        Assert.Empty(Same("<Button AutomationProperties.Name=\"Edit row\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));
    }

    /// <summary>空的 Name 退回內容（量過：P_UidEmptyName 那一支量到的是內容）。</summary>
    [Fact]
    public void An_empty_name_falls_back_to_the_content() =>
        Assert.Single(Same("<Button AutomationProperties.Name=\"\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));

    [Theory]
    [InlineData("<Button Content=\"Edit\" Click=\"A\" Visibility=\"Collapsed\"/><Button Content=\"Edit\" Click=\"B\"/>")]   // 會藏起來
    [InlineData("<Button Content=\"Edit\" Click=\"A\" IsEnabled=\"False\"/><Button Content=\"Edit\" Click=\"B\"/>")]        // 停用
    [InlineData("<Button Content=\"Edit\" Click=\"A\" IsTabStop=\"False\"/><Button Content=\"Edit\" Click=\"B\"/>")]       // 停不到
    [InlineData("<TextBlock x:Name=\"L\" Text=\"Label\"/><Button AutomationProperties.LabeledBy=\"{x:Bind L}\" Content=\"Edit\" Click=\"A\"/><Button AutomationProperties.LabeledBy=\"{x:Bind L}\" Content=\"Edit\" Click=\"B\"/>")] // 名稱是被指的字，不解析
    [InlineData("<Button Content=\"{x:Bind T}\" Click=\"A\"/><Button Content=\"{x:Bind T}\" Click=\"B\"/>")]                   // 綁定
    [InlineData("<RadioButton Content=\"Yes\" GroupName=\"Q1\" Checked=\"A\"/><RadioButton Content=\"Yes\" GroupName=\"Q2\" Checked=\"B\"/>")] // 不同題目
    public void Elements_that_are_not_both_there_or_not_readable_are_left_out(string body) => Assert.Empty(Same(body));

    /// <summary>⚠ WinUI 沒有樣式觸發器：換字、藏起來是 VisualState 的 Setter（Target="名字.屬性"）。</summary>
    [Fact]
    public void A_visual_state_that_hides_one_of_them_counts()
    {
        const string states = "<VisualStateManager.VisualStateGroups><VisualStateGroup><VisualState x:Name=\"Narrow\"><VisualState.Setters>"
            + "<Setter Target=\"First.Visibility\" Value=\"Collapsed\"/></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups>";
        Assert.Empty(Same(states + "<Button x:Name=\"First\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));
        // 對照：同一個 Setter 指的是別人，就照報
        Assert.Single(Same(states.Replace("First.", "Other.", StringComparison.Ordinal) + "<Button x:Name=\"First\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>"));
    }

    [Fact]
    public void Code_that_changes_one_of_them_counts()
    {
        using var f = Project("<Button x:Name=\"First\" Content=\"Edit\" Click=\"A\"/><Button Content=\"Edit\" Click=\"B\"/>")
            .Add("U/Page.xaml.cs", "namespace A; partial class Page { void F() { First.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed; } }");
        Assert.DoesNotContain(f.Audit().Findings, x => x.Kind == Kinds.SameName);
    }

    /// <summary>
    /// ⚠ .resw 要**每一種語言**都同名才算：英文剛好一樣、德文不一樣的兩顆，德文使用者聽得出差別。
    /// 只看挑中的那一份（英文）就會報 —— WPF 那支「資源只看得到其中一份」那句話擋的就是這個。
    /// </summary>
    [Fact]
    public void Every_language_has_to_agree()
    {
        var en = ("Strings/en-us/Resources.resw", Resw(("A.Content", "Open"), ("B.Content", "Open")));
        Assert.Single(Same("<Button x:Uid=\"A\" Click=\"X\"/><Button x:Uid=\"B\" Click=\"Y\"/>", en));
        Assert.Empty(Same("<Button x:Uid=\"A\" Click=\"X\"/><Button x:Uid=\"B\" Click=\"Y\"/>", en,
            ("Strings/de/Resources.resw", Resw(("A.Content", "Öffnen"), ("B.Content", "Aufmachen")))));
        Assert.Single(Same("<Button x:Uid=\"A\" Click=\"X\"/><Button x:Uid=\"B\" Click=\"Y\"/>", en,
            ("Strings/de/Resources.resw", Resw(("A.Content", "Öffnen"), ("B.Content", "Öffnen")))));
    }

    [Fact]
    public void A_toggle_switch_header_is_its_name() =>
        Assert.Single(Same("<ToggleSwitch Header=\"Sync\" Toggled=\"A\"/><ToggleSwitch Header=\"Sync\" Toggled=\"B\"/>"));
}

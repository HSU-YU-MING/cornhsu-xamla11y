using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// 名稱含畫面的字（<c>name-differs</c>）的 WinUI 版。比法跟 WPF 共用（<c>NameDiffersTests</c> 守那一半），
/// 這裡守的是 WinUI 自己的那一半：兩段字從哪裡讀、誰贏、以及**每一種語言各比一次**。
/// 量到的在 <c>facts/winui-names.txt</c>：<c>P_TipAndName</c>、<c>P_Vt*</c>。
/// </summary>
public class WinUiVisibleTextTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                              "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";

    private static string Resw(params (string Key, string Value)[] rows) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?><root>"
        + string.Concat(rows.Select(r => $"<data name=\"{r.Key}\" xml:space=\"preserve\"><value>{r.Value}</value></data>"))
        + "</root>";

    private static Folder Project(string body, params (string Path, string Content)[] files)
    {
        var f = new Folder().Add("U/App.csproj", "<Project/>").Add("U/Page.xaml", $"<Page {Ns}><StackPanel>{body}</StackPanel></Page>");
        foreach (var (path, content) in files) f.Add("U/" + path, content);
        return f;
    }

    private static Judgement[] Text(Folder f) => [.. f.Audit().Judgements.Where(j => j.Check == Checks.VisibleText)];

    private static Verdict One(string body, params (string Path, string Content)[] files)
    {
        using var f = Project(body, files);
        return Assert.Single(Text(f)).Verdict;
    }

    private static void None(string body, params (string Path, string Content)[] files)
    {
        using var f = Project(body, files);
        Assert.Empty(Text(f));
    }

    [Fact]
    public void A_name_that_does_not_contain_the_text_is_reported() =>
        Assert.Equal(Verdict.Finding, One("<Button AutomationProperties.Name=\"Keep\" Content=\"Save\"/>"));

    [Fact]
    public void A_name_that_contains_the_text_passes() =>
        Assert.Equal(Verdict.Pass, One("<Button AutomationProperties.Name=\"Save the file\" Content=\"Save\"/>"));

    /// <summary>語料上那一筆的原形（powertoys EnvironmentVariables）：兩段字都在 .resw，WPF 那支會因為「是資源」而不比。</summary>
    [Fact]
    public void Both_texts_from_the_resw_are_compared()
    {
        using var f = Project("<Button x:Uid=\"RemoveDup\"/>", ("Strings/en-us/Resources.resw", Resw(
            ("RemoveDup.Content", "Remove duplicates"),
            ("RemoveDup.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name", "Remove duplicate PATH entries"))));
        var r = f.Audit();
        Assert.Equal(Verdict.Finding, Assert.Single(r.Judgements, j => j.Check == Checks.VisibleText).Verdict);
        Assert.Equal("<Button> shows \"Remove duplicates\" but its accessible name is \"Remove duplicate PATH entries\", which does not contain it",
            Assert.Single(r.Findings, x => x.Kind == Kinds.NameDiffers).Message);
    }

    /// <summary>
    /// ⚠ 兩段字只在**同一種語言**裡比。英文對、德文也對 → 通過；拿英文名稱去比德文按鈕字的話會是假紅燈
    /// （「Save the file」不包含「Speichern」）。
    /// </summary>
    [Fact]
    public void Each_language_is_compared_with_itself()
    {
        Assert.Equal(Verdict.Pass, One("<Button x:Uid=\"S\"/>",
            ("Strings/en-us/Resources.resw", Resw(("S.Content", "Save"), ("S.AutomationProperties.Name", "Save the file"))),
            ("Strings/de/Resources.resw", Resw(("S.Content", "Speichern"), ("S.AutomationProperties.Name", "Datei speichern")))));
    }

    /// <summary>英文對、德文錯：報，並說是哪一份（不然改英文的人會找不到）。</summary>
    [Fact]
    public void A_mismatch_in_one_language_is_reported_with_its_language()
    {
        using var f = Project("<Button x:Uid=\"S\"/>",
            ("Strings/en-us/Resources.resw", Resw(("S.Content", "Save"), ("S.AutomationProperties.Name", "Save the file"))),
            ("Strings/de/Resources.resw", Resw(("S.Content", "Speichern"), ("S.AutomationProperties.Name", "Behalten"))));
        var m = Assert.Single(f.Audit().Findings, x => x.Kind == Kinds.NameDiffers).Message;
        Assert.EndsWith("(in the de .resw)", m, StringComparison.Ordinal);
        Assert.Equal("<Button> 畫面上是「Speichern」，名稱是「Behalten」，沒有包含它（de 那一份 .resw）", Core.Report.Zh.Message(m));
    }

    [Fact]
    public void A_chinese_translation_exists_for_the_one_language_message()
    {
        using var f = Project("<Button AutomationProperties.Name=\"Keep\" Content=\"Save\"/>");
        Assert.Equal("<Button> 畫面上是「Save」，名稱是「Keep」，沒有包含它", Core.Report.Zh.Message(Assert.Single(f.Audit().Findings, x => x.Kind == Kinds.NameDiffers).Message));
    }

    /// <summary>量到 Name 贏過 LabeledBy（P_VtNameAndLabeled、P_VtUidNameAndLabeled）：名稱就是 Name，照比。</summary>
    [Fact]
    public void Name_wins_over_labeled_by() =>
        Assert.Equal(Verdict.Finding, One("<TextBlock x:Name=\"L\" Text=\"Label\"/><Button AutomationProperties.Name=\"Keep\" AutomationProperties.LabeledBy=\"{x:Bind L}\" Content=\"Save\"/>"));

    /// <summary>只有 LabeledBy：量到它贏過內容（P_VtContentAndLabeled），而被指的字這支不解析 —— 不比。</summary>
    [Fact]
    public void Labeled_by_alone_is_not_compared() =>
        None("<TextBlock x:Name=\"L\" Text=\"Label\"/><Button AutomationProperties.LabeledBy=\"{x:Bind L}\" Content=\"Save\"/>");

    [Theory]
    [InlineData("<Button AutomationProperties.Name=\"{x:Bind Title}\" Content=\"Save\"/>")]           // 名稱是繫結
    [InlineData("<Button AutomationProperties.Name=\"Keep\" Content=\"{x:Bind Caption}\"/>")]         // 畫面的字是繫結
    [InlineData("<Button AutomationProperties.Name=\"Keep\" Content=\"Save\" Template=\"{StaticResource T}\"/>")]        // 範本換掉
    [InlineData("<Button AutomationProperties.Name=\"Keep\" Content=\"Save\" ContentTemplate=\"{StaticResource T}\"/>")] // 內容怎麼畫換掉
    [InlineData("<Button AutomationProperties.Name=\"Bold\" Content=\"B\"/>")]                        // 一個字母是符號，不是標籤
    [InlineData("<Button AutomationProperties.Name=\"Keep\"><StackPanel><FontIcon Glyph=\"&#xE710;\"/><TextBlock Text=\"Save\"/></StackPanel></Button>")] // 讀不出畫面上是哪一段
    [InlineData("<Button AutomationProperties.Name=\"\" Content=\"Save\"/>")]                         // 空名稱退回內容，沒有兩段字
    public void Only_two_readable_texts_are_compared(string body) => None(body);

    /// <summary>範本是樣式換掉的也一樣；樣式在專案外的話，讀不準範本是不是換了，也不比。</summary>
    [Fact]
    public void A_template_from_a_style_is_not_compared_either()
    {
        None("<StackPanel.Resources><Style x:Key=\"S\" TargetType=\"Button\"><Setter Property=\"Template\" Value=\"{StaticResource T}\"/></Style></StackPanel.Resources>"
            + "<Button Style=\"{StaticResource S}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>");
        None("<Button Style=\"{StaticResource Outside}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>");
        // 對照：樣式只改顏色，照比
        Assert.Equal(Verdict.Finding, One("<StackPanel.Resources><Style x:Key=\"S\" TargetType=\"Button\"><Setter Property=\"Foreground\" Value=\"Red\"/></Style></StackPanel.Resources>"
            + "<Button Style=\"{StaticResource S}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>"));
    }

    /// <summary>
    /// 第十三輪：量過的系統樣式（AccentButtonStyle…）換了範本，但量到畫出來的字就是 Content（<c>sys|P_SysAccent</c>），
    /// 所以照比。語料原形：powertoys ImageResizerPage:47（畫面 Add new size、名稱 Add a new preset）。
    /// </summary>
    [Fact]
    public void A_measured_system_style_is_compared()
    {
        Assert.Equal(Verdict.Finding, One("<Button Style=\"{ThemeResource AccentButtonStyle}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>"));
        Assert.Equal(Verdict.Finding, One("<Button Style=\"{StaticResource DefaultButtonStyle}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>"));
        // 專案自己的樣式 BasedOn 它、自己沒換範本：一樣照比
        Assert.Equal(Verdict.Finding, One("<StackPanel.Resources><Style x:Key=\"S\" TargetType=\"Button\" BasedOn=\"{StaticResource AccentButtonStyle}\"><Setter Property=\"Foreground\" Value=\"Red\"/></Style></StackPanel.Resources>"
            + "<Button Style=\"{StaticResource S}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>"));
    }

    /// <summary>不在表上的系統鍵、套錯型別的、專案自己同名定義的：都不靠那張表。</summary>
    [Fact]
    public void Only_the_measured_system_styles_on_their_own_type_count()
    {
        // TabViewCloseButtonStyle 量不了（放在 TabView 外面視窗會崩潰），不在表上 → 讀不準，不比
        None("<Button Style=\"{StaticResource TabViewCloseButtonStyle}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>");
        // 量的是 Button：套在別的型別上不算量過
        None("<RepeatButton Style=\"{ThemeResource AccentButtonStyle}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>");
        // 專案的樣式 BasedOn 它、但 TargetType 是別的型別：一樣不算量過（鏈走到系統樣式那一格也要問型別）
        None("<StackPanel.Resources><Style x:Key=\"S\" TargetType=\"RepeatButton\" BasedOn=\"{StaticResource AccentButtonStyle}\"/></StackPanel.Resources>"
            + "<RepeatButton Style=\"{StaticResource S}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>");
        // 專案自己定義了同名的鍵、而且換了範本：專案的贏
        None("<StackPanel.Resources><Style x:Key=\"AccentButtonStyle\" TargetType=\"Button\"><Setter Property=\"Template\" Value=\"{StaticResource T}\"/></Style></StackPanel.Resources>"
            + "<Button Style=\"{ThemeResource AccentButtonStyle}\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/>");
    }

    /// <summary>
    /// ⚠ 隱含樣式只管自己那個專案：別的 App 的 App.xaml 換掉 Button 的範本，不關這個專案的事。
    /// 語料原形：powertoys 的 PowerRename 換了範本，第一版因此把 EnvironmentVariables 那個真問題藏掉了。
    /// </summary>
    [Fact]
    public void An_implicit_style_in_another_project_does_not_count()
    {
        const string other = "<ResourceDictionary " + Ns + "><Style TargetType=\"Button\"><Setter Property=\"Template\" Value=\"{StaticResource T}\"/></Style></ResourceDictionary>";
        using var f = Project("<Button AutomationProperties.Name=\"Keep\" Content=\"Save\"/>").Add("V/V.csproj", "<Project/>").Add("V/Styles.xaml", other);
        Assert.Equal(Verdict.Finding, Assert.Single(Text(f)).Verdict);
        // 對照：同一份樣式放在同一個專案裡就不比
        using var g = Project("<Button AutomationProperties.Name=\"Keep\" Content=\"Save\"/>").Add("U/Styles.xaml", other);
        Assert.Empty(Text(g));
    }

    /// <summary>名稱要比的是「一直畫在那裡的字」：程式碼會換字的不比。</summary>
    [Fact]
    public void Text_the_code_behind_changes_is_not_compared()
    {
        using var f = new Folder().Add("U/App.csproj", "<Project/>")
            .Add("U/Page.xaml", $"<Page x:Class=\"A.Page\" {Ns}><StackPanel><Button x:Name=\"Go\" AutomationProperties.Name=\"Keep\" Content=\"Save\"/></StackPanel></Page>")
            .Add("U/Page.xaml.cs", "namespace A; partial class Page { void F() { Go.Content = \"Other\"; } }");
        Assert.Empty(Text(f));
    }

    /// <summary>
    /// ⚠ 底線不拿掉：WPF 的 AccessText 把 <c>Sa_ve</c> 畫成 Save，WinUI 畫面上就是 <c>Sa_ve</c>。
    /// 照 WPF 拿掉的話這一筆會通過，而畫面上的字跟名稱真的對不上。
    /// </summary>
    [Fact]
    public void Underscores_are_text_on_winui() =>
        Assert.Equal(Verdict.Finding, One("<Button AutomationProperties.Name=\"Save\" Content=\"Sa_ve\"/>"));

    /// <summary>語料上見仁見智的那四筆（PowerRename 的大小寫鈕）照 WPF 那支同一道門：至少兩個字母就當標籤。</summary>
    [Fact]
    public void Case_samples_follow_the_same_gate_as_wpf()
    {
        Assert.Equal(Verdict.Finding, One("<ToggleButton AutomationProperties.Name=\"Lowercase\" Content=\"aa\"/>"));
        using var wpf = new Folder().Add("W.xaml", "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><ToggleButton AutomationProperties.Name=\"Lowercase\" Content=\"aa\"/></Window>");
        Assert.Contains(wpf.Audit().Findings, x => x.Kind == Kinds.NameDiffers);
    }

    [Fact]
    public void A_header_is_the_text_for_inputs() =>
        Assert.Equal(Verdict.Finding, One("<TextBox Header=\"Email\" AutomationProperties.Name=\"Address\"/>"));

    /// <summary>裡面那段字有自己的 x:Uid：只有一種語言照比；好幾種語言配不成同一種語言的一對，不比。</summary>
    [Fact]
    public void Inner_uid_text_is_compared_only_with_one_language()
    {
        Assert.Equal(Verdict.Finding, One("<Button x:Uid=\"B\"><TextBlock x:Uid=\"T\"/></Button>",
            ("Strings/en-us/Resources.resw", Resw(("B.AutomationProperties.Name", "Keep"), ("T.Text", "Save")))));
        None("<Button x:Uid=\"B\"><TextBlock x:Uid=\"T\"/></Button>",
            ("Strings/en-us/Resources.resw", Resw(("B.AutomationProperties.Name", "Keep"), ("T.Text", "Save"))),
            ("Strings/de/Resources.resw", Resw(("B.AutomationProperties.Name", "Behalten"), ("T.Text", "Speichern"))));
    }

    [Fact]
    public void A_template_part_is_not_compared() =>
        None("<StackPanel.Resources><ControlTemplate x:Key=\"T\" TargetType=\"Button\"><Button AutomationProperties.Name=\"Keep\" Content=\"Save\"/></ControlTemplate></StackPanel.Resources>");
}

using System.Text.RegularExpressions;
using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// WinUI 的 <c>x:Uid</c>：名稱從 <c>.resw</c> 帶進來（第十一輪量過，<c>facts/winui-names.txt</c> 的 <c>P_Uid*</c>）。
///
/// ⚠ 主軸那一條直接拿 oracle 自己的 <c>MainWindow.xaml</c> 探針與 <c>Strings/*.resw</c> 跑規則，
///   再跟量到的名稱逐支對 —— 所以資源怎麼讀、怎麼疊在 XAML 上，跟真值不會漂開。
/// </summary>
public class WinUiUidTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                              "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";

    private static readonly string[] NameChecks = [Checks.ControlNames, Checks.InputNames, Checks.ListNames, Checks.ItemNames];

    private static string OracleDir() => Path.Combine(ActionContractTests.RepoRoot(), "prototype", "WinUiOracle");

    private static Judgement[] Named(AuditResult r) => [.. r.Judgements.Where(j => NameChecks.Contains(j.Check))];

    private static string Resw(params (string Key, string Value)[] rows) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?><root>"
        + string.Concat(rows.Select(r => $"<data name=\"{r.Key}\" xml:space=\"preserve\"><value>{r.Value}</value></data>"))
        + "</root>";

    /// <summary>一個 WinUI 專案：<c>U/App.csproj</c>、<c>U/Page.xaml</c>，加上指定的 .resw（路徑相對於 <c>U/</c>）。</summary>
    private static Folder Project(string body, params (string Path, string Content)[] resw)
    {
        var f = new Folder().Add("U/App.csproj", "<Project/>").Add("U/Page.xaml", $"<Page {Ns}><StackPanel>{body}</StackPanel></Page>");
        foreach (var (path, content) in resw) f.Add("U/" + path, content);
        return f;
    }

    private static Judgement One(Folder f) => Assert.Single(Named(f.Audit()));

    // ───────── 主軸：oracle 的探針逐支對 ─────────

    public static TheoryData<string> Probes()
    {
        var data = new TheoryData<string>();
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(OracleDir(), "MainWindow.xaml")), "x:Name=\"(P_(?:Uid|Ts)\\w+)\""))
            data.Add(m.Groups[1].Value);
        // ⚠ 預設的「開啟／關閉」那段字**不是**名稱：第十輪的這一支畫面上顯示「關閉」，量到的名稱是空的
        data.Add("P_FcToggleSwitch");
        return data;
    }

    /// <summary>
    /// 每一支 <c>P_Uid</c> 探針：量到有字的 → 規則通過；量到 <c>-</c>（空的）或只有空白 → 規則報。
    /// ⚠ 這一條拿掉資源那一層（回到「有 x:Uid 就擋著」）會整批紅；把資源與 XAML 的優先序弄反，
    ///   <c>P_UidOverride</c>、<c>P_UidEmptyContent</c> 會紅；鍵改成分大小寫，<c>P_UidCase</c> 會紅。
    /// </summary>
    [Theory]
    [MemberData(nameof(Probes))]
    public void Every_uid_probe_is_judged_the_way_it_measured(string probe)
    {
        var xaml = File.ReadAllText(Path.Combine(OracleDir(), "MainWindow.xaml"));
        var line = xaml.Split('\n').Single(l => l.Contains($"x:Name=\"{probe}\"", StringComparison.Ordinal)).Trim();
        var facts = File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"));
        // ⚠ Group 型的（AutoSuggestBox）焦點落在裡面的文字框，螢幕閱讀器念的是那一個：有 inner 列就看它
        var inner = facts.SingleOrDefault(l => l.StartsWith($"inner|{probe}|Edit|", StringComparison.Ordinal));
        var measured = (inner ?? facts.Single(l => l.StartsWith($"name|{probe}|", StringComparison.Ordinal))).Split('|')[3];
        using var f = Project(line,
            ("Strings/Resources.resw", File.ReadAllText(Path.Combine(OracleDir(), "Strings", "Resources.resw"))),
            ("Strings/Other.resw", File.ReadAllText(Path.Combine(OracleDir(), "Strings", "Other.resw"))));
        var j = One(f);
        if (measured == "-" || measured.Trim().Length == 0)
            Assert.Equal(Verdict.Finding, j.Verdict);
        else
            Assert.True(j.Verdict == Verdict.Pass, $"{probe} measured \"{measured}\" but the rule said {j.Verdict} ({j.Reason})");
    }

    /// <summary>探針那一組不能悄悄變少：x:Uid 17 支 ＋ 開關 5 支 ＋ 預留字 5 支 ＋ Description 1 支 ＋ 預設開關 1 支，全部有 name 列（第十一輪 0 支 absent）。</summary>
    [Fact]
    public void All_round_eleven_probes_are_there()
    {
        Assert.Equal(29, Probes().Count);
    }

    // ───────── 讀不到那份資源的時候：不判，而且理由要講對 ─────────

    [Fact]
    public void Without_a_project_file_it_does_not_guess_which_resw()
    {
        var f = new Folder().Add("U/Page.xaml", $"<Page {Ns}><Button x:Uid=\"Save\"/></Page>")
            .Add("U/Strings/en-us/Resources.resw", Resw(("Save.Content", "Save")));
        var j = One(f);
        Assert.Equal(Verdict.Blocked, j.Verdict);
        Assert.Equal("x:Uid brings the name in from a .resw, and no project file above it says which one", j.Reason);
    }

    [Fact]
    public void A_project_with_no_resw_stays_blocked()
    {
        var j = One(Project("<Button x:Uid=\"Save\"/>"));
        Assert.Equal(Verdict.Blocked, j.Verdict);
        Assert.Equal("x:Uid brings the name in from a .resw this tool cannot read", j.Reason);
    }

    [Fact]
    public void A_named_resw_that_is_not_there_is_blocked()
    {
        var j = One(Project("<Button x:Uid=\"/Missing/Save\"/>", ("Strings/Resources.resw", Resw(("Save.Content", "Save")))));
        Assert.Equal("x:Uid names a .resw file that is not in this project", j.Reason);
    }

    [Theory]
    [InlineData("/a/b/c")]
    [InlineData("a/b")]
    [InlineData("/Resources/")]
    public void An_uid_of_another_shape_is_blocked(string uid)
    {
        var j = One(Project($"<Button x:Uid=\"{uid}\"/>", ("Strings/Resources.resw", Resw(("b.Content", "x")))));
        Assert.Equal("an x:Uid this tool cannot read", j.Reason);
    }

    /// <summary>鍵不在自己專案的 .resw、卻在別的專案的：哪一份才是它的，這裡看不出來（類別庫、共用資源）。</summary>
    [Fact]
    public void A_key_only_in_another_project_is_blocked()
    {
        var f = Project("<Button x:Uid=\"Save\"/>", ("Strings/Resources.resw", Resw(("Other.Content", "x"))))
            .Add("Lib/Lib.csproj", "<Project/>").Add("Lib/Strings/Resources.resw", Resw(("Save.Content", "Save")));
        Assert.Equal("its x:Uid key is only in another project's .resw", One(f).Reason);
    }

    /// <summary>沒有主人的 .resw（往上找不到專案檔，像語料裡 C++ 專案的那一份）也算「別的地方有」。</summary>
    [Fact]
    public void A_key_in_a_resw_with_no_project_is_still_elsewhere()
    {
        var f = Project("<Button x:Uid=\"Save\"/>", ("Strings/Resources.resw", Resw(("Other.Content", "x"))))
            .Add("Native/Strings/en-us/Resources.resw", Resw(("Save.Content", "Save")));
        Assert.Equal("its x:Uid key is only in another project's .resw", One(f).Reason);
    }

    /// <summary>鍵哪裡都沒有：退回 XAML（P_UidMissing 量到 XAML 寫的內容）。</summary>
    [Fact]
    public void A_key_nowhere_falls_back_to_the_xaml()
    {
        var res = ("Strings/Resources.resw", Resw(("Other.Content", "x")));
        Assert.Equal(Verdict.Pass, One(Project("<Button x:Uid=\"Save\" Content=\"存檔\"/>", res)).Verdict);
        Assert.Equal(Verdict.Finding, One(Project("<Button x:Uid=\"Save\"/>", res)).Verdict);
    }

    /// <summary>更深一層的另一個專案，它的 .resw 不是外面那個專案的。</summary>
    [Fact]
    public void A_nested_project_keeps_its_own_resw()
    {
        var f = Project("<Button x:Uid=\"Save\"/>")
            .Add("U/Inner/Inner.csproj", "<Project/>").Add("U/Inner/Strings/Resources.resw", Resw(("Save.Content", "Save")));
        Assert.Equal("x:Uid brings the name in from a .resw this tool cannot read", One(f).Reason);
    }

    // ───────── 語言 ─────────

    /// <summary>en-US 優先：同一個鍵在法文那份是空的，照 en-US 判。</summary>
    [Fact]
    public void English_wins_when_every_language_has_the_key()
    {
        var f = Project("<Button x:Uid=\"Save\"/>",
            ("Strings/fr/Resources.resw", Resw(("Save.Content", ""))),
            ("Strings/en-US/Resources.resw", Resw(("Save.Content", "Save"))));
        Assert.Equal(Verdict.Pass, One(f).Verdict);
    }

    /// <summary>沒有英文：照字母序第一個（這裡是 de）。</summary>
    [Fact]
    public void Without_english_the_first_language_is_used()
    {
        var f = Project("<Button x:Uid=\"Save\"/>",
            ("Strings/zh-hant/Resources.resw", Resw(("Save.Content", "存檔"))),
            ("Strings/de/Resources.resw", Resw(("Save.Content", ""))));
        Assert.Equal(Verdict.Finding, One(f).Verdict);
    }

    /// <summary>
    /// 各語言對「有沒有給名稱」說法不一：實際念哪一份看使用者的語言，這裡看不到，所以擋著。
    /// ⚠ 只看會變成名稱的那幾個屬性：兩份只差一個 ToolTip 照判。
    /// </summary>
    [Fact]
    public void Languages_that_disagree_on_the_name_are_blocked()
    {
        var f = Project("<Button x:Uid=\"Save\"><FontIcon Glyph=\"&#xE74E;\"/></Button>",
            ("Strings/en-us/Resources.resw", Resw(("Save.AutomationProperties.Name", "Save"))),
            ("Strings/de/Resources.resw", Resw(("Save.ToolTipService.ToolTip", "Speichern"))));
        Assert.Equal("the .resw languages disagree on whether x:Uid gives it a name", One(f).Reason);

        var tips = Project("<Button x:Uid=\"Save\" Content=\"存\"/>",
            ("Strings/en-us/Resources.resw", Resw(("Save.ToolTipService.ToolTip", "Save"))),
            ("Strings/de/Resources.resw", Resw(("Other.Content", "x"))));
        Assert.Equal(Verdict.Pass, One(tips).Verdict);
    }

    // ───────── 裡面那個 TextBlock ─────────

    [Fact]
    public void An_inner_text_block_whose_uid_cannot_be_read_blocks_the_button()
    {
        var j = One(Project("<Button><TextBlock x:Uid=\"/Nope/Label\"/></Button>", ("Strings/Resources.resw", Resw(("x.Text", "x")))));
        Assert.Equal(Verdict.Blocked, j.Verdict);
        Assert.Equal("the text inside comes from a .resw through x:Uid, and that .resw cannot be read", j.Reason);
    }

    /// <summary>x:Uid 給的 ToolTip 一樣進不了名稱（P_UidToolTip 量到 -），訊息照講 ToolTip 那一句。</summary>
    [Fact]
    public void A_tooltip_from_the_resw_is_mentioned_in_the_message()
    {
        var r = Project("<Button x:Uid=\"Tip\"><FontIcon Glyph=\"&#xE712;\"/></Button>",
            ("Strings/Resources.resw", Resw(("Tip.[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip", "提示")))).Audit();
        Assert.Contains("ToolTip", Assert.Single(r.Findings).Message, StringComparison.Ordinal);
    }

    // ───────── 鍵盤：x:Uid 給的 Name 讓 ContentControl 進樹 ─────────

    [Fact]
    public void A_name_from_the_resw_puts_a_content_control_in_the_tree()
    {
        var named = Project("<ContentControl x:Uid=\"Card\" Content=\"x\"/>", ("Strings/Resources.resw", Resw(("Card.AutomationProperties.Name", "卡片"))));
        Assert.DoesNotContain(named.Audit().Findings, f => f.Kind.Slug == "silent-tab-stop");
        var unnamed = Project("<ContentControl x:Uid=\"Card\" Content=\"x\"/>", ("Strings/Resources.resw", Resw(("Card.Tag", "x"))));
        Assert.Contains(unnamed.Audit().Findings, f => f.Kind.Slug == "silent-tab-stop");
    }

    [Fact]
    public void An_unreadable_uid_blocks_the_silent_stop()
    {
        var r = Project("<ContentControl x:Uid=\"Card\" Content=\"x\"/>").Audit();
        Assert.DoesNotContain(r.Findings, f => f.Kind.Slug == "silent-tab-stop");
        Assert.Contains(r.Judgements, j => j.Check == Checks.SilentStops && j.Verdict == Verdict.Blocked);
    }

    // ───────── WPF 不動 ─────────

    /// <summary>WPF 的 x:Uid 跟名稱無關（facts/uid.txt）：就算旁邊有 .resw，也照判。</summary>
    [Fact]
    public void Wpf_ignores_the_resw()
    {
        var f = new Folder().Add("W/App.csproj", "<Project/>")
            .Add("W/Page.xaml", "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"><Button x:Uid=\"Save\"/></Window>")
            .Add("W/Strings/Resources.resw", Resw(("Save.Content", "Save")));
        Assert.Equal(["missing-name"], f.Audit().Findings.Select(x => x.Kind.Slug));
    }

    // ───────── 中文 ─────────

    [Fact]
    public void Every_uid_reason_has_a_chinese_translation()
    {
        var src = File.ReadAllText(Path.Combine(ActionContractTests.RepoRoot(), "src", "XamlA11y.Core", "Rules", "WinUiUid.cs"))
                  + File.ReadAllText(Path.Combine(ActionContractTests.RepoRoot(), "src", "XamlA11y.Core", "Rules", "WinUiNameRule.cs"));
        var reasons = Regex.Matches(src, "\"((?:x:Uid|its x:Uid|an x:Uid|the \\.resw|the text inside)[^\"]*)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.True(reasons.Count >= 7, $"found {reasons.Count}");
        var zh = File.ReadAllText(Path.Combine(ActionContractTests.RepoRoot(), "src", "XamlA11y.Core", "Report", "Zh.cs"));
        Assert.All(reasons, r => Assert.Contains($"[\"{r}\"]", zh, StringComparison.Ordinal));
    }
}

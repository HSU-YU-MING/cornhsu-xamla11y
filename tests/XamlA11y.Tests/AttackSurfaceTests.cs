using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;

namespace XamlA11y.Tests;

/// <summary>
/// 2026-12-26 攻擊面分析（CLAUDE-SECURITY-20261226-103127）之後改的那幾件：
/// F101（label 名字只在 fix 收）、F102（紀錄入口寫檔走 Output.Write）、F103 與第三段的問題（明寫的 --config／--baseline 不經過範圍裡的連結、
/// baseline 有大小上限）、第三段的 C12（--prune-baseline 數得到 WPF 以外的檔），以及 exit 3 那句話講對門檻是誰給的。
/// </summary>
public sealed class AttackSurfaceTests
{
    // ───────────────────────── F101：label 名字的索引只在 fix 收 ─────────────────────────

    /// <summary>
    /// <c>Project.CodeNamesLabel</c> 只有自動修用得到；audit 與 walk 載入專案時不跑那段比對（被稽核的 C# 是 PR 送來的）。
    /// 沒收的專案問它要丟例外，不能回 false：回 false 會讓自動修取到一個跟 C# 撞名的名字。
    /// </summary>
    [Fact]
    public void The_label_names_are_collected_only_when_asked()
    {
        using var f = Kit.Files("<TextBox/>").Add("Main.Helpers.cs", "partial class Main { object mailLabel; }");
        Assert.True(Project.Load(f.Root, []).CodeNamesLabel("MailLabel"));                         // 函式庫的預設：收
        Assert.True(Project.Load(f.Root, [], labelNames: true).CodeNamesLabel("mailLabel"));
        Assert.False(Project.Load(f.Root, [], labelNames: true).CodeNamesLabel("NameLabel"));
        var without = Project.Load(f.Root, [], labelNames: false);
        Assert.Throws<InvalidOperationException>(() => without.CodeNamesLabel("mailLabel"));
        // 其餘照舊：同一份專案、同一個結果
        Assert.Equal(Auditor.Run(Project.Load(f.Root, [])).Findings.Select(x => x.BaselineKey), Auditor.Run(without).Findings.Select(x => x.BaselineKey));
    }

    /// <summary>
    /// 指令列那一層：只有 fix 要那個索引（<c>labelNames: true</c>），Setup 的預設是不要 —— 所以 audit、walk 不收。
    /// fix 真的用到它，由 <c>FixTests.A_fresh_name_does_not_collide_with_other_files</c> 守（拿掉 fix 那一格，它會丟例外）。
    /// </summary>
    [Fact]
    public void Only_the_fix_command_asks_for_the_label_names()
    {
        var cli = Path.Combine(ActionContractTests.RepoRoot(), "src", "XamlA11y.Cli");
        var asking = Directory.GetFiles(cli, "*.cs").Where(f => File.ReadAllText(f).Contains("labelNames: true", StringComparison.Ordinal))
            .Select(Path.GetFileName).ToList();
        Assert.Equal(["FixCommand.cs"], asking);
        Assert.Contains("bool labelNames = false)", File.ReadAllText(Path.Combine(cli, "Setup.cs")), StringComparison.Ordinal);
        foreach (var command in new[] { "AuditCommand.cs", "WalkCommand.cs" })
            Assert.Contains(".LoadProject(opts)", File.ReadAllText(Path.Combine(cli, command)), StringComparison.Ordinal);
    }

    // ───────────────────────── F103＋第三段：明寫的輸入不經過範圍裡的連結 ─────────────────────────

    private static string ValidBaseline => new Baseline { Known = ["missing-name|Main.xaml|Button|x"] }.ToJson();

    /// <summary>連結落在被檢查的資料夾裡：--baseline、--config 都 exit 2，而且一個位元組都沒去讀、沒去寫。</summary>
    [FolderLinkFact]
    public void An_explicit_input_behind_a_link_in_the_checked_folder_is_refused()
    {
        using var outside = new Folder().Add("b.json", ValidBaseline).Add("c.json", "{ \"rules\": { \"missing-name\": \"off\" } }");
        using var f = Kit.Bad();
        using var link = new FolderLink(f.At("lnk"), outside.Root);
        Assert.True(link.Made);
        foreach (var args in new[] { new[] { "--baseline", f.At("lnk/b.json"), "--prune-baseline" }, ["--config", f.At("lnk/c.json")] })
        {
            var r = f.Run(["audit", f.Root, .. args]);
            Assert.Equal(2, r.Exit);
            Assert.Contains($"{args[0]} ", r.Err, StringComparison.Ordinal);
            Assert.Contains("is a symbolic link or junction inside the folder being checked, the current folder or the git checkout", r.Err, StringComparison.Ordinal);
            Assert.Contains(f.At("lnk"), r.Err, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("", r.Out);
        }
        Assert.Equal(ValidBaseline, File.ReadAllText(outside.At("b.json")));
        // 同一個檔，不經過連結照讀：問題在連結，不在檔
        File.Copy(outside.At("c.json"), f.At("c.json"));
        Assert.Equal(0, f.Run("audit", f.Root, "--config", f.At("c.json")).Exit);
    }

    /// <summary>
    /// 連結在 git checkout 裡、但不在掃描根底下（Action 的 root 是子資料夾、baseline 放在 repo 根）：一樣擋。
    /// 這是 Action 的典型樣子，PR 換得掉的就是那一個檔。
    /// </summary>
    [FolderLinkFact]
    public void An_explicit_input_behind_a_link_in_the_git_checkout_is_refused()
    {
        using var outside = new Folder().Add("b.json", ValidBaseline).Add("c.json", "{ }");
        using var repo = new Folder().Add(".git/HEAD", "ref: refs/heads/main\n").Add("App/Main.xaml", Kit.Window($"<Button>{Kit.Icon}</Button>"));
        using var link = new FolderLink(repo.At("ci"), outside.Root);
        Assert.True(link.Made);
        foreach (var args in new[] { new[] { "--baseline", repo.At("ci/b.json") }, ["--config", repo.At("ci/c.json")] })
        {
            var r = repo.Run(["audit", repo.At("App"), .. args]);
            Assert.Equal(2, r.Exit);
            Assert.Contains("the git checkout", r.Err, StringComparison.Ordinal);
        }
        // 沒有 .git 的話，那個資料夾不是任何範圍：照跟（下一條）
        Directory.Delete(repo.At(".git"), recursive: true);
        Assert.NotEqual(2, repo.Run("audit", repo.At("App"), "--baseline", repo.At("ci/b.json")).Exit);
    }

    /// <summary>三個範圍外面的連結照跟（維護者定的）：跑的人自己指到共用的設定資料夾是正常用法。</summary>
    [FolderLinkFact]
    public void A_link_outside_every_scope_is_followed()
    {
        using var outside = new Folder().Add("b.json", ValidBaseline).Add("c.json", "{ \"rules\": { \"missing-name\": \"off\" } }");
        using var shared = new Folder();
        using var f = Kit.Bad();
        using var link = new FolderLink(shared.At("lnk"), outside.Root);
        Assert.True(link.Made);
        Assert.Equal(1, f.Run("audit", f.Root, "--baseline", shared.At("lnk/b.json")).Exit);
        var r = f.Run("audit", f.Root, "--config", shared.At("lnk/c.json"));
        Assert.Equal(0, r.Exit);
        Assert.Contains("config: ", r.Err, StringComparison.Ordinal);
    }

    /// <summary>目前目錄也是一個範圍：連結在目前目錄底下（而掃描根在別處）一樣擋。</summary>
    [FolderLinkFact]
    public void An_explicit_input_behind_a_link_in_the_current_folder_is_refused()
    {
        using var outside = new Folder().Add("b.json", ValidBaseline);
        using var f = Kit.Bad();
        var here = Path.Combine(Directory.GetCurrentDirectory(), "xamla11y-cwd-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(here);
        try
        {
            using (var link = new FolderLink(Path.Combine(here, "lnk"), outside.Root))
            {
                Assert.True(link.Made);
                var r = f.Run("audit", f.Root, "--baseline", Path.Combine(here, "lnk", "b.json"));
                Assert.Equal(2, r.Exit);
                Assert.Contains("symbolic link or junction inside", r.Err, StringComparison.Ordinal);
            }
        }
        finally { Directory.Delete(here, recursive: true); }
    }

    /// <summary>檔案自己是連結（不是上層資料夾）也算；以前 --config 刻意照跟，這一條原本斷言的就是那個行為。</summary>
    [SymlinkFact]
    public void An_explicit_input_that_is_itself_a_link_is_refused()
    {
        using var outside = new Folder().Add("b.json", ValidBaseline).Add("c.json", "{ }");
        using var f = Kit.Bad();
        File.CreateSymbolicLink(f.At("b.json"), outside.At("b.json"));
        File.CreateSymbolicLink(f.At("c.json"), outside.At("c.json"));
        Assert.Equal(2, f.Run("audit", f.Root, "--baseline", f.At("b.json")).Exit);
        Assert.Equal(2, f.Run("audit", f.Root, "--config", f.At("c.json")).Exit);
    }

    /// <summary>紀錄入口的 --baseline、--config 同一條：範圍是畫面檔的資料夾。</summary>
    [FolderLinkFact]
    public void A_recording_input_behind_a_link_in_the_screen_folder_is_refused()
    {
        using var outside = new Folder().Add("b.json", new Baseline().ToJson()).Add("c.json", "{ }");
        using var f = Recording();
        using var link = new FolderLink(f.At("lnk"), outside.Root);
        Assert.True(link.Made);
        foreach (var args in new[] { new[] { "--baseline", f.At("lnk/b.json") }, ["--config", f.At("lnk/c.json")] })
        {
            var r = f.Run(["recording", f.At("normal.json"), f.At("fp.json"), f.At("e.json"), .. args]);
            Assert.Equal(2, r.Exit);
            Assert.Contains("symbolic link or junction inside", r.Err, StringComparison.Ordinal);
        }
        Assert.Equal(0, f.Run("recording", f.At("normal.json"), f.At("fp.json"), f.At("e.json"), "--baseline", outside.At("b.json")).Exit);
    }

    // ───────────────────────── F103：baseline 的大小上限 ─────────────────────────

    /// <summary>以前整份 ReadAllText，連到 /dev/zero 就讀到行程死掉（未處理的例外，不是 exit 2）。</summary>
    [Fact]
    public void An_oversized_baseline_is_refused_with_exit_2()
    {
        using var f = Kit.Bad().Add("b.json", ValidBaseline.TrimEnd() + new string(' ', Baseline.MaxBytes));
        var r = f.Run("audit", f.Root, "--baseline", f.At("b.json"), "--prune-baseline");
        Assert.Equal(2, r.Exit);
        Assert.Contains("cannot read baseline: the baseline is larger than 1 MiB, so it was not read", r.Err, StringComparison.Ordinal);
        Assert.True(new FileInfo(f.At("b.json")).Length > Baseline.MaxBytes);       // 沒有被 prune 改寫
        // 剛好在上限以下照讀
        f.Add("b.json", ValidBaseline.TrimEnd() + new string(' ', Baseline.MaxBytes - ValidBaseline.Length));
        Assert.True(new FileInfo(f.At("b.json")).Length <= Baseline.MaxBytes);
        Assert.Equal(1, f.Run("audit", f.Root, "--baseline", f.At("b.json")).Exit);
    }

    /// <summary>寫得出來、讀不回去的 baseline：寫的那一刻就說，不要等下一次 exit 2。</summary>
    [Fact]
    public void Writing_a_baseline_too_large_to_read_back_says_so()
    {
        var name = new string('n', 400);
        var body = string.Concat(Enumerable.Range(0, 2800).Select(i => $"<TextBox x:Name=\"{name}{i}\"/>"));
        using var f = new Folder().Add("M.xaml", Kit.Window(body));
        var w = f.Run("audit", f.Root, "--write-baseline", f.At("b.json"), "--min-coverage", "0");
        Assert.Equal(0, w.Exit);
        Assert.True(new FileInfo(f.At("b.json")).Length > Baseline.MaxBytes);
        Assert.Contains("note: this baseline is larger than 1 MiB, so --baseline will refuse it (exit 2)", w.Err, StringComparison.Ordinal);
        Assert.Equal(2, f.Run("audit", f.Root, "--baseline", f.At("b.json"), "--min-coverage", "0").Exit);
        // 小的不說
        using var small = Kit.Bad();
        Assert.DoesNotContain("larger than", small.Run("audit", small.Root, "--write-baseline", small.At("b.json")).Err, StringComparison.Ordinal);
    }

    // ───────────────────────── F102：紀錄入口不寫進連結的資料夾 ─────────────────────────

    [FolderLinkFact]
    public void A_recording_report_is_not_written_into_a_linked_folder()
    {
        using var outside = new Folder();
        using var f = Recording();
        using var link = new FolderLink(f.At("out"), outside.Root);
        Assert.True(link.Made);
        foreach (var args in new[] { new[] { "--json", f.At("out/r.json") }, ["--write-baseline", f.At("out/b.json")] })
        {
            var r = f.Run(["recording", f.At("normal.json"), f.At("fp.json"), f.At("e.json"), .. args]);
            Assert.Equal(2, r.Exit);
            Assert.Contains("symbolic link or junction; files are not written through links", r.Err, StringComparison.Ordinal);
        }
        Assert.Empty(Directory.GetFiles(outside.Root));
        // 不是連結的資料夾照寫，位元組跟以前一樣（沒有 BOM）
        Directory.CreateDirectory(f.At("real"));
        Assert.Equal(0, f.Run("recording", f.At("normal.json"), f.At("fp.json"), f.At("e.json"), "--json", f.At("real/r.json")).Exit);
        Assert.Equal((byte)'{', File.ReadAllBytes(f.At("real/r.json"))[0]);
    }

    /// <summary>拿 demo 的三份紀錄樣本放進暫存資料夾（連結要建在畫面檔的資料夾裡）。</summary>
    private static Folder Recording() => new Folder()
        .Add("normal.json", File.ReadAllText(Kit.RecordingSample("normal")))
        .Add("fp.json", File.ReadAllText(Kit.RecordingSample("expected-fingerprint")))
        .Add("e.json", File.ReadAllText(Kit.RecordingSample("expectations")));

    // ───────────────────────── 第三段 C12：--prune-baseline 數得到 WPF 以外的檔 ─────────────────────────

    private const string WinUiNs = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";
    private const string AvaloniaNs = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
    private const string MauiNs = "xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"";

    /// <summary>
    /// 以前只把 WPF 的檔算「讀過」，WinUI、Avalonia、.NET MAUI 的條目只要檔還在就永遠清不掉 ——
    /// 修好的那一筆之後又改回來，會被舊條目當成已知債蓋住。三個框架各一個：修掉一筆、留一筆，修掉的要被清掉。
    /// </summary>
    [Theory]
    [InlineData("WinUI", "U/Page.xaml", "<Page " + WinUiNs + "><StackPanel>{0}</StackPanel></Page>", "TextBox")]
    [InlineData("Avalonia", "A/V.axaml", "<UserControl " + AvaloniaNs + "><StackPanel>{0}</StackPanel></UserControl>", "TextBox")]
    [InlineData("MAUI", "M/P.xaml", "<ContentPage " + MauiNs + "><VerticalStackLayout>{0}</VerticalStackLayout></ContentPage>", "Entry")]
    public void Pruning_drops_what_is_gone_in_every_framework_the_audit_reads(string framework, string file, string page, string input)
    {
        string Page(params string[] names) => string.Format(page, string.Concat(names.Select(n => $"<{input} x:Name=\"{n}\"/>")));
        using var f = Kit.Good().Add(file, Page("gone", "kept"))
            .Add("A/App.axaml", $"<Application {AvaloniaNs}><Application.Styles><FluentTheme/></Application.Styles></Application>")
            .Add("M/M.csproj", "<Project><PropertyGroup><TargetFrameworks>net10.0-windows10.0.19041.0</TargetFrameworks></PropertyGroup></Project>");
        Assert.Equal(0, f.Run("audit", f.Root, "--write-baseline", f.At("b.json"), "--min-coverage", "0").Exit);
        string[] Ours() => [.. Baseline.Parse(File.ReadAllText(f.At("b.json"))).Known.Where(k => k.Contains("|" + file + "|", StringComparison.Ordinal))];
        Assert.True(Ours().Length == 2, $"{framework}: {string.Join(", ", Ours())}");

        f.Add(file, Page("kept"));
        var r = f.Run("audit", f.Root, "--baseline", f.At("b.json"), "--prune-baseline", "--min-coverage", "0");
        Assert.Contains("pruned 1 entries", r.Out, StringComparison.Ordinal);
        Assert.EndsWith("|kept", Assert.Single(Ours()), StringComparison.Ordinal);
    }

    /// <summary>只點名、不跑規則的方言（Xamarin.Forms）照舊不算讀過：它的條目不清。</summary>
    [Fact]
    public void Pruning_keeps_entries_of_files_no_rule_ran_on()
    {
        const string xf = "<ContentPage xmlns=\"http://xamarin.com/schemas/2014/forms\" xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"><Entry x:Name=\"e\"/></ContentPage>";
        using var f = Kit.Bad().Add("X/P.xaml", xf);
        f.Run("audit", f.Root, "--write-baseline", f.At("b.json"));
        var baseline = Baseline.Parse(File.ReadAllText(f.At("b.json")));
        baseline.Known.Add("input-no-name|X/P.xaml|Entry|e");
        baseline.Known.Add("input-no-name|Main.xaml|TextBox|gone");
        File.WriteAllText(f.At("b.json"), baseline.ToJson());
        Assert.Contains("pruned 1 entries", f.Run("audit", f.Root, "--baseline", f.At("b.json"), "--prune-baseline").Out, StringComparison.Ordinal);
        Assert.Contains("input-no-name|X/P.xaml|Entry|e", Baseline.Parse(File.ReadAllText(f.At("b.json"))).Known);
    }

    // ───────────────────────── 第三段：exit 3 那句話講對門檻是誰給的 ─────────────────────────

    [Fact]
    public void The_exit_3_message_names_where_the_threshold_came_from()
    {
        using var f = new Folder().Add("M.xaml", Kit.Window("<TextBox/><local:FancyButton/><local:FooButton/>")).Add("xamla11y.config.json", "{ \"minCoverage\": 50 }");
        var fromConfig = f.Run("audit", f.Root);
        Assert.Equal(3, fromConfig.Exit);
        Assert.Contains("resolution 33.3% is below the config file's minCoverage 50%", fromConfig.Err, StringComparison.Ordinal);
        Assert.DoesNotContain("--min-coverage 50", fromConfig.Err, StringComparison.Ordinal);
        Assert.Contains("可解析率 33.3% 低於設定檔的 minCoverage 50%", f.Run("audit", f.Root, "--lang", "zh-Hant").Err, StringComparison.Ordinal);
        // 旗標贏的時候講旗標
        Assert.Contains("resolution 33.3% is below --min-coverage 40%", f.Run("audit", f.Root, "--min-coverage", "40").Err, StringComparison.Ordinal);
        // 讀不懂的比例那一句也一樣
        f.Add("M.xaml", Kit.Window("<TextBox x:Name=\"a\"/>")).Add("Bad1.xaml", "<Window").Add("Bad2.xaml", "<Window");
        Assert.Contains("could not be parsed, above what the config file's minCoverage 50% allows", f.Run("audit", f.Root).Err, StringComparison.Ordinal);
        Assert.Contains("超過設定檔的 minCoverage 50% 容許的", f.Run("audit", f.Root, "--lang", "zh-Hant").Err, StringComparison.Ordinal);
    }
}

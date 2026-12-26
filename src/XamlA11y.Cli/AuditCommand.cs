using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;
using Text = XamlA11y.Core.Report.Text;

namespace XamlA11y.Cli;

internal static class AuditCommand
{
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var (opts, error) = Options.Parse(args);
        if (error is not null) { stderr.WriteLine(Text.Safe(error)); return 2; }
        if (opts.Root is null) { stderr.WriteLine("audit needs a root directory"); return 2; }
        if (opts.Write || opts.Guess) { stderr.WriteLine("--write and --guess belong to 'xamla11y fix'"); return 2; }
        // ⚠ audit 沒有旗標白名單（walk 與 fix 有），所以 Options 新收的旗標在這裡會被**默默忽略**。
        //   這三個是第二個入口的輸入，加進 Options 的那一刻就在這裡開了一個洞：`audit . --screen x`
        //   會照常稽核專案、一個字都不提那份畫面資料 —— 那正是「默默忽略比報錯糟」。
        if (Options.RecordingFlag(opts) is { } recording) { stderr.WriteLine(recording); return 2; }
        if (Target.Resolve(opts) is { } wrong) { stderr.WriteLine(Text.Safe(wrong)); return 2; }
        if (opts.Baseline is not null && opts.WriteBaseline is not null) { stderr.WriteLine("--baseline and --write-baseline cannot be combined"); return 2; }
        if (opts.WriteBaseline is not null && (opts.Json ?? opts.Sarif ?? opts.Md ?? opts.Html) is not null || opts is { WriteBaseline: not null, MsBuild: true })
        { stderr.WriteLine("--write-baseline only writes the baseline; run again for the reports"); return 2; }
        if (opts.PruneBaseline && opts.Baseline is null) { stderr.WriteLine("--prune-baseline needs --baseline <file>"); return 2; }
        if (opts.Only.Count > 0 && (opts.WriteBaseline is not null || opts.PruneBaseline)) { stderr.WriteLine("--only looks at a part of the project; write or prune the baseline for all of it"); return 2; }
        // ⚠ 先問連結、再問在不在（File.Exists 已經照著連結去看了）。Setup.LinkedInput 那段註解：範圍裡的連結 exit 2，外面的照跟
        if (opts.Baseline is not null && Setup.LinkedInput("--baseline", opts.Baseline, [opts.Root!]) is { } linked) { stderr.WriteLine(linked); return 2; }
        if (opts.Baseline is not null && !File.Exists(opts.Baseline)) { stderr.WriteLine($"baseline not found: {Text.Safe(opts.Baseline)}"); return 2; }

        if (OverwritesItself(opts) is { } clash) { stderr.WriteLine(Text.Safe(clash)); return 2; }

        if (Setup.Load(opts, stderr) is not { } setup) return 2;
        var (_, scope, lang) = setup;

        var project = setup.LoadProject(opts);
        var auditOptions = setup.Audit;
        var result = Auditor.Run(project, auditOptions);
        var info = opts.Html is not null || opts.Json is not null ? ReportInfo.For(opts.Root, opts.Title) : null;

        if (opts.Only.Count > 0)
        {
            var (files, missing) = Target.Files(opts, project);
            if (missing is not null) { stderr.WriteLine(Text.Safe(missing)); return 2; }
            result = result.Only(files);
        }

        // ── baseline ──
        if (opts.WriteBaseline is not null)
        {
            // 什麼都沒看到的時候寫出一份空的 baseline，等於替「沒檢查」蓋章
            if (Trust.Why(result, double.Epsilon, lang) is { } empty) { stderr.WriteLine(empty); stderr.WriteLine("baseline not written"); return 3; }
            var written = Baseline.From(result.Findings, DateOnly.FromDateTime(DateTime.Now)).ToJson();
            if (!TryWrite(opts.WriteBaseline, written, stderr)) return 2;
            stdout.WriteLine(lang.T($"wrote baseline with {result.Findings.Count} known finding(s) → {Text.Safe(opts.WriteBaseline)}", $"寫好 baseline，記下 {result.Findings.Count} 筆已知的 → {Text.Safe(opts.WriteBaseline)}"));
            // 照著接下去跑會是 exit 2（--baseline 有上限）：現在就講，跟下面 exit 3 那句同一個理由
            if (System.Text.Encoding.UTF8.GetByteCount(written) > Baseline.MaxBytes)
                stderr.WriteLine(lang.T($"note: this baseline is larger than {Baseline.MaxBytes / 1024 / 1024} MiB, so --baseline will refuse it (exit 2). Turn off the kinds you do not gate on in the config file's rules, or give each part of the project its own root folder and baseline.",
                    $"注意：這份 baseline 超過 {Baseline.MaxBytes / 1024 / 1024} MiB，--baseline 會拒絕讀它（exit 2）。在設定檔的 rules 關掉不擋的種類，或把專案分成幾個根資料夾、各用一份 baseline。"));
            // 照著接下去跑會是 exit 3：現在就講
            if (Trust.Why(result, opts.MinCoverage, lang, opts.MinCoverageFromConfig) is { } soon)
                stderr.WriteLine(lang.T($"note: a run with this baseline exits 3: {Text.Safe(soon)}. Declare the controls it does not know with treatAs, or lower --min-coverage.", $"注意：用這份 baseline 跑會是 exit 3：{Text.Safe(soon)}。用 treatAs 說明它不認得的控制項，或調低 --min-coverage。"));
            return 0;
        }

        IReadOnlyList<Finding> reported = result.Findings;
        var baselined = 0;
        var stale = 0;
        if (opts.Baseline is not null)
        {
            try
            {
                // 有上限（Baseline.MaxBytes）：以前整份 ReadAllText，連到 /dev/zero 就讀到行程死掉（資安掃描 F103）
                var baseline = Baseline.Load(opts.Baseline);
                (reported, baselined, stale) = baseline.Split(result.Findings);
                if (opts.Only.Count > 0) stale = 0;      // 別的檔案的沒有看
                if (opts.PruneBaseline && stale > 0)
                {
                    // 看不到不等於修好：不可信、一筆都對不上的時候不動它
                    if (Trust.Why(result, opts.MinCoverage, lang, opts.MinCoverageFromConfig) is { } unsure) { stderr.WriteLine(lang.T("baseline not pruned: ", "baseline 沒有動：") + Text.Safe(unsure)); }
                    else if (baselined == 0) { stderr.WriteLine(lang.T("baseline not pruned: none of its entries match (written for another root folder?)", "baseline 沒有動：一筆都對不上（是不是在別的資料夾寫的？）")); }
                    else
                    {
                        var off = Kinds.All.Where(k => auditOptions.SeverityOf(k) == Severity.Off).Select(k => k.Slug).ToHashSet(StringComparer.Ordinal);
                        // 「讀過」= 規則真的跑過的檔：WPF 之外，WinUI／UWP、Avalonia、.NET MAUI 的檔也跑規則、也報 finding。
                        // ⚠ 以前只數 project.Docs（WPF），那三種檔的條目只要檔還在就永遠清不掉 —— 修好又改回來的那一筆
                        //   會被舊的條目當成已知債蓋住（資安掃描第三段 C12）。只點名、不跑規則的（Xamarin.Forms）照舊不算。
                        var read = project.Docs.Concat(project.NamesOnlyDocs).Concat(project.AvaloniaDocs).Concat(project.MauiDocs)
                            .Select(d => d.File).ToHashSet(StringComparer.Ordinal);
                        // 同一個檔案、同一種元素變成「不知道」「不判」的：說不準是不是它
                        var vague = result.Judgements.Where(j => j.Verdict is Verdict.Blocked or Verdict.NotJudged).Select(j => (j.Check, j.File, j.Element.Name.LocalName)).ToHashSet();
                        // 字串先擋（InsideRoot），再由外往內一段一段看有沒有連結，最後才問檔案在不在（Links.Inside）：
                        // 中間某一段是連到 \\host\share 的連結時，直接 File.Exists 那一下就連出去了（自動安全審查第二輪）
                        bool Gone(string file) => read.Contains(file) || !InsideRoot(opts.Root!, file) || Core.Xaml.Links.Inside(opts.Root!, file) is null;
                        var pruned = baseline.Prune(result.Findings, DateOnly.FromDateTime(DateTime.Now), (kind, file, element) =>
                            off.Contains(kind) || file.Length > 0 && file != "(class)" && !Gone(file)
                            || Kinds.Checks.Any(c => Kinds.CountedIn(c.Id).Any(k => k.Slug == kind) && vague.Contains((c.Id, file, element))));
                        if (!TryWrite(opts.Baseline, pruned.ToJson(), stderr)) return 2;
                        stdout.WriteLine(lang.T($"pruned {baseline.Known.Count - pruned.Known.Count} entries from {Text.Safe(opts.Baseline)}", $"從 {Text.Safe(opts.Baseline)} 拿掉 {baseline.Known.Count - pruned.Known.Count} 筆"));
                        stale -= baseline.Known.Count - pruned.Known.Count;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
            {
                stderr.WriteLine($"cannot read baseline: {Text.Safe(ex.Message)}");
                return 2;
            }
        }

        // ── 結論 ──
        // ⚠ 「結果不可信」排在「有沒有 finding」前面：只看到三成就說「沒問題」是謊報健康
        var why = Trust.Why(result, opts.MinCoverage, lang, opts.MinCoverageFromConfig);
        var blocking = reported.Count(f => f.Severity >= opts.FailOn);
        var exit = why is not null ? 3 : blocking > 0 ? 1 : 0;

        ConsoleReport.Print(stdout, result, reported, stale, lang);
        if (why is not null) stderr.WriteLine("\n" + Text.Safe(why));
        else if (blocking > 0)
        {
            stderr.WriteLine("\n" + lang.T($"{blocking} finding(s) at or above '{Text.Slug(opts.FailOn)}'", $"{blocking} 筆在 '{Text.Slug(opts.FailOn)}' 以上"));
            // 第一次跑常是幾十筆：一上來就紅的閘門會被關掉
            if (opts.Baseline is null && blocking >= 10)
                stderr.WriteLine(lang.T("first run on this project? record these as known with --write-baseline <file>, then run with --baseline <file> to fail only on new ones", "第一次在這個專案跑？用 --write-baseline <檔> 記成已知，之後用 --baseline <檔> 只擋新增的"));
        }

        if (opts.Json is not null && !TryWrite(opts.Json, JsonReport.Create(result, reported, baselined, Program.Version(), exit, info), stderr)) return 2;
        if (opts.Sarif is not null && !TryWrite(opts.Sarif, SarifReport.Create(reported, Program.Version(), scope), stderr)) return 2;
        if (opts.Md is not null && !TryWrite(opts.Md, MarkdownReport.Create(result, reported, exit, baselined, why, lang, Known(result, reported)), stderr)) return 2;
        if (opts.Html is not null && !TryWrite(opts.Html, HtmlReport.Create(result, reported, exit, baselined, why, Program.Version(), lang, stale, Known(result, reported), info), stderr)) return 2;
        foreach (var path in new[] { opts.Json, opts.Sarif, opts.Md, opts.Html })
            if (path is not null) stdout.WriteLine(lang.T("wrote ", "寫好 ") + Text.Safe(path));
        if (opts.MsBuild) stdout.Write(MsBuildReport.Create(reported, opts.Root, opts.FailOn, exit));
        return exit;
    }

    /// <summary>
    /// 輸出路徑撞到自己的輸入（<c>--baseline</c>、設定檔），或兩個輸出撞同一個檔：回那一句話；沒撞回 null。
    ///
    /// ⚠ 以前 <c>audit . --baseline b.json --json b.json</c> exit 0，然後 b.json 變成一份報告，下一次 <c>--baseline b.json</c>
    ///   就 exit 2「cannot read baseline」；<c>--md xamla11y.config.json</c> 把設定檔寫成 Markdown。紀錄入口早就擋
    ///   （<c>RecordingCommand</c> 那一句），這裡照它：比完整路徑，Windows 不分大小寫。
    /// ⚠ 預設的設定檔位置**不存在也算**：寫一份報告到那裡，下一次它就被當成設定檔讀。
    /// ⚠ <c>--prune-baseline</c> 寫回 <c>--baseline</c> 是它本來的工作，不算撞。
    /// </summary>
    private static string? OverwritesItself(Options opts)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        try
        {
            var inputs = new[] { opts.Baseline, opts.Config ?? Path.Combine(opts.Root!, A11yConfig.DefaultFileName) }
                .OfType<string>().Select(Path.GetFullPath).ToArray();
            var outputs = new[] { opts.Json, opts.Sarif, opts.Md, opts.Html, opts.WriteBaseline }.OfType<string>().ToArray();
            if (outputs.FirstOrDefault(o => inputs.Contains(Path.GetFullPath(o), comparer)) is { } hit)
                return $"an output path would overwrite an audit input: {hit}";
            if (outputs.GroupBy(Path.GetFullPath, comparer).FirstOrDefault(g => g.Count() > 1) is { } twice)
                return $"two outputs would write the same file: {twice.First()}";
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return $"not a valid path: {ex.Message}";
        }
        return null;
    }

    /// <summary>baseline 蓋住的：還沒修的問題。</summary>
    private static IReadOnlyList<Finding> Known(AuditResult r, IReadOnlyList<Finding> reported) => [.. r.Findings.Except(reported)];

    /// <summary>
    /// baseline 的鍵裡那一段檔名是 repo 的內容（PR 改得到），所以去碰檔案系統之前先確定它是掃描根底下的一個相對路徑。
    /// ⚠ <c>Path.Combine(root, "//host/share/x")</c> 回的是第二個引數本身，而 Windows 上 <c>File.Exists</c> 一個 UNC 路徑
    ///   會替使用者連線、送出帳號（自動安全審查抓到的；<c>ReportInfo</c> 讀 .git 時擋的是同一件事）。
    ///   有根的、帶磁碟代號或 ':' 的、帶反斜線的、有 <c>..</c> 那一段的，一律當成「不在這裡」—— 這支工具自己寫的鍵不會長那樣。
    /// </summary>
    internal static bool InsideRoot(string root, string file)
    {
        if (file.Length == 0 || Path.IsPathRooted(file) || file.StartsWith('/') || file.Contains(':') || file.Contains('\\')) return false;
        if (file.Split('/').Any(part => part == "..")) return false;
        return Path.GetFullPath(Path.Combine(root, file)).StartsWith(FolderPrefix(root), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    /// <summary>資料夾的完整路徑，結尾一個分隔符（「C:\」「/」本來就有，不再多加一個）：拿來比「在不在底下」。</summary>
    internal static string FolderPrefix(string folder)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return Path.EndsInDirectorySeparator(full) ? full : full + Path.DirectorySeparatorChar;
    }

    internal static bool TryWrite(string path, string content, TextWriter stderr)
    {
        try
        {
            // 暫存檔再換上去：不照著輸出位置上的連結寫（Output 的註解）
            Output.Write(path, new System.Text.UTF8Encoding(false).GetBytes(content));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            stderr.WriteLine($"cannot write {Text.Safe(path)}: {Text.Safe(ex.Message)}");
            return false;
        }
    }
}

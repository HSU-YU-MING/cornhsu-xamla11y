using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;
using XamlA11y.Core.Xaml;
using Text = XamlA11y.Core.Report.Text;

namespace XamlA11y.Cli;

/// <summary>設定檔、標準、語言：每個指令都一樣。</summary>
internal sealed record Setup(A11yConfig Config, Scope Scope, Lang Lang)
{
    public AuditOptions Audit => new() { Severities = Config.Severities, Scope = Scope, ThemeShowsFocus = Config.ThemeShowsFocus ?? false };

    /// <summary>旗標 &gt; 設定檔 &gt; 預設。設定檔有問題就印出來、回 null。</summary>
    /// <param name="roots">被檢查的資料夾（預設是 <c>opts.Root</c>；紀錄入口給每一份畫面檔的資料夾），<see cref="LinkedInput"/> 用。</param>
    public static Setup? Load(Options opts, TextWriter stderr, IReadOnlyList<string>? roots = null)
    {
        var config = new A11yConfig();
        var path = opts.Config ?? Path.Combine(opts.Root!, A11yConfig.DefaultFileName);
        // ⚠ 要在 File.Exists 之前問：File.Exists 已經是照著連結去看了（連到 \\host\share 時那一下就送出帳號）
        if (opts.Config is not null && LinkedInput("--config", opts.Config, roots ?? [opts.Root!]) is { } linked) { stderr.WriteLine(linked); return null; }
        if (opts.Config is not null && !File.Exists(opts.Config)) { stderr.WriteLine($"config file not found: {Text.Safe(opts.Config)}"); return null; }
        if (File.Exists(path))
        {
            // ⚠ 預設的那一份在掃描根裡，是 repo 的內容（PR 放得進來）：連結不跟，跟掃描的檔同一條（XamlFiles.IsFileLink）。
            //   以前照著連結讀，讀到 repo 外面的檔、再把讀不懂的那段印進 CI 的紀錄（自動安全審查抓到的）。
            // ⚠ --config 以前「是跑的人自己指的，照舊跟連結」。2026-12-26 起不是了（維護者定的，資安掃描 F103 與第三段的問題）：
            //   Action 的 config 輸入就是 --config，而它指的是 checkout 裡的檔 —— PR 換得掉。所以明寫的那一份走 LinkedInput：
            //   連結落在掃描根、目前目錄或 git checkout 裡就 exit 2，三者外面的照舊跟。
            if (opts.Config is null && XamlA11y.Core.Xaml.XamlFiles.IsFileLink(path))
            {
                stderr.WriteLine($"{Text.Safe(path)} is a symbolic link; a config file inside the folder being checked is not read through a link");
                return null;
            }
            var (loaded, problems) = A11yConfig.Load(path);
            if (problems.Count > 0)
            {
                stderr.WriteLine($"{Text.Safe(path)} has {problems.Count} problem(s):");
                foreach (var p in problems) stderr.WriteLine("  " + Text.Safe(p.ToString()));
                return null;
            }
            config = loaded!;
            stderr.WriteLine($"config: {Text.Safe(path)}");
        }
        if (!opts.Given.Contains("--min-coverage") && config.MinCoverage is { } mc) (opts.MinCoverage, opts.MinCoverageFromConfig) = (mc, true);
        return new Setup(config,
            new Scope(Standard.ById(opts.Standard ?? config.Standard ?? "") ?? Scope.Default.Standard, opts.Level ?? config.Level ?? Scope.Default.Level),
            Lang.ById(opts.Language ?? config.Language ?? "") ?? Lang.En);
    }

    /// <summary>
    /// 命令列明寫的輸入檔（<c>--config</c>、<c>--baseline</c>；Action 的 <c>config</c>、<c>baseline</c> 輸入就是這兩個旗標）：
    /// 它自己或上面某一層資料夾是連結（符號連結、junction），**而那個連結落在**被檢查的資料夾、目前目錄或 git checkout 裡 → 回那一句話（exit 2）；
    /// 不是回 null。
    /// ⚠ 判斷「是不是連結」只用 <see cref="Links.OnTheWay"/>（Output.Write 寫檔前問的同一個），不另寫一條規則：
    ///   對每一個包住這個路徑的範圍各問一次，問的就是「從那個範圍往下到這個檔，由外往內有沒有一段是連結」。
    /// ⚠ 三個範圍外面的連結照舊跟（維護者定的）：跑的人自己指到 /shared/configs 之類的地方是正常用法，那不是 PR 換得到的。
    /// ⚠ 要在 File.Exists、開檔之前問。
    /// </summary>
    internal static string? LinkedInput(string flag, string path, IEnumerable<string> roots)
    {
        try
        {
            var full = Path.GetFullPath(path);
            var scopes = roots.Select(Path.GetFullPath).ToList();
            scopes.AddRange(scopes.Select(Checkout).OfType<string>().ToList());
            scopes.Add(Directory.GetCurrentDirectory());
            foreach (var scope in scopes)
                if (full.StartsWith(AuditCommand.FolderPrefix(scope), OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)
                    && Links.OnTheWay(scope, full) is { } link)
                    return $"{flag} {Text.Safe(path)}: {Text.Safe(link)} is a symbolic link or junction inside the folder being checked, the current folder or the git checkout; {flag} is not read through a link there";
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException or IOException or UnauthorizedAccessException) { }
        return null;
    }

    /// <summary>
    /// 往上最近的 git checkout（有 <c>.git</c> 那一層，資料夾或 worktree 的檔都算）；沒有回 null。
    /// ⚠ <c>.git</c> 先問是不是連結（不跟過去），是的話也算 checkout 的記號 —— 跟 <c>ReportInfo</c> 讀 .git 時同一個順序。
    /// </summary>
    internal static string? Checkout(string folder)
    {
        for (var dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)); dir is not null; dir = Path.GetDirectoryName(dir))
        {
            var git = Path.Combine(dir, ".git");
            if (Links.IsLink(git) || Directory.Exists(git) || File.Exists(git)) return dir;
        }
        return null;
    }

    /// <param name="labelNames">只有 fix 要（<see cref="Project.CodeNamesLabel"/>）；audit 與 walk 不收。</param>
    public Project LoadProject(Options opts, IReadOnlyDictionary<string, string>? replaced = null, bool labelNames = false) =>
        Project.Load(opts.Root!, [.. opts.Exclude, .. Config.Exclude ?? []], Config.TreatAs, replaced, labelNames);
}

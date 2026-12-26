using System.Text.Json;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;
using Text = XamlA11y.Core.Report.Text;

namespace XamlA11y.Cli;

internal static class RecordingCommand
{
    private const long MaxInputBytes = 8 * 1024 * 1024;
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
    {
        "--json", "--lang", "--standard", "--level", "--config", "--fail-on",
        "--baseline", "--write-baseline", "--prune-baseline",
        "--screen", "--expect-fingerprint", "--expectations"
    };

    /// <summary>
    /// 兩種寫法都認：三個位置參數（0.1 就有的，不能拿掉），或
    /// <c>--screen … --expect-fingerprint … --expectations …</c>。
    ///
    /// ⚠ 四件套對齊：旗標那一組是**四支共同的寫法**，而且方向只能是「加」。
    /// 另外三支的第二個入口只能是旗標 —— XamlContrast 與 XamlKeys 的第一個位置參數是掃描根，
    /// 裸的 <c>screen</c> 關鍵字會跟同名資料夾撞，而命令列語法是 XamlContrast 1.x 的凍結面
    /// （第 1 面），所以它永遠加不了子指令。這支的子指令與位置參數先有，所以是加別名、不是改名
    /// （跟 <c>rules</c>／<c>--rules</c> 同一個處理）。
    ///
    /// ⚠ 兩種寫法**不可以混用**。混著給的話「哪一個贏」沒有一個不會讓人猜錯的答案，
    /// 而猜錯的代價是讀了另一份畫面資料還以為讀的是這一份。
    /// </summary>
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var positional = args.Length > 0 && !args[0].StartsWith('-');
        if (positional && (args.Length < 3 || args[..3].Any(arg => arg.StartsWith('-'))))
            return Error("recording needs a screen file, an expected fingerprint file, and a scenario expectations file");
        var (opts, error) = Options.Parse(positional ? args[3..] : args);
        if (error is not null) return Error(error);
        if (opts.Root is not null)
            return Error(positional
                ? "unexpected positional argument after the scenario expectations file"
                : $"unexpected positional argument: {opts.Root} -- with --screen the three inputs are flags");
        if (opts.Given.FirstOrDefault(s => !Supported.Contains(s)) is { } unsupported)
            return Error($"{unsupported} is not supported by 'xamla11y recording'");

        string[] screenPaths;
        string fingerprintPath, expectationsPath;
        if (positional)
        {
            // 混用是用法錯誤，不是「旗標贏」或「位置參數贏」—— 讀錯一份畫面資料不會有人發現
            if (opts.Screens.Count > 0 || opts.ExpectFingerprint is not null || opts.Expectations is not null)
                return Error("give the three inputs either as positional arguments or as --screen/--expect-fingerprint/--expectations, not both");
            (screenPaths, fingerprintPath, expectationsPath) = ([args[0]], args[1], args[2]);
        }
        else
        {
            if (opts.Screens.Count == 0 || opts.ExpectFingerprint is null || opts.Expectations is null)
                return Error("--screen needs --expect-fingerprint <file> and --expectations <file> as well");
            (screenPaths, fingerprintPath, expectationsPath) = ([.. opts.Screens], opts.ExpectFingerprint, opts.Expectations);
        }
        if (opts.PruneBaseline && opts.Baseline is null) return Error("--prune-baseline needs --baseline <file>");
        if (opts.WriteBaseline is not null && (opts.Baseline is not null || opts.Json is not null))
            return Error("--write-baseline cannot be combined with --baseline or --json");

        // ⚠ --screen 給好幾次（四件套一致：同一個情境的每個組合各一份）：每一份各自判，合起來回最糟的退出碼。
        //   JSON 報告的形狀是「一份紀錄」（只有一組 scenario／fingerprint／decisions），所以 --json 跟多份畫面一起給是用法錯誤。
        //   baseline 不一樣：0.7 起鍵帶整個組合（recording:<情境>@<平台/語言/主題/…>|規則|節點），每一份的鍵分得開，
        //   所以 --write-baseline 寫全部的聯集、--prune-baseline 只清這次錄到的那幾個組合。
        //   ⚠ 0.6 的鍵不帶組合：同一個 baseline 套到每一份，淺色主題記下的已知債把深色主題的同一筆也蓋掉（2026-12-25 資安掃描）。
        var several = screenPaths.Length > 1;
        if (several && opts.Json is not null)
            return Error("with more than one --screen --json is not available: the JSON report holds one recording; run it one screen at a time");
        if (screenPaths.Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal).Count() != screenPaths.Length)
            return Error("the same --screen file was given twice");

        try
        {
            var inputs = screenPaths.Concat(new[] { fingerprintPath, expectationsPath, opts.Baseline, opts.Config }.OfType<string>()).Select(Path.GetFullPath).ToArray();
            var pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            if (new[] { opts.Json, opts.WriteBaseline }.OfType<string>().Any(p => inputs.Contains(Path.GetFullPath(p), pathComparer))
                || opts.PruneBaseline && inputs.Take(screenPaths.Length + 2).Contains(Path.GetFullPath(opts.Baseline!), pathComparer))
                return Error("an output path would overwrite a recording input");

            // 設定檔在畫面檔的資料夾找（docs/four-tools.md）。好幾份畫面在不同資料夾、其中有一個放了設定檔時，
            // 「用哪一份」沒有不讓人猜錯的答案 —— 要 --config 講明。
            var folders = screenPaths.Select(p => Path.GetDirectoryName(Path.GetFullPath(p))!).Distinct(pathComparer).ToArray();
            if (opts.Config is null && folders.Length > 1 && folders.Any(f => File.Exists(Path.Combine(f, A11yConfig.DefaultFileName))))
                return Error($"the --screen files are in different folders and at least one has {A11yConfig.DefaultFileName}; give --config <file> so every screen is judged with the same settings");
            opts.Root = folders[0];
            // 明寫的 --baseline 跟 audit 同一條（Setup.LinkedInput）：被檢查的範圍是每一份畫面檔的資料夾。--config 在 Setup.Load 裡問
            if (opts.Baseline is not null && Setup.LinkedInput("--baseline", opts.Baseline, folders) is { } linked) return Error(linked);
            if (Setup.Load(opts, stderr, folders) is not { } setup) return 2;
            ScreenFingerprint expected;
            ScenarioExpectations scenario;
            using (var fingerprint = Open(fingerprintPath)) expected = ScreenRecording.ReadFingerprint(fingerprint);
            using (var expectations = Open(expectationsPath)) scenario = ScenarioExpectations.Read(expectations);
            // 全部讀完、判完才印：第三份讀不懂是 exit 2，前兩份的報告不能已經印出去
            var results = new List<RecordingResult>();
            foreach (var screenPath in screenPaths)
            {
                using var input = Open(screenPath);
                results.Add(Auditor.Run(ScreenRecording.Read(input), expected, scenario, setup.Audit));
            }
            // 兩份畫面量的是同一個組合：鍵撞在一起，baseline 分不出是哪一份的 —— 多半是同一次匯出被複製了一份
            if (results.GroupBy(x => x.Combination, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice)
                return Error($"two --screen files record the same combination ({twice.Key}); give each combination once");
            var whys = results.Select(x => Trust.Why(x, setup.Lang)).ToList();
            var why = whys.FirstOrDefault(w => w is not null);
            var today = DateOnly.FromDateTime(DateTime.Now);
            var findings = results.SelectMany(x => x.Findings).ToList();
            if (opts.WriteBaseline is not null)
            {
                // 跟 audit 同一套說法：不可信就不寫、exit 3、說「baseline not written」；寫了就說寫了幾筆、寫到哪。
                // ⚠ 以前成功時一個字都不印，不可信時印了報告與理由、卻不說沒寫 —— CI 的下一步要用的檔不存在，沒人知道。
                // 好幾份時任何一份不可信就整份不寫：只寫可信的那幾份，下一次另外幾個組合的已知債全部變成「新的」。
                if (why is not null)
                {
                    for (var i = 0; i < results.Count; i++)
                        if (whys[i] is { } one) stderr.WriteLine(several ? $"{Text.Safe(screenPaths[i])}: {Text.Safe(one)}" : Text.Safe(one));
                    stderr.WriteLine("baseline not written");
                    return 3;
                }
                Write(opts.WriteBaseline, Baseline.From(findings, today).ToJson());
                stdout.WriteLine(setup.Lang.T($"wrote baseline with {findings.Count} known finding(s) → {Text.Safe(opts.WriteBaseline)}",
                    $"寫好 baseline，記下 {findings.Count} 筆已知的 → {Text.Safe(opts.WriteBaseline)}"));
                return 0;
            }

            var known = new HashSet<string>(StringComparer.Ordinal);
            if (opts.Baseline is not null)
            {
                using var file = Open(opts.Baseline);
                using var reader = new StreamReader(file);
                var baseline = Baseline.Parse(reader.ReadToEnd());
                // 0.6 寫的鍵第二段只有 recording:<情境>，對不上任何一份 —— 照讀的話每一筆已知債都變成「新的」，
                // 而 --prune-baseline 又永遠清不掉它們。說清楚、叫人重寫，不要讓 CI 紅成一片才去猜原因。
                var legacy = RecordingResult.ScopeOf(scenario.Scenario);
                if (baseline.Scopes.Contains(legacy, StringComparer.Ordinal))
                    return Error($"the baseline has recording keys without the combination ({legacy}), written before xamla11y 0.7; rewrite it with --write-baseline");
                known.UnionWith(baseline.Known);
                if (opts.PruneBaseline && why is null)
                {
                    var kinds = Kinds.Recorded.Select(k => k.Slug).ToHashSet(StringComparer.Ordinal);
                    var scopes = results.Select(x => x.BaselineScope).ToHashSet(StringComparer.Ordinal);
                    var off = results[0].Off;
                    var pruned = baseline.Prune(findings, today, (kind, scope, _) =>
                        !scopes.Contains(scope) || !kinds.Contains(kind) || off.Contains(kind));
                    reader.Close();
                    if (pruned.Known.Count != baseline.Known.Count)
                        Write(opts.Baseline, pruned.ToJson());
                }
            }

            var worst = 0;
            for (var i = 0; i < results.Count; i++)
            {
                var one = results[i];
                var oneWhy = Trust.Why(one, setup.Lang);
                var gated = one.Findings.Any(f => f.Severity >= opts.FailOn && !known.Contains(f.BaselineKey))
                    || opts.FailOn == Severity.Warn && one.Decisions.Any(d => d.Stage == "activation");
                var exit = oneWhy is not null ? 3 : gated ? 1 : 0;
                // 只有一份時輸出跟以前一個字都不差；好幾份時每一份前面標是哪個檔
                if (several)
                {
                    if (i > 0) stdout.WriteLine();
                    stdout.WriteLine($"── {Text.Safe(screenPaths[i])}");
                }
                RecordingReport.Print(stdout, one, known, setup.Lang);
                if (oneWhy is not null) stderr.WriteLine(several ? $"{Text.Safe(screenPaths[i])}: {oneWhy}" : oneWhy);
                if (opts.Json is not null)
                    Write(opts.Json, RecordingReport.Create(one, known, Program.Version(), exit, Trust.Why(one, Lang.En)));
                // 最糟的：不可信（3）蓋過擋下（1）蓋過通過（0）
                worst = Math.Max(worst, exit);
            }
            return worst;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            return Error(ex.Message);
        }

        int Error(string message) { stderr.WriteLine(Text.Safe(message)); return 2; }
    }

    private static FileStream Open(string path)
    {
        var stream = File.OpenRead(path);
        if (stream.Length <= MaxInputBytes) return stream;
        stream.Dispose();
        throw new InvalidDataException("recording inputs must be at most 8 MiB each");
    }

    /// <summary>
    /// 走 <see cref="Output.Write"/>，跟 audit、fix 同一條路：目的地的資料夾（目前目錄往下那一路）有一段是連結就不寫（exit 2）。
    /// ⚠ 以前這裡自己寫一份「暫存檔再換上去」，少了資料夾那一道：PR 把 <c>reports/</c> 換成連到別處的連結，
    ///   <c>--json reports/a11y.json</c> 就寫到別處去（資安掃描 F102）。不要再寫第二份。
    ///   位元組跟以前一樣（StreamWriter 預設是沒有 BOM 的 UTF-8）。
    /// </summary>
    private static void Write(string path, string content) => Output.Write(path, new System.Text.UTF8Encoding(false).GetBytes(content));
}

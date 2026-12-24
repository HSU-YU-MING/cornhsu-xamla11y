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
        //   但 JSON 報告與 baseline 的形狀是「一份紀錄」：報告只有一組 scenario／fingerprint／decisions，
        //   baseline 的鍵（recording:<情境>|規則|節點）不帶組合，寫進去就分不出是哪個主題的、修掉一個主題也刪不掉。
        //   硬湊會讓 baseline 默默變成「任一組合有就算已知」，所以這幾個旗標跟多份畫面一起給是用法錯誤，不是猜一個意思。
        //   （另外三支的 --screen 本來就只有主控台與退出碼。）--baseline 只讀、套到每一份都是同一個意思，照收。
        var several = screenPaths.Length > 1;
        if (several && (opts.Json is not null || opts.WriteBaseline is not null || opts.PruneBaseline))
            return Error("with more than one --screen only the console report and the exit code are available: --json, --write-baseline and --prune-baseline hold one recording; run them one screen at a time");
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
            if (Setup.Load(opts, stderr) is not { } setup) return 2;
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
            var r = results[0];
            var why = Trust.Why(r, setup.Lang);
            var today = DateOnly.FromDateTime(DateTime.Now);
            var findings = r.Findings;
            if (opts.WriteBaseline is not null)
            {
                // 跟 audit 同一套說法：不可信就不寫、exit 3、說「baseline not written」；寫了就說寫了幾筆、寫到哪。
                // ⚠ 以前成功時一個字都不印，不可信時印了報告與理由、卻不說沒寫 —— CI 的下一步要用的檔不存在，沒人知道。
                if (why is not null)
                {
                    stderr.WriteLine(Text.Safe(why));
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
                known.UnionWith(baseline.Known);
                if (opts.PruneBaseline && why is null)
                {
                    var kinds = Kinds.Recorded.Select(k => k.Slug).ToHashSet(StringComparer.Ordinal);
                    var pruned = baseline.Prune(findings, today, (kind, scope, _) =>
                        scope != r.BaselineScope || !kinds.Contains(kind) || r.Off.Contains(kind));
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

    private static void Write(string path, string content)
    {
        var destination = Path.GetFullPath(path);
        var temp = Path.Combine(Path.GetDirectoryName(destination)!, $".xamla11y-{Guid.NewGuid():N}.tmp");
        using var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (var writer = new StreamWriter(file)) writer.Write(content);
            File.Move(temp, destination, overwrite: true);
        }
        finally
        {
            file.Dispose();
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}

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

        string screenPath, fingerprintPath, expectationsPath;
        if (positional)
        {
            // 混用是用法錯誤，不是「旗標贏」或「位置參數贏」—— 讀錯一份畫面資料不會有人發現
            if (new[] { opts.Screen, opts.ExpectFingerprint, opts.Expectations }.OfType<string>().Any())
                return Error("give the three inputs either as positional arguments or as --screen/--expect-fingerprint/--expectations, not both");
            (screenPath, fingerprintPath, expectationsPath) = (args[0], args[1], args[2]);
        }
        else
        {
            if (opts.Screen is null || opts.ExpectFingerprint is null || opts.Expectations is null)
                return Error("--screen needs --expect-fingerprint <file> and --expectations <file> as well");
            (screenPath, fingerprintPath, expectationsPath) = (opts.Screen, opts.ExpectFingerprint, opts.Expectations);
        }
        if (opts.PruneBaseline && opts.Baseline is null) return Error("--prune-baseline needs --baseline <file>");
        if (opts.WriteBaseline is not null && (opts.Baseline is not null || opts.Json is not null))
            return Error("--write-baseline cannot be combined with --baseline or --json");

        try
        {
            var inputs = new[] { screenPath, fingerprintPath, expectationsPath, opts.Baseline, opts.Config }.OfType<string>().Select(Path.GetFullPath).ToArray();
            var pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            if (new[] { opts.Json, opts.WriteBaseline }.OfType<string>().Any(p => inputs.Contains(Path.GetFullPath(p), pathComparer))
                || opts.PruneBaseline && inputs.Take(3).Contains(Path.GetFullPath(opts.Baseline!), pathComparer))
                return Error("an output path would overwrite a recording input");

            opts.Root = Path.GetDirectoryName(Path.GetFullPath(screenPath));
            if (Setup.Load(opts, stderr) is not { } setup) return 2;
            using var input = Open(screenPath);
            using var fingerprint = Open(fingerprintPath);
            using var expectations = Open(expectationsPath);
            var r = Auditor.Run(ScreenRecording.Read(input), ScreenRecording.ReadFingerprint(fingerprint),
                ScenarioExpectations.Read(expectations), setup.Audit);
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

            var gated = findings.Any(f => f.Severity >= opts.FailOn && !known.Contains(f.BaselineKey))
                || opts.FailOn == Severity.Warn && r.Decisions.Any(d => d.Stage == "activation");
            var exit = why is not null ? 3 : gated ? 1 : 0;
            RecordingReport.Print(stdout, r, known, setup.Lang);
            if (why is not null) stderr.WriteLine(why);
            if (opts.Json is not null)
                Write(opts.Json, RecordingReport.Create(r, known, Program.Version(), exit, Trust.Why(r, Lang.En)));
            return exit;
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

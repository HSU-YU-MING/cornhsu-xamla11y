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
        "--baseline", "--write-baseline", "--prune-baseline"
    };

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length < 3 || args[..3].Any(arg => arg.StartsWith('-')))
            return Error("recording needs a screen file, an expected fingerprint file, and a scenario expectations file");
        var (opts, error) = Options.Parse(args[3..]);
        if (error is not null) return Error(error);
        if (opts.Root is not null) return Error("unexpected positional argument after the scenario expectations file");
        if (opts.Given.FirstOrDefault(s => !Supported.Contains(s)) is { } unsupported)
            return Error($"{unsupported} is not supported by 'xamla11y recording'");
        if (opts.PruneBaseline && opts.Baseline is null) return Error("--prune-baseline needs --baseline <file>");
        if (opts.WriteBaseline is not null && (opts.Baseline is not null || opts.Json is not null))
            return Error("--write-baseline cannot be combined with --baseline or --json");

        try
        {
            var inputs = new[] { args[0], args[1], args[2], opts.Baseline, opts.Config }.OfType<string>().Select(Path.GetFullPath).ToArray();
            var pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            if (new[] { opts.Json, opts.WriteBaseline }.OfType<string>().Any(p => inputs.Contains(Path.GetFullPath(p), pathComparer))
                || opts.PruneBaseline && inputs.Take(3).Contains(Path.GetFullPath(opts.Baseline!), pathComparer))
                return Error("an output path would overwrite a recording input");

            opts.Root = Path.GetDirectoryName(Path.GetFullPath(args[0]));
            if (Setup.Load(opts, stderr) is not { } setup) return 2;
            using var input = Open(args[0]);
            using var fingerprint = Open(args[1]);
            using var expectations = Open(args[2]);
            var r = Auditor.Run(ScreenRecording.Read(input), ScreenRecording.ReadFingerprint(fingerprint),
                ScenarioExpectations.Read(expectations), setup.Audit);
            var why = Trust.Why(r, setup.Lang);
            var today = DateOnly.FromDateTime(DateTime.Now);
            var findings = r.Findings;
            if (opts.WriteBaseline is not null && why is null)
            {
                Write(opts.WriteBaseline, Baseline.From(findings, today).ToJson());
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

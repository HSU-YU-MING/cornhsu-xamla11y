using System.Text.Json;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;

namespace XamlA11y.Core.Report;

public static class RecordingReport
{
    private static readonly JsonSerializerOptions Output = new(Json.Options) { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static void Print(TextWriter output, RecordingResult r, IReadOnlySet<string> known, Lang lang)
    {
        output.WriteLine(lang.T("Recording: ", "操作紀錄：") + Safe(r.Scenario, lang));
        output.WriteLine(lang.T($"{r.Judged} judged, {r.CaptureFailed} capture failure(s)", $"已判定 {r.Judged} 處，採集失敗 {r.CaptureFailed} 處"));
        if (r.KeyboardNotRequired)
            output.WriteLine(lang.T("Keyboard not judged: the recording has no complete keyboard sequence and requiredRules.XamlA11y names no keyboard rule (names only).",
                "鍵盤沒判：這份紀錄沒有完整的鍵盤操作，而 requiredRules.XamlA11y 沒有點名任何鍵盤規則（只查名字）。"));
        foreach (var (title, count, kinds) in Summary.Groups(r.Findings, lang))
            output.WriteLine($"  {title}: {count} ({kinds})");
        foreach (var d in r.Decisions.Where(d => d.Verdict != Verdict.Pass))
        {
            var label = d switch
            {
                { Verdict: Verdict.CaptureFailed } => lang.T("capture failed", "採集失敗"),
                { Finding: { } f } => $"{Text.Slug(f.Severity)} {f.Kind.Slug}" + (known.Contains(f.BaselineKey) ? lang.T(" (known)", "（已知）") : ""),
                _ => lang.T("warn activation", "warn 啟動操作")
            };
            var e = d.Evidence;
            output.WriteLine($"  {label} [{d.Check}]  {lang.T(d.Message, Zh.Message(d.Message))}");
            output.WriteLine("    " + lang.T("Expected node: ", "預期節點：") + Safe(e.ExpectedNode, lang)
                + lang.T(" | Step: ", "｜步驟：") + Safe(e.Step, lang)
                + lang.T(" | Last successful step: ", "｜最後一次成功的操作：") + Safe(e.LastSuccessfulStep, lang)
                + lang.T(" | Actual focus: ", "｜實際焦點：") + Safe(e.ActualFocus, lang));
        }
    }

    public static string Create(RecordingResult r, IReadOnlySet<string> known, string version, int exitCode, string? untrusted) =>
        JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            toolVersion = version,
            exitCode,
            scenario = r.Scenario,
            fingerprint = r.Fingerprint,
            standard = r.Scope.Standard.Id,
            level = r.Scope.Level,
            untrusted,
            summary = new
            {
                judged = r.Judged,
                resolutionDenominator = r.ResolutionDenominator,
                captureFailed = r.CaptureFailed,
                keyboardNotRequired = r.KeyboardNotRequired,
                blocked = 0,
                notJudged = 0,
                groups = Kinds.Groups.ToDictionary(g => g.Id, g => r.Findings.Count(f => f.Kind.Group == g.Id), StringComparer.Ordinal),
                counts = Kinds.Recorded.ToDictionary(k => k.Slug, k => r.Findings.Count(f => f.Kind == k), StringComparer.Ordinal)
            },
            decisions = r.Decisions.Select(d => new
            {
                d.Check,
                verdict = d.Verdict.ToString(),
                d.Stage,
                kind = d.Finding?.Kind.Slug,
                severity = d.Finding is { } f ? Text.Slug(f.Severity) : d.Stage == "activation" ? "warn" : null,
                known = d.Finding is { } finding && known.Contains(finding.BaselineKey),
                d.Message,
                d.Evidence,
                wcag = d.Finding is { } rule ? r.Scope.WcagOf(rule.Kind) : null,
                clauses = d.Finding is { } withClauses ? JsonReport.Clauses(withClauses.Kind, withClauses.NameIsEmpty) : null,
                helpUri = d.Finding?.Kind.Uri()
            })
        }, Output) + "\n";

    private static string Safe(string? s, Lang lang) => s switch
    {
        null => lang.T("unobserved", "未觀測"),
        "" => lang.T("none", "無"),
        _ => Text.Safe(Rules.Context.CutMiddle(s, 200))
    };
}

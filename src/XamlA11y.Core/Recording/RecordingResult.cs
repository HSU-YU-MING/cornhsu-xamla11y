using System.Text.Json.Serialization;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Rules;

namespace XamlA11y.Core.Recording;

public sealed record OperationEvidence(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ExpectedNode,
    string? Step,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastSuccessfulStep,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ActualFocus);

public sealed record RecordedDecision(string Check, Verdict Verdict, string Message, OperationEvidence Evidence)
{
    public Finding? Finding { get; init; }
    public string? Stage { get; init; }
}

public sealed record RecordingResult(string Scenario, CaptureFingerprint? Fingerprint, Scope Scope,
    IReadOnlyList<RecordedDecision> Decisions, IReadOnlySet<string> Off)
{
    public string BaselineScope => "recording:" + Scenario;
    public int CaptureFailed => Decisions.Count(d => d.Verdict == Verdict.CaptureFailed);
    public int Judged => Decisions.Count(d => d.Verdict == Verdict.Pass || d.Finding is not null);
    public int ResolutionDenominator => Judged;
    public IReadOnlyList<Finding> Findings => [.. Decisions.Select(d => d.Finding).OfType<Finding>()];
}

internal sealed class RecordingContext(ScreenRecording recording, AuditOptions options)
{
    private readonly List<RecordedDecision> _decisions = [];
    private readonly string _scenario = recording.Scenario ?? "";
    private readonly HashSet<string> _off = Kinds.Recorded.Where(k => options.SeverityOf(k) == Severity.Off)
        .Select(k => k.Slug).ToHashSet(StringComparer.Ordinal);

    public IReadOnlyList<RecordedStep> Steps { get; } = recording.Steps?.OfType<RecordedStep>().ToArray() ?? [];
    private readonly string?[] _lastSuccessful = LastSuccessful(recording.Steps);

    public RecordingResult Finish() => new(_scenario, recording.Fingerprint, options.Scope, _decisions, _off);
    public bool Enabled(Kind kind) => !_off.Contains(kind.Slug);

    public OperationEvidence At(string? expected, int index)
    {
        if (index < 0) return new(expected, null, null, null);
        var step = Steps[index];
        return new(expected, step.Id, _lastSuccessful[index], step.FocusAfter);
    }

    private static string?[] LastSuccessful(RecordedStep?[]? steps)
    {
        var result = new List<string?>();
        string? last = null;
        foreach (var step in steps ?? [])
        {
            if (step is null) continue;
            if (step.Succeeded == true) last = step.Id;
            result.Add(last);
        }
        return [.. result];
    }

    public void Missing(string check, string message, OperationEvidence evidence) =>
        _decisions.Add(new(check, Verdict.CaptureFailed, message, evidence));

    public void Judge(Kind kind, string? failure, OperationEvidence evidence)
    {
        if (!Enabled(kind)) return;
        if (failure is null) { _decisions.Add(new(kind.Check, Verdict.Pass, "", evidence)); return; }
        _decisions.Add(new(kind.Check, Verdict.Finding, failure, evidence)
        {
            Stage = kind == Kinds.TaskNodeUnreachable ? "reachability" : null,
            Finding = new(kind, options.SeverityOf(kind), "", 0, "", failure)
            {
                KeyFile = "recording:" + _scenario,
                Identity = evidence.ExpectedNode ?? ""
            }
        });
    }

    public void ActivationFailed(OperationEvidence evidence) =>
        _decisions.Add(new(Checks.TaskReachability, Verdict.Finding, "The focused node did not activate.", evidence) { Stage = "activation" });
}

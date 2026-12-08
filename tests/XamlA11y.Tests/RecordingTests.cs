using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;

namespace XamlA11y.Tests;

public sealed class RecordingTests
{
    [Theory]
    [InlineData("normal", null, 0)]
    [InlineData("missing-name", "recorded-missing-name", 0)]
    [InlineData("unreachable", "task-node-unreachable", 0)]
    [InlineData("capture-disabled", null, 2)]
    [InlineData("wrong-return", "dialog-focus-not-restored", 0)]
    public void A_recorded_dialog_keeps_findings_and_capture_failures_distinct(string sample, string? slug, int missing)
    {
        var r = Auditor.Run(Read(sample), Expected());
        Assert.Equal(missing, r.CaptureFailed);
        Assert.Equal(slug is null ? [] : new[] { slug }, r.Findings.Select(f => f.Kind.Slug));
        Assert.Equal(missing > 0, Trust.Why(r, Lang.En) is not null);
        Assert.All(r.Decisions.Where(d => d.Verdict != Verdict.Pass), d => Assert.True(Zh.TryMessage(d.Message, out _)));
        Assert.All(r.Findings, f => Assert.Equal(Severity.Warn, f.Severity));
        if (missing > 0)
        {
            Assert.Equal(0, r.ResolutionDenominator);
            Assert.All(r.Decisions, d => Assert.Equal(Verdict.CaptureFailed, d.Verdict));
        }
    }

    [Fact]
    public void Failed_activation_of_a_focused_button_does_not_fail_reachability()
    {
        var r = Auditor.Run(Read("activation-failed"), Expected());
        Assert.Empty(r.Findings);
        var d = Assert.Single(r.Decisions, d => d.Stage == "activation");
        Assert.Equal(new OperationEvidence("primary", "press-enter", "tab-to-apply", "primary"), d.Evidence);
        Assert.Contains(r.Decisions, d => d.Check == Checks.TaskReachability && d.Verdict == Verdict.Pass);
        Assert.True(Zh.TryMessage(d.Message, out _));
    }

    [Fact]
    public void An_unobserved_name_does_not_become_an_empty_name()
    {
        var r = Read("missing-name");
        var nodes = r.Nodes!.Select(n => n?.Id == "primary" ? n with { Name = null } : n).ToArray();
        var result = Auditor.Run(r with { Nodes = nodes }, Expected());
        Assert.Empty(result.Findings);
        Assert.Contains(result.Decisions, d => d.Verdict == Verdict.CaptureFailed && d.Evidence.ExpectedNode == "primary");
    }

    [Fact]
    public void A_timed_out_operation_cannot_establish_unreachability()
    {
        var r = Read("unreachable");
        var result = Auditor.Run(r with { Wait = r.Wait! with { Satisfied = false } }, Expected());
        Assert.Empty(result.Findings);
        Assert.Contains(result.Decisions, d => d.Verdict == Verdict.CaptureFailed && d.Evidence.ExpectedNode == "primary");
    }

    [Fact]
    public void Missing_focus_after_closing_cannot_establish_a_wrong_return()
    {
        var r = Read("wrong-return");
        var steps = r.Steps!.Select(s => s?.Action == "close-dialog" ? s with { FocusAfter = null } : s).ToArray();
        var result = Auditor.Run(r with { Steps = steps }, Expected());
        Assert.Empty(result.Findings);
        Assert.NotNull(Trust.Why(result, Lang.En));
    }

    [Fact]
    public void Empty_requirements_and_a_measurement_without_positive_control_are_untrustworthy()
    {
        var r = Read("normal");
        var result = Auditor.Run(r with
        {
            RequiredNodes = [],
            FocusMeasurement = new(false, new("animation settled", true, 250))
        }, Expected());
        Assert.Equal(2, result.CaptureFailed);
        Assert.NotNull(Trust.Why(result, Lang.En));
    }

    [Fact]
    public void A_fingerprint_mismatch_invalidates_even_an_otherwise_complete_capture()
    {
        var expected = Expected()!;
        var versions = new Dictionary<string, string?>(expected.Tools!) { ["xamlfit"] = "different" };
        var r = Read("missing-name");
        foreach (var mismatch in new[] { expected with { Dirty = true }, expected with { Tools = versions },
            expected with { Commit = new string('0', 40) }, expected with { Exporter = "other" }, expected with { ExporterVersion = "2" } })
        {
            var result = Auditor.Run(r, mismatch);
            Assert.Empty(result.Findings);
            Assert.Equal(0, result.Judged);
            Assert.NotNull(Trust.Why(result, Lang.En));
        }
    }

    private static ScreenRecording Read(string name)
    {
        using var input = File.OpenRead(Kit.RecordingSample(name));
        return ScreenRecording.Read(input);
    }

    private static CaptureFingerprint? Expected()
    {
        using var input = File.OpenRead(Kit.RecordingSample("expected-fingerprint"));
        return ScreenRecording.ReadFingerprint(input);
    }
}

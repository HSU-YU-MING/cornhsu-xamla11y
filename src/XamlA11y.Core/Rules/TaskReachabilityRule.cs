using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;

namespace XamlA11y.Core.Rules;

internal static class TaskReachabilityRule
{
    public static void Check(RecordingContext ctx, IReadOnlyList<string> required, IReadOnlyList<RecordedStep> steps)
    {
        if (!ctx.Enabled(Kinds.TaskNodeUnreachable)) return;
        var reached = steps.SelectMany(s => new[] { s.FocusBefore.ObservedId, s.FocusAfter.ObservedId }).ToHashSet(StringComparer.Ordinal);
        foreach (var id in required)
            ctx.Judge(Kinds.TaskNodeUnreachable, reached.Contains(id) ? null : "The complete keyboard sequence did not reach the required node.",
                ctx.At(id, steps.Count - 1));

        for (var i = 0; i < steps.Count; i++)
            if (steps[i] is { Action: "activate", Succeeded: false } step && step.Target == step.FocusBefore.ObservedId)
                ctx.ActivationFailed(ctx.At(step.Target, i));
    }
}

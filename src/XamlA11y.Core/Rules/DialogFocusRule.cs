using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;

namespace XamlA11y.Core.Rules;

internal static class DialogFocusRule
{
    public static void Check(RecordingContext ctx, IReadOnlyList<RecordedStep> steps)
    {
        var openers = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            if (step.Action == "open-dialog" && step.Succeeded == true)
            {
                if (step.Dialog is { Length: > 0 } opened && step.FocusBefore.ObservedId is { Length: > 0 } opener && step.Target == opener
                    && openers.TryAdd(opened, opener)) continue;
                ctx.Missing(Checks.DialogFocus, "The dialog opener was not established.", ctx.At(step.Target, i));
            }
            if (step.Action != "close-dialog" || step.Succeeded != true) continue;
            string? expected = null;
            if (step.Dialog is { Length: > 0 } closed && openers.Remove(closed, out expected)
                && step.FocusBefore.ObservedId is not null && step.FocusAfter.ObservedId is not null)
            {
                ctx.Judge(Kinds.DialogFocusNotRestored, step.FocusAfter.ObservedId == expected ? null : "Focus did not return to the dialog opener.",
                    ctx.At(expected, i));
            }
            else ctx.Missing(Checks.DialogFocus, "The dialog close has no paired opener or focus observations.", ctx.At(expected, i));
        }

        foreach (var opener in openers.Values)
            ctx.Missing(Checks.DialogFocus, "The opened dialog has no successful close.", ctx.At(opener, steps.Count - 1));
    }
}

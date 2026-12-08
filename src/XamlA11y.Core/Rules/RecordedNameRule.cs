using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;

namespace XamlA11y.Core.Rules;

internal static class RecordedNameRule
{
    public static void Check(RecordingContext ctx, IEnumerable<RecordedNode> nodes, OperationEvidence evidence)
    {
        foreach (var node in nodes.Where(n => n.Interactive == true))
            ctx.Judge(Kinds.RecordedMissingName, node.Name == "" ? "The platform reported an empty accessible name." : null,
                evidence with { ExpectedNode = node.Id });
    }
}

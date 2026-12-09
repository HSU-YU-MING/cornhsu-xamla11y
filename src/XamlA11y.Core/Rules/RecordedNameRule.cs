using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;

namespace XamlA11y.Core.Rules;

internal static class RecordedNameRule
{
    internal static bool IsInteractive(string? role) => role?.ToLowerInvariant() is
        "button" or "checkbox" or "combobox" or "edit" or "hyperlink" or "link" or "list" or "listitem"
        or "menuitem" or "radiobutton" or "scrollbar" or "slider" or "spinner" or "splitbutton" or "switch"
        or "tab" or "tabitem" or "textbox" or "togglebutton" or "tree" or "treeitem";

    public static void Check(RecordingContext ctx, string id, RecordedAccessibility accessibility, OperationEvidence evidence)
    {
        ctx.Judge(Kinds.RecordedMissingName, accessibility.Name == "" ? "The platform reported an empty accessible name." : null,
            evidence with { ExpectedNode = id });
    }
}

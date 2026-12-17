using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// 一個 WinUI 元素的 <c>x:Uid</c> 從 <c>.resw</c> 帶進來什麼（第十一輪量過，見 <see cref="Resw"/>）。
///
/// ⚠ 這裡只回答「資源給了什麼、或為什麼讀不到」。誰拿哪個屬性當名稱是 <see cref="WinUiNameRule"/> 的事，
///   而那張表一個字都沒動：資源只是**蓋在 XAML 上面的另一層值**（量到資源贏、沒有那個鍵就退回 XAML）。
/// ⚠ **只對 WinUI 開**：WPF 的 x:Uid 跟名稱完全無關（facts/uid.txt），在那邊查資源等於把真的缺名稱放過去。
/// </summary>
internal static class WinUiUid
{
    public static readonly XName Uid = XName.Get("Uid", Markup.XamlNamespace);

    /// <summary>會變成名稱的那幾個屬性（WinUi 那張表用得到的）。各語言對它們說法不一致的時候不判。</summary>
    private static readonly HashSet<string> NameProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "AutomationProperties.Name", "Content", "Header", "PlaceholderText", "Label", "Text",
    };

    /// <summary>沒有 x:Uid 回 null。有的話：<c>Blocked</c> 是讀不到的理由，否則 <c>Values</c> 是資源給的值（可能是空的）。</summary>
    public static (IReadOnlyDictionary<string, string> Values, string? Blocked)? Of(Context ctx, XElement e)
    {
        if ((string?)e.Attribute(Uid) is not { } uid) return null;
        var found = ctx.Project.Resw.Find(StyleIndex.FileOf(e), uid);
        var why = found.Status switch
        {
            Resw.Status.Found when found.Disagrees.Overlaps(NameProperties) => "the .resw languages disagree on whether x:Uid gives it a name",
            Resw.Status.Found => null,
            Resw.Status.NoProject => "x:Uid brings the name in from a .resw, and no project file above it says which one",
            Resw.Status.NoResw => "x:Uid brings the name in from a .resw this tool cannot read",
            Resw.Status.NoSuchFile => "x:Uid names a .resw file that is not in this project",
            Resw.Status.ElsewhereOnly => "its x:Uid key is only in another project's .resw",
            _ => "an x:Uid this tool cannot read",
        };
        return (found.Values, why);
    }

    /// <summary>每一種語言各給了什麼（見 <see cref="Resw.Entry.Languages"/>）。沒有 x:Uid 或讀不到回 null。</summary>
    public static IReadOnlyList<(string Language, IReadOnlyDictionary<string, string> Values)>? Languages(Context ctx, XElement e)
    {
        if ((string?)e.Attribute(Uid) is not { } uid) return null;
        var found = ctx.Project.Resw.Find(StyleIndex.FileOf(e), uid);
        return found.Status == Resw.Status.Found ? found.Languages : null;
    }
}

using System.Xml.Linq;

namespace XamlA11y.Core.Rules;

/// <summary>
/// 一份文件裡「鍵盤做得到的動作」（擠掉空白的 Click／Command／Invoked 值 → 帶著它的元素），每份文件只算一次。
/// 「同一份檔案裡別的控制項做同一件事」那一道門用它查，不再每個候選都把整份文件掃一遍。
///
/// ⚠ 坑：WPF 那支（<see cref="MouseRule.SameAction"/>）早就是每份文件一張表，Avalonia、WinUI、MAUI 三支照抄規則時
///   退回成每個候選掃整份 —— 二十萬個 <c>&lt;Button IsTabStop="False" Command="c"/&gt;</c> 就是 4×10^10 次（自動安全審查抓到的）。
/// ⚠ 原本的寫法是「有沒有<b>另一個</b>元素（<c>d != e</c>）帶著同一個動作」，所以每個動作記第一個元素與「是不是不只一個」，
///   答案逐字相同。
/// </summary>
internal abstract class ActionIndex
{
    private readonly Dictionary<string, (XElement First, bool Many)> _map = new(StringComparer.Ordinal);

    /// <summary>空白全部拿掉（<c>{Binding Save}</c> 與 <c>{Binding  Save}</c> 是同一個動作）。</summary>
    public static string Squash(string v) => string.Concat(v.Where(c => !char.IsWhiteSpace(c)));

    /// <summary>這個元素帶著這個（已經擠掉空白的）動作。同一個元素記兩次不算兩個。</summary>
    protected void Add(string action, XElement d)
    {
        if (!_map.TryGetValue(action, out var known)) _map[action] = (d, false);
        else if (!known.Many && !ReferenceEquals(known.First, d)) _map[action] = (known.First, true);
    }

    /// <summary>文件裡有沒有 <paramref name="e"/> 以外的元素帶著這個動作（<paramref name="action"/> 還沒擠空白）。</summary>
    public bool OtherThan(XElement e, string action) =>
        _map.TryGetValue(Squash(action), out var known) && (known.Many || !ReferenceEquals(known.First, e));

    /// <summary>每份文件、每一種表一份（掛在 XDocument 上）。<paramref name="fill"/> 收根元素底下的每一個元素（不含根，跟原本一樣）。</summary>
    public static T Of<T>(XDocument doc, Action<T, XElement> fill) where T : ActionIndex, new()
    {
        if (doc.Annotation<T>() is { } known) return known;
        var index = new T();
        foreach (var d in doc.Root!.Descendants()) fill(index, d);
        doc.AddAnnotation(index);
        return index;
    }

    /// <summary>給 <see cref="Of{T}"/> 的 fill 用：這個元素帶著這個屬性值的動作。</summary>
    public void AddValue(XElement d, string? value)
    {
        if (value is not null) Add(Squash(value), d);
    }
}

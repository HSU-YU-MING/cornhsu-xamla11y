using System.Globalization;
using XamlA11y.Core.Analysis;

namespace XamlA11y.Core.Report;

public static class Summary
{
    /// <summary>四組各幾筆（沒有的不列）：先講是哪一類的人、哪一種操作碰到問題，再講細節。</summary>
    public static IReadOnlyList<(string Title, int Count, string Kinds)> Groups(IReadOnlyList<Finding> findings, Lang lang) =>
        [.. Analysis.Kinds.Groups.Select(g => (lang.GroupTitle(g), findings.Count(f => f.Kind.Group == g.Id),
            string.Join(lang.T(", ", "、"), Analysis.Kinds.All.Where(k => k.Group == g.Id).Select(k => (k.Slug, N: findings.Count(f => f.Kind == k))).Where(x => x.N > 0)
                .Select(x => string.Create(CultureInfo.InvariantCulture, $"{x.Slug} {x.N}"))))).Where(x => x.Item2 > 0)];

    /// <summary>可解析率，跟算出它的兩個數：只有會擋的四項。全部的數字另外一行，不能印在百分比旁邊。</summary>
    public static string Resolution(AuditResult r, Lang lang) => lang.T(
        string.Create(CultureInfo.InvariantCulture, $"resolution {r.Resolution:F1}%: {r.GateJudged} of {r.GateJudged + r.GateBlocked} names, inputs, focus and mouse places could be judged"),
        string.Create(CultureInfo.InvariantCulture, $"可解析率 {r.Resolution:F1}%：名稱、輸入框、焦點、滑鼠共 {r.GateJudged + r.GateBlocked} 處，判得出 {r.GateJudged} 處"));

    public static string Places(AuditResult r, Lang lang) => lang.T(
        string.Create(CultureInfo.InvariantCulture, $"all checks: {r.Judged} judged, {r.Blocked} unknown, {r.NotJudged} left out"),
        string.Create(CultureInfo.InvariantCulture, $"全部的檢查：判得出來 {r.Judged}、判不出來 {r.Blocked}、不判 {r.NotJudged}"));

    /// <summary>C# 建的畫面沒有檢查：要說有多少，100% 才不會看起來像全部看過了。</summary>
    public static string CodeBuilt(CodeBuilt c, Lang lang) => lang.T(
        string.Create(CultureInfo.InvariantCulture, $"built in C#, not checked: {c.Controls} control(s), {c.MouseHandlers} mouse handler(s)"),
        string.Create(CultureInfo.InvariantCulture, $"C# 建的，沒有檢查：{c.Controls} 個控制項、{c.MouseHandlers} 個滑鼠事件"));

    /// <summary>baseline 蓋住的要跟「通過」放在一起講：通過的是「沒有新的」，不是沒有問題。</summary>
    public static string? KnownDebt(IReadOnlyList<Finding>? known, int exitCode, Lang lang)
    {
        if (known is not { Count: > 0 }) return null;
        int Count(Severity s) => known.Count(f => f.Severity == s);
        var inv = CultureInfo.InvariantCulture;
        var pass = exitCode == 0 ? lang.T("Pass means no new findings. ", "通過的意思是沒有新的問題。") : "";
        return pass + lang.T(
            string.Create(inv, $"{known.Count} known problem(s) in the baseline are not fixed: {Count(Severity.Fail)} fail, {Count(Severity.Warn)} warn, {Count(Severity.Info)} info."),
            string.Create(inv, $"baseline 裡還有 {known.Count} 個已知的問題沒修：{Count(Severity.Fail)} fail、{Count(Severity.Warn)} warn、{Count(Severity.Info)} info。"));
    }

    /// <summary>查了多少：幾條準則裡的幾條。</summary>
    public static string Coverage(Scope scope, Lang lang)
    {
        var total = Wcag.Total(scope.Standard.Wcag, scope.Level);
        var here = Kinds.Static.SelectMany(scope.CriteriaOf).Distinct(StringComparer.Ordinal).Count();
        return lang.T(
            string.Create(CultureInfo.InvariantCulture, $"This checks {here} of the {total} success criteria of WCAG {scope.Standard.Wcag} {(scope.Level == "A" ? "A" : "A and AA")}, and only as far as the XAML decides them. Passing is not a claim of conformance."),
            string.Create(CultureInfo.InvariantCulture, $"WCAG {scope.Standard.Wcag} 的 {(scope.Level == "A" ? "A" : "A 與 AA")} 共 {total} 條成功準則，這裡查其中 {here} 條，而且只查到 XAML 決定得了的部分。通過不等於符合規範。"));
    }

    public static string Manual(Lang lang) => lang.T(
        "This tool cannot do these. They are the ones that go wrong most in desktop software, not the rest of WCAG.",
        "這支查不到這些。是桌面軟體最常出問題的，不是 WCAG 剩下的全部。");

    /// <summary>每一份報告都要講的：看了什麼、沒看什麼。</summary>
    public const string Scope =
        "Static: the XAML was read, nothing was run; of the code, only type and property declarations and each XAML file's own code-behind (does it set a name, a content or a key handler?). Passing is not a claim of WCAG or EAA conformance.";
}

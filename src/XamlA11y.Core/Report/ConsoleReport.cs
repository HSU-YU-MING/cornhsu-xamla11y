using System.Globalization;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Rules;

namespace XamlA11y.Core.Report;

/// <summary>主控台：先總結、再清單、最後是看不到的。每一項檢查的數字與怎麼修在 HTML。</summary>
public static class ConsoleReport
{
    private const int Reasons = 5;

    /// <param name="reported">baseline 蓋住的不在裡面。</param>
    /// <param name="stale">baseline 裡這次沒有的。</param>
    public static void Print(TextWriter o, AuditResult r, IReadOnlyList<Finding> reported, int stale, Lang lang)
    {
        var inv = CultureInfo.InvariantCulture;
        int Count(Severity s) => reported.Count(f => f.Severity == s);

        // ── 總結 ──
        o.WriteLine(lang.T($"xamla11y audit — {r.Files} XAML file(s), {r.Scope.Title}", $"xamla11y 無障礙稽核：{r.Files} 個 XAML 檔，{r.Scope.Title}"));
        var known = r.Findings.Count - reported.Count;
        o.WriteLine(lang.T($"  {Count(Severity.Fail)} fail, {Count(Severity.Warn)} warn, {Count(Severity.Info)} info", $"  {Count(Severity.Fail)} fail、{Count(Severity.Warn)} warn、{Count(Severity.Info)} info")
            + (known > 0 ? lang.T($" (new; {known} more in the baseline)", $"（新的；baseline 裡另外有 {known} 筆）") : ""));
        foreach (var (title, n, kinds) in Summary.Groups(reported, lang)) o.WriteLine(lang.T($"    {title}: {n} ({kinds})", $"    {title}：{n}（{kinds}）"));
        o.WriteLine("  " + Summary.Resolution(r, lang));
        o.WriteLine("  " + Summary.Places(r, lang));
        if (stale > 0 && known == 0 && reported.Count > 0)
            o.WriteLine(lang.T($"  !! none of the {stale} entries of the baseline match: was it written for another root folder?", $"  !! baseline 的 {stale} 筆一筆都對不上：是不是在別的資料夾寫的？"));
        else if (stale > 0)
            o.WriteLine(lang.T($"  stale baseline: {stale} (not found this time: fixed, ignored, or not in {r.Scope.Title}; --prune-baseline drops them and accepts nothing new)", $"  baseline 裡這次沒有的：{stale}（修好了、放過了，或不在 {r.Scope.Title} 裡；--prune-baseline 只拿掉它們，不會把新的記進去）"));
        if (r.Suppressed > 0) o.WriteLine(lang.T($"  accepted with xamla11y-ignore: {r.Suppressed}", $"  用 xamla11y-ignore 放過的：{r.Suppressed}"));
        if (r.UnusedIgnores.Count > 0)
            o.WriteLine(lang.T("  xamla11y-ignore with nothing to accept (remove it): ", "  沒有東西要放過的 xamla11y-ignore（可以拿掉）：") + string.Join(lang.T(", ", "、"), r.UnusedIgnores.Take(3).Select(Text.Safe)) + (r.UnusedIgnores.Count > 3 ? lang.T($" and {r.UnusedIgnores.Count - 3} more", $" 等 {r.UnusedIgnores.Count} 處") : ""));
        if (r.CodeBuilt.Any) o.WriteLine("  " + Summary.CodeBuilt(r.CodeBuilt, lang));
        if (r.Checks.Where(c => c.Off).ToList() is { Count: > 0 } off) o.WriteLine(lang.T("  turned off: ", "  關掉的：") + string.Join(lang.T(", ", "、"), off.Select(c => lang.CheckTitle(c.Check))));
        if (r.Gaps.Excluded > 0) o.WriteLine(lang.T($"  excluded: {r.Gaps.Excluded} XAML file(s)", $"  排除 {r.Gaps.Excluded} 個 XAML 檔"));
        var namesOnly = r.NamesOnly.Concat(r.AvaloniaNamed).Concat(r.MauiNamed).ToHashSet(StringComparer.Ordinal);
        foreach (var g in r.Foreign.GroupBy(f => f.Dialect))
        {
            // ⚠ 分開講。這些檔跑了名稱、沒跑其他十三種 —— 說「沒有檢查」是假話，
            //   說「檢查過了」更是假話。
            var named = g.Count(f => namesOnly.Contains(f.File));
            // ⚠ 第十二輪之後十一組都在 WinUI 上跑：「只查了名稱、其他幾種沒套」那句從那時起就是假話
            // ⚠ Avalonia 第六輪之後也十一組都跑，走同一句 —— 但框架的名字要照實講（#87 剛接上時印成「WinUI 自己的量測」，那是假話）
            var avalonia = g.Key == Xaml.XamlFiles.AvaloniaDialect;
            var maui = g.Key == Xaml.XamlFiles.MauiDialect;
            var ran = avalonia ? Rules.AvaloniaRules.Ran : maui ? Rules.MauiRules.Ran : Rules.WinUiRules.Ran;
            var own = avalonia ? "Avalonia" : maui ? ".NET MAUI" : "WinUI";
            if (named > 0 && Kinds.StaticChecks.All(c => ran.Contains(c.Id)))
                o.WriteLine(named == g.Count()
                    ? lang.T($"  checked with {own}'s own measurements: {named} {g.Key} file(s)", $"  照 {own} 自己的量測檢查：{named} 個 {g.Key} 檔")
                    : lang.T($"  checked with {own}'s own measurements: {named} of {g.Count()} {g.Key} file(s); {g.Count() - named} not checked", $"  {g.Count()} 個 {g.Key} 檔有 {named} 個照 {own} 自己的量測檢查，其餘 {g.Count() - named} 個沒有檢查"));
            else if (named == 0) o.WriteLine(lang.T($"  not checked: {g.Count()} {g.Key} file(s) (WPF only)", $"  沒有檢查：{g.Count()} 個 {g.Key} 檔（只看 WPF）"));
            else if (named == g.Count()) o.WriteLine(lang.T($"  {ran.Length} group(s) only: {named} {g.Key} file(s) — the other checks are measured on WPF", $"  只查了 {ran.Length} 組：{named} 個 {g.Key} 檔（其他幾種是對 WPF 實查出來的，沒套）"));
            else o.WriteLine(lang.T($"  {ran.Length} group(s) only: {named} of {g.Count()} {g.Key} file(s); {g.Count() - named} not checked", $"  {g.Count()} 個 {g.Key} 檔有 {named} 個只查了 {ran.Length} 組，其餘 {g.Count() - named} 個沒有檢查"));
        }
        foreach (var f in r.ParseErrors) o.WriteLine(lang.T("  !! could not parse ", "  !! 讀不懂 ") + Text.Safe(f) + (r.ParseWhy.TryGetValue(f, out var why) ? lang.T(": ", "：") + Text.Safe(why) : ""));
        foreach (var d in r.Gaps.Unreadable) o.WriteLine(lang.T("  !! could not read the folder ", "  !! 資料夾讀不到 ") + Text.Safe(d));
        foreach (var f in r.InvalidIgnores) o.WriteLine($"  !! {Text.Safe(lang.Ignore(f))}");

        Findings(o, reported, lang);

        // ── 看不到的 ──
        var blocked = r.On.SelectMany(c => c.BlockedReasons.Select(b => (c.Check, b.Key, b.Value))).OrderByDescending(b => b.Value).ThenBy(b => b.Key, StringComparer.Ordinal).ToList();
        if (blocked.Count > 0)
        {
            o.WriteLine();
            o.WriteLine(lang.T($"  unknown: {r.Blocked}", $"  判不出來：{r.Blocked}"));
            foreach (var (check, reason, n) in blocked.Take(Reasons))
                o.WriteLine(lang.T($"    {n} × {lang.CheckTitle(check)}: ", $"    {n} × {lang.CheckTitle(check)}：") + Trunc(Text.Safe(lang.Reason(reason)), 110));
            if (blocked.Count > Reasons) o.WriteLine(lang.T($"    … and {blocked.Count - Reasons} more reasons", $"    … 還有 {blocked.Count - Reasons} 種原因"));
            if (r.UnknownControls.Count > 0)
                o.WriteLine(lang.T("    controls it does not know: ", "    不認得的控制項：") + string.Join(lang.T(", ", "、"), r.UnknownControls.Take(8).Select(u => $"{Text.Safe(u.Element)} ×{u.Count}"))
                    + lang.T("  (if you know what they are, say so in xamla11y.config.json: ", "（知道是什麼的話寫在 xamla11y.config.json：") + $"\"treatAs\": {{ \"{Text.Safe(r.UnknownControls[0].Element)}\": \"Button\" }}" + lang.T(")", "）"));
        }
        o.WriteLine();
        var manual = ManualCheck.In(r.Scope).Count;
        o.WriteLine(lang.T($"  {manual} more checks need a person; --html and --md list them (the common ones, not the rest of WCAG).", $"  另外有 {manual} 項要人檢查，--html 與 --md 有清單（最常出問題的，不是 WCAG 剩下的全部）。"));
        o.WriteLine("  " + lang.Scope);
    }

    private const int ListAll = 40;
    private const int PerKind = 4;

    /// <summary>少的時候全部列；多的時候（第一次跑常見）每一種列幾筆，加上哪幾個檔案最多 —— 六十筆同一種的清單看不出該從哪裡開始。</summary>
    private static void Findings(TextWriter o, IReadOnlyList<Finding> reported, Lang lang)
    {
        if (reported.Count == 0) return;
        o.WriteLine();
        if (reported.Count <= ListAll)
        {
            foreach (var f in reported.OrderByDescending(f => f.Severity)) One(f, "  ");
            return;
        }
        foreach (var group in reported.GroupBy(f => (f.Severity, f.Kind)).OrderByDescending(g => g.Key.Severity).ThenByDescending(g => g.Count()))
        {
            var (severity, kind) = group.Key;
            o.WriteLine($"  {Text.Slug(severity)} {kind.Slug} ×{group.Count()}  {lang.Title(kind)}");
            foreach (var f in group.Take(PerKind)) One(f, "    ");
            if (group.Count() > PerKind) o.WriteLine(lang.T($"      … and {group.Count() - PerKind} more", $"      … 還有 {group.Count() - PerKind} 筆"));
        }
        var files = reported.Where(f => f.Severity >= Severity.Warn).GroupBy(f => f.File).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(5).ToList();
        if (files.Count > 1) o.WriteLine(lang.T("  most in: ", "  最多的檔案：") + string.Join(lang.T(", ", "、"), files.Select(g => $"{Text.Safe(g.Key)} ×{g.Count()}")));
        o.WriteLine(lang.T("  all of them: --html <file> (to read) or --json <file>", "  全部：--html <檔>（給人看）或 --json <檔>"));

        void One(Finding f, string indent)
        {
            var says = Nvda.Says(f, lang) is { } x ? lang.T("   NVDA: ", "　NVDA：") + Text.Safe(x) : "";
            o.WriteLine(indent.Length > 2 ? $"{indent}{Text.Safe(f.Site)}{says}" : $"{indent}{Text.Slug(f.Severity),-4} {f.Kind.Slug,-18} {Text.Safe(f.Site)}{says}");
            o.WriteLine($"{indent}     {Text.Safe(lang.Message(f.Message))}");
        }
    }

    private static string Trunc(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
}

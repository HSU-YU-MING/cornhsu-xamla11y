using System.Globalization;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;

namespace XamlA11y.Core.Report;

/// <summary>結果能不能信（exit 3）。沒看到不能當成沒問題。</summary>
public static class Trust
{
    /// <summary>
    /// 看得懂的方言（WPF）至少要佔全部 XAML 檔這麼多（%），不然 exit 3。
    /// 跟 --min-coverage 擋的是不同的事，理由寫在 <see cref="Why(AuditResult, double, Lang)"/> 裡。
    /// ⚠ XamlFit 有同一個常數（CommonOptions.MinAnalysedShare），值要一樣 ——
    ///   同一個 repo 在兩支工具上該得到同一種「這不是我能回答的專案」。
    /// </summary>
    public const double MinAnalysedShare = 10;

    public static string? Why(RecordingResult r, Lang lang)
    {
        if (r.CaptureFailed > 0)
            return lang.T($"{r.CaptureFailed} capture failure(s) — result is not trustworthy", $"{r.CaptureFailed} 處採集失敗，結果不可信");
        if (r.Judged == 0)
            return lang.T("nothing was judged — result is not trustworthy", "沒有判定任何項目，結果不可信");
        return null;
    }

    /// <summary>不可信的原因；可信回 null。</summary>
    public static string? Why(AuditResult r, double minCoverage, Lang lang)
    {
        var inv = CultureInfo.InvariantCulture;
        string Say(string en, string zh) => lang.T(en + " — result is not trustworthy", zh + "，結果不可信");
        // ⚠ 兩種副檔名都講出來。只說 .xaml 的時候，一個 Avalonia 專案（全是 .axaml）的使用者
        //   會以為工具沒去找 —— 而事實上找了、那裡真的沒有，兩種情形的下一步完全不同
        if (r.Files == 0) return Say("no .xaml or .axaml files found", "找不到 .xaml 或 .axaml 檔");
        // ⚠ 以前這裡要求「**全部**都不是 WPF」才擋，所以 99% 是別的框架的 repo 照樣過。
        //   一個 591 個檔的 Avalonia repo 裡混 3 個 WPF 測試用的檔，就足以讓這道門不開火 ——
        //   而剩下那 3 個檔答得出來，不代表這個答案講得了這個專案。
        //   ⚠ --min-coverage 對這件事完全是瞎的：不是 WPF 的檔連掃都沒掃，
        //   所以它們對 Resolution 的分子跟分母都是零。這是另一個問題，要另外量。
        //   線畫在哪是實查選的（2026-12-16，XamlFit 55 個語料專案 ＋ 這裡的 55 個）：
        //   外來檔佔 100% 的有 8 個、都已經是 exit 3；畫在「看得懂的不到 10%」在這個語料上
        //   一個專案的答案都沒改變（XamlFit 那邊多擋到 avalonia 一個，它本來回 exit 0）。
        //   往下拉到 20%／40% 會擋到 scottplot、netsparkle 這種真的混用、WPF 那半邊答得出來的 ——
        //   而永遠開火的閘門會被關掉。
        //   這個值刻意不給旗標調：真的只想看 WPF 那一塊，把路徑指到那個子目錄，分母就跟著縮小。
        // ⚠ **判定沒改、只改訊息**（跟 XamlFit 坑 187 同一類）。
        //   WinUI 的檔現在會跑名稱那一組規則，所以「都不是 WPF」後面不能只接「結果不可信」——
        //   那會讓一個真的查了 19 個檔的名稱、而且報了 45 筆的專案，看起來像什麼都沒查。
        //   不可信的是**其他那幾種**：它們是對 WPF 實查出來的，在這些檔上一條都沒跑。
        //   ⚠ 這道門的**分母沒動**（還是 Foreign），所以退出碼跟四支工具的位子都不變。
        //   要不要讓「只查了名稱」算進分母，是另一個決定，要另外量。
        // ⚠⚠ **分母刻意不動**（2026-12-17 量過才定的案，不是沒想過）。
        //   問題是：WinUI 的檔現在會跑名稱那幾組，要不要讓它們算進「分析得到的」那一邊？
        //   拿 60 個語料專案量過，會改變答案的**只有兩個**（autodarkmode、stylophone，兩個純 WinUI）：
        //   它們會從 exit 3 變成 exit 1。而在那兩個專案上，11 組規則裡**只有 4 組有候選**，
        //   其餘那幾組是對 WPF 實查出來的、一條都沒跑。兩個數字都從 WinUiRules.Ran 算，不是寫死的。
        //   所以讓它們進分母 = 使用者修完那 47 筆就會拿到 **exit 0「通過」**，
        //   而七成的規則從頭到尾沒跑過 —— 那是假綠燈，比假紅燈壞得多（坑 98／99）。
        //   這道門本來就是在擋「我只看到三成，卻告訴你沒事」。所以分母維持 Foreign。
        //
        // ⚠ 真正壞掉的是**這句話**：以前兩種完全不同的情形共用同一句。
        //   （一）純 Avalonia：19 個檔一個都沒分析 —— 下一步是「這支工具答不了這個專案」。
        //   （二）純 WinUI：19 個檔的名稱**全查過了、而且報了 47 筆**，不可信的是其餘那幾組。
        //   兩者以前都印「都不是 WPF……結果不可信」，於是（二）看起來像什麼都沒查。
        //   這是憲法第 2 條那條線，跟第六輪範本零件那句錯的理由同一類。
        var namesOnly = r.NamesOnly.Count;
        string Only(string en, string zh) => namesOnly == 0 ? "" : lang.T($" ({namesOnly} checked for names only)", $"（其中 {namesOnly} 個只查了名稱）");
        var ranOnNamesOnly = r.On.Count(c => Rules.WinUiRules.Ran.Contains(c.Check));
        var didNotRun = r.On.Count() - ranOnNamesOnly;
        if (r.Foreign.Count > 0 && 100.0 * (r.Files - r.Foreign.Count) / r.Files < MinAnalysedShare)
        {
            // 外來檔全部都是「只查了名稱」的檔 —— 名稱那幾組真的跑過，別講得像什麼都沒查
            // ⚠ 第十二輪之後十一組都在 WinUI 上跑了，「其餘 0 組沒跑」是一句不通的話 —— 而這道門照舊開火
            //   （分母還是 Foreign，要不要改是使用者的決定，見 CLAUDE.md「那道門的分母」）。所以講機制本身：
            //   每一組都跑了，只是 WinUI 的檔不算進「分析得到的」那一邊。
            if (namesOnly > 0 && namesOnly == r.Foreign.Count && didNotRun == 0)
                return Say(
                    string.Create(inv, $"all {r.Files} XAML file(s) are WinUI/UWP: all {ranOnNamesOnly} rule groups ran on them, but WinUI files do not count toward the share of the project this tool analyses"),
                    string.Create(inv, $"{r.Files} 個 XAML 檔全是 WinUI／UWP：{ranOnNamesOnly} 組規則都跑過了，但 WinUI 的檔不算進這支工具分析得到的那一份"));
            if (namesOnly > 0 && namesOnly == r.Foreign.Count)
                return Say(
                    string.Create(inv, $"all {r.Files} XAML file(s) are WinUI/UWP: the {ranOnNamesOnly} rule group(s) measured on WinUI did run on them, but the other {didNotRun} group(s) were measured on WPF and did not run at all"),
                    string.Create(inv, $"{r.Files} 個 XAML 檔全是 WinUI／UWP：量過 WinUI 的那 {ranOnNamesOnly} 組真的跑過了，但其餘 {didNotRun} 組是對 WPF 實查出來的、一條都沒跑"));
            return r.Foreign.Count + r.ParseErrors.Count == r.Files
                ? Say($"none of the {r.Files} XAML file(s) is WPF{Only("", "")}", $"{r.Files} 個 XAML 檔都不是 WPF{Only("", "")}")
                : Say(string.Create(inv, $"only {100.0 * (r.Files - r.Foreign.Count) / r.Files:F1}% of the {r.Files} XAML file(s) is WPF{Only("", "")}"),
                      string.Create(inv, $"{r.Files} 個 XAML 檔只有 {100.0 * (r.Files - r.Foreign.Count) / r.Files:F1}% 是 WPF{Only("", "")}"));
        }
        if (r.ParseErrors.Count == r.Files) return Say("no XAML file could be parsed", "XAML 檔都讀不懂");
        var wpf = r.Files - r.Foreign.Count;
        if (minCoverage > 0 && 100.0 * (wpf - r.ParseErrors.Count) / wpf < minCoverage)
            return Say(string.Create(inv, $"{r.ParseErrors.Count} of {wpf} XAML file(s) could not be parsed, above what --min-coverage {minCoverage:0.#}% allows"), string.Create(inv, $"{wpf} 個 XAML 檔有 {r.ParseErrors.Count} 個讀不懂，超過 --min-coverage {minCoverage:0.#}% 容許的"));
        // 全部關掉：沒有東西被檢查，不是通過
        if (!r.On.Any()) return Say("every rule is turned off — nothing was checked", "每一種都關掉了，等於沒檢查");
        if (r.Candidates == 0) return Say("no interactive elements found", "沒有互動元件");
        // 全部卡住才是「沒看到」；全部都是執行期的資料（名稱綁定）不是專案改得了的，也不是工具漏看
        if (minCoverage > 0 && r.Judged == 0 && r.Blocked > 0) return Say("not one element could be judged", "沒有一個元件判得出來");
        return r.Resolution < minCoverage
            ? Say(string.Create(inv, $"resolution {r.Resolution:F1}% is below --min-coverage {minCoverage:0.#}%"), string.Create(inv, $"可解析率 {r.Resolution:F1}% 低於 --min-coverage {minCoverage:0.#}%"))
            : null;
    }
}

using System.Globalization;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;

namespace XamlA11y.Core.Report;

/// <summary>結果能不能信（exit 3）。沒看到不能當成沒問題。</summary>
public static class Trust
{
    /// <summary>
    /// 看得懂的方言（WPF）至少要佔全部 XAML 檔這麼多（%），不然 exit 3。
    /// 跟 --min-coverage 擋的是不同的事，理由寫在 <see cref="Why(AuditResult, double, Lang, bool)"/> 裡。
    /// ⚠ XamlFit 有同一個常數（CommonOptions.MinAnalysedShare），值要一樣 ——
    ///   同一個 repo 在兩支工具上該得到同一種「這不是我能回答的專案」。
    /// </summary>
    public const double MinAnalysedShare = 10;

    /// <summary>
    /// 一個 XAML 都沒讀到、或讀到的全都讀不懂：回那一句；不是這兩種回 null。
    /// <c>audit</c> 的 <see cref="Why(AuditResult, double, Lang, bool)"/> 與 <c>fix</c> 共用這兩句，免得兩邊說法漂開。
    /// </summary>
    public static string? NothingRead(int files, int parseErrors, Lang lang) =>
        files == 0 ? lang.T("no .xaml or .axaml files found — result is not trustworthy", "找不到 .xaml 或 .axaml 檔，結果不可信")
        : parseErrors == files ? lang.T("no XAML file could be parsed — result is not trustworthy", "XAML 檔都讀不懂，結果不可信")
        : null;

    public static string? Why(RecordingResult r, Lang lang)
    {
        if (r.CaptureFailed > 0)
            return lang.T($"{r.CaptureFailed} capture failure(s) — result is not trustworthy", $"{r.CaptureFailed} 處採集失敗，結果不可信");
        if (r.Judged == 0)
            return lang.T("nothing was judged — result is not trustworthy", "沒有判定任何項目，結果不可信");
        return null;
    }

    /// <summary>不可信的原因；可信回 null。</summary>
    /// <param name="minCoverageFromConfig">門檻是設定檔的 <c>minCoverage</c> 給的：句子講設定檔，不講 <c>--min-coverage</c>
    ///   （使用者沒打那個旗標，照字面去命令列找會找不到；資安掃描第三段的文件與程式不一致第 3 項）。</param>
    public static string? Why(AuditResult r, double minCoverage, Lang lang, bool minCoverageFromConfig = false)
    {
        var inv = CultureInfo.InvariantCulture;
        var (gateEn, gateZh) = minCoverageFromConfig ? ("the config file's minCoverage", "設定檔的 minCoverage") : ("--min-coverage", " --min-coverage");
        string Say(string en, string zh) => lang.T(en + " — result is not trustworthy", zh + "，結果不可信");
        // ⚠ 兩種副檔名都講出來。只說 .xaml 的時候，一個 Avalonia 專案（全是 .axaml）的使用者
        //   會以為工具沒去找 —— 而事實上找了、那裡真的沒有，兩種情形的下一步完全不同
        if (r.Files == 0) return NothingRead(r.Files, r.ParseErrors.Count, lang);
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
        // ⚠⚠ **分母刻意不動**（2026-12-17 量過才定的案，不是沒想過）—— ⚠ 第十二輪之後改了，見下面。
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
        // ⚠⚠ **2026-12-17 第十二輪之後改了：WinUI 的檔算進分析得到的那一邊。** 上面那段「分母刻意不動」的理由是
        //   「其餘那幾組一條都沒跑」—— 十一組都在 WinUI 上跑了之後，那個理由不成立，而留著這道門就變成
        //   一個看檔案種類、不看分析了什麼的門。分母改成「這支工具**真的分析的檔**」，跟 XamlFit 同一條
        //   （它的 AnalysedShare 也是：不分析的才算外來；它不分析 WinUI，所以 WinUI 在那邊照舊是外來檔）。
        //   ⚠ 假綠燈那個疑慮由下一道門接住：純 WinUI 的兩個語料專案可解析率 53.8％／50.0％，
        //   預設 --min-coverage 60 照樣 exit 3 —— 而那句「可解析率 X％ 低於 60％」是真話，指得到該補哪裡。
        //   ⚠ 只在**每一組都跑**的時候才算進去（winUiAnalysed）：哪天又有一組只對 WPF 量過，
        //   這一行會自己退回舊的分母，那句「N 組跑了、M 組沒跑」也還在。
        var namesOnly = r.NamesOnly.Count;
        var ranOnNamesOnly = r.On.Count(c => Rules.WinUiRules.Ran.Contains(c.Check));
        var didNotRun = r.On.Count() - ranOnNamesOnly;
        var winUiAnalysed = didNotRun == 0;
        // ⚠ Avalonia 同一條（2026-12-22，使用者照建議定的）：第六輪之後十一組都在 Avalonia 上跑，算進分析得到的那一份。
        //   XamlFit 也是「分析了就不算外來」（它設了 avalonia.defaultFontFamily 就分析 Avalonia）。哪天拿掉一組，自己退回舊分母。
        var ranOnAvaloniaAll = r.On.Count(c => Rules.AvaloniaRules.Ran.Contains(c.Check));
        var avaloniaAnalysed = r.On.Count() - ranOnAvaloniaAll == 0;
        var avalonia = r.AvaloniaNamed.Count;
        // ⚠ 只算套 FluentTheme 的那些。全部都算的話，一個套 Semi 的純 Avalonia 專案每一組都「不判」（主題沒量過），
        //   可解析率是 0／0 = 100%，於是拿到 exit 0 —— 假綠燈（2026-12-22 實測，加這一條之前 exit 3）。
        var avaloniaCounted = avaloniaAnalysed ? r.AvaloniaMeasured.Count : 0;
        var otherTheme = avaloniaAnalysed ? avalonia - avaloniaCounted : 0;
        // ⚠ .NET MAUI：十一組都跑了（名稱四組 facts/maui-names.txt，其餘七組 facts/maui-measure.txt），但**只量了 Windows**。
        //   2026-12-23 使用者照建議定的：往上最近的專案檔把 Windows 當目標的才算進分析得到的那一份（AuditResult.MauiMeasured）——
        //   跟 Avalonia 只算 FluentTheme 底下的同一個形狀。一個只出 Android／iOS 的專案，拿 Windows 的量測發「通過」是假綠燈；
        //   找不到專案檔的（語料只抓了 .xaml 的那種）也不算，多擋一點比發錯證明好。哪天拿掉一組，自己退回「只查了部分組」。
        var maui = r.MauiNamed.Count;
        var mauiAll = r.On.Count() - r.On.Count(c => Rules.MauiRules.Ran.Contains(c.Check)) == 0;
        var mauiCounted = mauiAll ? r.MauiMeasured.Count : 0;
        var mauiUncounted = mauiAll ? maui - mauiCounted : 0;
        var notAnalysed = r.Foreign.Count - (winUiAnalysed ? namesOnly : 0) - avaloniaCounted - mauiCounted;
        var analysed = r.Files - notAnalysed;
        var what = Names(winUiAnalysed && namesOnly > 0 ? "WinUI/UWP" : null, winUiAnalysed && namesOnly > 0 ? "WinUI／UWP" : null, avaloniaCounted > 0, mauiCounted > 0);
        // 有一組不跑的時候，WinUI／Avalonia／MAUI 的檔算「只查了部分組」、不進分析得到的那一份（三邊現在都每一組都跑）
        var partial = (winUiAnalysed ? 0 : namesOnly) + (avaloniaAnalysed ? 0 : avalonia) + (mauiAll ? 0 : maui);
        // 「只有 X% 是 …」那句講的是這支真的分析的框架：WPF，加上每一組都跑的那幾個
        string Names(string? winUiEn, string? winUiZh, bool withAvalonia, bool withMaui)
        {
            List<string> en = ["WPF"], zh = ["WPF"];
            if (winUiEn is not null) { en.Add(winUiEn); zh.Add(winUiZh!); }
            if (withAvalonia) { en.Add("Avalonia under FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme"); zh.Add("套 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme 的 Avalonia"); }
            if (withMaui) { en.Add(".NET MAUI targeting Windows"); zh.Add("以 Windows 為目標的 .NET MAUI"); }
            return en.Count == 1 ? "WPF" : lang.T(string.Join(", ", en[..^1]) + " or " + en[^1], string.Join("、", zh[..^1]) + " 或 " + zh[^1]);
        }
        string Only(string en, string zh) => (partial == 0 ? "" : lang.T($" ({partial} checked for some groups only)", $"（其中 {partial} 個只查了部分組）"))
            + (mauiUncounted == 0 ? "" : lang.T($" ({mauiUncounted} .NET MAUI file(s) were checked for every group, but no project file above them targets Windows, the only platform measured, so they are not counted)", $"（{mauiUncounted} 個 .NET MAUI 檔每一組都查了，但它們上面沒有以 Windows 為目標的專案檔，而只有 Windows 量過，不算進去）"))
            + (otherTheme == 0 ? "" : lang.T($" ({otherTheme} Avalonia file(s) apply a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, or have no App.axaml above them)", $"（{otherTheme} 個 Avalonia 檔套的不是 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme、或上面沒有 App.axaml）"));
        if (notAnalysed > 0 && 100.0 * analysed / r.Files < MinAnalysedShare)
        {
            // 外來檔全部都是「只查了部分組」的檔 —— 那幾組真的跑過，別講得像什麼都沒查（winUiAnalysed 時進不來）
            if (avalonia > 0 && avalonia == r.Foreign.Count && avalonia + r.ParseErrors.Count == r.Files)
            {
                var ranOnAvalonia = r.On.Count(c => Rules.AvaloniaRules.Ran.Contains(c.Check));
                var notOnAvalonia = r.On.Count() - ranOnAvalonia;
                // ⚠ 每一組都跑、而還是走到這裡 = 套的不是 FluentTheme（或上面沒有 App.axaml）的那些檔不算分析過
                if (notOnAvalonia == 0 && otherTheme > 0)
                    return Say(
                        string.Create(inv, $"all {r.Files} XAML file(s) are Avalonia, and {otherTheme} of them apply a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, or have no App.axaml above them; every rule was measured with those five themes, so most checks on them are not judged"),
                        string.Create(inv, $"{r.Files} 個 XAML 檔全是 Avalonia，其中 {otherTheme} 個套的不是 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme、或上面沒有 App.axaml；每一條規則都是在這五套主題底下量的，所以那些檔大多不判"));
                return Say(
                    string.Create(inv, $"all {r.Files} XAML file(s) are Avalonia: the {ranOnAvalonia} group(s) measured on Avalonia did run on them, but the other {notOnAvalonia} group(s) were measured on WPF and did not run at all"),
                    string.Create(inv, $"{r.Files} 個 XAML 檔全是 Avalonia：量過 Avalonia 的那 {ranOnAvalonia} 組真的跑過了，但其餘 {notOnAvalonia} 組是對 WPF 實查出來的、一條都沒跑"));
            }
            // 純 MAUI：名稱那幾組真的跑過、報的是真的，但其餘幾組一條都沒跑，而且量的只有 Windows
            if (maui > 0 && maui == r.Foreign.Count && maui + r.ParseErrors.Count == r.Files)
            {
                var ranOnMaui = r.On.Count(c => Rules.MauiRules.Ran.Contains(c.Check));
                var notOnMaui = r.On.Count() - ranOnMaui;
                // 每一組都跑了：「其餘 0 組沒跑」講不通，改講機制（Avalonia #87、WinUI 第十二輪同一句形狀）
                if (notOnMaui == 0)
                    return Say(
                        string.Create(inv, $"all {r.Files} XAML file(s) are .NET MAUI: all {ranOnMaui} rule groups ran on them, but they were measured on Windows only, and the project of {mauiUncounted} of them does not target Windows (or this tool found no project file saying so), so those do not count toward the share of files this tool analyses"),
                        string.Create(inv, $"{r.Files} 個 XAML 檔全是 .NET MAUI：{ranOnMaui} 組都跑過了，但只在 Windows 上量過，而其中 {mauiUncounted} 個的專案沒有以 Windows 為目標（或找不到寫著這件事的專案檔），所以那些不算進這支工具分析得到的那一份"));
                return Say(
                    string.Create(inv, $"all {r.Files} XAML file(s) are .NET MAUI: the {ranOnMaui} group(s) measured on .NET MAUI (Windows only) did run on them, but the other {notOnMaui} group(s) were measured on WPF and did not run at all"),
                    string.Create(inv, $"{r.Files} 個 XAML 檔全是 .NET MAUI：在 .NET MAUI 上量過的那 {ranOnMaui} 組（只量了 Windows）真的跑過了，但其餘 {notOnMaui} 組是對 WPF 實查出來的、一條都沒跑"));
            }
            if (namesOnly > 0 && namesOnly == r.Foreign.Count)
                return Say(
                    string.Create(inv, $"all {r.Files} XAML file(s) are WinUI/UWP: the {ranOnNamesOnly} rule group(s) measured on WinUI did run on them, but the other {didNotRun} group(s) were measured on WPF and did not run at all"),
                    string.Create(inv, $"{r.Files} 個 XAML 檔全是 WinUI／UWP：量過 WinUI 的那 {ranOnNamesOnly} 組真的跑過了，但其餘 {didNotRun} 組是對 WPF 實查出來的、一條都沒跑"));
            // ⚠ 純 Avalonia 這句不准出現「WinUI/UWP」（ResolutionTests 守著：兩種情形不能混成一句），所以只寫「WinUI」
            var none = Names(winUiAnalysed ? "WinUI" : null, winUiAnalysed ? "WinUI" : null, avaloniaAnalysed, mauiAll);
            return notAnalysed + r.ParseErrors.Count == r.Files
                ? Say($"none of the {r.Files} XAML file(s) is {none}{Only("", "")}", $"{r.Files} 個 XAML 檔都不是 {none}{Only("", "")}")
                : Say(string.Create(inv, $"only {100.0 * analysed / r.Files:F1}% of the {r.Files} XAML file(s) is {what}{Only("", "")}"),
                      string.Create(inv, $"{r.Files} 個 XAML 檔只有 {100.0 * analysed / r.Files:F1}% 是 {what}{Only("", "")}"));
        }
        if (r.ParseErrors.Count == r.Files) return NothingRead(r.Files, r.ParseErrors.Count, lang);
        var wpf = analysed;
        if (minCoverage > 0 && 100.0 * (wpf - r.ParseErrors.Count) / wpf < minCoverage)
            return Say(string.Create(inv, $"{r.ParseErrors.Count} of {wpf} XAML file(s) could not be parsed, above what {gateEn} {minCoverage:0.#}% allows"), string.Create(inv, $"{wpf} 個 XAML 檔有 {r.ParseErrors.Count} 個讀不懂，超過{gateZh} {minCoverage:0.#}% 容許的"));
        // 全部關掉：沒有東西被檢查，不是通過
        if (!r.On.Any()) return Say("every rule is turned off — nothing was checked", "每一種都關掉了，等於沒檢查");
        if (r.Candidates == 0) return Say("no interactive elements found", "沒有互動元件");
        // 全部卡住才是「沒看到」；全部都是執行期的資料（名稱綁定）不是專案改得了的，也不是工具漏看
        if (minCoverage > 0 && r.Judged == 0 && r.Blocked > 0) return Say("not one element could be judged", "沒有一個元件判得出來");
        return r.Resolution < minCoverage
            ? Say(string.Create(inv, $"resolution {r.Resolution:F1}% is below {gateEn} {minCoverage:0.#}%"), string.Create(inv, $"可解析率 {r.Resolution:F1}% 低於{gateZh} {minCoverage:0.#}%"))
            : null;
    }
}

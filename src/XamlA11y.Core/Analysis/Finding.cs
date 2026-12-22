using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Analysis;

public sealed record Finding(Kind Kind, Severity Severity, string File, int Line, string Element, string Message)
{
    /// <summary>認得出是哪一個元素的東西（x:Name、命令、處理器…），不含行號。</summary>
    public string Identity { get; init; } = "";

    /// <summary>同一個檔案裡同樣的鍵第幾個（1 起算）。</summary>
    public int Ordinal { get; set; } = 1;

    /// <summary>baseline 的鍵：不含行號 —— 行號會隨無關的編輯漂移，一次格式化就讓整份 baseline 失效。</summary>
    /// <remarks>降過級的（不能聚焦、停用）記「~」：之後變成能聚焦、升回 fail，就是新的一筆，不能被舊的蓋住。</remarks>
    public string BaselineKey => $"{Kind.Slug}{(Lowered ? "~" : "")}|{Escape(KeyFile ?? File)}|{(KeyFile is null ? Element : "")}|{Escape(Identity)}{(Ordinal > 1 ? "|#" + Ordinal : "")}";

    private static string Escape(string s) => s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal);

    /// <summary>名稱規則的：當成哪一個 WPF 控制項（NVDA 的念法要用）。別的規則是 null。</summary>
    public string? Control { get; init; }

    /// <summary>HelpText 或 ToolTip：NVDA 當描述念在型別後面。沒有是 ""；不確定（綁定、物件）是 null。</summary>
    public string? Description { get; init; }

    /// <summary>NVDA 會念的名稱（只有確定的：項目容器的型別名）；空名稱是 null。</summary>
    public string? SpokenName { get; init; }

    /// <summary>baseline 的鍵用這個、不用檔名：報在類別上的，多一個用它的檔案不能變成新的一筆。</summary>
    public string? KeyFile { get; init; }

    /// <summary>降了級：不能聚焦、停用、藏起來，或選單與工具列。</summary>
    public bool Lowered { get; init; }

    /// <summary>名稱是空的。清單的亂碼名稱也報 list-no-name，但它不是空的。</summary>
    public bool NameIsEmpty => Kind.NameIsEmpty && !Unreadable;

    /// <summary>名稱有，只是念不出意思（清單與進度條沒有另外一種）。</summary>
    public bool Unreadable { get; init; }

    public string Site => $"{File}:{Line}";
}

/// <summary>候選的判定結果。</summary>
public enum Verdict
{
    Pass,
    Finding,
    /// <summary>該判得出來卻卡住了（第三方控制項、專案外的樣式）：進可解析率的分母。</summary>
    Blocked,
    /// <summary>靜態不可能知道，或不該判（綁定資料、範本零件）：不進分母，但要數出來。</summary>
    NotJudged,
    Suppressed,
    /// <summary>紀錄採集失敗；單獨計數，讓紀錄入口回 exit 3。</summary>
    CaptureFailed,
}

/// <summary>一項檢查的數字。</summary>
public sealed record CheckStats(string Check)
{
    /// <summary>會算在這項檢查裡的每一種都關掉了（設定檔，或選的標準沒有這一條）。它的數字不進總數與可解析率。</summary>
    public bool Off { get; init; }

    /// <summary>
    /// 這項檢查**真的跑過幾個 XAML 檔**。
    /// ⚠ 候選 0 有兩種，而它們長得一模一樣（坑 98／99）：跑過了、真的沒東西可查（這個專案沒有清單），
    ///   跟**一個檔都沒跑**（規則是對 WPF 實查出來的，專案全是 WinUI）。後者說「沒有東西可查」是講假話。
    ///   所以報告要印的是這個數字，不是只有候選數。
    /// ⚠ 由跑迴圈的那段自己回報（<c>Context.RanOn</c>），不是事後推算出來的。
    /// </summary>
    public int Files { get; set; }

    public int Pass { get; set; }
    public int Findings { get; set; }
    public int Blocked { get; set; }
    public int NotJudged { get; set; }
    public int Suppressed { get; set; }
    public Dictionary<string, int> BlockedReasons { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> NotJudgedReasons { get; } = new(StringComparer.Ordinal);

    public int Candidates => Pass + Findings + Blocked + NotJudged + Suppressed;
    public double Resolution => Pass + Findings + Suppressed + Blocked == 0 ? 100 : 100.0 * (Pass + Findings + Suppressed) / (Pass + Findings + Suppressed + Blocked);

    public void Add(Verdict verdict, string? reason)
    {
        switch (verdict)
        {
            case Verdict.Pass: Pass++; break;
            case Verdict.Finding: Findings++; break;
            case Verdict.Suppressed: Suppressed++; break;
            case Verdict.Blocked: Blocked++; Count(BlockedReasons, reason); break;
            case Verdict.NotJudged: NotJudged++; Count(NotJudgedReasons, reason); break;
        }

        // 原因裡夾了 repo 的字（資源鍵、綁定），一個二十萬字的鍵不能把報告撐爆
        static void Count(Dictionary<string, int> map, string? reason)
        {
            var r = Rules.Context.CutMiddle(reason ?? "", 200);
            map[r] = map.GetValueOrDefault(r) + 1;
        }
    }
}

/// <summary>用 xamla11y-ignore 放過的一筆：誰、為什麼。報告要列出來，審的人才查得到。</summary>
public sealed record Suppression(Kind Kind, string File, int Line, string Element, string Reason);

/// <summary>C# 裡建的畫面：這支看不到，但要說有多少。</summary>
/// <param name="Controls">new Button { … } 這種。</param>
/// <param name="MouseHandlers">x.MouseLeftButtonUp += …，x 不是 XAML 裡有名字的元素。</param>
public sealed record CodeBuilt(int Controls, int MouseHandlers)
{
    public static readonly CodeBuilt None = new(0, 0);
    public bool Any => Controls > 0 || MouseHandlers > 0;
}

public sealed class AuditResult
{
    public required IReadOnlyList<Finding> Findings { get; init; }
    public required IReadOnlyList<CheckStats> Checks { get; init; }
    public required int Files { get; init; }

    /// <summary>依哪個標準、哪個等級。</summary>
    public Scope Scope { get; init; } = Scope.Default;

    public required IReadOnlyList<string> ParseErrors { get; init; }
    public IReadOnlyDictionary<string, string> ParseWhy { get; init; } = new Dictionary<string, string>();
    public required IReadOnlyList<(string File, string Dialect)> Foreign { get; init; }

    /// <summary>
    /// WinUI／UWP 的檔（名字是歷史：第一輪只查名稱）。⚠ 這些檔**也在** <see cref="Foreign"/> 裡（方言統計照舊）。
    /// 第十二輪之後十一組都跑，<c>Trust</c> 把它們算進分析得到的那一份；有任何一組不跑時才退回當外來檔。
    /// ⚠ JSON 的 <c>namesOnlyFiles</c> 欄位名照舊，那是消費端看得到的介面。
    /// </summary>
    public IReadOnlyList<string> NamesOnly { get; init; } = [];
    /// <summary>Avalonia 的檔：只跑了量過的那幾組（<c>AvaloniaRules.Ran</c>，名稱四組 ＋ target-size ＋ 名稱含畫面的字 ＋ 名稱一樣；欄位名是歷史）。是 Foreign 的子集。</summary>
    public IReadOnlyList<string> AvaloniaNamed { get; init; } = [];
    /// <summary>
    /// <see cref="AvaloniaNamed"/> 裡往上最近的 App.axaml 套 FluentTheme 的那些：規則是在 FluentTheme 底下量的，
    /// 套別的主題或上面沒有 App.axaml 的幾乎每一組都不判。<c>Trust</c> 只把這些算進分析得到的那一份
    /// （跟 XamlFit 同一條：分析了才不算外來；它的 Avalonia 要設了字型才分析）。
    /// </summary>
    public IReadOnlyList<string> AvaloniaMeasured { get; init; } = [];
    /// <summary>.NET MAUI 的檔：十一組都跑（<c>MauiRules.Ran</c>），但只量了 Windows。是 Foreign 的子集；分母只算其中 <see cref="MauiMeasured"/> 那些。欄位名是歷史。</summary>
    public IReadOnlyList<string> MauiNamed { get; init; } = [];
    /// <summary><see cref="MauiNamed"/> 裡往上最近的專案檔把 Windows 當目標的那些（<c>Project.TargetsWindows</c>）：十一組只量了 Windows，<c>Trust</c> 只把這些算進分析得到的那一份。</summary>
    public IReadOnlyList<string> MauiMeasured { get; init; } = [];
    public required IReadOnlyList<ThemeUse> Themes { get; init; }
    /// <summary>不認得的控制項 → 卡住幾個位置。</summary>
    public required IReadOnlyList<(string Element, int Count)> UnknownControls { get; init; }
    /// <summary>沒作用的 xamla11y-ignore 與原因（「檔:行: 為什麼」）：沒寫理由、或停在被註解掉的元素前面。</summary>
    public required IReadOnlyList<string> InvalidIgnores { get; init; }

    /// <summary>放過的（xamla11y-ignore）與理由。</summary>
    public IReadOnlyList<Suppression> Suppressions { get; init; } = [];

    /// <summary>用不到的 xamla11y-ignore（「檔:行」）：它管的元素沒有問題。留著的話，之後再壞也會被蓋住。</summary>
    public IReadOnlyList<string> UnusedIgnores { get; init; } = [];

    public CodeBuilt CodeBuilt { get; init; } = CodeBuilt.None;

    /// <summary>沒關掉的檢查。</summary>
    public IEnumerable<CheckStats> On => Checks.Where(r => !r.Off);

    public int Pass => On.Sum(r => r.Pass);
    public int Blocked => On.Sum(r => r.Blocked);
    public int NotJudged => On.Sum(r => r.NotJudged);
    public int Suppressed => On.Sum(r => r.Suppressed);
    public int Judged => On.Sum(r => r.Pass + r.Findings + r.Suppressed);
    public int Candidates => On.Sum(r => r.Candidates);

    /// <summary>
    /// 可解析率：判得出來的 ÷（判得出來的 + 卡住的）。「靜態不可能知道」的不在分母。
    /// 只看預設會擋的四項（findings.json 的 gate）：其他的預設不擋，也幾乎不會卡住，算進來會把名稱整批看不到的專案墊高過關。
    /// 關掉的檢查不算：不看的東西看不到，不是結果不可信。
    /// </summary>
    public double Resolution
    {
        get
        {
            double judged = GateJudged, blocked = GateBlocked;
            return judged + blocked == 0 ? (Judged > 0 || (Blocked == 0 && NotJudged > 0) ? 100 : 0) : 100.0 * judged / (judged + blocked);
        }
    }

    /// <summary>可解析率的分子與分母：百分比旁邊印的要是這兩個數，不是全部的。</summary>
    public int GateJudged => On.Where(r => Kinds.IsGate(r.Check)).Sum(r => r.Pass + r.Findings + r.Suppressed);
    public int GateBlocked => On.Where(r => Kinds.IsGate(r.Check)).Sum(r => r.Blocked);

    /// <summary>只留這些檔案的（--only）。樣式、資源照樣從整個專案讀。</summary>
    public AuditResult Only(IReadOnlySet<string> files)
    {
        var judgements = Judgements.Where(j => files.Contains(j.File)).ToList();
        var stats = Checks.ToDictionary(c => c.Check, c => new CheckStats(c.Check) { Off = c.Off }, StringComparer.Ordinal);
        foreach (var j in judgements) stats[j.Check].Add(j.Verdict, j.Reason);
        bool Here(string site) => files.Any(f => site.StartsWith(f + ":", StringComparison.Ordinal));
        return new AuditResult
        {
            // 自己的類別只報一次、報在別的檔案：這個檔案有用到它就要帶上
            Findings = [.. Findings.Where(f => files.Contains(f.File) || f.KeyFile is not null && judgements.Any(j => j.Check == f.Kind.Check && j.Element.Name.LocalName == f.Identity))],
            Checks = [.. Checks.Select(c => stats[c.Check])],
            Files = files.Count,
            Scope = Scope,
            ParseErrors = [.. ParseErrors.Where(files.Contains)],
            ParseWhy = ParseWhy,
            Foreign = [.. Foreign.Where(f => files.Contains(f.File))],
            NamesOnly = [.. NamesOnly.Where(files.Contains)],
            AvaloniaNamed = [.. AvaloniaNamed.Where(files.Contains)],
            AvaloniaMeasured = [.. AvaloniaMeasured.Where(files.Contains)],
            MauiNamed = [.. MauiNamed.Where(files.Contains)],
            MauiMeasured = [.. MauiMeasured.Where(files.Contains)],
            Themes = Themes,
            UnknownControls = [.. judgements.Where(j => j.Control is not null).GroupBy(j => j.Control!).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).ThenBy(x => x.Key, StringComparer.Ordinal)],
            InvalidIgnores = [.. InvalidIgnores.Where(Here)],
            UnusedIgnores = [.. UnusedIgnores.Where(Here)],
            Suppressions = [.. Suppressions.Where(s => files.Contains(s.File))],
            Judgements = judgements,
        };
    }

    public ScanGaps Gaps { get; init; } = new();

    /// <summary>每個候選的判定（Oracle 比對用；--json 不含）。</summary>
    public IReadOnlyList<Judgement> Judgements { get; init; } = [];
}

/// <param name="Element">XAML 元素。</param>
public sealed record Judgement(string Check, Verdict Verdict, System.Xml.Linq.XElement Element, string File, int Line, string? Reason, Kind? Kind)
{
    /// <summary>不認得的控制項（卡住的原因）。</summary>
    public string? Control { get; init; }
}

using XamlA11y.Cli;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;

namespace XamlA11y.Tests;

internal static class Kit
{
    public const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" " +
                             "xmlns:local=\"clr-namespace:App\" xmlns:hc=\"https://handyorg.github.io/handycontrol\" xmlns:md=\"http://materialdesigninxaml.net/winfx/xaml/themes\"";

    public const string Icon = "<Path Data=\"M0,0 L9,9 Z\"/>";

    public static string Window(string body, string resources = "") =>
        $"<Window {Ns} x:Class=\"App.Main\"><Window.Resources>{resources}</Window.Resources><StackPanel>{body}</StackPanel></Window>";

    /// <summary>視窗裡放一段 XAML，跑全部規則。</summary>
    public static AuditResult Audit(string body, string resources = "", IReadOnlyDictionary<string, string>? treatAs = null, AuditOptions? options = null, params (string File, string Xaml)[] more) =>
        Auditor.Run(Project.FromText(Window(body, resources), treatAs, more), options);

    public static List<string> Kinds(string body, string resources = "") => [.. Audit(body, resources).Findings.Select(f => f.Kind.Slug)];

    public static string Verdicts(AuditResult r, string check) =>
        string.Join(",", r.Judgements.Where(j => j.Check == check).Select(j => j.Kind?.Slug ?? j.Verdict.ToString()));

    /// <summary>一段 XAML 在一項檢查裡的判定。</summary>
    public static string Verdict(string check, string body, string resources = "") => Verdicts(Audit(body, resources), check);

    /// <summary>判定，沒判的連原因。</summary>
    public static string Why(AuditResult r, string check) =>
        string.Join(",", r.Judgements.Where(j => j.Check == check).Select(j => j.Kind?.Slug ?? $"{j.Verdict}: {j.Reason}".TrimEnd(' ', ':')));

    public static string[] SlugsOf(AuditResult r, string check) => [.. r.Findings.Where(f => f.Kind.Check == check).Select(f => f.Kind.Slug)];
    public static string[] Slugs(AuditResult r) => [.. r.Findings.Select(f => f.Kind.Slug).Distinct().Order(StringComparer.Ordinal)];

    // ── 另外宣告命名空間的視窗 ──

    /// <summary>
    /// 同一件事做兩種大小（n 與 <paramref name="factor"/>×n），回**成長的次方**：
    /// 線性是 1、n log n 大約 1.1、**二次方是 2**。
    /// <para>
    /// ⚠ 為什麼不用「跑完要在 N 秒內」那種寫法：那是**牆鐘預算**，而它量的是機器現在忙不忙，
    /// 不是演算法的複雜度 —— 坑 121 實測過，機器一忙同一棵樹就會自己紅。次方會自己抵消掉
    /// 機器速度：兩邊一起變慢，商不變。
    /// </para>
    /// <para>
    /// ⚠ 回次方而不是回「慢了幾倍」，是為了讓**門檻跨測試可比**：倍數要配著放大幾倍才看得懂
    /// （放大 4 倍時二次方是 16，放大 8 倍時是 64），次方永遠是「2 就是二次方」。
    /// </para>
    /// <para>
    /// ⚠ **準備的那一段不算進去**：<paramref name="prepare"/> 收大小、回「要被計時的那一下」。
    /// 把產字串、建資料夾、寫檔算進去的話，量到的有一大半是 I/O 與配置，而那一半**對機器忙不忙
    /// 特別敏感** —— 實測 `Many_fields_are_not_quadratic` 把準備算進去時，乾淨的程式碼在加壓之後
    /// 次方從 1.39 漂到 1.68，離門檻只剩 0.1；拿掉之後才穩得下來。（那幾個數字是暖機一次時量的，見下一條。）
    /// </para>
    /// <para>
    /// ⚠ 四個細節都是必要的，不要精簡掉：
    /// <list type="number">
    /// <item>**先暖機三次**：JIT 與各種只建一次的表，不先跑掉的話會整碗算在小的那一邊，
    /// 把次方壓小 —— 那正是會放過二次方的方向。⚠⚠ **一次不夠，而且這件事真的出過事**：.NET 的分層編譯
    /// 要跑過幾輪才換成最佳化過的程式碼，暖機一次的時候 `Many_fields_are_not_quadratic` 量到 1.32，
    /// 暖機三次以上變成 **1.9** —— 那條路上真的有四段二次方，被暖機不夠遮掉了，CI 偶爾紅就是它們冒頭。</item>
    /// <item>**各跑 <paramref name="times"/> 次取最小值，而且小的、大的輪流跑**：卡頓只會讓某一次變慢、不會讓它變快，
    /// 所以最小值對雜訊是穩的（平均值不是）。分兩段量的話一陣忙只落在其中一邊，加壓時量出過負的次方。</item>
    /// <item>**兩邊都要大到量得出來**：小的那邊若落在毫秒級的雜訊裡，算出來的就是雜訊的次方。</item>
    /// </list>
    /// </para>
    /// <para>
    /// ⚠ 門檻**每一處自己訂，而且要寫下量到的值**：常數項會把次方往下壓，所以「線性的程式碼
    /// 量起來剛好是 1」並不成立。門檻擺在
    /// 量到的值與 2 之間，兩個數字都寫在呼叫的地方，漂了才看得見。
    /// </para>
    /// </summary>
    public static double Growth(Func<int, Action> prepare, int small, int factor = 4, int times = 2, int warmups = 3, bool threadCpu = false)
    {
        for (var w = 0; w < warmups; w++) prepare(small)();
        // 小的、大的輪流跑，不是先跑完小的再跑大的：機器忙起來是一陣一陣的，
        // 分兩段量的話那一陣只落在其中一邊，加壓時真的量出過負的次方（小的 0.6 秒、大的 0.2 秒）。
        double a = double.MaxValue, b = double.MaxValue;
        for (var i = 0; i < times; i++)
        {
            a = Math.Min(a, Once(small));
            b = Math.Min(b, Once(small * factor));
        }

        var g = Math.Log(b / a) / Math.Log(factor);
        if (Environment.GetEnvironmentVariable("GROWTH_LOG") is { Length: > 0 } log) System.IO.File.AppendAllText(log, $"{small}\t{a:0.000}\t{b:0.000}\t{g:0.00}\n");
        return g;

        double Once(int n)
        {
            var run = prepare(n);
            if (threadCpu)
            {
                // 整理記憶體也算在觸發它的那條執行緒上，而大的那一輪堆得比較大、每次整理也比較貴：
                // 乾淨的程式碼因此量到 1.38。先清乾淨，計時那一段盡量不准整理（量的是演算法，不是 GC）。
                // ⚠ 「不准整理」是整個行程一份，xUnit 又會平行跑測試類別：兩條同時進來，第二條會丟
                //   「The NoGCRegion mode was already in progress」（CI 的 windows job 真的踩到）。所以一次只准一條量。
                lock (NoGcGate)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    var noGc = GC.TryStartNoGCRegion(240_000_000);
                    try
                    {
                        if (ThreadCpu() is { } before)
                        {
                            run();
                            return ThreadCpu()!.Value - before;
                        }
                    }
                    finally
                    {
                        // 別的測試在這段時間裡呼叫 GC.Collect 或配置超過額度，區段會自己結束；那時再 End 會丟例外。
                        if (noGc && System.Runtime.GCSettings.LatencyMode == System.Runtime.GCLatencyMode.NoGCRegion)
                        {
                            try { GC.EndNoGCRegion(); }
                            catch (InvalidOperationException) { }
                        }
                    }
                }
            }

            var clock = System.Diagnostics.Stopwatch.StartNew();
            run();
            return clock.Elapsed.TotalSeconds;
        }
    }

    private static readonly object NoGcGate = new();

    /// <summary>
    /// 這條執行緒自己用掉的 CPU（Windows 是週期數、Linux 是秒，只拿來相除，單位不重要）；別的系統回 null，退回牆鐘。
    /// ⚠ 給 `Growth(threadCpu: true)` 用：小的那一輪短到塞得進一個排程時間片（約 0.02 秒）、大的那一輪塞不進的時候，
    /// 機器一忙，大的那一輪每一次都要排隊、小的那一輪每一次都不用 —— 取最小值也救不回來，乾淨的程式碼加壓量到過 2.91。
    /// 只算這條執行緒，所以只能給**單執行緒**的工作用（`fix` 那一條會開別的執行緒，不能用）。
    /// ⚠ 不用 `GetThreadTimes`：它跟著時鐘中斷走，一格 15.6 毫秒，比要量的東西還粗。
    /// </summary>
    private static double? ThreadCpu()
    {
        if (OperatingSystem.IsWindows()) return QueryThreadCycleTime(GetCurrentThread(), out var cycles) ? cycles : null;
        if (!OperatingSystem.IsLinux()) return null;
        try { return clock_gettime(3 /* CLOCK_THREAD_CPUTIME_ID */, out var t) == 0 ? t.Sec + t.Nsec / 1e9 : null; }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return null; }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);

    [System.Runtime.InteropServices.DllImport("libc")]
    private static extern int clock_gettime(int clock, out TimeSpec time);

    private struct TimeSpec
    {
        public long Sec;
        public long Nsec;
    }

    /// <summary>`Growth` 回的次方到了這裡就是二次方。斷言一律寫 `&lt; Kit.Quadratic - 餘裕`，不要寫裸數字。</summary>
    public const double Quadratic = 2;


    public static string WindowNs(string extraNs, string body, string resources = "") =>
        $"<Window {Ns} {extraNs} x:Class=\"App.Main\"><Window.Resources>{resources}</Window.Resources><StackPanel>{body}</StackPanel></Window>";

    public static AuditResult AuditNs(string extraNs, string body, string resources = "") => Auditor.Run(Project.FromText(WindowNs(extraNs, body, resources)));

    public static string VerdictNs(string ns, string check, string body) => Verdicts(Auditor.Run(Project.FromText($"<Window {Ns} {ns}><StackPanel>{body}</StackPanel></Window>")), check);

    // ── 連程式碼一起的專案 ──

    public static Folder Files(string body, string code = "", string resources = "", string ext = ".cs") =>
        new Folder().Add("Main.xaml", Window(body, resources)).Add("Main.xaml" + ext, code);

    public static AuditResult AuditWithCode(string xaml, string code)
    {
        using var f = new Folder().Add("Main.xaml", xaml).Add("Code.cs", code);
        return f.Audit();
    }

    public static AuditResult AuditBody(string body, string code = "", string resources = "") => AuditWithCode(Window(body, resources), code);

    public static string VerdictWithCode(string check, string xaml, string code = "", params (string File, string Text)[] more)
    {
        using var f = new Folder().Add("Main.xaml", Window(xaml)).Add("Code.cs", code);
        foreach (var (file, text) in more) f.Add(file, text);
        return string.Join(",", f.Audit().Judgements.Where(j => j.Check == check).Select(j => j.Verdict));
    }

    public const string NoteList = "<ListBox ItemsSource=\"{Binding Notes}\" DisplayMemberPath=\"Title\"/>";
    public const string Note = "namespace A; public class Note { public string Title { get; set; } = \"\"; } public class Vm { public ObservableCollection<Note> Notes { get; } = new(); }";

    public static string Csproj(params string[] packages) =>
        "<Project><ItemGroup>" + string.Concat(packages.Select(p => $"<PackageReference Include=\"{p.Split(' ')[0]}\" Version=\"{p.Split(' ')[1]}\"/>")) + "</ItemGroup></Project>";

    public static Folder Good() => new Folder().Add("Main.xaml", Window("<Button Content=\"Save\"/>"));
    public static Folder Bad() => new Folder().Add("Main.xaml", Window($"<Button Content=\"ok\"/><Button>{Icon}</Button>"));

    public static string Html(AuditResult r, int exit = 1, Lang? lang = null, string? why = null) => HtmlReport.Create(r, r.Findings, exit, 0, why, "1.0", lang);

    // ── 焦點 ──

    public const string FocusTemplate =
        "<ControlTemplate x:Key=\"T\" TargetType=\"Button\"><Border x:Name=\"b\"/><ControlTemplate.Triggers><Trigger Property=\"IsKeyboardFocused\" Value=\"True\"><Setter TargetName=\"b\" Property=\"Background\" Value=\"Red\"/></Trigger></ControlTemplate.Triggers></ControlTemplate>";

    /// <summary>拿掉焦點框、換了範本的按鈕。</summary>
    public static string FocusButton(string triggers) =>
        $"<Button Content=\"x\" FocusVisualStyle=\"{{x:Null}}\"><Button.Template><ControlTemplate TargetType=\"Button\"><Border x:Name=\"b\"><ContentPresenter/></Border>{triggers}</ControlTemplate></Button.Template></Button>";

    // ── 每一種問題都有一個的視窗 ──

    public const string Everything = """
        <Button ToolTip="Delete"><Path Data="M0,0 L9,9 Z"/></Button>
        <Button><StackPanel><TextBlock Text="Save"/></StackPanel></Button>
        <Button FontFamily="Segoe MDL2 Assets" Content="&#xE74D;"/>
        <Button Content="×"/>
        <Label Target="{Binding ElementName=n}" Content="Name"/><TextBox x:Name="n"/>
        <Border MouseLeftButtonUp="OnOpen"/>
        <Button Content="a" IsTabStop="False"/>
        <Button Content="b" FocusVisualStyle="{x:Null}" Template="{StaticResource T}"/>
        <GroupBox Header="Files"><ListBox/></GroupBox>
        <ProgressBar/><ContentControl/>
        <StackPanel><Button Content="Edit" Click="A"/><Button Content="Edit" Click="B"/></StackPanel>
        <Button Content="Export" AutomationProperties.Name="Write to disk"/>
        <StackPanel Orientation="Horizontal"><Button Content="c" Width="18" Height="30"/><Button Content="d" Width="18" Height="30"/></StackPanel>
        """;

    public const string EverythingTemplate = "<ControlTemplate x:Key=\"T\" TargetType=\"Button\"><Border><ContentPresenter/></Border></ControlTemplate>";

    /// <summary>上面那一組有的種類（item-type-name 要有 C#）。</summary>
    public static IEnumerable<string> KindsInEverything => Core.Analysis.Kinds.Static.Select(k => k.Slug).Where(s => s != "item-type-name");

    public static string RecordingSample(string name) =>
        Path.Combine(ActionContractTests.RepoRoot(), "samples", "demo", "recordings", name + ".json");

    public static AuditResult AuditEverything(Scope? scope = null, Dictionary<string, Severity>? rules = null) =>
        Audit(Everything, EverythingTemplate, options: new AuditOptions { Scope = scope ?? Scope.Default, Severities = rules ?? [] });
}

/// <summary>暫存資料夾裡的專案。</summary>
internal sealed class Folder : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("xamla11y-test-").FullName;

    public Folder Add(string file, string content)
    {
        var path = Path.Combine(Root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return this;
    }

    public string At(string file) => Path.Combine(Root, file);
    public AuditResult Audit(AuditOptions? options = null, IReadOnlyDictionary<string, string>? treatAs = null) => Auditor.Run(Project.Load(Root, [], treatAs), options);

    public (int Exit, string Out, string Err) Run(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var exit = Program.Run(args, o, e);
        return (exit, o.ToString(), e.ToString());
    }

    public void Dispose()
    {
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { }
    }
}

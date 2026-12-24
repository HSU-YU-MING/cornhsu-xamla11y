using XamlA11y.Core.Analysis;
using XamlA11y.Core.Rules;

namespace XamlA11y.Tests;

/// <summary>指令列：退出碼、旗標、說明、主控台。</summary>
public sealed class CliTests
{
    [Fact]
    public void Recorded_warnings_are_opt_in_as_a_gate_and_output_their_group()
    {
        using var p = new Folder();
        var capture = Kit.RecordingSample("unreachable");
        var fingerprint = Kit.RecordingSample("expected-fingerprint");
        var run = p.Run("recording", capture, fingerprint, Kit.RecordingSample("expectations"));
        Assert.Equal(0, run.Exit);
        Assert.Contains("out of reach of the keyboard: 1 (task-node-unreachable 1)", run.Out, StringComparison.Ordinal);
        Assert.Contains("warn task-node-unreachable [task-reachability]", run.Out, StringComparison.Ordinal);
        Assert.Contains("Expected node: primary", run.Out, StringComparison.Ordinal);
        Assert.Equal(1, p.Run("recording", capture, fingerprint, Kit.RecordingSample("expectations"), "--fail-on", "warn").Exit);
    }

    /// <summary>
    /// 第二個入口的三種寫法**輸出要逐字相同**。
    ///
    /// ⚠ 比的是整份 stdout，不是退出碼：只比退出碼的話，三條路各讀了不同的檔也會一起 0。
    /// 旗標那一組是四件套共同的寫法（另外三支只能是旗標 —— 它們的第一個位置參數是掃描根，
    /// 而那是 XamlContrast 1.x 的凍結語法）；位置參數與 `recording` 子指令 0.1 就有，所以留著。
    /// </summary>
    [Fact]
    public void The_three_ways_to_name_a_recording_print_the_same_thing()
    {
        using var p = new Folder();
        string[] inputs = [Kit.RecordingSample("unreachable"), Kit.RecordingSample("expected-fingerprint"), Kit.RecordingSample("expectations")];
        var positional = p.Run("recording", inputs[0], inputs[1], inputs[2]);
        var flagged = p.Run("recording", "--screen", inputs[0], "--expect-fingerprint", inputs[1], "--expectations", inputs[2]);
        var atRoot = p.Run("--screen", inputs[0], "--expect-fingerprint", inputs[1], "--expectations", inputs[2]);

        Assert.Equal(0, positional.Exit);
        Assert.Equal(positional.Exit, flagged.Exit);
        Assert.Equal(positional.Exit, atRoot.Exit);
        Assert.Equal(positional.Out, flagged.Out);
        Assert.Equal(positional.Out, atRoot.Out);
    }

    /// <summary>
    /// ⚠ 混用兩種寫法是用法錯誤，不是「旗標贏」或「位置參數贏」。挑一邊贏的話，另一邊那份
    /// 畫面資料被靜靜丟掉，而輸出長得跟讀對了一模一樣 —— 沒有人會發現讀的是另一份。
    /// </summary>
    [Fact]
    public void Mixing_the_two_spellings_is_a_usage_error()
    {
        using var p = new Folder();
        var one = Kit.RecordingSample("normal");
        var run = p.Run("recording", one, Kit.RecordingSample("expected-fingerprint"), Kit.RecordingSample("expectations"), "--screen", one);
        Assert.Equal(2, run.Exit);
        Assert.Contains("not both", run.Err, StringComparison.Ordinal);
    }

    /// <summary>
    /// ⚠ `audit` 沒有旗標白名單，所以 `Options` 一收這三個旗標，`audit . --screen x` 就會
    /// **默默忽略**它、照常稽核專案 —— 輸出看起來完全正常。三個指令都要擋，而且要指去對的地方
    /// （`fix` 的通用訊息說 "belongs to 'xamla11y audit'"，對這三個是錯的指路）。
    /// </summary>
    [Theory]
    [InlineData("audit")]
    [InlineData("walk")]
    [InlineData("fix")]
    public void The_recording_flags_are_refused_by_the_project_commands(string command)
    {
        using var p = new Folder();
        p.Add("a.xaml", "<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' />");
        var run = p.Run(command, p.Root, "--screen", Kit.RecordingSample("normal"));
        Assert.Equal(2, run.Exit);
        Assert.Contains("reads recorded screen data", run.Err, StringComparison.Ordinal);
    }

    /// <summary>三個輸入缺一個就是用法錯誤：少一個就讀不成，不要猜一個預設檔名。</summary>
    [Fact]
    public void The_flag_spelling_needs_all_three_inputs()
    {
        using var p = new Folder();
        var run = p.Run("--screen", Kit.RecordingSample("normal"));
        Assert.Equal(2, run.Exit);
        Assert.Contains("--expect-fingerprint", run.Err, StringComparison.Ordinal);
        Assert.Contains("--expectations", run.Err, StringComparison.Ordinal);
    }

    [Fact]
    public void Help_works_after_the_command()
    {
        using var p = new Folder();
        Assert.Equal(0, p.Run("audit", "--help").Exit);
    }

    /// <summary>主控台：多的時候依種類分組、列檔案；忘了打 audit 會提示。</summary>
    [Fact]
    public void Many_findings_are_grouped()
    {
        using var f = new Folder().Add("A.xaml", Kit.Window(string.Concat(Enumerable.Repeat("<TextBox/>", 30)))).Add("B.xaml", Kit.Window(string.Concat(Enumerable.Repeat("<TextBox/>", 20))));
        var o = f.Run("audit", f.Root).Out;
        Assert.Contains("fail input-no-name ×50", o, StringComparison.Ordinal);
        Assert.Contains("… and 46 more", o, StringComparison.Ordinal);
        Assert.Contains("most in: A.xaml ×30, B.xaml ×20", o, StringComparison.Ordinal);
        var forgot = f.Run(f.Root);
        Assert.Equal(2, forgot.Exit);
        Assert.Contains("did you mean 'xamla11y audit <folder>'?", forgot.Err, StringComparison.Ordinal);
        Assert.DoesNotContain("did you mean", f.Run("audti").Err, StringComparison.Ordinal);
    }

    [Fact]
    public void Rules_in_chinese()
    {
        using var f = new Folder();
        Assert.Contains("控制項沒有名稱", f.Run("rules", "--lang", "zh-Hant").Out, StringComparison.Ordinal);
        Assert.Contains("Control has no accessible name", f.Run("rules").Out, StringComparison.Ordinal);
        Assert.Equal(2, f.Run("rules", "--lang", "zh").Exit);
        Assert.Equal(2, f.Run("rules", "extra").Exit);
    }

    /// <summary>
    /// `--help` 不能說「只查 WPF」：audit 讀 WPF、WinUI／UWP、Avalonia、.NET MAUI，目標清單要列出 `Target` 收的每一種副檔名，
    /// 而且要講清楚 walk 與 fix 只讀 WPF。⚠ 0.6.0 的 `--help` 還印著「Only WPF XAML is checked.」，跟同一支的 `rules` 互相矛盾
    /// （坑 127 的同一個形狀：手寫的框架句子在 Usage.cs 裡漂掉）。
    /// </summary>
    [Fact]
    public void The_usage_names_every_framework_and_every_target_it_takes()
    {
        using var f = new Folder();
        var help = f.Run("--help").Out;
        Assert.DoesNotContain("Only WPF XAML is checked", help, StringComparison.Ordinal);
        foreach (var framework in (string[])["WPF", "WinUI/UWP", "Avalonia", ".NET MAUI"])
            Assert.Contains(framework, help.Split('\n')[0], StringComparison.Ordinal);
        var auditLine = help.Split('\n').Single(l => l.Contains("xamla11y audit <", StringComparison.Ordinal));
        var listed = System.Text.RegularExpressions.Regex.Matches(auditLine, @"\.[a-z]+\b").Select(m => m.Value).ToArray();
        Assert.Equal([".csproj", ".vbproj", ".sln", ".slnx", ".xaml", ".axaml"], listed);
        Assert.Contains("walk and fix read WPF files only", help, StringComparison.Ordinal);
        // 每一種列出來的副檔名真的收（不是 exit 2「not a folder, project or XAML file」）
        foreach (var ext in (string[])[".csproj", ".vbproj", ".sln", ".slnx", ".xaml", ".axaml"])
        {
            f.Add("x" + ext, ext.EndsWith("xaml", StringComparison.Ordinal) ? Kit.Window("<Button Content=\"Save\"/>") : "<Project/>");
            Assert.DoesNotContain("not a folder, project or XAML file", f.Run("audit", f.At("x" + ext)).Err, StringComparison.Ordinal);
        }
    }

    [Theory] // ⚠ 框架那一節要跟「它找什麼」在同一個地方：使用者問一次就該知道這支讀不讀
             // 他的專案。兩種語言都要有 —— 這支的規則目錄是雙語的，漏一邊等於那一邊的
             // 使用者看不到這件事
    [InlineData("en")]
    [InlineData("zh-Hant")]
    public void The_rule_catalogue_says_which_frameworks_it_reads(string lang)
    {
        using var p = new Folder();
        var run = p.Run("rules", "--lang", lang);
        Assert.Equal(0, run.Exit);
        var text = run.Out;

        Assert.Contains("WPF", text, StringComparison.Ordinal);
        Assert.Contains("Avalonia", text, StringComparison.Ordinal);
        Assert.Contains("WinUI", text, StringComparison.Ordinal);
        Assert.Contains(".NET MAUI", text, StringComparison.Ordinal);
        Assert.Contains("Xamarin.Forms", text, StringComparison.Ordinal);
        // 兩種副檔名都掃，而且目錄要寫出理由 —— 不然下一個人會覺得一支 WPF 工具
        // 掃一個非 WPF 的副檔名是多餘的、順手拿掉
        Assert.Contains(".axaml", text, StringComparison.Ordinal);
        // 宣稱支援而沒實查過比不支援糟（憲法第 3 條）：理由要在，不是只有結論
        Assert.Contains(lang == "zh-Hant" ? "實查" : "checked against", text, StringComparison.Ordinal);
        Assert.Contains("AutomationPeer", text, StringComparison.Ordinal);

        // ⚠⚠ 反過來那一邊也要擋：**明明查了卻說沒查**。WinUI 的檔現在真的跑名稱那四組
        //   （七輪量測、語料上報出數百筆），所以它**不可以**還留在「找到、點名、不稽核」那一列 ——
        //   那句話會讓使用者以為把 WinUI 專案丟進來只會被點名跳過，結果拿到一疊 finding。
        //   2026-12-17 實際發生過：判定接上去了，而這一節、兩份 README、XamlAudit 的跨工具矩陣
        //   與 CLAUDE.md 四處全都還寫著舊的那一句。
        var notAudited = lang == "zh-Hant" ? "找到、點名、不稽核" : "found, named, not audited";
        var line = text.Split('\n').Single(l => l.Contains(notAudited, StringComparison.Ordinal));
        Assert.DoesNotContain("WinUI", line, StringComparison.Ordinal);
        // ⚠ Avalonia 同一件事：名稱那幾組在 Avalonia 上也跑了，它不准還留在「不稽核」那一列，
        //   而且要有自己的一列（只查名稱那幾組）
        Assert.DoesNotContain("Avalonia", line, StringComparison.Ordinal);
        // ⚠ .NET MAUI 同一件事（名稱四組在 Windows 上量過、接上了），而它自己那一列要講「只量了 Windows」
        Assert.DoesNotContain("MAUI", line, StringComparison.Ordinal);
        Assert.Contains(text.Split('\n'), l => l.Contains(".NET MAUI", StringComparison.Ordinal) && l.Contains("Windows", StringComparison.Ordinal));
        Assert.Contains(text.Split('\n'), l => l.Contains(lang == "zh-Hant" ? "Avalonia（" : "Avalonia (", StringComparison.Ordinal));
        // 而它要出現在自己那一列，講清楚只跑量過的那幾組 —— 只把它從上面那一列拿掉會讓它整個消失。
        // ⚠ 這裡故意不釘「只查 N 組」裡的 N：那個數字會隨著下一組接上去而變，
        //   釘它等於每接一組就要改一次測試。數字正確不正確由
        //   `No_group_that_runs_on_winui_is_listed_as_not_running` 從真相源算。
        var ownRow = lang == "zh-Hant" ? "WinUI／UWP（" : "WinUI/UWP (";
        Assert.Contains(text.Split('\n'), l => l.Contains(ownRow, StringComparison.Ordinal));
        // 其餘那幾組不跑，所以純 WinUI 的專案照樣不可信：這一句不能被縮掉
        Assert.Contains("exit 3", text, StringComparison.Ordinal);
    }

    [Fact] // 四件套對齊：另外三支的規則目錄只能是旗標（裸的 rules 關鍵字會跟同名資料夾撞，
           // 而那是 XamlContrast 1.x 的凍結語法）。這裡的子指令先有，所以加別名、不改名
    public void The_rules_flag_is_the_same_as_the_rules_subcommand()
    {
        using var f = new Folder();
        Assert.Equal(f.Run("rules").Out, f.Run("--rules").Out);
        Assert.Equal(f.Run("rules", "--lang", "zh-Hant").Out, f.Run("--rules", "--lang", "zh-Hant").Out);
        Assert.Equal(0, f.Run("--rules").Exit);
        Assert.Equal(2, f.Run("--rules", "--lang", "zh").Exit);
    }

    [Fact] // 訊息永遠寫 rules 的話，打 --rules 的人會以為這個旗標不支援
    public void The_usage_message_names_whichever_one_was_typed()
    {
        using var f = new Folder();
        Assert.Contains("usage: xamla11y rules", f.Run("rules", "--lang", "zh").Err, StringComparison.Ordinal);
        Assert.Contains("usage: xamla11y --rules", f.Run("--rules", "--lang", "zh").Err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--standard", "wcag30", "--standard takes one of: wcag22, wcag21, wcag20, en301549, en301549-v4, section508")]
    [InlineData("--level", "AAA", "--level takes 'A' or 'AA'")]
    [InlineData("--level", "a", "--level takes 'A' or 'AA'")]
    [InlineData("--lang", "zh", "--lang takes one of: en, zh-Hant")]
    [InlineData("--lang", "ZH-HANT", "--lang takes one of: en, zh-Hant")]
    public void Wrong_values_are_refused(string flag, string value, string message)
    {
        using var f = new Folder().Add("M.xaml", Kit.Window("<Button/>"));
        var r = f.Run("audit", f.Root, flag, value);
        Assert.Equal(2, r.Exit);
        Assert.Contains(message, r.Err, StringComparison.Ordinal);
    }

    [Fact]
    public void Exit_codes()
    {
        using var good = Kit.Good();
        using var bad = Kit.Bad();
        using var empty = new Folder();
        using var foreign = new Folder().Add("Main.xaml", "<Window xmlns=\"https://github.com/avaloniaui\"/>");
        using var broken = new Folder().Add("Main.xaml", "<Window");
        using var nothing = new Folder().Add("Main.xaml", Kit.Window("<TextBlock Text=\"x\"/>"));
        using var unknown = new Folder().Add("Main.xaml", Kit.Window("<local:FancyButton/><local:FancyButton/><Button Content=\"x\"/>"));
        Assert.Equal(0, good.Run("audit", good.Root).Exit);
        Assert.Equal(1, bad.Run("audit", bad.Root).Exit);
        foreach (var f in new[] { empty, foreign, broken, nothing, unknown }) Assert.Equal(3, f.Run("audit", f.Root).Exit);
        Assert.Equal(0, unknown.Run("audit", unknown.Root, "--min-coverage", "30").Exit);
    }

    [Theory]
    [InlineData()]
    [InlineData("nope")]
    [InlineData("audit")]
    [InlineData("audit", "/definitely/not/here")]
    [InlineData("audit", "ROOT", "--nope")]
    [InlineData("audit", "ROOT", "extra")]
    [InlineData("audit", "ROOT", "--fail-on", "info")]
    [InlineData("audit", "ROOT", "--min-coverage", "NaN")]
    [InlineData("audit", "ROOT", "--min-coverage", "101")]
    [InlineData("audit", "ROOT", "--json")]
    [InlineData("audit", "ROOT", "--json", "--md")]
    [InlineData("audit", "ROOT", "--json", "a", "--json", "b")]
    [InlineData("audit", "ROOT", "--baseline", "/not/here.json")]
    [InlineData("audit", "ROOT", "--config", "/not/here.json")]
    [InlineData("audit", "ROOT", "--json", "/no/such/dir/x/y.json")]
    public void Usage_errors_exit_2(params string[] args)
    {
        using var p = Kit.Good();
        Assert.Equal(2, p.Run([.. args.Select(a => a == "ROOT" ? p.Root : a)]).Exit);
    }

    [Fact]
    public void A_folder_named_like_a_flag_can_be_audited()
    {
        using var p = new Folder().Add("--version/Main.xaml", Kit.Window("<Button Content=\"Save\"/>"));
        Assert.Equal(0, p.Run("audit", "--", p.At("--version")).Exit);
    }

    [Fact]
    public void Fail_on_warn_gates_warnings()
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window("<Button Content=\"x\" IsTabStop=\"False\"/>"));
        Assert.Equal(0, p.Run("audit", p.Root).Exit);
        Assert.Equal(1, p.Run("audit", p.Root, "--fail-on", "warn").Exit);
    }

    [Fact]
    public void A_long_first_run_points_at_the_baseline()
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window(string.Concat(Enumerable.Repeat("<TextBox/>", 12))));
        Assert.Contains("--write-baseline", p.Run("audit", p.Root).Err);
        using var few = Kit.Bad();
        Assert.DoesNotContain("--write-baseline", few.Run("audit", few.Root).Err);
    }

    [Fact]
    public void Output_is_the_same_whatever_the_culture()
    {
        using var p = Kit.Bad();
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            var invariant = p.Run("audit", p.Root).Out;
            try { System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE"); }
            catch (System.Globalization.CultureNotFoundException) { return; }
            Assert.Equal(invariant, p.Run("audit", p.Root).Out);
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void Help_lists_every_exit_code_and_rules_lists_every_kind()
    {
        using var p = new Folder();
        var help = p.Run("--help");
        Assert.Equal(0, help.Exit);
        Assert.Contains("exit codes", help.Out);
        var rules = p.Run("rules").Out;
        Assert.All(Kinds.All, k => Assert.Contains(k.Slug, rules));
    }

    /// <summary>主控台先總結：幾筆、分哪幾組、看得到多少，然後才是清單，最後是看不到的。</summary>
    [Theory]
    [InlineData("en", "    not read out: 11 (missing-name 1, ", "    out of reach of the keyboard: 2 (mouse-only 1, not-in-tab-order 1)", "  resolution ", "\n  fail ", "  unknown: 1", "    1 × names of controls: a control this tool does not know")]
    [InlineData("zh-Hant", "    念不出來：11（missing-name 1、", "    鍵盤到不了：2（mouse-only 1、not-in-tab-order 1）", "  可解析率 ", "\n  fail ", "  判不出來：1", "    1 × 控制項的名稱：這支不認得的控制項")]
    public void The_summary_comes_first(string lang, params string[] parts)
    {
        using var f = new Folder().Add("M.xaml", Kit.Window(Kit.Everything + "<local:FancyButton/><ListBox ItemsSource=\"{Binding N}\" AutomationProperties.Name=\"n\"/>", Kit.EverythingTemplate)).Add("N.cs", "class Note { } class V { public List<Note> N { get; } }");
        var output = f.Run("audit", f.Root, "--lang", lang).Out.Replace("\r\n", "\n", StringComparison.Ordinal);
        var at = -1;
        foreach (var p in parts)
        {
            var next = output.IndexOf(p, at + 1, StringComparison.Ordinal);
            Assert.True(next > at, $"{p}\n\n{output}");
            at = next;
        }
    }

    [Fact]
    public void What_is_turned_off_is_said()
    {
        using var f = Kit.Bad().Add("xamla11y.config.json", "{ \"rules\": { \"mouse-only\": \"off\", \"small-target\": \"off\" } }");
        Assert.Contains("  turned off: mouse-only elements, target size", f.Run("audit", f.Root).Out, StringComparison.Ordinal);
        Assert.Contains("  關掉的：只能用滑鼠、點擊範圍", f.Run("audit", f.Root, "--lang", "zh-Hant").Out, StringComparison.Ordinal);
        Assert.DoesNotContain("turned off", f.Run("audit", f.Root, "--config", f.Add("empty.json", "{}").At("empty.json")).Out, StringComparison.Ordinal);
    }

    /// <summary>沒有的不列：乾淨的專案只有總結。</summary>
    [Fact]
    public void A_clean_run_is_short()
    {
        using var f = Kit.Good();
        var output = f.Run("audit", f.Root).Out;
        Assert.Contains("  0 fail, 0 warn, 0 info", output, StringComparison.Ordinal);
        foreach (var word in (string[])["not read out", "unknown:", "baseline", "suppressed", "excluded", "!!"]) Assert.DoesNotContain(word, output, StringComparison.Ordinal);
        Assert.True(output.Trim().Split('\n').Length <= 7, output);
    }

    /// <summary>原因很多的時候列五個、說還有幾個。</summary>
    [Fact]
    public void Many_reasons_are_counted()
    {
        using var f = new Folder().Add("M.xaml", Kit.Window(string.Concat(Enumerable.Range(0, 7).Select(i => $"<Button Content=\"{{StaticResource k{i}}}\"/>"))));
        var output = f.Run("audit", f.Root, "--min-coverage", "0").Out;
        Assert.Contains("  unknown: 7", output, StringComparison.Ordinal);
        Assert.Equal(5, output.Split("× names of controls:").Length - 1);
        Assert.Contains("    … and 2 more reasons", output, StringComparison.Ordinal);
    }
    /// <summary>
    /// **`rules` 裡那個探針數不是打上去的。** 真相源是凍結表自己的列數。
    ///
    /// ⚠ 0.3.0 發出去的時候那一段寫著「七輪、143 支探針」，而凍結表已經是 174 列 ——
    /// 判定接上去了、README ×2 與 CLAUDE.md 都改了，就這一段沒改，因為**沒有任何東西在守它**。
    /// 坑 68／115 的同一個形狀：手寫的數字沒人守。
    /// </summary>
    [Fact]
    public void The_winui_probe_count_is_not_typed_by_hand()
    {
        // ⚠ 跟那支腳本自己的定義一致：`read-names.ps1` 印「ok: N probe(s)」的 N 是
        //   **非註解的那幾列**，不是檔案行數（檔裡有上百行 `#` 的量測紀錄）。
        //   拿行數去對的話會要求「254 probes」，而那個數字跟腳本印的對不起來。
        var rows = File.ReadAllLines(Path.Combine(
            ActionContractTests.RepoRoot(), "prototype", "WinUiOracle", "facts", "winui-names.txt"))
            .Count(l => !l.StartsWith("#", StringComparison.Ordinal));
        using var f = new Folder();
        Assert.Contains($"{rows} probes", f.Run("rules").Out, StringComparison.Ordinal);
        Assert.Contains($"{rows} 支探針", f.Run("rules", "--lang", "zh-Hant").Out, StringComparison.Ordinal);
    }

    /// <summary>.NET MAUI 的探針數同一條規矩：真相源是凍結表的 `peer|[count]|N declared` 那一列。</summary>
    [Fact]
    public void The_maui_probe_count_is_not_typed_by_hand()
    {
        var line = File.ReadAllLines(Path.Combine(
            ActionContractTests.RepoRoot(), "prototype", "MauiOracle", "facts", "maui-names.txt"))
            .Single(l => l.StartsWith("peer|[count]|", StringComparison.Ordinal));
        var declared = int.Parse(line.Split('|')[2].Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(declared > 80, $"只數到 {declared} 支探針，數法壞了");
        using var f = new Folder();
        Assert.Contains($"{declared} probes", f.Run("rules").Out, StringComparison.Ordinal);
        Assert.Contains($"{declared} 支探針", f.Run("rules", "--lang", "zh-Hant").Out, StringComparison.Ordinal);
    }

    /// <summary>Avalonia 的探針數同一條規矩：真相源是凍結表的 `name|` 列數（一支探針一列）。</summary>
    [Fact]
    public void The_avalonia_probe_count_is_not_typed_by_hand()
    {
        var rows = File.ReadAllLines(Path.Combine(
            ActionContractTests.RepoRoot(), "prototype", "AvaloniaOracle", "facts", "avalonia-names.txt"))
            .Count(l => l.StartsWith("name|", StringComparison.Ordinal));
        Assert.True(rows > 100, $"只數到 {rows} 支探針，數法壞了");
        using var f = new Folder();
        Assert.Contains($"{rows} probes", f.Run("rules").Out, StringComparison.Ordinal);
        Assert.Contains($"{rows} 支探針", f.Run("rules", "--lang", "zh-Hant").Out, StringComparison.Ordinal);
    }

    /// <summary>
    /// ⚠ **README 那句「哪幾組還不跑」也是一份手寫清單，而它真的漂過**：0.3.0 之後英文版第 24 行還寫著
    /// 「WPF only，WinUI 回報沒檢查」，中文版寫「八輪、172 支探針」（當時是 174）。
    /// 這一條拿 <see cref="WinUiRules.Ran"/> 算出來的兩份清單去對那一段：不跑的每一組都要點到名、
    /// 會跑的一組都不准出現在那一段；而探針數一律不准手寫在 README（`rules` 會印，那個是算的）。
    /// 下一組接上 WinUI 的時候這一條會紅 —— 那正是它的用途。
    /// </summary>
    [Theory]
    [InlineData("README.md", "still WPF-only measurements", false)]
    [InlineData("README.zh-Hant.md", "還是只對 WPF 查過", true)]
    public void The_readme_names_exactly_the_groups_that_do_not_run_on_winui(string file, string marker, bool zh)
    {
        var text = File.ReadAllText(Path.Combine(ActionContractTests.RepoRoot(), file)).ReplaceLineEndings("\n");
        // ⚠ 第十二輪之後一組不跑的都沒有：那一段要換成「每一組都跑」，而且不准還留著「不跑」那句
        if (!Kinds.StaticChecks.Any(c => !WinUiRules.Ran.Contains(c.Id)))
        {
            Assert.DoesNotContain(marker, text, StringComparison.Ordinal);
            Assert.Contains(zh ? "每一組規則在 WinUI 的檔上都會跑" : "Every rule group now runs on WinUI files", text, StringComparison.Ordinal);
            Assert.DoesNotMatch(@"\d+\s*(probes|支探針)", text);
            return;
        }
        var paragraph = Assert.Single(text.Split("\n\n"), p => p.Contains(marker, StringComparison.Ordinal));
        string Label(CheckInfo c) => zh ? c.Zh : c.En;
        foreach (var c in Kinds.StaticChecks.Where(c => !WinUiRules.Ran.Contains(c.Id)))
            Assert.True(paragraph.Contains(Label(c), StringComparison.OrdinalIgnoreCase), $"{file}：「{Label(c)}」在 WinUI 上不跑，那一段卻沒點到它");
        foreach (var c in Kinds.StaticChecks.Where(c => WinUiRules.Ran.Contains(c.Id)))
            Assert.False(paragraph.Contains(Label(c), StringComparison.OrdinalIgnoreCase), $"{file}：「{Label(c)}」在 WinUI 上會跑，卻被列在不跑的那一段");
        Assert.DoesNotMatch(@"\d+\s*(probes|支探針)", text);
    }

    /// <summary>
    /// ⚠⚠ **會跑的那幾組，絕對不可以出現在「一條都不跑」那一句裡。**
    ///
    /// 0.3.0 真的這樣發出去過：target-size 在 WinUI 上開始跑了，而那一段還把
    /// **點擊範圍**當成「還是只對 WPF 查過、一條都不跑」的例子列著。使用者讀 `rules`
    /// 會得出「我的 WinUI 專案不可能有 target-size 的 finding」—— 而它會有。
    ///
    /// 這一條不比字面，它比**兩份清單的交集是不是空的**，所以下一組接上去的時候也擋得住。
    /// </summary>
    [Theory]
    [InlineData("en")]
    [InlineData("zh-Hant")]
    public void No_group_that_runs_on_winui_is_listed_as_not_running(string lang)
    {
        using var f = new Folder();
        var text = lang == "zh-Hant" ? f.Run("rules", "--lang", "zh-Hant").Out : f.Run("rules").Out;
        var ran = Kinds.StaticChecks.Where(c => WinUiRules.Ran.Contains(c.Id)).ToArray();
        var skipped = Kinds.StaticChecks.Where(c => !WinUiRules.Ran.Contains(c.Id)).ToArray();
        Assert.NotEmpty(ran);

        string Name(CheckInfo c) => lang == "zh-Hant" ? c.Zh : c.En;
        // 「一條都不跑」那一句：兩種語言各自的句子
        var marker = lang == "zh-Hant" ? "還是只對 WPF 查過" : "are still WPF-only";
        // ⚠ 第十二輪之後 skipped 是空的：那一句**不准**還印著（「其餘 0 組還是只對 WPF 查過」是假話）
        var notRunning = text.Split('\n').SingleOrDefault(l => l.Contains(marker, StringComparison.Ordinal)) ?? "";
        Assert.Equal(skipped.Length > 0, notRunning.Length > 0);

        // 會跑的一個都不准在那一句裡
        foreach (var c in ran)
            Assert.DoesNotContain(Name(c), notRunning, StringComparison.Ordinal);
        // 不跑的每一個都要在（不然就是把它悄悄從名單上拿掉了）
        foreach (var c in skipped)
            Assert.Contains(Name(c), notRunning, StringComparison.Ordinal);
        // 而會跑的那幾組要在自己那一句被點名
        var runningLine = text.Split('\n').Single(l =>
            l.Contains(lang == "zh-Hant" ? "量過、會跑的那" : "measured on WinUI, which do run", StringComparison.Ordinal));
        foreach (var c in ran)
            Assert.Contains(Name(c), runningLine, StringComparison.Ordinal);
    }

    /// <summary>
    /// 說明的每一種寫法印**同一份**、回 0、stderr 是空的。
    /// ⚠ 以前只有 `audit --help` 有一條測試；`-h` 這個別名、`help`、其他三個指令後面的 `-h`
    /// 一條都沒有 —— 拿掉任何一個都不會有測試紅。
    /// </summary>
    [Theory]
    [InlineData("-h")]
    [InlineData("help")]
    [InlineData("audit", "-h")]
    [InlineData("walk", "-h")]
    [InlineData("fix", "-h")]
    [InlineData("recording", "-h")]
    [InlineData("recording", "--help")]
    [InlineData("recording", "s.json", "f.json", "e.json", "--help")]
    // 四支共用的旗標寫法也要認說明（以前是 exit 2「unknown argument: --help」，跟 recording --help 不一致）
    [InlineData("--screen", "s.json", "--expect-fingerprint", "f.json", "--expectations", "e.json", "--help")]
    [InlineData("--screen", "s.json", "-h")]
    [InlineData("audit", "--exclude", "x", "--help")]
    public void Every_spelling_of_help_prints_the_same_usage_and_exits_0(params string[] args)
    {
        using var p = new Folder();
        var help = p.Run("--help");
        var run = p.Run(args);
        Assert.Equal(0, run.Exit);
        Assert.Equal(help.Out, run.Out);
        Assert.Contains("usage:", run.Out, StringComparison.Ordinal);
        Assert.Equal("", run.Err);
    }

    /// <summary>
    /// `-h`／`--help` 是**某個旗標的值**、或在 `--` 後面（那裡一律是路徑）的時候，不是在要說明。
    /// ⚠ 以前任何位置出現都印說明、exit 0、什麼都沒稽核：`audit . --exclude -h` 對一個有 fail 的專案回 0 —— 假綠燈。
    /// 每一列都在一個會 exit 1 的專案上跑，所以「印了說明、回 0」一定是錯的那一種。
    /// </summary>
    [Theory]
    [InlineData(1, "audit", "ROOT", "--exclude", "-h")]
    [InlineData(1, "audit", "ROOT", "--title", "-h")]
    [InlineData(2, "audit", "ROOT", "--title", "--help")]       // 要值的旗標後面接旗標：needs a value，不是說明
    [InlineData(2, "audit", "--", "--help")]                     // -- 之後是路徑：叫 --help 的資料夾不存在
    [InlineData(2, "audit", "--", "-h")]
    [InlineData(2, "fix", "--", "--help")]
    [InlineData(2, "walk", "--", "-h")]
    [InlineData(2, "recording", "S", "S", "S", "--config", "-h")] // config 檔叫 -h，找不到
    [InlineData(2, "--screen", "-h", "--expect-fingerprint", "S", "--expectations", "S")]
    public void Help_in_a_value_or_after_the_separator_does_not_skip_the_run(int exit, params string[] args)
    {
        using var p = Kit.Bad();
        var run = p.Run([.. args.Select(a => a switch { "ROOT" => p.Root, "S" => p.At("Main.xaml"), _ => a })]);
        Assert.Equal(exit, run.Exit);
        Assert.DoesNotContain("usage:", run.Out, StringComparison.Ordinal);
    }

    /// <summary>
    /// 沒有參數也印用法，但那是**用法錯誤**：exit 2，不是 0。
    /// CI 裡少展開一個變數（`xamla11y $ARGS` 而 `$ARGS` 是空的）不能變成綠燈。
    /// </summary>
    [Fact]
    public void No_arguments_print_the_usage_but_exit_2()
    {
        using var p = new Folder();
        var run = p.Run();
        Assert.Equal(2, run.Exit);
        Assert.Equal(p.Run("--help").Out, run.Out);
    }

    /// <summary>
    /// `--version` 印一行、回 0，而且是 `Program.Version()` 那個字串：
    /// 建置中繼資料（`+` 後面的 commit）要拿掉 —— JSON 的 `toolVersion` 與 SARIF 的 `version` 也是讀它。
    /// </summary>
    [Fact]
    public void The_version_is_one_line_without_build_metadata()
    {
        using var p = new Folder();
        var run = p.Run("--version");
        Assert.Equal(0, run.Exit);
        Assert.Equal(XamlA11y.Cli.Program.Version() + Environment.NewLine, run.Out);
        Assert.DoesNotContain("+", run.Out, StringComparison.Ordinal);
        Assert.Matches(@"^\d+\.\d+\.\d+", run.Out);
        Assert.Equal("", run.Err);
    }

    /// <summary>不認得的指令、而且不是資料夾：指去 --help，stdout 是空的（不要把用法塞進管線）。</summary>
    [Fact]
    public void An_unknown_command_that_is_not_a_folder_points_at_the_help()
    {
        using var p = new Folder();
        var run = p.Run("audti-" + Guid.NewGuid().ToString("N"));
        Assert.Equal(2, run.Exit);
        Assert.Equal("", run.Out);
        Assert.Contains("unknown command: audti-", run.Err, StringComparison.Ordinal);
        Assert.Contains("run 'xamla11y --help' for usage", run.Err, StringComparison.Ordinal);
    }

    /// <summary>
    /// ⚠ `Usage_errors_exit_2` 只比退出碼：每一列都可能是因為**別的原因**回 2（例如路徑打錯、
    /// 檔案不在），而它照樣是綠的 —— 那條測試的某一道檢查被拿掉，它也不會紅。
    /// 這裡每一列連原因一起釘：exit 2 要是因為那一個字，而且什麼檔都沒寫。
    /// `@x` 換成暫存資料夾裡的 x；`@B` 是一份存在的 baseline。
    /// </summary>
    [Theory]
    [InlineData("--json needs a value", "--json")]
    [InlineData("--json needs a value", "--json", "")]
    [InlineData("--json needs a value", "--json", "--md", "@m.md")]
    [InlineData("--json was given twice", "--json", "@a.json", "--json", "@b.json")]
    [InlineData("--msbuild was given twice", "--msbuild", "--msbuild")]
    [InlineData("unexpected extra argument: extra", "extra")]
    [InlineData("unknown argument: --nope", "--nope")]
    [InlineData("unknown argument: -x", "-x")]
    [InlineData("--fail-on takes 'fail' or 'warn'", "--fail-on", "Warn")]
    [InlineData("--fail-on takes 'fail' or 'warn'", "--fail-on", "info")]
    [InlineData("--min-coverage takes a number between 0 and 100", "--min-coverage", "-1")]
    [InlineData("--min-coverage takes a number between 0 and 100", "--min-coverage", "100.01")]
    [InlineData("--min-coverage takes a number between 0 and 100", "--min-coverage", "Infinity")]
    [InlineData("--min-coverage takes a number between 0 and 100", "--min-coverage", "1,5")]
    [InlineData("--min-coverage takes a number between 0 and 100", "--min-coverage", "50%")]
    [InlineData("--write and --guess belong to 'xamla11y fix'", "--write")]
    [InlineData("--write and --guess belong to 'xamla11y fix'", "--guess")]
    [InlineData("--baseline and --write-baseline cannot be combined", "--baseline", "@B", "--write-baseline", "@w.json")]
    [InlineData("--write-baseline only writes the baseline; run again for the reports", "--write-baseline", "@w.json", "--msbuild")]
    [InlineData("--write-baseline only writes the baseline; run again for the reports", "--write-baseline", "@w.json", "--sarif", "@s.sarif")]
    [InlineData("--only looks at a part of the project; write or prune the baseline for all of it", "--only", "@M.xaml", "--write-baseline", "@w.json")]
    [InlineData("--only looks at a part of the project; write or prune the baseline for all of it", "--only", "@M.xaml", "--baseline", "@B", "--prune-baseline")]
    [InlineData("baseline not found: ", "--baseline", "@missing.json")]
    [InlineData(": no XAML file of ", "--only", "@Elsewhere")]
    public void Each_usage_error_names_its_own_reason(string message, params string[] flags)
    {
        using var p = new Folder().Add("M.xaml", Kit.Window("<Button Content=\"Save\"/>")).Add("Elsewhere/readme.txt", "")
            .Add("B", "{\"keyVersion\":1,\"generatedOn\":\"2026-01-01\",\"known\":[]}");
        var before = Directory.GetFiles(p.Root, "*", SearchOption.AllDirectories).Length;
        var run = p.Run(["audit", p.Root, .. flags.Select(f => f.StartsWith('@') ? p.At(f[1..]) : f)]);
        Assert.Equal(2, run.Exit);
        Assert.Contains(message, run.Err, StringComparison.Ordinal);
        Assert.Equal("", run.Out);
        Assert.Equal(before, Directory.GetFiles(p.Root, "*", SearchOption.AllDirectories).Length);
    }

    /// <summary>
    /// 範圍的兩端與不變文化的寫法都收：0 與 100 是合法的（不是「大於 0」），`1e2`、`.5` 也是數字。
    /// 釘這一條是因為上面那一組只看得到「拒收」那一邊 —— 把 `&lt;=` 改成 `&lt;` 只會讓這一條紅。
    /// </summary>
    [Theory]
    [InlineData("0")]
    [InlineData("100")]
    [InlineData("1e2")]
    [InlineData(".5")]
    [InlineData("99.999")]
    public void The_coverage_flag_takes_both_ends_of_its_range(string value)
    {
        using var p = Kit.Good();
        var run = p.Run("audit", p.Root, "--min-coverage", value);
        Assert.Equal(0, run.Exit);
        Assert.Equal("", run.Err);
    }

    /// <summary>
    /// `--exclude` 與 `--only` 是唯二可以給兩次的旗標；同一個檔 `--only` 兩次不會被數成兩個。
    /// </summary>
    [Fact]
    public void Exclude_and_only_can_repeat_and_a_repeated_only_counts_once()
    {
        using var p = new Folder().Add("A.xaml", Kit.Window($"<Button>{Kit.Icon}</Button>")).Add("B.xaml", Kit.Window("<Button Content=\"Save\"/>"));
        var twice = p.Run("audit", p.Root, "--only", p.At("A.xaml"), "--only", p.At("A.xaml"), "--json", p.At("r.json"));
        Assert.Equal(1, twice.Exit);
        using (var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(p.At("r.json"))))
            Assert.Equal(1, json.RootElement.GetProperty("findings").GetArrayLength());
        Assert.Equal(3, p.Run("audit", p.Root, "--exclude", "A.xaml", "--exclude", "B.xaml").Exit);
        Assert.Equal(0, p.Run("audit", p.Root, "--exclude", "A.xaml", "--exclude", "A.xaml").Exit);
    }

    /// <summary>
    /// 「第一次跑？」那句的門檻：擋下的 ≥ 10 筆才講，9 筆不講；已經給了 --baseline 就不講（他已經在用了）。
    /// 而且整句釘住、兩種語言都釘 —— 以前只查 stderr 裡有沒有「--write-baseline」這個字。
    /// </summary>
    [Theory]
    [InlineData(9, false, false)]
    [InlineData(10, true, false)]
    [InlineData(12, false, true)]
    public void The_first_run_hint_starts_at_ten_blocking_findings(int count, bool hinted, bool withBaseline)
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window(string.Concat(Enumerable.Repeat("<TextBox/>", count))))
            .Add("b.json", "{\"keyVersion\":1,\"generatedOn\":\"2026-01-01\",\"known\":[]}");
        string[] baseline = withBaseline ? ["--baseline", p.At("b.json")] : [];
        var en = p.Run(["audit", p.Root, .. baseline]);
        var zh = p.Run(["audit", p.Root, "--lang", "zh-Hant", .. baseline]);
        Assert.Equal(1, en.Exit);
        Assert.Equal(1, zh.Exit);
        Assert.Contains($"{count} finding(s) at or above 'fail'", en.Err, StringComparison.Ordinal);
        Assert.Equal(hinted, en.Err.Contains("first run on this project? record these as known with --write-baseline <file>, then run with --baseline <file> to fail only on new ones", StringComparison.Ordinal));
        Assert.Equal(hinted, zh.Err.Contains("第一次在這個專案跑？用 --write-baseline <檔> 記成已知", StringComparison.Ordinal));
    }

    /// <summary>
    /// 每一份報告都寫在**同一次**判定上：主控台、JSON、Markdown、HTML 講的退出碼（PASS／FAIL）一致，
    /// 而且主控台、JSON、Markdown、HTML、SARIF、MSBuild 數出來的 fail／warn（Markdown、HTML、JSON 連 info）筆數一致。
    /// 夾具是 2 fail、1 warn、1 info —— 只有 1 筆 fail 的話，某份報告只給第一筆也對得上。
    /// MSBuild 只在 exit 3 才印退出碼（XA0003），那一支由 `ReportTests` 釘。
    /// ⚠ 這四件套最在意的是「說同一件事」—— 一份報告說 1 筆、另一份說 0 筆，看的人會挑他想信的那份。
    /// </summary>
    [Fact]
    public void Every_report_of_one_run_tells_the_same_story()
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window($"<Button>{Kit.Icon}</Button><Button>{Kit.Icon}</Button><Button Content=\"x\" IsTabStop=\"False\"/><Button Content=\"×\"/>"));
        var run = p.Run("audit", p.Root, "--json", p.At("r.json"), "--md", p.At("r.md"), "--html", p.At("r.html"), "--sarif", p.At("r.sarif"), "--msbuild");
        Assert.Equal(1, run.Exit);
        foreach (var file in new[] { "r.json", "r.md", "r.html", "r.sarif" })
            Assert.Contains("wrote " + p.At(file), run.Out, StringComparison.Ordinal);

        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(p.At("r.json")));
        Assert.Equal(1, json.RootElement.GetProperty("exitCode").GetInt32());
        int InJson(string severity) => json.RootElement.GetProperty("findings").EnumerateArray().Count(f => f.GetProperty("severity").GetString() == severity);
        var (fails, warns, infos) = (InJson("fail"), InJson("warn"), InJson("info"));
        Assert.Equal((2, 1, 1), (fails, warns, infos));
        var severities = json.RootElement.GetProperty("summary").GetProperty("severities");
        Assert.Equal((fails, warns, infos), (severities.GetProperty("fail").GetInt32(), severities.GetProperty("warn").GetInt32(), severities.GetProperty("info").GetInt32()));

        using var sarif = System.Text.Json.JsonDocument.Parse(File.ReadAllText(p.At("r.sarif")));
        int InSarif(string level) => sarif.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray().Count(r => r.GetProperty("level").GetString() == level);
        Assert.Equal((fails, warns), (InSarif("error"), InSarif("warning")));

        var lines = run.Out.Split('\n');
        Assert.Equal(fails, lines.Count(l => l.Contains(": error XA0001: ", StringComparison.Ordinal)));
        Assert.Equal(warns, lines.Count(l => l.Contains(": warning XA0002: ", StringComparison.Ordinal)));
        Assert.Contains($"{fails} finding(s) at or above 'fail'", run.Err, StringComparison.Ordinal);

        var md = File.ReadAllText(p.At("r.md"));
        Assert.Contains($"❌ **FAIL** · **{fails} fail**, {warns} warn, {infos} info · ", md, StringComparison.Ordinal);
        Assert.Contains($"### Fail ({fails})", md, StringComparison.Ordinal);
        Assert.Contains($"### Warn ({warns})", md, StringComparison.Ordinal);

        var html = File.ReadAllText(p.At("r.html"));
        Assert.Contains("<p class=\"verdict v1\">FAIL</p>", html, StringComparison.Ordinal);
        Assert.Contains($"{fails} fail, {warns} warn, {infos} info", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// 輸出檔的資料夾不存在：exit 2、說寫不進去，而且**不替使用者建資料夾**
    /// （Git Bash 的 /tmp/x 會在磁碟根目錄建出一整棵樹，XamlFit 坑 46）。
    /// </summary>
    [Fact]
    public void An_output_in_a_missing_folder_is_an_error_and_no_folder_is_made()
    {
        using var p = Kit.Good();
        var target = p.At(Path.Combine("no", "such", "r.json"));
        var run = p.Run("audit", p.Root, "--json", target);
        Assert.Equal(2, run.Exit);
        Assert.Contains("cannot write " + target, run.Err, StringComparison.Ordinal);
        Assert.False(Directory.Exists(p.At("no")));
    }
}

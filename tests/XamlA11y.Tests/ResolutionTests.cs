using System.Text.Json;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;

namespace XamlA11y.Tests;

/// <summary>可解析率與「結果不可信」（exit 3）：沒看到不能當成沒問題。</summary>
public sealed class ResolutionTests
{
    private const string Unknown = "<local:FancyButton/><local:FancyTextBox/><local:FooButton/><Button Content=\"a\"/>";

    [Fact]
    public void The_resolution_gate_is_about_the_rules_that_fail()
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window("<Button Content=\"{StaticResource A}\"/><Button Content=\"{StaticResource B}\"/><Button Content=\"{StaticResource C}\"/><Button Content=\"ok\"/>"));
        Assert.Equal(25, p.Audit().Resolution);
        Assert.Equal(3, p.Run("audit", p.Root).Exit);
    }

    private const string AvaloniaFile =
        "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"><Button Content=\"ok\"/></UserControl>";

    /// <summary>
    /// 幾乎整個專案都是別的框架：剩下那幾個檔判得出來，不代表這個答案講得了這個專案。
    ///
    /// ⚠ 以前這裡要求「**全部**都不是 WPF」才擋，所以差一個檔就不開火。
    ///   實際踩到的是語料裡的 avalonia：591 個檔裡 588 個是 Avalonia，
    ///   剩下 3 個是真的 WPF 測試檔 —— 舊訊息「none of the N XAML file(s) is WPF」
    ///   在那個專案上本身就說錯了。
    ///
    /// ⚠ --min-coverage 對這件事是瞎的：不是 WPF 的檔連掃都沒掃，
    ///   所以它們對 Resolution 的分子跟分母都是零。調它救不了，所以這裡不調。
    /// </summary>
    [Fact]
    public void A_project_that_is_almost_all_another_framework_is_not_trustworthy()
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window("<Button Content=\"ok\"/>"));
        for (var i = 0; i < 19; i++) p.Add($"Av{i}.axaml", AvaloniaFile);
        var r = p.Run("audit", p.Root);
        Assert.Equal(3, r.Exit);
        // 講實際比例，不是「一個都不是」—— 這裡真的有一個是
        Assert.Contains("5.0% of the 20 XAML file(s) is WPF", r.Out + r.Err, StringComparison.Ordinal);
    }

    /// <summary>
    /// ⚠ 線的另一側。只測「會紅」等於沒證明它不會亂紅 ——
    /// 真的混用、WPF 那半邊答得出來的專案不能被擋掉，因為永遠開火的閘門會被關掉。
    /// </summary>
    [Fact]
    public void Half_a_project_being_another_framework_still_answers()
    {
        using var p = new Folder();
        for (var i = 0; i < 5; i++)
        {
            p.Add($"W{i}.xaml", Kit.Window("<Button Content=\"ok\"/>"));
            p.Add($"Av{i}.axaml", AvaloniaFile);
        }
        Assert.Equal(0, p.Run("audit", p.Root).Exit);
    }

    [Fact]
    public void Mostly_unparseable_projects_are_not_trustworthy()
    {
        using var p = new Folder().Add("Good.xaml", Kit.Window("<Button Content=\"ok\"/>"));
        for (var i = 0; i < 5; i++) p.Add($"Bad{i}.xaml", "<Window");
        Assert.Equal(3, p.Run("audit", p.Root).Exit);
    }

    [Theory]
    [InlineData("<Button Content=\"{Binding A}\"/><Button Content=\"{Binding B}\"/>", "60", 0)]      // 名稱都是資料：專案改不了，也不是工具漏看
    [InlineData("<local:WhatButton/>", "60", 3)]                                                     // 全部卡住
    [InlineData("<local:WhatButton/>", "0", 0)]
    public void Nothing_judged_is_only_untrustworthy_when_something_was_blocked(string body, string coverage, int exit)
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window(body));
        Assert.Equal(exit, p.Run("audit", p.Root, "--min-coverage", coverage).Exit);
    }

    [Fact]
    public void Turning_the_only_rule_off_is_not_an_error()
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window("<Button/>")).Add("xamla11y.config.json", "{\"rules\":{\"missing-name\":\"off\"}}");
        Assert.Equal(0, p.Run("audit", p.Root).Exit);
    }

    [Fact]
    public void Blocked_reasons_are_counted()
    {
        var r = Kit.Audit("<local:AButton/><local:BButton/><local:CButton/>");
        Assert.Equal(3, Assert.Single(r.Checks.First(s => s.Check == "control-names").BlockedReasons).Value);
    }

    /// <summary>不看的規則看不到東西，不是「結果不可信」。</summary>
    [Fact]
    public void A_rule_that_is_off_does_not_lower_the_resolution()
    {
        const string body = "<Button Content=\"a\"/><Button Content=\"b\" FocusVisualStyle=\"{StaticResource nowhere}\"/>";
        Assert.True(Kit.Audit(body).Resolution < 100);
        var a = Kit.Audit(body, options: new AuditOptions { Scope = new Scope(Standard.Wcag22, "A") });
        Assert.Equal(100, a.Resolution);
        Assert.True(a.Checks.Single(x => x.Check == "focus").Off);
        Assert.False(a.Checks.Single(x => x.Check == "control-names").Off);
        Assert.Equal(100, Kit.Audit(body, options: new AuditOptions { Severities = new Dictionary<string, Severity> { ["focus-not-visible"] = Severity.Off } }).Resolution);
    }

    [Fact]
    public void Everything_off_is_not_a_pass()
    {
        var off = string.Join(", ", Kinds.All.Select(k => $"\"{k.Slug}\": \"off\""));
        using var f = new Folder().Add("M.xaml", Kit.Window(Unknown)).Add("xamla11y.config.json", $"{{ \"rules\": {{ {off} }} }}");
        var r = f.Run("audit", f.Root, "--html", f.At("r.html"));
        Assert.Equal(3, r.Exit);
        Assert.Contains("every rule is turned off", r.Err, StringComparison.Ordinal);
        Assert.DoesNotContain("PASS", File.ReadAllText(f.At("r.html")), StringComparison.Ordinal);
        Assert.Equal(3, f.Run("audit", f.Root, "--write-baseline", f.At("b.json")).Exit);
        Assert.False(File.Exists(f.At("b.json")));
        Assert.Equal(3, f.Run("audit", f.Root, "--min-coverage", "0").Exit);
    }

    /// <summary>亂碼名稱、只有符號的輸入框也算 輸入框的名稱：只關 input-no-name 不是關掉 輸入框的名稱。</summary>
    [Fact]
    public void One_kind_off_does_not_hide_what_is_blocked()
    {
        const string body = "<local:FancyTextBox/><local:BTextBox/><Button Content=\"a\"/><TextBox AutomationProperties.Name=\"&#xE74D;\"/>";
        AuditResult Run(params string[] off) => Kit.Audit(body, options: new AuditOptions { Severities = off.ToDictionary(x => x, _ => Severity.Off) });
        var r2 = Run("input-no-name").Checks.Single(x => x.Check == "input-names");
        Assert.False(r2.Off);
        Assert.Equal(1, r2.Findings);
        Assert.Equal(Run().Resolution, Run("input-no-name").Resolution);
        Assert.True(Run("input-no-name", "meaningless-name", "symbol-name").Checks.Single(x => x.Check == "input-names").Off);
    }

    [Fact]
    public void The_totals_leave_out_the_rules_that_are_off()
    {
        var all = Kit.Audit(Unknown);
        var r = Kit.Audit(Unknown, options: new AuditOptions { Severities = new Dictionary<string, Severity> { ["input-no-name"] = Severity.Off, ["meaningless-name"] = Severity.Off, ["symbol-name"] = Severity.Off } });
        Assert.Equal(all.Blocked - 1, r.Blocked);
        Assert.Equal(all.Candidates - 1, r.Candidates);
        using var json = JsonDocument.Parse(JsonReport.Create(r, r.Findings, 0, "1.0", 3));
        Assert.Equal(["input-names"], json.RootElement.GetProperty("summary").GetProperty("checks").EnumerateArray().Where(x => x.GetProperty("off").GetBoolean()).Select(x => x.GetProperty("check").GetString()));
    }

    /// <summary>百分比旁邊的數字要算得出那個百分比。</summary>
    [Fact]
    public void The_numbers_next_to_the_percentage_give_it()
    {
        using var f = new Folder().Add("M.xaml", Kit.Window("<Button Content=\"a\"/><Button Content=\"b\" IsTabStop=\"True\"/><TextBox/><local:FancyButton/><ProgressBar/><ContentControl/>"));
        var r = f.Audit();
        Assert.Equal((3, 1, 75.0), (r.GateJudged, r.GateBlocked, r.Resolution));
        var text = f.Run("audit", f.Root).Out;
        Assert.Contains("resolution 75.0%: 3 of 4 names, inputs, focus and mouse places could be judged", text, StringComparison.Ordinal);
        Assert.Contains("all checks: 6 judged, 1 unknown, 0 left out", text, StringComparison.Ordinal);
        Assert.Contains("可解析率 75.0%：名稱、輸入框、焦點、滑鼠共 4 處，判得出 3 處", f.Run("audit", f.Root, "--lang", "zh-Hant").Out, StringComparison.Ordinal);
    }

    /// <summary>C# 建的畫面看不到，100% 不能看起來像全部看過了。</summary>
    [Theory]
    [InlineData("using System.Windows.Controls; class A { void F() { var b = new Button(); var t = new TextBox { Text = \"x\" }; new System.Windows.Controls.CheckBox(); } }", 3, 0)]
    [InlineData("using System.Windows; class A { void F() { var b = new Border(); b.MouseLeftButtonUp += X; b.MouseMove += Y; } }", 0, 1)]
    [InlineData("using System.Windows.Forms; class A { void F() { var b = new Button(); } }", 0, 0)]
    [InlineData("class A { void F() { var b = new Button(); } }", 0, 0)]
    [InlineData("using System.Windows.Controls; class A { void F() { /* new Button() */ var s = \"new Button()\"; new ButtonInfo(); } }", 0, 0)]
    public void What_is_built_in_code_is_counted(string code, int controls, int handlers)
    {
        using var f = new Folder().Add("M.xaml", Kit.Window("<Button Content=\"a\"/>")).Add("A.cs", code);
        Assert.Equal(new CodeBuilt(controls, handlers), f.Audit().CodeBuilt);
    }

    [Fact]
    public void What_is_built_in_code_is_in_every_report()
    {
        using var f = new Folder().Add("M.xaml", Kit.Window("<Border x:Name=\"named\"/><Button Content=\"a\"/>")).Add("M.xaml.cs", "using System.Windows.Controls; partial class Main { void F() { named.MouseUp += A; x.MouseUp += B; new Button(); } }");
        Assert.Equal(new CodeBuilt(1, 1), f.Audit().CodeBuilt);
        var r = f.Run("audit", f.Root, "--json", f.At("r.json"), "--md", f.At("r.md"), "--html", f.At("r.html"));
        foreach (var text in (string[])[r.Out, File.ReadAllText(f.At("r.md")), File.ReadAllText(f.At("r.html"))]) Assert.Contains("built in C#, not checked: 1 control(s), 1 mouse handler(s)", text, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(File.ReadAllText(f.At("r.json")));
        Assert.Equal(1, json.RootElement.GetProperty("summary").GetProperty("builtInCode").GetProperty("controls").GetInt32());
    }

    [Fact]
    public void The_reason_is_in_the_language_of_the_report()
    {
        using var f = new Folder().Add("M.xaml", Kit.Window("<TextBox/><local:FancyButton/><local:FooButton/>"));
        var r = f.Run("audit", f.Root, "--lang", "zh-Hant", "--html", f.At("r.html"), "--md", f.At("r.md"));
        Assert.Equal(3, r.Exit);
        foreach (var text in (string[])[r.Err, File.ReadAllText(f.At("r.html")), File.ReadAllText(f.At("r.md"))])
        {
            Assert.Contains("可解析率 33.3% 低於 --min-coverage 60%，結果不可信", text, StringComparison.Ordinal);
            Assert.DoesNotContain("not trustworthy", text, StringComparison.Ordinal);
        }
    }

    private const string WinUiFile =
        "<Page xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
        "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"><Button/></Page>";

    /// <summary>
    /// ⚠⚠ **這一條記的是一個刻意不做的決定。**
    ///
    /// 純 WinUI 的專案現在名稱那幾組真的會跑（而且會報），所以「要不要讓這些檔算進
    /// 『分析得到的』那一邊、讓這道門不開火」是個真問題。**答案是不要**，而且是量過才定的：
    /// 60 個語料專案裡只有兩個會改變答案（autodarkmode、stylophone），而在那兩個專案上
    /// 11 組規則裡**只有少數幾組有候選（量過的那幾組，規則接上一組就多一組）、其餘一條都沒跑**。讓它們進分母等於使用者修完
    /// 名稱那幾筆就拿到 exit 0「通過」，而七成的規則從頭到尾沒跑過 —— 假綠燈（坑 98／99）。
    ///
    /// 所以 exit 3 是**對的**，這條測試就是守住它不要哪天被「順手改善」掉。
    /// </summary>
    [Fact]
    public void A_pure_winui_project_still_cannot_be_trusted_even_though_names_ran()
    {
        using var p = new Folder();
        for (var i = 0; i < 6; i++) p.Add($"P{i}.xaml", WinUiFile);
        var r = p.Run("audit", p.Root);
        Assert.Equal(3, r.Exit);
        // 而且名稱那幾組真的有報 —— 不然這條測的就只是「WinUI 專案會紅」而已
        Assert.Contains("missing-name", r.Out + r.Err, StringComparison.Ordinal);
    }

    /// <summary>
    /// ⚠ 判定沒改，改的是**那句話**。以前這兩種情形共用「都不是 WPF……結果不可信」：
    ///   純 Avalonia  → 一個檔都沒分析，這支工具答不了這個專案
    ///   純 WinUI     → 名稱全查過了、而且報了，不可信的是其餘那幾組
    /// 下一步完全不同，講同一句話就是把「沒看到」跟「看到了一部分」混在一起（憲法第 2 條）。
    /// </summary>
    [Fact]
    public void The_reason_tells_a_winui_project_apart_from_one_this_tool_cannot_read()
    {
        using var winui = new Folder();
        for (var i = 0; i < 6; i++) winui.Add($"P{i}.xaml", WinUiFile);
        var w = winui.Run("audit", winui.Root).Out + winui.Run("audit", winui.Root).Err;
        Assert.Contains("all 6 XAML file(s) are WinUI/UWP", w, StringComparison.Ordinal);
        // ⚠ 這兩個數字是算出來的（WinUiRules.Ran），不是寫死的：第八輪把 target-size
        //   接上去之後就從 4／7 變成 5／6，第九輪鍵盤三組接上去之後是 8／3，第十輪焦點接上去之後是 9／2。釘死它是因為**假的數字跟真的數字長得一模一樣**，
        //   而這句話是使用者判斷「這份報告涵蓋了什麼」的唯一依據。
        //   第十二輪兩組都接上之後是 11／0，而「其餘 0 組沒跑」不是一句話 —— 換成講機制（WinUI 的檔不算進分母）。
        Assert.Contains("all 11 rule groups ran on them, but WinUI files do not count toward the share of the project this tool analyses", w, StringComparison.Ordinal);
        Assert.DoesNotContain("did not run at all", w, StringComparison.Ordinal);

        using var av = new Folder();
        for (var i = 0; i < 6; i++) av.Add($"Av{i}.axaml", AvaloniaFile);
        var a = av.Run("audit", av.Root).Out + av.Run("audit", av.Root).Err;
        Assert.Contains("none of the 6 XAML file(s) is WPF", a, StringComparison.Ordinal);
        // ⚠ 對照組：Avalonia 那邊**不准**出現 WinUI 那句，不然兩種又混成一句了
        Assert.DoesNotContain("WinUI/UWP", a, StringComparison.Ordinal);
    }

    /// <summary>
    /// 那句話裡的「4 組跑了、7 組沒跑」是從 <see cref="XamlA11y.Core.Rules.WinUiNameRule.Reports"/> 算的，
    /// 而真正決定跑哪幾組的是 <c>WinUiNameRule.CheckOf</c>。兩邊漂開的話，門上那個數字
    /// 會默默變成假的 —— 而**假的數字跟真的數字長得一模一樣**，所以這裡釘住。
    /// </summary>
    [Fact]
    public void The_groups_that_run_on_names_only_files_are_the_ones_the_rule_can_report()
    {
        using var p = new Folder();
        for (var i = 0; i < 6; i++)
            p.Add($"P{i}.xaml", WinUiFile.Replace("<Button/>",
                "<Button/><TextBox/><ListView/><ComboBox/><CheckBox/><HyperlinkButton/>"));
        var r = p.Run("audit", p.Root, "--json", p.At("r.json"));
        var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(p.At("r.json")));
        var ran = json.RootElement.GetProperty("summary").GetProperty("checks").EnumerateArray()
            .Where(c => c.GetProperty("candidates").GetInt32() > 0)
            .Select(c => c.GetProperty("check").GetString()!)
            .ToList();
        // 空的結果長得跟乾淨的結果一樣：先確認真的有東西跑過
        Assert.NotEmpty(ran);
        foreach (var c in ran)
            Assert.True(XamlA11y.Core.Rules.WinUiNameRule.Reports.Contains(c),
                $"{c} 在只查名稱的檔上跑出了候選，卻不在 XamlA11y.Core.Rules.WinUiNameRule.Reports 裡 —— 門上那個數字會變成假的");
        Assert.Equal(3, r.Exit);
    }

    /// <summary>
    /// ⚠ 不變式：**候選不可能來自沒跑過的檔**。
    /// 這條守的是哪天有人在 <c>Auditor.Run</c> 多加一群檔案的迴圈、卻忘了呼叫
    /// <c>ctx.RanOn</c> —— 那時候報告會變成 files 0、candidates 一堆，
    /// 而「沒跑」那句話就又變成假的了。數字算錯不會有錯誤訊息，所以要在這裡擋。
    /// </summary>
    [Fact]
    public void No_check_can_have_candidates_from_files_it_never_ran_on()
    {
        using var p = new Folder();
        p.Add("W.xaml", Kit.Window("<Button Content=\"ok\"/><TextBox/><ListBox/>"));
        p.Add("U.xaml", "<Page xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "
            + "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"><Button/><ComboBox/></Page>");
        p.Add("Av.axaml", AvaloniaFile);
        p.Run("audit", p.Root, "--json", p.At("r.json"));
        var checks = System.Text.Json.JsonDocument.Parse(File.ReadAllText(p.At("r.json")))
            .RootElement.GetProperty("summary").GetProperty("checks").EnumerateArray()
            .Select(c => (Check: c.GetProperty("check").GetString()!,
                          Files: c.GetProperty("files").GetInt32(),
                          Candidates: c.GetProperty("candidates").GetInt32()))
            .ToList();

        // 空的結果長得跟乾淨的結果一樣：先確認真的有組別跑出候選
        Assert.Contains(checks, c => c.Candidates > 0);
        foreach (var c in checks)
            Assert.False(c.Candidates > 0 && c.Files == 0,
                $"{c.Check} 報了 {c.Candidates} 個候選，卻說一個檔都沒跑 —— Auditor 多了一群檔案卻沒呼叫 RanOn");
    }
}

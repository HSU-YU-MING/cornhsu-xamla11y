using System.Text.Json.Nodes;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Recording;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;

namespace XamlA11y.Tests;

public sealed class RecordingTests
{
    [Theory]
    [InlineData("normal", null, 0)]
    [InlineData("missing-name", "recorded-missing-name", 0)]
    [InlineData("unreachable", "task-node-unreachable", 0)]
    [InlineData("capture-disabled", null, 2)]
    [InlineData("wrong-return", "dialog-focus-not-restored", 0)]
    public void A_recorded_dialog_keeps_findings_and_capture_failures_distinct(string sample, string? slug, int missing)
    {
        var r = Auditor.Run(Read(sample), Expected(), Expectations());
        Assert.Equal(missing, r.CaptureFailed);
        Assert.Equal(slug is null ? [] : new[] { slug }, r.Findings.Select(f => f.Kind.Slug));
        Assert.Equal(missing > 0, Trust.Why(r, Lang.En) is not null);
        Assert.All(r.Decisions.Where(d => d.Verdict != Verdict.Pass), d => Assert.True(Zh.TryMessage(d.Message, out _)));
        Assert.All(r.Findings, f => Assert.Equal(Severity.Warn, f.Severity));
        if (missing > 0)
        {
            Assert.Equal(0, r.ResolutionDenominator);
            Assert.All(r.Decisions, d => Assert.Equal(Verdict.CaptureFailed, d.Verdict));
        }
    }

    [Fact]
    public void Failed_activation_of_a_focused_button_does_not_fail_reachability()
    {
        var r = Auditor.Run(Read("activation-failed"), Expected(), Expectations());
        Assert.Empty(r.Findings);
        var d = Assert.Single(r.Decisions, d => d.Stage == "activation");
        Assert.Equal(new OperationEvidence("primary", "press-enter", "tab-to-apply", "primary"), d.Evidence);
        Assert.Contains(r.Decisions, d => d.Check == Checks.TaskReachability && d.Verdict == Verdict.Pass);
        Assert.True(Zh.TryMessage(d.Message, out _));
    }

    [Fact]
    public void An_unobserved_name_does_not_become_an_empty_name()
    {
        var r = Read("missing-name");
        var controls = r.Controls.Select(c => c.Id == "primary" ? c with { Accessibility = new("notObserved", null, null) } : c).ToArray();
        var result = Auditor.Run(r with { Controls = controls }, Expected(), Expectations());
        Assert.Empty(result.Findings);
        Assert.Contains(result.Decisions, d => d.Verdict == Verdict.CaptureFailed && d.Evidence.ExpectedNode == "primary");
    }

    [Fact]
    public void A_timed_out_operation_cannot_establish_unreachability()
    {
        var r = Read("unreachable");
        var operation = r.Operation!;
        var result = Auditor.Run(r with { Operation = operation with { Wait = operation.Wait with { Satisfied = false } } },
            Expected(), Expectations());
        Assert.Empty(result.Findings);
        Assert.Contains(result.Decisions, d => d.Verdict == Verdict.CaptureFailed && d.Evidence.ExpectedNode == "primary");
    }

    /// <summary>只查名字的情境（ZeroCel 接進打包時回報，2026-12-28）：選單開著時按 Tab 就會關，那種畫面錄不到鍵盤操作。
    /// 情境清單的 <c>requiredRules.XamlA11y</c> 寫了、而且一條鍵盤規則都沒點名 → 缺鍵盤紀錄不是採集失敗，但報告要說鍵盤沒判。
    /// 點名了任何一條鍵盤規則、或根本沒寫 → 照舊嚴格（沒寫一律是嚴格的那一邊）。</summary>
    [Theory]
    [InlineData(new[] { "recorded-missing-name" }, false)]
    [InlineData(new[] { "recorded-missing-name", "task-node-unreachable" }, true)]
    [InlineData(new[] { "recorded-missing-name", "dialog-focus-not-restored" }, true)]
    [InlineData(new string[0], true)]
    public void A_names_only_scenario_does_not_need_a_keyboard_sequence(string[] rules, bool keyboardRequired)
    {
        var r = Read("missing-name");
        var expectations = Expectations() with { RequiredRules = rules };
        foreach (var recording in new[] { r with { Operation = null }, r with { Operation = r.Operation! with { State = "incomplete" } } })
        {
            var result = Auditor.Run(recording, Expected(), expectations);
            Assert.Equal(new[] { "recorded-missing-name" }, result.Findings.Select(f => f.Kind.Slug));
            Assert.Equal(!keyboardRequired, result.KeyboardNotRequired);
            Assert.Equal(keyboardRequired, Trust.Why(result, Lang.En) is not null);
            Assert.Equal(keyboardRequired, result.Decisions.Any(d => d.Check == "operation"));

            var console = new StringWriter();
            RecordingReport.Print(console, result, new HashSet<string>(), Lang.En);
            Assert.Equal(!keyboardRequired, console.ToString().Contains("Keyboard not judged"));
            var zh = new StringWriter();
            RecordingReport.Print(zh, result, new HashSet<string>(), Lang.ZhHant);
            Assert.Equal(!keyboardRequired, zh.ToString().Contains("鍵盤沒判"));
            var json = JsonNode.Parse(RecordingReport.Create(result, new HashSet<string>(), "0.0.0", 0, null))!;
            Assert.Equal(!keyboardRequired, json["summary"]!["keyboardNotRequired"]!.GetValue<bool>());
        }
    }

    [Fact]
    public void A_names_only_scenario_still_judges_the_keyboard_when_the_sequence_is_complete()
    {
        var result = Auditor.Run(Read("unreachable"), Expected(), Expectations() with { RequiredRules = ["recorded-missing-name"] });
        Assert.False(result.KeyboardNotRequired);
        Assert.Contains(result.Findings, f => f.Kind.Slug == "task-node-unreachable");
    }

    [Fact]
    public void Missing_focus_after_closing_cannot_establish_a_wrong_return()
    {
        var r = Read("wrong-return");
        var operation = r.Operation!;
        var steps = operation.Steps.Select(s => s.Action == "close-dialog" ? s with { FocusAfter = new("readFailed") } : s).ToArray();
        var result = Auditor.Run(r with { Operation = operation with { Steps = steps } }, Expected(), Expectations());
        Assert.Empty(result.Findings);
        Assert.NotNull(Trust.Why(result, Lang.En));
    }

    [Fact]
    public void Empty_requirements_and_a_measurement_without_positive_control_are_untrustworthy()
    {
        var r = Read("normal");
        var controls = r.Controls.Select(c => c.Id == "primary" ? c with { Focus = new("readFailed") } : c).ToArray();
        var result = Auditor.Run(r with { Controls = controls }, Expected(), Expectations() with { RequiredControls = [] });
        Assert.Equal(2, result.CaptureFailed);
        Assert.NotNull(Trust.Why(result, Lang.En));
    }

    [Fact]
    public void A_fingerprint_mismatch_invalidates_even_an_otherwise_complete_capture()
    {
        var expected = Expected();
        var versions = expected.Tools with { XamlFit = new("different", false) };
        var dirty = expected.Tools with { XamlA11y = expected.Tools.XamlA11y with { Dirty = true } };
        var differentInput = expected.Inputs[0] with { Sha256 = new string('0', 16) };
        var r = Read("missing-name");
        foreach (var mismatch in new[] { expected with { Inputs = [differentInput] }, expected with { Tools = versions }, expected with { Tools = dirty },
            expected with { AppCommit = new string('0', 40) }, expected with { ExporterVersion = "2" } })
        {
            var result = Auditor.Run(r, mismatch, Expectations());
            Assert.Empty(result.Findings);
            Assert.Equal(0, result.Judged);
            Assert.NotNull(Trust.Why(result, Lang.En));
        }
    }

    /// <summary>
    /// 七個共用樣本 × 這支工具的三條規則，答案一律來自 <c>expectations.json</c> 自己那三欄。
    ///
    /// 為什麼不自己寫一份預期：那樣就變成「這支工具同意自己」。那張表是四支工具共同的答案，
    /// 上游改了表（或改了樣本）這裡就會紅 —— 那正是要的，落差不可以靜靜地存在。
    ///
    /// ⚠ 表裡的欄位名是**規則**（會報出來的那個名字），這支工具內部分的是**檢查**，兩套名字不一樣，
    ///   所以下面要有一張對照。不寫對照而去改其中一邊的名字，就會讓共用樣本對不上別支工具。
    /// </summary>
    /// ⚠ 樣本清單從表來，不是寫死在這裡：以前是七行 InlineData，上游表多一個樣本這裡照樣全綠 —— 那一份從來沒對過。
    [Theory]
    [MemberData(nameof(SharedSamples))]
    public void Every_shared_sample_matches_the_tables_verdict_for_each_rule(string sample)
    {
        (string Column, string Check)[] rules =
        [
            ("recorded-missing-name", Checks.RecordedNames),
            ("task-node-unreachable", Checks.TaskReachability),
            ("dialog-focus-not-restored", Checks.DialogFocus),
        ];

        using var input = File.OpenRead(Shared(sample));
        using var fingerprint = File.OpenRead(Shared("expected-fingerprint"));
        using var expectations = File.OpenRead(Shared("expectations"));
        var result = Auditor.Run(ScreenRecording.Read(input), ScreenRecording.ReadFingerprint(fingerprint),
            ScenarioExpectations.Read(expectations));

        var table = ReadJson(Shared("expectations"))["samples"]![sample + ".json"]!.AsObject();

        foreach (var (column, check) in rules)
        {
            var want = table[column]!.GetValue<string>();
            var decision = result.Decisions.SingleOrDefault(d => d.Check == check);

            switch (want)
            {
                case "pass":
                    Assert.NotNull(decision);
                    Assert.Equal(Verdict.Pass, decision.Verdict);
                    break;
                case "rule-violation":
                    Assert.NotNull(decision);
                    Assert.NotNull(decision.Finding);
                    break;
                case "missing-measurement":
                    // 「沒量到」有兩種形狀，而且兩種都**不是**通過：採集失敗（有這一段、讀不出來），
                    // 或整段不在（這個樣本沒有這條規則要的資料，共用格式 1.9）。
                    Assert.True(decision is null || decision.Verdict == Verdict.CaptureFailed,
                        $"{sample} 的 {column}：表說沒量到，工具卻給了 {decision?.Verdict.ToString() ?? "null"}");
                    break;
                default:
                    Assert.Fail($"{sample} 的 {column} 寫了這支工具不認得的預期：{want}");
                    break;
            }
        }
    }

    [Theory]
    [InlineData("operation-complete", 0, 3, 0)]
    [InlineData("operation-interrupted", 3, 1, 1)]
    public void The_shared_XamlAudit_samples_have_the_expected_verdicts(string sample, int exit, int judged, int missing)
    {
        var screen = Shared(sample);
        using var input = File.OpenRead(screen);
        using var fingerprint = File.OpenRead(Shared("expected-fingerprint"));
        using var expectations = File.OpenRead(Shared("expectations"));
        var result = Auditor.Run(ScreenRecording.Read(input), ScreenRecording.ReadFingerprint(fingerprint),
            ScenarioExpectations.Read(expectations));
        Assert.Empty(result.Findings);
        Assert.Equal(judged, result.ResolutionDenominator);
        Assert.Equal(missing, result.CaptureFailed);
        if (missing == 0)
        {
            Assert.Equal(new[] { Checks.RecordedNames, Checks.TaskReachability, Checks.DialogFocus },
                result.Decisions.Select(d => d.Check));
        }
        else
        {
            var failure = Assert.Single(result.Decisions, d => d.Verdict == Verdict.CaptureFailed);
            Assert.Equal(new OperationEvidence("save", "select-save", "open", null), failure.Evidence);
        }
        using var folder = new Folder();
        Assert.Equal(exit, folder.Run("recording", screen, Shared("expected-fingerprint"), Shared("expectations")).Exit);
    }

    // 共用格式 1.9：產出端可以只匯得出別支工具要的欄位。那份資料要讀得進來（不是 exit 2），
    // 但這支工具一個都沒判，所以不能說「沒問題」。缺的是整份資料的那一段，不是每個控制項
    // 各缺一次 —— 兩個控制項都沒有無障礙資料，記的是一筆，不是兩筆。
    [Fact]
    public void A_producer_that_only_exports_colours_is_read_but_not_trusted()
    {
        var screen = Shared("colours-only");
        using var input = File.OpenRead(screen);
        using var fingerprint = File.OpenRead(Shared("expected-fingerprint"));
        using var expectations = File.OpenRead(Shared("expectations"));
        var recording = ScreenRecording.Read(input);
        Assert.NotEmpty(recording.Controls);
        Assert.All(recording.Controls, control =>
        {
            Assert.Null(control.Accessibility);
            Assert.Null(control.Focus);
        });
        var result = Auditor.Run(recording, ScreenRecording.ReadFingerprint(fingerprint),
            ScenarioExpectations.Read(expectations));
        Assert.Empty(result.Findings);
        Assert.Equal(0, result.Judged);
        Assert.Equal(new[] { Checks.RecordedNames, "operation" }, result.Decisions.Select(d => d.Check));
        Assert.All(result.Decisions, d => Assert.Equal(Verdict.CaptureFailed, d.Verdict));
        Assert.NotNull(Trust.Why(result, Lang.En));
        using var folder = new Folder();
        Assert.Equal(3, folder.Run("recording", screen, Shared("expected-fingerprint"), Shared("expectations")).Exit);
    }

    // 共用格式 1.7 答應過：同一個版本只會加選填欄位，現有的讀取端跳過不認得的就好。
    // colourMeasurement 是 1.10 新加的一段，這支工具的模型沒有欄位放它 —— 這兩條測試是那句
    // 承諾的證據。第一條：有一段這支讀得懂的量測、再掛上那一段不認得的，判定要一模一樣。
    [Fact]
    public void A_section_this_tool_does_not_know_changes_nothing()
    {
        var plain = ReadJson(Shared("colours-only"));
        var grafted = ReadJson(Shared("colours-only"));
        var newSection = ReadJson(Shared("colours-measured"))["controls"]![0]!["colourMeasurement"]!;
        foreach (var control in grafted["controls"]!.AsArray())
            control!.AsObject()["colourMeasurement"] = newSection.DeepClone();

        using var folder = new Folder();
        Assert.Equal(3, RunShared(folder, plain));
        Assert.Equal(3, RunShared(folder, grafted));
        Assert.Equal(Verdicts(plain), Verdicts(grafted));
    }

    // 第二條：產出端只匯得出那一段新的，這支還是讀得進來（不是 exit 2），而且一個都沒判。
    [Fact]
    public void A_producer_that_only_exports_the_new_section_is_read_but_not_trusted()
    {
        using var folder = new Folder();
        Assert.Equal(3, RunShared(folder, ReadJson(Shared("colours-measured"))));
        Assert.Equal(Verdicts(ReadJson(Shared("colours-only"))), Verdicts(ReadJson(Shared("colours-measured"))));
    }

    private static string Verdicts(JsonObject screen)
    {
        using var fingerprint = File.OpenRead(Shared("expected-fingerprint"));
        using var expectations = File.OpenRead(Shared("expectations"));
        using var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(screen.ToJsonString()));
        var result = Auditor.Run(ScreenRecording.Read(input),
            ScreenRecording.ReadFingerprint(fingerprint), ScenarioExpectations.Read(expectations));
        return string.Join(";", result.Decisions.Select(d => d.Check + "=" + d.Verdict))
            + "|judged=" + result.Judged + "|findings=" + result.Findings.Count;
    }

    // 至少要有一段量測。一段都沒有的控制項會讓彙整看起來有資料、實際上誰都判不了，
    // 共用格式用 control 的 anyOf 擋它 —— 這條測試是那個關鍵字真的被讀到的證據。
    [Fact]
    public void A_control_with_no_measurement_at_all_is_an_input_error()
    {
        using var folder = new Folder();
        var screen = ReadJson(Shared("colours-only"));
        var control = screen["controls"]![0]!.AsObject();
        control.Remove("foreground");
        control.Remove("background");
        Assert.Equal(2, RunShared(folder, screen));
    }

    [Theory]
    [InlineData("policy", false)]
    [InlineData("requiredControls", false)]
    [InlineData("requiredNodes", false)]
    [InlineData("requiredRules", false)]
    [InlineData("policy", true)]
    [InlineData("requiredControls", true)]
    [InlineData("requiredNodes", true)]
    [InlineData("requiredRules", true)]
    public void A_screen_exporter_cannot_supply_scenario_policy(string field, bool insideOperation)
    {
        using var folder = new Folder();
        var screen = ReadJson(Shared("operation-complete"));
        var container = insideOperation ? screen["operation"]!.AsObject() : screen;
        container[field] = null;
        Assert.Equal(2, RunShared(folder, screen));
    }

    [Theory]
    [InlineData("readFailed")]
    [InlineData("notObserved")]
    public void Unavailable_name_and_visual_observations_are_named_capture_failures(string state)
    {
        var screen = ReadJson(Shared("operation-complete"));
        var save = screen["controls"]![0]!;
        save["accessibility"] = new JsonObject { ["state"] = state };
        save["focus"] = new JsonObject { ["state"] = state };
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(screen.ToJsonString()));
        using var fingerprint = File.OpenRead(Shared("expected-fingerprint"));
        using var expectations = File.OpenRead(Shared("expectations"));
        var result = Auditor.Run(ScreenRecording.Read(stream), ScreenRecording.ReadFingerprint(fingerprint),
            ScenarioExpectations.Read(expectations));
        Assert.Empty(result.Findings);
        Assert.Equal(2, result.ResolutionDenominator);
        Assert.Equal(2, result.CaptureFailed);
        Assert.All(result.Decisions.Where(d => d.Verdict == Verdict.CaptureFailed),
            d => Assert.Equal("save", d.Evidence.ExpectedNode));
        Assert.NotNull(Trust.Why(result, Lang.En));
    }

    [Fact]
    public void Impossible_observation_payloads_and_unproven_positive_controls_are_input_errors()
    {
        using var folder = new Folder();
        var screen = ReadJson(Shared("operation-interrupted"));
        var failedStep = screen["operation"]!["steps"]![1]!;
        failedStep["succeeded"] = false;
        Assert.Equal(2, RunShared(folder, screen));
        failedStep.AsObject().Remove("succeeded");
        failedStep["focusAfter"]!["focusedControl"] = "save";
        Assert.Equal(2, RunShared(folder, screen));
        failedStep["focusAfter"]!.AsObject().Remove("focusedControl");
        screen["operation"]!["wait"]!["satisfied"] = false;
        Assert.Equal(2, RunShared(folder, screen));

        screen = ReadJson(Shared("operation-complete"));
        var save = screen["controls"]![0]!;
        save["focus"]!["positiveControl"]!["capture"]!["indicatorVisible"] = false;
        Assert.Equal(2, RunShared(folder, screen));
        save["focus"]!["positiveControl"]!["capture"]!["indicatorVisible"] = true;
        save["accessibility"]!["state"] = "readFailed";
        Assert.Equal(2, RunShared(folder, screen));
    }

    [Fact]
    public void Snapshots_without_an_operation_are_untrusted_and_the_old_contract_is_rejected()
    {
        using var folder = new Folder();
        var screen = ReadJson(Shared("operation-complete"));
        screen.Remove("operation");
        Assert.Equal(3, RunShared(folder, screen));
        screen.Remove("screenFormatVersion");
        screen["schemaVersion"] = 1;
        Assert.Equal(2, RunShared(folder, screen));
    }

    [Fact]
    public void Scenario_mismatch_is_an_input_error_and_the_policy_file_is_protected()
    {
        using var folder = new Folder();
        var screen = Shared("operation-complete");
        var fingerprint = Shared("expected-fingerprint");
        folder.Add("scenario.json", """{"scenarioFormatVersion":1,"scenario":"other","requiredControls":["save"]}""");
        var expectations = folder.At("scenario.json");
        Assert.Equal(2, folder.Run("recording", screen, fingerprint, expectations).Exit);
        folder.Add("scenario.json", """{"scenarioFormatVersion":1,"scenario":"preferences","requiredControls":["save"]}""");
        var before = File.ReadAllBytes(expectations);
        Assert.Equal(2, folder.Run("recording", screen, fingerprint, expectations, "--json", expectations).Exit);
        Assert.Equal(2, folder.Run("recording", screen, fingerprint, expectations, "--baseline", expectations, "--prune-baseline").Exit);
        Assert.Equal(before, File.ReadAllBytes(expectations));
    }

    [Fact]
    public void Fingerprints_compare_the_set_of_input_paths_and_ignore_unknown_fields()
    {
        using var folder = new Folder();
        var screen = ReadJson(Shared("operation-complete"));
        var fingerprint = screen["fingerprint"]!;
        var inputs = fingerprint["inputs"]!.AsArray();
        var first = inputs[0];
        inputs.RemoveAt(0);
        inputs.Add(first);
        fingerprint["tools"]!["futureToolMetadata"] = true;
        Assert.Equal(0, RunShared(folder, screen));
        inputs[0]!["path"] = "Other.xaml";
        Assert.Equal(3, RunShared(folder, screen));
    }

    /// <summary>
    /// 情境清單：四件套的共同決定。版本沒有、不是 1、或 <c>requiredControls</c> 沒有 → exit 2；
    /// <c>requiredRules.XamlA11y</c> 點名這一版沒有的規則（含靜態規則，那些在紀錄入口不跑）→ exit 2，訊息點名那一條；
    /// 別支工具的欄位、<c>controls</c> 底下只有別支工具欄位的項目都不是錯。
    /// ⚠ 0.6.0 這三件都不看：版本 2 照讀、<c>requiredRules.XamlA11y: ["made-up"]</c> 照樣 exit 0。
    /// 從共用樣本（XamlAudit 那一份的複本，帶 <c>requiredRules</c> 與 <c>controls</c>）改一處。
    /// </summary>
    [Theory]
    [InlineData("""{"remove":"scenarioFormatVersion"}""", 2, "missing scenarioFormatVersion")]
    [InlineData("""{"set":"scenarioFormatVersion","to":2}""", 2, "unsupported scenarioFormatVersion 2")]
    [InlineData("""{"set":"scenarioFormatVersion","to":"1"}""", 2, "unsupported scenarioFormatVersion \"1\"")]
    [InlineData("""{"set":"scenarioFormatVersion","to":1.0}""", 0, null)]
    [InlineData("""{"remove":"requiredControls"}""", 2, "requiredControls")]
    [InlineData("""{"rules":["recorded-missing-name","made-up"]}""", 2, "names a rule this version does not have: made-up")]
    [InlineData("""{"rules":["missing-name"]}""", 2, "names a rule this version does not have: missing-name")]
    [InlineData("""{"rules":[]}""", 2, "non-empty array")]
    [InlineData("""{"rules":["task-node-unreachable"]}""", 0, null)]
    [InlineData("""{"other":["anything-at-all"]}""", 0, null)]
    [InlineData("""{"control":{"textContrast":"required"}}""", 0, null)]
    [InlineData("{}", 0, null)]
    public void The_scenario_list_is_read_the_way_all_four_tools_read_it(string change, int exit, string? message)
    {
        using var folder = new Folder();
        var expectations = ReadJson(Shared("expectations"));
        var c = JsonNode.Parse(change)!.AsObject();
        if (c["remove"] is { } remove) expectations.Remove((string)remove!);
        if (c["set"] is { } set) expectations[(string)set!] = c["to"]!.DeepClone();
        if (c["rules"] is { } rules) expectations["requiredRules"]!["XamlA11y"] = rules.DeepClone();
        if (c["other"] is { } other) expectations["requiredRules"]!["XamlFit"] = other.DeepClone();
        if (c["control"] is { } control) expectations["controls"]!["someone-elses"] = control.DeepClone();
        folder.Add("expectations.json", expectations.ToJsonString());
        var run = folder.Run("recording", Shared("operation-complete"), Shared("expected-fingerprint"), folder.At("expectations.json"));
        Assert.Equal(exit, run.Exit);
        if (message is not null) Assert.Contains(message, run.Err, StringComparison.Ordinal);
        if (exit == 2) Assert.Equal("", run.Out);
    }

    /// <summary>共用表（expectations.json 的 <c>samples</c>）列的每一個樣本。</summary>
    public static TheoryData<string> SharedSamples()
    {
        var data = new TheoryData<string>();
        foreach (var (file, _) in ReadJson(Shared("expectations"))["samples"]!.AsObject())
            data.Add(file[..^".json".Length]);
        return data;
    }

    /// <summary>
    /// 表與資料夾兩邊對得上：資料夾裡每一份畫面樣本表裡都有一列、表裡每一列都有那一份檔，而且每一列都有這支工具的三個欄位。
    /// 不然「每個樣本都照表判」就只是「表裡有的照表判」，新樣本可以整份沒人對。
    /// </summary>
    [Fact]
    public void The_shared_table_names_every_sample_and_every_sample_exists()
    {
        var folder = Path.GetDirectoryName(Shared("expectations"))!;
        var files = Directory.GetFiles(folder, "*.json").Select(Path.GetFileName)
            .Where(n => n is not ("expectations.json" or "expected-fingerprint.json")).Order(StringComparer.Ordinal).ToArray();
        var table = ReadJson(Shared("expectations"))["samples"]!.AsObject();
        Assert.Equal(files, table.Select(r => r.Key).Order(StringComparer.Ordinal).ToArray());
        foreach (var (file, row) in table)
            foreach (var column in Kinds.Recorded.Select(k => k.Slug))
                Assert.True(row![column] is not null, $"{file} 那一列沒有 {column}");
    }

    private static string Shared(string name) =>
        Path.Combine(ActionContractTests.RepoRoot(), "samples", "shared-screens", name + ".json");

    private static JsonObject ReadJson(string path) => JsonNode.Parse(File.ReadAllText(path))!.AsObject();

    [Theory]
    [InlineData("normal")]
    [InlineData("missing-name")]
    [InlineData("unreachable")]
    [InlineData("capture-disabled")]
    [InlineData("wrong-return")]
    [InlineData("activation-failed")]
    public void A_recording_never_claims_to_have_looked_at_lookups_it_did_not(string sample)
    {
        // 匯出端（prototype/UiaOracle/RecordedDialog.cs）曾經寫 "resourceLookups": []。
        // 空陣列的意思是「我看了，一次查找都沒走到」，而它從來沒看 —— 根本沒有觀測查找的機制。
        // 整段不寫才是實話（共用格式 1.9）。XamlKeys 的 --screen 把這兩件事分成
        // no-lookup-section 與 no-lookup-reached，寫空陣列就是對它說謊。
        //
        // 這個案例守的是**錄下來的檔案**：匯出端沒修好就重錄一次，這裡會紅。
        var screen = JsonNode.Parse(File.ReadAllText(Kit.RecordingSample(sample)))!.AsObject();
        foreach (var control in screen["controls"]!.AsArray())
        {
            var lookups = control!["resourceLookups"];
            Assert.True(lookups is null || lookups.AsArray().Count > 0,
                $"{sample}: {control["id"]} 寫了一個空的 resourceLookups —— 那是宣告「我看過了」");
        }
    }
    private static int RunShared(Folder folder, JsonObject screen)
    {
        folder.Add("screen.json", screen.ToJsonString());
        return folder.Run("recording", folder.At("screen.json"), Shared("expected-fingerprint"), Shared("expectations")).Exit;
    }

    private static ScreenRecording Read(string name)
    {
        using var input = File.OpenRead(Kit.RecordingSample(name));
        return ScreenRecording.Read(input);
    }

    private static ScenarioExpectations Expectations()
    {
        using var input = File.OpenRead(Kit.RecordingSample("expectations"));
        return ScenarioExpectations.Read(input);
    }

    private static ScreenFingerprint Expected()
    {
        using var input = File.OpenRead(Kit.RecordingSample("expected-fingerprint"));
        return ScreenRecording.ReadFingerprint(input);
    }

    /// <summary>
    /// 三份 demo 輸入複製進暫存資料夾。⚠ 下面幾條測的是「會不會寫到不該寫的地方」：
    /// 那一道萬一壞掉，被覆寫的要是複本，不是 repo 裡的樣本。
    /// </summary>
    private static Folder Copies(string sample = "normal") => new Folder()
        .Add("screen.json", File.ReadAllText(Kit.RecordingSample(sample)))
        .Add("fingerprint.json", File.ReadAllText(Kit.RecordingSample("expected-fingerprint")))
        .Add("expectations.json", File.ReadAllText(Kit.RecordingSample("expectations")));

    private static string[] Inputs(Folder f) => [f.At("screen.json"), f.At("fingerprint.json"), f.At("expectations.json")];

    /// <summary>
    /// 紀錄入口不收的旗標：exit 2、點名那一個旗標、stdout 是空的 —— 兩種寫法都是。
    /// ⚠ 默默忽略比報錯糟：`--md r.md` 被吞掉的話，使用者以為有一份報告，其實什麼都沒寫；
    /// `--min-coverage` 被吞掉的話，以為設了門檻，其實沒有。以前沒有一條測試釘著這份白名單。
    /// </summary>
    [Theory]
    [InlineData("--md", "@r.md")]
    [InlineData("--html", "@r.html")]
    [InlineData("--sarif", "@r.sarif")]
    [InlineData("--msbuild")]
    [InlineData("--min-coverage", "50")]
    [InlineData("--only", "@screen.json")]
    [InlineData("--exclude", "x")]
    [InlineData("--title", "t")]
    [InlineData("--write")]
    [InlineData("--guess")]
    public void Flags_the_recording_does_not_take_are_refused_by_name(params string[] flag)
    {
        using var f = Copies();
        var inputs = Inputs(f);
        string[] given = [.. flag.Select(a => a.StartsWith('@') ? f.At(a[1..]) : a)];
        var positional = f.Run(["recording", .. inputs, .. given]);
        var flagged = f.Run(["--screen", inputs[0], "--expect-fingerprint", inputs[1], "--expectations", inputs[2], .. given]);
        foreach (var run in new[] { positional, flagged })
        {
            Assert.Equal(2, run.Exit);
            Assert.Contains($"{flag[0]} is not supported by 'xamla11y recording'", run.Err, StringComparison.Ordinal);
            Assert.Equal("", run.Out);
        }
        Assert.Equal(3, Directory.GetFiles(f.Root).Length);
    }

    /// <summary>`--write-baseline` 只寫 baseline：跟 `--baseline`、`--json` 一起給是用法錯誤，什麼檔都不寫。</summary>
    [Theory]
    [InlineData("--baseline")]
    [InlineData("--json")]
    public void Writing_a_baseline_cannot_be_combined_with_reading_one_or_a_report(string other)
    {
        using var f = Copies().Add("known.json", "{\"keyVersion\":1,\"generatedOn\":\"2026-01-01\",\"known\":[]}");
        var run = f.Run(["recording", .. Inputs(f), "--write-baseline", f.At("new.json"), other, f.At("known.json")]);
        Assert.Equal(2, run.Exit);
        Assert.Contains("--write-baseline cannot be combined with --baseline or --json", run.Err, StringComparison.Ordinal);
        Assert.False(File.Exists(f.At("new.json")));
    }

    /// <summary>位置參數少一個、多一個，與旗標寫法後面多一個：各有各的一句話。</summary>
    [Theory]
    [InlineData("recording needs a screen file, an expected fingerprint file, and a scenario expectations file", "recording", "S", "F")]
    [InlineData("recording needs a screen file, an expected fingerprint file, and a scenario expectations file", "recording", "S", "F", "--json", "r.json")]
    [InlineData("unexpected positional argument after the scenario expectations file", "recording", "S", "F", "E", "extra")]
    [InlineData("unexpected positional argument: extra -- with --screen the three inputs are flags", "--screen", "S", "--expect-fingerprint", "F", "--expectations", "E", "extra")]
    [InlineData("unexpected positional argument: extra -- with --screen the three inputs are flags", "recording", "--screen", "S", "--expect-fingerprint", "F", "--expectations", "E", "extra")]
    public void Recording_arity_mistakes_say_which(string message, params string[] args)
    {
        using var f = Copies();
        var map = new Dictionary<string, string> { ["S"] = f.At("screen.json"), ["F"] = f.At("fingerprint.json"), ["E"] = f.At("expectations.json") };
        var run = f.Run([.. args.Select(a => map.GetValueOrDefault(a, a))]);
        Assert.Equal(2, run.Exit);
        Assert.Contains(message, run.Err, StringComparison.Ordinal);
        Assert.Equal("", run.Out);
    }

    /// <summary>
    /// `--screen` 可以給好幾次（四件套一致：同一個情境的每個組合一份）：每一份各自判、各自印（前面標檔名），
    /// 退出碼取最糟的（3 蓋過 1 蓋過 0）。只有一份時輸出跟以前一個字都不差。
    /// ⚠ 0.6.0 第二個 `--screen` 是「--screen was given twice」、exit 2。
    /// </summary>
    [Fact]
    public void Several_screens_are_judged_one_by_one_and_the_worst_exit_wins()
    {
        using var f = new Folder()
            .Add("normal.json", Themed("normal", "light"))
            .Add("missing.json", Themed("missing-name", "dark"))
            .Add("disabled.json", Themed("capture-disabled", "high-contrast"))
            .Add("fingerprint.json", File.ReadAllText(Kit.RecordingSample("expected-fingerprint")))
            .Add("expectations.json", File.ReadAllText(Kit.RecordingSample("expectations")));
        (int Exit, string Out, string Err) Screens(params string[] names) =>
            f.Run([.. names.SelectMany(n => new[] { "--screen", f.At(n + ".json") }), "--expect-fingerprint", f.At("fingerprint.json"), "--expectations", f.At("expectations.json"), "--fail-on", "warn"]);

        var one = Screens("missing");
        var alone = f.Run("recording", f.At("missing.json"), f.At("fingerprint.json"), f.At("expectations.json"), "--fail-on", "warn");
        Assert.Equal((alone.Exit, alone.Out, alone.Err), (one.Exit, one.Out, one.Err));
        Assert.DoesNotContain("── ", one.Out, StringComparison.Ordinal);

        var two = Screens("normal", "missing");
        Assert.Equal(1, two.Exit);
        Assert.Contains($"── {f.At("normal.json")}", two.Out, StringComparison.Ordinal);
        Assert.Contains($"── {f.At("missing.json")}", two.Out, StringComparison.Ordinal);
        Assert.Contains(alone.Out, two.Out, StringComparison.Ordinal);

        var three = Screens("disabled", "missing", "normal");
        Assert.Equal(3, three.Exit);
        Assert.Contains($"{f.At("disabled.json")}: ", three.Err, StringComparison.Ordinal);
        Assert.Equal(0, Screens("normal").Exit);
    }

    /// <summary>
    /// 好幾份 `--screen` 時，形狀是「一份紀錄」的 JSON 報告不收（只有一組 scenario／fingerprint／decisions）。
    /// exit 2、什麼都不寫。同一份給兩次、兩份量的是同一個組合（a 與 b 內容一樣）也是錯 —— 後者連
    /// `--write-baseline` 與 `--prune-baseline` 都擋：鍵撞在一起，而且多半是匯出端忘了換主題，「兩個主題都錄了」是假的。
    /// 第三份讀不懂是 exit 2，前兩份的報告不能已經印出去。不同資料夾又有一份放了設定檔時要 `--config` 講明。
    /// </summary>
    [Theory]
    [InlineData("with more than one --screen --json is not available", "--json", "@r.json")]
    [InlineData("two --screen files record the same combination (settings-dialog@windows/en-US/light/keyboard-focused/real/1.25/960x640)")]
    [InlineData("two --screen files record the same combination", "--write-baseline", "@new.json")]
    [InlineData("two --screen files record the same combination", "--baseline", "@known.json", "--prune-baseline")]
    [InlineData("the same --screen file was given twice", "--screen", "@a.json")]
    [InlineData("expected a screen object", "--screen", "@broken.json")]
    [InlineData("give --config <file> so every screen is judged with the same settings", "--screen", "@sub/b.json")]
    public void Several_screens_refuse_what_holds_one_recording(string message, params string[] more)
    {
        var sample = File.ReadAllText(Kit.RecordingSample("normal"));
        using var f = new Folder()
            .Add("a.json", sample).Add("b.json", sample).Add("broken.json", "[]")
            .Add("sub/b.json", sample).Add("sub/xamla11y.config.json", "{}")
            .Add("fingerprint.json", File.ReadAllText(Kit.RecordingSample("expected-fingerprint")))
            .Add("expectations.json", File.ReadAllText(Kit.RecordingSample("expectations")))
            .Add("known.json", "{\"keyVersion\":1,\"generatedOn\":\"2026-01-01\",\"known\":[]}");
        var before = Directory.GetFiles(f.Root, "*", SearchOption.AllDirectories).Length;
        var run = f.Run(["--screen", f.At("a.json"), "--screen", f.At("b.json"), "--expect-fingerprint", f.At("fingerprint.json"),
            "--expectations", f.At("expectations.json"), .. more.Select(a => a.StartsWith('@') ? f.At(a[1..]) : a)]);
        Assert.Equal(2, run.Exit);
        Assert.Contains(message, run.Err, StringComparison.Ordinal);
        Assert.Equal("", run.Out);
        Assert.Equal(before, Directory.GetFiles(f.Root, "*", SearchOption.AllDirectories).Length);
    }

    /// <summary>一份 demo 紀錄，換掉 combination.theme（指紋不看組合，所以同一份指紋照樣對得上）。</summary>
    private static string Themed(string sample, string theme)
    {
        var screen = JsonNode.Parse(File.ReadAllText(Kit.RecordingSample(sample)))!.AsObject();
        screen["combination"]!["theme"] = theme;
        return screen.ToJsonString();
    }

    private static (int Exit, string Out, string Err) RunScreens(Folder f, IEnumerable<string> names, params string[] more) =>
        f.Run([.. names.SelectMany(n => new[] { "--screen", f.At(n) }), "--expect-fingerprint", f.At("fingerprint.json"),
            "--expectations", f.At("expectations.json"), "--fail-on", "warn", .. more]);

    private static Folder Themes() => new Folder()
        .Add("light.json", Themed("missing-name", "light"))
        .Add("dark.json", Themed("missing-name", "dark"))
        .Add("fingerprint.json", File.ReadAllText(Kit.RecordingSample("expected-fingerprint")))
        .Add("expectations.json", File.ReadAllText(Kit.RecordingSample("expectations")));

    /// <summary>
    /// baseline 的鍵帶整個組合（0.7，2026-12-25 資安掃描）：淺色主題記下的已知債，**不會**把深色主題的同一筆蓋掉。
    /// ⚠ 0.6 的鍵是 `recording:&lt;情境&gt;`，兩個主題的同一筆是同一把鍵 —— 只錄淺色寫的 baseline 讓深色那份照樣 exit 0。
    /// </summary>
    [Fact]
    public void A_baseline_written_for_one_theme_does_not_silence_another()
    {
        using var f = Themes();
        Assert.Equal(0, RunScreens(f, ["light.json"], "--write-baseline", f.At("light-known.json")).Exit);
        var keys = Baseline.Parse(File.ReadAllText(f.At("light-known.json"))).Known;
        Assert.NotEmpty(keys);
        Assert.All(keys, k => Assert.Contains("|recording:settings-dialog@windows/en-US/light/keyboard-focused/real/1.25/960x640|", k, StringComparison.Ordinal));

        Assert.Equal(0, RunScreens(f, ["light.json"], "--baseline", f.At("light-known.json")).Exit);
        var both = RunScreens(f, ["light.json", "dark.json"], "--baseline", f.At("light-known.json"));
        Assert.Equal(1, both.Exit);
        Assert.Equal(1, RunScreens(f, ["dark.json"], "--baseline", f.At("light-known.json")).Exit);
    }

    /// <summary>
    /// 好幾份 `--screen` 可以一起寫 baseline（每一份的鍵的聯集），也可以一起清：只清這次錄到的那幾個組合，
    /// 別的組合（這次沒給的那個主題）的已知債照留 —— 沒錄到不等於修好。任何一份不可信就整份不寫、exit 3。
    /// </summary>
    [Fact]
    public void Several_screens_write_and_prune_one_baseline_per_combination()
    {
        using var f = Themes().Add("normal-dark.json", Themed("normal", "dark")).Add("broken-dark.json", Themed("capture-disabled", "dark"));
        Assert.Equal(0, RunScreens(f, ["light.json", "dark.json"], "--write-baseline", f.At("known.json")).Exit);
        var all = Baseline.Parse(File.ReadAllText(f.At("known.json"))).Known;
        Assert.Contains(all, k => k.Contains("/light/", StringComparison.Ordinal));
        Assert.Contains(all, k => k.Contains("/dark/", StringComparison.Ordinal));
        Assert.Equal(0, RunScreens(f, ["light.json", "dark.json"], "--baseline", f.At("known.json")).Exit);

        // 深色修好了：只給深色那份清 → 深色的鍵消失、淺色的留著
        Assert.Equal(0, RunScreens(f, ["normal-dark.json"], "--baseline", f.At("known.json"), "--prune-baseline").Exit);
        var pruned = Baseline.Parse(File.ReadAllText(f.At("known.json"))).Known;
        Assert.DoesNotContain(pruned, k => k.Contains("/dark/", StringComparison.Ordinal));
        Assert.Equal(all.Count(k => k.Contains("/light/", StringComparison.Ordinal)), pruned.Count);

        var untrusted = RunScreens(f, ["light.json", "broken-dark.json"], "--write-baseline", f.At("new.json"));
        Assert.Equal(3, untrusted.Exit);
        Assert.Contains($"{f.At("broken-dark.json")}: ", untrusted.Err, StringComparison.Ordinal);
        Assert.Contains("baseline not written", untrusted.Err, StringComparison.Ordinal);
        Assert.False(File.Exists(f.At("new.json")));
    }

    /// <summary>
    /// 0.6 寫的 baseline（鍵的第二段只有 `recording:&lt;情境&gt;`）一律 exit 2 叫人重寫：照讀的話每一筆已知債
    /// 都變成「新的」，而 `--prune-baseline` 又永遠清不掉它們。不動那份檔。
    /// </summary>
    [Fact]
    public void A_baseline_without_the_combination_is_refused_with_a_reason()
    {
        using var f = Themes().Add("old.json",
            "{\"keyVersion\":1,\"generatedOn\":\"2026-12-01\",\"known\":[\"recorded-missing-name|recording:settings-dialog||save\"]}");
        var before = File.ReadAllBytes(f.At("old.json"));
        foreach (var more in new[] { new[] { "--baseline", f.At("old.json") }, ["--baseline", f.At("old.json"), "--prune-baseline"] })
        {
            var run = RunScreens(f, ["light.json"], more);
            Assert.Equal(2, run.Exit);
            Assert.Contains("without the combination (recording:settings-dialog)", run.Err, StringComparison.Ordinal);
            Assert.Contains("rewrite it with --write-baseline", run.Err, StringComparison.Ordinal);
            Assert.Equal("", run.Out);
        }
        Assert.Equal(before, File.ReadAllBytes(f.At("old.json")));
    }

    /// <summary>
    /// 每一份輸入最多 8 MiB：**剛好** 8 MiB 照讀（結果跟沒補空白的一模一樣），多一個位元組就是 exit 2。
    /// 三份輸入與 baseline 走的是同一個 Open，各試一次 —— 只對畫面檔做的上限，另外兩份照樣可以塞爆記憶體。
    /// </summary>
    [Theory]
    [InlineData("screen.json")]
    [InlineData("fingerprint.json")]
    [InlineData("expectations.json")]
    [InlineData("known.json")]
    public void Each_recording_input_is_capped_at_exactly_8_MiB(string which)
    {
        const int cap = 8 * 1024 * 1024;
        using var f = Copies().Add("known.json", "{\"keyVersion\":1,\"generatedOn\":\"2026-01-01\",\"known\":[]}");
        string[] args = ["recording", .. Inputs(f), "--baseline", f.At("known.json")];
        var plain = f.Run(args);
        Assert.Equal(0, plain.Exit);

        var bytes = File.ReadAllBytes(f.At(which));
        File.WriteAllBytes(f.At(which), [.. bytes, .. Enumerable.Repeat((byte)' ', cap - bytes.Length)]);
        var atCap = f.Run(args);
        Assert.Equal(0, atCap.Exit);
        Assert.Equal(plain.Out, atCap.Out);

        File.WriteAllBytes(f.At(which), [.. bytes, .. Enumerable.Repeat((byte)' ', cap - bytes.Length + 1)]);
        var over = f.Run(args);
        Assert.Equal(2, over.Exit);
        Assert.Contains("recording inputs must be at most 8 MiB each", over.Err, StringComparison.Ordinal);
        Assert.Equal("", over.Out);
    }

    /// <summary>
    /// 輸出路徑換一種寫法指到輸入檔（`sub/../`、Windows 上大小寫不同）也要擋：比的是完整路徑，不是字串。
    /// 現有那一條（`Scenario_mismatch_is_an_input_error_and_the_policy_file_is_protected`）只用一模一樣的字串。
    /// </summary>
    [Fact]
    public void An_output_that_reaches_an_input_by_another_spelling_is_refused()
    {
        using var f = Copies().Add("sub/keep.txt", "").Add("cfg.json", "{}");
        var inputs = Inputs(f);
        var before = inputs.Select(File.ReadAllBytes).ToArray();
        List<string[]> rows =
        [
            ["--json", Path.Combine(f.Root, "sub", "..", "screen.json")],
            ["--write-baseline", Path.Combine(f.Root, "sub", "..", "expectations.json")],
            ["--config", f.At("cfg.json"), "--json", f.At("cfg.json")],
        ];
        // 大小寫那一列只看退出碼會假綠：輸入檔開著，File.Move 蓋不過去也回 2（Access denied）。要看是不是被這道檢查擋的。
        if (OperatingSystem.IsWindows()) rows.Add(["--json", f.At("SCREEN.JSON")]);
        foreach (var row in rows)
        {
            var run = f.Run(["recording", .. inputs, .. row]);
            Assert.Equal(2, run.Exit);
            Assert.Contains("an output path would overwrite a recording input", run.Err, StringComparison.Ordinal);
        }
        Assert.Equal(before, inputs.Select(File.ReadAllBytes).ToArray());
        Assert.Equal("{}", File.ReadAllText(f.At("cfg.json")));
    }

    /// <summary>
    /// `recording --write-baseline` 跟 `audit` 說同一套話：寫了就說寫了幾筆、寫到哪（兩種語言）；不可信就說理由與
    /// 「baseline not written」、exit 3、stdout 是空的、檔案不在。⚠ 以前成功時一個字都不印，不可信時不說沒寫。
    /// </summary>
    [Fact]
    public void Writing_a_recording_baseline_says_what_it_did()
    {
        using var good = Copies("unreachable");
        var known = good.At("known.json");
        var run = good.Run(["recording", .. Inputs(good), "--write-baseline", known]);
        Assert.Equal(0, run.Exit);
        var written = Baseline.Parse(File.ReadAllText(known));
        Assert.Equal($"wrote baseline with {written.Known.Count} known finding(s) → {known}\n", run.Out.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.Equal("", run.Err);
        var flagged = good.Run(["--screen", Inputs(good)[0], "--expect-fingerprint", Inputs(good)[1], "--expectations", Inputs(good)[2], "--write-baseline", known, "--lang", "zh-Hant"]);
        Assert.Contains($"寫好 baseline，記下 {written.Known.Count} 筆已知的 → {known}", flagged.Out, StringComparison.Ordinal);

        using var bad = Copies("capture-disabled");
        var untrusted = bad.Run(["recording", .. Inputs(bad), "--write-baseline", bad.At("known.json")]);
        Assert.Equal(3, untrusted.Exit);
        Assert.Contains("result is not trustworthy", untrusted.Err, StringComparison.Ordinal);
        Assert.Contains("baseline not written", untrusted.Err, StringComparison.Ordinal);
        Assert.Equal("", untrusted.Out);
        Assert.False(File.Exists(bad.At("known.json")));
    }

    /// <summary>
    /// 紀錄入口先寫同資料夾的暫存檔再換名：成功時 baseline 讀得回來，不可信時不寫，換名失敗時回 2 —— 三種都**不留暫存檔**。
    /// ⚠ 留下 `.xamla11y-*.tmp` 的話，下一次 `audit` 掃那個資料夾不會看到它（點開頭的跳過），使用者也不會 —— 只會越積越多。
    /// </summary>
    [Fact]
    public void Writing_a_recording_baseline_leaves_no_temporary_file()
    {
        using var good = Copies("unreachable");
        Assert.Equal(0, good.Run(["recording", .. Inputs(good), "--write-baseline", good.At("known.json")]).Exit);
        Assert.Single(Baseline.Parse(File.ReadAllText(good.At("known.json"))).Known);
        Assert.Empty(Directory.GetFiles(good.Root, ".xamla11y-*.tmp"));

        using var bad = Copies("capture-disabled");
        var run = bad.Run(["recording", .. Inputs(bad), "--write-baseline", bad.At("known.json")]);
        Assert.Equal(3, run.Exit);
        Assert.Contains("capture failure(s) — result is not trustworthy", run.Err, StringComparison.Ordinal);
        Assert.False(File.Exists(bad.At("known.json")));
        Assert.Empty(Directory.GetFiles(bad.Root, ".xamla11y-*.tmp"));

        // 上面兩支都碰不到 finally 的清理（成功時暫存檔被搬走、不可信時根本沒寫）。
        // 這一支真的寫了暫存檔、換名卻失敗：目的地是一個已經存在的資料夾。
        using var blocked = Copies("unreachable").Add("known.json/keep.txt", "");
        var failed = blocked.Run(["recording", .. Inputs(blocked), "--write-baseline", blocked.At("known.json")]);
        Assert.Equal(2, failed.Exit);
        Assert.NotEqual("", failed.Err);
        Assert.True(Directory.Exists(blocked.At("known.json")));
        Assert.Empty(Directory.GetFiles(blocked.Root, ".xamla11y-*.tmp"));
    }
}

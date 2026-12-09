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
    [Theory]
    [InlineData("pass")]
    [InlineData("violation")]
    [InlineData("missing")]
    [InlineData("colours-measured")]
    [InlineData("colours-only")]
    [InlineData("operation-complete")]
    [InlineData("operation-interrupted")]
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
        folder.Add("scenario.json", """{"scenario":"other","requiredControls":["save"]}""");
        var expectations = folder.At("scenario.json");
        Assert.Equal(2, folder.Run("recording", screen, fingerprint, expectations).Exit);
        folder.Add("scenario.json", """{"scenario":"preferences","requiredControls":["save"]}""");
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

    private static string Shared(string name) =>
        Path.Combine(ActionContractTests.RepoRoot(), "samples", "shared-recordings", name + ".json");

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
}

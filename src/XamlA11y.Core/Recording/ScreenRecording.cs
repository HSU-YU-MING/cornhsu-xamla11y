using System.Text.Json;
using System.Text.Json.Serialization;
using XamlA11y.Core.Analysis;

namespace XamlA11y.Core.Recording;

public sealed record ScreenInput(string Path, string Sha256);

public sealed record ToolFingerprint(string Version, bool Dirty);

public sealed record ScreenTools(
    [property: JsonPropertyName("XamlContrast")] ToolFingerprint XamlContrast,
    [property: JsonPropertyName("XamlKeys")] ToolFingerprint XamlKeys,
    [property: JsonPropertyName("XamlFit")] ToolFingerprint XamlFit,
    [property: JsonPropertyName("XamlA11y")] ToolFingerprint XamlA11y);

public sealed record ScreenFingerprint(string AppCommit, string ExporterVersion, ScreenInput[] Inputs,
    ScreenTools Tools)
{
    internal bool Matches(ScreenFingerprint expected) =>
        AppCommit == expected.AppCommit && ExporterVersion == expected.ExporterVersion
        && Inputs.Length == expected.Inputs.Length
        && Inputs.OrderBy(i => i.Path, StringComparer.Ordinal).SequenceEqual(expected.Inputs.OrderBy(i => i.Path, StringComparer.Ordinal))
        && Tools == expected.Tools;
}

public sealed record ScreenSize(double Width, double Height);

/// <summary>
/// 一份紀錄量的是哪一個組合（格式裡八格全部必填）。<see cref="Key"/> 進 baseline 的鍵（0.7）：
/// 同一個情境錄了兩個主題，各自的 finding 要分得開 —— 不然在淺色主題記下的已知債會把深色主題的同一筆也蓋掉，
/// 修好一個主題也刪不掉另一個的。
/// </summary>
public sealed record ScreenCombination(string Platform, string Language, string Theme, ScreenSize Size, string Scenario,
    string ControlState, double Scale, string TranslationMode)
{
    /// <summary>
    /// <c>情境@平台/語言/主題/控制項狀態/翻譯模式/縮放/寬x高</c>。字串欄位的綱要都是 <c>[A-Za-z0-9._-]</c>，
    /// 所以 <c>@</c>、<c>/</c> 不會跟值撞在一起；數字一律 invariant 的最短來回寫法（<c>1.25</c>，不是 <c>1,25</c>）。
    /// ⚠ 改這個寫法 = 使用者的 baseline 整份失效，要跟 <see cref="Report.Baseline"/> 的舊寫法檢查一起改。
    /// </summary>
    public string Key => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"{Scenario}@{Platform}/{Language}/{Theme}/{ControlState}/{TranslationMode}/{Scale:R}/{Size.Width:R}x{Size.Height:R}");
}

public sealed record RecordedAccessibility(string State, string? Name, string? Role);

public sealed record RecordedControlFocus(string State);

// 兩段都是選填：產出端可以只量得到別支工具要的欄位（共用格式 1.9），那不是採集失敗，
// 是這個控制項不在這支工具的守備範圍。沒讀到與讀到空的仍然分開，見 Accessibility.State。
public sealed record RecordedControl(string Id, RecordedAccessibility? Accessibility, RecordedControlFocus? Focus);

public sealed record FocusCapture(string FocusedControl);

public sealed record OperationFocus(string State, string? FocusedControl = null, FocusCapture? Capture = null)
{
    internal string? ObservedId => State switch { "observed" => FocusedControl, "noFocus" => "", _ => null };
}

public sealed record RecordedStep(string Id, string Key, string Action, string State, OperationFocus FocusBefore,
    OperationFocus FocusAfter, bool? Succeeded = null, string? Target = null, string? Dialog = null, OperationWait? Wait = null);

public sealed record OperationWait(string State, string Condition, double? ElapsedMs, bool? Satisfied = null)
{
    internal bool Completed => State == "observed" && Satisfied == true;
}

public sealed record RecordedOperation(string State, RecordedStep[] Steps, OperationWait Wait);

/// <summary>
/// 情境清單（XamlAudit 的 schemas/scenario.schema.json）。四件套的共同決定：
/// <c>scenarioFormatVersion</c> 沒有或不是 1、<c>requiredControls</c> 沒有、<c>requiredRules.XamlA11y</c> 點名這一版沒有的規則 → exit 2；
/// <c>requiredRules</c> 裡別支工具的欄位、<c>controls</c> 底下只有別支工具欄位的項目都不管（一份表要四支共用）。
/// </summary>
public sealed record ScenarioExpectations(string Scenario, string[] RequiredControls)
{
    /// <summary><c>requiredRules.XamlA11y</c>：這個情境要有判定的規則（沒寫是空的）。</summary>
    [JsonIgnore] public IReadOnlyList<string> RequiredRules { get; init; } = [];

    public static ScenarioExpectations Read(Stream input)
    {
        using var document = ScreenSchema.Parse(input);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("expected a scenario object");
        // ⚠ 版本從第一版就是必填：讀不懂的版本要拒絕，不能當成看得懂的那一版讀錯。1.0 也算 1（JSON 的數字沒有整數型別）。
        if (!root.TryGetProperty("scenarioFormatVersion", out var version))
            throw new InvalidDataException("missing scenarioFormatVersion (this version reads 1)");
        if (version.ValueKind != JsonValueKind.Number || version.GetDouble() != 1)
            throw new InvalidDataException($"unsupported scenarioFormatVersion {version.GetRawText()} (this version reads 1)");
        if (!root.TryGetProperty("scenario", out var scenario) || !ScreenSchema.MatchesDefinition("nodeId", scenario)
            || !root.TryGetProperty("requiredControls", out var controls) || controls.ValueKind != JsonValueKind.Array
            || controls.EnumerateArray().Any(id => !ScreenSchema.MatchesDefinition("nodeId", id)))
            throw new InvalidDataException("expected a scenario and a requiredControls array of control IDs");
        string[] rules = [];
        if (root.TryGetProperty("requiredRules", out var required))
        {
            if (required.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("requiredRules must be an object with one rule list per tool");
            if (required.TryGetProperty("XamlA11y", out var ours))
            {
                if (ours.ValueKind != JsonValueKind.Array || ours.GetArrayLength() == 0
                    || ours.EnumerateArray().Any(r => r.ValueKind != JsonValueKind.String))
                    throw new InvalidDataException("requiredRules.XamlA11y must be a non-empty array of rule names");
                rules = [.. ours.EnumerateArray().Select(r => r.GetString()!)];
                // 只有紀錄入口的三種規則有判定；靜態的規則（missing-name 之類）在這個入口不跑，點名它跟點名不存在的規則一樣是錯。
                var known = Kinds.Recorded.Select(k => k.Slug).ToHashSet(StringComparer.Ordinal);
                var unknown = rules.Where(r => !known.Contains(r)).Distinct(StringComparer.Ordinal).ToArray();
                if (unknown.Length > 0)
                    throw new InvalidDataException($"requiredRules.XamlA11y names a rule this version does not have: {string.Join(", ", unknown)} "
                        + $"(the recording rules are {string.Join(", ", known.Order(StringComparer.Ordinal))})");
            }
        }
        return root.Deserialize<ScenarioExpectations>(ScreenSchema.Json)! with { RequiredRules = rules };
    }
}

public sealed record ScreenRecording(double ScreenFormatVersion, string RunId, ScreenCombination Combination,
    ScreenFingerprint Fingerprint, RecordedControl[] Controls, RecordedOperation? Operation)
{
    public static ScreenRecording Read(Stream input)
    {
        using var document = ScreenSchema.Parse(input);
        var root = document.RootElement;
        ScreenSchema.CheckScreen(root);
        var screen = root.Deserialize<ScreenRecording>(ScreenSchema.Json)!;
        ScreenSchema.CheckUnique(screen.Fingerprint.Inputs.Select(i => i.Path), "fingerprint.inputs.path");
        ScreenSchema.CheckUnique(screen.Controls.Select(control => control.Id), "controls.id");
        if (screen.Operation is { } operation)
        {
            ScreenSchema.CheckUnique(operation.Steps.Select(step => step.Id), "operation.steps.id");
            foreach (var step in operation.Steps)
            {
                if (step.State == "observed" && (step.Action != "navigate" && step.Target is null
                    || step.Action is "open-dialog" or "close-dialog" && step.Dialog is null))
                    throw new InvalidDataException("an observed operation step is missing its target or dialog instance");
                if (step.FocusBefore.Capture is { } before && before.FocusedControl != step.FocusBefore.FocusedControl
                    || step.FocusAfter.Capture is { } after && after.FocusedControl != step.FocusAfter.FocusedControl)
                    throw new InvalidDataException("invalid operation focus capture");
            }
        }
        return screen;
    }

    public static ScreenFingerprint ReadFingerprint(Stream input)
    {
        using var document = ScreenSchema.Parse(input);
        var root = document.RootElement;
        ScreenSchema.CheckFingerprint(root);
        var fingerprint = root.Deserialize<ScreenFingerprint>(ScreenSchema.Json)!;
        ScreenSchema.CheckUnique(fingerprint.Inputs.Select(i => i.Path), "fingerprint.inputs.path");
        return fingerprint;
    }
}

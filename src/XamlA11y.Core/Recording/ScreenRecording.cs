using System.Text.Json;
using System.Text.Json.Serialization;

namespace XamlA11y.Core.Recording;

public sealed record CaptureFingerprint(string? Commit, string? Exporter, string? ExporterVersion,
    bool? Dirty, Dictionary<string, string?>? Tools)
{
    private static readonly string[] ToolIds = ["xamla11y", "xamlcontrast", "xamlfit", "xamlkeys"];

    private bool Complete => Commit is { Length: 40 or 64 } && Commit.All(Uri.IsHexDigit)
        && !string.IsNullOrWhiteSpace(Exporter) && !string.IsNullOrWhiteSpace(ExporterVersion) && Dirty.HasValue
        && Tools is { Count: 4 } && ToolIds.All(id => Tools.TryGetValue(id, out var v) && !string.IsNullOrWhiteSpace(v));

    internal bool Matches(CaptureFingerprint? expected) => Complete && expected is { Complete: true }
        && Commit == expected.Commit && Exporter == expected.Exporter && ExporterVersion == expected.ExporterVersion
        && Dirty == expected.Dirty && ToolIds.All(id => Tools![id] == expected.Tools![id]);
}

public sealed record RecordedNode(string? Id, string? Role, string? Name, bool? Interactive);

public sealed record RecordedStep(string? Id, string? Key, string? Action, string? Target, string? Dialog,
    string? FocusBefore, string? FocusAfter, bool? Succeeded);

public sealed record CaptureWait(string? Condition, bool? Satisfied, int? ElapsedMilliseconds);

public sealed record FocusMeasurement(bool? PositiveControlVisible, CaptureWait? Settle);

public sealed record ScreenRecording(int SchemaVersion, string? Scenario, CaptureFingerprint? Fingerprint,
    string? TreeStatus, string? OperationStatus, RecordedNode?[]? Nodes, string?[]? RequiredNodes,
    RecordedStep?[]? Steps, CaptureWait? Wait, FocusMeasurement? FocusMeasurement)
{
    private static readonly JsonSerializerOptions Input = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowDuplicateProperties = false
    };

    public static ScreenRecording Read(Stream input)
    {
        var r = JsonSerializer.Deserialize<ScreenRecording>(input, Input);
        if (r is not { SchemaVersion: 1 })
            throw new InvalidDataException("expected recording schemaVersion 1");
        return r;
    }

    public static CaptureFingerprint? ReadFingerprint(Stream input) =>
        JsonSerializer.Deserialize<CaptureFingerprint>(input, Input);
}

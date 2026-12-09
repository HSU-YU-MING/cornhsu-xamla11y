using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace XamlA11y.Core.Recording;

// XamlAudit owns this schema. The four consumers update their byte-identical copies together.
internal static class ScreenSchema
{
    private static readonly JsonElement Schema = Load();
    private static readonly JsonElement Definitions = Schema.GetProperty("$defs");
    private static readonly JsonElement Fingerprint = Schema.GetProperty("properties").GetProperty("fingerprint");
    private static readonly ConcurrentDictionary<string, Regex> Patterns = new(StringComparer.Ordinal);

    internal static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal static JsonDocument Parse(Stream input) => JsonDocument.Parse(input, new() { AllowDuplicateProperties = false });

    internal static bool MatchesDefinition(string definition, JsonElement value) => Matches(Definitions.GetProperty(definition), value);

    internal static void CheckScreen(JsonElement screen)
    {
        if (screen.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("expected a screen object");
        foreach (var required in Schema.GetProperty("required").EnumerateArray())
            if (!screen.TryGetProperty(required.GetString()!, out _))
                throw new InvalidDataException($"missing {required.GetString()}");
        foreach (var property in Schema.GetProperty("properties").EnumerateObject())
            if (screen.TryGetProperty(property.Name, out var value) && !Matches(property.Value, value))
                throw new InvalidDataException($"invalid {property.Name}");
        foreach (var control in screen.GetProperty("controls").EnumerateArray())
            if (control.TryGetProperty("text", out var text)) CheckFontRuns(text);
    }

    internal static void CheckFingerprint(JsonElement value)
    {
        if (!Matches(Fingerprint, value)) throw new InvalidDataException("invalid expected fingerprint");
    }

    internal static void CheckUnique(IEnumerable<string> values, string field)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (values.Any(value => !seen.Add(value))) throw new InvalidDataException($"duplicate {field}");
    }

    private static JsonElement Load()
    {
        using var resource = typeof(ScreenSchema).Assembly.GetManifestResourceStream("XamlA11y.Core.screen.schema.json")!;
        using var document = JsonDocument.Parse(resource);
        return document.RootElement.Clone();
    }

    // The same keyword subset used by XamlAudit's screen reader. Unlisted properties remain extensible.
    private static bool Matches(JsonElement rule, JsonElement value)
    {
        if (rule.ValueKind == JsonValueKind.False) return false;
        if (rule.TryGetProperty("$ref", out var reference)
            && !MatchesDefinition(reference.GetString()!["#/$defs/".Length..], value)) return false;
        if (rule.TryGetProperty("const", out var constant) && !JsonElement.DeepEquals(constant, value)) return false;
        if (rule.TryGetProperty("enum", out var choices) && !choices.EnumerateArray().Any(choice => JsonElement.DeepEquals(choice, value)))
            return false;
        if (rule.TryGetProperty("oneOf", out var variants) && variants.EnumerateArray().Count(variant => Matches(variant, value)) != 1)
            return false;
        if (rule.TryGetProperty("anyOf", out var branches) && !branches.EnumerateArray().Any(branch => Matches(branch, value)))
            return false;
        if (rule.TryGetProperty("required", out var required) && (value.ValueKind != JsonValueKind.Object
            || !required.EnumerateArray().All(name => value.TryGetProperty(name.GetString()!, out _)))) return false;
        if (rule.TryGetProperty("properties", out var properties) && (value.ValueKind != JsonValueKind.Object
            || !properties.EnumerateObject().All(property => !value.TryGetProperty(property.Name, out var field)
                || Matches(property.Value, field)))) return false;
        if (!rule.TryGetProperty("type", out var type)) return true;
        return type.GetString() switch
        {
            "object" => value.ValueKind == JsonValueKind.Object,
            "array" => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() >= Limit(rule, "minItems", 0)
                && value.EnumerateArray().All(item => Matches(rule.GetProperty("items"), item)),
            "string" => value.ValueKind == JsonValueKind.String && MatchesString(rule, value.GetString()!),
            "integer" or "number" => value.ValueKind == JsonValueKind.Number
                && MatchesNumber(rule, value.GetDouble(), type.GetString() == "integer"),
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            _ => throw new InvalidOperationException("unsupported type in shared screen schema")
        };
    }

    private static bool MatchesString(JsonElement rule, string text) =>
        text.Length >= Limit(rule, "minLength", 0)
        && (!rule.TryGetProperty("pattern", out var pattern) || Patterns.GetOrAdd(pattern.GetString()!, p =>
            new Regex(p.Replace("$", @"\z", StringComparison.Ordinal), RegexOptions.CultureInvariant)).IsMatch(text));

    private static bool MatchesNumber(JsonElement rule, double value, bool integer) =>
        double.IsFinite(value) && (!integer || value == Math.Truncate(value))
        && value >= Limit(rule, "minimum", double.NegativeInfinity)
        && value > Limit(rule, "exclusiveMinimum", double.NegativeInfinity)
        && value <= Limit(rule, "maximum", double.PositiveInfinity);

    private static double Limit(JsonElement rule, string name, double fallback) =>
        rule.TryGetProperty(name, out var value) ? value.GetDouble() : fallback;

    private static void CheckFontRuns(JsonElement measurement)
    {
        var original = measurement.GetProperty("text").GetString()!;
        if (measurement.TryGetProperty("continuation", out var continuation))
            original += string.Concat(continuation.EnumerateArray().Select(line =>
                (line.GetProperty("break").GetString() switch { "CRLF" => "\r\n", "CR" => "\r", _ => "\n" })
                + line.GetProperty("text").GetString()));
        var end = 0;
        foreach (var run in measurement.GetProperty("resolvedFontRuns").EnumerateArray())
        {
            var length = run.GetProperty("utf16Length").GetDouble();
            if (length > original.Length - end) throw new InvalidDataException("invalid controls.text.resolvedFontRuns");
            end += (int)length;
            if (end < original.Length && char.IsSurrogatePair(original[end - 1], original[end]))
                throw new InvalidDataException("invalid controls.text.resolvedFontRuns");
        }
        if (end != original.Length) throw new InvalidDataException("invalid controls.text.resolvedFontRuns");
    }
}

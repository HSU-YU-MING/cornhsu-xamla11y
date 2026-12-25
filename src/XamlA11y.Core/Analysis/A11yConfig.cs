using System.Text.Json;
using System.Text.Json.Serialization;

namespace XamlA11y.Core.Analysis;

/// <summary>
/// <c>xamla11y.config.json</c>。⚠ 寫錯要 exit 2 並指出是哪一個欄位，不能靜默忽略：
/// 打錯字的設定被跳過，使用者會以為它生效了（三件套同一條規矩）。
/// </summary>
public sealed class A11yConfig
{
    public const int CurrentSchemaVersion = 1;
    public const string DefaultFileName = "xamla11y.config.json";

    /// <summary>編輯器用的 JSON schema 位址，工具不看。</summary>
    [JsonPropertyName("$schema")] public string? Schema { get; set; }

    [JsonPropertyName("schemaVersion")] public int? SchemaVersion { get; set; }

    /// <summary>相對於掃描根的路徑片段；比對不分大小寫。</summary>
    [JsonPropertyName("exclude")] public List<string>? Exclude { get; set; }

    [JsonPropertyName("minCoverage")] public double? MinCoverage { get; set; }

    /// <summary>
    /// 「把 A 當成 WPF 的 B」：<c>{ "ExtendedButton": "Button" }</c>。跟 XamlFit 的 treatAs 同一個意思，
    /// 但這裡只影響「名稱怎麼來、是不是互動元件」。鍵與值都是區域名稱（不含命名空間前綴）。
    /// </summary>
    [JsonPropertyName("treatAs")] public Dictionary<string, string>? TreatAs { get; set; }

    /// <summary>每一種 finding 的嚴重度：<c>{ "not-in-tab-order": "off", "symbol-name": "warn" }</c>。</summary>
    [JsonPropertyName("rules")] public Dictionary<string, string>? Rules { get; set; }

    /// <summary>依哪個標準：wcag22（預設）、wcag21、wcag20、en301549、en301549-v4、section508。</summary>
    [JsonPropertyName("standard")] public string? Standard { get; set; }

    /// <summary>A 或 AA（預設，連 A 一起）。</summary>
    [JsonPropertyName("level")] public string? Level { get; set; }

    /// <summary>報告的語言：en（預設）、zh-Hant。</summary>
    [JsonPropertyName("language")] public string? Language { get; set; }

    /// <summary>外部佈景在 FocusVisualStyle 關掉之後自己畫焦點（你在畫面上確認過）。</summary>
    [JsonPropertyName("themeShowsFocus")] public bool? ThemeShowsFocus { get; set; }

    public sealed record Problem(string Field, string Message)
    {
        public override string ToString() => $"{Field}: {Message}";
    }

    /// <summary>設定檔最多讀這麼多位元組。真的設定檔幾百位元組；超過就是不對的東西（或連到 /dev/zero 這種讀不完的）。</summary>
    public const int MaxBytes = 1024 * 1024;

    /// <remarks>
    /// ⚠ 讀的量有上限，而且不信 <c>FileInfo.Length</c>（裝置檔、管線的長度是 0）：最多讀 <see cref="MaxBytes"/> + 1 個位元組，讀到了就不收。
    ///   以前是 <c>File.ReadAllText</c>，PR 放一個連到 /dev/zero 的設定檔就讀不完（自動安全審查抓到的）。
    ///   位元組順序記號照 <c>ReadAllText</c> 那樣認（UTF-8 預設）。
    /// </remarks>
    public static (A11yConfig? Config, IReadOnlyList<Problem> Problems) Load(string path)
    {
        string text;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var buffer = new byte[MaxBytes + 1];
            var read = 0;
            for (int n; read < buffer.Length && (n = stream.Read(buffer, read, buffer.Length - read)) > 0;) read += n;
            if (read > MaxBytes) return (null, [new Problem(path, $"is larger than {MaxBytes / 1024 / 1024} MiB, so it was not read")]);
            using var reader = new StreamReader(new MemoryStream(buffer, 0, read), System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            text = reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return (null, [new Problem(path, $"cannot be read: {ex.Message}")]); }
        return Parse(text, path);
    }

    public static (A11yConfig? Config, IReadOnlyList<Problem> Problems) Parse(string text, string path = DefaultFileName)
    {
        A11yConfig? config;
        try
        {
            // 打錯的欄位：講人話，不要把 .NET 的型別名給使用者看
            using (var probe = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }))
                if (probe.RootElement.ValueKind == JsonValueKind.Object && probe.RootElement.EnumerateObject().Select(p => p.Name).Where(n => !Fields.Contains(n, StringComparer.Ordinal)).ToList() is { Count: > 0 } unknown)
                    return (null, [.. unknown.Select(n => new Problem(n, "is not a field; the fields are " + string.Join(", ", Fields)))]);
            config = JsonSerializer.Deserialize<A11yConfig>(text, new JsonSerializerOptions
            {
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            });
        }
        // 型別不對的：指出欄位與要什麼，不要把 .NET 的型別名給使用者看
        catch (JsonException ex) { return (null, [ex.Path is { Length: > 2 } at && ex.Message.Contains("could not be converted", StringComparison.Ordinal) ? new Problem(at[2..], "is not the right kind of value: " + Wanted(at[2..])) : new Problem(path, ex.Message)]); }
        if (config is null) return (null, [new Problem(path, "the file is empty")]);

        var problems = new List<Problem>();
        if (config.SchemaVersion is { } v && (v > CurrentSchemaVersion || v < 1))
            problems.Add(new Problem("schemaVersion", v > CurrentSchemaVersion
                ? $"{v} is newer than this tool understands ({CurrentSchemaVersion}); upgrade xamla11y"
                : "must be 1"));

        // NaN 對任何比較都是 false，範圍檢查擋不住它
        if (config.MinCoverage is { } cov && (!double.IsFinite(cov) || cov < 0 || cov > 100))
            problems.Add(new Problem("minCoverage", "must be a number between 0 and 100"));

        for (var i = 0; i < (config.Exclude?.Count ?? 0); i++)
            if (string.IsNullOrWhiteSpace(config.Exclude![i])) problems.Add(new Problem($"exclude[{i}]", "must not be empty"));

        if (config.Standard is { } standard && Analysis.Standard.ById(standard) is null) problems.Add(new Problem("standard", "must be " + StandardIds));
        if (config.Level is not (null or "A" or "AA")) problems.Add(new Problem("level", "must be A or AA"));
        if (config.Language is { } language && Report.Lang.ById(language) is null) problems.Add(new Problem("language", "must be " + Report.Lang.Ids));

        foreach (var (from, to) in config.TreatAs ?? [])
        {
            if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to) || from.Contains(':') || to.Contains(':'))
                problems.Add(new Problem($"treatAs[\"{from}\"]", "both names are local element names, without a namespace prefix"));
            else if (!Wpf.IsKnownType(to))
                problems.Add(new Problem($"treatAs[\"{from}\"]", $"'{to}' is not a WPF control this tool knows"));
        }

        foreach (var (slug, severity) in config.Rules ?? [])
        {
            if (Kinds.BySlug(slug) is null)
                problems.Add(new Problem($"rules[\"{slug}\"]", Kinds.All.Where(k => k.Check == slug || k.Group == slug).Select(k => k.Slug).ToList() is { Count: > 0 } members
                    ? $"is not one finding but several; name them instead: {string.Join(", ", members)}"
                    : $"is not a finding; they are {string.Join(", ", Kinds.All.Select(k => k.Slug))}"));
            if (ParseSeverity(severity) is null)
                problems.Add(new Problem($"rules[\"{slug}\"]", "must be off, info, warn or fail"));
        }
        return (config, problems);
    }

    private static string Wanted(string field) => field.Split('.', '[')[0] switch
    {
        "schemaVersion" or "minCoverage" => "it must be a number, without quotes",
        "themeShowsFocus" => "it must be true or false, without quotes",
        "exclude" => "it must be a list of texts",
        "treatAs" => "it must be an object: \"MyButton\": \"Button\"",
        "rules" => "it must be an object: \"not-in-tab-order\": \"off\"",
        _ => "it must be a text in quotes",
    };

    private static readonly string[] Fields = ["$schema", "schemaVersion", "exclude", "minCoverage", "treatAs", "rules", "standard", "level", "language", "themeShowsFocus"];

    public static string StandardIds => string.Join(", ", Analysis.Standard.All.Select(s => s.Id));

    public static Severity? ParseSeverity(string? s) => s switch
    {
        "off" => Severity.Off,
        "info" => Severity.Info,
        "warn" => Severity.Warn,
        "fail" => Severity.Fail,
        _ => null,
    };

    public IReadOnlyDictionary<string, Severity> Severities =>
        (Rules ?? []).Where(r => ParseSeverity(r.Value) is not null).ToDictionary(r => r.Key, r => ParseSeverity(r.Value)!.Value, StringComparer.Ordinal);
}

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using XamlA11y.Core.Analysis;

namespace XamlA11y.Core.Report;

/// <summary>已知債清單。第一次跑產生，之後只擋新增的。鍵不含行號（見 <see cref="Finding.BaselineKey"/>）。</summary>
public sealed class Baseline
{
    public const int CurrentKeyVersion = 1;

    [JsonPropertyName("keyVersion")] public int KeyVersion { get; set; } = CurrentKeyVersion;
    [JsonPropertyName("generatedOn")] public string GeneratedOn { get; set; } = "";
    [JsonPropertyName("known")] public List<string> Known { get; set; } = [];

    public static Baseline From(IEnumerable<Finding> findings, DateOnly date) => new()
    {
        GeneratedOn = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Known = [.. findings.Select(f => f.BaselineKey).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)],
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json.Options) + "\n";

    /// <summary>
    /// <c>audit --baseline</c> 最多讀這麼多位元組。跟設定檔同一個數字（<see cref="A11yConfig.MaxBytes"/>）：
    /// 另外三支（XamlKeys、XamlFit、XamlContrast）的 baseline 都整份讀、沒有上限，沒有現成的數字可以對齊。
    /// 量過（2026-12-26，語料 finding 最多的六個專案各寫一份）：一筆平均 150～211 位元組（中文的識別字跳脫成 \uXXXX，所以比字面長），
    /// 1 MiB 放得下約 5,000 筆；最多的 dnspy 1,692 筆、346 KB，是上限的三分之一。
    /// ⚠ 寫的時候超過上限，<c>--write-baseline</c> 照寫，但當場說下一次讀不進來（AuditCommand），不要等下一步才 exit 2。
    /// ⚠ 紀錄入口的 baseline 照舊走它自己的 8 MiB（<c>RecordingCommand.MaxInputBytes</c>，三個輸入同一個上限）。
    /// </summary>
    public const int MaxBytes = A11yConfig.MaxBytes;

    /// <summary>讀檔再 <see cref="Parse"/>；比 <see cref="MaxBytes"/> 大丟 <see cref="InvalidDataException"/>（呼叫端印成 exit 2）。</summary>
    public static Baseline Load(string path) =>
        Parse(SmallFile.Read(path, MaxBytes) ?? throw new InvalidDataException($"the baseline is larger than {MaxBytes / 1024 / 1024} MiB, so it was not read"));

    public static Baseline Parse(string json)
    {
        // 新版多了欄位的檔案：先說「太新了」，不要丟「不認得的欄位」
        using (var probe = JsonDocument.Parse(json))
            if (probe.RootElement.ValueKind == JsonValueKind.Object && probe.RootElement.TryGetProperty("keyVersion", out var kv) && kv.ValueKind == JsonValueKind.Number
                && kv.TryGetInt32(out var version) && version > CurrentKeyVersion)
                throw new InvalidDataException($"baseline keyVersion {version} is newer than this tool understands ({CurrentKeyVersion}); upgrade xamla11y");
        var b = JsonSerializer.Deserialize<Baseline>(json, new JsonSerializerOptions { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow })
                ?? throw new InvalidDataException("the baseline file is empty");
        if (b.Known is null || b.Known.Any(k => k is null)) throw new InvalidDataException("\"known\" must be a list of keys");
        if (b.KeyVersion < 1) throw new InvalidDataException($"baseline keyVersion {b.KeyVersion} is not valid");
        return b;
    }

    /// <summary>
    /// 只拿掉不存在的，不加新的。<paramref name="keep"/>（種類、檔案、元素）說要留的照留：
    /// 沒看到不等於修好 —— 關掉的種類、讀不懂或排除的檔案、變成「不知道」的。
    /// </summary>
    public Baseline Prune(IReadOnlyList<Finding> findings, DateOnly date, Func<string, string, string, bool> keep)
    {
        var present = findings.Select(f => f.BaselineKey).ToHashSet(StringComparer.Ordinal);
        return new Baseline
        {
            GeneratedOn = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Known = [.. Known.Where(k => present.Contains(k) || keep(Part(k, 0).TrimEnd('~'), Part(k, 1), Part(k, 2)))],
        };
    }

    /// <summary>每一把鍵的第二段（檔名，紀錄入口是 <c>recording:…</c>），跳脫的還原。</summary>
    public IEnumerable<string> Scopes => Known.Select(k => Part(k, 1));

    /// <summary>鍵的第幾段（種類、檔名、元素），跳脫的還原。</summary>
    private static string Part(string key, int index)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0, part = 0; i < key.Length; i++)
        {
            if (key[i] == '|') { if (++part > index) break; continue; }
            if (key[i] == '\\' && i + 1 < key.Length) i++;
            if (part == index) sb.Append(key[i]);
        }
        return sb.ToString();
    }

    /// <summary>(新的, 已知的, baseline 裡已經不存在的)。</summary>
    public (IReadOnlyList<Finding> New, int Known, int Stale) Split(IReadOnlyList<Finding> findings)
    {
        var known = new HashSet<string>(Known, StringComparer.Ordinal);
        var fresh = findings.Where(f => !known.Contains(f.BaselineKey)).ToList();
        var present = findings.Select(f => f.BaselineKey).ToHashSet(StringComparer.Ordinal);
        return (fresh, findings.Count - fresh.Count, known.Count(k => !present.Contains(k)));
    }
}

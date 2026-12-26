namespace XamlA11y.Core.Analysis;

/// <summary>
/// 讀一個應該很小的輸入檔（設定檔、audit 的 baseline），讀的量有上限。
/// ⚠ 不信 <c>FileInfo.Length</c>（裝置檔、管線的長度是 0）：最多讀上限 + 1 個位元組，讀到了就不收。
///   以前是 <c>File.ReadAllText</c>，連到 /dev/zero 就讀不完、行程死掉（自動安全審查；資安掃描 F103）。
/// 位元組順序記號照 <c>ReadAllText</c> 那樣認（UTF-8 預設）。打不開的照樣丟 IOException／UnauthorizedAccessException。
/// </summary>
internal static class SmallFile
{
    /// <summary>檔案的文字；比 <paramref name="maxBytes"/> 大回 null。</summary>
    public static string? Read(string path, int maxBytes)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var buffer = new byte[maxBytes + 1];
        var read = 0;
        for (int n; read < buffer.Length && (n = stream.Read(buffer, read, buffer.Length - read)) > 0;) read += n;
        if (read > maxBytes) return null;
        using var reader = new StreamReader(new MemoryStream(buffer, 0, read), System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}

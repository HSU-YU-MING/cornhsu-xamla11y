using System.Globalization;

namespace XamlA11y.Core.Report;

/// <summary>報告上的「這是誰的、什麼時候的」。不寫完整路徑：報告會拿給別人看。</summary>
/// <param name="Name">專案（資料夾）的名字，或使用者給的標題。</param>
public sealed record ReportInfo(string Name, DateOnly Date, string? Commit = null)
{
    public string DateText => Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static ReportInfo For(string root, string? title)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var name = Path.GetFileName(full);
        // 「src」看不出是誰的：帶上一層
        if (name.ToLowerInvariant() is "src" or "source" or "sources" or "app" or "code" or "wpf" && Path.GetFileName(Path.GetDirectoryName(full)) is { Length: > 0 } parent) name = parent + "/" + name;
        return new ReportInfo(string.IsNullOrWhiteSpace(title) ? name.Length > 0 ? name : full : title.Trim(), DateOnly.FromDateTime(DateTime.Now), CommitOf(full));
    }

    /// <summary>
    /// 目前的 commit（前七碼）。只讀 .git 裡的檔案，不執行 git；讀不到就不寫。
    /// 掃的可能是別人給的資料夾：網路路徑不碰（會替他連線、送出帳號），連結一律不跟（符號連結可以指到網路或外面），
    /// ref 只認 refs/ 底下的名字，只讀一小段。
    /// </summary>
    private static string? CommitOf(string folder) => HeadLine(folder) is { } line ? Short(line) : null;

    /// <summary>
    /// 跟報告上那個 commit 同一條路讀（只讀 .git 裡的檔案，不執行 git、不碰網路路徑、不跟連結），回完整的 SHA（40 或 64 個十六進位字）。
    /// 讀不到、或讀到的不是完整的 SHA 回 null。
    /// ⚠ 給 <c>uiaoracle export-screen</c> 用：它以前自己跑 <c>git -C &lt;別人的資料夾&gt; rev-parse HEAD</c>，而 git 會照著那個資料夾的
    ///   <c>.git</c> 檔、<c>commondir</c>、<c>core.worktree</c> 去看一個網路路徑 —— 替使用者連線、送出帳號（自動安全審查抓到的）。
    /// </summary>
    public static string? FullCommitOf(string folder)
    {
        if (HeadLine(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))) is not { } line) return null;
        var sha = line.Split(' ', 2)[0].Trim();
        return sha.Length is 40 or 64 && sha.All(char.IsAsciiHexDigit) ? sha.ToLowerInvariant() : null;
    }

    /// <summary>HEAD 指到的那一行：分離的 HEAD 是 SHA 本身，分支是 loose ref 的內容或 packed-refs 的那一行（SHA 在最前面）。</summary>
    private static string? HeadLine(string folder)
    {
        try
        {
            for (var dir = new DirectoryInfo(folder); dir is not null; dir = dir.Parent)
            {
                var git = Path.Combine(dir.FullName, ".git");
                // 先看是不是連結（不會跟過去），再看有沒有這個檔案
                if (IsLink(git)) return null;
                if (File.Exists(git))
                {
                    if (Read(git) is not { } link || !link.StartsWith("gitdir:", StringComparison.Ordinal)) return null;
                    git = Local(dir.FullName, link["gitdir:".Length..].Trim());
                    if (git.Length == 0) return null;
                }
                if (!Directory.Exists(git)) continue;
                if (Inside(git, "HEAD") is not { } headFile || Read(headFile) is not { } head) return null;
                if (!head.StartsWith("ref: ", StringComparison.Ordinal)) return head;
                var name = head["ref: ".Length..].Trim();
                if (!name.StartsWith("refs/", StringComparison.Ordinal) || name.Contains("..", StringComparison.Ordinal) || !name.All(c => char.IsLetterOrDigit(c) || c is '/' or '-' or '_' or '.' or '+' or '#')) return null;
                // worktree 的分支在主要的那一份裡
                var common = Inside(git, "commondir") is { } file && Read(file) is { } path ? Local(git, path) : git;
                foreach (var at in ((string[])[git, common]).Where(x => x.Length > 0))
                {
                    if (Inside(at, name) is { } loose) return Read(loose);
                    if (Inside(at, "packed-refs") is { } packed && new FileInfo(packed).Length < 20_000_000 && File.ReadLines(packed).FirstOrDefault(l => l.EndsWith(" " + name, StringComparison.Ordinal)) is { } line) return line;
                }
                return null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        return null;
    }

    private static bool IsLink(string path) => new FileInfo(path).LinkTarget is not null;

    /// <summary>資料夾裡的檔案：一段一段看，中間有連結、沒有這個檔案都回 null。</summary>
    internal static string? Inside(string folder, string relative)
    {
        var path = folder;
        foreach (var part in relative.Split('/'))
        {
            path = Path.Combine(path, part);
            if (IsLink(path)) return null;
        }
        return File.Exists(path) ? path : null;
    }

    /// <summary>gitdir、commondir 指到的資料夾。網路路徑、路上有連結的（跟出發點共同的那一段是使用者自己選的，不看）回空字串。</summary>
    internal static string Local(string from, string path)
    {
        if (path.Length == 0 || IsNetworkOrDevice(path)) return "";
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(from, path)));
        // 組合之後再看一次：\/server 這種混著寫的，GetFullPath 之後才變成 \\server
        if (IsNetworkOrDevice(full) && !IsNetworkOrDevice(from)) return "";
        // 從上往下看：上面的是連結，下面的就不能碰
        var parts = new Stack<DirectoryInfo>();
        for (var d = new DirectoryInfo(full); d is not null; d = d.Parent) parts.Push(d);
        foreach (var d in parts)
            if (!IsUnder(from, d.FullName) && d.LinkTarget is not null) return "";
        return full;

        static bool IsUnder(string child, string parent)
        {
            var p = Path.TrimEndingDirectorySeparator(parent);
            return child.StartsWith(p, StringComparison.OrdinalIgnoreCase) && (child.Length == p.Length || p.EndsWith(Path.DirectorySeparatorChar) || child[p.Length] == Path.DirectorySeparatorChar);
        }
    }

    /// <summary>
    /// 網路或裝置路徑：開頭是分隔符，第二個字也是分隔符或 `?`。`\\server\share`、`//server`，也包括
    /// `\\?\UNC\server\share`、`\??\UNC\server\share`（NT 的物件路徑，.NET 原樣交給系統）與 `\\.\` 裝置路徑。
    /// ⚠ 只看「開頭兩個都是分隔符」會被 `\??\UNC\…` 繞過去（第二個字是 ?），然後替使用者連到別人的伺服器、送出帳號。
    /// 分隔符兩種都算（Windows 兩種都認）；在 Linux 上這樣擋只會多擋，不會漏。
    /// </summary>
    internal static bool IsNetworkOrDevice(string path) =>
        path.Length >= 2 && (path[0] is '\\' or '/') && (path[1] is '\\' or '/' or '?');

    private static string? Read(string file)
    {
        if (IsLink(file)) return null;
        using var stream = File.OpenRead(file);
        var buffer = new byte[4096];
        var n = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return System.Text.Encoding.UTF8.GetString(buffer, 0, n).Trim();
    }

    private static string? Short(string sha) => sha.Length >= 7 && sha[..7].All(char.IsAsciiHexDigit) ? sha[..7] : null;
}

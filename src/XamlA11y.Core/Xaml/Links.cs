namespace XamlA11y.Core.Xaml;

/// <summary>
/// 路上有沒有連結（符號連結、junction）。指令列給的路徑、baseline 的鍵、輸出位置，去碰之前都先問這裡。
/// ⚠ 一律**由外往內**查：先查上層、最後才查自己。上層是連結的話，底下那幾段連看都不能看 ——
///   看一眼（<c>File.Exists</c>、列目錄）就已經照著連結走過去了，連到 <c>\\host\share</c> 時那一下就送出帳號。
/// ⚠ 讀不出來的那一層（權限、I/O 錯誤）當成連結：不確定就不進去。
/// ⚠ 只看 <c>LinkTarget</c>：OneDrive 的資料夾也帶 ReparsePoint 屬性，那不是連結（`XamlFiles.IsFileLink` 同一條）。
/// 跟 XamlContrast 的 <c>PaletteDetector.LinkOnTheWayToFile</c> 同一套範圍（四件套站在同一個位子）。
/// </summary>
public static class Links
{
    /// <summary>
    /// 從 <paramref name="from"/>（目前目錄）到 <paramref name="path"/> 這一路，第一個是連結的那一段；都不是回 null。
    /// 範圍：兩者共同上層**以下**那幾段（共同上層以上是跑的人自己站的地方），含 <paramref name="path"/> 自己。
    /// 不查磁碟根目錄；macOS 也不查根目錄底下那一層（<c>/tmp</c>、<c>/var</c> 本身是系統的連結，路徑退到 <c>/</c> 時會碰到）。
    /// </summary>
    public static string? OnTheWay(string from, string path)
    {
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var stop = CommonAncestor(Path.TrimEndingDirectorySeparator(Path.GetFullPath(from)), full, comparison);
        var fsRoot = Path.GetPathRoot(full);
        var chain = new List<string>();
        for (var p = full; p is not null; p = Path.GetDirectoryName(p))
        {
            if (stop is not null && string.Equals(p, stop, comparison)) break;
            if (string.Equals(p, fsRoot, comparison)) break;
            if (OperatingSystem.IsMacOS() && !string.Equals(p, full, comparison)
                && string.Equals(Path.GetDirectoryName(p), fsRoot, comparison)) break;
            chain.Add(p);
        }
        for (var i = chain.Count - 1; i >= 0; i--)
            if (IsLink(chain[i])) return chain[i];
        return null;
    }

    /// <summary>
    /// <paramref name="folder"/> 底下的相對路徑：由外往內一段一段看，有一段是連結（或讀不出來）、
    /// 或最後沒有這個檔，都回 null；不然回完整路徑。<paramref name="folder"/> 自己不看（那是跑的人給的）。
    /// ⚠ 碰磁碟之前先驗形狀：有根的、有一段是空的、<c>.</c>、<c>..</c>、帶根，或（Windows）含 <c>:</c> 的一律 null。
    /// ⚠ Windows 上反斜線也是分隔符：只切 '/' 的話 <c>sub\link\M.xaml</c> 被當成一段，中間那個連結沒人查，
    ///   最後的 File.Exists 就穿過它（指到網路分享時會連出去；自動安全審查第二輪）。
    /// </summary>
    public static string? Inside(string folder, string relative)
    {
        if (relative.Length == 0 || Path.IsPathRooted(relative)) return null;
        var parts = OperatingSystem.IsWindows() ? relative.Split('/', '\\') : relative.Split('/');
        if (parts.Any(part => part is "" or "." or ".." || Path.IsPathRooted(part) || OperatingSystem.IsWindows() && part.Contains(':'))) return null;
        var path = folder;
        foreach (var part in parts)
        {
            path = Path.Combine(path, part);
            if (IsLink(path)) return null;
        }
        try { return File.Exists(path) ? path : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>這一段是連結（含指不到東西的）；讀不出來也算。不存在的不算。</summary>
    public static bool IsLink(string path)
    {
        // ⚠ 不先問 Directory.Exists：Linux 上那是 stat，會照著連結走過去。FileInfo 的 LinkTarget 只讀連結本身，資料夾也讀得到
        try { return new FileInfo(path).LinkTarget is not null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { return true; }
    }

    /// <summary>兩個完整路徑逐段比對的共同上層；連根都不同（另一顆磁碟）時 null。</summary>
    private static string? CommonAncestor(string a, string b, StringComparison comparison)
    {
        for (var dir = a; dir is not null; dir = Path.GetDirectoryName(dir))
            if (string.Equals(b, dir, comparison) || b.StartsWith(Path.TrimEndingDirectorySeparator(dir) + Path.DirectorySeparatorChar, comparison))
                return dir;
        return null;
    }
}

using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Cli;

/// <summary>
/// 要看哪裡：資料夾、專案檔（看它的資料夾）、單一 .xaml（看它的專案，只報這個檔 —— 樣式與資源在別的檔案裡，只讀一個檔會判錯）。
/// </summary>
internal static class Target
{
    /// <summary>把 Root 換成資料夾；不對回傳錯在哪。</summary>
    public static string? Resolve(Options o)
    {
        // ⚠ 掃描根本身是連結的不跟：底下的資料夾一律不進連結（XamlFiles.Enumerate），只有根這一層以前沒擋 ——
        //   工作流程設 root: src/App，PR 把 src/App 換成連到 repo 外面的連結，掃的就是外面（自動安全審查抓到的）。
        //   只看 LinkTarget（OneDrive 的資料夾也有 ReparsePoint 屬性，那不是連結）。
        // ⚠ 給的是專案檔或 .xaml 的時候 Root 是推出來的，所以查的是**使用者給的那個路徑**這一路（目前目錄以下、由外往內，
        //   最後才是檔案自己；自動安全審查第二輪）。要在 Directory.Exists／File.Exists 之前查：那兩個已經是照著連結去看了。
        //   推出來的 Root 一定是這個路徑自己或它的上層，所以這一路已經涵蓋它；比共同上層還高的那幾層是跑的人自己站的地方。
        if (LinkOnTheWay(o.Root) is { } given) return given;
        if (Directory.Exists(o.Root))
            return IsLink(o.Root!) ? $"the folder to check is a symbolic link, which is not followed: {o.Root}" : null;
        if (!File.Exists(o.Root)) return $"not a folder, project or XAML file: {o.Root}";
        return FromFile(o);
    }

    /// <summary>目前目錄到這個路徑這一路上有連結：回那一句話；沒有回 null。路徑本身不合法的交給後面去講。</summary>
    private static string? LinkOnTheWay(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        try
        {
            return Links.OnTheWay(Directory.GetCurrentDirectory(), path) is { } link
                ? $"the path to check goes through a symbolic link or junction, which is not followed: {link}"
                : null;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException or IOException) { return null; }
    }

    private static string? FromFile(Options o)
    {
        var full = Path.GetFullPath(o.Root!);
        switch (Path.GetExtension(full).ToLowerInvariant())
        {
            case ".csproj" or ".vbproj" or ".sln" or ".slnx":
                o.Root = Path.GetDirectoryName(full)!;
                return null;
            // .axaml 一樣收：它是 Avalonia 的副檔名，這支讀 WPF，但「不是 XAML 檔」是錯的答案 ——
            // 收下來讓稽核自己說「這是 Avalonia，我不讀」，那才分得出指錯檔與框架不支援
            case ".xaml" or ".axaml":
                o.Only.Add(full);
                o.Root = ProjectFolder(Path.GetDirectoryName(full)!);
                return null;
            default: return $"not a folder, project or XAML file: {o.Root}";
        }
    }

    private static bool IsLink(string dir)
    {
        try { return new DirectoryInfo(dir).LinkTarget is not null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>往上最近一個有專案檔的資料夾；沒有就是它自己。</summary>
    private static string ProjectFolder(string folder)
    {
        try
        {
            for (var dir = new DirectoryInfo(folder); dir is not null; dir = dir.Parent)
                if (dir.EnumerateFiles("*.csproj").Any() || dir.EnumerateFiles("*.vbproj").Any()) return dir.FullName;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return folder;
    }

    /// <summary>--only 對到哪些檔案（專案裡的相對路徑）。</summary>
    public static (IReadOnlySet<string> Files, string? Missing) Files(Options o, Project project)
    {
        var all = project.Docs.Select(d => d.File).Concat(project.ParseErrors).Concat(project.Foreign.Select(f => f.File)).ToList();
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var only in o.Only)
        {
            var rel = XamlFiles.Relative(o.Root!, Path.TrimEndingDirectorySeparator(Path.GetFullPath(only)));
            var here = all.Where(f => string.Equals(f, rel, StringComparison.OrdinalIgnoreCase) || rel == "." || f.StartsWith(rel + "/", StringComparison.OrdinalIgnoreCase)).ToList();
            if (here.Count == 0) return (found, $"--only {only}: no XAML file of {o.Root} is there");
            found.UnionWith(here);
        }
        return (found, null);
    }
}

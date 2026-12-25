namespace XamlA11y.Cli;

/// <summary>
/// 寫檔的唯一一條路：先寫到同一個資料夾的暫存檔，再換上去（<see cref="File.Move(string, string, bool)"/>）。
/// ⚠ 不要改回 <c>File.WriteAllText</c>：它照著連結寫。報告、baseline、自動修的檔常常寫在別人的 checkout 裡，
///   而 PR 可以在那個位置放一個連結（<c>a11y-baseline.json -> ~/.bashrc</c>），寫進去的就是連結指的那個檔（自動安全審查抓到的）。
///   換上去的做法換掉的是連結本身，不會跟過去 —— 跟 <c>RecordingCommand.Write</c> 同一個做法。
/// ⚠ 不替使用者建目錄：Git Bash 下的 /tmp/x 會在目前磁碟的根目錄建出目錄樹（XamlFit 踩坑 46）。資料夾不在就是 IOException。
/// </summary>
internal static class Output
{
    public static void Write(string path, byte[] bytes)
    {
        var destination = Path.GetFullPath(path);
        var temp = Path.Combine(Path.GetDirectoryName(destination)!, $".xamla11y-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) file.Write(bytes);
            File.Move(temp, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}

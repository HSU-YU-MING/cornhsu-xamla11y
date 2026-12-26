using XamlA11y.Core.Xaml;

namespace XamlA11y.Cli;

/// <summary>
/// 寫檔的唯一一條路：先寫到同一個資料夾的暫存檔，再換上去（<see cref="File.Move(string, string, bool)"/>）。
/// ⚠ 不要改回 <c>File.WriteAllText</c>：它照著連結寫。報告、baseline、自動修的檔常常寫在別人的 checkout 裡，
///   而 PR 可以在那個位置放一個連結（<c>a11y-baseline.json -> ~/.bashrc</c>），寫進去的就是連結指的那個檔（自動安全審查抓到的）。
///   換上去的做法換掉的是連結本身，不會跟過去。紀錄入口（<c>RecordingCommand.Write</c>）也走這裡（資安掃描 F102 之後）。
/// ⚠ 不替使用者建目錄：Git Bash 下的 /tmp/x 會在目前磁碟的根目錄建出目錄樹（XamlFit 踩坑 46）。資料夾不在就是 IOException。
/// ⚠ 換上去只換得掉最後那一段。目的地的**資料夾**是連結（PR 把 <c>reports/</c> 換成連到別處的連結）的話，暫存檔與換上去的檔
///   都落在連結指的地方 —— 所以建暫存檔之前，目前目錄到目的地資料夾那一路由外往內查一次（<see cref="Links.OnTheWay"/>），
///   有連結就不寫（自動安全審查第二輪）。目錄外面的系統連結（macOS 的 <c>/tmp</c>）照 XamlContrast 的範圍不算。
/// </summary>
internal static class Output
{
    public static void Write(string path, byte[] bytes)
    {
        var destination = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(destination)!;
        if (Links.OnTheWay(Directory.GetCurrentDirectory(), folder) is { } link)
            throw new IOException($"{link} is a symbolic link or junction; files are not written through links");
        var temp = Path.Combine(folder, $".xamla11y-{Guid.NewGuid():N}.tmp");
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

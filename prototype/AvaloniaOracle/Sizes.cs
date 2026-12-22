// 第三輪：點擊目標大小（WCAG 2.5.8）。問的是「明寫的 Width／Height 會不會被 FluentTheme 撞大」——
// WinUI 第八輪量到 CheckBox 寫 20 寬排出來是 120（主題的 MinWidth Setter），照 XAML 的數字報就是假紅燈。
// Avalonia 的答案要自己量，不能從 WPF 或 WinUI 抄。
//
// 輸出（凍在 facts/avalonia-sizes.txt，`--sizes facts/avalonia-sizes.txt` 逐列比）：
//   size|<探針>|<寬>x<高>        版面排完之後的 Bounds（DIP），四捨五入到 0.1
//   error|<探針>|<例外>          探針寫錯 —— 不是量到的答案
//   absent|<探針>                載入了但找不到那個元素
// 每一種型別四支：
//   Sz_<型別>      Width="20" Height="20"
//   SzBare_<型別>  什麼都不設（平台預設；只是參考，規則不判沒設大小的）
//   SzMin_<型別>   20x20 再加 MinWidth="32" MinHeight="26"（本地值贏不贏過主題的下限）
//   SzGrid_<型別>  20x20 放在 10x10 的 Grid 格子裡（格子卡不卡得住）
// ⚠ 每一支都 HorizontalAlignment="Left" VerticalAlignment="Top"：不設的話 StackPanel 會把沒寫寬的撐滿，
//   量到的是面板的寬，不是控制項的。
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;

internal static class Sizes
{
    /// <summary>(型別, 內容屬性)。內容是一個字，跟語料上最小的那種按鈕同一個形狀。</summary>
    private static readonly (string Type, string Extra)[] Types =
    [
        ("Button", "Content=\"A\""),
        ("ToggleButton", "Content=\"A\""),
        ("RepeatButton", "Content=\"A\""),
        ("CheckBox", "Content=\"A\""),
        ("RadioButton", "Content=\"A\""),
        ("ComboBox", ""),
        ("TextBox", ""),
        ("ToggleSwitch", ""),
        ("Slider", ""),
        ("NumericUpDown", ""),
        ("AutoCompleteBox", ""),
        ("CalendarDatePicker", ""),
        ("SplitButton", "Content=\"A\""),
        ("DropDownButton", "Content=\"A\""),
        ("HyperlinkButton", "Content=\"A\""),
    ];

    private const string Corner = "HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"";

    public static IEnumerable<(string Id, string Xaml)> All()
    {
        foreach (var (t, extra) in Types)
        {
            yield return ($"Sz_{t}", $"<{t} Name=\"Sz_{t}\" {extra} Width=\"20\" Height=\"20\" {Corner}/>");
            yield return ($"SzBare_{t}", $"<{t} Name=\"SzBare_{t}\" {extra} {Corner}/>");
            yield return ($"SzMin_{t}", $"<{t} Name=\"SzMin_{t}\" {extra} Width=\"20\" Height=\"20\" MinWidth=\"32\" MinHeight=\"26\" {Corner}/>");
            yield return ($"SzGrid_{t}",
                $"<Grid ColumnDefinitions=\"10\" RowDefinitions=\"10\" {Corner}><{t} Name=\"SzGrid_{t}\" {extra} Width=\"20\" Height=\"20\" {Corner}/></Grid>");
        }
    }

    public static int Run(bool check, string? factsPath)
    {
        var all = All().ToList();
        var lines = new List<string> { $"# Avalonia {typeof(Application).Assembly.GetName().Version}, {OracleApp.ThemeName}, headless; size probes {all.Count}" };
        var panel = new StackPanel { Spacing = 8 };
        var roots = new List<(string Id, Control? Root, string? Error)>();
        foreach (var (id, xaml) in all)
        {
            try
            {
                var root = AvaloniaRuntimeXamlLoader.Parse<Control>(Wrap(xaml));
                panel.Children.Add(root);
                roots.Add((id, root, null));
            }
            catch (Exception e) { roots.Add((id, null, e.GetType().Name + ": " + e.Message.Replace('\r', ' ').Replace('\n', ' '))); }
        }
        var w = new Window { Width = 1200, Height = 8000, Content = new ScrollViewer { Content = panel } };
        w.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        foreach (var (id, root, error) in roots)
        {
            if (error is not null) { lines.Add($"error|{id}|{error}"); continue; }
            var target = root!.Name == id ? root : root.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == id);
            if (target is null) { lines.Add($"absent|{id}"); continue; }
            var b = target.Bounds;
            lines.Add($"size|{id}|{F(b.Width)}x{F(b.Height)}");
        }
        w.Close();

        foreach (var l in lines) Console.WriteLine(l);
        if (factsPath is null) return 0;
        if (!check) { File.WriteAllLines(factsPath, lines); Console.Error.WriteLine($"wrote {factsPath}"); return 0; }
        var frozen = File.ReadAllLines(factsPath).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
        var now = lines.Where(l => !l.StartsWith('#')).ToList();
        var missing = frozen.Except(now).ToList();
        var extra2 = now.Except(frozen).ToList();
        foreach (var m in missing) Console.Error.WriteLine("frozen only:   " + m);
        foreach (var x in extra2) Console.Error.WriteLine("measured only: " + x);
        Console.Error.WriteLine(missing.Count + extra2.Count == 0 ? $"sizes: {now.Count} lines, all match" : $"sizes: {missing.Count + extra2.Count} difference(s)");
        return missing.Count + extra2.Count == 0 ? 0 : 1;
    }

    private static string F(double d) => Math.Round(d, 1).ToString("0.#", CultureInfo.InvariantCulture);

    private static string Wrap(string body)
    {
        var start = body.IndexOf('<') + 1;
        var end = body.IndexOfAny([' ', '/', '>'], start);
        return body.Insert(end, " xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"");
    }
}

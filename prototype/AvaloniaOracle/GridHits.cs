// 診斷用（--grid-hits，不進凍結表）：明寫的大小比 10 寬的 Grid 格子大的時候，
// 沿著寬度每 1 DIP 打一次 hit test，數最上面那個元素是不是它（或它的子孫）。
// SzGrid_* 量到「排出來跟沒有格子一樣大」，這裡回答「格子外面那一段點不點得到」。
// WPF 與 WinUI 都量到點不到（版面裁切），所以 Avalonia 不套 Slot 的理由要靠這一支撐。
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

internal static class GridHits
{
    public static int Run()
    {
        (string Id, Control Element)[] cases =
        [
            ("H_Button30", new Button { Width = 30, Height = 30, HorizontalAlignment = HorizontalAlignment.Left }),
            ("H_CheckBox20", new CheckBox { Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Left }),
            ("H_ButtonNoSize", new Button { Content = "wide text here", Height = 30, HorizontalAlignment = HorizontalAlignment.Left }),
        ];
        var panel = new StackPanel { Spacing = 8 };
        foreach (var (_, e) in cases)
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("10,200"), HorizontalAlignment = HorizontalAlignment.Left };
            grid.Children.Add(e);
            panel.Children.Add(grid);
        }
        var w = new Window { Width = 600, Height = 400, Content = panel };
        w.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Console.WriteLine($"# Avalonia {typeof(Application).Assembly.GetName().Version}, {OracleApp.ThemeName}, headless; grid hits");
        foreach (var (id, e) in cases)
        {
            var origin = e.TranslatePoint(new Point(0, 0), w) ?? default;
            var hits = 0;
            var total = (int)Math.Ceiling(e.Bounds.Width);
            for (var d = 0.5; d < e.Bounds.Width; d += 1)
            {
                var top = w.InputHitTest(new Point(origin.X + d, origin.Y + e.Bounds.Height / 2)) as Visual;
                for (var x = top; x is not null; x = x.GetVisualParent())
                    if (x == e) { hits++; break; }
            }
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{id}|cell=10|actual={e.Bounds.Width:0.#}x{e.Bounds.Height:0.#}|hit={hits}of{total}|clip={e.ClipToBounds}"));
        }
        w.Close();
        return 0;
    }
}

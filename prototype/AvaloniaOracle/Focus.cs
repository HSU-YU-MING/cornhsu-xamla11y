// 第六輪：焦點看得見（focus-not-visible）要的事實。
// 問的是：**用鍵盤把焦點移進來，畫面上有沒有東西變**。WPF 與 WinUI 各自量過，答案不一樣（WPF 換範本就沒了、
// WinUI 換範本照樣有系統焦點框），所以 Avalonia 也要自己量。
//
// 量法（跟 WinUiOracle 第十輪同一套，坑 132 的兩個錯一開始就避開）：
//   - 每一支探針包在自己的 Border（Padding=10，名字是 cell_<探針>）裡，只比那一格的像素 —— 整張圖的大小不會變，
//     焦點框畫到格子外面也只是格子外面的事。
//   - 焦點先放在最上面那顆 Fc_Neutral 上拍一張，再用 Focus(NavigationMethod.Tab) 把焦點移進探針拍第二張。
//     NavigationMethod.Tab 就是 Tab 鍵走的那條路（:focus-visible 與焦點框只在鍵盤導覽時出現）；
//     另外有一支 Fc_TabPressed 是真的按 Tab 走進去的，跟 Fc_Button 對照兩條路畫出來一樣。
//   - 焦點沒落在探針（或它裡面）上的寫 nofocus，不是 none —— 「沒畫」跟「根本沒聚焦」是兩件事。
//   - 一格裡任一色版差超過 24 的像素數：0 → none、1～49 → trace、≥100 → visible，中間的照數字印（faint=N）。
//     **凍的是類別不是數字**：數字跟著字型渲染動，類別不會。
//   - 正向對照：Fc_Button（預設按鈕）一定要是 visible，不然這一輪什麼都沒量到（exit 2）。
//   - AVALONIA_ORACLE_DUMP=<資料夾> 會把每一格前後兩張存成 PNG —— 數字看起來合理不代表拍對了地方，要看圖。
//
// 輸出（凍在 facts/avalonia-focus.txt，`--focus facts/avalonia-focus.txt` 逐列比）：
//   focus|<探針>|visible|none|trace|faint=N|nofocus
//   error|<探針>|<例外>
//
// 量到的（2026-12-22，Avalonia 12.2.2）：
//   - 預設：每一種都看得見 —— **連寫了 Focusable="True" 的 Border、Grid、TextBlock、UserControl、ContentControl、
//     自己的 TemplatedControl 也看得見**（FluentTheme 設 AdornerLayer.DefaultFocusAdorner，誰聚焦就畫在誰外面）。
//     WPF 與 WinUI 的自訂控制項預設都看不見，這一點三個框架不一樣。
//   - 換範本（Template=）、換 Theme：**照樣看得見**（焦點框畫在控制項外面，不在範本裡）—— 跟 WinUI 一樣、跟 WPF 相反。
//   - FocusAdorner="{x:Null}"（本地或樣式）：Button 家族、CheckBox、RadioButton、ToggleSwitch、Slider、SelectableTextBlock、
//     ListBoxItem、Border、Grid、TextBlock、ContentControl、UserControl、自己的 TemplatedControl 都**一個像素都不變**。
//   - 同上，但 TextBox、ComboBox、NumericUpDown **還是看得見**（自己的框線會變色）；ListBox 看得見是因為焦點在項目上。
//   - FocusAdorner 是 FocusAdornerTemplate、框線透明 → 看不見；紅色 → 看得見。
//   - **FocusAdorner 不會往下傳**：寫在外層 StackPanel 上，裡面的 Button 照樣看得見。
//   - 關掉之後用 :focus-visible 樣式自己畫 → 看得見（所以這種樣式在的時候規則不能報）。
//   - AdornerLayer.DefaultFocusAdorner="{x:Null}" 在 XAML 裡**載入不了**（只收綁定），不是一種寫得出來的關法。
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;

internal static class Focus
{
    private const string Ns = " xmlns:o=\"using:Oracle\"";

    private const string NoAdornerStyle = "<Button.Styles><Style Selector=\"Button\"><Setter Property=\"FocusAdorner\" Value=\"{x:Null}\"/></Style></Button.Styles>";

    private const string FlatTemplate =
        "<Button.Template><ControlTemplate><Border Background=\"LightGray\" Padding=\"4\"><ContentPresenter Content=\"{TemplateBinding Content}\"/></Border></ControlTemplate></Button.Template>";

    public static readonly (string Id, string Xaml)[] Probes =
    [
        // ── 預設 ──
        ("Fc_Button", "<Button Name=\"Fc_Button\" Content=\"button\"/>"),
        // 真的按 Tab 從 Fc_Button 走進來（緊接在它後面，順序不要動）
        ("Fc_TabPressed", "<Button Name=\"Fc_TabPressed\" Content=\"reached by a real Tab\"/>"),
        ("Fc_RepeatButton", "<RepeatButton Name=\"Fc_RepeatButton\" Content=\"repeat\"/>"),
        ("Fc_ToggleButton", "<ToggleButton Name=\"Fc_ToggleButton\" Content=\"toggle\"/>"),
        ("Fc_CheckBox", "<CheckBox Name=\"Fc_CheckBox\" Content=\"check\"/>"),
        ("Fc_RadioButton", "<RadioButton Name=\"Fc_RadioButton\" GroupName=\"fc\" Content=\"radio\"/>"),
        ("Fc_ToggleSwitch", "<ToggleSwitch Name=\"Fc_ToggleSwitch\" Content=\"switch\"/>"),
        ("Fc_HyperlinkButton", "<HyperlinkButton Name=\"Fc_HyperlinkButton\" Content=\"link\"/>"),
        ("Fc_SplitButton", "<SplitButton Name=\"Fc_SplitButton\" Content=\"split\"/>"),
        ("Fc_DropDownButton", "<DropDownButton Name=\"Fc_DropDownButton\" Content=\"drop\"/>"),
        ("Fc_TextBox", "<TextBox Name=\"Fc_TextBox\" Width=\"160\"/>"),
        ("Fc_ComboBox", "<ComboBox Name=\"Fc_ComboBox\" Width=\"160\"><ComboBoxItem Content=\"one\"/></ComboBox>"),
        ("Fc_Slider", "<Slider Name=\"Fc_Slider\" Width=\"160\"/>"),
        ("Fc_SelectableTextBlock", "<SelectableTextBlock Name=\"Fc_SelectableTextBlock\" Text=\"selectable\"/>"),
        ("Fc_NumericUpDown", "<NumericUpDown Name=\"Fc_NumericUpDown\" Width=\"160\"/>"),
        ("Fc_ListBox", "<ListBox Name=\"Fc_ListBox\" Width=\"160\"><ListBoxItem Content=\"one\"/><ListBoxItem Content=\"two\"/></ListBox>"),

        // ── 關掉焦點框：本地、樣式 ──
        ("Fc_NoAdornerButton", "<Button Name=\"Fc_NoAdornerButton\" FocusAdorner=\"{x:Null}\" Content=\"button\"/>"),
        ("Fc_NoAdornerRepeatButton", "<RepeatButton Name=\"Fc_NoAdornerRepeatButton\" FocusAdorner=\"{x:Null}\" Content=\"repeat\"/>"),
        ("Fc_NoAdornerToggleButton", "<ToggleButton Name=\"Fc_NoAdornerToggleButton\" FocusAdorner=\"{x:Null}\" Content=\"toggle\"/>"),
        ("Fc_NoAdornerCheckBox", "<CheckBox Name=\"Fc_NoAdornerCheckBox\" FocusAdorner=\"{x:Null}\" Content=\"check\"/>"),
        ("Fc_NoAdornerRadioButton", "<RadioButton Name=\"Fc_NoAdornerRadioButton\" GroupName=\"fc2\" FocusAdorner=\"{x:Null}\" Content=\"radio\"/>"),
        ("Fc_NoAdornerToggleSwitch", "<ToggleSwitch Name=\"Fc_NoAdornerToggleSwitch\" FocusAdorner=\"{x:Null}\" Content=\"switch\"/>"),
        ("Fc_NoAdornerHyperlinkButton", "<HyperlinkButton Name=\"Fc_NoAdornerHyperlinkButton\" FocusAdorner=\"{x:Null}\" Content=\"link\"/>"),
        ("Fc_NoAdornerSplitButton", "<SplitButton Name=\"Fc_NoAdornerSplitButton\" FocusAdorner=\"{x:Null}\" Content=\"split\"/>"),
        ("Fc_NoAdornerDropDownButton", "<DropDownButton Name=\"Fc_NoAdornerDropDownButton\" FocusAdorner=\"{x:Null}\" Content=\"drop\"/>"),
        ("Fc_NoAdornerTextBox", "<TextBox Name=\"Fc_NoAdornerTextBox\" FocusAdorner=\"{x:Null}\" Width=\"160\"/>"),
        ("Fc_NoAdornerComboBox", "<ComboBox Name=\"Fc_NoAdornerComboBox\" FocusAdorner=\"{x:Null}\" Width=\"160\"><ComboBoxItem Content=\"one\"/></ComboBox>"),
        ("Fc_NoAdornerSlider", "<Slider Name=\"Fc_NoAdornerSlider\" FocusAdorner=\"{x:Null}\" Width=\"160\"/>"),
        ("Fc_NoAdornerSelectableTextBlock", "<SelectableTextBlock Name=\"Fc_NoAdornerSelectableTextBlock\" FocusAdorner=\"{x:Null}\" Text=\"selectable\"/>"),
        ("Fc_NoAdornerNumericUpDown", "<NumericUpDown Name=\"Fc_NoAdornerNumericUpDown\" FocusAdorner=\"{x:Null}\" Width=\"160\"/>"),
        ("Fc_NoAdornerListBox", "<ListBox Name=\"Fc_NoAdornerListBox\" FocusAdorner=\"{x:Null}\" Width=\"160\"><ListBoxItem Content=\"one\"/></ListBox>"),
        ("Fc_NoAdornerListBoxItem", "<ListBox Name=\"Fc_NoAdornerListBoxItem\" Width=\"160\"><ListBoxItem FocusAdorner=\"{x:Null}\" Content=\"one\"/></ListBox>"),
        ("Fc_StyleNoAdorner", "<Button Name=\"Fc_StyleNoAdorner\" Content=\"styled\">" + NoAdornerStyle + "</Button>"),

        // ── 換範本、換 Theme ──
        ("Fc_TemplateButton", "<Button Name=\"Fc_TemplateButton\" Content=\"templated\">" + FlatTemplate + "</Button>"),
        ("Fc_ThemeButton", "<Button Name=\"Fc_ThemeButton\" Content=\"themed\"><Button.Theme><ControlTheme TargetType=\"Button\"><Setter Property=\"Template\"><ControlTemplate><Border Background=\"LightGray\" Padding=\"4\"><ContentPresenter Content=\"{TemplateBinding Content}\"/></Border></ControlTemplate></Setter></ControlTheme></Button.Theme></Button>"),
        ("Fc_CustomAdorner", "<Button Name=\"Fc_CustomAdorner\" Content=\"custom\"><Button.FocusAdorner><FocusAdornerTemplate><Border BorderThickness=\"2\" BorderBrush=\"Red\"/></FocusAdornerTemplate></Button.FocusAdorner></Button>"),
        ("Fc_TransparentAdorner", "<Button Name=\"Fc_TransparentAdorner\" Content=\"clear\"><Button.FocusAdorner><FocusAdornerTemplate><Border BorderThickness=\"2\" BorderBrush=\"Transparent\"/></FocusAdornerTemplate></Button.FocusAdorner></Button>"),
        ("Fc_TemplateNoAdorner", "<Button Name=\"Fc_TemplateNoAdorner\" FocusAdorner=\"{x:Null}\" Content=\"templated\">" + FlatTemplate + "</Button>"),

        // ── 自己的、不是控制項的，寫 Focusable="True" ──
        ("Fc_Border", "<Border Name=\"Fc_Border\" Focusable=\"True\" Width=\"80\" Height=\"30\" Background=\"LightGray\"/>"),
        ("Fc_ContentControl", "<ContentControl Name=\"Fc_ContentControl\" Focusable=\"True\" Content=\"content\"/>"),
        ("Fc_UserControl", "<o:ProbeUserControl Name=\"Fc_UserControl\" Focusable=\"True\"/>"),
        ("Fc_TemplatedControl", "<o:ProbeControl Name=\"Fc_TemplatedControl\" Focusable=\"True\" Width=\"80\" Height=\"30\"/>"),
        ("Fc_TextBlock", "<TextBlock Name=\"Fc_TextBlock\" Focusable=\"True\" Text=\"text\"/>"),
        ("Fc_NoAdornerBorder", "<Border Name=\"Fc_NoAdornerBorder\" Focusable=\"True\" FocusAdorner=\"{x:Null}\" Width=\"80\" Height=\"30\" Background=\"LightGray\"/>"),
        ("Fc_NoAdornerUserControl", "<o:ProbeUserControl Name=\"Fc_NoAdornerUserControl\" Focusable=\"True\" FocusAdorner=\"{x:Null}\"/>"),
        ("Fc_NoAdornerContentControl", "<ContentControl Name=\"Fc_NoAdornerContentControl\" Focusable=\"True\" FocusAdorner=\"{x:Null}\" Content=\"content\"/>"),
        ("Fc_NoAdornerTemplatedControl", "<o:ProbeControl Name=\"Fc_NoAdornerTemplatedControl\" Focusable=\"True\" FocusAdorner=\"{x:Null}\" Width=\"80\" Height=\"30\"/>"),
        ("Fc_NoAdornerTextBlock", "<TextBlock Name=\"Fc_NoAdornerTextBlock\" Focusable=\"True\" FocusAdorner=\"{x:Null}\" Text=\"text\"/>"),
        ("Fc_NoAdornerGrid", "<Grid Name=\"Fc_NoAdornerGrid\" Focusable=\"True\" FocusAdorner=\"{x:Null}\" Width=\"80\" Height=\"30\" Background=\"LightGray\"/>"),

        // ── 寫在外層：會不會往下傳 ──
        // （AdornerLayer.DefaultFocusAdorner="{x:Null}" 在 XAML 裡載入不了 —— 只收綁定 —— 所以不是一種寫得出來的關法，沒有探針）
        ("Fc_InheritNoAdorner", "<StackPanel FocusAdorner=\"{x:Null}\"><Button Name=\"Fc_InheritNoAdorner\" Content=\"inner\"/></StackPanel>"),

        // ── 關掉之後自己用 :focus-visible 畫 ──
        ("Fc_FocusVisibleStyle", "<Button Name=\"Fc_FocusVisibleStyle\" FocusAdorner=\"{x:Null}\" Content=\"own\"><Button.Styles><Style Selector=\"Button:focus-visible /template/ ContentPresenter\"><Setter Property=\"BorderBrush\" Value=\"Red\"/><Setter Property=\"BorderThickness\" Value=\"2\"/></Style></Button.Styles></Button>"),
        ("Fc_Grid", "<Grid Name=\"Fc_Grid\" Focusable=\"True\" Width=\"80\" Height=\"30\" Background=\"LightGray\"/>"),
    ];

    public static int Run(bool check, string? factsPath)
    {
        var lines = new List<string> { $"# Avalonia {typeof(Application).Assembly.GetName().Version}, {OracleApp.ThemeName}, headless Skia; focus probes {Probes.Length}" };
        var dump = Environment.GetEnvironmentVariable("AVALONIA_ORACLE_DUMP");
        if (dump is not null) Directory.CreateDirectory(dump);

        var panel = new StackPanel { Spacing = 4 };
        var neutral = new Button { Name = "Fc_Neutral", Content = "neutral" };
        panel.Children.Add(neutral);
        var cells = new List<(string Id, Border? Cell, Control? Root, string? Error)>();
        foreach (var (id, xaml) in Probes)
        {
            try
            {
                var root = AvaloniaRuntimeXamlLoader.Parse<Control>(Wrap(xaml), typeof(Focus).Assembly);
                var cell = new Border { Name = "cell_" + id, Padding = new Thickness(10), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, Child = root };
                panel.Children.Add(cell);
                cells.Add((id, cell, root, null));
            }
            catch (Exception e) { cells.Add((id, null, null, e.GetType().Name + ": " + e.Message.Replace('\r', ' ').Replace('\n', ' '))); }
        }
        var w = new Window { Width = 600, Height = 60 * (Probes.Length + 2), Content = panel };
        w.Show();
        Run();

        foreach (var (id, cell, root, error) in cells)
        {
            if (error is not null) { lines.Add($"error|{id}|{error}"); continue; }
            // 探針可能包在外層裡（Fc_InheritNoAdorner）：焦點要給名字是探針的那一個
            var target = root!.Name == id ? root : root.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == id);
            if (target is null) { lines.Add($"absent|{id}"); continue; }
            neutral.Focus(NavigationMethod.Tab);
            Run();
            var before = Capture(w);
            if (id == "Fc_TabPressed")
            {
                // 真的按 Tab：從它前面那一個元素按一下
                var prev = cells[cells.FindIndex(c => c.Id == id) - 1].Root!;
                prev.Focus(NavigationMethod.Tab);
                Run();
                before = Capture(w);
                w.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                w.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            }
            // 清單：Tab 停在項目上（第五輪 tab|…|in:Kt_ListBox:ListBoxItem），所以焦點放第一個項目
            else if (target is ListBox list && list.ContainerFromIndex(0) is Control item) item.Focus(NavigationMethod.Tab);
            else target!.Focus(NavigationMethod.Tab);
            Run();
            var after = Capture(w);
            var focused = w.FocusManager?.GetFocusedElement() as Visual;
            if (focused is null || !(ReferenceEquals(focused, target) || target!.IsVisualAncestorOf(focused)))
            {
                lines.Add($"focus|{id}|nofocus");
                continue;
            }
            var box = cell!.Bounds;
            var origin = cell.TranslatePoint(new Point(0, 0), w) ?? default;
            var rect = new PixelRect((int)origin.X, (int)origin.Y, (int)Math.Ceiling(box.Width), (int)Math.Ceiling(box.Height));
            var changed = Diff(before, after, rect);
            lines.Add($"focus|{id}|{Category(changed)}");
            if (dump is not null)
            {
                Save(before, rect, Path.Combine(dump, id + "-before.png"));
                Save(after, rect, Path.Combine(dump, id + "-after.png"));
            }
        }
        w.Close();

        foreach (var l in lines) Console.WriteLine(l);
        // ⚠ SimpleTheme 的焦點框是一條細虛線，預設 Button 量到 83～99 個像素（faint），不到 visible 的 100：
        //   那一套的正向對照收 faint，FluentTheme 照舊要 visible（2026-12-23 第七輪）
        var positive = lines.Contains("focus|Fc_Button|visible")
                       || OracleApp.ThemeName == "SimpleTheme" && lines.Any(l => l.StartsWith("focus|Fc_Button|faint=", StringComparison.Ordinal));
        if (!positive)
        {
            Console.Error.WriteLine("positive control failed: the default Button must show its focus — nothing above was measured");
            return 2;
        }
        if (factsPath is null) return 0;
        if (!check) { File.WriteAllLines(factsPath, lines); Console.Error.WriteLine($"wrote {factsPath}"); return 0; }
        var frozen = File.ReadAllLines(factsPath).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
        var now = lines.Where(l => !l.StartsWith('#')).ToList();
        var missing = frozen.Except(now).ToList();
        var extra = now.Except(frozen).ToList();
        foreach (var m in missing) Console.Error.WriteLine("frozen only:   " + m);
        foreach (var x in extra) Console.Error.WriteLine("measured only: " + x);
        Console.Error.WriteLine(missing.Count + extra.Count == 0 ? $"focus: {now.Count} lines, all match" : $"focus: {missing.Count + extra.Count} difference(s)");
        return missing.Count + extra.Count == 0 ? 0 : 1;
    }

    private static string Category(int changed) => changed switch
    {
        0 => "none",
        < 50 => "trace",
        >= 100 => "visible",
        _ => $"faint={changed}",
    };

    private static void Run() => Avalonia.Threading.Dispatcher.UIThread.RunJobs();

    /// <summary>整個視窗的畫面，BGRA 位元組、每列的寬度。</summary>
    private static (byte[] Pixels, int Width, int Height, int Stride) Capture(Window w)
    {
        using var frame = w.CaptureRenderedFrame() ?? throw new InvalidOperationException("no frame was rendered");
        using var fb = frame.Lock();
        var bytes = new byte[fb.RowBytes * fb.Size.Height];
        System.Runtime.InteropServices.Marshal.Copy(fb.Address, bytes, 0, bytes.Length);
        return (bytes, fb.Size.Width, fb.Size.Height, fb.RowBytes);
    }

    private static int Diff((byte[] Pixels, int Width, int Height, int Stride) a, (byte[] Pixels, int Width, int Height, int Stride) b, PixelRect r)
    {
        if (a.Width != b.Width || a.Height != b.Height) throw new InvalidOperationException("the two frames differ in size");
        var n = 0;
        for (var y = Math.Max(0, r.Y); y < Math.Min(a.Height, r.Bottom); y++)
            for (var x = Math.Max(0, r.X); x < Math.Min(a.Width, r.Right); x++)
            {
                var i = y * a.Stride + x * 4;
                if (Math.Abs(a.Pixels[i] - b.Pixels[i]) > 24 || Math.Abs(a.Pixels[i + 1] - b.Pixels[i + 1]) > 24
                    || Math.Abs(a.Pixels[i + 2] - b.Pixels[i + 2]) > 24 || Math.Abs(a.Pixels[i + 3] - b.Pixels[i + 3]) > 24)
                    n++;
            }
        return n;
    }

    private static void Save((byte[] Pixels, int Width, int Height, int Stride) f, PixelRect r, string path)
    {
        var x0 = Math.Max(0, r.X);
        var y0 = Math.Max(0, r.Y);
        var w = Math.Max(1, Math.Min(f.Width, r.Right) - x0);
        var h = Math.Max(1, Math.Min(f.Height, r.Bottom) - y0);
        using var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = bmp.Lock())
            for (var y = 0; y < h; y++)
                System.Runtime.InteropServices.Marshal.Copy(f.Pixels, (y0 + y) * f.Stride + x0 * 4, fb.Address + y * fb.RowBytes, w * 4);
        bmp.Save(path);
    }

    private static string Wrap(string body)
    {
        var start = body.IndexOf('<') + 1;
        var end = body.IndexOfAny([' ', '/', '>'], start);
        return body.Insert(end, " xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"" + Ns);
    }
}

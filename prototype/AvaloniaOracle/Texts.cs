// 第四輪：名稱含畫面的字（name-differs）與名稱一樣（same-name）要的兩件事。
// 名稱從哪裡來第二輪量完了（Probes.cs）；這兩組另外要問：
//   1. **畫面上真的畫出哪段字**：名稱跟畫面比，比的是看得到的那一段，不是 XAML 寫的那一段。
//      存取鍵的底線（Content="_Save"）在 WPF 被 AccessText 拿掉、在 WinUI 照畫 —— Avalonia 要自己量。
//   2. **按 Tab 停不停得到**：名稱一樣那一組只比停得到的（停不到就不會被念到），而「停不停得到」
//      在 Avalonia 有 IsTabStop、Focusable、IsEnabled、IsVisible 四個開關，要真的按 Tab 看焦點落在哪裡。
//
// 輸出（凍在 facts/avalonia-texts.txt，`--texts facts/avalonia-texts.txt` 逐列比）：
//   name|<探針>|<名稱>           AutomationPeer.GetName()（寫法同 avalonia-names.txt：空的寫 -，看不見的字元寫 U+XXXX）
//   drawn|<探針>|<字>|<字>…      看得見的 TextBlock（含 AccessText）**排版之後**的字，視覺樹順序；一段都沒有寫 drawn|<探針>|-
//   tab|<序>|<探針>              從 Tb_Start 開始真的按 Tab，焦點依序落在哪裡（headless 的鍵盤輸入，不是呼叫 Focus）
//   tab|end|<原因>               走完了（走到 Tb_End、回到起點、或走了 40 步）
//   error|<探針>|<例外>          探針寫錯 —— 不是量到的答案
//   absent|<探針>                載入了但找不到那個元素
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

internal static class Texts
{
    private const string Icon = "<PathIcon Data=\"M0,0 L10,10\"/>";

    public static readonly (string Id, string Xaml)[] Drawn =
    [
        ("V_Content", "<Button Name=\"V_Content\" Content=\"Save\"/>"),
        ("V_InnerText", "<Button Name=\"V_InnerText\">Save</Button>"),
        ("V_NameContent", "<Button Name=\"V_NameContent\" AutomationProperties.Name=\"Close\" Content=\"Save\"/>"),
        ("V_LabeledBy", "<StackPanel><TextBlock Name=\"VL1\" Text=\"Phone\"/><Button Name=\"V_LabeledBy\" AutomationProperties.LabeledBy=\"{Binding #VL1}\" Content=\"Save\"/></StackPanel>"),
        ("V_NameLabeledBy", "<StackPanel><TextBlock Name=\"VL2\" Text=\"Phone\"/><Button Name=\"V_NameLabeledBy\" AutomationProperties.Name=\"Close\" AutomationProperties.LabeledBy=\"{Binding #VL2}\" Content=\"Save\"/></StackPanel>"),

        // ── 存取鍵的底線：每一種會拿字串當內容的按鈕家族各一支 ──
        ("V_Access", "<Button Name=\"V_Access\" Content=\"_Save\"/>"),
        ("V_AccessMid", "<Button Name=\"V_AccessMid\" Content=\"Sa_ve\"/>"),
        ("V_AccessDouble", "<Button Name=\"V_AccessDouble\" Content=\"__Save\"/>"),
        ("V_AccessInner", "<Button Name=\"V_AccessInner\">_Save</Button>"),
        ("V_AccessToggle", "<ToggleButton Name=\"V_AccessToggle\" Content=\"_Bold\"/>"),
        ("V_AccessRepeat", "<RepeatButton Name=\"V_AccessRepeat\" Content=\"_More\"/>"),
        ("V_AccessCheck", "<CheckBox Name=\"V_AccessCheck\" Content=\"_Remember\"/>"),
        ("V_AccessRadio", "<RadioButton Name=\"V_AccessRadio\" Content=\"_Yes\"/>"),
        ("V_AccessSwitch", "<ToggleSwitch Name=\"V_AccessSwitch\" Content=\"_Wifi\"/>"),
        ("V_AccessLink", "<HyperlinkButton Name=\"V_AccessLink\" Content=\"_Docs\"/>"),
        ("V_AccessSplit", "<SplitButton Name=\"V_AccessSplit\" Content=\"_Paste\"/>"),
        ("V_AccessDropDown", "<DropDownButton Name=\"V_AccessDropDown\" Content=\"_Menu\"/>"),
        ("V_AccessTextBlock", "<Button Name=\"V_AccessTextBlock\"><TextBlock Text=\"_Save\"/></Button>"),
        ("V_AccessTextEl", "<Button Name=\"V_AccessTextEl\"><AccessText Text=\"_Save\"/></Button>"),

        // ── 內容不是一段字的：畫出來的是哪幾段 ──
        ("V_TextBlock", "<Button Name=\"V_TextBlock\"><TextBlock Text=\"Save\"/></Button>"),
        ("V_Runs", "<Button Name=\"V_Runs\"><TextBlock><Run Text=\"Save\"/><Run Text=\" all\"/></TextBlock></Button>"),
        ("V_StackIconText", $"<Button Name=\"V_StackIconText\"><StackPanel Orientation=\"Horizontal\">{Icon}<TextBlock Text=\"Save\"/></StackPanel></Button>"),
        ("V_StackTwo", "<Button Name=\"V_StackTwo\"><StackPanel><TextBlock Text=\"Save\"/><TextBlock Text=\"All\"/></StackPanel></Button>"),
        ("V_HiddenFirst", "<Button Name=\"V_HiddenFirst\"><StackPanel><TextBlock IsVisible=\"False\" Text=\"Hidden\"/><TextBlock Text=\"Save\"/></StackPanel></Button>"),
        ("V_Template", "<Button Name=\"V_Template\" Content=\"Save\"><Button.ContentTemplate><DataTemplate><TextBlock Text=\"Drawn\"/></DataTemplate></Button.ContentTemplate></Button>"),
        ("V_SwitchOnOff", "<ToggleSwitch Name=\"V_SwitchOnOff\" Content=\"Wifi\" OnContent=\"On\" OffContent=\"Off\"/>"),
        ("V_SwitchDefault", "<ToggleSwitch Name=\"V_SwitchDefault\" Content=\"Wifi\"/>"),
        ("V_CheckNamed", "<CheckBox Name=\"V_CheckNamed\" AutomationProperties.Name=\"Remember me\" Content=\"Remember\"/>"),
    ];

    /// <summary>按 Tab 走的那一排。Tb_Start 是起點（焦點放在它上面再開始按）。</summary>
    public static readonly (string Id, string Xaml)[] Tabs =
    [
        ("Tb_Start", "<Button Name=\"Tb_Start\" Content=\"Start\"/>"),
        ("Tb_Plain", "<Button Name=\"Tb_Plain\" Content=\"Plain\"/>"),
        ("Tb_NoTabStop", "<Button Name=\"Tb_NoTabStop\" IsTabStop=\"False\" Content=\"NoTabStop\"/>"),
        ("Tb_KbNoTabStop", "<Button Name=\"Tb_KbNoTabStop\" KeyboardNavigation.IsTabStop=\"False\" Content=\"KbNoTabStop\"/>"),
        ("Tb_NotFocusable", "<Button Name=\"Tb_NotFocusable\" Focusable=\"False\" Content=\"NotFocusable\"/>"),
        ("Tb_Disabled", "<Button Name=\"Tb_Disabled\" IsEnabled=\"False\" Content=\"Disabled\"/>"),
        ("Tb_Hidden", "<Button Name=\"Tb_Hidden\" IsVisible=\"False\" Content=\"Hidden\"/>"),
        ("Tb_Transparent", "<Button Name=\"Tb_Transparent\" Opacity=\"0\" Content=\"Transparent\"/>"),
        ("Tb_CheckBox", "<CheckBox Name=\"Tb_CheckBox\" Content=\"Check\"/>"),
        ("Tb_CheckNoTabStop", "<CheckBox Name=\"Tb_CheckNoTabStop\" IsTabStop=\"False\" Content=\"CheckNoTabStop\"/>"),
        ("Tb_ToggleSwitch", "<ToggleSwitch Name=\"Tb_ToggleSwitch\" Content=\"Switch\"/>"),
        ("Tb_Hyperlink", "<HyperlinkButton Name=\"Tb_Hyperlink\" Content=\"Link\"/>"),
        ("Tb_TextBox", "<TextBox Name=\"Tb_TextBox\"/>"),
        ("Tb_TextBoxNoTabStop", "<TextBox Name=\"Tb_TextBoxNoTabStop\" IsTabStop=\"False\"/>"),
        ("Tb_RadioA", "<RadioButton Name=\"Tb_RadioA\" GroupName=\"g\" Content=\"A\"/>"),
        ("Tb_RadioB", "<RadioButton Name=\"Tb_RadioB\" GroupName=\"g\" Content=\"B\"/>"),
        ("Tb_End", "<Button Name=\"Tb_End\" Content=\"End\"/>"),
    ];

    public static int Run(bool check, string? factsPath)
    {
        var lines = new List<string> { $"# Avalonia {typeof(Application).Assembly.GetName().Version}, {OracleApp.ThemeName}, headless; text probes {Drawn.Length}, tab probes {Tabs.Length}" };
        var drawnPanel = new StackPanel();
        var tabPanel = new StackPanel();
        var roots = new List<(string Id, Control? Root, string? Error)>();
        foreach (var (id, xaml) in Drawn) roots.Add(Load(id, xaml, drawnPanel));
        var tabRoots = new List<(string Id, Control? Root, string? Error)>();
        foreach (var (id, xaml) in Tabs) tabRoots.Add(Load(id, xaml, tabPanel));

        var w = new Window { Width = 1200, Height = 6000, Content = new StackPanel { Children = { tabPanel, drawnPanel } } };
        w.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        foreach (var (id, root, error) in roots)
        {
            if (error is not null) { lines.Add($"error|{id}|{error}"); continue; }
            var target = Find(root!, id);
            if (target is null) { lines.Add($"absent|{id}"); continue; }
            var p = ControlAutomationPeer.CreatePeerForElement(target);
            string name;
            try { name = Show(p.GetName()); } catch (Exception e) { name = "!" + e.GetType().Name; }
            lines.Add($"name|{id}|{name}");
            var drawn = target.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(Rendered).Where(s => s.Length > 0).ToList();
            lines.Add($"drawn|{id}|{(drawn.Count == 0 ? "-" : string.Join("|", drawn.Select(Show)))}");
        }

        foreach (var (id, _, error) in tabRoots)
            if (error is not null) lines.Add($"error|{id}|{error}");
        var start = tabRoots.FirstOrDefault(r => r.Id == "Tb_Start").Root;
        if (start is null) lines.Add("tab|end|no start");
        else
        {
            start.Focus(NavigationMethod.Tab);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var seq = 0;
            for (var i = 0; ; i++)
            {
                if (i == 40) { lines.Add("tab|end|40 steps"); break; }
                w.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                w.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var focused = w.FocusManager?.GetFocusedElement() as Control;
                var who = focused is null ? "-" : Owner(focused);
                if (who == "Tb_Start") { lines.Add("tab|end|back to start"); break; }
                lines.Add($"tab|{++seq:00}|{who}");
                // 走到最後一支就停：再往下是 drawn 那一排，焦點落在哪裡跟這一輪問的事無關
                if (who == "Tb_End") { lines.Add("tab|end|reached Tb_End"); break; }
            }
        }
        w.Close();

        foreach (var l in lines) Console.WriteLine(l);
        if (factsPath is null) return 0;
        if (!check) { File.WriteAllLines(factsPath, lines); Console.Error.WriteLine($"wrote {factsPath}"); return 0; }
        var frozen = File.ReadAllLines(factsPath).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
        var now = lines.Where(l => !l.StartsWith('#')).ToList();
        var missing = frozen.Except(now).ToList();
        var extra = now.Except(frozen).ToList();
        foreach (var m in missing) Console.Error.WriteLine("frozen only:   " + m);
        foreach (var x in extra) Console.Error.WriteLine("measured only: " + x);
        Console.Error.WriteLine(missing.Count + extra.Count == 0 ? $"texts: {now.Count} lines, all match" : $"texts: {missing.Count + extra.Count} difference(s)");
        return missing.Count + extra.Count == 0 ? 0 : 1;
    }

    private static (string, Control?, string?) Load(string id, string xaml, StackPanel into)
    {
        try
        {
            var root = AvaloniaRuntimeXamlLoader.Parse<Control>(Wrap(xaml));
            into.Children.Add(root);
            return (id, root, null);
        }
        catch (Exception e) { return (id, null, e.GetType().Name + ": " + e.Message.Replace('\r', ' ').Replace('\n', ' ')); }
    }

    /// <summary>排版之後真的要畫的字：從 TextLayout 的每一段文字接起來（AccessText 拿不拿掉底線，答案在這裡）。</summary>
    private static string Rendered(TextBlock t)
    {
        var layout = t.TextLayout;
        var parts = layout.TextLines.SelectMany(l => l.TextRuns).Select(r => r.Text.ToString());
        return string.Concat(parts).TrimEnd('\r', '\n', '\u2029');
    }

    /// <summary>焦點落在的元素：它自己或最近的、名字是 Tb_ 開頭的祖先（落在範本零件上時也認得出是誰）。</summary>
    private static string Owner(Control c)
    {
        for (Visual? v = c; v is not null; v = v.GetVisualParent())
            if (v is Control k && k.Name is { } n && n.StartsWith("Tb_", StringComparison.Ordinal))
                return ReferenceEquals(k, c) ? n : $"in:{n}:{c.GetType().Name}";
        return "other:" + c.GetType().Name;
    }

    private static Control? Find(Control root, string id) =>
        root.Name == id ? root
        : root.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == id)
          ?? root.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == id);

    private static string Show(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "-";
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s)
            sb.Append(char.IsWhiteSpace(ch) || char.IsControl(ch) || ch is >= '\u200B' and <= '\u200F' or '\uFEFF' || ch > 0x7E || ch == '|'
                ? $"U+{(int)ch:X4}" : ch.ToString());
        return sb.ToString();
    }

    private static string Wrap(string body)
    {
        var start = body.IndexOf('<') + 1;
        var end = body.IndexOfAny([' ', '/', '>'], start);
        return body.Insert(end, " xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"");
    }
}

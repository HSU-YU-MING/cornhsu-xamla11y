// Avalonia 的自動化層對「沒寫名稱」的控制項會報出什麼。
// 量的是 AutomationPeer（跨平台共用的那一層）：GetName、GetAutomationControlType、IsKeyboardFocusable、
// IsControlElement。各平台的橋接（Windows UIA、Linux AT-SPI、macOS NSAccessibility）再從這一層轉，
// 那一段要在各平台各量 —— 這裡先回答「規則的概念能不能從 WPF 搬過來」。
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.Imaging;

internal static class A11y
{
    public static int Run()
    {
        Console.WriteLine($"Avalonia {typeof(Application).Assembly.GetName().Version}  OS {System.Runtime.InteropServices.RuntimeInformation.OSDescription}  mode=a11y");
        Console.WriteLine($"{"case",-44} {"type",-12} {"name",-14} {"focus",5} {"ctrl",5}");
        var label = new Label { Content = "Email" };
        var labeled = new TextBox();
        label.Target = labeled;
        var labeledBy = new TextBox();
        AutomationProperties.SetLabeledBy(labeledBy, new TextBlock { Text = "Phone" });
        var cases = new (string Name, Control Control)[]
        {
            ("Button Content=\"Save\"", new Button { Content = "Save" }),
            ("Button Content=<PathIcon> (icon only)", new Button { Content = new PathIcon { Data = Geometry.Parse("M0,0 L10,10") } }),
            ("Button Content=<Image> (no name)", new Button { Content = new Image() }),
            ("Button AutomationProperties.Name=\"Close\"", Named(new Button { Content = new PathIcon() }, "Close")),
            ("Button ToolTip.Tip=\"Close\" (icon only)", Tip(new Button { Content = new PathIcon() }, "Close")),
            ("TextBox (nothing)", new TextBox()),
            ("TextBox PlaceholderText=\"Search\"", new TextBox { PlaceholderText = "Search" }),
            ("TextBox <- Label.Target", labeled),
            ("TextBox AutomationProperties.LabeledBy", labeledBy),
            ("CheckBox Content=\"Remember\"", new CheckBox { Content = "Remember" }),
            ("CheckBox (no content)", new CheckBox()),
            ("RadioButton Content=\"A\"", new RadioButton { Content = "A" }),
            ("ToggleSwitch Content=\"Wi-Fi\"", new ToggleSwitch { Content = "Wi-Fi" }),
            ("ToggleSwitch (OnContent/OffContent only)", new ToggleSwitch()),
            ("ComboBox PlaceholderText=\"Pick\"", new ComboBox { PlaceholderText = "Pick" }),
            ("ComboBox (nothing)", new ComboBox()),
            ("Slider (nothing)", new Slider()),
            ("Image (no name)", new Image()),
            ("Image AutomationProperties.Name=\"Logo\"", Named(new Image(), "Logo")),
            ("TextBlock Text=\"Hello\"", new TextBlock { Text = "Hello" }),
            ("HyperlinkButton Content=\"Docs\"", new HyperlinkButton { Content = "Docs" }),
            ("MenuItem Header=\"Open\"", new MenuItem { Header = "Open" }),
            ("TabItem Header=\"General\"", new TabItem { Header = "General" }),
            ("Expander Header=\"More\"", new Expander { Header = "More" }),
            ("ListBoxItem Content=\"Row\"", new ListBoxItem { Content = "Row" }),
            ("ProgressBar (nothing)", new ProgressBar()),
            ("Border (decorative)", new Border()),
        };
        var panel = new StackPanel();
        panel.Children.Add(label);
        foreach (var (_, c) in cases) panel.Children.Add(c);
        panel.Children.Add(new TextBlock { Text = "Phone" });
        var w = new Window { Width = 1200, Height = 2000, Content = new ScrollViewer { Content = panel } };
        w.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        foreach (var (name, c) in cases)
        {
            var p = ControlAutomationPeer.CreatePeerForElement(c);
            string n;
            try { n = p.GetName() ?? "(null)"; } catch (Exception e) { n = "!" + e.GetType().Name; }
            Console.WriteLine($"{name,-44} {p.GetAutomationControlType(),-12} {Quote(n),-14} {p.IsKeyboardFocusable(),5} {p.IsControlElement(),5}");
        }
        w.Close();
        return 0;
    }

    private static string Quote(string s) => s.StartsWith('!') || s == "(null)" ? s : "\"" + s + "\"";
    private static T Named<T>(T c, string n) where T : Control { AutomationProperties.SetName(c, n); return c; }
    private static T Tip<T>(T c, string t) where T : Control { ToolTip.SetTip(c, t); return c; }
}

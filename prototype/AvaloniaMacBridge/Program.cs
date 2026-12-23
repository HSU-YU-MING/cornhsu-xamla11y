// 用法：MACPROBE_OUT=<檔> macprobe
// 開一個真的 Avalonia 視窗放 149 支探針；版面排好之後把 AutomationPeer 那一層寫進 <檔>（格式同 facts/avalonia-names.txt），
// 再寫 <檔>.ready（內容是 PID）；看到 <檔>.quit 就關窗結束（最多等 15 分鐘）。
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;

internal sealed class OracleApp : Application
{
    public static string ThemeName => "FluentTheme";
    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            d.MainWindow = MacRun.Build(d);
        }
        base.OnFrameworkInitializationCompleted();
    }
}

internal static class MacRun
{
    public static Window Build(IClassicDesktopStyleApplicationLifetime life)
    {
        var outPath = Environment.GetEnvironmentVariable("MACPROBE_OUT") ?? "peers.txt";
        var panel = new WrapPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        var roots = new List<(string Id, Control? Root, string? Error)>();
        foreach (var (id, xaml) in Probes.All)
        {
            try
            {
                var root = AvaloniaRuntimeXamlLoader.Parse<Control>(Probes.Wrap(xaml));
                panel.Children.Add(new Border { Margin = new Thickness(2), Child = root });
                roots.Add((id, root, null));
            }
            catch (Exception e)
            {
                roots.Add((id, null, e.GetType().Name));
            }
        }
        var w = new Window { Title = "MacProbe", Width = 1400, Height = 900, Content = new ScrollViewer { Content = panel } };
        w.Opened += (_, _) => DispatcherTimer.RunOnce(() =>
        {
            var lines = new List<string> { $"# Avalonia {typeof(Application).Assembly.GetName().Version}, {OracleApp.ThemeName}, desktop {System.Runtime.InteropServices.RuntimeInformation.OSDescription}; probes {Probes.All.Length}" };
            foreach (var (id, root, error) in roots)
            {
                if (error is not null) { lines.Add($"error|{id}|{error}"); continue; }
                var target = Probes.Find(root!, id);
                if (target is null) { lines.Add($"absent|{id}"); continue; }
                var p = ControlAutomationPeer.CreatePeerForElement(target);
                string name;
                try { name = Probes.Show(p.GetName()); } catch (Exception e) { name = "!" + e.GetType().Name; }
                lines.Add($"name|{id}|{p.GetAutomationControlType()}|{name}");
                lines.Add($"view|{id}|ctrl={p.IsControlElement()}|focus={p.IsKeyboardFocusable()}");
                int kids;
                try { kids = p.GetChildren().Count; } catch { kids = -1; }
                lines.Add($"kids|{id}|{kids}");
                if (target is not TextBox && target.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is { } inner)
                {
                    var ip = ControlAutomationPeer.CreatePeerForElement(inner);
                    lines.Add($"inner|{id}|{ip.GetAutomationControlType()}|{Probes.Show(ip.GetName())}|focus={ip.IsKeyboardFocusable()}");
                }
                if (!p.IsKeyboardFocusable()
                    && target.GetVisualDescendants().OfType<Control>().FirstOrDefault(d => ControlAutomationPeer.CreatePeerForElement(d).IsKeyboardFocusable()) is { } stop)
                {
                    var sp = ControlAutomationPeer.CreatePeerForElement(stop);
                    lines.Add($"stop|{id}|{stop.GetType().Name}|{sp.GetAutomationControlType()}|{Probes.Show(sp.GetName())}");
                }
            }
            File.WriteAllLines(outPath, lines);
            File.WriteAllText(outPath + ".ready", Environment.ProcessId.ToString());
            var started = DateTime.UtcNow;
            var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            poll.Tick += (_, _) =>
            {
                if (File.Exists(outPath + ".quit") || DateTime.UtcNow - started > TimeSpan.FromMinutes(15))
                {
                    poll.Stop();
                    life.Shutdown();
                }
            };
            poll.Start();
        }, TimeSpan.FromSeconds(2));
        return w;
    }
}

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) =>
        AppBuilder.Configure<OracleApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}

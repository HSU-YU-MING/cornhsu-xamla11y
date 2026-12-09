using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using XamlA11y.Core.Recording;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace UiaOracle;

/// <summary>Interactive keyboard test of the oracle's own WPF dialog.</summary>
internal static class RecordedDialog
{
    public static int Run(string variant, string expectedFingerprint, string output)
    {
        var keys = variant switch
        {
            "normal" or "missing-name" or "activation-failed" or "wrong-return" =>
                new[] { Key.Enter, Key.Tab, Key.Enter, Key.Tab, Key.Enter },
            "unreachable" => [Key.Enter, Key.Tab, Key.Enter],
            "capture-disabled" => [Key.Enter, Key.Enter],
            _ => throw new ArgumentException("unknown recorded dialog case")
        };
        using var input = File.OpenRead(expectedFingerprint);
        var fingerprint = ScreenRecording.ReadFingerprint(input);

        var status = new TextBlock { Text = "Press " + string.Join(", ", keys) + ", then F12 on the owner window." };
        var open = Button("open", "Open settings");
        var other = Button("other", "Other");
        var cancel = Button("cancel", "Close");
        var primary = Button("primary", variant == "missing-name" ? "" : "Apply");
        primary.Content = new Rectangle { Fill = Brushes.DodgerBlue, Width = 14, Height = 14, Focusable = false };
        primary.IsTabStop = variant != "unreachable";
        var owner = WindowFor("Recording oracle", status, open, other);
        var dialog = WindowFor("Settings", cancel, primary);
        KeyboardNavigation.SetTabNavigation((DependencyObject)dialog.Content, KeyboardNavigationMode.Cycle);
        var steps = new List<RecordedStep>();
        Node[] controls = [];
        var observedKeys = new List<Key>();
        Node? primaryObservation = null;
        bool pending = false, aborted = false, finished = false, opened = false, closed = false, treeCaptured = false, treeAttempted = false;
        var effects = 0;
        int elapsed = 0;

        open.Click += (_, _) =>
        {
            if (opened) return;
            dialog.Owner = owner;
            dialog.Show();
            opened = true;
            dialog.Activate();
            cancel.Focus();
        };
        primary.Click += (_, _) =>
        {
            if (variant != "activation-failed") effects++;
            status.Text = $"Apply ran {effects} time(s)";
            Console.WriteLine(status.Text);
        };
        cancel.Click += (_, _) => dialog.Close();
        dialog.Closed += (_, _) =>
        {
            closed = true;
            owner.Activate();
            owner.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                (variant == "wrong-return" ? other : open).Focus();
            });
        };
        owner.ContentRendered += (_, _) => open.Focus();
        owner.PreviewKeyDown += Observe;
        dialog.PreviewKeyDown += Observe;
        owner.ShowDialog();

        bool complete = finished && !aborted && opened && closed && observedKeys.SequenceEqual(keys) && variant != "capture-disabled";
        var recording = new
        {
            screenFormatVersion = 1,
            runId = Guid.NewGuid().ToString("N"),
            combination = new
            {
                platform = "windows",
                language = owner.Language.IetfLanguageTag,
                theme = SystemParameters.HighContrast ? "high-contrast" : "default",
                size = new { width = owner.ActualWidth, height = owner.ActualHeight },
                scenario = "settings-dialog",
                controlState = "keyboard-focused",
                scale = VisualTreeHelper.GetDpi(owner).DpiScaleX,
                translationMode = "real"
            },
            fingerprint,
            controls = treeAttempted ? new[] { "open", "cancel", "primary", "other" }.Select(id =>
            {
                var observed = controls.FirstOrDefault(node => node.Id == id);
                // ⚠ 刻意沒有 resourceLookups。空陣列的意思是「我看了這個控制項的查找，一次都沒走到」，
                //   而這支匯出端從來沒看 —— 它根本沒有觀測查找的機制。整段不寫才是實話
                //   （共用格式 1.9：整段不在 = 這個匯出端不量這一段，不是量了沒量到）。
                //   XamlKeys 的 --screen 把這兩件事分成 no-lookup-section 與 no-lookup-reached，
                //   寫空陣列就是對它說謊；而且將來有人在這個對話框加一個 {DynamicResource}，
                //   那個謊會自己繼續存在，沒有任何東西會紅。
                return new
                {
                    id,
                    accessibility = observed?.Name is { } name
                        ? new RecordedAccessibility("observed", name, "button") : new("readFailed", null, null),
                    focus = new { state = "notObserved" }
                };
            }).ToArray() : [],
            operation = new RecordedOperation(complete ? "complete" : "incomplete", [.. steps],
                observedKeys.Count > 0
                    ? new("observed", "planned keys observed and UI dispatcher idle", elapsed, complete)
                    : new("notObserved", "planned keys observed and UI dispatcher idle", null))
        };
        using var destination = new FileStream(output, FileMode.CreateNew, FileAccess.Write);
        JsonSerializer.Serialize(destination, recording, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });
        if (variant == "capture-disabled") return finished ? 0 : 3;
        if (!complete || !treeCaptured) return 3;
        var expectedName = Case("recorded-name.txt");
        var expectedFocus = Case("recorded-focus.txt");
        var expectedKeys = Case("recorded-keys.txt");
        var close = steps.SingleOrDefault(s => s.Action == "close-dialog");
        var opening = steps.SingleOrDefault(s => s.Action == "open-dialog");
        var tab = steps.FirstOrDefault(s => s.Key == "Tab");
        var activation = steps.SingleOrDefault(s => s.Action == "activate");
        bool namesOk = primaryObservation is { } node && node.Id == expectedName[1]
            && node.Type == expectedName[2] && node.Name == expectedName[3];
        bool focusOk = opening?.Target == expectedFocus[1] && close?.FocusBefore.FocusedControl == expectedFocus[2]
            && close?.FocusAfter.FocusedControl == expectedFocus[3];
        bool keysOk = tab?.FocusAfter.FocusedControl == expectedKeys[1]
            && (expectedKeys[2].Length == 0 ? activation is null : activation?.Succeeded == bool.Parse(expectedKeys[2]));
        Console.WriteLine($"Name and role: {Label(namesOk)}. Focus return: {Label(focusOk)}. Keyboard: {Label(keysOk)}.");
        return namesOk && focusOk && keysOk ? 0 : 1;

        string[] Case(string file) => File.ReadLines(Path.Combine(AppContext.BaseDirectory, "facts", file))
            .Select(line => line.Split('|')).Single(parts => parts[0] == variant);

        static string Label(bool ok) => ok ? "ok" : "WRONG";

        void Observe(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F12 && ReferenceEquals(sender, owner))
            {
                e.Handled = true;
                finished = !pending;
                owner.Close();
                return;
            }
            if (variant == "capture-disabled") return;
            if (pending || e.IsRepeat) { aborted = true; return; }
            var key = e.Key;
            pending = true;
            string? before;
            try { before = FocusedId(); }
            catch (InvalidOperationException ex)
            {
                aborted = true;
                pending = false;
                Console.Error.WriteLine(ex.Message);
                return;
            }
            var priorEffects = effects;
            observedKeys.Add(key);
            var id = "key-" + observedKeys.Count;
            var action = (key, before) switch
            {
                (Key.Enter, "open") => "open-dialog",
                (Key.Enter, "cancel") => "close-dialog",
                (Key.Enter, "primary") => "activate",
                _ => "navigate"
            };
            // KeyDown's effects and queued focus changes must have settled before the second observation.
            var timer = Stopwatch.StartNew();
            owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                try
                {
                    var after = FocusedId();
                    var succeeded = action switch
                    {
                        "open-dialog" => opened && !closed,
                        "close-dialog" => closed,
                        "activate" => effects > priorEffects,
                        _ => before != after
                    };
                    var dialogAction = action is "open-dialog" or "close-dialog";
                    steps.Add(new(id, key.ToString(), action, "observed", Focus(before), Focus(after), succeeded,
                        action == "navigate" ? null : before, dialogAction ? "settings" : null));
                    if (action == "open-dialog" && succeeded)
                    {
                        treeAttempted = true;
                        var foreground = new WindowInteropHelper(dialog).Handle;
                        var background = new WindowInteropHelper(owner).Handle;
                        var observed = Host.Tree(foreground).Concat(Host.Tree(background))
                            .Where(n => n.Id is "open" or "other" or "primary" or "cancel").ToArray();
                        treeCaptured = observed.Length == 4 && observed.All(n => n.Type == "Button")
                            && observed.Select(n => n.Id).Distinct().Count() == 4;
                        primaryObservation = observed.FirstOrDefault(n => n.Id == "primary");
                        controls = observed.Where(n => n.Type == "Button").GroupBy(n => n.Id, StringComparer.Ordinal)
                            .Where(group => group.Count() == 1).Select(group => group.Single()).ToArray();
                        foreach (var node in observed) Console.WriteLine($"{node.Id} | {node.Type} | {node.NameShown}");
                    }
                    Console.WriteLine($"{id} {action} | {before ?? "unobserved"} -> {after ?? "unobserved"} | {succeeded}");
                }
                catch (InvalidOperationException ex)
                {
                    aborted = true;
                    if (steps.Count < observedKeys.Count)
                        steps.Add(new(id, key.ToString(), action, "readFailed", Focus(before), new("readFailed")));
                    Console.Error.WriteLine(ex.Message);
                }
                finally
                {
                    elapsed += (int)timer.ElapsedMilliseconds;
                    pending = false;
                }
            });
        }
    }

    private static OperationFocus Focus(string? id) => id switch
    {
        null => new("notObserved"),
        "" => new("noFocus"),
        _ => new("observed", id)
    };

    private static string? FocusedId() => Host.Off(() =>
    {
        var element = AutomationElement.FocusedElement;
        var id = element?.Current.AutomationId;
        // Focus outside the four registered controls is an observation too.
        return element is null ? "" : id is "open" or "other" or "primary" or "cancel" ? id : "outside-fixture";
    });

    private static Button Button(string id, string name)
    {
        var button = new Button { Content = name, MinHeight = 32, Margin = new Thickness(3) };
        AutomationProperties.SetAutomationId(button, id);
        AutomationProperties.SetName(button, name);
        return button;
    }

    private static Window WindowFor(string title, params UIElement[] content)
    {
        var panel = new StackPanel { Margin = new Thickness(12) };
        foreach (var item in content) panel.Children.Add(item);
        return new Window { Title = title, Width = 480, SizeToContent = SizeToContent.Height, Content = panel };
    }
}

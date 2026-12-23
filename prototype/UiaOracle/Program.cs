using System.Windows;

namespace UiaOracle;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        if (args.FirstOrDefault() == "axe-server") { Host.AxeServer(); return 0; }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var mode = args.FirstOrDefault() ?? "";
        try
        {
            switch (mode)
            {
                case "names": Probe.RunNames(args.Contains("--axe"), args.Skip(1).FirstOrDefault(a => a.EndsWith(".txt", StringComparison.Ordinal)) ?? "names.txt"); break;
                case "templates": Parts.RunTemplates(); break;
                case "themes": Parts.RunThemes(); break;
                case "tabs": Probe.RunTabs(args.Skip(1).FirstOrDefault() ?? "tabs.txt"); break;
                case "items": Items.Run(); break;
                case "silent": Items.Silent(); break;
                case "focus": Diag.ShowFocusVisuals(); Probe.RunFocus(); break;
                case "check": return Check.Run();
                case "check-names" when args.Length > 1: Check.NameFiles = args[1..]; Check.Show = true; return Check.Facts();
                case "check-names": return Check.Facts() + Check.Themes() + Check.Generated();
                case "check-themes": Check.Show = true; return Check.Themes();
                case "check-keys": return Check.Tabs() + Check.FocusCases("focus.txt", null) + Check.Sizes();
                case "focus-themes": ThemeFocus.Run(); break;
                case "check-theme-focus": return Check.ThemeFocusCases();
                case "check-corpus": return CorpusCheck.Run(args[1..]);
                case "check-windows": return WindowCheck.Run(args[1..]);
                case "export-screen" when args.Length is >= 4 and <= 6: return WindowCheck.ExportScreens(args[1..]);
                case "check-export": return WindowCheck.CheckExport(args[1..]);
                case "export-screen": Console.Error.WriteLine("usage: uiaoracle export-screen <project folder> <manifest.json> <output folder> [--focus] [--colours]"); return 2;
                case "record": Check.Record(args[1]); break;
                case "record-dialog" when args.Length == 4: return RecordedDialog.Run(args[1], args[2], args[3]);
                case "record-dialog": Console.Error.WriteLine("usage: uiaoracle record-dialog <case> <fingerprint.json> <new-output.json>"); return 2;
                case "nvda-window": return NvdaWindow.Run(args[1]);
                case "check-items": return Check.ItemCases() + Check.SilentCases();
                case "check-walk": return Check.Walk() + Check.Labels();
                case "check-mouse": return Check.MouseCases();
                case "check-hostile": return SafeMarkup.SelfTest();
                case "axe-pid": Diag.AxePid(int.Parse(args[1])); break;
                case "label": Diag.LabelTarget(); break;
                case "grid-slot": Diag.GridSlot(); break;
                default: Console.Error.WriteLine("modes: check | check-names [facts file] | check-themes | check-keys | check-corpus <dirs> | check-windows [--axe] <dirs> | export-screen <dir> <manifest.json> <out dir> [--focus] [--colours] | check-export [case…] | check-mouse | check-hostile | axe-pid <pid> | record <json> | names [--axe] | templates | themes | tabs | focus | label"); return 2;
            }
        }
        finally { app.Shutdown(); }
        return 0;
    }
}

using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;
using Text = XamlA11y.Core.Report.Text;

namespace XamlA11y.Cli;

internal static class Usage
{
    /// <summary>
    /// `prototype/WinUiOracle/facts/winui-names.txt` 的列數 —— 那份凍結表就是 WinUI 那幾組的真相源。
    ///
    /// ⚠ **這個數字寫在這裡，但不是「手寫的」**：`CliTests.The_winui_probe_count_is_not_typed_by_hand`
    /// 逐次拿那個檔的實際列數來對，對不上就紅。凍結表多幾列而這裡沒跟著改，CI 會擋。
    /// （0.3.0 發出去的時候這裡還寫著 143，而實際是 174 —— 那一版的 `rules` 對使用者說了一句假話。）
    /// </summary>
    private const int WinUiProbes = 436;

    /// <summary>
    /// `prototype/AvaloniaOracle/facts/avalonia-names.txt` 的 `name|` 列數（一支探針一列）。
    /// 跟 <see cref="WinUiProbes"/> 同一條規矩：`CliTests.The_avalonia_probe_count_is_not_typed_by_hand` 逐次對。
    /// </summary>
    private const int AvaloniaProbes = 149;

    /// <summary>
    /// `prototype/MauiOracle/facts/maui-names.txt` 的 `peer|[count]|N declared`（宣告的探針數）。
    /// 同一條規矩：`CliTests.The_maui_probe_count_is_not_typed_by_hand` 逐次對。
    /// </summary>
    private const int MauiProbes = 130;

    public static void Print(TextWriter o) => o.WriteLine("""
        xamla11y — static accessibility audit for XAML: WPF, WinUI/UWP, Avalonia and .NET MAUI

        usage:
          xamla11y audit <folder | .csproj | .vbproj | .sln | .slnx | .xaml | .axaml> [options]
          xamla11y fix <folder | .csproj | .vbproj | .sln | .slnx | .xaml> [--write] [--guess]
                                             name what already has a label, a text or a ToolTip; shows the changes, --write makes them
                                             (WPF files only)
          xamla11y walk <file.xaml>          where Tab stops in this WPF file, in order, and what a screen reader says there
          xamla11y recording <screen.json> <expected-fingerprint.json> <expectations.json> [--json <report>]
                                            audit an existing keyboard recording and its accessibility tree
          xamla11y --screen <screen.json> --expect-fingerprint <fp.json> --expectations <e.json>
                                            the same thing, in the spelling all four tools share; --screen can be
                                            given more than once, one per combination (no --json; the worst one wins)
          xamla11y rules [--lang zh-Hant]    what it looks for, why, and how to fix it
                                            (also as a flag: xamla11y --rules, to match the other three tools)
          xamla11y --version

        what to check:
          --standard <id>          wcag22 (default), wcag21, wcag20, en301549, en301549-v4, section508
          --level A|AA             AA (default) includes A
          --only <file|folder>     only report these; the rest is still read for styles (repeatable)
          --exclude <text>         skip files whose path contains this (repeatable)
          --config <file>          default: xamla11y.config.json in <root>

        when to fail:
          --baseline <file>        only report findings that are not in this file
          --write-baseline <file>  record today's findings as known and exit
          --prune-baseline         drop what is no longer found from --baseline; accepts nothing new
          --fail-on fail|warn      lowest severity that fails the run (default: fail)
          --min-coverage <0-100>   exit 3 when less than this share could be judged (default: 60)

        reports:
          --lang en|zh-Hant        language of the console, Markdown and HTML (default: en)
          --title <text>           heading of the HTML report (default: the name of the folder)
          --html <file>            one page for people: why, how to fix, what NVDA says, manual checks
          --md <file>              Markdown summary (for a PR comment)
          --json <file>            everything
          --sarif <file>           SARIF 2.1.0 for code scanning
          --msbuild                also print MSBuild diagnostics (XA0001 gated, XA0002 not gated, XA0003 not trustworthy)

        exit codes:
          0 pass   1 findings at or above --fail-on   2 usage, config or input error   3 result not trustworthy

        audit reads WPF, WinUI/UWP, Avalonia and .NET MAUI (measured on Windows) files; which rule groups run on
        which framework, and why: xamla11y rules. walk and fix read WPF files only.
        Suppress one element with a comment right before it (the reason is required):
          <!-- xamla11y-ignore: decorative, the row itself is the control -->
        """);

    /// <param name="invokedAs">使用者實際打的那個字（<c>rules</c> 或 <c>--rules</c>）。
    /// 訊息永遠寫 rules 的話，打 --rules 的人會以為這個旗標不支援。</param>
    public static int Rules(string[] args, TextWriter o, TextWriter stderr, string invokedAs = "rules")
    {
        var lang = args switch { [] => Lang.En, ["--lang", var id] => Lang.ById(id), _ => null };
        if (lang is null) { stderr.WriteLine($"usage: xamla11y {invokedAs} [--lang {Lang.Ids.Replace(", ", "|", StringComparison.Ordinal)}]"); return 2; }
        PrintRules(o, lang);
        return 0;
    }

    public static void PrintRules(TextWriter o, Lang lang)
    {
        if (lang.IsZh) o.WriteLine($"WCAG {Wcag.Version} 的成功準則，括號是等級。通過不等於符合規範：https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/%E6%A8%99%E6%BA%96%E5%B0%8D%E7%85%A7.md");
        else o.WriteLine($"WCAG {Wcag.Version} success criteria, level in brackets. Passing is not a claim of conformance: https://github.com/HSU-YU-MING/cornhsu-xamla11y/blob/main/docs/standards.md");
        foreach (var group in Kinds.Groups)
        {
            o.WriteLine();
            o.WriteLine($"── {lang.GroupTitle(group)} ──");
            foreach (var k in Kinds.All.Where(k => k.Group == group.Id)) One(k);
        }

        o.WriteLine();
        // ⚠⚠ 這兩個清單一律**算出來**，不要改回手打的。
        //   2026-12-17 實際發生過：target-size 接上 WinUI 之後，這一段還寫著
        //   「名稱那四組」、「七輪、143 支探針」，而且把**點擊目標大小列進「一條都不跑」**
        //   那一串 —— 而它正是剛開始跑的那一組。使用者讀到的是一句假話，
        //   而那一版已經發出去了（0.3.0）。`CliTests` 釘的是**標籤**（「只查名稱」），
        //   釘不到數字與清單，所以漂了也不會紅（坑 68／115 的同一個形狀）。
        //   `Trust` 那句「N 組跑了、M 組沒跑」早就是算的，這裡跟它同一個真相源。
        var ran = Kinds.StaticChecks.Where(c => WinUiRules.Ran.Contains(c.Id)).ToArray();
        var skipped = Kinds.StaticChecks.Where(c => !WinUiRules.Ran.Contains(c.Id)).ToArray();
        var avRan = Kinds.StaticChecks.Where(c => AvaloniaRules.Ran.Contains(c.Id)).ToArray();
        var avSkipped = Kinds.StaticChecks.Where(c => !AvaloniaRules.Ran.Contains(c.Id)).ToArray();
        var mauiRan = Kinds.StaticChecks.Where(c => MauiRules.Ran.Contains(c.Id)).ToArray();
        var mauiSkipped = Kinds.StaticChecks.Where(c => !MauiRules.Ran.Contains(c.Id)).ToArray();
        o.WriteLine($"── {lang.T("frameworks", "框架")} ──");
        if (lang.IsZh)
        {
            o.WriteLine("  讀                    WPF");
            o.WriteLine(skipped.Length == 0
                ? $"  讀，{ran.Length} 組都查          WinUI／UWP（每一組都量過 WinUI，見下面）"
                : $"  讀，但只查 {ran.Length} 組       WinUI／UWP（量過的那幾組；其餘 {skipped.Length} 組不跑，見下面）");
            o.WriteLine(avSkipped.Length == 0
                ? $"  讀，{avRan.Length} 組都查          Avalonia（每一組都量過 Avalonia，見下面）"
                : $"  讀，但只查 {avRan.Length} 組       Avalonia（量過的那幾組；其餘 {avSkipped.Length} 組不跑，見下面）");
            o.WriteLine(mauiSkipped.Length == 0
                ? $"  讀，{mauiRan.Length} 組都查          .NET MAUI（每一組都量過，但只量了 Windows，見下面）"
                : $"  讀，但只查 {mauiRan.Length} 組       .NET MAUI（只量了 Windows；其餘 {mauiSkipped.Length} 組不跑，見下面）");
            o.WriteLine("  找到、點名、不稽核    Xamarin.Forms");
            o.WriteLine("  .xaml 與 .axaml 都會掃。.axaml 是 Avalonia 的慣用副檔名 —— 從來不看它的工具會對一個");
            o.WriteLine("  Avalonia 專案說「找不到 XAML 檔」，而那句話跟「你把路徑打錯了」長得一模一樣。");
            o.WriteLine();
            o.WriteLine("  這裡的名稱規則是對真的 WPF 視窗、UI Automation、Axe-Windows 與 NVDA 實查出來的。");
            o.WriteLine("  宣稱支援而沒有實查過，比不支援糟 —— 所以沒查過的框架是被點名，不是被猜；查過的才判。");
            o.WriteLine("  WinUI 的名稱是真的對 WinUI 量過的：「哪些控制項型別會從內容自動得到名稱」的預設");
            o.WriteLine("  AutomationPeer 跟 WPF 不一樣（WinUI 不會把巢狀內容攤平成一串字，WPF 會），所以開了一個");
            o.WriteLine($"  真的 WinUI 視窗、從外面讀 UI Automation 樹，十三輪、{WinUiProbes} 支探針");
            o.WriteLine("  （第九輪在那個視窗裡真的按 Tab、Enter 與空白鍵，量鍵盤停在哪、按下去會不會觸發；");
            o.WriteLine("  第十輪拍下焦點移進來前後的畫面比像素；第十一輪把 .resw 編進去，量 x:Uid 帶進來的名稱；");
            o.WriteLine("  第十二輪量明寫的名稱、LabeledBy 與內容三者誰贏；第十三輪量系統樣式（AccentButtonStyle…）改了什麼）。");
            o.WriteLine($"  量過、會跑的那 {ran.Length} 組：{string.Join("、", ran.Select(c => c.Zh))}。");
            if (skipped.Length > 0)
            {
                o.WriteLine($"  其餘那 {skipped.Length} 組（{string.Join("、", skipped.Select(c => c.Zh))}）還是只對 WPF 查過、一條都不跑");
                o.WriteLine("  —— 所以整包都是 WinUI 的專案照樣回 exit 3：量過那幾組的 finding 是真的，其餘那幾組的沉默不是通過。");
            }
            else
                o.WriteLine("  WinUI 的檔跟 WPF 的一樣算進「分析得到的」那一份；判得出來的比例低於 --min-coverage 照樣 exit 3。");
            o.WriteLine();
            o.WriteLine("  Avalonia 的名稱也是對 Avalonia 量的：開一個 headless 的 Avalonia 12（FluentTheme），直接問每個");
            o.WriteLine($"  控制項的 AutomationPeer 名稱是什麼、Tab 停在哪一個，{AvaloniaProbes} 支探針。它跟 WPF 一樣會把巢狀內容");
            o.WriteLine("  攤平成一串字，但 Expander 的焦點停在標題那顆鈕上、TreeViewItem 的 Header 不是名稱、MenuItem 只認");
            o.WriteLine("  字串的 Header，而 Label.Target、Watermark、ToolTip 都不給名稱。");
            o.WriteLine("  點擊目標大小也是對 Avalonia 量的：FluentTheme 會把一些控制項撐大（CheckBox、ComboBox 的高撐到 32，");
            o.WriteLine("  TextBox 撐到 64×32），跟 WPF、WinUI 都不一樣；RadioButton 明寫 20 就是 20。");
            o.WriteLine("  名稱含畫面的字、名稱一樣也對 Avalonia 量過：Content=\"_Save\" 畫出來是 Save、名稱卻留著底線");
            o.WriteLine("  （RepeatButton 不拿），Tab 真的按過一遍，IsTabStop、Focusable、IsEnabled、IsVisible 是 False 的會跳過。");
            o.WriteLine("  鍵盤三組也是真的按 Tab、Enter、空白鍵量的：ContentControl、UserControl 要寫 Focusable=\"True\" 才停，");
            o.WriteLine("  停得到的 Border、ContentControl 寫了 AutomationProperties.Name 也不在自動化樹上（WinUI 相反）。");
            o.WriteLine("  焦點看得見是比焦點移進來前後的像素：FocusAdorner=\"{x:Null}\" 讓 Button、CheckBox、Slider 等看不見焦點，");
            o.WriteLine("  TextBox、ComboBox、NumericUpDown、ListBox 自己的框還會變色；FocusAdorner 不會從容器往下傳。");
            if (avSkipped.Length == 0)
                o.WriteLine($"  {avRan.Length} 組都在 Avalonia 上跑；套 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme 的檔算進分析得到的那一份，套別的主題（或上面沒有 App.axaml）的不算，那種專案照樣回 exit 3。");
            else
            {
                o.WriteLine($"  在 Avalonia 上會跑的 {avRan.Length} 組：{string.Join("、", avRan.Select(c => c.Zh))}。");
                o.WriteLine($"  其餘那 {avSkipped.Length} 組一條都不跑，所以整包都是 Avalonia 的專案照樣回 exit 3。");
            }
            o.WriteLine("  量的是 AutomationPeer 那一層；它再交給 UIA、AT-SPI、NSAccessibility 的那一段沒量過。");
            o.WriteLine("  SimpleTheme 也量過：名稱、鍵盤、畫面的字跟 FluentTheme 一樣；大小與焦點各有自己的表（CheckBox、TextBox");
            o.WriteLine("  不撐大，Slider 寬撐到 40；ComboBox 關掉 FocusAdorner 就看不見焦點）。");
            o.WriteLine("  SemiTheme 也量過（Semi.Avalonia 12.0.1、12.1.0.1、12.2.0 一樣）：TabItem 的 Header 不是名稱（Content 才是）、SplitButton");
            o.WriteLine("  自己拿不到焦點（停在裡面那兩顆鈕上）、RepeatButton 的存取鍵按得下去、按鈕與輸入框的高撐到 32，各照自己的表判。");
            o.WriteLine("  FluentAvaloniaTheme（3.1.0）與 SukiTheme（7.0.1，疊在 FluentTheme 上一樣）也量過，大小、鍵盤、焦點、畫面的字各照自己的表；");
            o.WriteLine("  SukiTheme 的 TabItem 跟 SemiTheme 一樣看 Content。Semi 的附屬主題（UrsaSemiTheme、AvaloniaEditSemiTheme）與 DialogHostStyles");
            o.WriteLine("  疊上去重量逐列相同，可以一起擺；UrsaSemiTheme 改了它的 ToolBar、ButtonGroup 裡的控制項，那些照舊不判。");
            o.WriteLine("  App.axaml 套的不是 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme、或檔案上面沒有 App.axaml 的，名稱一律不判。");
            o.WriteLine();
            o.WriteLine("  .NET MAUI 的名稱是在 Windows 上量的：一個 WinUI 3 視窗裡放 MAUI 的控制項，從外面讀 UI Automation 樹，");
            o.WriteLine($"  {MauiProbes} 支探針。SemanticProperties.Description 蓋過一切；舊的 AutomationProperties.Name、LabeledBy 在");
            o.WriteLine("  Windows 上什麼都不做；ToolTipProperties.Text 不是名稱；Entry 看 Placeholder、Picker 看 Title；");
            o.WriteLine("  CheckBox、Switch、Slider、ImageButton 只能靠 Description；用 ItemTemplate 的 CollectionView 每一項念型別名，");
            o.WriteLine("  除非範本最外層有 Description；ToolbarItem 與選單的項目只認 Text（Description 沒有作用）；");
            o.WriteLine("  TableView 的每一格都念自己的型別名，不管寫了什麼；SwipeItem 上不了 UI Automation 樹。");
            o.WriteLine("  其餘幾組在同一個視窗裡另開一頁量：明寫 WidthRequest=\"20\" 的 CheckBox 排出來是 120×32、RadioButton 寬 120、");
            o.WriteLine("  Entry 與 Editor 64×32，其餘就是 20（寫了 MinimumWidthRequest 就沒有下限）；StackLayout 的 Spacing 預設 0；");
            o.WriteLine("  真的按 Tab、Enter、空白鍵量過：掛 TapGestureRecognizer 的 Label、Image、Border、Grid、各種 Layout 一個都停不到；");
            o.WriteLine("  MAUI 10 沒有 IsTabStop、TabIndex，也沒有關掉焦點框的開關（拍過焦點移進來前後的像素，只有 Stepper 的外框不變），");
            o.WriteLine("  所以 Tab 到不了、停到了卻沒聲音、焦點看得見這三組跑了也幾乎沒有候選；Description 是名稱、畫面照樣畫 Text。");
            if (mauiSkipped.Length == 0)
            {
                o.WriteLine($"  {mauiRan.Length} 組都在 .NET MAUI 上跑，但只量了 Windows，所以只有上面的專案檔以 Windows 為目標（目標框架寫了 -windows）的 MAUI 檔");
                o.WriteLine("  才算進分析得到的那一份；只出 Android、iOS 的 MAUI 專案照樣回 exit 3。");
            }
            else
                o.WriteLine($"  在 .NET MAUI 上會跑的 {mauiRan.Length} 組：{string.Join("、", mauiRan.Select(c => c.Zh))}；其餘 {mauiSkipped.Length} 組一條都不跑，所以整包都是 MAUI 的專案照樣回 exit 3。");
            o.WriteLine("  Android（TalkBack）、iOS 與 Mac Catalyst（VoiceOver）走的是別的 handler，沒量過 —— finding 講的都是「在 Windows 上」。");
        }
        else
        {
            o.WriteLine("  reads                        WPF");
            o.WriteLine(skipped.Length == 0
                ? $"  reads, all {ran.Length} groups          WinUI/UWP (every group was measured on WinUI, see below)"
                : $"  reads, {ran.Length} groups only         WinUI/UWP (the groups measured on WinUI; the other {skipped.Length} do not run, see below)");
            o.WriteLine(avSkipped.Length == 0
                ? $"  reads, all {avRan.Length} groups          Avalonia (every group was measured on Avalonia, see below)"
                : $"  reads, {avRan.Length} groups only         Avalonia (the groups measured on Avalonia; the other {avSkipped.Length} do not run, see below)");
            o.WriteLine(mauiSkipped.Length == 0
                ? $"  reads, all {mauiRan.Length} groups          .NET MAUI (every group was measured, on Windows only, see below)"
                : $"  reads, {mauiRan.Length} groups only         .NET MAUI (measured on Windows only; the other {mauiSkipped.Length} do not run, see below)");
            o.WriteLine("  found, named, not audited    Xamarin.Forms");
            o.WriteLine("  Both .xaml and .axaml are scanned. .axaml is Avalonia's own extension, and a tool that");
            o.WriteLine("  never looks at it tells an Avalonia project 'no XAML files found' — which reads exactly");
            o.WriteLine("  like 'you gave me the wrong path'.");
            o.WriteLine();
            o.WriteLine("  The naming rules here were checked against real WPF windows, UI Automation, Axe-Windows");
            o.WriteLine("  and NVDA. Claiming a framework without checking it is worse than not supporting it, so a");
            o.WriteLine("  framework that has not been checked is named rather than guessed at; only what was measured");
            o.WriteLine("  gets judged.");
            o.WriteLine("  WinUI naming really was measured against WinUI: which control types get a name from their");
            o.WriteLine("  content differs by default AutomationPeer (WinUI does not flatten nested content into one");
            o.WriteLine("  string, WPF does), so a real WinUI window was opened and its UI Automation tree read from");
            o.WriteLine($"  outside — thirteen rounds, {WinUiProbes} probes (the ninth pressed real Tab, Enter and Space");
            o.WriteLine("  keys in that window, to see where the keyboard stops and what a key press activates; the");
            o.WriteLine("  tenth compared pixels before and after focus moved in; the eleventh compiled .resw files in,");
            o.WriteLine("  to measure the names x:Uid brings; the twelfth, which of an explicit name, LabeledBy and the");
            o.WriteLine("  content wins; the thirteenth, what system styles such as AccentButtonStyle change).");
            o.WriteLine($"  The {ran.Length} group(s) measured on WinUI, which do run: {string.Join(", ", ran.Select(c => c.En))}.");
            if (skipped.Length > 0)
            {
                o.WriteLine($"  The other {skipped.Length} ({string.Join(", ", skipped.Select(c => c.En))}) are still WPF-only");
                o.WriteLine("  measurements and do not run at all, so a project that is entirely WinUI still gives exit 3:");
                o.WriteLine("  the findings from the measured groups are real, silence from the others is not a pass.");
            }
            else
            {
                o.WriteLine("  WinUI files count toward the share of the project this tool analyses, the same as WPF files;");
                o.WriteLine("  a project whose judged share is below --min-coverage still gives exit 3.");
            }
            o.WriteLine();
            o.WriteLine("  Avalonia naming was measured on Avalonia too: a headless Avalonia 12 (FluentTheme) asked each");
            o.WriteLine($"  control's AutomationPeer for its name and where Tab stops, {AvaloniaProbes} probes. It flattens nested");
            o.WriteLine("  content into one string like WPF, but an Expander's focus stops on its header button, a");
            o.WriteLine("  TreeViewItem's Header is not its name, a MenuItem only takes a string Header, and Label.Target,");
            o.WriteLine("  Watermark and ToolTip give no name.");
            o.WriteLine("  Target size was measured on Avalonia too: FluentTheme raises some controls (a CheckBox or ComboBox");
            o.WriteLine("  to 32 high, a TextBox to 64x32), unlike both WPF and WinUI; a RadioButton written 20 wide stays 20.");
            o.WriteLine("  Visible text and same names were measured on Avalonia too: Content=\"_Save\" draws Save while the name");
            o.WriteLine("  keeps the underscore (not on a RepeatButton), and real Tab presses skip IsTabStop, Focusable, IsEnabled");
            o.WriteLine("  and IsVisible set to False.");
            o.WriteLine("  The keyboard groups were measured with real Tab, Enter and Space presses: a ContentControl or UserControl");
            o.WriteLine("  stops only with Focusable=\"True\", and a focusable Border or ContentControl stays out of the automation");
            o.WriteLine("  tree even with an AutomationProperties.Name (WinUI puts it in).");
            o.WriteLine("  Visible focus compares the pixels before and after focus arrives: FocusAdorner=\"{x:Null}\" hides it on a");
            o.WriteLine("  Button, CheckBox, Slider and others, while a TextBox, ComboBox, NumericUpDown or ListBox still recolours");
            o.WriteLine("  its own border; FocusAdorner is not inherited from a container.");
            if (avSkipped.Length == 0)
                o.WriteLine($"  All {avRan.Length} groups run on Avalonia files. Those under FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme count toward the share this tool analyses; those under another theme (or with no App.axaml above them) do not, so such a project still gives exit 3.");
            else
            {
                o.WriteLine($"  The {avRan.Length} group(s) measured on Avalonia, which do run: {string.Join(", ", avRan.Select(c => c.En))}.");
                o.WriteLine($"  The other {avSkipped.Length} do not run at all, so a project that is entirely Avalonia still gives exit 3.");
            }
            o.WriteLine("  What was measured is the AutomationPeer layer; how it is handed to UIA, AT-SPI or");
            o.WriteLine("  NSAccessibility was not. SimpleTheme was measured too: names, the keyboard and drawn text match");
            o.WriteLine("  FluentTheme; sizes and focus have their own tables (no minimum for a CheckBox or TextBox, a Slider");
            o.WriteLine("  grows to 40 wide; a ComboBox with FocusAdorner off shows no focus). SemiTheme was measured too");
            o.WriteLine("  (Semi.Avalonia 12.0.1, 12.1.0.1 and 12.2.0 alike): a TabItem's Header is not its name (its Content is), a SplitButton never");
            o.WriteLine("  takes focus itself (its inner buttons do), a RepeatButton's access key works, and buttons and input boxes");
            o.WriteLine("  grow to 32 high; each uses its own table. FluentAvaloniaTheme (3.1.0) and SukiTheme (7.0.1, the same on top of");
            o.WriteLine("  FluentTheme) were measured too, with their own tables for sizes, the keyboard, focus and drawn text; under");
            o.WriteLine("  SukiTheme a TabItem is named by its Content, as under SemiTheme. Semi's companion themes (UrsaSemiTheme,");
            o.WriteLine("  AvaloniaEditSemiTheme) and DialogHostStyles measured the same when stacked, so they may sit alongside;");
            o.WriteLine("  UrsaSemiTheme restyles controls inside its ToolBar and ButtonGroup, and those are still not judged.");
            o.WriteLine("  Under an App.axaml that is not FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, or none, names are not judged.");
            o.WriteLine();
            o.WriteLine("  .NET MAUI naming was measured on Windows: MAUI controls in a WinUI 3 window, the UI Automation tree");
            o.WriteLine($"  read from outside, {MauiProbes} probes. SemanticProperties.Description wins over everything; the old");
            o.WriteLine("  AutomationProperties.Name and LabeledBy do nothing on Windows; ToolTipProperties.Text is not a name;");
            o.WriteLine("  an Entry takes its Placeholder and a Picker its Title; a CheckBox, Switch, Slider or ImageButton has only");
            o.WriteLine("  its Description; and every item of a CollectionView with an ItemTemplate reads as a type name unless");
            o.WriteLine("  the template's root has a Description; a ToolbarItem or a menu item is named only by its Text");
            o.WriteLine("  (Description does nothing on it); every cell of a TableView reads its own type name whatever it sets;");
            o.WriteLine("  and a SwipeItem never reaches the UI Automation tree.");
            o.WriteLine("  The other groups were measured on a second page in the same window: a CheckBox written WidthRequest=\"20\"");
            o.WriteLine("  lays out 120x32, a RadioButton 120 wide, an Entry or Editor 64x32, the rest 20 (MinimumWidthRequest turns");
            o.WriteLine("  the floor off); StackLayout Spacing defaults to 0; real Tab, Enter and Space presses never stop on a Label,");
            o.WriteLine("  Image, Border, Grid or layout with a TapGestureRecognizer; MAUI 10 has no IsTabStop, no TabIndex and no");
            o.WriteLine("  switch that turns the focus visual off (pixels compared before and after focus: only the Stepper frame stays the same), so");
            o.WriteLine("  tab order, silent stops and visible focus run but almost never have candidates; a Description is the name");
            o.WriteLine("  while the Text is still drawn.");
            if (mauiSkipped.Length == 0)
            {
                o.WriteLine($"  All {mauiRan.Length} groups run on .NET MAUI files, but they were measured on Windows only, so MAUI files count toward");
                o.WriteLine("  the share this tool analyses only when the project file above them targets Windows (a -windows target");
                o.WriteLine("  framework); a MAUI project that targets only Android and iOS still gives exit 3.");
            }
            else
                o.WriteLine($"  The {mauiRan.Length} group(s) that run on .NET MAUI: {string.Join(", ", mauiRan.Select(c => c.En))}; the other {mauiSkipped.Length} do not run at all, so a project that is entirely MAUI still gives exit 3.");
            o.WriteLine("  Android (TalkBack), iOS and Mac Catalyst (VoiceOver) use other handlers and were not measured: findings say \"on Windows\".");
        }

        void One(Kind k)
        {
            o.WriteLine($"{k.Slug,-18} {Text.Slug(k.Default),-4}  WCAG {k.WcagWithLevels}");
            o.WriteLine($"    {lang.Title(k)}{lang.T(". ", "。")}{lang.Help(k)}");
            o.WriteLine(lang.T("    Examples: ", "    寫法範例：") + k.Uri(lang.IsZh));
            o.WriteLine($"    {string.Join("; ", Core.Analysis.Standard.All.Where(s => s.HasClauses).Select(s => (s.Title, Clauses: s.ClausesOf(k.Criteria.Where(s.Has), k.NameIsEmpty))).Where(x => x.Clauses.Count > 0).Select(x => $"{x.Title}: {string.Join(", ", x.Clauses)}"))}");
        }
    }
}

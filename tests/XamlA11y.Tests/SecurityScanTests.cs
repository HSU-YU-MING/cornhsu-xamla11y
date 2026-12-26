using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;
using XamlA11y.Core.Rules;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Tests;

/// <summary>
/// 2026-12-25 自動安全審查抓到的那一批：PR 送進來的檔案讓 CI 跑不完（二次方、指數），
/// 以及路徑、連結、指令格式的那幾個。複雜度的照 `Kit.Growth` 的規矩比成長的次方，不看時鐘；
/// 兩個數字（乾淨安靜、變異在場）寫在每一條上面（加壓那一個這一批沒量）。「變異在場」= 這一批修之前的程式碼（main 的 HEAD）。
/// </summary>
public sealed class SecurityScanTests
{
    // ───────────────────────── 量的工具 ─────────────────────────

    private const string AvaloniaNs = "xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";
    private const string WinUiNs = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";
    private const string MauiNs = "xmlns=\"http://schemas.microsoft.com/dotnet/2021/maui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"";

    /// <summary>
    /// n 與 4n 各稽核一次，回成長的次方。讀檔、解析不計時（`Project.Load` 在準備那一段），只量 `Auditor.Run`；
    /// <paramref name="load"/> 的話連 `Project.Load` 一起量（讀 C# 的那幾條，工作在載入的時候做）。
    /// </summary>
    private static double Audits(Func<int, (string File, string Text)[]> files, int small, int times = 3, bool load = false)
    {
        var folders = new Dictionary<int, Folder>();
        try
        {
            return Kit.Growth(n =>
            {
                if (!folders.TryGetValue(n, out var f))
                {
                    f = new Folder();
                    foreach (var (file, text) in files(n)) f.Add(file, text);
                    folders[n] = f;
                }
                if (load) return () => Auditor.Run(Project.Load(f.Root, []));
                var project = Project.Load(f.Root, []);
                return () => Auditor.Run(project);
            }, small, times: times, threadCpu: true);
        }
        finally
        {
            foreach (var f in folders.Values) f.Dispose();
        }
    }

    /// <summary>同上，只有一份 WPF 的 XAML（不碰磁碟）。</summary>
    private static double Wpf(Func<int, string> xaml, int small, int times = 3) =>
        Kit.Growth(n =>
        {
            var project = Project.FromText(xaml(n));
            return () => Auditor.Run(project);
        }, small, times: times, threadCpu: true);

    private static string Many(int n, Func<int, string> each) => string.Concat(Enumerable.Range(0, n).Select(each));

    private static (string, string)[] Avalonia(string body) =>
        [("A/App.axaml", $"<Application {AvaloniaNs}><Application.Styles><FluentTheme/></Application.Styles></Application>"),
         ("A/V.axaml", $"<UserControl x:Class=\"A.V\" {AvaloniaNs}><StackPanel>{body}</StackPanel></UserControl>")];

    private static (string, string)[] WinUi(string body, string resources = "") =>
        [("U/Page.xaml", $"<Page {WinUiNs}><Page.Resources>{resources}</Page.Resources><StackPanel>{body}</StackPanel></Page>")];

    private static (string, string)[] Maui(string body, params (string, string)[] more) =>
        [("M/P.xaml", $"<ContentPage {MauiNs}><VerticalStackLayout>{body}</VerticalStackLayout></ContentPage>"), .. more];

    /// <summary>門檻預設 1.5（跟 `Many_fields_are_not_quadratic` 一樣）；變異在場量起來離 1.5 太近的，自己訂一個擺在兩個數字中間的。</summary>
    private static void NotQuadratic(double growth, string what, string measured, double threshold = Kit.Quadratic - 0.5) =>
        Assert.True(growth < threshold, $"{what} 的成長次方是 {growth:0.00}（{measured}、門檻 {threshold}、二次方是 {Kit.Quadratic}）");

    // ───────────────────────── 每個候選掃整份文件的那一類 ─────────────────────────

    [Fact]
    public void Avalonia_mouse_only_candidates_are_not_quadratic()
    {
        // F1：同一個動作以前每個候選掃整份文件、每個節點還配一個字串。ActionIndex 一份文件建一次。
        // 兩個數字（800 → 3,200，CPU）：乾淨安靜 0.79～0.98、**變異在場 1.69**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => Avalonia(Many(n, i => $"<Border PointerPressed=\"H{i}\"/>")), 800), "800 → 3,200 個只能用滑鼠的 Border", "乾淨 0.79～0.98、變異 1.69");
    }

    [Fact]
    public void Avalonia_names_are_not_quadratic()
    {
        // F8、F14：LabeledBy 指不到的、有 Name 沒名稱的，以前每一個掃整份文件找名字。現在一份文件一張名字表。
        // 兩個數字（800 → 3,200，CPU）：乾淨安靜 0.99～1.15、**變異在場 1.89**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => Avalonia(Many(n, i => $"<Button Name=\"b{i}\"/><Button AutomationProperties.LabeledBy=\"{{#z{i}}}\"/>")), 800), "800 → 3,200 對沒有名稱的按鈕", "乾淨 0.99～1.15、變異 1.89");
    }

    [Fact]
    public void WinUi_mouse_only_candidates_are_not_quadratic()
    {
        // F30：同 F1，WinUI 那一支。
        // 兩個數字（800 → 3,200，CPU）：乾淨安靜 0.94～1.03、**變異在場 1.78**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => WinUi(Many(n, i => $"<Border Tapped=\"H{i}\"/>")), 800), "800 → 3,200 個只能用滑鼠的 Border", "乾淨 0.94～1.03、變異 1.78");
    }

    [Fact]
    public void WinUi_styles_are_looked_up_not_scanned()
    {
        // F11：以前每一次找樣式（每個元素、每一步 BasedOn）都掃全部的樣式。現在一張表。
        // 兩個數字（400 → 1,600，CPU）：乾淨安靜 1.03～1.13、**變異在場 1.62**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => WinUi(Many(n, i => $"<Button Style=\"{{StaticResource s{i}}}\" Content=\"b{i}\"/>"),
            Many(n, i => $"<Style x:Key=\"s{i}\" TargetType=\"Button\"><Setter Property=\"IsTabStop\" Value=\"False\"/></Style>")), 400), "400 → 1,600 份具名樣式", "乾淨 1.03～1.13、變異 1.62", Kit.Quadratic - 0.6);
    }

    [Fact]
    public void Maui_tap_gestures_and_templates_are_not_quadratic()
    {
        // F41：同 F1，MAUI 那一支；F4：找不到的 ItemTemplate 資源以前每一個都把祖先的子元素與資源整個掃一遍。
        // 兩個數字（800 → 3,200，CPU）：乾淨安靜 0.82～0.99、**變異在場 2.13**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => Maui(Many(n, i => $"<Label Text=\"t{i}\"><Label.GestureRecognizers><TapGestureRecognizer Tapped=\"H{i}\"/></Label.GestureRecognizers></Label><CollectionView ItemTemplate=\"{{StaticResource m{i}}}\"/>")), 800),
            "800 → 3,200 個點擊手勢與清單", "乾淨 0.82～0.99、變異 2.13");
    }

    [Fact]
    public void Maui_implicit_styles_are_not_matched_per_element()
    {
        // F9、F34：每個元素以前對同型別的每一份隱含樣式各問一次（還不記答案）。
        // 兩個數字（300 → 1,200，CPU）：乾淨安靜 0.87～1.08、**變異在場 1.87**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => Maui(Many(n, i => $"<Button Text=\"b{i}\"/>"),
            ("M/Styles.xaml", $"<ResourceDictionary {MauiNs}>{Many(n, i => $"<Style TargetType=\"Button\"><Setter Property=\"TextColor\" Value=\"Red\"/></Style>")}</ResourceDictionary>")), 300),
            "300 → 1,200 份隱含樣式配同樣多的按鈕", "乾淨 0.87～1.08、變異 1.87");
    }

    [Fact]
    public void Disabled_named_controls_are_not_quadratic()
    {
        // F5：ChangesLater 以前每一個停用的具名控制項都掃整份文件找誰會改它。現在一份文件一張 Aims。
        // 兩個數字（1,000 → 4,000，CPU）：乾淨安靜 1.08～1.20、**變異在場 1.71**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Wpf(n => Kit.Window(Many(n, i => $"<TextBox x:Name=\"t{i}\" IsEnabled=\"False\"/>")), 1_000), "1,000 → 4,000 個停用的輸入框", "乾淨 1.08～1.20、變異 1.71");
    }

    [Fact]
    public void Shown_text_under_named_panels_is_not_quadratic()
    {
        // F42：SingleShownText 以前對每一層具名的祖先掃整份文件兩次。
        // 兩個數字（1,000 → 4,000，CPU）：乾淨安靜 0.65～1.03、**變異在場 1.90**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Wpf(n => Kit.Window(Many(n, i => $"<Button AutomationProperties.Name=\"S{i}\"><Grid x:Name=\"p{i}\"><TextBlock Text=\"S{i}\"/></Grid></Button>")), 1_000), "1,000 → 4,000 顆按鈕", "乾淨 0.65～1.03、變異 1.90");
    }

    [Fact]
    public void Untabbable_named_controls_are_not_quadratic()
    {
        // F17：not-in-tab-order 以前每一個都掃整份文件找指著它的 Label。
        // 兩個數字（2,000 → 8,000，CPU）：乾淨安靜 0.37～0.59、**變異在場 1.91～1.96**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Wpf(n => Kit.Window(Many(n, i => $"<Button x:Name=\"b{i}\" IsTabStop=\"False\" Content=\"x{i}\"/>")), 2_000), "2,000 → 8,000 顆移出 Tab 的按鈕", "乾淨 0.37～0.59、變異 1.91～1.96");
    }

    [Fact]
    public void Small_targets_in_one_wide_panel_are_not_quadratic()
    {
        // F28：Neighbours 以前用 ElementsBeforeSelf().LastOrDefault 找前一個（從頭走）。坑 40 的同一個形狀。
        // 兩個數字（2,000 → 8,000，CPU）：乾淨安靜 1.04～1.07、**變異在場 2.04**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Wpf(n => Kit.Window(Many(n, i => $"<Button Width=\"10\" Height=\"10\" Content=\"x{i}\"/>")), 2_000), "2,000 → 8,000 顆小按鈕", "乾淨 1.04～1.07、變異 2.04");
    }

    [Fact]
    public void Same_label_name_in_many_templates_is_not_quadratic()
    {
        // F25：FindNamed 以前把同名的每一個元素都試一次、每一次往上走到範本。現在一份文件一張（範圍, 名字）表。
        // 兩個數字（500 → 2,000，CPU）：乾淨安靜 0.84～1.14、**變異在場 1.69**（這一批修之前的 main）。加壓沒有另外量。
        //   形狀：名字 a 只住在 n 份範本裡，n 個輸入框從外面（根的名稱範圍）找 a —— 以前每一次都把 n 個 a 試過一遍、一個都不算。
        NotQuadratic(Wpf(n => Kit.Window(Many(n, _ => "<TextBox AutomationProperties.LabeledBy=\"{Binding ElementName=a}\"/><ContentControl><ContentControl.Template><ControlTemplate><Label x:Name=\"a\" Content=\"User\"/></ControlTemplate></ContentControl.Template></ContentControl>")), 500),
            "500 → 2,000 份範本", "乾淨 0.84～1.14、變異 1.69");
    }

    [Fact]
    public void A_shared_content_panel_is_read_once()
    {
        // F3：VisibleText 以前每一次都把面板底下每個元素往上走到面板，而且不記答案。
        // 兩個數字（300 → 1,200，CPU）：乾淨安靜 0.85～1.00、乾淨加壓（同時跑整個套件）0.95～1.06、**變異在場 1.82**（這一批修之前的 main）。
        //   ⚠ 有一次整個套件跑到 1.52 紅了 —— 那時旁邊另一個 testhost 正因為堆疊溢位當掉、寫傾印檔；重跑 4 次都在 1.06 以下。
        //   形狀：內容是同一個資源面板、面板裡的字全是空的（以前要整個走完才知道沒有字）。
        NotQuadratic(Wpf(n => Kit.Window(Many(n, _ => "<Button Content=\"{StaticResource p}\"/>"),
            $"<StackPanel x:Key=\"p\">{Many(n, _ => "<Border><TextBlock/></Border>")}</StackPanel>"), 300), "300 → 1,200 顆共用一個面板的按鈕", "乾淨 0.85～1.00、變異 1.82");
    }

    // ───────────────────────── 樣式 ─────────────────────────

    [Fact]
    public void Trigger_setters_are_indexed_once_per_style()
    {
        // F43、F26：每一顆按鈕以前把樣式裡每一個觸發器的 Setter 都走一次。
        // 兩個數字（2,000 → 8,000，CPU）：乾淨安靜 1.04～1.13、**變異在場 1.88**（這一批修之前的 main）。加壓沒有另外量。
        //   形狀：同一個容器裡同名、做不同事的按鈕（名稱一樣那一組會問每一顆「會不會輪流出現」）。
        NotQuadratic(Wpf(n => Kit.Window(Many(n, i => $"<Button Click=\"a{i}\" Content=\"Save\"/>"),
            $"<Style TargetType=\"Button\"><Style.Triggers><Trigger Property=\"IsMouseOver\" Value=\"True\">{Many(n, i => $"<Setter Property=\"Tag\" Value=\"{i}\"/>")}</Trigger></Style.Triggers></Style>"), 2_000),
            "2,000 → 8,000 顆按鈕配同樣多的觸發器 Setter", "乾淨 1.04～1.13、變異 1.88");
    }

    [Fact]
    public void Styles_that_drop_the_focus_visual_are_not_compared_pairwise()
    {
        // F29：每一份拿掉焦點框的樣式以前跟專案裡每一份樣式比一次。
        // 兩個數字（500 → 2,000，CPU）：乾淨安靜 0.72～1.07、**變異在場 1.86**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Wpf(n => Kit.Window("<Button Content=\"x\"/>", Many(n, i => $"<Style x:Key=\"s{i}\" TargetType=\"Button\"><Setter Property=\"FocusVisualStyle\" Value=\"{{x:Null}}\"/></Style>")), 500),
            "500 → 2,000 份拿掉焦點框的樣式", "乾淨 0.72～1.07、變異 1.86");
    }

    [Fact]
    public void Uses_of_a_styled_project_class_are_not_quadratic()
    {
        // F46：同一個專案類別每用一次，以前就把它的隱含樣式重排、重新展開一次。
        // 兩個數字（1,500 → 6,000，CPU）：乾淨安靜 0.98～1.06、**變異在場 1.61**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => [("Main.xaml", Kit.Window(Many(n, _ => "<local:Card/>"), Many(n, i => $"<Style TargetType=\"local:Card\"><Setter Property=\"Tag\" Value=\"{i}\"/></Style>"))),
            ("Card.cs", "namespace App; public class Card : System.Windows.Controls.ContentControl { }")], 1_500), "1,500 → 6,000 次用同一個類別", "乾淨 0.98～1.06、變異 1.61", Kit.Quadratic - 0.65);
    }

    // ───────────────────────── 讀檔、程式碼 ─────────────────────────

    [Fact]
    public void Many_aliases_of_the_xaml_namespace_do_not_multiply_the_work()
    {
        // F21：Normalize 以前每一個帶 '{' 的屬性、對每一個 x 的別名各做一次取代（而且每一次都重設值）。
        // 兩個數字（1,000 → 4,000，CPU）：乾淨安靜 1.06～1.22、**變異在場 2.00**（這一批修之前的 main）。加壓沒有另外量。
        var growth = Kit.Growth(n =>
        {
            var xaml = $"<Window {Kit.Ns} {Many(n, i => $"xmlns:a{i}=\"http://schemas.microsoft.com/winfx/2006/xaml\" ")}><StackPanel>{Many(n, _ => "<TextBlock Tag=\"{a0:Null}\"/>")}</StackPanel></Window>";
            return () => SafeXml.Parse(xaml);
        }, 1_000, times: 3, threadCpu: true);
        NotQuadratic(growth, "1,000 → 4,000 個別名配同樣多的屬性", "乾淨 1.06～1.22、變異 2.00");
        // 照舊換得掉：最長的別名、短的別名當前綴的、不是別名的前綴
        var doc = SafeXml.Parse($"<Window {Kit.Ns} xmlns:xx=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:xxx=\"http://schemas.microsoft.com/winfx/2006/xaml\"><TextBlock Tag=\"{{xxx:Null}}\" Text=\"{{Binding A, Converter={{xx:Static B.C}}}}\" ToolTip=\"{{xxy:Null}}\"/></Window>");
        var t = doc.Root!.Elements().Single();
        Assert.Equal(("{x:Null}", "{Binding A, Converter={x:Static B.C}}", "{xxy:Null}"), ((string)t.Attribute("Tag")!, (string)t.Attribute("Text")!, (string)t.Attribute("ToolTip")!));
    }

    [Fact]
    public void Many_merged_dictionaries_are_not_deduplicated_pairwise()
    {
        // F40：FindThemes 以前每一筆都跟前面收到的每一筆比一次。
        // 兩個數字（1,000 → 4,000，CPU）：乾淨安靜 0.91～0.97、**變異在場 1.66**（這一批修之前的 main）。加壓沒有另外量。
        var growth = Kit.Growth(n =>
        {
            var xaml = $"<Window {Kit.Ns}><Window.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries>{Many(n, i => $"<ResourceDictionary Source=\"pack://application:,,,/Lib{i};component/Themes/Generic.xaml\"/>")}</ResourceDictionary.MergedDictionaries></ResourceDictionary></Window.Resources><Button Content=\"x\"/></Window>";
            return () => Project.FromText(xaml);
        }, 1_000, times: 3, threadCpu: true);
        NotQuadratic(growth, "1,000 → 4,000 份合併的字典", "乾淨 0.91～0.97、變異 1.66");
    }

    [Fact]
    public void Many_bases_of_one_class_are_not_quadratic()
    {
        // F20：同一個類別寫了很多個不同的基底，以前每一個都用 List.Contains 查重。
        // 兩個數字（8,000 → 32,000，CPU）：乾淨安靜 0.82～1.00、**變異在場 2.14**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => [("Main.xaml", Kit.Window("<Button Content=\"x\"/>")), ("Code.cs", "namespace App; " + Many(n, i => $"partial class C : B{i} {{ }} "))], 8_000, load: true),
            "8,000 → 32,000 個基底", "乾淨 0.82～1.00、變異 2.14");
    }

    [Fact]
    public void Types_that_end_without_a_brace_are_not_quadratic()
    {
        // F15：每一個型別以前都往後掃到下一個 '{' 或 ';'，一路沒有就是掃到檔尾。
        // 兩個數字（2,000 → 8,000，CPU）：乾淨安靜 0.84～0.91、**變異在場 2.00**（這一批修之前的 main）。加壓沒有另外量。
        NotQuadratic(Audits(n => [("Main.xaml", Kit.Window(Kit.NoteList)), ("Code.cs", "namespace App; class Vm { public List<A0> Notes { get; } } " + Many(n, i => $"class A{i}<T> where T : B "))], 2_000, load: true),
            "2,000 → 8,000 個沒有大括號的型別", "乾淨 0.84～0.91、變異 2.00");
    }

    [Fact]
    public void A_layered_base_graph_finishes()
    {
        // F2：私有的 ReadingOf 以前不記答案，k 個型別一層、每一層列下一層全部 k 個當基底，深度 8 就是 k^8 次。
        // ⚠ 這條守的是「會結束」：壞掉的時候是跑不完（k = 12 是 4 億次），不是變慢，所以沒有成長次方可以量。
        //   乾淨 0.31 秒；**變異在場 59 秒**（這一批修之前的 main，k = 12）。上限 10 秒：乾淨那邊 32 倍餘裕。
        const int k = 12;
        string Level(int level) => level == 8 ? "" : " : " + string.Join(", ", Enumerable.Range(0, k).Select(j => $"L{level + 1}_{j}"));
        var code = "namespace App; class Vm { public List<L0_0> Notes { get; } } "
                   + string.Concat(Enumerable.Range(0, 9).SelectMany(level => Enumerable.Range(0, level == 0 ? 1 : k).Select(j => $"class L{level}_{j}{Level(level)} {{ }} ")));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Kit.AuditBody(Kit.NoteList, code);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), clock.Elapsed.ToString());
    }

    [Fact]
    public void Deeply_nested_binding_sources_do_not_overflow()
    {
        // F13：ReferencedElement 以前遞迴、沒有上限，每一層還把剩下的字串整段解析。現在跟 MaxReferenceDepth 層，再深回 null。
        var deep = string.Concat(Enumerable.Repeat("{Binding Source=", 100_000)) + "{Binding ElementName=n}" + new string('}', 100_000);
        Assert.Null(Markup.ReferencedElement(deep));
        Assert.Equal("n", Markup.ReferencedElement("{Binding Source={Binding ElementName=n}}"));
        // 真實的寫法照舊：一層、x:Reference、Path 不算
        Assert.Equal("n", Markup.ReferencedElement("{Binding ElementName=n, Path=Text}"));
        Assert.Equal("m", Markup.ReferencedElement("{x:Reference m}"));
        var nested = string.Concat(Enumerable.Repeat("{Binding Source=", Markup.MaxReferenceDepth - 1)) + "{Binding ElementName=n}" + new string('}', Markup.MaxReferenceDepth - 1);
        Assert.Equal("n", Markup.ReferencedElement(nested));
        // 整份稽核也跑得完（以前是堆疊溢位，整個行程直接結束）
        Kit.Audit($"<Label Content=\"_Name\" Target=\"{System.Security.SecurityElement.Escape(deep)}\"/><TextBox x:Name=\"n\" IsTabStop=\"False\"/>");
    }

    // ───────────────────────── 輸出：指令、路徑、連結 ─────────────────────────

    [Theory]
    [InlineData("::warning::pwned")]
    [InlineData("    ::error file=x::pwned")]
    [InlineData("\t::set-output name=x::y")]
    public void A_text_cannot_start_a_line_with_a_workflow_command(string hostile)
    {
        // F18：runner 會先削掉行首的空白，所以「四個空白＋檔名」那一行，檔名以 :: 開頭就是一個指令
        var safe = Text.Safe(hostile);
        Assert.DoesNotMatch(@"^\s*::", safe);
        Assert.DoesNotMatch(@"^\s*::", "    " + safe);
    }

    [Fact]
    public void Two_colons_in_the_middle_are_left_alone()
    {
        Assert.Equal("a::b", Text.Safe("a::b"));
        Assert.Equal("Main.xaml:3", Text.Safe("Main.xaml:3"));
    }

    [Fact]
    public void A_folder_named_like_a_workflow_command_does_not_become_one()
    {
        // F18：40 筆以上時，清單每一行是「四個空白＋檔名」。資料夾叫 ::warning::… 的話那一行就是一個 warning。
        var result = Kit.Audit("<Button Content=\"x\"/>");
        var findings = Enumerable.Range(0, 60).Select(i => new Finding(Kinds.MissingName, Severity.Fail, "::warning::pwned/M.xaml", i + 1, "Button", "has no name")).ToList();
        var o = new StringWriter();
        ConsoleReport.Print(o, result, findings, 0, Lang.En);
        Assert.Contains("pwned", o.ToString(), StringComparison.Ordinal);
        foreach (var line in o.ToString().Split('\n')) Assert.DoesNotMatch(@"^\s*::", line);
    }

    [Fact]
    public void Pruning_does_not_touch_a_network_path_from_the_baseline()
    {
        // F6：鍵裡的檔名是 PR 改得到的。`//192.0.2.1/…` 以前被 File.Exists 拿去連線（Windows 會送出帳號）。
        // 時鐘在這裡是觀測手段（同 HtmlReportTests.A_git_file_that_points_at_the_network）：TCP 逾時遠在 5 秒以上。
        using var f = new Folder().Add("r/M.xaml", Kit.Window("<TextBox x:Name=\"a\"/><TextBox x:Name=\"b\"/>")).Add("Out.xaml", Kit.Window("<TextBox/>"));
        var root = f.At("r");
        f.Run("audit", root, "--write-baseline", f.At("b.json"));
        var baseline = Baseline.Parse(File.ReadAllText(f.At("b.json")));
        baseline.Known.AddRange(["input-no-name|//192.0.2.1/share/M.xaml|TextBox|z", "input-no-name|\\\\192.0.2.1\\share\\M.xaml|TextBox|z", "input-no-name|../Out.xaml|TextBox|z", "input-no-name|C:/x/M.xaml|TextBox|z"]);
        File.WriteAllText(f.At("b.json"), baseline.ToJson());
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var r = f.Run("audit", root, "--baseline", f.At("b.json"), "--prune-baseline");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), clock.Elapsed.ToString());
        Assert.Contains("pruned 4 entries", r.Out, StringComparison.Ordinal);
        Assert.Equal(2, Baseline.Parse(File.ReadAllText(f.At("b.json"))).Known.Count);
    }

    [Fact]
    public void An_oversized_config_file_is_refused()
    {
        // F23：設定檔以前整份讀進來，沒有上限（連到 /dev/zero 就讀不完）。
        using var f = Kit.Good().Add("xamla11y.config.json", "{ \"rules\": {} }" + new string(' ', A11yConfig.MaxBytes));
        var r = f.Run("audit", f.Root);
        Assert.Equal(2, r.Exit);
        Assert.Contains("larger than 1 MiB", r.Err, StringComparison.Ordinal);
        // 剛好在上限以下的照讀
        f.Add("xamla11y.config.json", "{ \"rules\": {} }" + new string(' ', A11yConfig.MaxBytes - 20));
        Assert.Equal(0, f.Run("audit", f.Root).Exit);
    }

    [SymlinkFact]
    public void A_linked_config_file_in_the_folder_is_not_followed()
    {
        // F23：預設的設定檔在掃描根裡（PR 放得進來），連結不跟。
        // ⚠ 這一條以前接著斷言「--config 指同一個連結照讀」。2026-12-26 起不是了（維護者定的，攻擊面分析 F103）：
        //   明寫的 --config 落在掃描根裡的連結一樣 exit 2，範圍外面的才照跟（AttackSurfaceTests）。
        using var outside = new Folder().Add("secret.json", "{ \"rules\": { \"missing-name\": \"off\" } }");
        using var f = Kit.Bad();
        File.CreateSymbolicLink(f.At("xamla11y.config.json"), outside.At("secret.json"));
        var r = f.Run("audit", f.Root);
        Assert.Equal(2, r.Exit);
        Assert.Contains("symbolic link", r.Err, StringComparison.Ordinal);
        Assert.Equal(2, f.Run("audit", f.Root, "--config", f.At("xamla11y.config.json")).Exit);
        Assert.NotEqual(2, f.Run("audit", f.Root, "--config", outside.At("secret.json")).Exit);
    }

    [FolderLinkFact]
    public void A_scan_root_that_is_a_link_is_not_followed()
    {
        // F24：底下的資料夾一律不進連結，根這一層以前沒擋。
        using var outside = Kit.Bad();
        using var f = new Folder();
        using var link = new FolderLink(f.At("App"), outside.Root);
        Assert.True(link.Made);
        var r = f.Run("audit", f.At("App"));
        Assert.Equal(2, r.Exit);
        Assert.Contains("symbolic link", r.Err, StringComparison.Ordinal);
    }

    [SymlinkFact]
    public void A_report_written_over_a_link_replaces_the_link()
    {
        // F10：輸出位置上放了連結，以前寫進去的是連結指的那個檔。現在暫存檔再換上去，換掉的是連結本身。
        using var outside = new Folder().Add("victim.txt", "keep me");
        using var f = Kit.Bad();
        File.CreateSymbolicLink(f.At("report.json"), outside.At("victim.txt"));
        File.CreateSymbolicLink(f.At("b.json"), outside.At("victim.txt"));
        f.Run("audit", f.Root, "--json", f.At("report.json"));
        f.Run("audit", f.Root, "--write-baseline", f.At("b.json"));
        Assert.Equal("keep me", File.ReadAllText(outside.At("victim.txt")));
        Assert.Null(new FileInfo(f.At("report.json")).LinkTarget);
        Assert.Contains("\"findings\"", File.ReadAllText(f.At("report.json")), StringComparison.Ordinal);
        Assert.Null(new FileInfo(f.At("b.json")).LinkTarget);
    }

    // ───────────────────────── 第二輪：路上的連結、別名的長度 ─────────────────────────

    [FolderLinkFact]
    public void A_project_file_behind_a_linked_folder_is_not_followed()
    {
        // 第二輪 1：給 .csproj／.xaml 的時候 Root 是推出來的，以前只有「給資料夾」那一支查連結。
        using var outside = Kit.Bad().Add("App.csproj", "<Project/>");
        using var f = new Folder();
        using var link = new FolderLink(f.At("App"), outside.Root);
        Assert.True(link.Made);
        foreach (var given in new[] { f.At("App/App.csproj"), f.At("App/Main.xaml") })
        {
            var r = f.Run("audit", given);
            Assert.Equal(2, r.Exit);
            Assert.Contains("symbolic link or junction", r.Err, StringComparison.Ordinal);
        }
    }

    [FolderLinkFact]
    public void A_xaml_file_behind_a_linked_folder_under_the_project_is_not_followed()
    {
        // 第二輪 1：連結在專案資料夾**底下**。推出來的 Root（往上找到 .csproj 的那一層）本身不是連結，
        // 所以只查 Root 抓不到；要查使用者給的那個路徑這一路。
        using var outside = Kit.Bad();
        using var f = new Folder().Add("proj/App.csproj", "<Project/>").Add("proj/Own.xaml", Kit.Window("<Button Content=\"Save\"/>"));
        using var link = new FolderLink(f.At("proj/views"), outside.Root);
        Assert.True(link.Made);
        var r = f.Run("audit", f.At("proj/views/Main.xaml"));
        Assert.Equal(2, r.Exit);
        Assert.Contains("symbolic link or junction", r.Err, StringComparison.Ordinal);
        Assert.Contains("views", r.Err, StringComparison.Ordinal);
    }

    [FolderLinkFact]
    public void Pruning_does_not_look_through_a_linked_folder_in_a_baseline_key()
    {
        // 第二輪 2：鍵是 `lnk/M.xaml`，字串那一關過得去（沒有 ..、沒有根），以前接著就 File.Exists 穿過 lnk。
        // 現在由外往內一段一段看，lnk 是連結 → 當成不在 → 拿掉。
        using var outside = new Folder().Add("M.xaml", Kit.Window("<TextBox/>"));
        using var f = new Folder().Add("r/M.xaml", Kit.Window("<TextBox x:Name=\"a\"/>"));
        var root = f.At("r");
        using var link = new FolderLink(f.At("r/lnk"), outside.Root);
        Assert.True(link.Made);
        f.Run("audit", root, "--write-baseline", f.At("b.json"));
        var baseline = Baseline.Parse(File.ReadAllText(f.At("b.json")));
        baseline.Known.Add("input-no-name|lnk/M.xaml|TextBox|z");
        File.WriteAllText(f.At("b.json"), baseline.ToJson());
        var r = f.Run("audit", root, "--baseline", f.At("b.json"), "--prune-baseline");
        Assert.Contains("pruned 1 entries", r.Out, StringComparison.Ordinal);
        Assert.DoesNotContain(Baseline.Parse(File.ReadAllText(f.At("b.json"))).Known, k => k.Contains("lnk/", StringComparison.Ordinal));
    }

    [FolderLinkFact]
    public void A_report_is_not_written_into_a_linked_folder()
    {
        // 第二輪 3：暫存檔再換上去只換得掉最後那一段；資料夾是連結的話，寫進去的是連結指的地方。
        using var outside = new Folder();
        using var f = Kit.Bad();
        using var link = new FolderLink(f.At("out"), outside.Root);
        Assert.True(link.Made);
        foreach (var args in new[] { new[] { "--json", f.At("out/report.json") }, ["--write-baseline", f.At("out/b.json")] })
        {
            var r = f.Run(["audit", f.Root, .. args]);
            Assert.Equal(2, r.Exit);
            Assert.Contains("symbolic link or junction", r.Err, StringComparison.Ordinal);
        }
        Assert.Empty(Directory.GetFiles(outside.Root));
        // 不是連結的資料夾照寫
        Directory.CreateDirectory(f.At("real"));
        Assert.Equal(1, f.Run("audit", f.Root, "--json", f.At("real/report.json")).Exit);
        Assert.True(File.Exists(f.At("real/report.json")));
    }

    [FolderLinkFact]
    public void A_backslash_path_is_split_before_it_touches_the_disk()
    {
        // 第二輪 5：Windows 也收 '\'。只切 '/' 的話 `sub\link\M.xaml` 是一段，中間的 link 沒人查，File.Exists 就穿過它。
        using var outside = new Folder().Add("M.xaml", "x");
        using var f = new Folder().Add("sub/own.txt", "x");
        using var link = new FolderLink(f.At("sub/link"), outside.Root);
        Assert.True(link.Made);
        Assert.Null(Links.Inside(f.Root, "sub/link/M.xaml"));
        Assert.Null(Links.Inside(f.Root, "sub\\link\\M.xaml"));
        Assert.Equal(Path.Combine(f.Root, "sub", "own.txt"), Links.Inside(f.Root, "sub/own.txt"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/M.xaml")]
    [InlineData("a//M.xaml")]
    [InlineData("./M.xaml")]
    [InlineData("a/../M.xaml")]
    [InlineData("a/")]
    public void A_relative_path_of_the_wrong_shape_is_refused(string relative)
    {
        // 第二輪 5：形狀不對的在碰磁碟之前就拒絕（檔案真的在也一樣）
        using var f = new Folder().Add("M.xaml", "x").Add("a/M.xaml", "x");
        Assert.Null(Links.Inside(f.Root, relative));
    }

    [Fact]
    public void A_windows_relative_path_with_a_drive_or_a_root_is_refused()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var f = new Folder().Add("M.xaml", "x");
        foreach (var relative in new[] { "C:M.xaml", "a\\..\\M.xaml", "\\M.xaml", "a\\\\M.xaml", "M.xaml:s" })
            Assert.Null(Links.Inside(f.Root, relative));
        Assert.NotNull(Links.Inside(f.Root, "M.xaml"));
    }

    [Fact]
    public void One_long_alias_does_not_make_every_brace_look_far_ahead()
    {
        // 第二輪 4：別名是被掃的檔案定的。以前每一個 '{' 都往後看「最長的別名」那麼長找 ':'，
        // 一個 n 字的別名配 n 個 '{' 就是 n²。現在遇到下一個 '{' 就停，而且 '{' 到 ':' 超過 256 字的不換。
        // 兩個數字（50,000 → 200,000，CPU）：乾淨安靜 0.97～1.00、**變異在場 1.95～1.97**（改回「往後看最長的別名那麼長」）。加壓沒有另外量。
        var growth = Kit.Growth(n =>
        {
            var xaml = $"<Window {Kit.Ns} xmlns:{new string('a', n)}=\"http://schemas.microsoft.com/winfx/2006/xaml\"><TextBlock Tag=\"{Many(n, _ => "{b")}\"/></Window>";
            return () => SafeXml.Parse(xaml);
        }, 50_000, times: 3, threadCpu: true);
        NotQuadratic(growth, "50,000 字的別名配 50,000 個 '{'（→ 200,000）", "乾淨 0.97～1.00、變異 1.95～1.97");
        // 剛好 256 字的照換，257 字的不換（真的專案的前綴是幾個字）
        string Tag(int length) => (string)SafeXml.Parse($"<Window {Kit.Ns} xmlns:{new string('q', length)}=\"http://schemas.microsoft.com/winfx/2006/xaml\"><TextBlock Tag=\"{{{new string('q', length)}:Null}}\"/></Window>").Root!.Elements().Single().Attribute("Tag")!;
        Assert.Equal("{x:Null}", Tag(SafeXml.MaxAliasLength));
        Assert.Equal($"{{{new string('q', SafeXml.MaxAliasLength + 1)}:Null}}", Tag(SafeXml.MaxAliasLength + 1));
    }

    [Fact]
    public void Fix_writes_the_file_it_read_not_one_rebuilt_from_the_shown_name()
    {
        // F27：顯示用的名字把 '\' 換成 '/'。Linux／macOS 上一個叫 `..\..\Main.xaml` 的檔，拼回去就是掃描範圍外面的 ../../Main.xaml。
        // ⚠ Windows 上檔名不能有 '\'，這一條只在 Linux／macOS 上量得到東西（CI 的 ubuntu 跑它）。
        if (OperatingSystem.IsWindows()) return;
        var original = Kit.Window("<Label Content=\"_User name\" Target=\"{Binding ElementName=u}\"/><TextBox x:Name=\"u\"/>");
        using var f = new Folder().Add("Main.xaml", original).Add("a/b/..\\..\\Main.xaml", original);
        var r = f.Run("fix", f.At("a/b"), "--write");
        Assert.Equal(0, r.Exit);
        Assert.Equal(original, File.ReadAllText(f.At("Main.xaml")));
        Assert.Contains("LabeledBy", File.ReadAllText(f.At("a/b/..\\..\\Main.xaml")), StringComparison.Ordinal);
    }
}

/// <summary>
/// 建資料夾連結：先試符號連結；Windows 上沒有權限（沒開開發人員模式）就改用 junction —— junction 不需要權限，
/// 而這支工具把兩種都當連結（<see cref="Links"/> 只看 LinkTarget，junction 也有）。所以這幾條在這台機器上真的會跑。
/// </summary>
internal sealed class FolderLink : IDisposable
{
    private readonly string _path;

    /// <summary>建一個；<see cref="Made"/> 說建成了沒。要在放它的 <see cref="Folder"/> 之後宣告（先拆掉它）：
    /// Windows 上整棵樹一起刪的時候碰到 junction 會被拒絕存取，單獨刪 junction 就可以（實測）。</summary>
    public FolderLink(string link, string target)
    {
        _path = Path.GetFullPath(link);
        Made = Make(_path, target);
    }

    public bool Made { get; }

    public void Dispose()
    {
        try { if (new FileInfo(_path).LinkTarget is not null) Directory.Delete(_path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static bool Make(string link, string target)
    {
        // 斜線要先換成系統的：mklink 把 `sub/link` 的 `/link` 當成參數
        link = Path.GetFullPath(link);
        target = Path.GetFullPath(target);
        try
        {
            Directory.CreateSymbolicLink(link, target);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (!OperatingSystem.IsWindows()) return false;
        var start = new System.Diagnostics.ProcessStartInfo("cmd.exe") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var a in new[] { "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(a);
        using var p = System.Diagnostics.Process.Start(start)!;
        p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        return p.ExitCode == 0 && new DirectoryInfo(link).LinkTarget is not null;
    }
}

/// <summary>建得出資料夾連結（符號連結或 junction）才跑。</summary>
internal sealed class FolderLinkFactAttribute : FactAttribute
{
    private static readonly string? Why = Probe();

    public FolderLinkFactAttribute()
    {
        if (Why is not null) Skip = "cannot create a folder link on this machine (" + Why + "); not checked here";
    }

    private static string? Probe()
    {
        var dir = Directory.CreateTempSubdirectory("xamla11y-folderlink-probe-");
        try
        {
            Directory.CreateDirectory(Path.Combine(dir.FullName, "a"));
            using var link = new FolderLink(Path.Combine(dir.FullName, "b"), Path.Combine(dir.FullName, "a"));
            return link.Made ? null : "neither a symbolic link nor a junction";
        }
        finally { try { dir.Delete(true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}

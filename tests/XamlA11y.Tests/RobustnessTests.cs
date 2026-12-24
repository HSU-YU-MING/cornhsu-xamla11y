using System.Diagnostics;
using System.Text;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Report;

namespace XamlA11y.Tests;

/// <summary>怪的、惡意的輸入：循環、很深、很長、很多，不能當掉也不能跑不完。</summary>
public sealed class RobustnessTests
{
    [Fact]
    public void Branching_cycles_finish()
    {
        var trigger = "<DataTrigger Binding=\"{Binding X}\" Value=\"1\"><Setter Property=\"Content\" Value=\"{StaticResource a}\"/></DataTrigger>";
        var watch = Stopwatch.StartNew();
        Kit.Audit("<Button Content=\"{StaticResource a}\"/>", $"<Button x:Key=\"a\" Content=\"{{StaticResource a}}\"><Button.Style><Style TargetType=\"Button\"><Style.Triggers>{trigger}{trigger}</Style.Triggers></Style></Button.Style></Button>");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData("{:X}")]
    [InlineData("{X:}")]
    [InlineData("{:}")]
    public void A_markup_extension_with_an_empty_prefix_does_not_crash(string value) => Kit.Audit($"<Button Content=\"{value}\" Command=\"{value}\"/>");

    [Fact]
    public void Long_runs_of_white_space_do_not_hang()
    {
        var spaces = new string(' ', 150_000);
        using var p = new Folder()
            .Add("Main.xaml", Kit.Window($"<!-- xamla11y-ignore: a{spaces}b --><TextBox/><local:Foo x:Name=\"n\"/>"))
            .Add("Main.xaml.cs", $"class X{spaces}; n{spaces}.Content{spaces}= 1; void Down({spaces}")
            .Add("Foo.cs", "class Foo" + spaces + ": Button {}");
        var watch = Stopwatch.StartNew();
        p.Audit();
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), watch.Elapsed.ToString());
    }

    [Fact]
    public void One_huge_resource_key_does_not_blow_up_the_report()
    {
        using var p = new Folder().Add("Main.xaml", Kit.Window($"<Button Content=\"{{StaticResource {new string('k', 200_000)}}}\"/><Button Content=\"ok\"/>"));
        p.Run("audit", p.Root, "--md", p.At("r.md"), "--min-coverage", "0");
        Assert.True(new FileInfo(p.At("r.md")).Length < 10_000);
    }

    [Fact]
    public void Class_declarations_that_base_each_other_do_not_explode()
    {
        var sb = new System.Text.StringBuilder();
        for (var layer = 0; layer < 7; layer++)
            for (var c = 0; c < 20; c++)
                for (var b = 0; b < 20; b++) sb.Append($"class L{layer}x{c} : L{layer + 1}x{b} {{}}\n");
        using var p = Kit.Files("<local:L0x0/>", "").Add("C.cs", sb.ToString());
        var clock = Stopwatch.StartNew();
        p.Audit();
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"{clock.Elapsed}");
    }

    [Theory]
    [InlineData("<Border MouseLeftButtonDown=\"H{0}\"/>")]
    [InlineData("<TextBox x:Name=\"n{0}\"/>")]
    [InlineData("<Button/>")]
    public void Many_siblings_are_not_quadratic(string each)
    {
        // ⚠ 這裡**刻意不量「跑完要幾秒」**：那是牆鐘預算，量的是機器現在忙不忙（坑 121，
        //   這一條就是被壓紅的兩條之一）。量的是**放大四倍之後慢了幾倍** —— 線性 4、二次方 16。
        //   坑 40 就是這一條守住的：LINQ to XML 的 PreviousNode 從頭數，三萬個兄弟跑了 39 秒。
        var growth = Kit.Growth(
            n =>
            {
                var xaml = string.Concat(Enumerable.Range(0, n).Select(i => each.Replace("{0}", i.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)));
                return () => Kit.Audit(xaml);
            },
            small: 5_000, threadCpu: true);
        // ⚠ 門檻是量出來的，三個數字都寫在這裡（放大 5,000 → 20,000，準備不計時，**量這條執行緒的 CPU**）：
        //   乾淨安靜 0.55～1.11、乾淨加壓（20 核全部空轉）0.79～1.05、
        //   **把坑 40 那段記憶拿掉（Markup.Previous 退回 PreviousNode 從頭數）之後 1.54～2.18**，每一次都紅（2026-12-24 重量）。
        //   ⚠ 以前量牆鐘：本機的數字跟這裡差不多，但 GitHub runner 上乾淨的 main 量到 1.41～1.51，三十次 CI 紅了四次。
        //   牆鐘量的是機器忙不忙，換成執行緒的 CPU（threadCpu）就跟隔壁幾條一樣不吃 runner 的雜訊。1.4 擺在中間沒動。
        Assert.True(growth < Kit.Quadratic - 0.6, $"5,000 → 20,000 的成長次方是 {growth:0.00}（乾淨的基準 0.55～1.11、二次方是 {Kit.Quadratic}）");
    }

    /// <summary>一個面板裡 n 個用 LabeledBy 指標籤的輸入框：找被指的標籤、找標籤的字型，都不是每一個都掃整份。</summary>
    [Fact]
    public void Many_labelled_fields_are_not_quadratic()
    {
        // ⚠ 守的是 `NameResolver.FontOf` 的記憶：以前每一段字都從自己走到根、每一層都問一次樣式，
        //   而在有 n 個子元素的面板上問，要把子元素掃一遍找 `<StackPanel.FontFamily>` 那種屬性元素。
        //   `Many_fields_are_not_quadratic` 也踩得到它，但在那裡被稀釋了（還原回去只到 1.0），所以單獨量。
        //   ⚠ 同一條也守 `NameResolver.FindNamed` 那張「名字 → 元素」的表：每個輸入框都用 LabeledBy 指一個具名標籤，
        //   沒有那張表就是每一個都掃整份文件。
        // ⚠ 三個數字（4,000 → 16,000，量這條執行緒的 CPU）：乾淨安靜 0.50～1.00、乾淨加壓 120 個負載行程 0.99～1.02、
        //   **字型的記憶拿掉 2.02～2.06、名字的表拿掉 1.97～2.00**。量 CPU 的理由見 `Kit.ThreadCpu`。
        var growth = Kit.Growth(
            n =>
            {
                var project = Project.FromText(Kit.Window(string.Concat(Enumerable.Range(0, n).Select(i => $"<Label x:Name=\"l{i}\" Content=\"L{i}\"/><TextBox AutomationProperties.LabeledBy=\"{{Binding ElementName=l{i}}}\"/>"))));
                var fields = project.Docs[0].Doc.Root!.Descendants().Where(e => e.Name.LocalName == "TextBox").ToList();
                return () =>
                {
                    var names = new NameResolver(project);
                    foreach (var field in fields) names.Resolve(field, "TextBox");
                };
            },
            small: 4_000, times: 5, threadCpu: true);
        Assert.True(growth < Kit.Quadratic - 0.5, $"4,000 → 16,000 的成長次方是 {growth:0.00}（乾淨的基準 0.50～1.02、二次方是 {Kit.Quadratic}）");
    }

    [Fact]
    public void A_hostile_source_file_does_not_hang()
    {
        var nested = string.Concat(Enumerable.Range(0, 4000).Select(i => $"class C{i} : C{i + 1} {{ ")) + string.Concat(Enumerable.Repeat("}", 4000));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Kit.AuditBody(Kit.NoteList, nested + " class V { public List<C0> Notes { get; } }" + new string('<', 20000) + "public " + new string('a', 50000));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), clock.Elapsed.ToString());
    }

    /// <summary>獨立審查：40 KB 跑 95 秒、301 KB 跑不完；1 MB 的巢狀型別 28 秒。</summary>
    [Fact]
    public void Hostile_types_take_linear_time()
    {
        var bases = "class V { public L0 Notes { get; } } " + string.Concat(Enumerable.Range(0, 300).Select(i => i == 0 ? "class L0 : L1 { } " : $"class L{i} : {string.Join(",", Enumerable.Range(0, i).Select(x => "L" + x))} {{ }} "));
        var nested = string.Concat(Enumerable.Range(0, 70000).Select(i => "class A{"));
        var overrides = string.Concat(Enumerable.Range(0, 40000).Select(i => "class A{override string "));
        var lists = string.Concat(Enumerable.Repeat("<ListBox ItemsSource=\"{Binding Notes}\"/>", 30));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var code in (string[])[bases, nested, overrides]) Kit.AuditBody(lists, code);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), clock.Elapsed.ToString());
    }

    [Fact]
    public void Cycles_do_not_hang()
    {
        var styles = string.Concat(Enumerable.Range(0, 14).Select(i => $"<Style TargetType=\"Button\" BasedOn=\"{{StaticResource {{x:Type Button}}}}\"><Setter Property=\"Margin\" Value=\"{i}\"/></Style>"));
        using var p = new Folder()
            .Add("App.xaml", $"<Application {Kit.Ns}><Application.Resources><ResourceDictionary>{styles}<Style x:Key=\"a\" TargetType=\"Button\" BasedOn=\"{{StaticResource b}}\"/><Style x:Key=\"b\" TargetType=\"Button\" BasedOn=\"{{StaticResource a}}\"/><StaticResource x:Key=\"r1\" ResourceKey=\"r2\"/><StaticResource x:Key=\"r2\" ResourceKey=\"r1\"/></ResourceDictionary></Application.Resources></Application>")
            .Add("Main.xaml", Kit.Window("<Button x:Name=\"p\" AutomationProperties.LabeledBy=\"{Binding ElementName=q}\"/><Button x:Name=\"q\" AutomationProperties.LabeledBy=\"{Binding ElementName=p}\"/><Button Style=\"{StaticResource a}\" Content=\"{StaticResource r1}\"/><Button Content=\"ok\"/>"));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        p.Run("audit", p.Root, "--min-coverage", "0");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), watch.Elapsed.ToString());
    }

    [Fact]
    public void Deep_nesting_is_a_parse_error_not_a_stack_overflow()
    {
        using var p = Kit.Good().Add("Deep.xaml", string.Concat(Enumerable.Repeat("<a>", 5000)) + string.Concat(Enumerable.Repeat("</a>", 5000)));
        Assert.Contains("could not parse Deep.xaml", p.Run("audit", p.Root).Out);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("{{{{")]
    [InlineData("{Binding")]
    [InlineData("{Binding Path={Binding Path={x:Static }")]
    [InlineData("{StaticResource}")]
    [InlineData("{StaticResource {x:Type }}")]
    [InlineData("{x:Static}")]
    [InlineData("}")]
    [InlineData("_")]
    [InlineData("{Binding 'a,b', ElementName='}'}")]
    public void Odd_markup_never_crashes(string value)
    {
        var v = System.Security.SecurityElement.Escape(value);
        Kit.Audit($"<Button Content=\"{v}\" AutomationProperties.Name=\"{v}\" AutomationProperties.LabeledBy=\"{v}\" Style=\"{v}\" FocusVisualStyle=\"{v}\" Width=\"{v}\" Margin=\"{v}\" Command=\"{v}\" IsTabStop=\"{v}\"/><TextBlock Text=\"{v}\" MouseDown=\"{v}\"/>",
            $"<Style x:Key=\"{v}\" TargetType=\"{v}\" BasedOn=\"{v}\"><Setter Property=\"{v}\" Value=\"{v}\"/></Style>");
    }
}

using System.Xml.Linq;
using XamlA11y.Core.Analysis;

namespace XamlA11y.Tests;

/// <summary>
/// <see cref="WinUi"/> 那張表對不對照 —— **拿真的量到的東西對**。
///
/// 資料來源是 <c>prototype/WinUiOracle</c>：真的開一個 WinUI 3 視窗、每個控制項
/// **只給內容不給 <c>AutomationProperties.Name</c>**，再從外面讀 UIA 樹，
/// 40 列凍在 <c>facts/winui-names.txt</c>（`name|&lt;x:Name&gt;|&lt;ControlType&gt;|&lt;Name&gt;`）。
///
/// ⚠ 這裡**不建、也不跑**那個 prototype（它是 Windows 專屬、不在 slnx 裡、
///   `dotnet build` 還會以一個假的 MSB4062 收場）。這裡只是**讀那兩個檔**，
///   所以在 CI 的 Linux 上也跑得動。真值要重量是 `read-names.ps1` 的事。
///
/// ⚠ 這幾條測的是「表跟量到的東西一致」，不是「規則判得對」。
///   表錯了，底下所有規則都錯 —— 所以它要有自己的守門。
/// </summary>
public sealed class WinUiTableTests
{
    private static string OracleDir() => Path.Combine(ActionContractTests.RepoRoot(), "prototype", "WinUiOracle");

    /// <summary>(x:Name, UIA 的 ControlType, UIA 的 Name)；只要單一控制項那組（P_）。</summary>
    private static List<(string Probe, string Type, string Name)> Measured()
    {
        var rows = new List<(string, string, string)>();
        foreach (var line in File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt")))
        {
            if (!line.StartsWith("name|P_", StringComparison.Ordinal)) continue;
            var f = line.Split('|');
            rows.Add((f[1], f[2], f[3]));
        }
        return rows;
    }

    /// <summary>探針的 XAML：x:Name → 那個元素。</summary>
    private static Dictionary<string, XElement> Probes()
    {
        var x = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
        var doc = XDocument.Load(Path.Combine(OracleDir(), "MainWindow.xaml"));
        return doc.Descendants()
                  .Where(e => ((string?)e.Attribute(x + "Name"))?.StartsWith("P_", StringComparison.Ordinal) == true)
                  .ToDictionary(e => (string)e.Attribute(x + "Name")!, e => e, StringComparer.Ordinal);
    }

    /// <summary>量到 40 列、其中 29 列是單一控制項。空的結果長得跟乾淨的結果一樣，所以先確認真的讀到了。</summary>
    [Fact]
    public void The_oracle_facts_are_actually_there()
    {
        var measured = Measured();
        Assert.Equal(29, measured.Count);
        Assert.Equal(measured.Count, Probes().Count(p => measured.Any(m => m.Probe == p.Key)));
    }

    /// <summary>
    /// 每一個量到名字的探針，表都要說得出那個名字是從哪裡來的 ——
    /// 而且要指到**實際寫在那個元素上**的屬性。
    ///
    /// ⚠ 這條抓的是「表說名稱來自 Content，實際上那個控制項的字寫在 Header」這種錯。
    /// </summary>
    [Fact]
    public void Every_measured_name_comes_from_where_the_table_says()
    {
        var probes = Probes();
        var checkedRows = 0;
        foreach (var (probe, _, name) in Measured())
        {
            if (name == "-") continue;                       // 沒有名稱的那幾個由下一條測
            var e = probes[probe];
            var control = e.Name.LocalName;
            if (WinUi.SelfNaming.Contains(control)) continue; // ProgressRing 的名字是框架給的，不在 XAML 裡
            if ((string?)e.Attribute("AutomationProperties.LabeledBy") is not null) continue;

            var source = WinUi.NameSourceOf(control);
            var from = source switch
            {
                NameSource.Content => (string?)e.Attribute("Content"),
                NameSource.Header => (string?)e.Attribute("Header") ?? (string?)e.Attribute("Label"),
                NameSource.Text => (string?)e.Attribute("Text"),
                // TextBox 沒有 Header 的時候，PlaceholderText 就是名稱（量到的）
                _ => null,
            } ?? (WinUi.PlaceholderNames(control) ? (string?)e.Attribute("PlaceholderText") : null);

            Assert.True(from == name,
                $"{probe}（<{control}>）：UIA 回報的名稱是「{name}」，而表說來源是 {source}，" +
                $"那個屬性上寫的是「{from ?? "（沒有）"}」");
            checkedRows++;
        }
        // 真的比到東西，不是迴圈一圈都沒進去
        Assert.True(checkedRows >= 18, $"只比到 {checkedRows} 列，太少了");
    }

    /// <summary>
    /// 量到**沒有**名稱的那幾個，表也要說得出來（來源是 Nothing／NoText，或那個屬性根本沒寫）。
    ///
    /// ⚠ 這條抓的是反方向的錯：表以為某個型別拿得到名字，實際上 UIA 給的是空的。
    ///   `P_IconButtonWithTooltip` 就是這種 —— 它**有 ToolTip**，而 ToolTip 不是名稱。
    /// </summary>
    [Fact]
    public void Nothing_named_in_the_tree_is_nothing_the_table_promises()
    {
        var probes = Probes();
        var nameless = Measured().Where(m => m.Name == "-").Select(m => m.Probe).ToList();
        Assert.Equal(6, nameless.Count);   // IconOnlyButton、IconButtonWithTooltip、PathOnlyButton、Image、ProgressBar、ComboBox
        foreach (var probe in nameless)
        {
            var e = probes[probe];
            var control = e.Name.LocalName;
            var source = WinUi.NameSourceOf(control);
            var from = source switch
            {
                NameSource.Content => (string?)e.Attribute("Content"),
                NameSource.Header => (string?)e.Attribute("Header") ?? (string?)e.Attribute("Label"),
                NameSource.Text => (string?)e.Attribute("Text"),
                _ => null,
            };
            Assert.True(from is null, $"{probe}（<{control}>）：UIA 說它沒有名稱，表卻說來源 {source} 上有「{from}」");
        }
    }

    /// <summary>
    /// ⚠ <c>PlaceholderText</c> 只對 <c>TextBox</c> 成立。同一輪量的：兩個都只給
    /// PlaceholderText，TextBox 拿到名字、ComboBox 的名稱是空的。文件沒寫這件事，
    /// 而「看起來一樣的兩個屬性」最容易被順手擴大套用。
    /// </summary>
    [Fact]
    public void Placeholder_text_names_a_text_box_but_not_a_combo_box()
    {
        var probes = Probes();
        var measured = Measured().ToDictionary(m => m.Probe, m => m.Name, StringComparer.Ordinal);

        Assert.Equal("預留文字", measured["P_TextBox"]);
        Assert.Equal((string?)probes["P_TextBox"].Attribute("PlaceholderText"), measured["P_TextBox"]);
        Assert.True(WinUi.PlaceholderNames("TextBox"));

        Assert.Equal("-", measured["P_ComboBox"]);
        Assert.NotNull((string?)probes["P_ComboBox"].Attribute("PlaceholderText"));
        Assert.False(WinUi.PlaceholderNames("ComboBox"));
    }

    /// <summary>
    /// UIA 回報的 ControlType 跟 XAML 的型別名差很多，而規則的訊息要講使用者
    /// 在輔助工具裡會看到的那個字。表裡每一條對應都要跟量到的一致。
    /// </summary>
    [Fact]
    public void The_spoken_control_type_matches_what_uia_reported()
    {
        var probes = Probes();
        foreach (var (probe, type, _) in Measured())
        {
            var control = probes[probe].Name.LocalName;
            var spoken = WinUi.SpokenAs.GetValueOrDefault(control, control);
            Assert.True(spoken == type,
                $"{probe}：UIA 回報 ControlType={type}，表說 <{control}> 念成 {spoken}");
        }
    }

    /// <summary>
    /// ⚠ 兩個方言在這一組上**不一樣**，而這是整張表存在的理由：
    /// WinUI 的 Header 是名稱，WPF 這些控制項連 Header 都沒有。
    /// 照 WPF 判 WinUI，這一整類會被報成「沒有名稱」—— 假紅燈。
    /// </summary>
    [Theory]
    [InlineData("TextBox")]
    [InlineData("ComboBox")]
    [InlineData("Slider")]
    [InlineData("PasswordBox")]
    [InlineData("NumberBox")]
    [InlineData("ToggleSwitch")]
    public void Header_is_a_name_source_on_winui_and_not_on_wpf(string control)
    {
        Assert.Equal(NameSource.Header, WinUi.NameSourceOf(control));
        Assert.NotEqual(NameSource.Header, Wpf.NameSourceOf(control));
    }
}

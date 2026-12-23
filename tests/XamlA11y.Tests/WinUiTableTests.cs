using System.Text.RegularExpressions;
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

    /// <summary>`peer|&lt;id&gt;|absent` 那幾列：XAML 裡宣告了、UIA 樹上卻完全找不到的探針。</summary>
    private static List<string> Absent() =>
        File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"))
            .Where(l => l.StartsWith("peer|", StringComparison.Ordinal) && !l.StartsWith("peer|[", StringComparison.Ordinal))
            .Select(l => l.Split('|')[1])
            .ToList();

    /// <summary>某個探針量到的名稱（`-` = UIA 說它沒有名稱）。</summary>
    private static string NameOf(string probe) =>
        File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"))
            .Where(l => l.StartsWith($"name|{probe}|", StringComparison.Ordinal))
            .Select(l => l.Split('|')[3])
            .Single();

    /// <summary>
    /// 第三輪的探針測的是**別的事**，所以不進下面那兩條「名稱來自哪個屬性」的比對：
    /// <list type="bullet">
    ///   <item><c>P_Nested*</c>：名稱來自**子元素**，不是自己身上的屬性 ——
    ///     由 <see cref="Winui_only_takes_a_name_from_content_one_level_deep"/> 管</item>
    ///   <item><c>P_Peer*</c>：量的是「在不在樹上」——
    ///     由 <see cref="The_types_with_no_node_in_the_tree_are_the_ones_the_table_lists"/> 管</item>
    ///   <item><c>P_EmptyName*</c>／<c>P_SpaceName</c>：量的是空字串與空白的差別 ——
    ///     由 <see cref="An_empty_name_falls_back_to_content_but_a_single_space_does_not"/> 管</item>
    /// </list>
    /// ⚠ 排除不是「跳過」：每一個排除掉的都有另一條在測，上面逐條寫明是哪一條。
    /// </summary>
    private static bool IsRoundThree(string probe) =>
        probe.StartsWith("P_Nested", StringComparison.Ordinal) ||
        probe.StartsWith("P_Peer", StringComparison.Ordinal) ||
        probe.StartsWith("P_EmptyName", StringComparison.Ordinal) ||
        probe == "P_SpaceName";

    /// <summary>
    /// 第七輪：<c>TreeViewItem</c>。九個探針，全部寫在 <c>ItemTemplate</c> 裡 ——
    /// 它不能直接當 TreeView 的子元素（XamlCompiler 會失敗），而語料那 5 處也都是那樣寫的。
    /// ⚠ 排除不是「跳過」：這九個由
    /// <see cref="The_name_of_a_tree_item_is_the_text_one_level_in_or_the_items_type"/> 管。
    /// ⚠ 第七輪還加了一支 <c>P_NestedGridOnly</c>（Button 的 Grid&gt;TextBlock），
    /// 但它量的是第三輪那條「只看一層」的事實，所以照 <see cref="IsRoundThree"/> 歸類。
    /// </summary>
    private static bool IsRoundSeven(string probe) =>
        probe.StartsWith("P_Tvi", StringComparison.Ordinal);

    /// <summary>
    /// 第八輪：**默認樣式的最小尺寸會不會撞掉明寫的 Width／Height**（target-size）。
    /// 每一支都寫 <c>Width="20" Height="20"</c>，量的是 <c>size|</c> 那幾列，不是名稱。
    ///
    /// ⚠ **排除不是「跳過」**：這 12 支由
    /// <see cref="The_theme_minimum_beats_a_smaller_explicit_size"/> 逐列釘住。
    /// 它們在 name| 那組裡大多是空名稱（沒給內容），而那是附帶的、不是要量的事。
    /// </summary>
    private static bool IsRoundEight(string probe) =>
        probe.StartsWith("P_Sz", StringComparison.Ordinal);

    /// <summary>
    /// 第九輪：**鍵盤**（mouse／tab-order／silent-stops）。量的是 <c>tab|</c> 與 <c>act|</c> 那幾列 ——
    /// 真的按 Tab 停在哪、停到了按 Enter／空白鍵處理器跑不跑 —— 名稱是附帶的。
    ///
    /// ⚠ **排除不是「跳過」**：這一輪由 <see cref="The_keyboard_tables_match_the_tab_walk"/> 逐列釘住。
    /// 「念成什麼型別」那一條照樣比（RichTextBlock 念成 Text 是這一輪量到的事實）。
    /// </summary>
    private static bool IsRoundNine(string probe) =>
        probe.StartsWith("P_Kb", StringComparison.Ordinal);

    /// <summary>
    /// 第十輪：焦點框看不看得見（focus| 列）。名稱是附帶的，跟第八、九輪一樣不拿來對名稱表：
    /// 探針為了拍得到，很多刻意沒給字（TextBox、Slider…），而且那幾支自己的 Control 本來就不在樹上。
    /// 這一輪的事實由 <see cref="Every_focus_row_is_what_the_focus_tables_say"/> 管。
    /// </summary>
    private static bool IsRoundTen(string probe) =>
        probe.StartsWith("P_Fc", StringComparison.Ordinal);

    /// <summary>
    /// 第十一輪：<c>x:Uid</c> 從 <c>.resw</c> 帶進來的名稱。**名稱表一定對不上**：UIA 回報的字在資源裡、不在 XAML 上，
    /// 那正是這一輪要量的事。<c>P_Ts</c> 是同一輪順手量的 ToggleSwitch 開／關那兩段字（powertoys 有 80 個開關只從 .resw 拿到這兩段），
    /// 名稱是**現在這個狀態**的那一段 —— 也對不上「Header」那一格。兩種都由 <c>WinUiUidTests</c> 逐支拿規則對。
    /// </summary>
    private static bool IsRoundEleven(string probe) =>
        probe.StartsWith("P_Uid", StringComparison.Ordinal) || probe.StartsWith("P_Ts", StringComparison.Ordinal);

    /// <summary>
    /// 第四輪：ToolTip 會不會變成名稱。七個探針，答案是**不會，而且連 HelpText 都不會**。
    /// ⚠ 排除不是「跳過」：這七個由
    /// <see cref="WinUiNameTests.A_tooltip_never_becomes_the_name"/> 與
    /// <see cref="A_tooltip_reaches_neither_the_name_nor_the_help_text"/> 管。
    /// </summary>
    private static bool IsRoundFour(string probe) => probe.StartsWith("P_Tip", StringComparison.Ordinal);

    /// <summary>
    /// 第六輪：範本零件與 AccessibilityView。十個探針，其中七個在那棵樹上。
    /// ⚠ 其中**只有兩個宿主與 P_TplPartBound 從名稱來源那條測試排除**，理由各不相同：
    ///   兩個 P_TplHost* 是鷹架 —— 它們存在只是為了撐起 ControlTemplate，不是被量的型別
    ///     （ContentControl 根本不是名稱候選），而 UIA 把它們念成 Group。
    ///   P_TplPartBound 的名稱是宿主的內容經 TemplateBinding 流進來的，屬性上寫的是
    ///     「{TemplateBinding Content}」，拿屬性字面值去比一定對不上 —— 那正是這一輪量到的事。
    /// 其餘七個照樣被那條比對，包含三個名稱是空的（那是這一輪的重點）。
    /// </summary>
    private static bool IsRoundSix(string probe) =>
        probe.StartsWith("P_Tpl", StringComparison.Ordinal) ||
        probe.StartsWith("P_Raw", StringComparison.Ordinal) ||
        probe == "P_NotRaw";

    /// <summary>名稱不是從 XAML 屬性字面值來的那三個，見 <see cref="IsRoundSix"/>。</summary>
    private static bool IsRoundSixScaffold(string probe) =>
        probe.StartsWith("P_TplHost", StringComparison.Ordinal) || probe == "P_TplPartBound";

    /// <summary>
    /// 第五輪：那 17 種「會被判定、卻沒有探針」的型別。22 個探針，其中 15 個在 UIA 樹上。
    /// ⚠ 這一組**不從名稱來源那條測試排除** —— 它們就是要被那條比對的（那是這一輪的重點）。
    /// 這個判斷式只給計數用。
    /// </summary>
    private static bool IsRoundFive(string probe) =>
        probe.StartsWith("P_Repeat", StringComparison.Ordinal) ||
        probe.StartsWith("P_DropDown", StringComparison.Ordinal) ||
        probe.StartsWith("P_Split", StringComparison.Ordinal) ||
        probe.StartsWith("P_ToggleSplit", StringComparison.Ordinal) ||
        probe.StartsWith("P_AppBarToggle", StringComparison.Ordinal) ||
        probe.StartsWith("P_DatePicker", StringComparison.Ordinal) ||
        probe.StartsWith("P_TimePicker", StringComparison.Ordinal) ||
        probe.StartsWith("P_ListBoxItem", StringComparison.Ordinal) ||
        probe.StartsWith("P_GridViewItem", StringComparison.Ordinal) ||
        probe.StartsWith("P_NavItem", StringComparison.Ordinal) ||
        probe.StartsWith("P_TabItem", StringComparison.Ordinal) ||
        probe.StartsWith("P_Menu", StringComparison.Ordinal) ||
        probe.StartsWith("P_ToggleMenu", StringComparison.Ordinal) ||
        probe.StartsWith("P_TreeViewItem", StringComparison.Ordinal) ||
        probe is "C_ListBoxItems" or "C_GridViewItems" or "C_TreeViewNodes" or "C_NavItems" or "C_TabItems";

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
    /// <summary>所有探針，<c>C_</c> 的容器也算 —— <see cref="Probes"/> 只收單一控制項那組。</summary>
    private static Dictionary<string, XElement> AllProbes()
    {
        var x = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
        return XDocument.Load(Path.Combine(OracleDir(), "MainWindow.xaml")).Descendants()
            .Where(e => ((string?)e.Attribute(x + "Name")) is { } n
                        && (n.StartsWith("P_", StringComparison.Ordinal) || n.StartsWith("C_", StringComparison.Ordinal)))
            .ToDictionary(e => (string)e.Attribute(x + "Name")!, e => e, StringComparer.Ordinal);
    }

    /// <summary>第九輪的 tab| 列：真的按 Tab，第幾下停在哪。`in:P_X:Type` 是探針裡面的那個子元素。</summary>
    private static List<string> TabStopsReached() =>
        [.. File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"))
            .Where(l => l.StartsWith("tab|", StringComparison.Ordinal) && !l.StartsWith("tab|[", StringComparison.Ordinal))
            .Select(l => l.Split('|')[2])
            .Select(id => id.StartsWith("in:", StringComparison.Ordinal) ? id.Split(':')[1] : id)];

    private static Dictionary<string, string> ActRows() =>
        File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"))
            .Where(l => l.StartsWith("act|P_", StringComparison.Ordinal))
            .ToDictionary(l => string.Join('|', l.Split('|')[1..3]), l => l, StringComparer.Ordinal);

    /// <summary>探針的型別。專案自己的兩個類別換成它們代表的那一格。</summary>
    private static string KbType(XElement e) => e.Name.LocalName switch
    {
        "ProbeUserControl" => "UserControl",
        "ProbeControl" => "Control",
        var t => t,
    };

    /// <summary>
    /// 鍵盤那幾張表（<see cref="WinUi.TabStops"/>、<see cref="WinUi.NotTabStops"/>、
    /// <see cref="WinUi.TabStopFalseMeasured"/>、<see cref="WinUi.SilentStops"/>、<see cref="WinUi.KeysDoNotTap"/>）
    /// 逐列對第九輪量到的。**兩個方向都釘**：量到停得到、表卻沒列會紅；表列了、卻沒有一支探針證明它也會紅。
    /// </summary>
    [Fact]
    public void The_keyboard_tables_match_the_tab_walk()
    {
        var probes = Probes();
        var reached = TabStopsReached();
        Assert.True(reached.Count >= 20, $"tab| 只有 {reached.Count} 列 —— 走訪根本沒跑到");
        Assert.Contains("tab|[count]|35 presses", File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt")));
        var absent = Absent().ToHashSet(StringComparer.Ordinal);

        // 只看「什麼都沒設」的那一批：沒有 IsTabStop、沒有停用、不在 TabFocusNavigation="Once" 裡、不是觸發那一組
        bool Plain(KeyValuePair<string, XElement> p) =>
            IsRoundNine(p.Key) && !p.Key.StartsWith("P_KbAct", StringComparison.Ordinal)
            && p.Value.Attribute("IsTabStop") is null && p.Value.Attribute("IsEnabled") is null
            && p.Value.Attribute("AccessKey") is null && p.Value.Elements().All(c => !c.Name.LocalName.EndsWith(".KeyboardAccelerators", StringComparison.Ordinal))
            && p.Value.Ancestors().All(a => a.Attribute("TabFocusNavigation") is null)
            && p.Value.Name.LocalName is not ("Hyperlink" or "ListView" or "ListViewItem")    // 文字裡的連結與清單項目另外講
            && p.Value.Attribute("AutomationProperties.Name") is null;
        var plain = probes.Where(Plain).ToList();
        Assert.True(plain.Count >= 30, $"只找到 {plain.Count} 支什麼都沒設的鍵盤探針");
        foreach (var (probe, e) in plain)
        {
            var type = KbType(e);
            if (reached.Contains(probe))
                Assert.True(WinUi.TabStops.Contains(type), $"{probe}：真的按 Tab 停到了 <{type}>，但 TabStops 沒列它");
            else
                Assert.True(WinUi.NotTabStops.Contains(type), $"{probe}：真的按 Tab 停不到 <{type}>，但 NotTabStops 沒列它");
        }
        foreach (var type in WinUi.TabStops)
            Assert.True(plain.Any(p => KbType(p.Value) == type && reached.Contains(p.Key)), $"表說 <{type}> 預設停得到，但沒有一支探針證明它");
        foreach (var type in WinUi.NotTabStops)
            Assert.True(plain.Any(p => KbType(p.Value) == type && !reached.Contains(p.Key)), $"表說 <{type}> 預設停不到，但沒有一支探針證明它");
        Assert.Empty(WinUi.TabStops.Intersect(WinUi.NotTabStops));

        // ⚠ UserControl 預設停不到，明寫 True 才停 —— 跟 WPF 不一樣，所以兩支都釘
        Assert.DoesNotContain("P_KbUserControl", reached);
        Assert.Contains("P_KbUserControlTab", reached);

        // IsTabStop="False" 真的讓 Tab 跳過它
        foreach (var type in WinUi.TabStopFalseMeasured)
        {
            var off = probes.Where(p => IsRoundNine(p.Key) && KbType(p.Value) == type && (string?)p.Value.Attribute("IsTabStop") == "False"
                && p.Value.Attribute("AccessKey") is null && p.Value.Elements().All(c => !c.Name.LocalName.EndsWith(".KeyboardAccelerators", StringComparison.Ordinal))).ToList();
            Assert.True(off.Count > 0, $"表說 <{type}> 的 IsTabStop=\"False\" 量過，但沒有這種探針");
            foreach (var (probe, _) in off)
                Assert.DoesNotContain(probe, reached);
        }

        // 停得到、卻不在 UIA 樹上
        foreach (var type in WinUi.SilentStops)
            Assert.True(probes.Any(p => IsRoundNine(p.Key) && KbType(p.Value) == type && reached.Contains(p.Key) && absent.Contains(p.Key)),
                $"表說 <{type}> 停得到卻沒有節點，但沒有一支探針同時量到這兩件事");
        // ⚠⚠ 明寫 Name 就進樹（跟 WPF 相反）：停得到、而且在樹上
        Assert.Contains("P_KbNamedContentControl", reached);
        Assert.DoesNotContain("P_KbNamedContentControl", absent);
        Assert.Equal("明寫名稱的內容控制項", NameOf("P_KbNamedContentControl"));

        // 停到了按 Enter／空白鍵，Tapped／PointerPressed 都不跑；正向對照的 Button 兩個鍵都 Click
        var act = ActRows();
        Assert.Contains("click=1", act["P_KbActButton|enter"]);
        Assert.Contains("click=1", act["P_KbActButton|space"]);
        foreach (var type in WinUi.KeysDoNotTap)
        {
            var rows = probes.Where(p => p.Key.StartsWith("P_KbAct", StringComparison.Ordinal) && KbType(p.Value) == type)
                .SelectMany(p => new[] { act[p.Key + "|enter"], act[p.Key + "|space"] }).ToList();
            Assert.True(rows.Count > 0, $"表說 <{type}> 按鍵不會觸發 Tapped，但沒有這種觸發探針");
            foreach (var row in rows)
                Assert.Contains("tapped=0|pointer=0|click=0", row);
            Assert.True(probes.Any(p => p.Key.StartsWith("P_KbAct", StringComparison.Ordinal) && KbType(p.Value) == type && reached.Contains(p.Key)),
                $"<{type}> 的觸發探針要停得到，不然「按鍵沒觸發」可能只是焦點沒進去");
        }

        // 不進 Tab 的兩條鍵盤入口都量到會按下去
        Assert.Equal("act|P_KbAccessKey|alt-q|click=1", act["P_KbAccessKey|alt-q"]);
        Assert.Equal("act|P_KbAccel|ctrl-j|click=1", act["P_KbAccel|ctrl-j"]);
    }

    /// <summary>
    /// 第十輪：每一列 <c>focus|</c> 都要是那三張表說的樣子，而三張表上的每一種都要有探針站在後面。
    /// <c>none</c> 跟 <c>trace</c>（一萬多個像素裡變不到 50 個）都算看不見。
    /// ⚠ 自己的 Control／UserControl／ContentControl 不在表上（規則不判那一類，理由在 WinUiFocusRule 的檔頭），
    ///   這裡只確認它們真的量到看不見 —— 哪天它們看得見了，那段理由就要重寫。
    /// </summary>
    [Fact]
    public void Every_focus_row_is_what_the_focus_tables_say()
    {
        var rows = File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"))
            .Where(l => l.StartsWith("focus|P_", StringComparison.Ordinal))
            .Select(l => l.Split('|'))
            .ToDictionary(p => p[1], p => p[2] is "none" or "trace" ? false : p[2] == "visible" ? true : (bool?)null, StringComparer.Ordinal);
        Assert.Equal(46, rows.Count);   // 空的結果長得跟乾淨的結果一樣（第十三輪多兩支系統樣式）
        Assert.Contains("focus|[count]|46 probes", File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt")));
        Assert.True(rows["P_FcButton"] == true, "正向對照：預設 Button 要看得見");

        var x = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
        var doc = XDocument.Load(Path.Combine(OracleDir(), "MainWindow.xaml"));
        string? FromStyle(XElement e, string property)
        {
            if ((string?)e.Attribute("Style") is not { } s) return null;
            var key = s.Replace("{StaticResource", "").Trim(' ', '}');
            var style = doc.Descendants().FirstOrDefault(d => d.Name.LocalName == "Style" && (string?)d.Attribute(x + "Key") == key);
            return (string?)style?.Elements().FirstOrDefault(d => d.Name.LocalName == "Setter" && (string?)d.Attribute("Property") == property)?.Attribute("Value");
        }
        string? Value(XElement e, string property) => ((string?)e.Attribute(property) ?? FromStyle(e, property)) switch
        {
            // 系統主題的資源：量到的值（WinUi.FocusSystemResources 由下面的反查守著）
            "{StaticResource UseSystemFocusVisuals}" => "True",
            "{ThemeResource IsApplicationFocusVisualKindReveal}" => "False",
            var v => v,
        };

        var probes = Probes();
        foreach (var (probe, visible) in rows)
        {
            Assert.True(visible is not null, $"{probe} 的分類是 faint：介於看得見與看不見之間，表說不出它是哪一邊");
            var e = probes[probe];
            var type = e.Name.LocalName;
            if (e.Name.NamespaceName.StartsWith("using:", StringComparison.Ordinal) || type == "ContentControl")
            {
                // 自己的控制項：沒明寫 UseSystemFocusVisuals="True" 就看不見（P_FcControlStates 有 Focused 狀態也一樣）
                Assert.Equal((string?)e.Attribute("UseSystemFocusVisuals") == "True", visible);
                continue;
            }
            bool expected;
            if (Value(e, "UseSystemFocusVisuals") == "False")
            {
                Assert.True(WinUi.FocusOwnLook.Contains(type) || WinUi.FocusOffHides.Contains(type), $"{probe}：<{type}> 量過關掉系統焦點框，表卻沒列");
                expected = WinUi.FocusOwnLook.Contains(type);
            }
            else if (Value(e, "FocusVisualPrimaryBrush") == "Transparent" || Value(e, "FocusVisualPrimaryThickness") == "0")
            {
                Assert.True(WinUi.FocusRingMeasured.Contains(type), $"{probe}：<{type}> 量過外圈，FocusRingMeasured 卻沒列");
                expected = false;
            }
            else expected = true;   // 沒關、換了範本、只動內圈：都看得見
            Assert.True(expected == visible, $"{probe}（<{type}>）：表說 {(expected ? "看得見" : "看不見")}，量到的是 {(visible == true ? "看得見" : "看不見")}");
        }

        // 反方向：表上每一種都要有一支探針證明它
        foreach (var t in WinUi.FocusOffHides)
            Assert.True(rows.Any(r => probes[r.Key].Name.LocalName == t && Value(probes[r.Key], "UseSystemFocusVisuals") == "False" && r.Value == false), $"FocusOffHides 的 {t} 沒有探針");
        foreach (var t in WinUi.FocusOwnLook)
            Assert.True(rows.Any(r => probes[r.Key].Name.LocalName == t && Value(probes[r.Key], "UseSystemFocusVisuals") == "False" && r.Value == true), $"FocusOwnLook 的 {t} 沒有探針");
        foreach (var t in WinUi.FocusRingMeasured)
            Assert.True(rows.Any(r => probes[r.Key].Name.LocalName == t && Value(probes[r.Key], "UseSystemFocusVisuals") is null && r.Value == false), $"FocusRingMeasured 的 {t} 沒有探針");
        Assert.Empty(WinUi.FocusOffHides.Intersect(WinUi.FocusOwnLook));
        // 系統資源那張表：每一個鍵都要有探針直接拿它當值，而且量到的跟表上寫的一樣
        foreach (var (key, value) in WinUi.FocusSystemResources)
        {
            var used = rows.Where(r => ((string?)probes[r.Key].Attribute("UseSystemFocusVisuals"))?.Contains(" " + key + "}", StringComparison.Ordinal) == true).ToList();
            Assert.True(used.Count > 0, $"FocusSystemResources 的 {key} 沒有探針");
            foreach (var u in used) Assert.True(u.Value == (value == "True"), $"{u.Key}：{key} 表上是 {value}，量到的不是");
        }

        // ⚠ 跟 WPF 直覺相反的那兩條，各釘一支
        Assert.True(rows["P_FcButtonTemplate"] == true, "換掉範本不會讓系統焦點框消失");
        Assert.True(rows["P_FcLightSecondaryClear"] == true && rows["P_FcDarkSecondaryClear"] == true, "只動內圈，深淺兩種主題都還看得見");
    }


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
        Assert.Equal(210, measured.Count);                  // 29 ＋ 三 10 ＋ 四 7 ＋ 五 15 ＋ 六 8 ＋ 七 9 ＋ 八 15 ＋ 九 38 ＋ 十 41 ＋ 十一 28 ＋ 十二 3 ＋ 十三 7（十三輪的兩支焦點探針也叫 P_Fc，算在十那一格）
        // ⚠ 第三輪有 16 個探針，但只有 9 個在 name| 那組 —— 另外 7 個**不在 UIA 樹上**，
        //   所以它們一列 name| 都沒有，只有 peer| 那組（那正是要量的答案）。
        // 第七輪加的 P_NestedGridOnly 也算第三輪那條事實（Button 只看一層），所以是 10 不是 9
        Assert.Equal(10, measured.Count(m => IsRoundThree(m.Probe)));
        Assert.Equal(7, measured.Count(m => IsRoundFour(m.Probe)));
        // ⚠ 第五輪寫了 22 個探針，只有 15 個在 name| 那組 —— 另外幾個不在 UIA 樹上
        //   （TreeView 整個不見、兩個 MenuFlyout 項目沒實體化），那正是要量的答案。
        Assert.Equal(15, measured.Count(m => IsRoundFive(m.Probe)));
        Assert.Equal(8, measured.Count(m => IsRoundSix(m.Probe)));
        Assert.Equal(9, measured.Count(m => IsRoundSeven(m.Probe)));
        // 第八輪的 15 支量的是尺寸，名稱是附帶的（見 IsRoundEight）
        Assert.Equal(15, measured.Count(m => IsRoundEight(m.Probe)));
        // ⚠ 第七輪多九個，全部是 TreeView 宿主：TreeView 本來就不在 UIA 樹上（第五輪量過），
        //   而它長出來的 TreeViewItem **在**樹上 —— 這兩件事一起才是完整的答案。
        Assert.Equal(22, Absent().Count(a => !IsRoundNine(a) && !IsRoundTen(a)));   // 7 ＋ 五 3 ＋ 六 3 ＋ 七 9
        // 第十輪：44 支裡 39 支在樹上；不在的 5 支全是 ContentControl／UserControl／自己的 Control（第九輪就量到它們不在樹上）
        // ＋第十三輪兩支系統樣式的焦點探針（P_FcAccent、P_FcDefaultStyle，都在樹上）
        Assert.Equal(41, measured.Count(m => IsRoundTen(m.Probe)));
        Assert.Equal(5, Absent().Count(IsRoundTen));
        // 第十一輪：28 支全在樹上（x:Uid 17 支 ＋ ToggleSwitch 開／關 5 支 ＋ 輸入框的預留字 5 支 ＋ Description 1 支）
        Assert.Equal(28, measured.Count(m => IsRoundEleven(m.Probe)));
        Assert.Equal(0, Absent().Count(IsRoundEleven));
        // 第九輪：38 支在樹上、24 支不在（不是 Control 的那一批，加上沒寫 Name 的 ContentControl／UserControl／Control，以及第三批照語料形狀寫的四個 ContentControl）
        Assert.Equal(38, measured.Count(m => IsRoundNine(m.Probe)));
        Assert.Equal(24, Absent().Count(IsRoundNine));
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
            if (IsRoundThree(probe)) continue;               // 見 IsRoundThree 的說明
            if (IsRoundFour(probe)) continue;                // 見 IsRoundFour 的說明
            if (IsRoundSixScaffold(probe)) continue;         // 見 IsRoundSixScaffold 的說明
            if (IsRoundSeven(probe)) continue;               // 見 IsRoundSeven 的說明
            if (IsRoundNine(probe)) continue;                // 見 IsRoundNine 的說明
            if (IsRoundTen(probe) || IsRoundEleven(probe)) continue;  // 見兩者的說明
            var e = probes[probe];
            var control = e.Name.LocalName;
            if (WinUi.SelfNaming.Contains(control)) continue; // ProgressRing 的名字是框架給的，不在 XAML 裡
            if ((string?)e.Attribute("AutomationProperties.LabeledBy") is not null) continue;
            // ⚠ 明寫了 AutomationProperties.Name 的，名稱就是從那裡來的，不是從表上那條來源。
            //   之前沒有這一條是因為會這樣寫的探針剛好都被前面幾輪排除掉了。
            if ((string?)e.Attribute("AutomationProperties.Name") is not null) continue;

            var source = WinUi.NameSourceOf(control);
            var from = source switch
            {
                NameSource.Content => (string?)e.Attribute("Content"),
                NameSource.Header => (string?)e.Attribute("Header") ?? (string?)e.Attribute("Label"),
                NameSource.Text => (string?)e.Attribute("Text"),
                // TextBox 沒有 Header 的時候，PlaceholderText 就是名稱（量到的）
                _ => null,
            } ?? (WinUi.PlaceholderNames(control) ? (string?)e.Attribute("PlaceholderText") : null)
              // 第十三輪：系統樣式自己給的 Content（AlternateCloseButtonStyle 那種圖示字元）
              ?? (XamlA11y.Core.Rules.WinUiStyles.KeyOf((string?)e.Attribute("Style")) is { } sk && WinUi.SystemStyles.TryGetValue(sk, out var ss) ? ss.Content : null);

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
        var nameless = Measured().Where(m => m.Name == "-" && !IsRoundThree(m.Probe) && !IsRoundFour(m.Probe) && !IsRoundEight(m.Probe) && !IsRoundNine(m.Probe) && !IsRoundTen(m.Probe) && !IsRoundEleven(m.Probe)).Select(m => m.Probe).ToList();
        // 第五輪多一個：P_SplitButtonIconOnly（只有圖示的分割按鈕，量到的就是空的）
        // ＋第六輪四個：裸零件、宿主有名稱的零件、光禿呈現器的零件，以及沒設 Raw 的對照組
        // IconOnlyButton、IconButtonWithTooltip、PathOnlyButton、Image、ProgressBar、ComboBox、
        // SplitButtonIconOnly，＋第六輪的 TplPartBare、TplPartUnderNamedHost、TplPartBarePresenter、NotRaw
        Assert.Equal(11, nameless.Count);
        // ⚠ 第三輪那三個巢狀的也量到空名稱，但那是「只有一層深」那條事實，不是這一條
        // 第七輪的 P_NestedGridOnly 是第四個（Button 包一層 Grid，量到的還是空的）
        Assert.Equal(4, Measured().Count(m => m.Name == "-" && IsRoundThree(m.Probe)));
        // ⚠ 第四輪有五個量到空名稱，那是「ToolTip 不會變成名稱」那條事實，不是這一條
        Assert.Equal(5, Measured().Count(m => m.Name == "-" && IsRoundFour(m.Probe)));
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
    /// ⚠⚠ **WinUI 的內容命名只有一層深**，這是第三輪量出來、而且跟 WPF 反過來的那一條。
    ///
    /// 直接給 Content、或直接包一個 TextBlock —— 有名稱。中間一隔了版面元素
    /// （StackPanel、Border、Grid）—— 名稱就是**空的**。
    ///
    /// ⚠ 所以「圖示 ＋ 一段字包在 StackPanel 裡」那種按鈕（真實 WinUI 專案裡最常見的那種）
    ///   **真的沒有無障礙名稱**。規則報它不是誤報。這一條撐著 <see cref="WinUi.ContentNameDepth"/>。
    /// </summary>
    [Fact]
    public void Winui_only_takes_a_name_from_content_one_level_deep()
    {
        Assert.Equal(1, WinUi.ContentNameDepth);

        // 一層：拿得到
        Assert.Equal("按鈕的字", NameOf("P_Button"));                 // Content 直接是字串
        Assert.Equal("只包一層的字", NameOf("P_NestedSingleBlock"));   // 直接包一個 TextBlock
        Assert.Equal("第一段第二段", NameOf("P_NestedRuns"));          // 兩個 Run 直接相接，沒有分隔字元

        // 兩層以上：空的
        Assert.Equal("-", NameOf("P_NestedTwoBlocks"));               // StackPanel 包兩個 TextBlock
        Assert.Equal("-", NameOf("P_NestedDeep"));                    // Border → Grid → TextBlock
        Assert.Equal("-", NameOf("P_NestedIconAndText"));             // StackPanel 包 FontIcon ＋ TextBlock
    }

    /// <summary>
    /// UIA 樹上根本沒有節點的型別。⚠ 這是量出來的，不是照 WPF 那張表抄的 ——
    /// 每個探針在 XAML 裡都給了 x:Name 與看得見的尺寸，然後數它在不在樹上。
    /// </summary>
    [Fact]
    public void The_types_with_no_node_in_the_tree_are_the_ones_the_table_lists()
    {
        // ⚠ 這一條只管第三輪那批 P_Peer* 探針（那是 NoPeer 那張表的來源）。
        //   第五輪也量到三個不在樹上的，但那是「關著所以沒實體化」，不是「這個型別沒有節點」——
        //   兩件事混在一起，NoPeer 就會被塞進一堆其實有節點的型別。那三個由
        //   Every_judged_winui_type_has_a_probe_behind_it 的 Unrealizable 反查管。
        var absent = Absent().Where(a => a.StartsWith("P_Peer", StringComparison.Ordinal)).ToList();
        Assert.Equal(7, absent.Count);   // 空的結果長得跟乾淨的結果一樣，先確認真的讀到了
        // 第五輪三個（TreeViewNodes、MenuItem、ToggleMenuItem）＋ 第六輪三個
        // （沒有名稱的 ContentControl 宿主，以及兩個 AccessibilityView="Raw" 的）
        // ＋第七輪九個 TreeView 宿主
        // ⚠ 第九輪的 P_Kb* 也有一批不在樹上（Border、Grid、ContentControl…），但那一輪量的是鍵盤，
        //   而且 ContentControl「沒名稱時不在樹上、寫了 Name 就在」—— 那是 SilentStops 的事，不是 NoPeer 的
        Assert.Equal(15, Absent().Count(a => !IsRoundNine(a) && !IsRoundTen(a)) - absent.Count);
        // 探針名字是 P_Peer<型別>，把型別切出來對表
        var types = absent.Select(a => a["P_Peer".Length..]).ToList();
        foreach (var type in types)
            Assert.True(WinUi.NoPeer.Contains(type), $"量到 <{type}> 不在 UIA 樹上，但表沒把它列進 NoPeer");
        foreach (var type in WinUi.NoPeer)
            Assert.True(types.Contains(type, StringComparer.Ordinal), $"表說 <{type}> 沒有節點，但第三輪沒有量過它");

        // ⚠ ProgressRing 有節點（同一輪量的），不要跟上面那一批一起算
        Assert.Equal("忙碌 ", NameOf("P_PeerProgressRing2"));
    }

    /// <summary>
    /// ⚠ <c>AutomationProperties.Name=""</c> 會被當成沒設、名稱退回內容；
    /// 而 <c>Name=" "</c>（一個空白）算數，名稱就真的是那一個空白。
    ///
    /// ⚠ 所以只檢查「Name 有沒有寫」的規則會漏掉空白那一種 ——
    ///   寫了，而且螢幕閱讀器念出來什麼都沒有。
    /// </summary>
    [Fact]
    public void An_empty_name_falls_back_to_content_but_a_single_space_does_not()
    {
        // 空字串 → 跟完全不寫一樣，退回內容
        Assert.Equal("空字串旁的內容", NameOf("P_EmptyName"));
        Assert.Equal("空字串旁的文字", NameOf("P_EmptyNameTextBlock"));
        Assert.False(WinUi.NameAttributeCounts(""));

        // 一個空白 → 算數，名稱就是那個空白（U+0020），不是內容
        Assert.Equal(" ", NameOf("P_SpaceName"));
        Assert.True(WinUi.NameAttributeCounts(" "));

        Assert.False(WinUi.NameAttributeCounts(null));
    }

    /// <summary>
    /// 綁 <c>ItemsSource</c> 的項目，名稱從哪裡來。⚠ 沒有覆寫 <c>ToString</c> 的物件
    /// 會念出**型別的完整名稱**（連命名空間），那對使用者毫無意義 —— 跟 WPF 一樣。
    /// </summary>
    [Fact]
    public void Bound_items_are_named_by_to_string_and_fall_back_to_the_type_name()
    {
        var items = File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"))
                        .Where(l => l.StartsWith("item|C_Bound", StringComparison.Ordinal))
                        .Select(l => (Id: l.Split('|')[1], Name: l.Split('|')[3]))
                        .ToList();
        Assert.Equal(8, items.Count);

        Assert.Equal("綁字串一", items.Single(i => i.Id == "C_BoundStrings[0]").Name);
        Assert.Equal("有ToString一", items.Single(i => i.Id == "C_BoundWithToString[0]").Name);
        Assert.Equal("顯示成員一", items.Single(i => i.Id == "C_BoundDisplayMember[0]").Name);
        // ⚠ 沒覆寫 ToString → 完整型別名，而且兩筆**一模一樣**（分不出是哪一筆）
        Assert.Equal("WinUiOracle.NoToString", items.Single(i => i.Id == "C_BoundNoToString[0]").Name);
        Assert.Equal(items.Single(i => i.Id == "C_BoundNoToString[0]").Name,
                     items.Single(i => i.Id == "C_BoundNoToString[1]").Name);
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

    /// <summary>
    /// ⚠ **這張表上「會被判定」的型別，每一個都要有探針站在後面。**
    ///
    /// 那幾組集合（Interactive／Inputs／Lists／Items）是照 WinUI 的型別關係列的，比量到的多：
    /// 35 種會被判定、只有 18 種有探針。差的那 17 種裡包含 `MenuFlyoutItem` —— 而它的字其實在
    /// `Text`、不在 `Content`，表上根本放錯組。所以 <c>WinUi.Measured</c> 那道門不是保險，
    /// 是憲法第 3 條本身。
    ///
    /// 這條測試從 `MainWindow.xaml` 的探針回推，釘住兩個方向：**名單裡的都真的有探針**，
    /// 而且**有探針又會被判定的都在名單裡**。往集合加型別卻沒加探針，這裡會紅。
    /// </summary>
    [Fact]
    public void Every_judged_winui_type_has_a_probe_behind_it()
    {
        var xaml = File.ReadAllText(Path.Combine(OracleDir(), "MainWindow.xaml"));
        var probed = Regex.Matches(xaml, "<([A-Za-z][A-Za-z0-9]*)\\s[^>]*x:Name=\"[PC]_")
            .Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        Assert.True(probed.Count > 20, $"只從 MainWindow.xaml 回推到 {probed.Count} 種型別 —— 樣式壞了");

        // ⚠ ListViewItem 是靠容器裡的 item| 那幾列量到的，它自己沒有 P_ 探針
        var byItems = new[] { "ListViewItem" };
        foreach (var t in WinUi.Measured)
            Assert.True(probed.Contains(t) || byItems.Contains(t), $"{t} 在 Measured 名單裡，但沒有探針量過它");

        // ⚠ **「有探針」不等於「量到了」。** 探針寫了、元素卻不在 UIA 樹上的，
        //   那一輪量到的是「量不到」—— 把它算成量過，就會把一個拿不到答案的型別放進判定。
        //   （MenuFlyoutItem 就是這樣被抓出來的：P_MenuItem 寫了，但 MenuFlyout 關著沒實體化。）
        var absent = Absent().ToHashSet(StringComparer.Ordinal);
        var realized = Probes()
            .Where(p => !absent.Contains(p.Key))
            .Select(p => p.Value.Name.LocalName).ToHashSet(StringComparer.Ordinal);

        var judged = WinUi.Interactive
            .Concat(WinUi.Inputs).Concat(WinUi.Lists).Concat(WinUi.Items);
        foreach (var t in judged.Where(realized.Contains))
            Assert.True(WinUi.Measured.Contains(t), $"{t} 有探針、而且真的在樹上量到了，卻不在 Measured 名單裡");

        // ⚠ 這幾種刻意不在名單裡：不是「還沒量」，是**量了而量到的是量不到**（坑 105 的形狀）
        foreach (var t in WinUi.Unrealizable)
            Assert.DoesNotContain(t, WinUi.Measured);
        // 反方向：Unrealizable 裡的每一種都要真的有一個 absent 的探針站在後面，
        // 不然那一組就變成「想擋什麼就寫什麼」
        foreach (var t in WinUi.Unrealizable.Where(x => x != "ComboBoxItem"))
            Assert.True(AllProbes().Any(p => p.Value.Name.LocalName == t && absent.Contains(p.Key)),
                $"{t} 被當成「量不到」，卻沒有一個 absent 的探針證明它");
    }

    /// <summary>
    /// ⚠ **ToolTip 連 HelpText 都進不去，而這一點跟 WPF 不一樣。**
    ///
    /// WPF 量到的是「ToolTip 只給 HelpText」，所以那邊至少還有東西進得了 UIA；
    /// WinUI 這邊七個 ToolTip 探針**一個都沒有** HelpText —— 整棵樹上唯一有 HelpText 的是
    /// `P_ComboBox`，而它的來源是 `PlaceholderText`。
    ///
    /// ⚠ **這同時解釋了第二輪那個例外**：「PlaceholderText 在 TextBox 上算、在 ComboBox 上不算」
    /// 不是隨機的 —— ComboBox 的那段字確實進了 UIA，只是落在 HelpText 那一格，
    /// 而 HelpText 不是名稱。
    ///
    /// ⚠ 只有非空的 HelpText 才會有列，所以 `help|[count]` 那一列是**必要的**：
    /// 少了它，「腳本根本沒讀到」跟「真的沒有 HelpText」長得一模一樣（坑 98）。
    /// </summary>
    [Fact]
    public void A_tooltip_reaches_neither_the_name_nor_the_help_text()
    {
        var rows = File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"))
            .Where(l => l.StartsWith("help|", StringComparison.Ordinal)).ToList();
        var count = rows.Single(l => l.StartsWith("help|[count]|", StringComparison.Ordinal));
        Assert.Equal("help|[count]|1 with help text", count);

        var withHelp = rows.Where(l => l != count).Select(l => l.Split('|')[1]).ToList();
        Assert.Equal(["P_ComboBox"], withHelp);                       // 來源是 PlaceholderText，不是 ToolTip
        Assert.DoesNotContain(withHelp, p => IsRoundFour(p));         // 七個 ToolTip 探針一個都沒有

        // ⚠ 對照組：一模一樣的圖示按鈕，差別只在有沒有 ToolTip —— 量到的 Name 完全相同
        var m = Measured().ToDictionary(x => x.Probe, x => x.Name, StringComparer.Ordinal);
        Assert.Equal("-", m["P_TipIconOnly"]);
        Assert.Equal("-", m["P_TipNone"]);
        // 反方向：有內容／有明寫名稱的時候 ToolTip 蓋不掉它們
        Assert.Equal("按鈕的內容", m["P_TipAndContent"]);
        Assert.Equal("明寫的名稱", m["P_TipAndName"]);
    }

    /// <summary>
    /// <c>part|</c> 那幾列：**框架自己在程式碼裡替自己範本的零件命名**。
    /// 這不是閒置的量測 —— WinUiNameRule 擋住「框架控制項範本裡的零件」就是靠它，
    /// 語料上 powertoys 的 <c>CustomNavigationViewStyle.xaml</c>（抄系統範本再改）
    /// 有四處零件因此不被報成沒有名稱。
    /// ⚠ 這條是變異測試補上的：把凍結檔裡的 <c>part|</c> 列刪掉，原本一條測試都不會紅。
    /// </summary>
    [Fact]
    public void The_framework_names_the_parts_of_its_own_templates()
    {
        var rows = File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"))
            .Where(l => l.StartsWith("part|", StringComparison.Ordinal))
            .ToList();
        var count = rows.Single(l => l.StartsWith("part|[count]", StringComparison.Ordinal));
        var named = rows.Where(l => !l.StartsWith("part|[", StringComparison.Ordinal))
            .Select(l => l.Split('|'))
            .ToDictionary(p => p[1], p => p[2], StringComparer.Ordinal);

        // 空的結果長得跟乾淨的結果一樣，所以計數列先對 —— 讀壞了不能看起來像「框架什麼都沒命名」。
        Assert.Equal($"part|[count]|{named.Count} framework-named", count);
        Assert.Equal(4, named.Count);

        // 這四個就是那道門的證據。名稱是在地化字串，所以只確認「不是空的」。
        foreach (var part in new[] { "NavigationViewBackButton", "TogglePaneButton", "CloseButton", "AddButton" })
        {
            Assert.True(named.ContainsKey(part), $"{part} 不在 part| 那幾列裡，那道門就沒有證據了");
            Assert.False(string.IsNullOrWhiteSpace(named[part]), $"{part} 的名稱是空的");
        }

        // 這些零件在 XAML 裡沒有任何名稱相關的屬性 —— 名稱只可能是框架的程式碼給的，
        // 那正是「這段程式碼不在這個專案裡」的意思。
        Assert.DoesNotContain(named.Keys, k => Probes().ContainsKey(k));
    }

    /// <summary>
    /// 第七輪那九個探針量到的，就是 <c>TreeViewItem</c> 的三條路（而且三條都在這裡釘住）：
    /// <list type="number">
    ///   <item>Content 屬性或內容就是一個 TextBlock → 那段字</item>
    ///   <item>內容是一層容器、裡面**只有一個** TextBlock → 那段字還是進得來</item>
    ///   <item>其餘 → 名稱是資料物件的 <c>ToString()</c>，也就是
    ///     <c>WinUiOracle.NoToString</c>（**不是空字串**）</item>
    /// </list>
    /// ⚠ 第三條是這一輪最重要的一件：報告如果說「沒有名稱」就是假話。
    /// ⚠ 這裡拿 UIA 真的回報的字串比，所以它同時釘住「後備真的是 ToString」——
    /// 探針的資料類別就叫 <c>NoToString</c> 而且刻意不覆寫，名稱才會長這樣。
    /// </summary>
    [Fact]
    public void The_name_of_a_tree_item_is_the_text_one_level_in_or_the_items_type()
    {
        const string ToStringOfTheItem = "WinUiOracle.NoToString";
        var names = Measured().Where(m => IsRoundSeven(m.Probe)).ToDictionary(m => m.Probe, m => m.Name);
        Assert.Equal(9, names.Count);                        // 空的結果長得跟乾淨的結果一樣

        // （一）自己身上就有字
        Assert.Equal("項目自己的字", names["P_TviContent"]);
        Assert.Equal("項目明寫的名稱", names["P_TviNamed"]);
        Assert.Equal("綁進來的字", names["P_TviBoundText"]);   // 內容直接就是一個 TextBlock
        // （二）包一層容器、裡面只有一個 TextBlock —— 字還是進得來
        Assert.Equal("格子裡的字", names["P_TviGridText"]);
        // （三）其餘全部落到資料物件的 ToString()，不是空的
        foreach (var probe in (ReadOnlySpan<string>)["P_TviBare", "P_TviIconOnly", "P_TviGridIconText",
                                                     "P_TviTwoBlocks", "P_TviDeep"])
            Assert.True(names[probe] == ToStringOfTheItem,
                $"{probe} 量到的是「{names[probe]}」，不是資料物件的 ToString()");
    }

    /// <summary>
    /// ⚠ **那一層是 TreeViewItem 專屬的。** 同樣的 Grid&gt;TextBlock 形狀，Button 量到的是
    /// 空的（<c>P_NestedGridOnly</c>，第七輪補量的對照組）。把那一層套給所有 Content 控制項
    /// 就是一批假的 Pass —— 這一條就是那條界線的量測證據。
    /// </summary>
    [Fact]
    public void The_same_one_level_does_not_apply_to_a_button()
    {
        var names = Measured().ToDictionary(m => m.Probe, m => m.Name);
        Assert.Equal("格子裡的字", names["P_TviGridText"]);   // TreeViewItem：進得來
        Assert.Equal("-", names["P_NestedGridOnly"]);         // Button：一模一樣的形狀，空的
    }
    /// <summary>
    /// `size|` 那幾列，照探針的組分開：`""` = 明寫 20×20 的八支、`"Bare"` = 平台預設的四支、
    /// `"Grid"` = 擺在 10 寬格子裡的兩支。`P_SzButton` → `Button`。
    /// </summary>
    private static Dictionary<string, (double W, double H)> Sizes(string group)
    {
        var rows = new Dictionary<string, (double, double)>(StringComparer.Ordinal);
        foreach (var line in File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt")))
        {
            if (!line.StartsWith("size|P_Sz", StringComparison.Ordinal)) continue;
            var f = line.Split('|');
            var probe = f[1]["P_Sz".Length..];
            // ⚠ 分組靠前綴，而「沒有前綴」要靠**其他組一個都不中**來判，不是靠「不是 Bare」——
            //   不然哪天多一組，它會默默落進第一組，而那一組有 Assert.Equal(8, …) 守著筆數、
            //   卻不會說出那一支其實屬於別組。
            var mine = group.Length > 0
                ? probe.StartsWith(group, StringComparison.Ordinal)
                : !probe.StartsWith("Bare", StringComparison.Ordinal) && !probe.StartsWith("Grid", StringComparison.Ordinal) && !probe.StartsWith("Min", StringComparison.Ordinal);
            if (!mine) continue;
            var wh = f[2].Split('x');
            rows[probe[group.Length..]] =
                (double.Parse(wh[0], System.Globalization.CultureInfo.InvariantCulture),
                 double.Parse(wh[1], System.Globalization.CultureInfo.InvariantCulture));
        }

        return rows;
    }

    /// <summary>
    /// **第八輪的那條事實：WinUI 的預設樣式會把大小撐到最小值，而明寫的 Width／Height 擋不住它。**
    ///
    /// 這一條是 <see cref="WinUi.ThemeMinimum"/> 跟真值之間唯一的把關。沒有它，那張表
    /// 改錯一格不會有人紅 —— 而改錯的方向如果是「以為有下限其實沒有」，就是整批漏報；
    /// 反過來是整批假紅燈。兩個方向都在下面釘著。
    ///
    /// ⚠ 每一支探針都寫 `Width="20" Height="20"`，所以排出來應該是
    /// **max(20, 那一種的主題最小值)** —— 這就是「明寫的擋不擋得住」那句話的算式形式。
    /// </summary>
    [Fact]
    public void The_theme_minimum_beats_a_smaller_explicit_size()
    {
        const double written = 20;
        var sizes = Sizes("");

        // 空的結果長得跟乾淨的結果一樣（坑 98）：先確認真的讀到了八支。
        Assert.Equal(8, sizes.Count);
        Assert.Contains("size|[count]|15 measured", File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt")));

        foreach (var (control, measured) in sizes)
        {
            var min = WinUi.ThemeMinimum(control);
            Assert.True(min is not null, $"{control} 有探針卻不在 ThemeMinimum 裡");
            Assert.Equal(Math.Max(written, min!.Value.Width ?? 0), measured.W);
            Assert.Equal(Math.Max(written, min.Value.Height ?? 0), measured.H);
        }

        // 反方向：表上說量過的，每一種都要有探針 —— 不然那張表就變成「想寫什麼就寫什麼」。
        Assert.Equal(
            WinUi.SizeMeasured.OrderBy(x => x, StringComparer.Ordinal),
            sizes.Keys.OrderBy(x => x, StringComparer.Ordinal));
    }

    /// <summary>
    /// ⚠ **量到的最小值全部 ≥ 24，所以後果不是「門檻變嚴」，是「有幾種永遠不可能太小」。**
    /// 這一條把那個推論釘在真值上：哪天 WinUI 把某個最小值調到 24 以下，
    /// 「CheckBox 不可能太小」這句話就不成立了，而規則與文件都在講那句話。
    /// </summary>
    [Fact]
    public void Every_measured_minimum_is_at_least_the_wcag_target()
    {
        foreach (var (control, measured) in Sizes(""))
            foreach (var (axis, value) in (ReadOnlySpan<(string, double)>)[("width", measured.W), ("height", measured.H)])
                Assert.True(value >= 24 || value == 20,
                    $"{control} 的 {axis} 量到 {value.ToString(System.Globalization.CultureInfo.InvariantCulture)}：既不是明寫的 20、也沒有到 24，那是第三種情形，要回去看量測");
    }
    /// <summary>
    /// **10 寬的格子裡，排出來的大小（`ActualWidth`）不受格子影響。**
    ///
    /// ⚠⚠ 這一條釘的是**排版**，不是點得到的範圍。第八輪據此寫「格子卡不住下限」，那是錯的：
    /// 2026-12-24 量 hit test（`facts/winui-grid-hits.txt`），120 寬的 CheckBox 在 10 寬的格子裡只點得到 10，
    /// 20 寬的 Button 也只點得到 10 —— 格子把超出去的那一段裁掉。規則照後者判（`SizeRule` 先套下限、再套格子）。
    /// 這一條留著，是因為「排出來 120、點得到 10」兩個數字並排才看得出 ActualWidth 會騙人。
    ///
    /// `GridButton` 是對照組（那一種沒有下限）。
    /// </summary>
    [Fact]
    public void A_narrow_grid_cell_does_not_cap_the_theme_minimum()
    {
        var grid = Sizes("Grid");
        Assert.Equal(2, grid.Count);
        Assert.Equal((120, 32), grid["CheckBox"]);   // 下限贏過 10 寬的格子
        Assert.Equal((20, 20), grid["Button"]);      // 對照組：沒有下限，明寫的 20 也沒被卡成 10

        // 同一種控制項在 StackPanel 裡量到的要一樣 —— 不然「贏的是下限」就說不通，
        // 可能只是格子那一格剛好算出別的數字。
        Assert.Equal(Sizes("")["CheckBox"], grid["CheckBox"]);
        Assert.Equal(Sizes("")["Button"], grid["Button"]);
    }
    /// <summary>
    /// **明寫的 `MinWidth`／`MinHeight` 贏過佈景的 Setter。**
    ///
    /// 這一支是 `SizeRule.Floor` 裡那道「專案自己寫了就不套下限」的唯一證據。
    /// 沒有那一道，錯的方向是**假綠燈**（`MinWidth="16"` 的 CheckBox 會被算成 120 寬而 Pass）。
    /// </summary>
    [Fact]
    public void An_explicit_minimum_beats_the_theme_setter()
    {
        var min = Sizes("Min");
        Assert.Single(min);
        Assert.Equal((32, 26), min["CheckBox"]);                 // 明寫的 32x26 贏
        Assert.Equal((120, 32), Sizes("")["CheckBox"]);          // 對照組：沒明寫就是佈景的 120x32
    }

    /// <summary>
    /// 第十三輪：<see cref="WinUi.SystemStyles"/> 每一份都有探針，而且量到的就是那張表講的 ——
    /// 停得到、系統焦點框開著、看得見、外圈 2（全是預設值），範本換了但畫出來的字是 Content（或樣式自己給的那個字元）。
    /// 反方向也釘：每一支系統樣式探針的鍵都在表上，表上沒有沒量過的鍵。
    /// </summary>
    [Fact]
    public void Every_system_style_on_the_table_was_measured()
    {
        var lines = File.ReadAllLines(Path.Combine(OracleDir(), "facts", "winui-names.txt"));
        var rows = lines.Where(l => l.StartsWith("sys|P_", StringComparison.Ordinal)).Select(l => l.Split('|'))
            .ToDictionary(p => p[1], p => p.Skip(2).Select(kv => kv.Split('=', 2)).ToDictionary(kv => kv[0], kv => kv[1]), StringComparer.Ordinal);
        Assert.Contains($"sys|[count]|{rows.Count} measured", lines);
        Assert.True(rows.Count >= 7, $"只讀到 {rows.Count} 列");   // 空的結果長得跟乾淨的結果一樣

        var probes = Probes();
        var covered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (probe, m) in rows)
        {
            var e = probes[probe];
            var key = XamlA11y.Core.Rules.WinUiStyles.KeyOf((string?)e.Attribute("Style"));
            Assert.True(key is not null && WinUi.SystemStyles.TryGetValue(key, out _), $"{probe} 的樣式 {key} 不在 WinUi.SystemStyles 上");
            var style = WinUi.SystemStyles[key!];
            covered.Add(key!);
            Assert.Equal(style.Target, e.Name.LocalName);
            // 這幾格就是 SystemStyleDefaults 那句「沒改」的證據
            Assert.Equal(("True", "True", "Visible", "2,2,2,2", "set"), (m["tab"], m["sfv"], m["vis"], m["ring"], m["template"]));
            var content = (string?)e.Attribute("Content") ?? style.Content;
            var drawn = content is null ? "-" : string.Concat(content.Select(c => c >= 0xE000 && c <= 0xF8FF ? $"U+{(int)c:X4}" : c.ToString()));
            Assert.True(drawn == m["drawn"], $"{probe}：畫出來的是「{m["drawn"]}」，表說會是「{drawn}」");
        }
        Assert.Equal(WinUi.SystemStyles.Keys.Order(StringComparer.Ordinal), covered.Order(StringComparer.Ordinal));
        Assert.Contains("IsTabStop", WinUi.SystemStyleDefaults);
        // ⚠ 沒量過的屬性不能變成「沒設」：Foreground 這些份樣式真的改了，問它要說讀不準
        Assert.True(XamlA11y.Core.Rules.WinUiStyles.FromSystem("AccentButtonStyle", "Button", "Foreground").Unreadable);
        Assert.Equal((null, false), (XamlA11y.Core.Rules.WinUiStyles.FromSystem("AccentButtonStyle", "Button", "IsTabStop") is var t ? (t.Value, t.Unreadable) : default));
        // 焦點框用像素量過的那兩份
        Assert.Contains("focus|P_FcAccent|visible", lines);
        Assert.Contains("focus|P_FcDefaultStyle|visible", lines);
    }
}

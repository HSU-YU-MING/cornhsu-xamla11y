using System.Text.RegularExpressions;
using XamlA11y.Core.Analysis;
using Xunit;

namespace XamlA11y.Tests;

/// <summary>
/// WinUI 的名稱判定。⚠ 這裡每一條都釘一個**量到的**事實，而且好幾條是為了擋住第一版踩的錯
/// —— 第一版在 powertoys 上報了 669 筆，其中絕大多數是誤報。
/// </summary>
public class WinUiNameTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                              "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"using:A\"";

    private static AuditResult WinUi(string body, string extraNs = "") =>
        new Folder().Add("U/Page.xaml", $"<Page {Ns} {extraNs}>{body}</Page>").Audit();

    private static AuditResult Wpf(string body) =>
        new Folder().Add("W/Page.xaml", "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
            $"xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:l=\"clr-namespace:A\">{body}</Window>").Audit();

    /// <summary>
    /// ⚠ **這是整件事的起點**：在接上判定層之前，WinUI 的檔整個不被分析，所以一個沒有名稱的
    /// WinUI 按鈕工具連看都沒看（憲法第 2 條的「工具沒看到」那一邊）。
    /// </summary>
    [Fact]
    public void A_nameless_winui_button_is_now_actually_judged()
    {
        var r = WinUi("<Button/>");
        Assert.Equal(["missing-name"], r.Findings.Select(f => f.Kind.Slug));
        // ⚠ 這個檔**同時**還算「外來」：其餘十三種規則真的沒跑，方言統計與那道門不能變
        Assert.Equal([("U/Page.xaml", "WinUI/UWP")], r.Foreign);
        Assert.Equal(["U/Page.xaml"], r.NamesOnly);
    }

    /// <summary>⚠ x:Uid 在兩個框架上的答案**相反**，所以兩邊都要釘。量測：facts/uid.txt 與 WinUI 三輪。</summary>
    [Fact]
    public void Uid_stops_the_judgement_on_winui_but_not_on_wpf()
    {
        // WinUI：名稱從 .resw 來，我們看不到那份資源 → 不判
        Assert.Empty(WinUi("<Button x:Uid=\"B_Save\"/>").Findings);
        // WPF：x:Uid 跟名稱完全無關（量過，六個案例）→ 照判，不然真的缺名稱會被默默放過
        Assert.Equal(["missing-name"], Wpf("<Button x:Uid=\"B_Save\"/>").Findings.Select(f => f.Kind.Slug));
    }

    /// <summary>
    /// ⚠ 擋第一版的錯：把量到的「名稱不會從文字來」當成「所以沒有名稱就是錯」。
    /// 那是兩個不同的主張，結果 <c>&lt;ScrollViewer MaxHeight="200"&gt;</c> 被報成 list-no-name。
    /// </summary>
    [Fact]
    public void Controls_that_never_needed_a_name_are_not_candidates_at_all()
    {
        var r = WinUi("<ScrollViewer MaxHeight=\"200\"><Border><Grid><StackPanel/></Grid></Border></ScrollViewer>");
        Assert.Empty(r.Findings);
        Assert.Equal(0, r.Candidates);   // 不是「判了沒事」，是根本不該進分母
    }

    /// <summary>
    /// ⚠ 擋第一版的錯：那幾組集合是照型別關係列的，比量到的多 —— 35 種會被判定、只有 18 種
    /// 有探針。沒有這道門，規則就會對沒實查過的型別開火（憲法第 3 條）。
    /// </summary>
    [Fact]
    public void A_type_with_no_probe_behind_it_is_not_judged()
    {
        // MenuFlyoutItem 沒有探針，而且它的字其實在 Text、不在 Content —— 表上還放錯組
        var r = WinUi("<MenuFlyoutItem x:Name=\"Pin\"/>");
        Assert.Empty(r.Findings);
        Assert.True(r.Blocked > 0, "沒量過要算『卡住』，不是算通過");

        // 有探針的照判，不然這條測試用「全部放過」也會綠
        Assert.Equal(["missing-name"], WinUi("<Button/>").Findings.Select(f => f.Kind.Slug));
    }

    /// <summary>⚠ ComboBoxItem 不是「還沒量」，是**量過而且量不到**：ComboBox 關著時一個項目都不實體化（坑 105）。</summary>
    [Fact]
    public void Items_that_the_oracle_could_not_instantiate_are_not_judged()
    {
        Assert.Empty(WinUi("<ComboBox Header=\"選\"><ComboBoxItem Tag=\"1\"/></ComboBox>").Findings);
    }

    /// <summary>⚠ 範本零件的名稱從套用範本的那個元素流進來，而範本零件三輪都沒量過。</summary>
    [Fact]
    public void Template_parts_are_not_judged()
    {
        var r = WinUi("<Page.Resources><ControlTemplate x:Key=\"T\"><Button x:Name=\"ActionButton\"/></ControlTemplate></Page.Resources>");
        Assert.Empty(r.Findings);
    }

    /// <summary>
    /// ⚠ 量到的、而且**跟 WPF 相反**：內容命名只讀得到一個 TextBlock 子元素。
    /// TextBlock 的字寫在屬性、內文或切成 Run 都讀得到；單一子元素不是 TextBlock 就是空的。
    /// </summary>
    [Fact]
    public void Content_naming_reads_one_textblock_child_and_nothing_else()
    {
        string[] missing = ["missing-name"];

        // 一個 TextBlock 子元素 → 有名字（P_NestedSingleBlock，量到「只包一層的字」）
        Assert.Empty(WinUi("<Button><TextBlock Text=\"存檔\"/></Button>").Findings);
        // ⚠ 字切成好幾個 Run 一樣讀得到，而且中間沒有分隔（P_NestedRuns，量到「第一段第二段」）
        Assert.Empty(WinUi("<Button><TextBlock><Run Text=\"第一段\"/><Run Text=\"第二段\"/></TextBlock></Button>").Findings);

        // 面板包著 → 空的（P_NestedTwoBlocks、P_NestedIconAndText）
        Assert.Equal(missing, WinUi("<Button><StackPanel><TextBlock Text=\"存檔\"/></StackPanel></Button>").Findings.Select(f => f.Kind.Slug));
        Assert.Equal(missing, WinUi("<Button><StackPanel><FontIcon Glyph=\"&#xE74D;\"/><TextBlock Text=\"刪除\"/></StackPanel></Button>").Findings.Select(f => f.Kind.Slug));
        // 埋三層 → 空的（P_NestedDeep）
        Assert.Equal(missing, WinUi("<Button><Border><Grid><TextBlock Text=\"埋三層\"/></Grid></Border></Button>").Findings.Select(f => f.Kind.Slug));
        // 兩個子元素 → 空的
        Assert.Equal(missing, WinUi("<Button><FontIcon Glyph=\"&#xE74D;\"/><TextBlock Text=\"刪除\"/></Button>").Findings.Select(f => f.Kind.Slug));

        // ⚠ **這一案是「單一子元素必須是 TextBlock」那一行的唯一守門人。**
        //   它把兩個量到的事實疊起來：面板包著 → 空的，而 Run 裡的字是讀得到的那種寫法。
        //   少了它，拿掉那一行也不會紅（變異驗過）—— 因為其他幾案的字都寫在屬性裡，
        //   往下撈本來就撈不到，於是「有擋」跟「沒擋」看起來一樣。
        Assert.Equal(missing, WinUi("<Button><StackPanel><TextBlock><Run Text=\"面板裡的字\"/></TextBlock></StackPanel></Button>").Findings.Select(f => f.Kind.Slug));
    }

    /// <summary>⚠ 這張表唯一的例外：PlaceholderText 在 TextBox 上算、在 ComboBox 上不算。規則不能照屬性名寫。</summary>
    [Fact]
    public void Placeholder_text_names_a_textbox_but_not_a_combobox()
    {
        Assert.Empty(WinUi("<TextBox PlaceholderText=\"搜尋\"/>").Findings);
        Assert.Equal(["input-no-name"], WinUi("<ComboBox PlaceholderText=\"請選擇\"/>").Findings.Select(f => f.Kind.Slug));
    }

    /// <summary>
    /// ⚠ LabeledBy **量過了，它真的有效**（P_LabeledComboBox 本來是空的，指了之後有名字）。
    /// 所以理由不能寫「沒量過」—— 不知道的是被指到的那個元素寫了什麼字。
    /// </summary>
    [Fact]
    public void LabeledBy_is_known_to_work_but_the_target_text_is_not_resolved()
    {
        var r = WinUi("<ComboBox AutomationProperties.LabeledBy=\"{x:Bind Lbl}\"/>");
        Assert.Empty(r.Findings);              // 回 Pass 會是假綠燈，所以停在「不知道」
        Assert.True(r.Blocked > 0);
    }

    /// <summary>⚠ 量到的：空字串會退回內容，而只有一個空白**算有名字** —— 那個名字念不出東西。</summary>
    [Fact]
    public void An_empty_name_falls_back_but_a_single_space_counts_and_is_unreadable()
    {
        Assert.Empty(WinUi("<Button AutomationProperties.Name=\"\" Content=\"存檔\"/>").Findings);
        Assert.Equal(["meaningless-name"], WinUi("<Button AutomationProperties.Name=\" \" Content=\"存檔\"/>").Findings.Select(f => f.Kind.Slug));
    }

    /// <summary>⚠ 圖示字元當名稱：這一種是這次最有價值的 finding（powertoys 上真的抓到）。</summary>
    [Fact]
    public void An_icon_font_character_is_not_a_readable_name()
    {
        Assert.Equal(["meaningless-name"], WinUi("<Button Content=\"&#xE8DA;\"/>").Findings.Select(f => f.Kind.Slug));
    }

    /// <summary>⚠ 名稱綁資料：靜態看不到值，專案也改不了這件事 → 不判，不是沒事。</summary>
    [Fact]
    public void A_bound_name_is_not_judged()
    {
        var r = WinUi("<Button AutomationProperties.Name=\"{x:Bind Title}\"/>");
        Assert.Empty(r.Findings);
        Assert.True(r.Blocked > 0);
    }

    /// <summary>⚠ 其餘十三種規則一條都不准跑在 WinUI 檔上 —— 那些是對 WPF 實查出來的。</summary>
    [Fact]
    public void Only_the_name_checks_run_on_winui_files()
    {
        // 這一段在 WPF 上會開好幾種火（吃 Tab 卻不在樹上、點擊目標太小、滑鼠才按得到）
        const string body = "<Border Focusable=\"True\" PointerPressed=\"X\"><Button Width=\"8\" Height=\"8\" Content=\"x\"/></Border>";
        Assert.Empty(WinUi(body).Findings);
        Assert.NotEmpty(Wpf(body).Findings);
    }

    /// <summary>
    /// ⚠ **量過了：WinUI 的 ToolTip 不會變成名稱，而且連 HelpText 都進不去。**
    ///
    /// 七個探針凍在 `facts/winui-names.txt`（`P_TipIconOnly`、`P_TipNoContent`、`P_TipAndContent`、
    /// `P_TipAndName`、`P_TipTextBox`、`P_TipRich`，加上拿掉 ToolTip 的對照組 `P_TipNone`）：
    /// 帶提示的那幾個 Name 全是空的，而 `help|[count]|1 with help text` 說整棵樹上只有一個元素
    /// 有 HelpText —— **而且不是它們任何一個**。
    ///
    /// ⚠ **這一條跟 WPF 不一樣。** WPF 量到「ToolTip 只給 HelpText」，所以那邊至少還有東西；
    /// WinUI 這邊一個只有圖示配 ToolTip 的按鈕，螢幕閱讀器什麼都拿不到。
    ///
    /// ⚠ 這幾條的用途是**擋住一個看起來很合理的改動**：哪天有人想「它有 ToolTip，就當它有名稱吧」，
    /// 這裡會紅。
    /// </summary>
    [Fact]
    public void A_tooltip_never_becomes_the_name()
    {
        string[] missing = ["missing-name"];
        // 只有圖示配 ToolTip —— 真實世界最常見的那一種（powertoys 上 6 筆）
        Assert.Equal(missing, WinUi("<Button ToolTipService.ToolTip=\"刪除這一筆\"><FontIcon Glyph=\"&#xE74D;\"/></Button>")
            .Findings.Select(f => f.Kind.Slug));
        // 什麼內容都沒有，只有 ToolTip
        Assert.Equal(missing, WinUi("<Button ToolTipService.ToolTip=\"只有提示文字\"/>").Findings.Select(f => f.Kind.Slug));
        // 輸入框沒有 Header、只有 ToolTip
        Assert.Equal(["input-no-name"], WinUi("<TextBox ToolTipService.ToolTip=\"輸入框的提示\"/>").Findings.Select(f => f.Kind.Slug));
        // ToolTip 包成元素寫（P_TipRich 量的就是這種）
        Assert.Equal(missing, WinUi("<Button><FontIcon Glyph=\"&#xE713;\"/><ToolTipService.ToolTip><ToolTip><TextBlock Text=\"包成元素的提示\"/></ToolTip></ToolTipService.ToolTip></Button>")
            .Findings.Select(f => f.Kind.Slug));

        // ⚠ 反方向也要釘：有內容／有明寫名稱的時候，ToolTip 不會把它們蓋掉
        Assert.Empty(WinUi("<Button Content=\"按鈕的內容\" ToolTipService.ToolTip=\"提示的內容\"/>").Findings);
        Assert.Empty(WinUi("<Button AutomationProperties.Name=\"明寫的名稱\" ToolTipService.ToolTip=\"提示\" Content=\"內容\"/>").Findings);
    }

    /// <summary>
    /// ⚠ 判定沒改、只改訊息：寫了 ToolTip 的人顯然以為自己已經標上去了，所以那句
    /// 「沒有名稱」後面要把量到的事實講出來，不然看起來像工具沒看到那個 ToolTip。
    /// ⚠ 那句提示必須在 <c>Zh.Reasons</c> 裡有對應 —— 不然中文模式會印英文
    /// （PR #59 的那幾句就是這樣漏掉的，這一版一起補了）。
    /// </summary>
    [Fact]
    public void The_message_says_the_tooltip_does_not_count()
    {
        var withTip = Assert.Single(WinUi("<Button ToolTipService.ToolTip=\"刪除\"><FontIcon Glyph=\"&#xE74D;\"/></Button>").Findings);
        Assert.Equal("<Button> has no accessible name; it has a ToolTip, which in WinUI becomes neither the name nor the help text", withTip.Message);
        Assert.True(XamlA11y.Core.Report.Zh.TryMessage(withTip.Message, out var zh), "這句沒進 Zh.Reasons，中文模式會印英文");
        Assert.Contains("ToolTip", zh);
        Assert.Contains("HelpText", zh);

        // 沒有 ToolTip 的就不要多嘴
        var plain = Assert.Single(WinUi("<Button><FontIcon Glyph=\"&#xE74D;\"/></Button>").Findings);
        Assert.Equal("<Button> has no accessible name", plain.Message);
    }

    /// <summary>⚠ PR #59 的那幾句 Blocked 理由當時沒進 Zh，中文模式會印英文。這條守住它們。</summary>
    [Fact]
    public void Every_reason_this_rule_gives_has_a_chinese_translation()
    {
        // ⚠ 這份清單以前是手列的，而變異測試證明手列的沒有用：第六輪新加的兩句理由
        //   一句都沒被抓到，清單裡還留著一句規則早就不再吐的話。改成直接從原始碼抽 ——
        //   加了新理由卻忘了翻譯，這條會自己紅。
        var src = File.ReadAllText(Path.Combine(ActionContractTests.RepoRoot(),
            "src", "XamlA11y.Core", "Rules", "WinUiNameRule.cs"));
        var reasons = Regex.Matches(src, @"ctx\.Blocked\([^;]*?""(?<r>[a-z][^""]{20,})""")
            .Select(m => m.Groups["r"].Value)
            .Concat(Regex.Matches(src, @"private const string \w*Hint\s*=\s*""(?<r>[^""]{20,})""")
                .Select(m => m.Groups["r"].Value))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        // 抽不到就是正規表示式壞了，不是「這支沒有理由」—— 空的結果長得跟乾淨的結果一樣。
        Assert.True(reasons.Count >= 7, $"只從原始碼抽到 {reasons.Count} 句理由，抽取式壞了");
        foreach (var r in reasons)
            Assert.True(XamlA11y.Core.Report.Zh.TryReason(r, out _), $"「{r}」沒有中文對應");
    }

    /// <summary>
    /// ⚠⚠ **這一條是第五輪最重要的一條：框架自己會給名稱的選取器。**
    ///
    /// P_DatePickerBare／P_TimePickerBare 什麼都沒設，UIA 回報的 Name 是
    /// 「日期選擇器」「時間選擇器」—— 框架給的在地化字串，跟 ProgressRing 同一類。
    ///
    /// ⚠ 那張表把這兩種放在「看 Header」那一組，所以**照表判會說「沒有名稱」**。
    /// 實測：把它們從 <c>WinUi.SelfNaming</c> 拿掉，語料上立刻多 6 筆假紅燈
    /// （powertoys 4、autodarkmode 2，每一筆都是沒給 Header 的裸選取器）。
    ///
    /// ⚠ 不能比對名稱的字串內容 —— 換英文機器會是 "date picker"，所以只能知道「它有」。
    /// </summary>
    [Fact]
    public void The_two_pickers_name_themselves_when_nothing_is_set()
    {
        Assert.Empty(WinUi("<DatePicker/>").Findings);
        Assert.Empty(WinUi("<TimePicker/>").Findings);
        Assert.Empty(WinUi("<DatePicker Header=\"到期日\"/>").Findings);
        // ⚠ 對照：CalendarDatePicker **不是**自己命名的（第二輪量到它看 Header），不要一起算
        Assert.Equal(["input-no-name"], WinUi("<CalendarDatePicker/>").Findings.Select(f => f.Kind.Slug));
    }

    /// <summary>
    /// 第五輪量到的名稱來源。⚠ 兩個是表上原本放錯的位置：
    /// <c>TabViewItem</c> 看 <c>Header</c>（原本在 Contents），
    /// <c>AppBarToggleButton</c> 看 <c>Label</c>（原本哪一組都不在）。
    /// </summary>
    [Fact]
    public void The_fifth_round_types_read_the_property_the_oracle_measured()
    {
        // 按鈕家族：真的都看 Content
        foreach (var c in new[] { "RepeatButton", "DropDownButton", "SplitButton", "ToggleSplitButton" })
        {
            Assert.Empty(WinUi($"<{c} Content=\"有字\"/>").Findings);
            Assert.Equal(["missing-name"], WinUi($"<{c}><FontIcon Glyph=\"&#xE74D;\"/></{c}>").Findings.Select(f => f.Kind.Slug));
        }

        // ⚠ TabViewItem 看 Header，不是 Content
        Assert.Empty(WinUi("<TabViewItem Header=\"分頁\"/>").Findings);
        Assert.NotEmpty(WinUi("<TabViewItem Content=\"分頁\"/>").Findings);

        // ⚠ AppBarToggleButton 看 Label（跟 AppBarButton 一樣）
        Assert.Empty(WinUi("<AppBarToggleButton Label=\"切換\"/>").Findings);
        Assert.NotEmpty(WinUi("<AppBarToggleButton Content=\"切換\"/>").Findings);

        // 項目容器看 Content
        // ⚠ 容器要自己的名稱，**項目有名稱救不了它** —— 量到的就是這樣：C_GridViewItems 的
        //   兩個項目都有 Name，而容器自己那一列是 `name|C_GridViewItems|List|-`。
        //   （這一案原本我寫成 Assert.Empty，被測試抓出來：錯的是我的預期，不是規則。）
        Assert.Equal(["list-no-name"],
            WinUi("<GridView><GridViewItem Content=\"一格\"/></GridView>").Findings.Select(f => f.Kind.Slug));
        Assert.Empty(WinUi("<GridView AutomationProperties.Name=\"顏色\"><GridViewItem Content=\"一格\"/></GridView>").Findings);
        // NavigationView 本身不在判定名單裡（量到的只有它的項目），所以只剩項目要判
        Assert.Empty(WinUi("<NavigationView><NavigationViewItem Content=\"導覽\"/></NavigationView>").Findings);
        Assert.Equal(["item-type-name"],
            WinUi("<NavigationView><NavigationViewItem/></NavigationView>").Findings.Select(f => f.Kind.Slug));

        // 清單容器沒有純文字那一步：量到容器的 Name 是空的，所以要明寫
        Assert.Equal(["list-no-name"], WinUi("<GridView/>").Findings.Select(f => f.Kind.Slug));
        Assert.Equal(["list-no-name"], WinUi("<ListBox/>").Findings.Select(f => f.Kind.Slug));
        Assert.Empty(WinUi("<GridView AutomationProperties.Name=\"顏色\"/>").Findings);
    }

    /// <summary>
    /// ⚠ **「量了，而量到的是量不到」跟「我還沒去量」是兩個不同的答案，理由不能共用一句。**
    /// 上一輪 LabeledBy 那句謊就是這樣來的：理由寫錯，下次讀的人會去補一個補不出來的探針。
    ///
    /// <c>Unrealizable</c> 那四種是探針寫了、元素卻不在 UIA 樹上：ComboBoxItem 與
    /// MenuFlyoutItem／ToggleMenuFlyoutItem（容器關著就不實體化）、TreeView（整個不在樹上）。
    /// <c>TreeViewItem</c> **不在那一組** —— 它連探針都寫不出來（不能直接當 TreeView 的子元素，
    /// XamlCompiler 會失敗），所以走「還沒量」那條。
    /// </summary>
    [Fact]
    public void The_two_kinds_of_not_measured_give_different_reasons()
    {
        static string Why(AuditResult r) => string.Join(" | ", r.Checks.SelectMany(c => c.BlockedReasons.Keys));

        foreach (var c in new[] { "ComboBoxItem", "MenuFlyoutItem", "ToggleMenuFlyoutItem" })
            Assert.Contains("could not get onto the UIA tree", Why(WinUi($"<{c}/>")));
        Assert.Contains("could not get onto the UIA tree", Why(WinUi("<TreeView/>")));

        // ⚠ 這一個走另一句：探針寫不出來，不是量不到
        Assert.Contains("no oracle probe has measured yet", Why(WinUi("<TreeViewItem Content=\"樹\"/>")));

        // 兩句都要有中文，不然中文模式會印英文（上一輪踩過）
        foreach (var r in new[] { "a WinUI control the oracle probed but could not get onto the UIA tree",
                                  "a WinUI control no oracle probe has measured yet" })
            Assert.True(XamlA11y.Core.Report.Zh.TryReason(r, out _), $"「{r}」沒有中文對應");
    }

    /// <summary>
    /// ⚠⚠ 這一輪推翻的那句話。第五輪以前，ControlTemplate 裡的元素一律 Blocked，理由寫
    /// 「名稱從套用範本的元素來」。第六輪量到的是：**裸零件在那棵樹上，名稱是空的**
    /// （<c>name|P_TplPartBare|Button|-</c>）。所以那句話對裸零件是錯的，它是真的沒有名稱。
    /// </summary>
    [Fact]
    public void A_bare_part_of_a_projects_own_control_really_has_no_name()
    {
        var r = WinUi("""
            <Style TargetType="l:MyCard">
              <Setter Property="Template">
                <Setter.Value>
                  <ControlTemplate TargetType="l:MyCard">
                    <Button x:Name="DeleteButton" Width="30" Height="30" />
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>
            """);
        Assert.Equal(["missing-name"], r.Findings.Select(f => f.Kind.Slug));
    }

    /// <summary>
    /// 量到的第二件事：<c>name|P_TplPartUnderNamedHost|Button|-</c> —— **宿主明寫了名稱，
    /// 零件拿到的還是空的**。所以「名稱從套用範本的元素流進來」連宿主有名稱時都不成立。
    /// </summary>
    [Fact]
    public void The_templated_parents_own_name_does_not_reach_the_part()
    {
        var r = WinUi("""
            <Style TargetType="l:MyCard">
              <Setter Property="Template">
                <Setter.Value>
                  <ControlTemplate TargetType="l:MyCard">
                    <Button x:Name="DeleteButton" AutomationProperties.Name="" Width="30" Height="30" />
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>
            """);
        Assert.Single(r.Findings);
    }

    /// <summary>
    /// 量到的第三件事：<c>name|P_TplPartBound|Button|宿主的內容</c> —— 內容走 TemplateBinding
    /// 才拿得到名稱。宿主那一格到底有沒有東西這支看不到，所以是擋著、不是放過。
    /// powertoys 的 <c>Styles/TeachingTip.xaml</c> 是把 TemplateBinding 寫在
    /// <c>&lt;ContentPresenter&gt;</c> 子元素上，兩種寫法都要認得。
    /// </summary>
    [Theory]
    [InlineData("<Button x:Name=\"Go\" Content=\"{TemplateBinding Content}\" />")]
    [InlineData("<Button x:Name=\"Go\"><ContentPresenter Content=\"{TemplateBinding Content}\" /></Button>")]
    public void A_part_fed_by_a_template_binding_is_blocked_not_reported(string part)
    {
        var r = WinUi($"""
            <Style TargetType="l:MyCard">
              <Setter Property="Template">
                <Setter.Value>
                  <ControlTemplate TargetType="l:MyCard">{part}</ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>
            """);
        Assert.Empty(r.Findings);
        Assert.Contains("its content comes from the templated parent through a TemplateBinding",
            r.Checks.SelectMany(c => c.BlockedReasons.Keys));
    }

    /// <summary>
    /// ⚠ 光禿的 <c>&lt;ContentPresenter /&gt;</c>（沒有 TemplateBinding）**不算**內容從宿主來：
    /// 量過了，<c>name|P_TplPartBarePresenter|Button|-</c>，名稱一樣是空的。
    /// 第一版把「有 ContentPresenter 子元素」就當成擋得有理由，那會把一個真問題擋掉。
    /// </summary>
    [Fact]
    public void A_bare_content_presenter_does_not_bring_the_parents_content_in()
    {
        var r = WinUi("""
            <Style TargetType="l:MyCard">
              <Setter Property="Template">
                <Setter.Value>
                  <ControlTemplate TargetType="l:MyCard">
                    <Button x:Name="Go"><ContentPresenter /></Button>
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>
            """);
        Assert.Single(r.Findings);
    }

    /// <summary>
    /// ⚠⚠ 這道門的判斷方式錯過兩次，兩次都在語料上被抓到，所以兩種寫法都留一條測試：
    /// 一、<c>TargetType="TeachingTip"</c>／<c>"ScrollBar"</c> —— 框架的控制項，但不在
    ///    KnownControls 裡，第一版問「這個型別我認得嗎」就把它們放出去了。
    /// 二、<c>TargetType="muxc:TabViewItem"</c> —— 有前綴，但 <c>muxc</c> 指的是
    ///    <c>using:Microsoft.UI.Xaml.Controls</c>，一樣是框架的；第二版問「有沒有前綴」又漏了。
    /// 量到框架真的會在程式碼裡替自己的零件命名（<c>part|NavigationViewBackButton|上一步</c>），
    /// 所以這些零件要擋著，報出來就是假紅燈。
    /// </summary>
    [Theory]
    [InlineData("TeachingTip")]
    [InlineData("ScrollBar")]
    [InlineData("muxc:TabViewItem")]
    [InlineData("Button")]
    public void A_part_of_a_framework_controls_template_is_blocked(string target)
    {
        var r = WinUi($"""
            <Style TargetType="{target}">
              <Setter Property="Template">
                <Setter.Value>
                  <ControlTemplate TargetType="{target}">
                    <Button x:Name="AlternateCloseButton" Width="30" Height="30" />
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>
            """, extraNs: "xmlns:muxc=\"using:Microsoft.UI.Xaml.Controls\"");
        Assert.Empty(r.Findings);
        Assert.Contains("a part of a framework control's own template; that control names its parts in code, outside this project",
            r.Checks.SelectMany(c => c.BlockedReasons.Keys));
    }

    /// <summary>
    /// <c>PART_</c> 開頭的零件：控制項會拿這個名字去 <c>GetTemplateChild</c>，也可能在那裡
    /// 替它命名。跟 WPF 那一支（<c>NameRules.cs</c>）同一條判斷、同一句話。
    /// ⚠ 這條是變異測試補上的 —— 把這道門拿掉，原本一條測試都不會紅。
    /// 語料上 powertoys 的 <c>TitleBar.xaml</c> 有 <c>PART_BackButton</c>、<c>PART_PaneButton</c>。
    /// </summary>
    [Fact]
    public void A_part_named_PART_is_left_to_the_controls_own_code()
    {
        const string tpl = """
            <Style TargetType="l:MyCard">
              <Setter Property="Template">
                <Setter.Value>
                  <ControlTemplate TargetType="l:MyCard">
                    <Button x:Name="{0}" Width="30" Height="30" />
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>
            """;
        var part = WinUi(tpl.Replace("{0}", "PART_BackButton"));
        Assert.Empty(part.Findings);
        Assert.Contains("a template part that its control names in code",
            part.Checks.SelectMany(c => c.BlockedReasons.Keys));
        // 對照組：同一個範本、名字不以 PART_ 開頭，就該報出來
        Assert.Single(WinUi(tpl.Replace("{0}", "BackButton")).Findings);
    }

    /// <summary>
    /// <c>AutomationProperties.AccessibilityView="Raw"</c> 把元素整個拿出那棵樹
    /// （量到的：<c>peer|P_RawButton|absent</c>，而一模一樣沒設它的 <c>P_NotRaw</c> 在）。
    /// 不在樹上的元素沒有名稱可言，要它有名稱就是假紅燈 —— powertoys 的
    /// <c>Controls/ContextMenu.xaml</c> 那個 <c>&lt;ListView&gt;</c> 就是這樣被誤報的。
    /// ⚠ 這不代表「把可互動的控制項藏起來」沒問題，那是另一條還沒有人寫的規則。
    /// </summary>
    [Fact]
    public void A_raw_element_is_not_asked_for_a_name()
    {
        Assert.Empty(WinUi("<Button AutomationProperties.AccessibilityView=\"Raw\" />").Findings);
        Assert.Single(WinUi("<Button />").Findings);
    }
}

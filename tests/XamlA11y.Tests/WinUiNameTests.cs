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

    private static AuditResult WinUi(string body) =>
        new Folder().Add("U/Page.xaml", $"<Page {Ns}>{body}</Page>").Audit();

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
}

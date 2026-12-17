using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// WinUI／UWP 的名稱規則。**只跑名稱，其他十三種一律不跑** —— 那些規則是對 WPF 實查出來的。
///
/// 在這之前 WinUI 的檔整個不被分析，所以「這個 WinUI 按鈕沒有名稱」工具連看都沒看
/// （憲法第 2 條的「工具沒看到」那一邊）。三輪量測（69 個探針凍在
/// <c>prototype/WinUiOracle/facts/winui-names.txt</c>）把名稱從哪裡來量清楚了，這一支把那張表接上判定。
///
/// ⚠ **這裡的每一條都對應量到的那張表**（<see cref="WinUi"/>）。沒量過的走
/// <c>Blocked</c>，不要拿 WPF 的答案推 —— 兩邊真的有一條答案相反：**內容命名只有一層深**。
/// </summary>
internal static class WinUiNameRule
{
    /// <summary>
    /// ⚠ **量過了：WinUI 的 ToolTip 不會變成名稱，而且連 HelpText 都進不去。**
    ///
    /// 七個探針（圖示配提示、只有提示、有內容又有提示、明寫名稱又有提示、輸入框只有提示、
    /// 提示包成元素、以及拿掉提示的對照組）凍在 `facts/winui-names.txt`：
    /// 帶提示的那幾個 Name 全是空的，而 `help|[count]|1 with help text` 那一列說整棵樹上
    /// 只有一個元素有 HelpText —— **而且不是它們任何一個**（是 `P_ComboBox` 的 PlaceholderText）。
    ///
    /// ⚠ **這一條跟 WPF 不一樣。** WPF 量到的是「ToolTip 只給 HelpText」，所以那邊至少還有東西；
    /// WinUI 這邊一個只有圖示配 ToolTip 的按鈕，螢幕閱讀器**什麼都拿不到**。
    ///
    /// 判定因此沒有改（本來就不把它當名稱）。改的是**訊息**：寫了 ToolTip 的人顯然以為自己
    /// 已經標上去了，所以要把這件事講出來，不然那句「沒有無障礙名稱」看起來像工具沒看到它。
    /// </summary>
    private static bool HasToolTip(XElement e, IReadOnlyDictionary<string, string>? res) =>
        res?.ContainsKey("ToolTipService.ToolTip") == true             // x:Uid 給的提示也一樣進不了名稱（P_UidToolTip 量到 -）
        || e.Attribute("ToolTipService.ToolTip") is not null
        || e.Elements().Any(c => c.Name.LocalName == "ToolTipService.ToolTip");

    /// <summary>⚠ 這兩句都要在 <c>Zh.Reasons</c> 裡有對應，不然中文模式會印英文。</summary>
    /// <summary>內容從套用範本的元素流進來：Content 是 TemplateBinding，或內容是帶 TemplateBinding 的 ContentPresenter。
    /// ⚠ 光禿的 `<ContentPresenter />` **不算** —— 量過了（P_TplPartBarePresenter），名稱一樣是空的。</summary>
    private static bool FromTemplatedParent(XElement e) =>
        ((string?)e.Attribute("Content"))?.Contains("TemplateBinding", StringComparison.Ordinal) == true
        || e.Descendants().Any(d => d.Name.LocalName == "ContentPresenter"
               && ((string?)d.Attribute("Content"))?.Contains("TemplateBinding", StringComparison.Ordinal) == true);

    /// <summary>這個 TargetType 是不是專案自己定義的型別。前綴要解析成命名空間才算數：
    /// 沒有前綴 = 預設命名空間 = 框架的；`muxc:` 之類指到 Microsoft.UI.Xaml.* 的也是框架的。</summary>
    private static bool DefinedByProject(XElement tpl, string? target)
    {
        if (target is null) return false;
        var colon = target.IndexOf(':');
        if (colon < 0) return false;                       // 沒前綴 = 框架
        var ns = tpl.GetNamespaceOfPrefix(target[..colon])?.NamespaceName;
        if (ns is null) return false;                      // 解析不出來就當框架（擋著比較安全）
        return !ns.StartsWith("using:Microsoft.UI.Xaml", StringComparison.Ordinal)
            && !ns.StartsWith("using:Windows.UI.Xaml", StringComparison.Ordinal)
            && !ns.StartsWith("clr-namespace:System.Windows", StringComparison.Ordinal)
            && !ns.Contains("schemas.microsoft.com", StringComparison.Ordinal);
    }

    private const string FrameworkPartHint =
        "a part of a framework control's own template; that control names its parts in code, outside this project";

    private const string BoundPartHint =
        "its content comes from the templated parent through a TemplateBinding";

    private const string TipHint = "it has a ToolTip, which in WinUI becomes neither the name nor the help text";

    private const string NoTextHint = "this kind has no plain-text step, so set AutomationProperties.Name";

    /// <summary>
    /// 「沒有名稱」統一從這裡報，而且**最多接一句提示** —— 照這個 repo 既有的
    /// `{E} has no accessible name; {hint}` 形狀寫，那個 hint 會自動走 <c>Zh.Reasons</c> 翻譯。
    ///
    /// ⚠ 有 ToolTip 的時候優先講 ToolTip 那一句：寫了 ToolTip 的人顯然以為自己已經標上去了，
    /// 那是他最需要聽到的一句（而且 WinUI 這邊連 HelpText 都沒有，比 WPF 更嚴重）。
    /// </summary>
    private static void Missing(Context ctx, XElement e, string control, string check, string? hint = null)
    {
        // ⚠ **框架自己會給名稱的型別，在這裡一律當通過 —— 不管它走的是哪一條來源。**
        //   原本只有 NoText 那一條查 SelfNaming，而 DatePicker／TimePicker 走的是 Header，
        //   所以沒給 Header 的會一路掉到這裡被報「沒有名稱」。量過了：它們有名稱（框架給的）。
        //   放這裡而不是放各分支，是因為少放一條就是一批假紅燈，而那很難從測試上看出來。
        if (WinUi.SelfNaming.Contains(control)) { ctx.Pass(check, e); return; }

        var why = HasToolTip(e, WinUiUid.Of(ctx, e)?.Values) ? TipHint : hint;
        var msg = why is null ? $"<{control}> has no accessible name" : $"<{control}> has no accessible name; {why}";
        ctx.Report(KindOf(check), e, msg, check: check, control: control);
    }

    public static void Check(Context ctx, XElement e)
    {
        var control = e.Name.LocalName;
        var check = CheckOf(control);

        // ⚠ 這一行是「誰算候選」的唯一出口。
        //   第一版把「名稱不會從文字來」（量到的 NoText）當成「所以沒有名稱就是錯」，
        //   那是兩個不同的主張 —— 結果 `<ScrollViewer MaxHeight="200">` 被報成 list-no-name。
        //   powertoys 上實測 **669 筆**，其中絕大多數是這個形狀。
        //   要名稱的是那四組策展過的集合（跟 WPF 那一支同一個範圍），不是「所有沒有文字步驟的」。
        if (check is null) return;

        // ⚠ AccessibilityView="Raw"：量到的是**元素整個不在那棵樹上**
        //   （peer|P_RawButton|absent、peer|P_RawNamed|absent，而一模一樣只是沒設這個屬性的
        //   P_NotRaw 在、名稱是空的）。read-names.ps1 的 FindAll 走的就是螢幕閱讀器走的
        //   control view，所以這不是「讀不到」而是「它不在」—— 不在那棵樹上的元素沒有
        //   名稱可言，要它有名稱就是假紅燈。語料上三筆候選都帶這個屬性。
        //   ⚠ 只管這個元素自己：設在容器上會不會connect帶走子元素，沒量過，不要推論。
        if ((string?)e.Attribute("AutomationProperties.AccessibilityView") == "Raw")
        {
            ctx.Pass(check, e);
            return;
        }

        // ⚠⚠ 範本零件：第六輪量過了，而量到的結果**把上一版那句話推翻**。
        //   上一版寫「名稱從套用範本的那個元素流進來」，一律 Blocked。量到的是（facts/winui-names.txt）：
        //     name|P_TplPartBare|Button|-                 裸零件在 UIA 樹上，名稱是空的
        //     name|P_TplPartUnderNamedHost|Button|-        **宿主明寫名稱也不會流進零件**
        //     name|P_TplPartBarePresenter|Button|-         光禿的 ContentPresenter 也不會
        //     name|P_TplPartBound|Button|宿主的內容          內容走 TemplateBinding 才拿得到
        //   所以「名稱從宿主流進來」只有最後那一種成立，其餘三種零件是真的沒有名稱。
        //   一律 Blocked 等於把真問題跟拿不到混在一起 —— 憲法第 2 條。
        //   ⚠ DataTemplate 不走這一條：那裡面是真的元素，名稱來自執行期的資料，
        //   下面那幾支會回「the name comes from data at run time」，語意不一樣。
        if (Context.ControlTemplateOf(e) is { } tpl)
        {
            // (1) 這個範本是在重做「框架自己的控制項」—— 那支控制項的程式碼會替零件命名，
            //     而那段程式碼不在這個專案裡，這支看不到。量到的（part| 那四列）：
            //       NavigationViewBackButton → 上一步、TogglePaneButton → 關閉導覽、
            //       TabView 的 CloseButton → 關閉索引標籤、AddButton → 新增新的索引標籤
            //     powertoys 的 CustomNavigationViewStyle.xaml 就是抄系統範本再改，
            //     報它的 NavigationViewBackButton 沒有名稱就是假紅燈。
            //     ⚠⚠ 這道門的判斷方式錯過兩次，兩次都是在語料上被抓到的：
            //     一、問「這個型別我認得嗎」—— TeachingTip 與 ScrollBar 都是框架的控制項、
            //        都不在 KnownControls 裡，門就開著放過去，powertoys 的 AlternateCloseButton
            //        與 ScrollBar 的 HorizontalLargeDecrease 被報成沒有名稱。
            //     二、問「TargetType 有沒有前綴」—— 以為專案自己的型別才需要前綴。
            //        但 `muxc:` 指的是 using:Microsoft.UI.Xaml.Controls，一樣是框架的，
            //        於是 nugetpe 的 muxc:TabViewItem、muxc:TreeViewItem 又漏出去。
            //     要問的是「這個前綴指到哪個命名空間」：指到專案自己的才算專案的。
            var target = (string?)tpl.Attribute("TargetType");
            if (!DefinedByProject(tpl, target))
            {
                ctx.Blocked(check, e, FrameworkPartHint);
                return;
            }

            // (2) 內容從宿主透過 TemplateBinding 進來（量到：P_TplPartBound）。
            //     宿主那一格到底有沒有東西，這支看不到，所以是擋著而不是放過。
            if (FromTemplatedParent(e))
            {
                ctx.Blocked(check, e, BoundPartHint);
                return;
            }

            // (3) PART_ ：控制項會拿這個名字去 GetTemplateChild，也可能在那裡替它命名。
            //     跟 WPF 那一支（NameRules.cs）同一條判斷、同一句話，兩邊不要分家。
            if (Markup.NameOf(e) is { } part && part.StartsWith("PART_", StringComparison.Ordinal))
            {
                ctx.Blocked(check, e, "a template part that its control names in code");
                return;
            }

            // (4) 專案自己的程式碼替它命名（既有的機制，WPF 那邊也在用）。
            if (ctx.Project.CodeNames(e)) { ctx.Pass(check, e); return; }

            // 其餘的照判下去：量到裸零件就是沒有名稱，而且宿主的名稱不會流進來。
        }

        // ⚠ 第二道：**這個型別真的有探針量過嗎。** 上面那幾組集合比量到的多
        //   （35 種會被判定、只有 18 種有探針）。沒有這道門，規則就會對沒實查過的型別開火 ——
        //   憲法第 3 條說每條規則都要來自實查，這就是那道門。
        if (!WinUi.Measured.Contains(control))
        {
            // ⚠ **「量了，而量到的是量不到」不能跟「我還沒去量」講同一句話。**
            //   前者查過了、答案是這個工具拿不到；後者是我沒做。混成一句就是上一輪
            //   LabeledBy 那句謊的同一類 —— 理由寫錯，下次讀的人會去補一個補不出來的探針。
            // ⚠ 只有**真的沒量過**的才算「不認得的控制項」。量了而量到的是「上不了樹」的那四種
            //   （ComboBoxItem、MenuFlyoutItem、ToggleMenuFlyoutItem、TreeView）這個工具認得，
            //   叫人家去寫 treatAs 是錯的建議 —— 寫了也不會變，它們就是上不了 UIA 樹。
            if (WinUi.Unrealizable.Contains(control))
            {
                ctx.Blocked(check, e, "a WinUI control the oracle probed but could not get onto the UIA tree");
                return;
            }
            // ⚠ 這一行傳 control（= 上「不認得的控制項」清單）是**對的**，但沒有測試蓋得到：
            //   第七輪之後沒有任何一種被判定的型別走得到這裡，而
            //   WinUiNameTests.The_two_kinds_of_not_measured_give_different_reasons 正是在禁止這件事。
            //   所以它是「給以後加了型別卻忘了寫探針的人」的安全網 —— 那條測試會先紅。
            //   變異測試把這個引數拿掉不會有人紅,知道就好,不要因此以為它沒用。
            ctx.Blocked(check, e, "a WinUI control no oracle probe has measured yet", control);
            return;
        }

        // ⚠ 第一道：x:Uid。第十一輪量過 —— WinUI 會從 .resw 把 Content、AutomationProperties.Name、
        //   Header、PlaceholderText、Label 帶進來，**而且資源贏過 XAML 寫的**。所以讀得到那份資源就把它疊在
        //   XAML 上照判（WinUiUid、Resw），讀不到才停在「不判」—— 不是「沒名稱」。
        //   ⚠ 這一道**只對 WinUI 開**：WPF 的 x:Uid 跟名稱完全無關（facts/uid.txt 六個案例、
        //   check-names ok 5 WRONG 0），在 WPF 上不判等於把真的缺名稱默默放過去。
        var uid = WinUiUid.Of(ctx, e);
        if (uid is { Blocked: { } unreadable })
        {
            ctx.Blocked(check, e, unreadable);
            return;
        }
        var res = uid?.Values;

        // 明寫的名稱。量到的規則是「有字就算」：空字串會退回內容，只有一個空白算有名字（UIA 真的回 U+0020）
        // ⚠ 資源給了空的 Name 也一樣退回內容（P_UidEmptyName 量到的是內容）
        var named = res?.GetValueOrDefault("AutomationProperties.Name") ?? (string?)e.Attribute("AutomationProperties.Name");
        if (WinUi.NameAttributeCounts(named))
        {
            if (Markup.IsMarkup(named)) { ctx.Blocked(check, e, "the name comes from data at run time"); return; }
            Say(ctx, e, control, check, named!);
            return;
        }

        // ⚠ LabeledBy **量過了，它真的有效**，而且救得回本來是空的名稱
        //   （`name|P_LabeledComboBox|ComboBox|被指向的標籤`，那個 ComboBox 沒有 Header 也沒有 Content）。
        //   所以這裡不能說「沒量過」—— 不知道的是**被指到的那個元素寫了什麼字**，
        //   而把那段解析出來這一版沒做。回 Pass 會是假綠燈，所以停在「不知道」。
        if (e.Attribute("AutomationProperties.LabeledBy") is not null)
        {
            ctx.Blocked(check, e, "AutomationProperties.LabeledBy names it; this tool does not resolve the target's text yet");
            return;
        }

        switch (WinUi.NameSourceOf(control))
        {
            // 量到它根本沒有 UIA 節點（NoPeer 那一組實測是 absent）：沒有東西需要名字
            case NameSource.Nothing:
            // TextBlock 自己的文字就是名字，它不是互動元件
            case NameSource.Text:
                return;

            case NameSource.Content:
                // ⚠ TreeViewItem 跟其他 Content 控制項**不一樣**，兩件事都是實量的：
                //   （一）它會往內看一層：<TreeViewItem><Grid><TextBlock/></Grid></TreeViewItem>
                //        量到的名稱就是那段字（P_TviGridText）。同樣形狀的 Button 量到的是
                //        **空的**（P_NestedGridOnly），所以這一層不能套給所有 Content 控制項 ——
                //        套下去就是一批假的 Pass。
                //   （二）沒有文字的時候名稱**不是空的**，是資料物件的 ToString()
                //        （P_TviBare、P_TviIconOnly、P_TviGridIconText、P_TviTwoBlocks、P_TviDeep
                //        五支全部量到「WinUiOracle.NoToString」）。所以講「沒有名稱」是假話。
                if (control == "TreeViewItem")
                {
                    TreeItem(ctx, e, control, check, res);
                    return;
                }
                Judge(ctx, e, control, check, TextAt(ctx, e, "Content", res));
                return;

            case NameSource.Header:
                var header = TextAt(ctx, e, HeaderOf(control), res);
                // ⚠ 量到的例外：**PlaceholderText 在 TextBox 上算，在 ComboBox 上不算**
                //   （`name|P_TextBox|Edit|預留文字` vs `name|P_ComboBox|ComboBox|-`）。
                //   規則不能照屬性名寫 —— 兩個控制項都有這個屬性，只有一個會變成名稱。
                if (header is null && WinUi.PlaceholderNames(control)) header = res?.GetValueOrDefault("PlaceholderText") ?? (string?)e.Attribute("PlaceholderText");
                if (header is null && WinUi.StateContentNames(control))
                {
                    StateContent(ctx, e, control, check, res);
                    return;
                }
                Judge(ctx, e, control, check, header);
                return;

            case NameSource.NoText:
                // 量到這一組沒有「純文字」那一步：要嘛明寫名稱、要嘛就是沒有名稱
                // SelfNaming 由 Missing 統一處理（兩個地方各查一次遲早會漂開）
                Missing(ctx, e, control, check, NoTextHint);
                return;

            default:
                // ⚠ 三輪都沒量到的型別（範本零件、GridView…）：不知道，不是沒事
                ctx.Blocked(check, e, "a WinUI control this tool has not measured yet", control);
                return;
        }
    }

    /// <summary>
    /// ⚠ **量到的規則比「一層深」更精準：內容命名只讀得到一個 `TextBlock` 子元素。**
    /// 單一子元素只要不是 TextBlock（面板、Border 都算），名稱就是空的 —— 而 TextBlock 自己的字
    /// 不管寫在 `Text` 屬性、內文、還是切成好幾個 `Run`，**都讀得到**：
    ///
    /// <code>
    /// &lt;Button&gt;&lt;TextBlock Text="只包一層的字"/&gt;&lt;/Button&gt;                     → 只包一層的字
    /// &lt;Button&gt;&lt;TextBlock&gt;&lt;Run Text="第一段"/&gt;&lt;Run Text="第二段"/&gt;&lt;/TextBlock&gt;&lt;/Button&gt; → 第一段第二段
    /// &lt;Button&gt;&lt;StackPanel&gt;兩個 TextBlock&lt;/StackPanel&gt;&lt;/Button&gt;            → 空的
    /// &lt;Button&gt;&lt;Border&gt;&lt;Grid&gt;&lt;TextBlock/&gt;&lt;/Grid&gt;&lt;/Border&gt;&lt;/Button&gt;         → 空的
    /// &lt;Button&gt;&lt;StackPanel&gt;&lt;FontIcon/&gt;&lt;TextBlock/&gt;&lt;/StackPanel&gt;&lt;/Button&gt;  → 空的
    /// </code>
    ///
    /// ⚠ **這一條跟 WPF 相反**，WPF 會往下找到底（P_NestedDeep 那種在 WPF 上有名字）。
    /// ⚠ 第一版寫成「子元素不能再有子元素」，於是 `&lt;TextBlock Text="…"/&gt;` 這個**量到有名字**的
    /// 形狀被報成缺名稱 —— 它的字在屬性裡，`XElement.Value` 是空的。
    /// </summary>
    internal static string? TextAt(Context ctx, XElement e, string property, IReadOnlyDictionary<string, string>? res)
    {
        // 資源給的那一格贏過 XAML 的屬性與內容（P_UidOverride）；給了空的就是空的（P_UidEmptyContent 量到 -）
        if (res?.TryGetValue(property, out var fromResw) == true) return fromResw;
        if ((string?)e.Attribute(property) is { } attr) return attr;
        var slot = e.Element(e.Name.Namespace + $"{e.Name.LocalName}.{property}");
        var content = (slot?.Elements() ?? e.Elements().Where(c => !c.Name.LocalName.Contains('.'))).ToList();
        if (content.Count == 0) return slot is null && !e.HasElements && e.Value.Length > 0 ? e.Value : null;
        if (content.Count != 1) return null;                            // 兩個以上 → 量到的是空的
        if (content[0].Name.LocalName != "TextBlock") return null;      // 不是 TextBlock → 量到的是空的
        return TextOf(ctx, content[0]);
    }

    /// <summary>
    /// 裡面那個 TextBlock 自己的 x:Uid 讀不到的時候回這個（拿參考比，不拿字串比）：
    /// 那段字從資源來、我們看不到，所以外面的控制項有沒有名稱也不知道。
    /// </summary>
    internal static readonly string InnerUidUnreadable = new('\0', 1);

    /// <summary>TextBlock 自己的字：`Text` 屬性，或內文／<c>Run</c> 串起來（量到 Run 之間沒有分隔）。
    /// ⚠ 它自己的 x:Uid 給的 Text 先算（P_UidInner 量到名稱就是資源裡那段字）。</summary>
    private static string? TextOf(Context ctx, XElement block)
    {
        if (WinUiUid.Of(ctx, block) is { } uid)
        {
            if (uid.Blocked is not null) return InnerUidUnreadable;
            if (uid.Values.TryGetValue("Text", out var fromResw)) return fromResw.Length > 0 ? fromResw : null;
        }
        if ((string?)block.Attribute("Text") is { Length: > 0 } text) return text;
        var runs = string.Concat(block.Descendants().Where(d => d.Name.LocalName == "Run").Select(r => (string?)r.Attribute("Text") ?? r.Value));
        if (runs.Length > 0) return runs;
        return block.Value.Length > 0 ? block.Value : null;
    }

    /// <summary>
    /// ToggleSwitch 沒有 Header 的時候：名稱是**現在這個狀態顯示的那段字**（第十一輪量的，`P_Ts*`）。
    /// <code>
    /// 關著、兩段都寫                   → OffContent      （P_TsOnOff：「XAML寫的關」）
    /// IsOn="True"、兩段都寫            → OnContent       （P_TsOnOffIsOn：「開著的字」）
    /// IsOn="True"、只寫了 OffContent   → 空的            （P_TsOffOnlyIsOn）
    /// 兩段都是空字串                    → 空的            （P_TsEmptyOnOff）
    /// 什麼都沒寫（預設的「開啟／關閉」）  → 空的            （P_FcToggleSwitch）
    /// </code>
    /// ⚠ 最後那一列是陷阱：畫面上明明顯示著「關閉」，名稱卻是空的 —— 預設那段字不是這個屬性給的。
    /// ⚠ x:Uid 給的一樣算（P_UidToggleOnOff：「資源給的關」）。powertoys 有 80 個開關只從 .resw 拿到這兩段，
    ///   不接這一條的話它們全部會被報成「沒有名稱」，而量到的是有。
    /// ⚠ 寫成屬性元素（`&lt;ToggleSwitch.OnContent&gt;…`）的沒量過，擋著。
    /// </summary>
    private static void StateContent(Context ctx, XElement e, string control, string check, IReadOnlyDictionary<string, string>? res)
    {
        string? Side(string property)
        {
            if (res?.TryGetValue(property, out var fromResw) == true) return fromResw.Length > 0 ? fromResw : null;
            if ((string?)e.Attribute(property) is { } attr) return attr.Length > 0 ? attr : null;
            return e.Element(e.Name.Namespace + $"{control}.{property}") is not null ? InnerUidUnreadable : null;
        }
        var on = Side("OnContent");
        var off = Side("OffContent");
        if (ReferenceEquals(on, InnerUidUnreadable) || ReferenceEquals(off, InnerUidUnreadable))
        {
            ctx.Blocked(check, e, "its On or Off content is an element, and only text there has been measured");
            return;
        }
        var isOn = res?.GetValueOrDefault("IsOn") ?? (string?)e.Attribute("IsOn");
        if (isOn is null || isOn.Trim().Equals("False", StringComparison.OrdinalIgnoreCase)) { Judge(ctx, e, control, check, off); return; }
        if (isOn.Trim().Equals("True", StringComparison.OrdinalIgnoreCase)) { Judge(ctx, e, control, check, on); return; }
        // 狀態是執行時才知道的（繫結）：兩段都有字 → 哪一段都有名稱；兩段都沒有 → 哪一段都沒有
        if (on is null && off is null) { Judge(ctx, e, control, check, null); return; }
        if (on is null || off is null) { ctx.Blocked(check, e, "its name is the On or Off text, and only one of them is set; which shows depends on IsOn at run time"); return; }
        Judge(ctx, e, control, check, off);
    }

    /// <summary>⚠ AppBarButton 的字在 Label，不在 Header（量到的）。</summary>
    internal static string HeaderOf(string control) => control is "AppBarButton" or "AppBarToggleButton" ? "Label" : "Header";

    /// <summary>
    /// WinUI 的 <c>TreeViewItem</c>：第七輪實量出來的三條路（facts/winui-names.txt）。
    /// <list type="number">
    ///   <item>Content 屬性，或內容就是一個 TextBlock → 那段字就是名稱（跟別的 Content 控制項一樣）</item>
    ///   <item>內容是**一層**容器、而且容器裡**只有一個** TextBlock → 那段字還是進得來
    ///     （P_TviGridText 量到「格子裡的字」）。⚠ 再深一層就進不來了（P_TviDeep 量到型別名），
    ///     兩個以上的 TextBlock 也進不來（P_TviTwoBlocks 量到型別名）。</item>
    ///   <item>以上都不是 → 名稱是**資料物件的 ToString()**，不是空字串。
    ///     所以這裡**不能**走 Missing（那會說「沒有名稱」，是假話）。</item>
    /// </list>
    /// 第三條跟 WPF 的 <c>item-type-name</c> 是同一件事，所以共用同一套判斷
    /// （<c>Code.ReadingOf</c>）與同一個 finding 種類，不要另寫一份會漂開的。
    /// </summary>
    private static void TreeItem(Context ctx, XElement e, string control, string check, IReadOnlyDictionary<string, string>? res)
    {
        if (TextAt(ctx, e, "Content", res) is { } text)
        {
            Judge(ctx, e, control, check, text);
            return;
        }
        // 往內看一層：容器裡剛好一個 TextBlock（量過的那一層，不能再深）
        // 往內看一層：容器裡**剛好一個**子元素，而且那個就是 TextBlock。
        // ⚠ 這兩個條件缺一不可，而且都是量出來的：Grid 裡同時有圖與字（P_TviGridIconText）
        //   量到的是型別名，所以「挑出裡面的 TextBlock」是錯的寫法 —— 要的是「只有它」。
        var content = Markup.ContentElements(e).ToList();
        if (content is [var only] && only.Name.LocalName != "TextBlock"
            && Markup.ContentElements(only).ToList() is [var block]
            && block.Name.LocalName == "TextBlock" && TextOf(ctx, block) is { } nested)
        {
            Judge(ctx, e, control, check, nested);
            return;
        }
        // 剩下的：名稱是資料物件的 ToString()。念出來是什麼要看那個型別，而型別
        // 由範本的 x:DataType 寫明（語料那 5 處全部都有寫）。
        // ⚠ x:DataType 與 DataType 兩種寫法都收：語料上 WinUI 用 x:DataType、WPF 用 DataType
        var tpl = e.Ancestors().FirstOrDefault(a => a.Name.LocalName == "DataTemplate");
        var declared = tpl is null ? null
            : Markup.TypeName((string?)tpl.Attribute(XName.Get("DataType", Markup.XamlNamespace))
                              ?? (string?)tpl.Attribute("DataType"));
        if (declared is null)
        {
            ctx.Blocked(check, e, ItemToStringHint);
            return;
        }
        switch (ctx.Project.Code.ReadingOf(declared))
        {
            case Reading.Text: ctx.Pass(check, e); return;
            case Reading.Unknown: ctx.Blocked(check, e, ItemToStringHint); return;
            default:
                ctx.Report(Kinds.ItemTypeName, e,
                    $"<{control}> has no text, so its name is the item's type name ({Context.Show(declared)})"
                    + "; put the text in AutomationProperties.Name, or in a single TextBlock");
                return;
        }
    }

    private const string ItemToStringHint =
        "its name is the data item's ToString(), and what that reads as is not visible here";

    private static void Judge(Context ctx, XElement e, string control, string check, string? text)
    {
        if (ReferenceEquals(text, InnerUidUnreadable)) { ctx.Blocked(check, e, "the text inside comes from a .resw through x:Uid, and that .resw cannot be read"); return; }
        if (text is null) { Missing(ctx, e, control, check); return; }
        if (Markup.IsMarkup(text)) { ctx.Blocked(check, e, "the name comes from data at run time"); return; }
        Say(ctx, e, control, check, text);
    }

    /// <summary>
    /// 「這串字念不念得出意思」不是框架的事，是螢幕閱讀器的事 —— 所以**共用** WPF 那一支的判斷，
    /// 不要重寫一份會漂開的。字型那一格給 null：WinUI 的圖示字型還沒量過。
    /// </summary>
    private static void Say(Context ctx, XElement e, string control, string check, string text)
    {
        var judged = NameResolver.Judge(text, null);
        switch (judged.Kind)
        {
            case NameKind.Named: ctx.Pass(check, e); return;
            case NameKind.DataBound: ctx.Blocked(check, e, "the name comes from data at run time"); return;
            case NameKind.Missing: Missing(ctx, e, control, check); return;
            default:
                ctx.Report(Kinds.MeaninglessName, e, $"<{control}> has an unreadable accessible name ({NameResolver.Escape(judged.Text ?? text)}): {judged.Why}", check: check, control: control);
                return;
        }
    }

    /// <summary>
    /// 這支規則**吐得出來**的那幾組 check。只查名稱的檔（WinUI／UWP）上就只有它們會跑，
    /// 而 <see cref="Report.Trust"/> 要靠它算出「其餘幾組一條都沒跑」。
    /// ⚠ 放在這裡而不是 <see cref="Checks"/>：那個類別是一整排 const，
    /// <c>FindingsTableTests</c> 會用反射把它當常數表讀，塞一個陣列進去會讓它丟例外。
    /// ⚠ <see cref="CheckOf"/> 的回傳值全在這裡面，有測試守著。
    /// </summary>
    public static readonly string[] Reports =
        [Checks.ControlNames, Checks.InputNames, Checks.ListNames, Checks.ItemNames];

    internal static string? CheckOf(string control) =>
        WinUi.Items.Contains(control) ? Checks.ItemNames
        : WinUi.Inputs.Contains(control) ? Checks.InputNames
        : WinUi.Lists.Contains(control) ? Checks.ListNames
        : WinUi.Interactive.Contains(control) ? Checks.ControlNames
        : null;

    private static Kind KindOf(string check) =>
        check == Checks.InputNames ? Kinds.InputNoName
        : check == Checks.ListNames ? Kinds.ListNoName
        : check == Checks.ItemNames ? Kinds.ItemTypeName
        : Kinds.MissingName;
}

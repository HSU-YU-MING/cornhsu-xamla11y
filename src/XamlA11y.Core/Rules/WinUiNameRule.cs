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
    private static readonly XName Uid = XName.Get("Uid", Markup.XamlNamespace);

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
    private static bool HasToolTip(XElement e) =>
        e.Attribute("ToolTipService.ToolTip") is not null
        || e.Elements().Any(c => c.Name.LocalName == "ToolTipService.ToolTip");

    /// <summary>⚠ 這兩句都要在 <c>Zh.Reasons</c> 裡有對應，不然中文模式會印英文。</summary>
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

        var why = HasToolTip(e) ? TipHint : hint;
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

        // ⚠ 範本零件：名稱從套用範本的那個元素流進來（`{TemplateBinding Content}`），
        //   而**範本零件三輪都沒量過**。powertoys 的 `Styles/TeachingTip.xaml` 實測踩到：
        //   `<Button x:Name="ActionButton">` 在 ControlTemplate 裡，內容是 TemplateBinding，
        //   報「沒有名稱」是假紅燈。
        //   ⚠ DataTemplate 不走這一條：那裡面是真的元素，名稱來自執行期的資料，
        //   下面那幾支會回「the name comes from data at run time」，語意不一樣。
        if (Context.ControlTemplateOf(e) is not null)
        {
            ctx.Blocked(check, e, "a template part: its name comes from the templated parent (not measured)", control);
            return;
        }

        // ⚠ 第二道：**這個型別真的有探針量過嗎。** 上面那幾組集合比量到的多
        //   （35 種會被判定、只有 18 種有探針）。沒有這道門，規則就會對沒實查過的型別開火 ——
        //   憲法第 3 條說每條規則都要來自實查，這就是那道門。
        if (!WinUi.Measured.Contains(control))
        {
            // ⚠ **「量了，而量到的是量不到」不能跟「我還沒去量」講同一句話。**
            //   前者查過了、答案是這個工具拿不到；後者是我沒做。混成一句就是上一輪
            //   LabeledBy 那句謊的同一類 —— 理由寫錯，下次讀的人會去補一個補不出來的探針。
            var why = WinUi.Unrealizable.Contains(control)
                ? "a WinUI control the oracle probed but could not get onto the UIA tree"
                : "a WinUI control no oracle probe has measured yet";
            ctx.Blocked(check, e, why, control);
            return;
        }

        // ⚠ 第一道：x:Uid。量過 —— WinUI 會從 .resw 把 AutomationProperties.Name 帶進來，
        //   而靜態分析看不到那份資源。所以答案是「不判」，不是「沒名稱」。
        //   ⚠ 這一道**只對 WinUI 開**：WPF 的 x:Uid 跟名稱完全無關（facts/uid.txt 六個案例、
        //   check-names ok 5 WRONG 0），在 WPF 上不判等於把真的缺名稱默默放過去。
        if (e.Attribute(Uid) is not null)
        {
            ctx.Blocked(check, e, "x:Uid brings the name in from a .resw this tool cannot read", control);
            return;
        }

        // 明寫的名稱。量到的規則是「有字就算」：空字串會退回內容，只有一個空白算有名字（UIA 真的回 U+0020）
        var named = (string?)e.Attribute("AutomationProperties.Name");
        if (WinUi.NameAttributeCounts(named))
        {
            if (Markup.IsMarkup(named)) { ctx.Blocked(check, e, "the name comes from data at run time", control); return; }
            Say(ctx, e, control, check, named!);
            return;
        }

        // ⚠ LabeledBy **量過了，它真的有效**，而且救得回本來是空的名稱
        //   （`name|P_LabeledComboBox|ComboBox|被指向的標籤`，那個 ComboBox 沒有 Header 也沒有 Content）。
        //   所以這裡不能說「沒量過」—— 不知道的是**被指到的那個元素寫了什麼字**，
        //   而把那段解析出來這一版沒做。回 Pass 會是假綠燈，所以停在「不知道」。
        if (e.Attribute("AutomationProperties.LabeledBy") is not null)
        {
            ctx.Blocked(check, e, "AutomationProperties.LabeledBy names it; this tool does not resolve the target's text yet", control);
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
                Judge(ctx, e, control, check, TextAt(e, "Content"));
                return;

            case NameSource.Header:
                var header = TextAt(e, HeaderOf(control));
                // ⚠ 量到的例外：**PlaceholderText 在 TextBox 上算，在 ComboBox 上不算**
                //   （`name|P_TextBox|Edit|預留文字` vs `name|P_ComboBox|ComboBox|-`）。
                //   規則不能照屬性名寫 —— 兩個控制項都有這個屬性，只有一個會變成名稱。
                if (header is null && WinUi.PlaceholderNames(control)) header = (string?)e.Attribute("PlaceholderText");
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
    private static string? TextAt(XElement e, string property)
    {
        if ((string?)e.Attribute(property) is { } attr) return attr;
        var slot = e.Element(e.Name.Namespace + $"{e.Name.LocalName}.{property}");
        var content = (slot?.Elements() ?? e.Elements().Where(c => !c.Name.LocalName.Contains('.'))).ToList();
        if (content.Count == 0) return slot is null && !e.HasElements && e.Value.Length > 0 ? e.Value : null;
        if (content.Count != 1) return null;                            // 兩個以上 → 量到的是空的
        if (content[0].Name.LocalName != "TextBlock") return null;      // 不是 TextBlock → 量到的是空的
        return TextOf(content[0]);
    }

    /// <summary>TextBlock 自己的字：`Text` 屬性，或內文／<c>Run</c> 串起來（量到 Run 之間沒有分隔）。</summary>
    private static string? TextOf(XElement block)
    {
        if ((string?)block.Attribute("Text") is { Length: > 0 } text) return text;
        var runs = string.Concat(block.Descendants().Where(d => d.Name.LocalName == "Run").Select(r => (string?)r.Attribute("Text") ?? r.Value));
        if (runs.Length > 0) return runs;
        return block.Value.Length > 0 ? block.Value : null;
    }

    /// <summary>⚠ AppBarButton 的字在 Label，不在 Header（量到的）。</summary>
    private static string HeaderOf(string control) => control is "AppBarButton" or "AppBarToggleButton" ? "Label" : "Header";

    private static void Judge(Context ctx, XElement e, string control, string check, string? text)
    {
        if (text is null) { Missing(ctx, e, control, check); return; }
        if (Markup.IsMarkup(text)) { ctx.Blocked(check, e, "the name comes from data at run time", control); return; }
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
            case NameKind.DataBound: ctx.Blocked(check, e, "the name comes from data at run time", control); return;
            case NameKind.Missing: Missing(ctx, e, control, check); return;
            default:
                ctx.Report(Kinds.MeaninglessName, e, $"<{control}> has an unreadable accessible name ({NameResolver.Escape(judged.Text ?? text)}): {judged.Why}", check: check, control: control);
                return;
        }
    }

    private static string? CheckOf(string control) =>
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

using System.Text.RegularExpressions;

namespace XamlA11y.Core.Report;

/// <summary>
/// 繁體中文的訊息：種類的「是什麼、為什麼、怎麼修」在 data/findings.json；每一筆的細節由英文訊息照樣式翻
/// （訊息只在規則裡組一次，翻譯不進規則）。認不得的樣式照英文印 —— 測試逐一核對規則寫得出來的訊息都翻得到。
/// </summary>
public static partial class Zh
{
    public const string ScopeText =
        "靜態檢查：讀 XAML，什麼都沒有執行；程式碼只看型別與屬性的宣告、每個 XAML 自己的 code-behind（有沒有設名稱、內容、鍵盤處理器）。沒有問題不等於符合 WCAG 或任何法規。";

    /// <summary>訊息最長 600 字、原因 200 字；比這個長的不是規則寫的，一段一段剝會是平方。</summary>
    private const int Longest = 2000;

    /// <summary>一筆 finding 的訊息。</summary>
    public static string Message(string m) => TryMessage(m, out var zh) ? zh : m;

    /// <summary>
    /// .NET MAUI 的 finding 句子沒有自己帶「on Windows」的，接在最後的這一段（<c>Context.Report</c> 補的）。
    /// 中文照前面那句翻，再接「（在 Windows 上量的）」。
    /// </summary>
    public const string MeasuredOnWindows = " (measured on Windows)";

    public static bool TryMessage(string m, out string zh)
    {
        zh = m;
        if (m.EndsWith(MeasuredOnWindows, StringComparison.Ordinal) && TryMessage(m[..^MeasuredOnWindows.Length], out var head))
        {
            zh = head + "（在 Windows 上量的）";
            return true;
        }
        if (m.Length > Longest) return false;
        foreach (var (regex, make) in Messages)
            if (regex.Match(m) is { Success: true } match)
            {
                var ok = true;
                zh = make(match, r => { ok &= TryReason(r, out var t); return t; });
                if (ok) return true;
            }
        zh = m;
        return false;
    }

    /// <summary>「看不到」「不判」的原因。</summary>
    public static string Reason(string r) => TryReason(r, out var zh) ? zh : r;

    public static bool TryReason(string r, out string zh)
    {
        zh = r;
        if (r.Length > Longest) return false;
        if (Plain.TryGetValue(r, out var plain)) { zh = plain; return true; }
        // 接在後面的補充一段一段翻：「…; its name becomes the type name」「…; its ToolTip is the help text, not the name」
        foreach (var (regex, tail) in Tails)
            if (regex.Match(r) is { Success: true } m && TryReason(m.Groups["head"].Value, out var head))
            {
                zh = head + "；" + m.Result(tail);
                return true;
            }
        foreach (var (regex, text) in Patterns)
            if (regex.Match(r) is { Success: true } m)
            {
                zh = m.Result(text);
                return true;
            }
        zh = r;
        return false;
    }

    // NonBacktracking：訊息裡有 repo 的字，不能讓它把樣式比對拖垮
    /// <summary>WinUI 焦點那三種關法的中文（WinUiFocusRule 的 why）。</summary>
    private static string WinUiFocus(string why) => why switch
    {
        "a transparent FocusVisualPrimaryBrush" => "的 FocusVisualPrimaryBrush 是透明的",
        "a FocusAdorner that draws nothing" => "的 FocusAdorner 什麼都不畫",
        _ => "設了 " + why,
    };

    private static Regex R(string pattern) => new($"^{pattern}$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking | RegexOptions.Singleline);

    private const string E = "<(?<e>[^<>]+)>";

    private static readonly (Regex, Func<Match, Func<string, string>, string>)[] Messages =
    [
        (R(@"The platform reported an empty accessible name\."), (_, _) => "平台回報的可存取名稱為空。"),
        (R(@"The complete keyboard sequence did not reach the required node\."), (_, _) => "完整的按鍵序列沒有到達必要節點。"),
        (R(@"Focus did not return to the dialog opener\."), (_, _) => "焦點沒有回到開啟對話框的控制項。"),
        (R(@"The focused node did not activate\."), (_, _) => "取得焦點的節點未能啟動。"),
        (R(@"The scenario or capture fingerprint could not be verified\."), (_, _) => "無法驗證情境或採集指紋。"),
        (R(@"The platform did not supply the accessible name\."), (_, _) => "平台未提供可存取名稱。"),
        (R(@"The platform accessibility tree was not captured\."), (_, _) => "未採集到平台無障礙樹。"),
        (R(@"The required node list is empty or invalid\."), (_, _) => "必要節點清單為空或無效。"),
        (R(@"The keyboard sequence or its wait condition was incomplete\."), (_, _) => "按鍵序列或等待條件未完成。"),
        (R(@"The focus image has no visible positive control or settled capture\."), (_, _) => "焦點影像缺少可見的正向對照或等待穩定後的採集。"),
        (R(@"The dialog opener was not established\."), (_, _) => "沒有確認開啟對話框的控制項。"),
        (R(@"The dialog close has no paired opener or focus observations\."), (_, _) => "關閉對話框的紀錄缺少對應的開啟操作或焦點觀測。"),
        (R(@"The opened dialog has no successful close\."), (_, _) => "開啟的對話框缺少成功關閉的紀錄。"),
        (R($"{E} shows bound text but has no accessible name: (?<why>.+)"), (m, why) => $"<{m.Groups["e"]}> 畫面上有綁定的文字，名稱卻是空的：{why(m.Groups["why"].Value)}"),
        (R($"{E} shows \"(?<t>.*)\" but has no accessible name: (?<why>.+)"), (m, why) => $"<{m.Groups["e"]}> 畫面上有「{m.Groups["t"]}」，名稱卻是空的：{why(m.Groups["why"].Value)}"),
        (R($"{E} shows bound text but has an unreadable accessible name: (?<why>.+)"), (m, why) => $"<{m.Groups["e"]}> 畫面上有綁定的文字，名稱卻念不出意思：{why(m.Groups["why"].Value)}"),
        (R($"{E} shows \"(?<t>.*)\" but has an unreadable accessible name: (?<why>.+)"), (m, why) => $"<{m.Groups["e"]}> 畫面上有「{m.Groups["t"]}」，名稱卻念不出意思：{why(m.Groups["why"].Value)}"),
        (R($"{E} shows \"(?<t>.*)\" but its accessible name is \"(?<n>.*)\", which does not contain it \\(in the (?<l>[^ ]+) \\.resw\\)"), (m, _) => $"<{m.Groups["e"]}> 畫面上是「{m.Groups["t"]}」，名稱是「{m.Groups["n"]}」，沒有包含它（{m.Groups["l"]} 那一份 .resw）"),
        (R($"{E} shows \"(?<t>.*)\" but its accessible name is \"(?<n>.*)\", which does not contain it"), (m, _) => $"<{m.Groups["e"]}> 畫面上是「{m.Groups["t"]}」，名稱是「{m.Groups["n"]}」，沒有包含它"),
        (R($"{E} has no accessible name"), (m, _) => $"<{m.Groups["e"]}> 沒有名稱"),
        // .NET MAUI（MauiNameRule）：只量了 Windows，所以句子帶「在 Windows 上」
        (R($"{E} has no accessible name on Windows"), (m, _) => $"<{m.Groups["e"]}> 在 Windows 上沒有名稱"),
        (R($"{E} has no accessible name on Windows; (?<hint>.+)"), (m, why) => $"<{m.Groups["e"]}> 在 Windows 上沒有名稱；{why(m.Groups["hint"].Value)}"),
        (R($"{E} items are read as their type name \\((?<t>[^()]+)\\) on Windows; set SemanticProperties\\.Description on the root of its ItemTemplate"),
            (m, _) => $"<{m.Groups["e"]}> 的項目在 Windows 上念成型別名（{m.Groups["t"]}）；要在 ItemTemplate 最外層設 SemanticProperties.Description"),
        (R($"{E} cells are read as their type name \\((?<t>[^()]+)\\) on Windows, whatever Text, Detail or Description they set; no property changes that"),
            (m, _) => $"<{m.Groups["e"]}> 的格子在 Windows 上念成型別名（{m.Groups["t"]}），不管寫了 Text、Detail 還是 Description（量過）；沒有屬性改得了"),
        (R($"{E} is read as its type name \\((?<t>[^()]+)\\) on Windows; (?<hint>.+)"),
            (m, why) => $"<{m.Groups["e"]}> 在 Windows 上念成型別名（{m.Groups["t"]}）；{why(m.Groups["hint"].Value)}"),
        (R($"{E} has no accessible name; (?<hint>.+)"), (m, why) => $"<{m.Groups["e"]}> 沒有名稱；{why(m.Groups["hint"].Value)}"),
        (R($"{E} has no accessible name: (?<why>.+)"), (m, why) => $"<{m.Groups["e"]}> 沒有名稱：{why(m.Groups["why"].Value)}"),
        (R($"{E} has an unreadable accessible name: (?<why>.+)"), (m, why) => $"<{m.Groups["e"]}> 的名稱念不出意思：{why(m.Groups["why"].Value)}"),
        (R($"{E} has an unreadable accessible name \\((?<t>.*?)\\): (?<why>.+)"), (m, why) => $"<{m.Groups["e"]}> 的名稱念不出意思（{m.Groups["t"]}）：{why(m.Groups["why"].Value)}"),
        (R($"{E} is named only by the symbol \"(?<t>.*)\""), (m, _) => $"<{m.Groups["e"]}> 的名稱只有符號「{m.Groups["t"]}」"),
        (R("The style (?<s>'.*?'|for .*?) removes FocusVisualStyle and nothing else shows keyboard focus \\(as used by the style (?<u>'.*?'|for .*?)\\): (?<why>.+)"), (m, why) => $"樣式{Style(m.Groups["s"].Value)}拿掉 FocusVisualStyle，又沒有別的東西表示焦點（樣式{Style(m.Groups["u"].Value)}用到它）：{why(m.Groups["why"].Value)}"),
        (R("The style (?<s>'.*?'|for .*?) removes FocusVisualStyle and nothing else shows keyboard focus: (?<why>.+)"), (m, why) => $"樣式{Style(m.Groups["s"].Value)}拿掉 FocusVisualStyle，又沒有別的東西表示焦點：{why(m.Groups["why"].Value)}"),
        (R($"{E} removes FocusVisualStyle and nothing else shows keyboard focus: (?<why>.+)"), (m, why) => $"<{m.Groups["e"]}> 拿掉 FocusVisualStyle，又沒有別的東西表示焦點：{why(m.Groups["why"].Value)}"),
        (R($"{E} has (?<w>UseSystemFocusVisuals=\"False\"|a transparent FocusVisualPrimaryBrush|FocusVisualPrimaryThickness=\"0\"|FocusAdorner=\"\\{{x:Null\\}}\"|a FocusAdorner that draws nothing), so keyboard focus is not visible"), (m, _) => $"<{m.Groups["e"]}> {WinUiFocus(m.Groups["w"].Value)}，看不到鍵盤焦點在哪"),
        (R("The style (?<s>'.*?'|for .*?) sets (?<w>UseSystemFocusVisuals=\"False\"|a transparent FocusVisualPrimaryBrush|FocusVisualPrimaryThickness=\"0\"|FocusAdorner=\"\\{x:Null\\}\"|a FocusAdorner that draws nothing) for <(?<u>[^<>]+)>, so keyboard focus is not visible"), (m, _) => $"樣式{Style(m.Groups["s"].Value)}給 <{m.Groups["u"]}> {WinUiFocus(m.Groups["w"].Value)}，看不到鍵盤焦點在哪"),
        (R($"{E} reacts to (?<g>.+) but the keyboard cannot reach it"), (m, _) => $"<{m.Groups["e"]}> 處理 {Gesture(m.Groups["g"].Value)}，鍵盤到不了"),
        (R($"{E} reacts to (?<g>.+) but the keyboard can only focus it, not activate it"), (m, _) => $"<{m.Groups["e"]}> 處理 {Gesture(m.Groups["g"].Value)}，鍵盤只聚焦得到它，按下去沒有反應"),
        (R($"{E} has (?<p>Focusable|IsTabStop|KeyboardNavigation\\.IsTabStop)=\"False\", so Tab never reaches it"), (m, _) => $"<{m.Groups["e"]}> 設了 {m.Groups["p"]}=\"False\"，Tab 到不了"),
        (R($"{E} has (?<p>Focusable|IsTabStop)=\"False\" \\(from the style at (?<at>.+)\\), so Tab never reaches it"), (m, _) => $"<{m.Groups["e"]}> 設了 {m.Groups["p"]}=\"False\"（樣式在 {m.Groups["at"]}），Tab 到不了"),
        (R($"{E} is (?<n>[0-9.]+) DIP (?<axis>wide|high) and (?<gap>[0-9.]+) DIP away from <(?<o>[^<>]+)>(?<id> '.*')?; targets under 24 need more space around them"),
            (m, _) => $"<{m.Groups["e"]}> {(m.Groups["axis"].Value == "wide" ? "寬" : "高")} {m.Groups["n"]} DIP，離 <{m.Groups["o"]}>{m.Groups["id"]} 只有 {m.Groups["gap"]} DIP；小於 24 的要留更多空間"),
        (R($"{E} has no text, so its name is the item's type name(?: \\((?<t>[^()]*)\\))?; put the text in AutomationProperties\\.Name, or in a single TextBlock"),
            (m, _) => $"<{m.Groups["e"]}> 裡沒有文字，所以名稱念出來是資料物件的型別名{(m.Groups["t"].Success ? $"（{m.Groups["t"]}）" : "")}（量過：不是空的，是 ToString()）；把字寫進 AutomationProperties.Name，或是只放一個 TextBlock"),
        (R($"{E} names every item with its type name(?: \\((?<t>[^()]*)\\))?: no style of (?<c>\\w+) sets AutomationProperties\\.Name, and the class does not override ToString\\(\\)(?<tail>; DisplayMemberPath only changes what is shown|; the ItemTemplate only changes what is shown)?"),
            (m, _) => $"<{m.Groups["e"]}> 的每一項都念成型別名{(m.Groups["t"].Success ? $"（{m.Groups["t"]}）" : "")}：沒有 {m.Groups["c"]} 的樣式設 AutomationProperties.Name，類別也沒覆寫 ToString(){(m.Groups["tail"].Value.Contains("Display", StringComparison.Ordinal) ? "；DisplayMemberPath 只管畫面" : m.Groups["tail"].Success ? "；ItemTemplate 只管畫面" : "")}"),
        (R($"{E} takes a Tab stop but is not in the UI Automation tree(?: \\(it derives from (?<b>\\w+) and has no AutomationPeer\\))?, so a screen reader says nothing there(?<n>; its AutomationProperties\\.Name is not used)?"),
            (m, _) => $"<{m.Groups["e"]}> Tab 停得到，但不在 UI Automation 的樹上{(m.Groups["b"].Success ? $"（它繼承 {m.Groups["b"]}，沒有 AutomationPeer）" : "")}，螢幕閱讀器停在這裡沒聲音{(m.Groups["n"].Success ? "；它的 AutomationProperties.Name 沒有作用" : "")}"),
        (R($"{E} takes a Tab stop but is not a control element in Avalonia's automation tree(?: \\(it derives from (?<b>\\w+)\\))?, so a screen reader says nothing there(?<n>; its AutomationProperties\\.Name does not change that)?"),
            (m, _) => $"<{m.Groups["e"]}> Tab 停得到，但在 Avalonia 的自動化樹上不是控制項元素{(m.Groups["b"].Success ? $"（它繼承 {m.Groups["b"]}）" : "")}，螢幕閱讀器停在這裡沒聲音{(m.Groups["n"].Success ? "；寫了 AutomationProperties.Name 也一樣" : "")}"),
        (R($"(?<n>[0-9]+) {E} here may sound alike: the accessible name \"(?<t>.*)\" at lines (?<l>[0-9, …]+), and they do different things"), (m, _) => $"這裡 {m.Groups["n"]} 個 <{m.Groups["e"]}> 念起來可能一樣：名稱都是「{m.Groups["t"]}」（第 {m.Groups["l"]} 行），做的事卻不同"),
    ];

    private static string Style(string s) => s.StartsWith("for ", StringComparison.Ordinal) ? $"（{s[4..]} 的）" : $"「{s.Trim((char)39)}」";

    private static string Gesture(string g) => MouseBindingRegex().Match(g) is { Success: true } m ? $"{m.Groups["g"].Value} 的 MouseBinding{m.Groups["rest"].Value}" : g;

    [GeneratedRegex(@"^a (?<g>\S+) MouseBinding(?<rest>.*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex MouseBindingRegex();

    private static readonly (Regex, string)[] Tails =
    [
        (R("(?<head>.+); a warning because it cannot take focus"), "不能聚焦，所以只算警告"),
        (R("(?<head>.+); a warning because it is disabled"), "停用的，所以只算警告"),
        (R("(?<head>.+); a warning because it is hidden"), "藏起來的，所以只算警告"),
        (R("(?<head>.+); only an info because it cannot take focus"), "不能聚焦，所以只算 info"),
        (R("(?<head>.+); only an info because it is disabled"), "停用的，所以只算 info"),
        (R("(?<head>.+); only an info because it is hidden"), "藏起來的，所以只算 info"),
        (R("(?<head>.+); its name becomes the type name"), "名稱會變成型別名"),
        (R("(?<head>.+); its ToolTip is the help text, not the name"), "ToolTip 是說明文字，不是名稱"),
        (R("(?<head>.+); its (?<p>\\w+) property belongs to the class and is not the name"), "${p} 是它自己的屬性，不是名稱"),
    ];

    /// <summary>沒作用的 ignore（「檔:行: 為什麼」）。</summary>
    public static string Ignore(string s) => s
        .Replace("xamla11y-ignore has a commented-out element or text after it, so it does nothing (put it right before the element it is for)", "xamla11y-ignore 後面是被註解掉的元素或文字，沒有作用（要放在它管的元素正前面）", StringComparison.Ordinal)
        .Replace("xamla11y-ignore has no reason, so it does nothing (write xamla11y-ignore: why)", "xamla11y-ignore 沒寫理由，沒有作用（寫成 xamla11y-ignore: 為什麼）", StringComparison.Ordinal)
        .Replace("xamla11y-ignore has no element after it, so it does nothing (put it right before the element it is for)", "xamla11y-ignore 後面沒有元素，沒有作用（要放在它管的元素正前面）", StringComparison.Ordinal);

    private static readonly Dictionary<string, string> Plain = new(StringComparer.Ordinal)
    {
        // 名稱
        ["its ToolTip is the help text, not the name"] = "ToolTip 是說明文字，不是名稱",
        ["a warning because it cannot take focus"] = "不能聚焦，所以只算警告",
        ["a warning because it is disabled"] = "停用的，所以只算警告",
        ["a warning because it is hidden"] = "藏起來的，所以只算警告",
        ["only an info because it cannot take focus"] = "不能聚焦，所以只算 info",
        ["only an info because it is disabled"] = "停用的，所以只算 info",
        ["only an info because it is hidden"] = "藏起來的，所以只算 info",
        ["only an info because one menu or tool bar in a window needs no name"] = "一個視窗一個選單或工具列，不用名稱也分得出來，所以只算 info",
        ["it has no AutomationProperties.Name and nothing labels it"] = "沒有 AutomationProperties.Name，也沒有東西標示它",
        ["its content is an empty string"] = "內容是空字串",
        ["its content is only white space"] = "內容只有空白",
        ["its content is null"] = "內容是 null",
        ["its content is bound"] = "內容是綁定的",
        ["its content is an empty TextBlock"] = "內容是空的 TextBlock",
        ["its content is an empty TextBox"] = "內容是空的 TextBox",
        ["its content is a TextBox with bound text"] = "內容是文字綁定的 TextBox",
        ["its content is a TextBox, whose text becomes the name"] = "內容是 TextBox，它的文字會變成名稱",
        ["its content is a Geometry, so its name is the path data"] = "內容是 Geometry，名稱是路徑資料",
        ["its name is only white space"] = "名稱只有空白",
        ["its name is an icon-font character from the private use area"] = "名稱是圖示字型的私用區字元",
        ["its name is only symbols"] = "名稱只有符號",
        ["its text is empty"] = "文字是空的",
        ["its text is bound"] = "文字是綁定的",
        ["its text is set with an object"] = "文字用物件設定",
        ["a trigger sets its text"] = "觸發器設它的文字",
        ["it has no text"] = "沒有文字",
        ["it only contains an element, and WPF turns that into a single space"] = "裡面只有元素，WPF 把它變成一個空白",
        ["the labelling chain is too deep"] = "LabeledBy 繞太多層",
        ["its content is too complex to follow"] = "內容太複雜，跟不下去",
        ["its content is nested too deeply"] = "內容包太多層",
        ["its content is nested or aliased too deeply"] = "內容包太多層，或資源繞太多次",
        ["its content is a resource this tool cannot read"] = "內容是這支讀不懂的資源",
        ["the code-behind sets its accessible name"] = "code-behind 設了它的名稱",
        ["the code-behind sets its text"] = "code-behind 設了它的文字",
        ["its class sets its text in code"] = "它的類別在程式碼裡設文字",
        ["a trigger sets its accessible name"] = "觸發器設它的名稱",
        ["its Text is set by a style this tool cannot read"] = "Text 由這支讀不懂的樣式設",
        ["a style may set the text of its Run"] = "樣式可能設了 Run 的文字",
        ["LabeledBy is set to an element this tool does not know"] = "LabeledBy 設成這支不認得的元素",
        ["LabeledBy is set to something this tool cannot follow"] = "LabeledBy 設成這支跟不到的東西",
        ["its Command is a resource this tool cannot read, which may be a RoutedUICommand"] = "Command 是這支讀不懂的資源，可能是 RoutedUICommand",
        ["its Command may be a RoutedUICommand, whose text would be the name"] = "Command 可能是 RoutedUICommand，它的文字會是名稱",
        ["the name comes from data at run time"] = "名稱來自執行時的資料",
        // .NET MAUI 的名稱規則（MauiNameRule，prototype/MauiOracle 在 Windows 上量的）
        ["a control from another namespace that shares a .NET MAUI control's name; not measured"] = "跟 .NET MAUI 控制項同名、但住在別的命名空間的控制項；沒量過",
        ["a part of a control template or a style; not measured on .NET MAUI"] = "控制項範本或樣式裡的零件；.NET MAUI 上沒量過",
        // .NET MAUI 的其餘七組（MauiOracle 的 Measure.xaml，facts/maui-measure.txt）
        ["a style in this project may set its size"] = "專案裡的樣式可能設了它的大小",
        ["it sets its own ControlTemplate, which may draw it at another size"] = "它自己設了 ControlTemplate，畫出來的大小可能不一樣",
        ["this kind has not been measured on .NET MAUI"] = "這一種還沒在 .NET MAUI 上量過",
        ["IsTabStop and TabIndex were not measured: .NET MAUI 10, which was measured, no longer has them"] = "IsTabStop、TabIndex 沒量過：量的那一版 .NET MAUI 10 已經沒有這兩個屬性",
        ["a .NET MAUI control no oracle probe has measured yet"] = "還沒有探針量過的 .NET MAUI 控制項",
        ["a .NET MAUI MenuItem outside a cell's ContextActions or a Shell's flyout has not been measured"] = "格子 ContextActions 與 Shell 側邊選單以外的 .NET MAUI MenuItem 還沒量過",
        ["its Shell.MenuItemTemplate is a binding, a resource or a selector this tool does not follow"] = "它的 Shell.MenuItemTemplate 是這支工具不跟的綁定、資源或選擇器",
        ["the root of its Shell.MenuItemTemplate is a kind whose item names have not been measured"] = "它的 Shell.MenuItemTemplate 最外層是一種還沒量過項目名稱的元素",
        ["the text comes from a binding or a resource this tool does not resolve"] = "那段字來自綁定或資源，這支不解析",
        ["the value is set per platform or in an element this tool does not read"] = "那個值照平台分開設、或寫成這支不讀的元素",
        ["a style in this project may set its text, content, template or SemanticProperties.Description"] = "這個專案的樣式可能設了它的字、內容、範本或 SemanticProperties.Description",
        ["its style is not in the scanned files"] = "它的樣式不在掃描的檔案裡",
        ["it sets its own ControlTemplate, which may draw different text"] = "它自己設了 ControlTemplate，畫出來的字可能不一樣",
        ["its content is an element other than a Label or a layout, which has not been measured"] = "它的內容是 Label 或版面以外的元素，沒量過",
        ["whether it is in the accessibility tree is decided at run time"] = "它在不在無障礙樹上，執行時才知道",
        ["the items are read from the data itself (ToString) at run time, which the XAML cannot tell"] = "項目念的是資料自己（ToString），執行時才知道，XAML 看不出來",
        ["its ItemTemplate is a resource or a selector this tool does not follow"] = "它的 ItemTemplate 是這支不跟的資源或選擇器",
        ["the root of its ItemTemplate is a kind whose item names have not been measured"] = "它的 ItemTemplate 最外層是沒量過項目名稱的那一種",
        ["AutomationProperties.Name and LabeledBy do nothing in .NET MAUI on Windows; use SemanticProperties.Description"] = "AutomationProperties.Name 與 LabeledBy 在 Windows 上的 .NET MAUI 沒有作用（量過）；要用 SemanticProperties.Description",
        ["ToolTipProperties.Text does not become the name in .NET MAUI on Windows"] = "ToolTipProperties.Text 在 Windows 上的 .NET MAUI 不會變成名稱（量過）",
        ["SemanticProperties.Hint is read as help text, not as the name; use SemanticProperties.Description"] = "SemanticProperties.Hint 是說明文字，不是名稱（量過）；要用 SemanticProperties.Description",
        ["this kind has no text of its own in .NET MAUI, so set SemanticProperties.Description"] = "這一種在 .NET MAUI 沒有自己的字（量過），要設 SemanticProperties.Description",
        ["an image is not a name; set Text or SemanticProperties.Description"] = "圖片不是名稱（量過）；要設 Text 或 SemanticProperties.Description",
        ["only a string or a single Label as Content becomes a RadioButton's name in .NET MAUI"] = ".NET MAUI 的 RadioButton 只有字串、或單一個 Label 當 Content 會變成名稱（量過）",
        ["its two buttons are read as \"-\" and \"+\"; set SemanticProperties.Description"] = "它的兩顆鈕念成「-」與「+」（量過）；要設 SemanticProperties.Description",
        ["the typed Text is not its name; set Placeholder or SemanticProperties.Description"] = "輸入的 Text 不是名稱（量過）；要設 Placeholder 或 SemanticProperties.Description",
        ["the selected item is not its name; set Title or SemanticProperties.Description"] = "選到的那一項不是名稱（量過）；要設 Title 或 SemanticProperties.Description",
        ["a .NET MAUI control the oracle probed but could not get onto the UIA tree on Windows"] = "量過的 .NET MAUI 控制項，但在 Windows 上量不到它在 UIA 樹上",
        ["a cell outside a TableView has not been measured on .NET MAUI"] = "TableView 以外的格子，.NET MAUI 上沒量過",
        ["SemanticProperties.Description on an EntryCell has not been measured"] = "EntryCell 上的 SemanticProperties.Description 沒量過",
        ["its cells are not written in the XAML"] = "它的格子不在 XAML 裡",
        ["the root of its ItemTemplate is a control of its own, which may set SemanticProperties.Description on itself"] = "它的 ItemTemplate 最外層是專案自己的控制項，那個類別可能自己設了 SemanticProperties.Description",
        ["only Text names it in .NET MAUI on Windows; SemanticProperties.Description, AutomationProperties.Name and ToolTipProperties.Text do nothing on it"] = "在 Windows 上的 .NET MAUI，它只認 Text（量過）；SemanticProperties.Description、AutomationProperties.Name 與 ToolTipProperties.Text 在它身上都沒有作用",
        ["an icon is not a name; set Text"] = "圖示不是名稱（量過）；要設 Text",
        ["only Text names a Shell flyout item in .NET MAUI on Windows; set Text"] = "在 Windows 上的 .NET MAUI，Shell 側邊選單的項目只認 Text（量過）；要設 Text",
        ["set SemanticProperties.Description on the root of Shell.MenuItemTemplate"] = "要在 Shell.MenuItemTemplate 的最外層設 SemanticProperties.Description",
        ["set SemanticProperties.Description"] = "要設 SemanticProperties.Description",
        ["its Label and Placeholder are not the name"] = "它的 Label 與 Placeholder 都不是名稱（量過）",

        // Avalonia 的名稱規則（AvaloniaNameRule，prototype/AvaloniaOracle 量的）
        ["a control from another namespace that shares an Avalonia control's name; not measured"] = "跟 Avalonia 控制項同名、但住在別的命名空間的控制項；沒量過",
        ["a part of a control template or a style; not measured on Avalonia"] = "控制項範本或樣式裡的零件；Avalonia 上沒量過",
        ["AutomationProperties.AccessibilityView is set, which has not been measured on Avalonia"] = "設了 AutomationProperties.AccessibilityView，這在 Avalonia 上沒量過",
        ["an Avalonia control no oracle probe has measured yet"] = "還沒有探針量過的 Avalonia 控制項",
        ["the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the names were measured with those five"] = "上層的 App.axaml 套的不是 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme，而名稱是在這五套底下量的",
        ["the App.axaml above it includes styles from outside the scanned files"] = "上層的 App.axaml 引用了掃描範圍以外的樣式",
        ["no App.axaml above it says which theme applies, and the names were measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme"] = "往上找不到 App.axaml 說套哪個主題，而名稱是在 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 與 SukiTheme 底下量的",
        // Avalonia 的 target-size（SizeRule 的 Avalonia 那條路，prototype/AvaloniaOracle 第三輪量的）
        ["the App.axaml above it sets FluentTheme's DensityStyle, and sizes were measured with the default density"] = "上層的 App.axaml 設了 FluentTheme 的 DensityStyle，而尺寸是用預設密度量的",
        ["a part of a control template or a style; sizes were not measured there on Avalonia"] = "控制項範本或樣式裡的零件；Avalonia 上那裡的尺寸沒量過",
        ["it sets its own Theme or Template, which may change its minimum size"] = "它自己設了 Theme 或 Template，最小尺寸可能不一樣",
        ["a ControlTheme in this project replaces the look the theme gives this control, including its minimum size"] = "這個專案裡有 ControlTheme 取代了主題給這種控制項的外觀，最小尺寸也一起換掉",
        ["a style or control theme in this project may set it"] = "這個專案裡有樣式或 ControlTheme 可能設了它",
        ["an Avalonia control whose minimum size under the theme no oracle probe has measured yet"] = "還沒有探針量過它在這套主題底下最小尺寸的 Avalonia 控制項",
        ["the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the sizes were measured with those five"] = "上層的 App.axaml 套的不是 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme，而尺寸是在這五套底下量的",
        ["no App.axaml above it says which theme applies, and the sizes were measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme"] = "往上找不到 App.axaml 說套哪個主題，而尺寸是在 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 與 SukiTheme 底下量的",
        ["it sets its own Theme or Template, which may draw different text"] = "它自己設了 Theme 或 Template，畫出來的字可能不一樣",
        ["UrsaSemiTheme restyles this kind inside its ToolBar or ButtonGroup, and that look was not measured"] = "UrsaSemiTheme 會改它在 ToolBar 或 ButtonGroup 裡的樣子，那個樣子沒量過",
        ["the list around it sets its Theme or ItemContainerTheme, which can give its items a look that was not measured"] = "外面那個清單設了 Theme 或 ItemContainerTheme，項目可能拿到沒量過的外觀",
        ["a style or control theme in this project may change its content, template or name"] = "這個專案裡有樣式或 ControlTheme 可能改掉它的內容、範本或名稱",
        ["AutomationProperties.LabeledBy points at an element this tool cannot find"] = "AutomationProperties.LabeledBy 指到一個這支找不到的元素",
        ["AutomationProperties.LabeledBy points at an element whose text has not been measured"] = "AutomationProperties.LabeledBy 指到的元素，它的字怎麼讀沒量過",
        ["its content template is a resource this tool does not follow"] = "它的內容範本是這支不去追的資源",
        ["its content holds an element whose text has not been measured on Avalonia"] = "它的內容裡有一個 Avalonia 上沒量過怎麼讀字的元素",
        ["its Header is an element other than TextBlock or Label, which has not been measured"] = "它的 Header 是 TextBlock、Label 以外的元素，沒量過",
        ["it has no Header and its content is an element, which has not been measured"] = "它沒有 Header，內容又是元素，沒量過",
        ["its Header is an element other than text or a panel, which has not been measured"] = "它的 Header 是文字、面板以外的元素，沒量過",
        ["the name is on the Expander, but keyboard focus stops on its header button, which stays unnamed; NVDA and Narrator speak the Expander's name when focus moves into it, but the button itself has no name"] = "名稱寫在 Expander 上，但鍵盤焦點停在它的標題按鈕上，而那顆按鈕沒有名稱（量過）；NVDA 與 Narrator 在焦點移進來時會念 Expander 的名稱，但那顆按鈕自己還是沒有名稱",
        ["its ToolTip.Tip does not become the name in Avalonia"] = "它的 ToolTip.Tip 在 Avalonia 不會變成名稱（量過）",
        ["PlaceholderText and Watermark do not become the name in Avalonia"] = "PlaceholderText 與 Watermark 在 Avalonia 不會變成名稱（量過）",
        ["a Label's Target does not name it in Avalonia; use AutomationProperties.LabeledBy"] = "Label 的 Target 在 Avalonia 不會給它名稱（量過）；要用 AutomationProperties.LabeledBy",
        ["in Avalonia a TreeViewItem's Header does not become its name; set AutomationProperties.Name"] = "Avalonia 的 TreeViewItem 的 Header 不會變成名稱（量過）；要明寫 AutomationProperties.Name",
        ["keyboard focus stops on its header button, which reads the Header's text; give the Header text"] = "鍵盤焦點停在它的標題按鈕上，那顆按鈕念的是 Header 的字（量過）；Header 要有字",
        ["OnContent and OffContent do not become the name in Avalonia; set Content or AutomationProperties.Name"] = "OnContent 與 OffContent 在 Avalonia 不會變成名稱（量過）；要設 Content 或 AutomationProperties.Name",
        ["only a text Header becomes a MenuItem's name in Avalonia"] = "Avalonia 的 MenuItem 只有文字的 Header 會變成名稱（量過）",
        ["under SemiTheme and SukiTheme a TabItem's Header does not become its name (measured); its text Content does, with or without a Header"] = "在 SemiTheme 與 SukiTheme 底下，TabItem 的 Header 不會變成名稱（量過）；文字的 Content 才會，有沒有寫 Header 都一樣",
        ["under SemiTheme and SukiTheme a TabItem's name comes from its Content, and an element as Content has not been measured"] = "在 SemiTheme 與 SukiTheme 底下，TabItem 的名稱來自 Content，而 Content 是元素的沒量過",
        ["under SemiTheme keyboard focus stops on the SplitButton's inner button, which takes its name from the content; whether a name written on the SplitButton reaches it has not been measured"] = "在 SemiTheme 底下，鍵盤焦點停在 SplitButton 裡面那顆鈕上，那顆鈕的名稱來自內容；寫在 SplitButton 上的名稱到不到得了它沒量過",
        ["under SemiTheme a SplitButton never takes keyboard focus itself (measured); focus stops on its inner buttons"] = "在 SemiTheme 底下，SplitButton 自己拿不到鍵盤焦點（量過），焦點停在裡面那兩顆鈕上",
        ["only a text, TextBlock or Label Header becomes a TabItem's name in Avalonia"] = "Avalonia 的 TabItem 只有文字、TextBlock 或 Label 的 Header 會變成名稱（量過）",
        // WinUI 的名稱規則（WinUiNameRule）
        ["it has a ToolTip, which in WinUI becomes neither the name nor the help text"] = "它有 ToolTip，而 WinUI 的 ToolTip 不會變成名稱，連 HelpText 都不會（量過）",
        ["this kind has no plain-text step, so set AutomationProperties.Name"] = "這一種沒有純文字那一步，要明寫 AutomationProperties.Name",
        ["x:Uid brings the name in from a .resw this tool cannot read"] = "x:Uid 從這支讀不到的 .resw 帶名稱進來",
        ["x:Uid brings the name in from a .resw, and no project file above it says which one"] = "x:Uid 從 .resw 帶名稱進來，但往上找不到專案檔，不知道是哪一份",
        ["x:Uid names a .resw file that is not in this project"] = "x:Uid 指名的 .resw 不在這個專案裡",
        ["its x:Uid key is only in another project's .resw"] = "它的 x:Uid 鍵只在別的專案的 .resw 裡",
        ["an x:Uid this tool cannot read"] = "這支讀不懂的 x:Uid",
        ["its On or Off content is an element, and only text there has been measured"] = "它的 OnContent／OffContent 是元素，只有純文字量過",
        ["its name is the On or Off text, and only one of them is set; which shows depends on IsOn at run time"] = "它的名稱是開或關那段字，只寫了其中一段；顯示哪一段要看執行時的 IsOn",
        ["the .resw languages disagree on whether x:Uid gives it a name"] = "各語言的 .resw 對 x:Uid 有沒有給它名稱說法不一",
        ["the text inside comes from a .resw through x:Uid, and that .resw cannot be read"] = "裡面那段字經由 x:Uid 從 .resw 來，而那份 .resw 讀不到",
        ["AutomationProperties.LabeledBy names it; this tool does not resolve the target's text yet"] = "由 AutomationProperties.LabeledBy 命名，而這支還沒去解析被指元素的字",
        // ⚠ 這一句是 WinUiNameRule 那個 switch 的 default 分支吐的，**跟下面那句不一樣**。
        // 第六輪把這份清單改成從原始碼抽，立刻就抓到它一直沒有中文（跟 PR #59 同一種漏）。
        // 現在每一種 Measured 的型別都有來源，所以還沒有任何東西證明它走得到 —— 走不到也要有翻譯，
        // 不然哪天走到了就是中文報告印英文。
        ["a WinUI control this tool has not measured yet"] = "這支還沒量過的 WinUI 控制項",
        ["its name is the data item's ToString(), and what that reads as is not visible here"] = "名稱是資料物件的 ToString()（量過：TreeViewItem 沒有文字時念的就是這個，不是空的），而它念出來是什麼這裡看不到",
        ["a WinUI control no oracle probe has measured yet"] = "還沒有探針量過的 WinUI 控制項",
        // ⚠ 跟上面那句**不是同一件事**：上面是「我還沒去量」，這句是「量了，而量到的是量不到」
        ["a WinUI control the oracle probed but could not get onto the UIA tree"] = "探針量過、但元素根本不在 UIA 樹上的 WinUI 控制項",
        ["a template part: its name comes from the templated parent (not measured)"] = "範本零件：名稱從套用範本的元素來（沒量過）",
        ["a class that sets its own accessible name in code"] = "類別在程式碼裡設自己的名稱",
        ["a control this tool does not know (declare it in treatAs)"] = "這支不認得的控制項（用 treatAs 宣告）",
        ["a control that was not measured"] = "沒量過的控制項",
        ["a template part that cannot take focus"] = "不能聚焦的範本零件",
        ["a template part that its control names in code"] = "由控制項的程式碼給名稱的範本零件",
        // 第六輪量到的兩句。⚠ 跟上面那句**不是同一件事**：上面是專案自己的控制項，
        // 這句是框架的控制項（程式碼在 WinUI 裡，這支永遠看不到）。
        ["a part of a framework control's own template; that control names its parts in code, outside this project"] = "框架控制項自己範本裡的零件；那支控制項會在程式碼裡替零件命名，而那段程式碼不在這個專案裡（量過）",
        ["its content comes from the templated parent through a TemplateBinding"] = "它的內容透過 TemplateBinding 從套用範本的元素進來（量過：這樣才拿得到名稱）",
        ["a template part that its control fills in code"] = "由控制項的程式碼填內容的範本零件",
        ["a collapsed item (its header is never shown)"] = "收合的項目（標題不會出現）",
        // 焦點
        ["FocusVisualStyle is set to a style this tool cannot read"] = "FocusVisualStyle 設成這支讀不懂的樣式",
        ["a style that nothing uses"] = "沒有人用的樣式",
        ["not a control the keyboard goes to"] = "鍵盤不會到的元素",
        ["the element sets its own FocusVisualStyle"] = "元素自己設了 FocusVisualStyle",
        ["a template part (the whole control may show focus)"] = "範本零件（焦點可能由整個控制項表示）",
        ["it cannot take keyboard focus"] = "不能拿鍵盤焦點",
        ["a style for template parts"] = "給範本零件用的樣式",
        ["a style without a target type that nothing uses"] = "沒寫目標型別、也沒有人用的樣式",
        ["a list item or tab (the selection shows where focus is)"] = "清單項目或頁籤（選取就看得出焦點）",
        ["a trigger changes whether it can take focus"] = "觸發器會改它能不能聚焦",
        ["a focus trigger also depends on another condition"] = "焦點觸發器還要看別的條件",
        ["another property sets the focus visual"] = "別的屬性設了焦點外觀",
        ["its template contains controls this tool does not know, or a focus trigger with another condition"] = "範本裡有這支不認得的控制項，或焦點觸發器還要看別的條件",
        ["its template has no focus trigger and no Focused state"] = "範本沒有焦點觸發器，也沒有 Focused 狀態",
        ["a ToolBar gives it a style of its own"] = "ToolBar 會換上自己的樣式",
        ["several themes apply and they differ"] = "套到好幾個佈景，而且不一樣",
        ["the Template is not a ControlTemplate this tool can read"] = "Template 不是這支讀得懂的 ControlTemplate",
        ["a resource key this tool cannot read"] = "這支讀不懂的資源鍵",
        ["a resource with a type key"] = "用型別當鍵的資源",
        ["the ItemContainerStyle of its list is something this tool cannot read"] = "清單的 ItemContainerStyle 是這支讀不懂的東西",
        ["the BasedOn chain is too deep"] = "BasedOn 疊太多層",
        ["a style in the chain has a BasedOn this tool cannot read"] = "疊下來的樣式裡有這支讀不懂的 BasedOn",
        ["a Setter without a Value"] = "沒有 Value 的 Setter",
        ["its container style may name the items"] = "容器樣式可能給了名稱",
        ["what its items are is not visible"] = "項目是什麼看不出來",
        ["the code sets whether it can take focus"] = "程式碼設它能不能聚焦",
        ["a focus handler may pass the focus on"] = "拿到焦點的處理器可能把焦點轉出去",
        ["inside a container that limits Tab"] = "在限制 Tab 的容器裡",
        ["a style of its class keeps it out of the tab order"] = "這個類別的樣式不讓 Tab 進來",
        ["the same class, reported once"] = "同一個類別，只報一次",
        ["the same style, reported once"] = "同一份樣式，只報一次",
        // 滑鼠
        ["a handler on the root element"] = "處理器在根元素上",
        ["a handler that moves the window (the system menu does it from the keyboard)"] = "用來移動視窗的處理器（鍵盤有系統選單）",
        ["looks like a drag gesture (it also handles mouse movement)"] = "看起來是拖曳（也處理滑鼠移動）",
        ["a container around real controls"] = "包著真正控制項的容器",
        ["inside a control that the keyboard reaches (whether both do the same is not visible)"] = "在鍵盤到得了的控制項裡（做的是不是同一件事看不出來）",
        ["has its own keyboard handler (which keys it handles is not visible)"] = "自己有鍵盤處理器（處理哪些鍵看不出來）",
        ["window chrome"] = "視窗外框",
        ["a part of a control template (the control may handle the keyboard itself)"] = "控制項範本的一部分（控制項可能自己處理鍵盤）",
        ["inside a list item template (the list may handle Enter or Space)"] = "在清單項目的範本裡（清單可能處理 Enter 或空白鍵）",
        ["only a Preview (tunnelling) handler"] = "只有 Preview 處理器",
        ["a control in the same file that the keyboard reaches has the same action"] = "同一個檔案裡有鍵盤到得了的控制項做同一件事",
        ["the code-behind handles keys for it"] = "code-behind 替它處理按鍵",
        // Tab 與大小
        ["its style is outside the project"] = "樣式在專案外",
        ["Focusable or IsTabStop is set to something this tool cannot read"] = "Focusable 或 IsTabStop 設成這支讀不懂的值",
        ["Focusable or IsTabStop is bound"] = "Focusable 或 IsTabStop 是綁定的",
        ["a template part"] = "範本零件",
        // WinUI 的鍵盤三組（第九輪；PR #74 漏了這幾句）與焦點（第十輪）
        ["this kind has not been measured on WinUI"] = "這一種還沒在 WinUI 上量過",
        ["AutomationProperties.Name puts it in the UI Automation tree"] = "AutomationProperties.Name 讓它進 UI Automation 樹",
        ["another control in the same file has the same action"] = "同一個檔案裡有別的控制項做同一件事",
        ["it has a keyboard accelerator"] = "它有快速鍵",
        ["it has an access key"] = "它有存取鍵",
        ["it shows focus by itself"] = "它自己就看得出焦點",
        ["it never shows a focus visual by itself, so turning it off changes nothing"] = "它本來就不畫焦點框，關掉也沒有差別",
        ["the focus visual is set to something this tool cannot read"] = "焦點框設成這支讀不懂的值",
        ["its template has a Focused visual state (whether the control goes to it is not visible)"] = "範本裡有 Focused 狀態（控制項會不會切過去看不出來）",
        ["a focus handler may draw focus"] = "焦點處理器可能自己畫焦點",
        // Avalonia 的鍵盤三組（AvaloniaOracle 第五輪）
        ["this kind has not been measured on Avalonia"] = "這一種還沒在 Avalonia 上量過",
        ["under SimpleTheme this kind barely shows focus even when nothing turns it off (measured), so turning it off is not what hides it"] = "在 SimpleTheme 底下，這種控制項就算沒人關，焦點框也幾乎看不見（量過），所以看不見不是關掉的那一行造成的",
        ["under SukiTheme this kind barely shows focus even when nothing turns it off (measured), so turning it off is not what hides it"] = "在 SukiTheme 底下，這種控制項就算沒人關，焦點框也幾乎看不見（量過），所以看不見不是關掉的那一行造成的",
        ["the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the focus visual was measured with those five"] = "上層的 App.axaml 套的不是 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme，而焦點框是在這五套底下量的",
        ["no App.axaml above it says which theme applies, and the focus visual was measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme"] = "上層沒有 App.axaml 說套哪個主題，而焦點框是在 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 與 SukiTheme 底下量的",
        ["a style or control theme in this project may turn off its focus adorner (whether it applies here is not read)"] = "專案裡的樣式或 ControlTheme 可能關掉它的焦點框（套不套得到這裡沒有讀）",
        ["a :focus style in this project may draw focus"] = "專案裡有 :focus 樣式，可能自己畫焦點",
        ["a style or control theme in this project may change whether it can take focus"] = "專案裡的樣式或 ControlTheme 可能改它能不能拿到焦點",
        ["the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the keyboard was measured with those five"] = "上層的 App.axaml 套的不是 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme，而鍵盤是在這五套底下量的",
        ["no App.axaml above it says which theme applies, and the keyboard was measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme"] = "上層沒有 App.axaml 說套哪個主題，而鍵盤是在 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 與 SukiTheme 底下量的",
        ["IsDefault or IsCancel may press it (not measured on Avalonia)"] = "IsDefault 或 IsCancel 可能按得到它（Avalonia 上沒量過）",
        ["it has a HotKey, which has not been measured on this kind"] = "它有 HotKey，這一種上還沒量過",
        ["a key binding or another control in the same file runs the same command"] = "同一個檔案裡有快速鍵或別的控制項跑同一個命令",
        ["it has a keyboard shortcut (HotKey)"] = "它有快速鍵（HotKey）",
        ["AutomationProperties.AccessibilityView=\"Control\" puts it in the automation tree"] = "AutomationProperties.AccessibilityView=\"Control\" 讓它進自動化樹",
        ["AutomationProperties.AccessibilityView is set to a value whose effect on a Tab stop has not been measured"] = "AutomationProperties.AccessibilityView 設成的值對 Tab 停留點有什麼影響沒量過",
        ["the code-behind changes how it looks"] = "code-behind 會改它的樣子",
        ["read-only text"] = "唯讀文字",
        ["a window caption button (the system menu does the same)"] = "視窗標題列按鈕（系統選單做得到）",
        ["inside a list item template (the list may handle the keys)"] = "在清單項目的範本裡（清單可能處理按鍵）",
        ["only part of its size is set in the XAML"] = "XAML 只設了一部分的大小",
        ["it is inside a Viewbox or has a transform"] = "在 Viewbox 裡，或有變形",
        ["its neighbours' positions are not known (WCAG 2.5.8 allows small targets with enough space around them)"] = "隔壁的位置不知道（WCAG 2.5.8 允許旁邊夠空的小目標）",
    };

    private static readonly (Regex, string)[] Patterns =
    [
        (R("it has no (?<p>\\w+) and no AutomationProperties\\.Name"), "沒有 ${p}，也沒有 AutomationProperties.Name"),
        (R("it has no (?<p>\\w+) until a trigger sets one"), "觸發器成立之前沒有 ${p}"),
        (R("it has no (?<p>\\w+), so its name is the type name"), "沒有 ${p}，名稱是型別名"),
        (R("it is an item of an ItemsControl, so its name is the type name"), "直接放在 ItemsControl 裡，名稱是型別名"),
        (R("its content is only <(?<t>[^<>]+)>, which looks like an icon"), "內容只有 <${t}>，看起來是圖示"),
        (R("its content is <(?<t>[^<>]+)>, which gives no text"), "內容是 <${t}>，給不出文字"),
        (R("<(?<t>[^<>]+)> gives no text"), "<${t}> 給不出文字"),
        (R("the text is inside <(?<t>[^<>]+)>; WPF only takes the name from a string, a TextBlock or a ContentControl"), "字在 <${t}> 裡面，WPF 只從字串、TextBlock、ContentControl 拿名稱"),
        (R("its content is an icon \\((?<t>.+)\\)"), "內容是圖示（${t}）"),
        (R("its content is a (?<t>\\w+), so its name is the type name, a color code or a file path"), "內容是 ${t}，名稱是型別名、色碼或檔案路徑"),
        (R("its content is a (?<t>\\w+), whose text becomes the name"), "內容是 ${t}，它的文字會變成名稱"),
        (R("its content is bound \\((?<t>.+)\\)"), "內容是綁定的（${t}）"),
        (R("its content is (?<t>.+), which looks like an icon"), "內容是 ${t}，看起來是圖示"),
        (R("its content is (?<t>.+), which this tool cannot resolve"), "內容是 ${t}，這支解不出來"),
        (R("its content is <(?<t>[^<>]+)>, and this tool does not know what text that gives"), "內容是 <${t}>，這支不知道它給什麼文字"),
        (R("its content comes from the markup extension (?<t>.+)"), "內容來自標記延伸 ${t}"),
        (R("its text is drawn as an icon by the font '(?<t>.+)'; a screen reader reads the raw characters"), "文字用字型「${t}」畫成圖示，螢幕閱讀器念的是原本的字元"),
        (R("<Label Target> at line (?<n>\\d+) does not give it one \\(use AutomationProperties\\.LabeledBy\\)"), "第 ${n} 行的 <Label Target> 不會給它名稱（改用 AutomationProperties.LabeledBy）"),
        (R("the GroupBox header \"(?<t>.*)\" around it does not give it one"), "外面 GroupBox 的標題「${t}」不會給它名稱"),
        (R("if the (?<e>TextBlock|Label) \"(?<t>.*)\" at line (?<n>[0-9]+) is its label, use AutomationProperties\\.LabeledBy"), "第 ${n} 行的 ${e}「${t}」如果是它的標籤，用 AutomationProperties.LabeledBy 接起來"),
        (R("if the (?<e>TextBlock|Label) at line (?<n>[0-9]+) is its label, use AutomationProperties\\.LabeledBy"), "第 ${n} 行的 ${e} 如果是它的標籤，用 AutomationProperties.LabeledBy 接起來"),
        (R("<(?<t>[^<>]+)> has a Style this tool cannot read"), "<${t}> 的 Style 這支讀不懂"),
        (R("style '(?<k>.*)' is not defined in the project"), "樣式「${k}」不在專案裡"),
        (R("based on '(?<k>.*)', which is not defined in the project"), "BasedOn「${k}」，專案裡沒有"),
        (R("more than (?<n>[0-9]+) style definitions could apply"), "可能套到的樣式超過 ${n} 份"),
        (R("<(?<t>[^<>]+)> is not a control this tool knows"), "這支不認得 <${t}>"),
        (R("its accessible name is (?<t>.+)"), "名稱是讀不懂的東西（${t}）"),
        (R("the name is bound to (?<t>.+), which is an object"), "名稱綁到 ${t}，那是物件"),
        (R("the name is bound to (?<t>.+)"), "名稱綁到 ${t}"),
        (R("the name comes from (?<t>.+)"), "名稱來自 ${t}"),
        (R("its style is outside the project, so whether (?<p>.+) still names it from (?<t>.+) is unknown"), "樣式在專案外，${p} 還會不會拿 ${t} 當名稱不知道"),
        (R("(?<p>\\S+) names it from (?<t>\\S+) only where its theme is merged, and that was not found in the XAML"), "${p} 要合併了佈景才會拿 ${t} 當名稱，XAML 裡找不到"),
        (R("(?<p>\\S+ \\S+) names it from (?<t>\\S+); the project's (?<q>\\S+) version was not found"), "${p} 會拿 ${t} 當名稱；專案用的 ${q} 版本找不到"),
        (R("(?<p>\\S+ \\S+) was measured; the project's (?<q>\\S+) version was not found"), "量過的是 ${p}；專案用的 ${q} 版本找不到"),
        (R("(?<p>\\S+ \\S+) was measured; the project uses (?<v>.+), which was not"), "量過的是 ${p}；專案用的是 ${v}，沒量過"),
        (R("with no Header and no (?<p>\\S+), ModernWpf names it with its own word for the state, which does not say what it switches"), "沒有 Header 也沒有 ${p}，ModernWpf 拿它自己表示狀態的字當名稱，那個字沒說它開關的是什麼"),
        (R("IsOn is not written as True or False, so whether OnContent or OffContent is showing is only known at run time"), "IsOn 不是寫死的 True 或 False，顯示的是 OnContent 還是 OffContent 要執行時才知道"),
        (R("(?<p>\\S+ \\S+) names it from (?<t>\\S+); the project uses (?<v>.+), which was not measured"), "${p} 會拿 ${t} 當名稱；專案用的是 ${v}，沒量過"),
        (R("LabeledBy points at '(?<t>.*)', which is not in this file"), "LabeledBy 指到「${t}」，這個檔案裡沒有"),
        (R("LabeledBy points at <(?<t>[^<>]+)>, which this tool does not know"), "LabeledBy 指到 <${t}>，這支不認得"),
        (R("a trigger changes its (?<p>\\w+); some values name it and some do not"), "觸發器會改 ${p}，有的值有名稱、有的沒有"),
        (R("the code-behind sets its (?<p>\\w+)"), "code-behind 設了它的 ${p}"),
        (R("its class sets its (?<p>\\w+) in code"), "它的類別在程式碼裡設 ${p}"),
        (R("the root of (?<t>.+) is not a control this tool knows"), "${t} 的根不是這支認得的控制項"),
        (R("its style is outside the project and may set the (?<p>\\w+)"), "樣式在專案外，可能設了 ${p}"),
        (R("resource '(?<k>.*)' is not defined in the project"), "資源「${k}」不在專案裡"),
        (R("resource '(?<k>.*)' is defined differently in (?<n>\\d+) places"), "資源「${k}」有 ${n} 份，內容不一樣"),
        (R("defined differently in (?<n>\\d+) styles with the same key or target"), "同一個鍵或目標有 ${n} 份樣式，寫得不一樣"),
        (R("a part of a (?<t>\\S+) template \\(not exposed as a control of its own\\)"), "${t} 範本的零件（自己不算一個控制項）"),
        (R("not a control the keyboard goes to, or a base type \\((?<t>.+)\\)"), "鍵盤不會到的元素，或基底型別（${t}）"),
        (R("its (?<t>\\S+) template may show focus on its parts"), "${t} 的範本可能由零件表示焦點"),
        (R("the default (?<t>\\S+) template shows focus only through FocusVisualStyle"), "${t} 的預設範本只靠 FocusVisualStyle 表示焦點"),
        (R("the (?<t>\\S+) template of the theme '(?<n>.*)' shows focus only through FocusVisualStyle \\(measured\\)"), "佈景「${n}」的 ${t} 範本只靠 FocusVisualStyle 表示焦點（量過）"),
        (R("the template comes from the theme '(?<n>.*)', which was not measured for (?<t>\\S+)"), "範本來自佈景「${n}」，它的 ${t} 沒量過"),
        (R("the theme '(?<n>.*)' was only measured with (?<t>.+)"), "佈景「${n}」只量過 ${t}"),
        (R("the template comes from the theme '(?<n>.*)'; measured with (?<m>.+), the project uses an unknown version"), "範本來自佈景「${n}」；量的是 ${m}，專案用的版本不知道"),
        (R("the template comes from the theme '(?<n>.*)'; measured with (?<m>.+), the project uses (?<v>.+)"), "範本來自佈景「${n}」；量的是 ${m}，專案用的是 ${v}"),
        (R("(?<k>[a-z-]+) is turned off"), "${k} 關掉了"),
        (R("(?<k>[a-z-]+) is not in (?<s>.+)"), "${s} 沒有 ${k} 這一條"),
    ];
}

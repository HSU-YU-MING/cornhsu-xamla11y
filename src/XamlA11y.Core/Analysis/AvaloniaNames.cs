namespace XamlA11y.Core.Analysis;

/// <summary>Avalonia 的名稱從哪裡來（量到的，見 <see cref="AvaloniaNames"/>）。</summary>
public enum AvaloniaSource
{
    /// <summary>內容往下找，取文件順序、深度優先的第一段字（按鈕家族、勾選框、清單項目）。</summary>
    DeepContent,
    /// <summary>Expander：自己拿不到焦點，Tab 停在標題那顆切換鈕上，那顆鈕念 Header 往下找到的第一段字。</summary>
    DeepHeader,
    /// <summary>TabItem：Header 是字串、TextBlock 或 Label 才算；沒有 Header 時看字串的 Content。</summary>
    TabHeader,
    /// <summary>MenuItem：只有字串的 Header 算。</summary>
    StringHeader,
    /// <summary>TreeViewItem：Header 不是名稱。</summary>
    HeaderIgnored,
    /// <summary>輸入框、清單：沒有純文字那一步。</summary>
    NoText,
    /// <summary>DatePicker、TimePicker：Tab 停在框架自己的欄位鈕上，那幾顆有字。</summary>
    SelfNaming,
}

/// <summary>
/// **Avalonia 的名稱從哪裡來** —— 每一列都來自 <c>prototype/AvaloniaOracle</c> 的實量
/// （Avalonia 12.2.2、FluentTheme、headless 平台，執行期載入 XAML、直接問 AutomationPeer），凍在
/// <c>prototype/AvaloniaOracle/facts/avalonia-names.txt</c>。<c>AvaloniaTableTests</c> 拿那份檔逐列對這張表。
///
/// ⚠ **量的是跨平台共用的那一層**（<c>ControlAutomationPeer</c>）。Windows 的 UIA、Linux 的 AT-SPI、
/// macOS 的 NSAccessibility 都從這一層轉，那一段沒量。所以這張表回答的是「Avalonia 交給平台的名稱是什麼」。
///
/// ⚠⚠ **跟 WPF、WinUI 都不一樣的地方**（每一條都有探針）：
/// <list type="bullet">
///   <item>按鈕家族的內容**往下找到底，取文件順序、深度優先的第一段字**：StackPanel 裡圖示加字（P_BtnStackIconText）、
///     Border 裡 Grid 裡的字（P_BtnDeep）都有名稱 —— WinUI 是空的（只讀一個 TextBlock 子元素）。
///     兩段字只取第一段（P_BtnStackTwo），深度優先（P_BtnDepthFirst）。</item>
///   <item>空的 TextBlock 跳過（P_BtnFirstEmpty），**藏起來的不跳過**（P_BtnFirstHidden）；
///     裡面的元素明寫名稱不算（P_BtnInnerNamed、P_BtnTextBlockNamed）；TextBox 的字不算（P_BtnTextBox）。</item>
///   <item><c>AutomationProperties.Name</c> 只有空白的**當成沒寫**（P_NameSpace、P_NameTab、P_NameNbsp）——
///     WinUI 是一個空白就算數。零寬空白算數（P_NameZeroWidth）。</item>
///   <item><c>Label.Target</c> **不給名稱**（P_LabelTarget）；<c>AutomationProperties.LabeledBy</c> 給，
///     LabeledBy 贏過內容、Name 贏過 LabeledBy；被指的字是空的就退回內容（P_LabeledByEmpty）。</item>
///   <item>Expander **自己拿不到焦點**，Tab 停在標題那顆切換鈕上（stop| 那幾列），那顆鈕念 Header 往下找到的字。
///     ⚠ 只看 Expander 自己那一列會以為它永遠沒有名稱。⚠ 名稱明寫在 Expander 上時，那顆鈕是**空的**（P_ExpanderNameOnly）。</item>
///   <item>TreeViewItem 的 Header **不是名稱**；MenuItem 的 Header 只有字串才是；
///     TabItem 的 Header 是字串、TextBlock、Label 才是。</item>
///   <item>ToggleSwitch 看 Content；OnContent／OffContent 不是名稱（P_ToggleSwitchOnOff）—— WinUI 剛好相反。</item>
///   <item>DatePicker、TimePicker 自己拿不到焦點，Tab 停在框架的欄位鈕上，那幾顆念「day」「hour」（P_DatePickerBare）。</item>
///   <item>預留字（PlaceholderText、Watermark）、ToolTip、HelpText **都不是名稱**，外殼與裡面那個文字框都一樣（inner| 那幾列）。</item>
///   <item><c>ContentTemplate</c> 畫出來的字贏過 Content（P_BtnTemplate），範本裡的 <c>{Binding}</c> 就是 Content（P_BtnTemplateBound）。</item>
/// </list>
/// </summary>
public static class AvaloniaNames
{
    /// <summary>Avalonia 的預設 XML 命名空間。只有住在這裡的元素才照這張表判。</summary>
    public const string Namespace = "https://github.com/avaloniaui";

    private static readonly Dictionary<string, AvaloniaSource> Sources = new(StringComparer.Ordinal)
    {
        ["Button"] = AvaloniaSource.DeepContent,
        ["ToggleButton"] = AvaloniaSource.DeepContent,
        ["RepeatButton"] = AvaloniaSource.DeepContent,
        ["CheckBox"] = AvaloniaSource.DeepContent,
        ["RadioButton"] = AvaloniaSource.DeepContent,
        ["HyperlinkButton"] = AvaloniaSource.DeepContent,
        ["SplitButton"] = AvaloniaSource.DeepContent,
        ["ToggleSplitButton"] = AvaloniaSource.DeepContent,
        ["DropDownButton"] = AvaloniaSource.DeepContent,
        ["ToggleSwitch"] = AvaloniaSource.DeepContent,
        ["ListBoxItem"] = AvaloniaSource.DeepContent,
        ["ComboBoxItem"] = AvaloniaSource.DeepContent,
        ["Expander"] = AvaloniaSource.DeepHeader,
        ["TabItem"] = AvaloniaSource.TabHeader,
        ["MenuItem"] = AvaloniaSource.StringHeader,
        ["TreeViewItem"] = AvaloniaSource.HeaderIgnored,
        ["TextBox"] = AvaloniaSource.NoText,
        ["MaskedTextBox"] = AvaloniaSource.NoText,
        ["AutoCompleteBox"] = AvaloniaSource.NoText,
        ["NumericUpDown"] = AvaloniaSource.NoText,
        ["ComboBox"] = AvaloniaSource.NoText,
        ["Slider"] = AvaloniaSource.NoText,
        ["CalendarDatePicker"] = AvaloniaSource.NoText,
        ["ListBox"] = AvaloniaSource.NoText,
        ["TreeView"] = AvaloniaSource.NoText,
        ["DatePicker"] = AvaloniaSource.SelfNaming,
        ["TimePicker"] = AvaloniaSource.SelfNaming,
    };

    /// <summary>名稱從哪裡來；沒量過的回 null。</summary>
    public static AvaloniaSource? SourceOf(string control) => Sources.TryGetValue(control, out var s) ? s : null;

    /// <summary>
    /// 字串內容的底線會被當成存取鍵拿掉的型別（AvaloniaOracle 第四輪，facts/avalonia-texts.txt 的 V_Access*）：
    /// <c>Content="_Save"</c> 畫出來是 Save，<c>Sa_ve</c> 是 Save，<c>__Save</c> 是 _Save。
    /// ⚠ **名稱不拿掉**（name|V_Access|_Save）——所以名稱跟畫面比的時候，畫面那一側要先拿掉。
    /// ⚠ RepeatButton 不拿（drawn|V_AccessRepeat|_More），內容包成 TextBlock 也不拿（V_AccessTextBlock）；
    ///   AccessText 元素會拿（V_AccessTextEl），但那是元素內容，這兩組不比。
    /// </summary>
    public static readonly HashSet<string> AccessKeyContent = new(StringComparer.Ordinal)
    {
        "Button", "ToggleButton", "CheckBox", "RadioButton", "ToggleSwitch", "HyperlinkButton", "SplitButton", "DropDownButton",
    };

    /// <summary>字串內容的底線照畫（量到的）。</summary>
    public static readonly HashSet<string> LiteralContent = new(StringComparer.Ordinal) { "RepeatButton" };

    /// <summary>
    /// 畫面上畫出來的那段字：存取鍵的底線照量到的規則處理。沒量過的型別遇到底線、或寫法沒量過（兩個存取鍵、
    /// 結尾的單一底線）→ null（不比）。沒有底線的字不受影響。
    /// </summary>
    public static string? Drawn(string control, string text, string? theme = null)
    {
        var (strip, literal) = DrawTables(theme);
        if (!text.Contains('_') || literal.Contains(control)) return text;
        if (!strip.Contains(control)) return null;
        var sb = new System.Text.StringBuilder(text.Length);
        var marked = false;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '_') { sb.Append(text[i]); continue; }
            if (i + 1 < text.Length && text[i + 1] == '_') { sb.Append('_'); i++; continue; }
            if (marked || i + 1 == text.Length) return null;
            marked = true;
        }
        return sb.ToString();
    }

    /// <summary>有探針量過的型別。下面四組裡不在這裡的（DataGrid）走「還沒量過」。</summary>
    public static IEnumerable<string> Measured => Sources.Keys;

    /// <summary>要名稱的互動元件。</summary>
    public static readonly HashSet<string> Interactive = new(StringComparer.Ordinal)
    {
        "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "HyperlinkButton", "SplitButton",
        "ToggleSplitButton", "DropDownButton", "MenuItem", "Expander",
    };

    /// <summary>要名稱的輸入元件（ToggleSwitch 跟 WinUI 那一組一樣放這裡）。</summary>
    public static readonly HashSet<string> Inputs = new(StringComparer.Ordinal)
    {
        "TextBox", "MaskedTextBox", "AutoCompleteBox", "NumericUpDown", "ComboBox", "Slider", "ToggleSwitch",
        "DatePicker", "TimePicker", "CalendarDatePicker",
    };

    /// <summary>⚠ DataGrid 要名稱，但沒有探針量過 —— 它是候選、走「沒量過」那條擋著，不是不看。</summary>
    public static readonly HashSet<string> Lists = new(StringComparer.Ordinal) { "ListBox", "TreeView", "DataGrid" };

    public static readonly HashSet<string> Items = new(StringComparer.Ordinal) { "ListBoxItem", "ComboBoxItem", "TreeViewItem", "TabItem" };

    // ── 往內容裡找字的時候，每一種元素怎麼算 ──

    /// <summary>走進去的元素：子元素就是畫出來的東西（量過的：StackPanel、Grid、Border、Viewbox；其餘面板同一種）。</summary>
    public static readonly HashSet<string> Containers = new(StringComparer.Ordinal)
    {
        "StackPanel", "Grid", "Border", "Viewbox", "Panel", "DockPanel", "WrapPanel", "Canvas", "UniformGrid", "RelativePanel",
    };

    /// <summary>不提供字的元素（量過的：PathIcon、Image；圖形跟它們同一種）。</summary>
    public static readonly HashSet<string> Silent = new(StringComparer.Ordinal)
    {
        "PathIcon", "Image", "Path", "Rectangle", "Ellipse", "Line", "Polygon", "Polyline", "Separator",
    };

    /// <summary>就是那段字的元素（量過的：TextBlock、SelectableTextBlock、AccessText；底線不拿掉）。</summary>
    public static readonly HashSet<string> TextLeaves = new(StringComparer.Ordinal) { "TextBlock", "SelectableTextBlock", "AccessText" };

    /// <summary>內容由 ContentPresenter 畫的元素：字串的 Content 就是那段字（量過的：Label、CheckBox、ContentControl）。</summary>
    public static readonly HashSet<string> Presenters = new(StringComparer.Ordinal) { "Label", "CheckBox", "ContentControl" };

    /// <summary>跳過、不提供字的輸入框（量過的：TextBox 的 Text 不算，P_BtnTextBox）。</summary>
    public static readonly HashSet<string> SkippedInputs = new(StringComparer.Ordinal) { "TextBox" };

    /// <summary>
    /// 明寫的 <c>AutomationProperties.Name</c> 算不算數：**只有空白的當成沒寫**。
    /// ⚠ 零寬空白不是空白（.NET 的 IsWhiteSpace 也這樣認），量到它算數（P_NameZeroWidth）。
    /// </summary>
    public static bool NameAttributeCounts(string? value) => !string.IsNullOrWhiteSpace(value);

    /// <summary>
    /// **FluentTheme 把明寫的 Width／Height 撐到多大**（target-size 用）—— AvaloniaOracle 第三輪實量，
    /// 凍在 <c>prototype/AvaloniaOracle/facts/avalonia-sizes.txt</c>（<c>Sz_*</c> 那幾列都寫 <c>Width="20" Height="20"</c>）。
    /// null 那一邊是明寫的 20 贏。<c>AvaloniaTableTests</c> 逐列對。
    ///
    /// ⚠ **跟 WinUI 那張不一樣，別抄**：WinUI 的 CheckBox 寬被撐到 120、RadioButton 寬 120；
    ///   Avalonia 的 CheckBox **只有高**被撐到 32，RadioButton 兩邊都是明寫的 20（<c>Sz_RadioButton|20x20</c>）。
    /// ⚠ ComboBox 在 WinUI 上是明寫的贏，在 Avalonia 上高被撐到 32。
    /// ⚠ 專案自己寫了 MinWidth／MinHeight 就沒有下限（<c>SzMin_*</c> 全部 32x26：本地值贏過主題的 Setter）。
    /// ⚠ 10×10 的 Grid 格子卡不住明寫的 20（<c>SzGrid_*</c> 跟 <c>Sz_*</c> 逐列相同），所以 Avalonia 不套 <c>Slot</c>。
    /// </summary>
    public static (double? Width, double? Height)? ThemeMinimum(string control) => control switch
    {
        "CheckBox" or "ComboBox" or "CalendarDatePicker" or "SplitButton" or "DropDownButton" => (null, 32),
        "TextBox" or "NumericUpDown" => (64, 32),
        _ => null,
    };

    /// <summary>
    /// **SimpleTheme 把明寫的 Width／Height 撐到多大**（第七輪，<c>facts/simple/avalonia-sizes.txt</c>，同一批 60 支探針）。
    /// ⚠ 跟 FluentTheme 幾乎反過來：CheckBox、ComboBox、TextBox、NumericUpDown 都**沒有**下限，
    ///   只有 Slider 的寬撐到 40、SplitButton 的高撐到 24。Min*、格子那兩件跟 FluentTheme 一樣（<c>SzMin_*</c> 32x26、<c>SzGrid_*</c> 同 <c>Sz_*</c>）。
    /// </summary>
    public static (double? Width, double? Height)? SimpleThemeMinimum(string control) => control switch
    {
        "Slider" => (40, null),
        "SplitButton" => (null, 24),
        _ => null,
    };

    /// <summary>
    /// **SemiTheme 把明寫的 Width／Height 撐到多大**（第八輪，<c>facts/semi/avalonia-sizes.txt</c>；Semi.Avalonia 12.0.1、12.1.0.1、12.2.0
    /// 三版量起來逐列相同）。按鈕家族與輸入框的**高**撐到 32（Semi 的 <c>MinHeight</c> 是 <c>SemiHeightControlDefault</c>），寬一律是明寫的 20。
    /// ⚠ 跟 FluentTheme 反過來的地方：Button、ToggleButton、RepeatButton、AutoCompleteBox 有下限，CheckBox **沒有**、TextBox／NumericUpDown 的寬**沒有**。
    /// ⚠ <c>Classes="Small"</c>／<c>"Large"</c> 把 MinHeight 換成 24／40（Semi 原始碼的 <c>SemiHeightControlSmall</c>／<c>Large</c>）：
    ///   兩個都 ≥ 24，下限到位就贏，判定跟 32 一樣，所以沒另外量。Min*、格子那兩件跟 FluentTheme 一樣。
    /// </summary>
    public static (double? Width, double? Height)? SemiThemeMinimum(string control) => control switch
    {
        "Button" or "ToggleButton" or "RepeatButton" or "ComboBox" or "TextBox" or "NumericUpDown" or "AutoCompleteBox"
            or "CalendarDatePicker" or "SplitButton" or "DropDownButton" => (null, 32),
        _ => null,
    };

    /// <summary>
    /// **FluentAvaloniaTheme 把明寫的 Width／Height 撐到多大**（第九輪，<c>facts/fluentavalonia/avalonia-sizes.txt</c>，FluentAvaloniaUI 3.1.0）：
    /// 跟 FluentTheme 只差 ComboBox、CalendarDatePicker **沒有**下限。Min*、格子那兩件跟 FluentTheme 一樣。
    /// </summary>
    public static (double? Width, double? Height)? FluentAvaloniaThemeMinimum(string control) =>
        control is "ComboBox" or "CalendarDatePicker" ? null : ThemeMinimum(control);

    /// <summary>
    /// **SukiTheme 把明寫的 Width／Height 撐到多大**（第九輪，<c>facts/suki/avalonia-sizes.txt</c>，SukiUI 7.0.1；疊在 FluentTheme 上量起來逐列相同）。
    /// ⚠ 跟另外三套都不一樣：ComboBox 高撐到 **45**、TextBox／NumericUpDown 高 36（寬**沒有**）、AutoCompleteBox 寬 100、Slider 寬 40、
    /// SplitButton 高 24；CheckBox、CalendarDatePicker、DropDownButton 沒有。Min*、格子那兩件跟 FluentTheme 一樣。
    /// </summary>
    public static (double? Width, double? Height)? SukiThemeMinimum(string control) => control switch
    {
        "ComboBox" => (null, 45),
        "TextBox" or "NumericUpDown" => (null, 36),
        "AutoCompleteBox" => (100, null),
        "Slider" => (40, null),
        "SplitButton" => (null, 24),
        _ => null,
    };

    /// <summary>照主題挑下限：SimpleTheme、SemiTheme、FluentAvaloniaTheme、SukiTheme 各有一張，其餘（FluentTheme）走 <see cref="ThemeMinimum(string)"/>。</summary>
    public static (double? Width, double? Height)? ThemeMinimum(string control, string? theme) => theme switch
    {
        "SimpleTheme" => SimpleThemeMinimum(control),
        "SemiTheme" => SemiThemeMinimum(control),
        "FluentAvaloniaTheme" => FluentAvaloniaThemeMinimum(control),
        "SukiTheme" => SukiThemeMinimum(control),
        _ => ThemeMinimum(control),
    };

    /// <summary><see cref="ThemeMinimum"/> 量過的型別（含明寫的贏的那幾種）。target-size 的候選不在這裡面就擋著。</summary>
    public static readonly HashSet<string> SizeMeasured = new(StringComparer.Ordinal)
    {
        "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "ComboBox", "TextBox", "ToggleSwitch", "Slider",
        "NumericUpDown", "AutoCompleteBox", "CalendarDatePicker", "SplitButton", "DropDownButton", "HyperlinkButton",
    };

    // ── 鍵盤三組（AvaloniaOracle 第五輪，facts/avalonia-keys.txt 的 tab|／view|／act| 列）──
    // 量法：從 Kt_Start 用 headless 的鍵盤輸入真的按 Tab（不是呼叫 Focus），記下焦點落在哪；
    // 再把焦點放到掛了滑鼠處理器的探針上按 Enter 與空白鍵，數處理器跑了幾次。正向對照是 Ka_Button 的 Click，
    // 兩個鍵都要計到 1，不然 --keys exit 2。AvaloniaKeyboardTests 從凍結表逐列對這幾張表。

    /// <summary>
    /// 什麼都不設、**真的按 Tab 停得到**的型別。NumericUpDown、ListBox、TreeView、Expander 停在裡面的
    /// 文字框、項目、標題鈕上（<c>tab|…|in:Kt_ListBox:ListBoxItem</c>），對「鍵盤到得了」來說一樣。
    /// ⚠ SelectableTextBlock 預設就停得到（WinUI 的 TextBlock 開了選取也停不到）。
    /// </summary>
    public static readonly HashSet<string> TabStops = new(StringComparer.Ordinal)
    {
        "Button", "RepeatButton", "ToggleButton", "CheckBox", "RadioButton", "ToggleSwitch", "HyperlinkButton", "SplitButton",
        "DropDownButton", "TextBox", "ComboBox", "Slider", "NumericUpDown", "ListBox", "TreeView", "Expander", "SelectableTextBlock",
    };

    /// <summary>
    /// 什麼都不設、**真的按 Tab 停不到**的型別。⚠ <c>ContentControl</c>、<c>UserControl</c> 也停不到 ——
    /// 跟 WPF 相反（WPF 的 ContentControl 預設停得到），跟 WinUI 也不一樣（WinUI 的 ContentControl 停得到）。
    /// <c>TemplatedControl</c> 是專案自己的 <c>class X : TemplatedControl</c>（Kt_Control）。
    /// </summary>
    public static readonly HashSet<string> NotTabStops = new(StringComparer.Ordinal)
    {
        "ContentControl", "UserControl", "TemplatedControl", "ContentPresenter", "ItemsControl", "Label", "Border", "Grid",
        "StackPanel", "Panel", "Canvas", "DockPanel", "WrapPanel", "UniformGrid", "TextBlock", "Image", "Rectangle", "Ellipse",
        "Path", "PathIcon", "Viewbox", "ScrollViewer",
    };

    /// <summary>
    /// 寫 <c>Focusable="True"</c> 就停得到 Tab 的型別（<c>Kt_*Focusable</c>）。
    /// ⚠ <c>Label</c> 不在：只寫 Focusable 照樣停不到，還要 <c>IsTabStop="True"</c>（Kt_LabelFocusable 不在 tab| 列、
    ///   Kt_LabelFocusableTabStop 在）。⚠ 只寫 <c>IsTabStop="True"</c> 不寫 Focusable 也停不到（Kt_BorderTabStopOnly）。
    /// </summary>
    public static readonly HashSet<string> FocusableStops = new(StringComparer.Ordinal)
    {
        "ContentControl", "UserControl", "TemplatedControl", "ContentPresenter", "ItemsControl", "Border", "Grid", "StackPanel",
        "Panel", "Canvas", "DockPanel", "WrapPanel", "UniformGrid", "TextBlock", "Image", "Rectangle", "Ellipse", "Path",
        "PathIcon", "Viewbox",
    };

    /// <summary>
    /// **停得到、卻不是控制項元素**的型別（<c>view|…|ctrl=False|focus=True</c>）—— 螢幕閱讀器停在那裡什麼都不念（silent-tab-stop）。
    /// ⚠⚠ **寫了 <c>AutomationProperties.Name</c> 也一樣不在**（Kt_ContentControlFocusableNamed、Kt_BorderFocusableNamed）——
    ///   跟 WPF 一樣、**跟 WinUI 相反**（WinUI 寫了 Name 就進樹）。修法是 <c>AutomationProperties.AccessibilityView="Control"</c>
    ///   （Kt_*FocusableView 量到 ctrl=True）。
    /// ⚠ <c>UserControl</c>、<c>TextBlock</c>、<c>Image</c>、<c>ItemsControl</c>、<c>Label</c> 停得到的時候**在**樹上，不在這裡。
    /// </summary>
    public static readonly HashSet<string> SilentStops = new(StringComparer.Ordinal)
    {
        "ContentControl", "TemplatedControl", "ContentPresenter", "Border", "Grid", "StackPanel", "Panel", "Canvas", "DockPanel",
        "WrapPanel", "UniformGrid", "Rectangle", "Ellipse", "Path", "PathIcon", "Viewbox",
    };

    /// <summary>
    /// 停到了按 Enter、空白鍵，<c>PointerPressed</c>／<c>Tapped</c> **都不會跑**（act| 那幾列全是 0）。
    /// mouse-only 那句「只拿得到焦點、按不下去」靠這幾列；不在這裡的型別寫了 Focusable 就擋著。
    /// </summary>
    public static readonly HashSet<string> KeysDoNotTap = new(StringComparer.Ordinal)
    {
        "Border", "ContentControl", "UserControl", "TemplatedControl", "TextBlock", "Label", "Grid", "StackPanel", "Panel",
        "DockPanel", "WrapPanel", "UniformGrid", "Image", "Ellipse", "PathIcon",
    };

    /// <summary>
    /// <c>IsTabStop="False"</c>、<c>KeyboardNavigation.IsTabStop="False"</c>、<c>Focusable="False"</c> 三種寫法都量過、
    /// 真的讓 Tab 跳過它的型別（Kt_NoTab*、Kt_KbNoTab*、Kt_NotFocusable*）。not-in-tab-order 的候選就是這個集合。
    /// ⚠ <c>NumericUpDown</c>、<c>ListBox</c> 不在：寫了 IsTabStop="False"，裡面的文字框、項目照樣停（tab|…|in:Kt_NoTab…）。
    /// </summary>
    public static readonly HashSet<string> TabStopFalseMeasured = new(StringComparer.Ordinal)
    {
        "Button", "RepeatButton", "ToggleButton", "CheckBox", "RadioButton", "ToggleSwitch", "HyperlinkButton", "SplitButton",
        "DropDownButton", "TextBox", "ComboBox", "Slider",
    };

    /// <summary>
    /// 字串內容裡的存取鍵（<c>Content="_Quit"</c>）**按住 Alt 再按字母**會按下去 —— 連 <c>Focusable="False"</c> 的都按得到
    /// （act|Ka_AccessNotFocusable|alt-z-held|…|click=1）。⚠ RepeatButton 不會（它照寫的畫底線，act|Ka_AccessRepeat 全是 0）。
    /// ⚠ 先按一下 Alt 放開再按字母，headless 上量到不會按（<c>-tapped</c> 那幾列）—— 這裡只用「按得到」那一半。
    /// </summary>
    public static readonly HashSet<string> AccessKeyWorks = new(StringComparer.Ordinal) { "Button", "ToggleButton", "CheckBox", "RadioButton", "HyperlinkButton" };

    // ── SemiTheme（第八輪，facts/semi/）：名稱、鍵盤、畫面的字、焦點跟 FluentTheme 不一樣的那幾格 ──
    // Semi.Avalonia 12.0.1、12.1.0.1、12.2.0 三版五份表逐列相同（語料上 ursa 釘 12.0.1、v2rayN 釘 12.1.0.1）。

    /// <summary>Semi 的命名空間（<c>xmlns:semi="https://irihi.tech/semi"</c>）。</summary>
    public static readonly System.Xml.Linq.XNamespace SemiNamespace = "https://irihi.tech/semi";

    /// <summary>
    /// 跟 <c>SemiTheme</c> 擺在一起也不改量過的那幾種的：<c>SemiPopupAnimations</c> 只動 Popup 的縮放；
    /// <c>ColorPickerSemiTheme</c>、<c>DataGridSemiTheme</c> 只給 ColorView／ColorPicker／DataGrid 的 ControlTheme（這支本來就不判那幾種）。
    /// 第九輪（2026-12-23）加兩個：<c>UrsaSemiTheme</c>（Irihi.Ursa.Themes.Semi 2.3.2）與 <c>AvaloniaEditSemiTheme</c>
    /// （Semi.Avalonia.AvaloniaEdit 12.0.0）—— 疊上去重量，五份表跟只有 SemiTheme 逐列相同；AvaloniaOracle 的 <c>--styles</c>
    /// 印出它們帶的全域樣式與以型別為鍵的 ControlTheme：AvaloniaEdit 只給自己的型別（外加 <c>PopupRoot</c> 的字型），
    /// Ursa 只給自己的型別，**另外有幾份樣式碰得到放在它的 ToolBar、ButtonGroup 裡的一般控制項**（<see cref="UrsaRestyles"/>）。
    /// </summary>
    public static readonly HashSet<string> SemiCompanions = new(StringComparer.Ordinal)
    {
        "SemiPopupAnimations", "ColorPickerSemiTheme", "DataGridSemiTheme", "UrsaSemiTheme", "AvaloniaEditSemiTheme",
    };

    /// <summary>Ursa 的命名空間（<c>xmlns:u="https://irihi.tech/ursa"</c>）。</summary>
    public static readonly System.Xml.Linq.XNamespace UrsaNamespace = "https://irihi.tech/ursa";

    /// <summary>
    /// <c>UrsaSemiTheme</c> 碰得到一般控制項的樣式（<c>--styles</c> 印出來的，跟 ursa 原始碼 <c>Styles/ToolBar.axaml</c>、
    /// <c>ButtonGroup.axaml</c> 對過）：(Ursa 的容器, 裡面的型別) → 設了哪些屬性。ButtonGroup 那幾份還分 class（Small、Large…），
    /// 這裡不分 —— 多擋一點。<c>ToolBar Button</c> 換 <c>Theme</c>（Semi 的 BorderlessButton，沒量過）。
    /// </summary>
    public static readonly Dictionary<(string Container, string Control), string[]> UrsaRestyles = new()
    {
        [("ToolBar", "Button")] = ["Theme", "FontWeight", "Foreground"],
        [("ToolBar", "CheckBox")] = ["Margin"],
        [("ToolBar", "ComboBox")] = ["HorizontalAlignment"],
        [("ToolBar", "ToggleButton")] = ["Background", "FontWeight", "Foreground"],
        [("ButtonGroup", "Button")] = ["Background", "Foreground", "MinHeight", "Padding"],
    };

    /// <summary>
    /// 不論哪一套量過的主題都可以一起擺的：<c>DialogHostStyles</c>（DialogHost.Avalonia 0.12.3）只給 DialogHost 自己兩個型別的
    /// ControlTheme（<c>--styles</c>），疊在 FluentTheme、SimpleTheme、SemiTheme 上重量，五份表各自逐列相同。
    /// </summary>
    public static bool AnyThemeCompanion(System.Xml.Linq.XName name) =>
        name.LocalName == "DialogHostStyles"
        && (name.NamespaceName.StartsWith("clr-namespace:DialogHostAvalonia", StringComparison.Ordinal)
            || name.NamespaceName.StartsWith("using:DialogHostAvalonia", StringComparison.Ordinal));

    /// <summary>
    /// SemiTheme 底下**自己拿不到焦點**的型別：Tab 停在裡面那兩顆鈕上（<c>view|P_SplitButton|…|focus=False</c>、
    /// <c>tab|…|in:Kt_SplitButton:Button</c>、<c>focus|Fc_SplitButton|nofocus</c>），裡面那顆鈕念內容。
    /// </summary>
    public static readonly HashSet<string> SemiNoFocus = new(StringComparer.Ordinal) { "SplitButton", "ToggleSplitButton" };

    /// <summary>SemiTheme：SplitButton 寫了 IsTabStop／Focusable 是 False，裡面那兩顆鈕照樣停（<c>tab|…|in:Kt_NoTabSplitButton:Button</c>）。</summary>
    public static readonly HashSet<string> SemiTabStopFalseMeasured = new(TabStopFalseMeasured.Where(c => !SemiNoFocus.Contains(c)), StringComparer.Ordinal);

    /// <summary>SemiTheme：RepeatButton 的存取鍵也按得下去（<c>act|Ka_AccessRepeat|alt-m-held|…|click=1</c>）。</summary>
    public static readonly HashSet<string> SemiAccessKeyWorks = new([.. AccessKeyWorks, "RepeatButton"], StringComparer.Ordinal);

    /// <summary>SemiTheme：RepeatButton 的字串內容也拿掉底線（<c>drawn|V_AccessRepeat|More</c>）。</summary>
    public static readonly HashSet<string> SemiAccessKeyContent = new([.. AccessKeyContent, "RepeatButton"], StringComparer.Ordinal);

    // ── FluentAvaloniaTheme、SukiTheme（第九輪，facts/fluentavalonia/、facts/suki/）：跟 FluentTheme 不一樣的那幾格 ──
    // FluentAvaloniaUI 3.1.0（語料上 fluentavalonia 釘的就是 3.1.0）、SukiUI 7.0.1；都在 Avalonia 12.2.2 上量。

    /// <summary>FluentAvaloniaTheme 的型別（<c>xmlns:sty="using:FluentAvalonia.Styling"</c>）。</summary>
    public static bool IsFluentAvaloniaTheme(System.Xml.Linq.XName name) =>
        name.LocalName == "FluentAvaloniaTheme"
        && (name.NamespaceName.StartsWith("using:FluentAvalonia.Styling", StringComparison.Ordinal)
            || name.NamespaceName.StartsWith("clr-namespace:FluentAvalonia.Styling", StringComparison.Ordinal));

    /// <summary>SukiTheme 的型別（<c>xmlns:suki="https://github.com/kikipoulet/SukiUI"</c>，或直接寫 CLR 命名空間）。</summary>
    public static bool IsSukiTheme(System.Xml.Linq.XName name) =>
        name.LocalName == "SukiTheme"
        && (name.NamespaceName == "https://github.com/kikipoulet/SukiUI"
            || name.NamespaceName.StartsWith("using:SukiUI", StringComparison.Ordinal) && !name.NamespaceName.StartsWith("using:SukiUI.", StringComparison.Ordinal)
            || name.NamespaceName.StartsWith("clr-namespace:SukiUI;", StringComparison.Ordinal) || name.NamespaceName == "clr-namespace:SukiUI");

    /// <summary>
    /// FluentAvaloniaTheme：Slider 寫了 IsTabStop／KeyboardNavigation.IsTabStop／Focusable 是 False，Tab 照樣停在它的兩顆 RepeatButton 上
    /// （<c>tab|…|in:Kt_NoTabSlider:RepeatButton</c>，三種寫法都是）。
    /// </summary>
    public static readonly HashSet<string> FluentAvaloniaTabStopFalseMeasured = new(TabStopFalseMeasured.Where(c => c != "Slider"), StringComparer.Ordinal);

    /// <summary>
    /// FluentAvaloniaTheme：CheckBox、HyperlinkButton 的存取鍵**按不下去**、字串內容的底線**照畫**（<c>act|Ka_AccessCheck|…|click=0</c>、
    /// <c>drawn|V_AccessCheck|_Remember</c>）；RepeatButton 反過來（按得下去、拿掉底線）。
    /// </summary>
    public static readonly HashSet<string> FluentAvaloniaAccessKeyWorks = new(StringComparer.Ordinal) { "Button", "ToggleButton", "RadioButton", "RepeatButton" };

    /// <summary>FluentAvaloniaTheme：字串內容拿掉底線的那幾種（見 <see cref="FluentAvaloniaAccessKeyWorks"/>）。</summary>
    public static readonly HashSet<string> FluentAvaloniaAccessKeyContent =
        new([.. AccessKeyContent.Where(c => c is not ("CheckBox" or "HyperlinkButton")), "RepeatButton"], StringComparer.Ordinal);

    /// <summary>FluentAvaloniaTheme：字串內容的底線照畫的那幾種。</summary>
    public static readonly HashSet<string> FluentAvaloniaLiteralContent = new(StringComparer.Ordinal) { "CheckBox", "HyperlinkButton" };

    private static readonly HashSet<string> NoLiteral = new(StringComparer.Ordinal);

    /// <summary>照主題挑「字串內容拿掉底線」與「照畫」那兩張表。SukiTheme 跟 SemiTheme 一樣（RepeatButton 也拿掉，<c>drawn|V_AccessRepeat|More</c>）。</summary>
    public static (HashSet<string> Strip, HashSet<string> Literal) DrawTables(string? theme) => theme switch
    {
        "SemiTheme" or "SukiTheme" => (SemiAccessKeyContent, NoLiteral),
        "FluentAvaloniaTheme" => (FluentAvaloniaAccessKeyContent, FluentAvaloniaLiteralContent),
        _ => (AccessKeyContent, LiteralContent),
    };

    /// <summary>照主題挑「IsTabStop="False" 真的讓 Tab 跳過」那張表。</summary>
    public static HashSet<string> TabStopFalseFor(string? theme) => theme switch
    {
        "SemiTheme" => SemiTabStopFalseMeasured,
        "FluentAvaloniaTheme" => FluentAvaloniaTabStopFalseMeasured,
        _ => TabStopFalseMeasured,
    };

    /// <summary>照主題挑「存取鍵按得下去」那張表。SukiTheme 跟 SemiTheme 一樣（RepeatButton 也按得下去，<c>act|Ka_AccessRepeat|…|click=1</c>）。</summary>
    public static HashSet<string> AccessKeyWorksFor(string? theme) => theme switch
    {
        "SemiTheme" or "SukiTheme" => SemiAccessKeyWorks,
        "FluentAvaloniaTheme" => FluentAvaloniaAccessKeyWorks,
        _ => AccessKeyWorks,
    };

    /// <summary>
    /// TabItem 的 Header 不是名稱、字串的 Content 才是（有沒有 Header 都一樣）的主題：SemiTheme（第八輪）與 SukiTheme（第九輪，
    /// <c>name|P_TabItemHeaderContent|TabItem|Body</c>，那六列跟 Semi 逐列相同）。
    /// </summary>
    public static bool TabItemNamedByContent(string? theme) => theme is "SemiTheme" or "SukiTheme";

    /// <summary><c>HotKey</c> 按得下去，連 <c>Focusable="False"</c> 的都按得到（act|Ka_HotKeyNotFocusable|ctrl-k|…|click=1）。</summary>
    public static readonly HashSet<string> HotKeyWorks = new(StringComparer.Ordinal) { "Button" };

    /// <summary>鍵盤三組認得的型別（判專案自己的類別時沿基底往上找到這裡面的第一個）。</summary>
    public static bool KeyboardKnown(string control) =>
        TabStops.Contains(control) || NotTabStops.Contains(control) || Items.Contains(control) || control == "MenuItem";

    // ── 焦點看得見（AvaloniaOracle 第六輪，facts/avalonia-focus.txt）──
    // 量法：每一支探針包在自己的格子裡，焦點放在別處拍一張、Focus(NavigationMethod.Tab) 移進來再拍一張，比那一格的像素。
    // 正向對照是預設的 Button（一定要 visible，不然 --focus exit 2）。
    // ⚠ 預設每一種都看得見，連寫了 Focusable="True" 的 Border、自己的 TemplatedControl 都是（FluentTheme 的 DefaultFocusAdorner
    //   畫在誰外面都一樣）；換範本、換 Theme 也照樣看得見 —— 所以這一組只判「有人把 FocusAdorner 關掉」。

    /// <summary>
    /// <c>FocusAdorner="{x:Null}"</c> 之後**還是看得見**的型別：自己的框線會變色（Fc_NoAdornerTextBox、ComboBox、NumericUpDown），
    /// 或焦點落在項目上、項目的焦點框還在（Fc_NoAdornerListBox）。
    /// </summary>
    public static readonly HashSet<string> FocusOwnLook = new(StringComparer.Ordinal) { "TextBox", "ComboBox", "NumericUpDown", "ListBox" };

    /// <summary><c>FocusAdorner="{x:Null}"</c> 之後**一個像素都不變**的型別（focus|Fc_NoAdorner*|none）。</summary>
    public static readonly HashSet<string> FocusOffHides = new(StringComparer.Ordinal)
    {
        "Button", "RepeatButton", "ToggleButton", "CheckBox", "RadioButton", "ToggleSwitch", "HyperlinkButton", "SplitButton",
        "DropDownButton", "Slider", "SelectableTextBlock", "ListBoxItem", "Border", "Grid", "TextBlock", "ContentControl",
        "UserControl", "TemplatedControl",
    };

    /// <summary>焦點那一組認得的型別（專案自己的類別沿基底往上找到這裡面的第一個）。</summary>
    /// <summary>
    /// SimpleTheme 的焦點（第七輪，<c>facts/simple/avalonia-focus.txt</c>）。焦點框是一條細虛線（預設 Button 83～99 個像素，faint），
    /// 關掉之後跟 FluentTheme 一樣是 none。⚠ 不一樣的三種：**ComboBox 關掉就看不見**（FluentTheme 上自己的框會變色）；
    /// **NumericUpDown 開著關著都只動幾個像素**（trace）；TextBox、ListBox 照樣看得見。
    /// </summary>
    public static readonly HashSet<string> SimpleFocusOwnLook = new(StringComparer.Ordinal) { "TextBox", "ListBox" };

    /// <summary>SimpleTheme 底下 <c>FocusAdorner="{x:Null}"</c> 之後一個像素都不變的型別：FluentTheme 那一份加 ComboBox。</summary>
    public static readonly HashSet<string> SimpleFocusOffHides = new([.. FocusOffHides, "ComboBox"], StringComparer.Ordinal);

    /// <summary>SimpleTheme 底下沒人關也幾乎看不見的型別（trace）：關不關都一樣，所以不是關掉的那一行的錯。</summary>
    public static readonly HashSet<string> SimpleFocusFaint = new(StringComparer.Ordinal) { "NumericUpDown" };

    /// <summary>SemiTheme 的焦點（第八輪）：跟 FluentTheme 只差 SplitButton 拿不到焦點（<see cref="SemiNoFocus"/>），其餘逐列相同。</summary>
    public static readonly HashSet<string> SemiFocusOffHides = new(FocusOffHides.Where(c => !SemiNoFocus.Contains(c)), StringComparer.Ordinal);

    /// <summary>FluentAvaloniaTheme 的焦點（第九輪）：跟 FluentTheme 只差 **ComboBox 關掉就看不見**（<c>focus|Fc_NoAdornerComboBox|none</c>）。</summary>
    public static readonly HashSet<string> FluentAvaloniaFocusOwnLook = new(FocusOwnLook.Where(c => c != "ComboBox"), StringComparer.Ordinal);

    /// <summary>FluentAvaloniaTheme 底下 <c>FocusAdorner="{x:Null}"</c> 之後一個像素都不變的型別：FluentTheme 那一份加 ComboBox。</summary>
    public static readonly HashSet<string> FluentAvaloniaFocusOffHides = new([.. FocusOffHides, "ComboBox"], StringComparer.Ordinal);

    /// <summary>
    /// SukiTheme 的焦點（第九輪）：關掉之後 **TextBox 只剩幾個像素（trace）、ComboBox 看不見**，只有 ListBox 照樣看得見；
    /// HyperlinkButton、NumericUpDown 沒人關也只動幾個像素（<see cref="SukiFocusFaint"/>）。
    /// </summary>
    public static readonly HashSet<string> SukiFocusOwnLook = new(StringComparer.Ordinal) { "ListBox" };

    /// <summary>SukiTheme 底下關掉焦點框就看不見的型別：FluentTheme 那一份加 TextBox、ComboBox。</summary>
    public static readonly HashSet<string> SukiFocusOffHides = new([.. FocusOffHides, "TextBox", "ComboBox"], StringComparer.Ordinal);

    /// <summary>SukiTheme 底下沒人關也幾乎看不見的型別（<c>focus|Fc_HyperlinkButton|trace</c>、<c>Fc_NumericUpDown|trace</c>）。</summary>
    public static readonly HashSet<string> SukiFocusFaint = new(StringComparer.Ordinal) { "HyperlinkButton", "NumericUpDown" };

    private static readonly HashSet<string> NoFaint = new(StringComparer.Ordinal);

    /// <summary>照主題挑「沒人關也幾乎看不見」那張表。</summary>
    public static HashSet<string> FocusFaint(string? theme) => theme switch
    {
        "SimpleTheme" => SimpleFocusFaint,
        "SukiTheme" => SukiFocusFaint,
        _ => NoFaint,
    };

    /// <summary>照主題挑焦點的兩張表。</summary>
    public static (HashSet<string> OwnLook, HashSet<string> OffHides) FocusTables(string? theme) => theme switch
    {
        "SimpleTheme" => (SimpleFocusOwnLook, SimpleFocusOffHides),
        "SemiTheme" => (FocusOwnLook, SemiFocusOffHides),
        "FluentAvaloniaTheme" => (FluentAvaloniaFocusOwnLook, FluentAvaloniaFocusOffHides),
        "SukiTheme" => (SukiFocusOwnLook, SukiFocusOffHides),
        _ => (FocusOwnLook, FocusOffHides),
    };

    public static bool FocusKnown(string control) => FocusOwnLook.Contains(control) || FocusOffHides.Contains(control) || KeyboardKnown(control);
}

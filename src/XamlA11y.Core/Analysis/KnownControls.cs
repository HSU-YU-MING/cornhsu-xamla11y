using System.Text.Json;
using System.Xml.Linq;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Analysis;

/// <summary>在真的 WPF 裡量過的控制項函式庫（data/known-controls.json）。</summary>
public sealed record KnownLibrary(
    string Id, string Package, string Version,
    IReadOnlyList<string> Namespaces, IReadOnlyList<string> Assemblies,
    IReadOnlyDictionary<string, string> Controls, string? IconPrefix, IReadOnlyList<string> IconExtensions,
    IReadOnlyDictionary<string, IReadOnlyList<string>> NameFrom, bool NamesNeedVersion = false)
{
    public string MajorMinor => MajorMinorOf(Version);

    public static string MajorMinorOf(string version)
    {
        var parts = version.Trim().Split('.', '-', '+');
        return parts.Length >= 2 ? parts[0] + "." + parts[1] : version.Trim();
    }

    public bool Owns(string xmlNamespace)
    {
        if (Namespaces.Contains(xmlNamespace, StringComparer.Ordinal)) return true;
        if (!xmlNamespace.StartsWith("clr-namespace:", StringComparison.Ordinal)) return false;
        var marker = xmlNamespace.IndexOf(";assembly=", StringComparison.Ordinal);
        return marker >= 0 && Assemblies.Contains(xmlNamespace[(marker + ";assembly=".Length)..].Trim(), StringComparer.OrdinalIgnoreCase);
    }
}

public static class KnownControls
{
    private static (IReadOnlyList<KnownLibrary> Libraries, IReadOnlyDictionary<string, IReadOnlyDictionary<string, bool>> ThemeFocus, IReadOnlyDictionary<string, string> Requires)? _data;

    /// <summary>佈景 id → 量的時候合併的字典（沒合併它的專案，量的數字不適用）。</summary>
    public static IReadOnlyDictionary<string, string> ThemeRequires => Data.Requires;

    public static IReadOnlyList<KnownLibrary> Libraries => Data.Libraries;

    /// <summary>佈景 id → 控制項 → FocusVisualStyle 關掉之後，佈景自己的範本還看不看得到焦點（量的）。</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, bool>> ThemeFocus => Data.ThemeFocus;

    private static (IReadOnlyList<KnownLibrary> Libraries, IReadOnlyDictionary<string, IReadOnlyDictionary<string, bool>> ThemeFocus, IReadOnlyDictionary<string, string> Requires) Data => _data ??= Load();

    private static (IReadOnlyList<KnownLibrary>, IReadOnlyDictionary<string, IReadOnlyDictionary<string, bool>>, IReadOnlyDictionary<string, string>) Load()
    {
        using var s = typeof(KnownControls).Assembly.GetManifestResourceStream("XamlA11y.Core.known-controls.json")
                      ?? throw new InvalidOperationException("embedded known-controls.json is missing");
        using var doc = JsonDocument.Parse(s);
        var libraries = new List<KnownLibrary>();
        foreach (var l in doc.RootElement.GetProperty("libraries").EnumerateArray())
        {
            string Str(string n) => l.TryGetProperty(n, out var v) ? v.GetString() ?? "" : "";
            List<string> Strings(string n) => l.TryGetProperty(n, out var v) ? [.. v.EnumerateArray().Select(x => x.GetString()!)] : [];
            var controls = l.GetProperty("controls").EnumerateObject()
                .ToDictionary(p => p.Name, p => p.Value.GetProperty("as").GetString()!, StringComparer.Ordinal);
            var nameFrom = l.TryGetProperty("nameFrom", out var nf)
                ? nf.EnumerateObject().ToDictionary(p => p.Name, p => (IReadOnlyList<string>)[.. p.Value.EnumerateArray().Select(x => x.GetString()!)], StringComparer.Ordinal)
                : [];
            libraries.Add(new KnownLibrary(Str("id"), Str("package"), Str("version"), Strings("namespaces"), Strings("assemblies"),
                controls, Str("iconPrefix") is { Length: > 0 } ip ? ip : null, Strings("iconExtensions"), nameFrom,
                l.TryGetProperty("namesNeedVersion", out var nv) && nv.GetBoolean()));
        }
        var focus = doc.RootElement.GetProperty("themeFocus").EnumerateObject().ToDictionary(
            t => t.Name,
            t => (IReadOnlyDictionary<string, bool>)t.Value.EnumerateObject().ToDictionary(c => c.Name, c => c.Value.GetBoolean(), StringComparer.Ordinal),
            StringComparer.Ordinal);
        var requires = doc.RootElement.GetProperty("themeRequires").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);
        return (libraries, focus, requires);
    }

    public static KnownLibrary? LibraryOf(XElement e) => LibraryOf(e.Name.NamespaceName);
    public static KnownLibrary? LibraryOf(string ns) => Markup.IsMarkup(ns) ? null : Libraries.FirstOrDefault(l => l.Owns(ns));
}

/// <summary>控制項怎麼得到 UIA 名稱（docs/WPF實測.md 第 2 節）。</summary>
public enum NameSource
{
    /// <summary>看 Content 的純文字（Button、CheckBox、Label、ListBoxItem…）。</summary>
    Content,
    /// <summary>看 Header 的純文字（MenuItem、TabItem、Expander、TreeViewItem）。</summary>
    Header,
    /// <summary>行內文字（Hyperlink）。</summary>
    Inlines,
    /// <summary>Header，沒有的話是目前顯示的那一邊（<see cref="Wpf.StateToggle"/>）。</summary>
    StateContent,
    /// <summary>沒有純文字這一步（TextBox、ComboBox、Slider…）。</summary>
    NoText,
    /// <summary>TextBlock：自己的文字。</summary>
    Text,
    /// <summary>純文字是空的 FrameworkElement（面板、Border、圖形、Image、AccessText）。</summary>
    Nothing,
    Unknown,
}

public static class Wpf
{
    /// <summary>要有名稱的互動元件。</summary>
    public static readonly HashSet<string> Interactive = new(StringComparer.Ordinal)
    {
        "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "MenuItem", "Hyperlink",
        "TabItem", "Expander", "TreeViewItem", "ListBoxItem", "ListViewItem", "ComboBoxItem", HeaderedToggle, StateToggle,
    };

    /// <summary>名稱看 Header 的開關（MahApps 的 ToggleSwitch；實測）。只在 known-controls.json 裡用。</summary>
    public const string HeaderedToggle = "(headered toggle)";

    /// <summary>
    /// 名稱是 Header 加上目前顯示的那一邊（OffContent／OnContent）的開關（ModernWpf 的 ToggleSwitch；UiaOracle themes 實測）。
    /// 只在 known-controls.json 裡用。跟 <see cref="HeaderedToggle"/> 不一樣的地方：沒有 Header 的時候，顯示的那一邊就是名稱。
    /// </summary>
    public const string StateToggle = "(state toggle)";

    /// <summary>
    /// 名稱看 Header 的輸入框（ModernWpf 的 NumberBox；實測 Header 是名稱、PlaceholderText 不是）。只在 known-controls.json 裡用。
    /// WPF 內建的輸入框沒有一種是這樣（TextBox 沒有 Header），所以另開一種，不借 TextBox。
    /// </summary>
    public const string HeaderedInput = "(headered input)";

    /// <summary>項目容器：沒有文字時 UIA 的名稱是 ToString()（型別名）。</summary>
    public static readonly HashSet<string> Items = new(StringComparer.Ordinal)
    { "TabItem", "TreeViewItem", "ListBoxItem", "ListViewItem", "ComboBoxItem" };

    /// <summary>要有名稱的輸入元件。</summary>
    public static readonly HashSet<string> Inputs = new(StringComparer.Ordinal)
    { "TextBox", "PasswordBox", "RichTextBox", "ComboBox", "Slider", "DatePicker", HeaderedInput };

    /// <summary>要有名稱的清單、表格、樹（Axe-Windows 也報；TabControl、StatusBar 它不報，ItemsControl 多半只是排版）。</summary>
    public static readonly HashSet<string> Lists = new(StringComparer.Ordinal) { "ListBox", "ListView", "TreeView", "DataGrid" };

    /// <summary>跟清單一起看的：沒有名稱 Axe-Windows 會報。Menu 與 ToolBar 只當 info（一個視窗一個主選單，不用名稱也分得出來）。</summary>
    public static readonly HashSet<string> Widgets = new(StringComparer.Ordinal) { "ProgressBar", "Calendar", "Menu", "ToolBar" };

    public static readonly HashSet<string> Buttons = new(StringComparer.Ordinal)
    { "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton" };

    private static readonly HashSet<string> Contents = new(StringComparer.Ordinal)
    {
        "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "Label", "ContentControl", "UserControl",
        "ListBoxItem", "ListViewItem", "ComboBoxItem", "StatusBarItem", "ToolTip", "Frame", "ScrollViewer", "ButtonBase",
        "GridViewColumnHeader", "DataGridColumnHeader", "DataGridRowHeader", "DataGridCell",
    };

    private static readonly HashSet<string> Headers = new(StringComparer.Ordinal)
    { "MenuItem", "TabItem", "Expander", "TreeViewItem", "GroupBox", "HeaderedContentControl", "HeaderedItemsControl", "ToolBar", HeaderedToggle, HeaderedInput };

    private static readonly HashSet<string> NoTexts = new(StringComparer.Ordinal)
    {
        "TextBox", "PasswordBox", "RichTextBox", "ComboBox", "Slider", "DatePicker", "ListBox", "ListView", "TreeView", "DataGrid",
        "Calendar", "ProgressBar", "ItemsControl", "TabControl", "Menu", "ContextMenu", "ScrollBar", "Thumb", "GridSplitter",
        "Separator", "StatusBar", "Control", "DatePickerTextBox", "RangeBase", "InkCanvas", "MediaElement", "WebBrowser", "FlowDocumentScrollViewer",
    };

    /// <summary>沒有純文字的 FrameworkElement。</summary>
    private static readonly HashSet<string> Nothings = new(StringComparer.Ordinal)
    {
        "Grid", "StackPanel", "DockPanel", "WrapPanel", "Canvas", "UniformGrid", "VirtualizingStackPanel", "TabPanel", "ToolBarPanel",
        "Border", "Viewbox", "Decorator", "BulletDecorator", "AdornerDecorator", "Image", "Path", "Rectangle", "Ellipse", "Line", "Polygon", "Polyline",
        "FrameworkElement", "Panel", "Shape", "AccessText", "ContentPresenter", "ItemsPresenter", "Popup", "Glyphs", "Viewport3D", "InkPresenter", "TickBar", "Track", "ScrollContentPresenter",
    };

    public static NameSource NameSourceOf(string control) =>
        control == "TextBlock" ? NameSource.Text
        : control == "Hyperlink" ? NameSource.Inlines
        : Contents.Contains(control) ? NameSource.Content
        : Headers.Contains(control) ? NameSource.Header
        : control == StateToggle ? NameSource.StateContent
        : NoTexts.Contains(control) ? NameSource.NoText
        : Nothings.Contains(control) ? NameSource.Nothing
        : NameSource.Unknown;

    /// <summary>有 AutomationPeer 的（UIA 樹上看得到）。沒有的：面板、Border、圖形、ContentControl、AccessText…（docs/WPF實測.md）。</summary>
    public static bool HasPeer(string control) =>
        control is "Image" or "MediaElement" or "Viewport3D"
        || (!Nothings.Contains(control) && control is not ("ContentControl" or "Control" or "ButtonBase" or "RangeBase" or "Run" or "Span" or "StatusBarItem" or "HeaderedContentControl"));

    /// <summary>WPF 的型別名（樣式的 TargetType 只有名字）：名稱來源認得的，加上幾個不是名稱候選的控制項與基底。</summary>
    public static bool IsKnownType(string name) =>
        NameSourceOf(name) != NameSource.Unknown || name is "DataGridRow" or "Window" or "Page" or "FrameworkElement" or "ItemsPresenter" or "TextElement" or "Inline" or "TabControl";

    /// <summary>內建、不是控制項、會被拿來當按鈕的元素（mouse-only）。</summary>
    public static readonly HashSet<string> NonControls = new(StringComparer.Ordinal)
    {
        "Border", "Grid", "StackPanel", "DockPanel", "WrapPanel", "Canvas", "UniformGrid", "Viewbox", "Decorator",
        "Image", "Path", "Rectangle", "Ellipse", "Line", "Polygon", "Polyline", "TextBlock", "Label", "ContentControl", "ContentPresenter",
        "Run", "Span", "Bold", "Italic", "Underline", "UserControl", "GroupBox", "ItemsControl", "StatusBarItem", "HeaderedContentControl",
        "MediaElement", "AccessText",
    };

    /// <summary>
    /// <see cref="NonControls"/> 裡**預設就進得了 tab 序**的（沒寫 Focusable 也進得去）。
    /// 2026-12-15 拿真的 WPF 視窗逐一量出來的（<c>prototype/UiaOracle/facts/mouse.txt</c> 的 reach 那一組）：
    /// 這三個 tab=1，其餘十四個 tab=0。**不要照型別階層推**（都是 Control 的子類別，
    /// 而 GroupBox、Label、StatusBarItem 一樣是 Control 卻進不去）。
    /// </summary>
    public static readonly HashSet<string> FocusableNonControls = new(StringComparer.Ordinal)
    {
        "ContentControl", "HeaderedContentControl", "ItemsControl",
    };


    /// <summary>文字本身就是圖示的字型：內容是字母也念不出意思。</summary>
    public static bool IsIconFont(string family)
    {
        // 「Segoe UI, Segoe MDL2 Assets」是文字字型加圖示後備：字母用第一個家族畫
        // pack://application:,,,/Fonts/#FontAwesome：那三個逗號不是分隔
        var f = family.Replace("pack://application:,,,", "", StringComparison.OrdinalIgnoreCase).Split(',').FirstOrDefault(x => x.Trim().Length > 0)?.ToLowerInvariant() ?? "";
        return f.Contains("mdl2", StringComparison.Ordinal) || f.Contains("fluent icons", StringComparison.Ordinal) || f.Contains("marlett", StringComparison.Ordinal)
               || f.Contains("webdings", StringComparison.Ordinal) || f.Contains("wingdings", StringComparison.Ordinal) || f.Contains("awesome", StringComparison.Ordinal)
               || f.Contains("material design icons", StringComparison.Ordinal) || f.Contains("material icons", StringComparison.Ordinal) || f.Contains("material symbols", StringComparison.Ordinal)
               || f.Contains("iconfont", StringComparison.Ordinal) || f.Contains("icofont", StringComparison.Ordinal) || f.Contains("icomoon", StringComparison.Ordinal) || f.Contains("ionicons", StringComparison.Ordinal);
    }
}

/// <summary>
/// WinUI 3／UWP 的名稱來源。**每一列都是量出來的**，不是從文件抄的，也不是照 WPF 推的 ——
/// 真的開一個 WinUI 視窗、每個控制項只給內容不給 <c>AutomationProperties.Name</c>、
/// 從外面讀 UIA 樹（<c>prototype/WinUiOracle</c>，40 列凍在 <c>facts/winui-names.txt</c>）。
/// <c>WinUiTableTests</c> 拿那個檔逐列對這張表，所以這兩邊不會漂開。
///
/// ⚠ **跟 WPF 最大的差別：<c>Header</c> 會變成名稱。** WPF 的 TextBox／ComboBox／Slider
///   沒有 Header 這個屬性，名稱只能靠 <c>LabeledBy</c>；WinUI 這些控制項自己有 Header，
///   而且它**就是** UIA 的名稱。照 WPF 那張表判 WinUI，這一整類會被報成「沒有名稱」—— 假紅燈。
/// </summary>
public static class WinUi
{
    /// <summary>看 Content 的純文字（量到的：Button、CheckBox、RadioButton、HyperlinkButton、ToggleButton）。</summary>
    private static readonly HashSet<string> Contents = new(StringComparer.Ordinal)
    { "Button", "CheckBox", "RadioButton", "HyperlinkButton", "ToggleButton", "RepeatButton", "DropDownButton", "SplitButton", "ToggleSplitButton", "ContentControl", "UserControl", "ListViewItem", "ComboBoxItem", "GridViewItem", "TreeViewItem", "MenuFlyoutItem", "NavigationViewItem", "ListBoxItem" };

    /// <summary>
    /// 看 Header 的純文字。⚠ **這一組在 WPF 裡是「沒有純文字這一步」**，是兩個方言最大的分歧。
    /// 量到的：TextBox、ComboBox、ToggleSwitch、Slider、PasswordBox、NumberBox、
    /// CalendarDatePicker、AutoSuggestBox、Expander、RichEditBox。
    /// </summary>
    private static readonly HashSet<string> Headers = new(StringComparer.Ordinal)
    { "TextBox", "ComboBox", "ToggleSwitch", "Slider", "PasswordBox", "NumberBox", "CalendarDatePicker", "AutoSuggestBox", "Expander", "RichEditBox", "DatePicker", "TimePicker", "HeaderedContentControl", "HeaderedItemsControl",
      // ⚠ 第五輪量到的：這兩種不在原本的位置。TabViewItem 看 Header（表上原本放 Contents，
      //   跟 MenuFlyoutItem 同一種放錯）；AppBarToggleButton 跟 AppBarButton 一樣看 Label
      //   （NameSourceOf → Header，再由 HeaderOf 轉成 "Label"）。
      "TabViewItem", "AppBarToggleButton" };

    /// <summary>沒有純文字這一步（清單、容器、進度）。</summary>
    private static readonly HashSet<string> NoTexts = new(StringComparer.Ordinal)
    { "ListView", "GridView", "TreeView", "ItemsControl", "ItemsRepeater", "ListBox", "ProgressBar", "ProgressRing", "ScrollViewer", "Pivot", "NavigationView", "TabView", "CommandBar", "MenuBar", "MenuFlyout", "InfoBar", "ColorPicker", "RatingControl", "Control" };

    /// <summary>沒有純文字的版面元素（跟 WPF 同一批，加上 WinUI 自己的圖示型別）。</summary>
    private static readonly HashSet<string> Nothings = new(StringComparer.Ordinal)
    { "Grid", "StackPanel", "Canvas", "RelativePanel", "VariableSizedWrapGrid", "WrapPanel", "UniformGridLayout", "Border", "Viewbox", "Image", "Path", "Rectangle", "Ellipse", "Line", "Polygon", "Polyline", "Shape", "Panel", "FrameworkElement", "ContentPresenter", "ItemsPresenter", "Popup", "FontIcon", "SymbolIcon", "BitmapIcon", "PathIcon", "ImageIcon", "AnimatedIcon", "IconSourceElement" };

    /// <summary>
    /// 要有名稱的互動元件。⚠ <c>AppBarButton</c> 的名稱來自 <c>Label</c>（量到的），
    /// 不是 Content —— 它在 <see cref="NameSourceOf"/> 裡單獨一條。
    /// </summary>
    public static readonly HashSet<string> Interactive = new(StringComparer.Ordinal)
    { "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "HyperlinkButton", "DropDownButton", "SplitButton", "ToggleSplitButton", "AppBarButton", "AppBarToggleButton", "MenuFlyoutItem", "ToggleMenuFlyoutItem", "NavigationViewItem", "TabViewItem", "ListViewItem", "GridViewItem", "ComboBoxItem", "TreeViewItem", "Expander" };

    /// <summary>要有名稱的輸入元件。</summary>
    public static readonly HashSet<string> Inputs = new(StringComparer.Ordinal)
    { "TextBox", "PasswordBox", "RichEditBox", "ComboBox", "AutoSuggestBox", "NumberBox", "Slider", "ToggleSwitch", "CalendarDatePicker", "DatePicker", "TimePicker" };

    /// <summary>要有名稱的清單與表格。</summary>
    public static readonly HashSet<string> Lists = new(StringComparer.Ordinal)
    { "ListView", "GridView", "TreeView", "ListBox" };

    /// <summary>
    /// 項目容器。⚠ **沒有文字的時候念什麼，這一組裡兩個型別的答案相反**，別再寫概括的那一句：
    ///   ・ListViewItem：名稱是**空的**（量到的：C_ListViewIconOnly 裡只放 FontIcon 的那個項目）
    ///   ・TreeViewItem：名稱是資料物件的 **ToString()**（第七輪五支探針全部量到
    ///     「WinUiOracle.NoToString」），而且它還會往內看一層（見 WinUiNameRule.TreeItem）
    /// 這裡原本寫「沒有文字時名稱是空的（不是 WPF 那樣變成型別名）」，對 TreeViewItem 是假話。
    /// </summary>
    public static readonly HashSet<string> Items = new(StringComparer.Ordinal)
    { "ListViewItem", "GridViewItem", "ComboBoxItem", "TreeViewItem", "NavigationViewItem", "TabViewItem", "MenuFlyoutItem",
      // ⚠ 第五輪量到的（P_ListBoxItem 看 Content）。它原本哪一組都不在 ——
      //   是 WinUiTableTests.Every_measured_name_comes_from_where_the_table_says 抓出來的。
      "ListBoxItem" };

    /// <summary>
    /// 自己就有內建名稱、不給也不算缺（量到的只有 ProgressRing：
    /// UIA 回報 ControlType=ProgressBar、Name="忙碌 "，而且**那是在地化過的**
    /// —— 所以規則不能比對字串內容，只能知道「它有」）。
    /// ⚠ ProgressBar **沒有**內建名稱（同一輪量的），兩個不要一起算。
    /// </summary>
    public static readonly HashSet<string> SelfNaming = new(StringComparer.Ordinal)
    {
        "ProgressRing",
        // ⚠⚠ **第五輪量到的，而且擋下了 32 筆假紅燈。** 什麼都不設的 DatePicker／TimePicker，
        //   UIA 回報的 Name 是「日期選擇器」「時間選擇器」—— 框架自己的在地化字串。
        //   照那張表（這兩種都「看 Header」）判、沒給 Header 的就會被報「沒有名稱」。
        //   ⚠ 實測拿掉這兩個會多出 **6 筆**假紅燈（powertoys 4、autodarkmode 2，每一筆都是
        //   沒給 Header 的裸選取器）。語料上這兩種共 32 處，其餘 26 處有 Header 本來就會過。
        //   **這不是推論，是 P_DatePickerBare／P_TimePickerBare 量到的。**
        "DatePicker", "TimePicker",
    };

    /// <summary>
    /// XAML 的型別名 → UIA 實際回報的 ControlType。⚠ 量出來跟直覺差很多，
    /// 而規則的訊息要講使用者在輔助工具裡會看到的那個字：
    /// ToggleButton／ToggleSwitch／CalendarDatePicker 都是 <c>Button</c>、
    /// HyperlinkButton 是 <c>Hyperlink</c>、NumberBox 是 <c>Spinner</c>、
    /// AutoSuggestBox 與 Expander 是 <c>Group</c>、ProgressRing 是 <c>ProgressBar</c>、
    /// TextBox／PasswordBox／RichEditBox 是 <c>Edit</c>、ListView 是 <c>List</c>。
    /// </summary>
    public static readonly Dictionary<string, string> SpokenAs = new(StringComparer.Ordinal)
    {
        ["ToggleButton"] = "Button",
        ["ToggleSwitch"] = "Button",
        ["CalendarDatePicker"] = "Button",
        ["AppBarButton"] = "Button",
        ["HyperlinkButton"] = "Hyperlink",
        ["NumberBox"] = "Spinner",
        ["AutoSuggestBox"] = "Group",
        ["Expander"] = "Group",
        ["ProgressRing"] = "ProgressBar",
        ["TextBox"] = "Edit",
        ["PasswordBox"] = "Edit",
        ["RichEditBox"] = "Edit",
        ["TextBlock"] = "Text",
        ["RichTextBlock"] = "Text",     // 第九輪（P_KbRichTextBlock）
        ["ScrollViewer"] = "Pane",     // 第九輪
        ["ListView"] = "List",
        ["ListBox"] = "List",
        ["ListViewItem"] = "ListItem",
        // 第五輪量到的（又多五處對不上）
        ["AppBarToggleButton"] = "Button",
        ["RepeatButton"] = "Button",
        ["DropDownButton"] = "Button",
        ["ToggleSplitButton"] = "SplitButton",
        ["DatePicker"] = "Group",
        ["TimePicker"] = "Group",
        ["GridView"] = "List",
        ["GridViewItem"] = "ListItem",
        ["NavigationViewItem"] = "ListItem",
        ["TabViewItem"] = "TabItem",
        ["ListBoxItem"] = "ListItem",
        // 第六輪量到的（P_TplHostNamed）。ContentControl 不是名稱候選，所以這一條不會進訊息，
        // 但它是量到的事實，寫在這裡比在測試裡開一個例外好。
        ["ContentControl"] = "Group",
        // 第七輪量到的：UIA 回報 TreeItem（P_Tvi* 九支全部）
        ["TreeViewItem"] = "TreeItem",
    };

    /// <summary>
    /// ⚠ <c>PlaceholderText</c> 會變成 <c>TextBox</c> 的名稱，但**不會**變成
    /// <c>ComboBox</c> 的（同一輪量的，兩個都只給 PlaceholderText：TextBox 拿到名字、
    /// ComboBox 的名稱是空的）。文件沒寫這件事。所以這是一個**只對一個型別成立**的來源，
    /// 不要擴大套用。
    ///
    /// ⚠ 第十一輪把其他輸入框各量了一支（`P_TsPh*`），**答案又是一半一半**：
    ///   PasswordBox、RichEditBox 的 PlaceholderText 是名稱；AutoSuggestBox、NumberBox、CalendarDatePicker 不是。
    ///   這張表原本只有 TextBox，所以只寫了預留字的 PasswordBox／RichEditBox 會被報「沒有名稱」—— 量到的是有。
    /// ⚠⚠ AutoSuggestBox 的答案在**裡面那一層**：它是一個 Group，Group 自己的名稱是空的（`name|P_TsPhAutoSuggest|Group|-`），
    ///   但鍵盤焦點落在它裡面的文字框，而那個文字框的名稱**就是預留字**（`inner|P_TsPhAutoSuggest|Edit|建議框的預留字`）。
    ///   螢幕閱讀器念的是焦點那一個，所以它算有名稱。只看 Group 那一列的話，powertoys 7 個搜尋框全是假紅燈。
    /// </summary>
    public static bool PlaceholderNames(string control) => control is "TextBox" or "PasswordBox" or "RichEditBox" or "AutoSuggestBox";

    /// <summary>
    /// 沒有 Header 的時候，名稱是**現在這個狀態顯示的那段字**（OnContent／OffContent）的型別。
    /// 第十一輪量的（`P_Ts*`、`P_UidToggleOnOff`）；預設的「開啟／關閉」**不算**（`P_FcToggleSwitch` 量到空的）。
    /// </summary>
    public static bool StateContentNames(string control) => control == "ToggleSwitch";

    /// <summary>
    /// ⚠⚠ **WinUI 的內容命名只有一層深** —— 這是第三輪量出來、而且跟 WPF 反過來的那一條。
    ///
    /// 量到的（2026-12-16，`prototype/WinUiOracle` 第三輪）：
    /// <code>
    /// &lt;Button Content="字"/&gt;                                   → 名稱 = 「字」
    /// &lt;Button&gt;&lt;TextBlock Text="字"/&gt;&lt;/Button&gt;              → 名稱 = 「字」    （直接的單一 TextBlock 可以）
    /// &lt;Button&gt;&lt;TextBlock&gt;&lt;Run/&gt;&lt;Run/&gt;&lt;/TextBlock&gt;&lt;/Button&gt;  → 兩段**直接相接**，沒有分隔字元
    /// &lt;Button&gt;&lt;StackPanel&gt;…兩個 TextBlock…&lt;/StackPanel&gt;&lt;/Button&gt; → 名稱是**空的**
    /// &lt;Button&gt;&lt;Border&gt;&lt;Grid&gt;&lt;TextBlock/&gt;…                   → 名稱是**空的**
    /// &lt;Button&gt;&lt;StackPanel&gt;&lt;FontIcon/&gt;&lt;TextBlock/&gt;…           → 名稱是**空的**
    /// </code>
    ///
    /// WPF 會把巢狀的內容攤平成一串字，**WinUI 不會**：中間一隔了版面元素，名稱就是空的。
    ///
    /// ⚠ 所以「圖示 ＋ 一段字包在 StackPanel 裡」那種按鈕 —— 真實 WinUI 專案裡最常見的那種 ——
    ///   **真的沒有無障礙名稱**。規則報它不是誤報，是對的；而且 WinUI 比 WPF **更需要**這條規則。
    ///   不要因為「看起來明明有字」就把它當成工具判錯。
    /// </summary>
    /// <summary>
    /// ⚠ **真的有探針量過的型別。** 上面那幾組集合是照 WinUI 的文件與型別關係列的，
    /// 比量到的多 —— 35 種會被判定的型別裡，只有 18 種有探針站在後面。
    ///
    /// 沒有這道門的時候，規則會對 `MenuFlyoutItem`、`NavigationViewItem`、`TabViewItem`、
    /// `GridView`… 開火，而那是**沒有實查的判定**（憲法第 3 條）。powertoys 上實測，
    /// 這道門關掉會多報 `<MenuFlyoutItem x:Name="PinMenuItem" Click="Pin_Click" />` 這種 ——
    /// 而 MenuFlyoutItem 的字其實在 `Text`，不在 `Content`，上面那張表根本放錯組。
    ///
    /// ⚠ `ComboBoxItem` **刻意不在這裡**：它不是「還沒量」，是**量過而且量不到** ——
    /// ComboBox 關著的時候一個項目都不會被實體化（坑 105），所以那一列是 `[none]`。
    ///
    /// ⚠ 這份名單由 <c>WinUiTableTests</c> 拿 `MainWindow.xaml` 的探針回推核對：
    /// 往上面幾組加型別卻沒加探針，測試會紅，不會默默開始開火。
    /// </summary>
    /// <summary>
    /// ⚠ **寫了探針、但那個元素根本沒出現在 UIA 樹上的型別。**
    /// 這跟 <see cref="Measured"/> 以外的「還沒量」**不是同一件事**，所以理由也不能共用一句：
    /// 「還沒量」是我沒去量，這一組是**量了，而量到的是「量不到」**。
    ///
    /// <list type="bullet">
    ///   <item><c>ComboBoxItem</c>：ComboBox 關著的時候一個項目都不會被實體化（坑 105）</item>
    ///   <item><c>MenuFlyoutItem</c>／<c>ToggleMenuFlyoutItem</c>：MenuFlyout 關著的時候同理
    ///     —— 而這是語料上第二多的一種（25 ＋ 7 處）</item>
    ///   <item><c>TreeView</c>：只給 RootNodes 的 TreeView **整個都不在樹上**</item>
    /// </list>
    /// ⚠ <c>TreeViewItem</c> **不在這一組**：它連探針都寫不出來（不能直接當 TreeView 的子元素，
    /// XamlCompiler 會失敗），所以它走的是「還沒量」那條。
    /// </summary>
    public static readonly HashSet<string> Unrealizable = new(StringComparer.Ordinal)
    { "ComboBoxItem", "MenuFlyoutItem", "ToggleMenuFlyoutItem", "TreeView" };

    public static readonly HashSet<string> Measured = new(StringComparer.Ordinal)
    {
        "Button", "CheckBox", "RadioButton", "HyperlinkButton", "ToggleButton", "AppBarButton",
        "ComboBox", "TextBox", "PasswordBox", "RichEditBox", "AutoSuggestBox", "NumberBox",
        "Slider", "ToggleSwitch", "CalendarDatePicker", "Expander", "ListView", "ListViewItem",
        // 第五輪（2026-12-17）：那 17 種沒探針的型別，量到了 12 種
        "RepeatButton", "DropDownButton", "SplitButton", "ToggleSplitButton", "AppBarToggleButton",
        "DatePicker", "TimePicker", "ListBox", "GridView", "GridViewItem", "NavigationViewItem",
        "TabViewItem", "ListBoxItem",
            // 第七輪（2026-12-17）：TreeViewItem。它不能直接當 TreeView 的子元素（XamlCompiler 會失敗），
        // 只能寫在 ItemTemplate 裡 —— 語料那 5 處真的都是那樣寫的，所以探針也是那樣寫的。
        "TreeViewItem",
    };

    /// <summary>
    /// **WinUI 預設樣式把哪些型別的大小撐到最小值** —— 第八輪實量（`facts/winui-names.txt` 的
    /// `size|` 那 12 列，每一支探針都寫 `Width="20" Height="20"`，比 24 小、也比每個最小值小）。
    ///
    /// <code>
    /// P_SzButton        20x20     明寫的贏
    /// P_SzToggleButton  20x20     明寫的贏
    /// P_SzRepeatButton  20x20     明寫的贏
    /// P_SzPasswordBox   20x20     明寫的贏   ⚠ 跟 TextBox 不一樣
    /// P_SzComboBox      20x20     明寫的贏   ⚠ 雖然主題裡有 ComboBoxMinHeight／ComboBoxThemeMinWidth
    /// P_SzCheckBox      120x32    兩個方向都被蓋掉
    /// P_SzRadioButton   120x20    ⚠ 只有寬被蓋掉
    /// P_SzTextBox       64x32     兩個方向都被蓋掉
    /// </code>
    ///
    /// ⚠⚠ **這張表是 WPF 沒有的東西**，而且它就是 WPF 那支規則不能直接套過來的原因：
    /// WPF 的 CheckBox／RadioButton／TextBox 一個最小尺寸都沒有，所以
    /// <c>&lt;CheckBox Width="20"/&gt;</c> 在 WPF 上真的是 20 寬、該報；在 WinUI 上排出來是 120 寬，
    /// 照 XAML 寫的數字報就是**假紅燈**，而且剛好只打在這三種上。
    ///
    /// ⚠ 量到的最小值**全部 ≥ 24**，所以後果不是「門檻變嚴」而是「有幾種永遠不可能太小」：
    /// CheckBox 與 TextBox 兩個方向都保證 ≥24、RadioButton 的寬保證 ≥120（高還是可能太小）。
    ///
    /// ⚠ 量的是**預設樣式**。專案如果整個換掉樣式又沒寫 BasedOn，這個下限就不成立（坑 10 的形狀），
    /// 而這支工具分不出來。所以這裡的方向是**照樣套用下限** —— 漏報一筆，不要捏造一筆。
    ///
    /// 回 <c>null</c> = 這一種還沒量過，不是「沒有最小值」。
    /// </summary>
    public static (double? Width, double? Height)? ThemeMinimum(string control) => control switch
    {
        "CheckBox" => (120, 32),
        "RadioButton" => (120, null),
        "TextBox" => (64, 32),
        "Button" or "ToggleButton" or "RepeatButton" or "PasswordBox" or "ComboBox" => (null, null),
        _ => null,
    };

    /// <summary>`ThemeMinimum` 量過的那幾種 —— target-size 的候選就是這個集合。</summary>
    public static readonly HashSet<string> SizeMeasured = new(StringComparer.Ordinal)
    {
        "Button", "ToggleButton", "RepeatButton", "PasswordBox", "ComboBox",
        "CheckBox", "RadioButton", "TextBox",
    };

    // ══ 第十三輪：系統樣式（facts/winui-names.txt 的 sys| 列）══════════════════════════
    /// <summary>
    /// 專案沒有定義、由 WinUI 自己的 generic.xaml 給的具名樣式（<c>Style="{ThemeResource AccentButtonStyle}"</c>）。
    /// 以前一律「樣式在專案外，讀不準」，而語料上光 AccentButtonStyle 就 68 處。
    ///
    /// 量法：<c>P_Sys*</c> 探針套上樣式，在 App **裡面**讀屬性的實際值與範本畫出來的每一段字（<c>sys|</c> 列），
    /// 焦點框另外用像素量（<c>focus|P_FcAccent</c>、<c>focus|P_FcDefaultStyle</c>）。量到的：
    /// <list type="bullet">
    /// <item>停得到 Tab、系統焦點框開著、看得見、外圈粗細 2 —— 全部是預設值，這幾份樣式沒有改。</item>
    /// <item>**範本換了，但畫出來的字就是 Content**（<see cref="SystemTemplate"/>）。所以「範本換了就不比畫面的字」那道門不該擋它們。</item>
    /// <item><c>AlternateCloseButtonStyle</c>、<c>NavigationViewPaneSearchButtonStyle</c> 自己給了 Content（一個圖示字元）。</item>
    /// </list>
    /// ⚠ <c>TabViewCloseButtonStyle</c> 量不了：放在 TabView 外面視窗一開就崩潰（它的資源只在 TabView 裡），所以不在表上。
    /// ⚠ 量的是 WindowsAppSDK 1.7 的 WinUI 3。UWP（Windows.UI.Xaml 或 WinUI 2）那份同名樣式沒量過 —— 跟 Uno 那個但書同一類。
    /// ⚠ 表上只有語料用得到、而且量過的鍵；不在表上的照舊讀不準。
    /// </summary>
    public sealed record SystemStyle(string Target, string? Content);

    public static readonly Dictionary<string, SystemStyle> SystemStyles = new(StringComparer.Ordinal)
    {
        ["AccentButtonStyle"] = new("Button", null),
        ["DefaultButtonStyle"] = new("Button", null),
        ["ButtonRevealStyle"] = new("Button", null),
        ["AlternateCloseButtonStyle"] = new("Button", "\uE711"),
        ["NavigationViewPaneSearchButtonStyle"] = new("Button", "\uE721"),
        ["DefaultListViewItemStyle"] = new("ListViewItem", null),
    };

    /// <summary>系統樣式的 Template：換了，但畫出來的字就是 Content（量到的）。</summary>
    public const string SystemTemplate = "{system template that draws Content as is}";

    /// <summary>
    /// 系統樣式上量過「沒改」的屬性。⚠ 不在這裡的一律讀不準 —— 「沒量過」不能變成「沒設」。
    /// </summary>
    public static readonly HashSet<string> SystemStyleDefaults = new(StringComparer.Ordinal)
    {
        "IsTabStop", "UseSystemFocusVisuals", "Visibility", "FocusVisualPrimaryThickness", "FocusVisualPrimaryBrush", "ContentTemplate",
    };

    // ══ 第九輪：鍵盤（facts/winui-names.txt 的 tab| 與 act| 列）══════════════════════
    // 量法：App 自己從 KbStart 真的按 Tab（keybd_event，每一下之前都確認自己是前景視窗），
    // 記下焦點落在哪；再把焦點放到掛了滑鼠處理器的探針上按 Enter 與空白鍵，數處理器跑了幾次。
    // ⚠ 原本還想用 FocusManager.TryMoveFocus 走一遍當對照，WinUI 桌面版兩個多載都丟例外（實測），
    //   所以只有真按 Tab 這一份 —— 而那本來就是比較強的那一份。
    // ⚠ WinUiTableTests 從 MainWindow.xaml 的 P_Kb<型別> 探針回推、逐列對這幾張表，表跟真值不會漂開。

    /// <summary>
    /// 什麼都不設、**真的按 Tab 停得到**的型別。
    /// ⚠ <c>ContentControl</c> 與專案自己的 <c>Control</c> 子類別也在這裡（它們同時不在 UIA 樹上，見 <see cref="SilentStops"/>）。
    /// ⚠ <c>UserControl</c> **不在**：預設停不到，明寫 <c>IsTabStop="True"</c> 才停（P_KbUserControlTab）。這跟 WPF 不一樣。
    /// </summary>
    public static readonly HashSet<string> TabStops = new(StringComparer.Ordinal)
    {
        "Button", "HyperlinkButton", "CheckBox", "ToggleSwitch", "TextBox", "ComboBox", "ContentControl",
        "ToggleButton", "RadioButton", "Slider", "PasswordBox", "RepeatButton", "AppBarButton", "Control",
    };

    /// <summary>
    /// 什麼都不設、**真的按 Tab 停不到**的型別。除了 <c>UserControl</c> 與 <c>ScrollViewer</c>，
    /// 其餘都不是 <c>Control</c>（WinUI 上它們連 IsTabStop 這個屬性都沒有）。
    /// ⚠ <c>TextBlock</c> 連 <c>IsTextSelectionEnabled="True"</c> 都停不到（P_KbTextBlockSelectable）；
    ///   文字裡的 <c>Hyperlink</c> 停得到（P_KbHyperlink），但那是 Hyperlink 自己，不是 TextBlock。
    /// </summary>
    public static readonly HashSet<string> NotTabStops = new(StringComparer.Ordinal)
    {
        "UserControl", "ScrollViewer", "ContentPresenter", "Border", "Grid", "StackPanel", "Canvas", "RelativePanel",
        "Rectangle", "Ellipse", "Image", "FontIcon", "TextBlock", "RichTextBlock", "Viewbox",
    };

    /// <summary><c>IsTabStop="False"</c> 量過、真的讓 Tab 跳過它的型別（P_KbNoTab&lt;型別&gt; 與 P_KbButtonNoTab）。
    /// not-in-tab-order 的候選就是這個集合。</summary>
    public static readonly HashSet<string> TabStopFalseMeasured = new(StringComparer.Ordinal)
    {
        "Button", "CheckBox", "RadioButton", "ToggleButton", "ToggleSwitch", "HyperlinkButton",
        "TextBox", "PasswordBox", "ComboBox", "Slider",
    };

    /// <summary>
    /// **停得到、卻不在 UIA 樹上**的型別 —— 螢幕閱讀器停在那裡什麼都不念（silent-tab-stop）。
    /// <c>ContentControl</c> 與 <c>Control</c> 預設就停得到；<c>UserControl</c> 要明寫 IsTabStop="True"。
    /// 三種都量到 <c>peer|…|absent</c>。
    /// ⚠⚠ **明寫 <c>AutomationProperties.Name</c> 就會進樹**（P_KbNamedContentControl 量到 Group，名稱照寫）——
    ///   **跟 WPF 相反**（WPF 那邊 Name 沒用，SilentRule 的訊息還特別講「its AutomationProperties.Name is not used」）。
    ///   所以 WinUI 上寫了 Name 的不是候選，修法也是寫 Name。
    /// </summary>
    public static readonly HashSet<string> SilentStops = new(StringComparer.Ordinal) { "ContentControl", "Control", "UserControl" };

    /// <summary>
    /// 停到了按 Enter、空白鍵，<c>Tapped</c>／<c>PointerPressed</c> **都不會跑**（act| 那幾列全是 0）。
    /// 正向對照是同一輪的 <c>Button</c>：兩個鍵都讓 Click 計到 1、Tapped 一樣是 0 —— 所以按鍵真的到了，
    /// 而 Tapped 本來就不是鍵盤會觸發的事件。mouse-only 那句「只拿得到焦點、按不下去」就是靠這幾列。
    /// </summary>
    public static readonly HashSet<string> KeysDoNotTap = new(StringComparer.Ordinal) { "ContentControl", "UserControl", "Control" };

    /// <summary>不進 Tab 也按得到的兩條路（act|P_KbAccessKey|alt-q|click=1、act|P_KbAccel|ctrl-j|click=1）：
    /// 存取鍵（先按 Alt 再按字母）與 KeyboardAccelerator。not-in-tab-order 遇到這兩種算通過。</summary>
    public const string OtherKeyboardEntries = "AccessKey | KeyboardAccelerators";

    // ── 第十輪：焦點看得見嗎（focus 那一組）── facts/winui-names.txt 的 focus| 列 ──
    //   拍探針自己那一格，焦點在旁邊／焦點在它身上兩張，數變了幾個像素。量到的全是 0 或 293 以上。

    /// <summary>
    /// 關掉系統焦點框（<c>UseSystemFocusVisuals="False"</c>）就**一個像素都不變**的型別：它們的範本自己不畫焦點。
    /// ⚠ 換掉範本**不會**讓系統焦點框消失（P_FcButtonTemplate／KeyedStyle／ToggleImplicit 都看得見）——
    ///   那是 WPF 的直覺（FocusVisualStyle 跟著範本走），WinUI 的焦點框是框架在控制項外面另外畫的。
    /// </summary>
    public static readonly HashSet<string> FocusOffHides = new(StringComparer.Ordinal)
    { "Button", "CheckBox", "Slider", "ToggleSwitch", "AppBarButton", "HyperlinkButton", "RadioButton", "RepeatButton" };

    /// <summary>關掉系統焦點框**照樣看得見**的型別：範本自己有焦點的樣子（框線變色、下拉框反白）。</summary>
    public static readonly HashSet<string> FocusOwnLook = new(StringComparer.Ordinal) { "ComboBox", "TextBox", "PasswordBox" };

    /// <summary>
    /// 外圈（<c>FocusVisualPrimaryBrush</c> 透明、或 <c>FocusVisualPrimaryThickness</c> 是 0）沒了就看不見的型別。
    /// ⚠ 只動內圈（Secondary）**照樣看得見**，深淺兩種主題都量過（P_FcLight／Dark*SecondaryClear）——
    ///   內圈是跟外圈搭配的那一圈，單獨留下來時跟背景同色。
    /// </summary>
    public static readonly HashSet<string> FocusRingMeasured = new(StringComparer.Ordinal)
    { "Button", "CheckBox", "Slider", "ToggleSwitch", "RadioButton" };

    /// <summary>
    /// 拿系統主題的資源當 <c>UseSystemFocusVisuals</c> 的值：語料上幾乎全是這兩種寫法（抄系統樣式抄來的），
    /// 不認得的話每一個都變成「讀不出來」—— 第一版語料上 powertoys 因此多了 244 筆、焦點那一組的可解析率掉一截。
    /// ⚠ 兩個都**量過**，不是只讀 generic.xaml（坑 124）：P_FcButtonSysResource 看得見，
    ///   P_FcButtonRevealResource、P_FcCheckBoxRevealResource 看不見 —— **Reveal 那一個是 False，等於把焦點框關掉**。
    /// 專案自己定義了同名的鍵就不是系統的值，照舊讀不出來。
    /// </summary>
    public static readonly Dictionary<string, string> FocusSystemResources = new(StringComparer.Ordinal)
    {
        ["UseSystemFocusVisuals"] = "True",
        ["IsApplicationFocusVisualKindReveal"] = "False",
    };

    public const int ContentNameDepth = 1;

    /// <summary>
    /// UIA 樹上**根本沒有節點**的型別（WPF 那張 <c>Wpf.HasPeer</c> 的 WinUI 版）。
    /// 第三輪實際量的：每一個都在 XAML 裡給了 x:Name（WinUI 預設把它當 AutomationId）
    /// 與看得見的尺寸，然後數它在不在樹上 —— 53 個探針裡這 7 個不在。
    ///
    /// ⚠ 沒有節點的元素，就算規則判出它缺名稱，使用者的輔助工具也永遠看不到它 —— 那是誤報。
    /// ⚠ <c>FontIcon</c> 與 <c>PathIcon</c> 沒有節點，配上上面那條「只有一層深」，
    ///   就解釋了為什麼只放圖示的按鈕量到的名稱是空的。
    /// ⚠ 「不在樹上」還有第二種原因：沒被實體化、被收合、尺寸是零。加新探針不給尺寸的話，
    ///   量到的是自己的版面，不是 WinUI。
    /// </summary>
    public static readonly HashSet<string> NoPeer = new(StringComparer.Ordinal)
    { "Border", "Grid", "StackPanel", "Viewbox", "Rectangle", "FontIcon", "PathIcon" };

    /// <summary>
    /// ⚠ <c>AutomationProperties.Name=""</c>（空字串）**會被當成沒設**，名稱退回內容；
    /// 而 <c>Name=" "</c>（一個空白）**算數**，名稱就真的是那一個空白（U+0020）。
    ///
    /// 第三輪量到的，對照組是同樣內容但完全不寫 Name 的那個探針：
    /// <code>
    /// &lt;Button Content="內容"/&gt;                        → 「內容」
    /// &lt;Button AutomationProperties.Name="" Content="內容"/&gt;  → 「內容」  （空字串被忽略）
    /// &lt;Button AutomationProperties.Name=" " Content="內容"/&gt; → 「 」     （空白算數）
    /// </code>
    ///
    /// ⚠ 所以**只檢查「Name 這個屬性有沒有寫」的規則會漏掉空白那一種** ——
    ///   寫了，而且螢幕閱讀器念出來什麼都沒有。這是靜態分析抓得到、也該抓的。
    /// </summary>
    public static bool NameAttributeCounts(string? value) => value is { Length: > 0 };

    /// <summary>
    /// 綁 <c>ItemsSource</c> 的項目，名稱從哪裡來（第三輪量到的，四種都量）：
    /// <code>
    /// List&lt;string&gt;                    → 字串本身
    /// 有覆寫 ToString 的物件             → ToString() 的結果
    /// **沒有**覆寫 ToString 的物件       → **型別的完整名稱**（量到的是 "WinUiOracle.NoToString"）
    /// DisplayMemberPath="Label"        → 那個成員的值
    /// </code>
    /// ⚠ 第三種跟 WPF 一樣，而且那個名稱對使用者毫無意義 —— 螢幕閱讀器會把命名空間念出來。
    /// ⚠ 這幾條是**執行期**的事，靜態分析看不到 ItemsSource 綁的是什麼型別，
    ///   所以這組量測目前只能告訴規則「這裡不要宣稱什麼」，不是拿來判的。
    /// </summary>
    public const string ItemsSourceMeasured = "strings | ToString() | full type name | DisplayMemberPath";

    public static NameSource NameSourceOf(string control) =>
        control == "TextBlock" ? NameSource.Text
        // AppBarButton 的字在 Label，不在 Content（量到的）
        : control is "AppBarButton" or "AppBarToggleButton" ? NameSource.Header
        : Contents.Contains(control) ? NameSource.Content
        : Headers.Contains(control) ? NameSource.Header
        : NoTexts.Contains(control) ? NameSource.NoText
        : Nothings.Contains(control) ? NameSource.Nothing
        : NameSource.Unknown;
}

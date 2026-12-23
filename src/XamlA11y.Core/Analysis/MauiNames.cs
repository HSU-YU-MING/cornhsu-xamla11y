using System.Xml.Linq;

namespace XamlA11y.Core.Analysis;

/// <summary>.NET MAUI 的控制項，名稱從哪一個屬性來（Windows 上量的）。</summary>
public enum MauiSource
{
    /// <summary>Button：<c>Text</c>（只有 <c>ImageSource</c> 的沒有名稱）。</summary>
    Text,
    /// <summary>Entry、Editor、SearchBar：<c>Placeholder</c>（<c>Text</c> 不是名稱）。</summary>
    Placeholder,
    /// <summary>Picker：<c>Title</c>（選了哪一項不是名稱）。</summary>
    Title,
    /// <summary>RadioButton：字串的 <c>Content</c>，或內容是一個 Label。</summary>
    Content,
    /// <summary>沒有自己的字可以給（CheckBox、Switch、Slider、ImageButton、DatePicker）：只有 <c>SemanticProperties.Description</c>。</summary>
    NoText,
    /// <summary>框架自己給名稱（TimePicker：「時間選擇器」，在地化字串）。</summary>
    SelfNaming,
    /// <summary>Stepper：它自己不在 UIA 樹上，焦點停的兩顆鈕叫「-」與「+」。</summary>
    Stepper,
    /// <summary>清單（CollectionView、CarouselView、ListView）：容器自己只有 <c>SemanticProperties.Description</c>。</summary>
    List,
    /// <summary>
    /// 工具列與選單的項目（ToolbarItem、MenuFlyoutItem、MenuFlyoutSubItem、MenuBarItem）：**只有 <c>Text</c>**。
    /// <c>SemanticProperties.Description</c> 在這幾種上**也不算**（P_TbIconDesc、P_TbTextDesc、選單的「被蓋的」那幾列），
    /// <c>AutomationProperties.Name</c>、<c>ToolTipProperties.Text</c> 也不算；只有圖示的沒有名稱。
    /// </summary>
    TextOnly,
    /// <summary>TableView：沒有 Description 時念 <see cref="MauiNames.TableTypeName"/>（<c>TableRoot</c> 的 Title 不算）。</summary>
    Table,
    /// <summary>EntryCell：裡面那個輸入框念 <c>Microsoft.Maui.Controls.EntryCell</c>，Label 與 Placeholder 都不是名稱。</summary>
    CellTypeName,
}

/// <summary>
/// **.NET MAUI 在 Windows 上，哪個屬性變成 UI Automation 的名稱。** 每一列都來自
/// <c>prototype/MauiOracle</c>（MAUI 10.0.130、Windows App SDK 1.8，真的開一個 WinUI 3 視窗從外面讀 UIA），
/// 凍在 <c>facts/maui-names.txt</c>；<c>MauiNameTests</c> 把每一支探針原樣交給規則對答案。
///
/// ⚠ **只量了 Windows。** MAUI 在 Android（TalkBack）、iOS／Mac Catalyst（VoiceOver）走的是別的 handler，
/// 這台機器量不了 —— 跟 Uno 那個但書同一類。訊息與文件一律講「on Windows」。
///
/// ⚠ 跟 WPF、WinUI、Avalonia 都不一樣的幾件（所以不要拿那三張表推）：
/// - <c>SemanticProperties.Description</c> 蓋過一切；寫 <c>""</c> 等於沒寫，寫一個空白算數（名稱就是那個空白）。
/// - **舊的 <c>AutomationProperties.Name</c>／<c>LabeledBy</c>／<c>HelpText</c> 在 Windows 上什麼都不做**（量到空的）。
/// - <c>ToolTipProperties.Text</c> 不是名稱、連 HelpText 都不是；<c>SemanticProperties.Hint</c> 只進 HelpText。
/// - 用 ItemTemplate 的 CollectionView／CarouselView，每一個項目念的是型別名
///   <c>Microsoft.Maui.Controls.Platform.ItemTemplateContext</c>，除非範本**最外層**有 Description。
/// </summary>
public static class MauiNames
{
    public const string Namespace = "http://schemas.microsoft.com/dotnet/2021/maui";
    public const string XamlNamespace = "http://schemas.microsoft.com/winfx/2009/xaml";
    public static readonly XNamespace Ns = Namespace;

    /// <summary>項目範本最外層沒有 Description 時，項目念的那個型別名（量到的原字串）。</summary>
    public const string ItemTypeName = "Microsoft.Maui.Controls.Platform.ItemTemplateContext";
    /// <summary>Shell 側邊選單裡沒有字的項目念的型別名（facts/maui-shell.txt 的 shell|locked[3]）。</summary>
    public const string ShellItemTypeName = "Microsoft.Maui.Controls.Platform.ShellFlyoutItemView";

    /// <summary>Shell 自己寫了 <c>FlyoutBehavior="Disabled"</c>（字面值）：沒有側邊選單，項目一個都不在樹上（shell|disabled[count]|0 items）。</summary>
    public static bool FlyoutDisabled(XElement shell) =>
        ((string?)shell.Attribute("FlyoutBehavior") ?? (string?)shell.Attribute("Shell.FlyoutBehavior"))?.Trim()
            .Equals("Disabled", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>TableView 沒有 Description 時，清單念的那個型別名（C_Table、C_TableTitle）。</summary>
    public const string TableTypeName = "Microsoft.Maui.Controls.TableRoot";

    /// <summary>TableView 的格子念的是格子自己的完整型別名（這個前綴加型別），不管寫了什麼（item|C_Table）。</summary>
    public const string CellTypePrefix = "Microsoft.Maui.Controls.";

    /// <summary>TableView 裡量過的格子：每一種都念自己的型別名（Text、Detail、Description 都不算）。</summary>
    public static readonly IReadOnlySet<string> Cells = new HashSet<string>(StringComparer.Ordinal)
        { "TextCell", "ImageCell", "SwitchCell", "EntryCell", "ViewCell" };

    public static readonly IReadOnlyDictionary<string, MauiSource> Sources = new Dictionary<string, MauiSource>(StringComparer.Ordinal)
    {
        ["Button"] = MauiSource.Text,
        ["ImageButton"] = MauiSource.NoText,
        ["CheckBox"] = MauiSource.NoText,
        ["Switch"] = MauiSource.NoText,
        ["Slider"] = MauiSource.NoText,
        ["DatePicker"] = MauiSource.NoText,
        ["TimePicker"] = MauiSource.SelfNaming,
        ["Stepper"] = MauiSource.Stepper,
        ["RadioButton"] = MauiSource.Content,
        ["Entry"] = MauiSource.Placeholder,
        ["Editor"] = MauiSource.Placeholder,
        ["SearchBar"] = MauiSource.Placeholder,
        ["Picker"] = MauiSource.Title,
        ["CollectionView"] = MauiSource.List,
        ["CarouselView"] = MauiSource.List,
        ["ListView"] = MauiSource.List,
        ["TableView"] = MauiSource.Table,
        ["ToolbarItem"] = MauiSource.TextOnly,
        ["MenuFlyoutItem"] = MauiSource.TextOnly,
        ["MenuFlyoutSubItem"] = MauiSource.TextOnly,
        ["MenuBarItem"] = MauiSource.TextOnly,
        // ListView 格子的 ContextActions（2026-12-23 量的，menu|cell）：右鍵時現做一個 MenuFlyout，每一項只綁 Text。
        // ⚠ 只有寫在 *.ContextActions 底下的與 Shell 側邊選單裡的照這一格判（Shell 那一種沒字的念型別名，規則另外走一條）；其餘擋著。
        ["MenuItem"] = MauiSource.TextOnly,
        ["EntryCell"] = MauiSource.CellTypeName,
    };

    // ── 四組（照 WPF、WinUI、Avalonia 那四組的範圍）──
    public static readonly IReadOnlySet<string> Interactive = new HashSet<string>(StringComparer.Ordinal)
        { "Button", "ImageButton", "CheckBox", "Switch", "Slider", "DatePicker", "TimePicker", "Stepper", "RadioButton",
          "ToolbarItem", "MenuFlyoutItem", "MenuFlyoutSubItem", "MenuBarItem", "MenuItem" };
    public static readonly IReadOnlySet<string> Inputs = new HashSet<string>(StringComparer.Ordinal)
        { "Entry", "Editor", "SearchBar", "Picker", "EntryCell" };
    public static readonly IReadOnlySet<string> Lists = new HashSet<string>(StringComparer.Ordinal)
        { "CollectionView", "CarouselView", "ListView", "TableView" };
    /// <summary>項目由 ItemTemplate 畫的清單（ListView 的項目念資料自己，不在這裡）。</summary>
    public static readonly IReadOnlySet<string> TemplatedItems = new HashSet<string>(StringComparer.Ordinal)
        { "CollectionView", "CarouselView" };

    /// <summary>
    /// 需要名稱、而**沒有探針量過**的型別：一律擋著。
    /// 目前是空的：最後一種 MenuItem（ListView 格子的 ContextActions）2026-12-23 量掉了（<c>menu|cell</c>）。
    /// 留著這一格是安全網：表上加了型別卻還沒有探針的，放這裡就會擋著，不會照表判。
    /// ⚠ 第二輪（2026-12-22）量掉了其餘九種：工具列、選單、TableView 與格子接上判定；SwipeItem 量到上不了樹
    ///   （<see cref="Unrealizable"/>）；IndicatorView 沒有 Description 時整個不在樹上，不是候選。
    /// </summary>
    public static readonly IReadOnlySet<string> Unmeasured = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// **量了，而量到的是上不了 UIA 樹**：SwipeView 叫 <c>Open</c> 之後，SwipeItem 與 SwipeItemView 還是一個節點都沒有
    /// （peer|P_SwText…absent）。跟「還沒量」講不同的話（WinUI 的 <c>WinUi.Unrealizable</c> 同一類）。
    /// </summary>
    public static readonly IReadOnlySet<string> Unrealizable = new HashSet<string>(StringComparer.Ordinal) { "SwipeItem", "SwipeItemView" };

    /// <summary>項目範本的最外層是這幾種、而且沒有 Description → 項目念型別名（每一種都量過）。</summary>
    public static readonly IReadOnlySet<string> TypeNameRoots = new HashSet<string>(StringComparer.Ordinal)
        { "Grid", "StackLayout", "VerticalStackLayout", "HorizontalStackLayout", "Border", "Frame", "ContentView", "Label", "Image", "Button",
          "Entry", "Rectangle", "FlexLayout", "AbsoluteLayout", "ScrollView" };

    /// <summary>
    /// 項目範本的最外層是這幾種時，項目念的是**資料自己**（ToString）—— 跟其他最外層相反（C_RootSwipe）。
    /// 資料是什麼 XAML 看不出來。
    /// </summary>
    public static readonly IReadOnlySet<string> DataRoots = new HashSet<string>(StringComparer.Ordinal) { "SwipeView" };

    /// <summary>
    /// 專案的樣式設了這幾個屬性的話，名稱可能跟 XAML 上看到的不一樣（字、預留字、標題、內容、範本、描述、在不在樹上）。
    /// </summary>
    public static readonly IReadOnlySet<string> NameProperties = new HashSet<string>(StringComparer.Ordinal)
    {
        "Text", "ImageSource", "Placeholder", "Title", "Content", "ControlTemplate", "ItemTemplate",
        "SemanticProperties.Description", "AutomationProperties.IsInAccessibleTree",
    };

    /// <summary><c>SemanticProperties.Description</c> 算不算寫了：空字串不算（P_ButtonDescEmpty），一個空白算（P_ButtonDescSpace）。</summary>
    public static bool DescriptionCounts(string? value) => !string.IsNullOrEmpty(value);

    // ── 名稱以外那七組（MauiOracle 的 Measure.xaml，facts/maui-measure.txt，只量了 Windows）──

    /// <summary>
    /// target-size 的候選（每一種都量過 <c>Sz_</c>／<c>SzMin_</c>／<c>SzGrid_</c>／<c>SzBare_</c> 四支）。
    /// Slider 不在這裡：跟 WPF、WinUI、Avalonia 一樣只當鄰居（拖的是滑桿上的那一顆，不是整條）。
    /// </summary>
    public static readonly IReadOnlySet<string> SizeTargets = new HashSet<string>(StringComparer.Ordinal)
        { "Button", "ImageButton", "CheckBox", "RadioButton", "Switch", "Entry", "Editor", "Picker", "DatePicker", "TimePicker", "SearchBar", "Stepper" };

    /// <summary>
    /// 明寫 <c>WidthRequest="20" HeightRequest="20"</c> 之後，Windows 的預設樣式把它撐到多大（size|Sz_*）：
    /// CheckBox 120×32、RadioButton 寬 120、Entry／Editor 64×32（底下是 WinUI 的 CheckBox、RadioButton、TextBox，跟 WinUI 那張同一組數字）。
    /// 其餘（含 Picker、DatePicker、SearchBar、Switch、Stepper）明寫的 20 贏。
    /// ⚠ 專案寫了 <c>MinimumWidthRequest</c>／<c>MinimumHeightRequest</c> 就沒有下限：SzMin_* 全部是 32×26（本地值贏過樣式的 Setter）。
    /// </summary>
    public static (double? Width, double? Height)? ThemeMinimum(string control) => control switch
    {
        "CheckBox" => (120, 32),
        "RadioButton" => (120, null),
        "Entry" or "Editor" => (64, 32),
        _ => null,
    };

    /// <summary>真的按 Tab 停得到的（tab|NNN 那幾列）。停在它們裡面的（TimePicker、SearchBar、Stepper 的兩顆鈕）也算。</summary>
    public static readonly IReadOnlySet<string> TabStops = new HashSet<string>(StringComparer.Ordinal)
        { "Button", "ImageButton", "CheckBox", "RadioButton", "Switch", "Entry", "Editor", "Picker", "DatePicker", "TimePicker", "SearchBar", "Slider", "Stepper" };

    /// <summary>
    /// 掛了 TapGestureRecognizer（或 PointerGestureRecognizer）、**真的按 Tab 停不到**的（act|Kb_Tap* 都是 not-a-control 或 not-focused，
    /// tab| 那一串裡一個都沒有）。MAUI 10 沒有 <c>IsTabStop</c>／<c>TabIndex</c>，所以 XAML 裡沒有辦法讓它們停。
    /// </summary>
    public static readonly IReadOnlySet<string> NotTabStops = new HashSet<string>(StringComparer.Ordinal)
        { "Label", "Span", "Image", "Border", "Frame", "BoxView", "ContentView", "Grid", "VerticalStackLayout", "HorizontalStackLayout",
          "StackLayout", "AbsoluteLayout", "FlexLayout", "ScrollView", "SwipeView", "Rectangle", "Ellipse", "GraphicsView" };

    /// <summary>
    /// 專案自己的類別沿 C# 基底走到這幾種就停（<see cref="NotTabStops"/> 加 <see cref="TabStops"/>，再加範本型的 TemplatedView／ContentPage 不算）。
    /// </summary>
    public static bool KeyboardKnown(string control) => NotTabStops.Contains(control) || TabStops.Contains(control);
}

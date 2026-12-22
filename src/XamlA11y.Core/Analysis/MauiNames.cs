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
    };

    // ── 四組（照 WPF、WinUI、Avalonia 那四組的範圍）──
    public static readonly IReadOnlySet<string> Interactive = new HashSet<string>(StringComparer.Ordinal)
        { "Button", "ImageButton", "CheckBox", "Switch", "Slider", "DatePicker", "TimePicker", "Stepper", "RadioButton" };
    public static readonly IReadOnlySet<string> Inputs = new HashSet<string>(StringComparer.Ordinal)
        { "Entry", "Editor", "SearchBar", "Picker" };
    public static readonly IReadOnlySet<string> Lists = new HashSet<string>(StringComparer.Ordinal)
        { "CollectionView", "CarouselView", "ListView" };
    /// <summary>項目由 ItemTemplate 畫的清單（ListView 的項目念資料自己，不在這裡）。</summary>
    public static readonly IReadOnlySet<string> TemplatedItems = new HashSet<string>(StringComparer.Ordinal)
        { "CollectionView", "CarouselView" };

    /// <summary>
    /// 需要名稱、而**沒有探針量過**的型別：一律擋著。
    /// 選單與工具列的項目（ToolbarItem、MenuItem、MenuFlyoutItem）不在一般的頁面上，放不進那個視窗；
    /// TableView 的儲存格、SwipeItem 要先滑開才實體化 —— 跟 WinUI 的 MenuFlyoutItem 同一類，還沒量。
    /// </summary>
    public static readonly IReadOnlySet<string> Unmeasured = new HashSet<string>(StringComparer.Ordinal)
        { "ToolbarItem", "MenuItem", "MenuFlyoutItem", "MenuFlyoutSubItem", "SwipeItem", "SwipeItemView", "SwitchCell", "EntryCell", "TableView", "IndicatorView" };

    /// <summary>項目範本的最外層是這幾種、而且沒有 Description → 項目念型別名（每一種都量過）。</summary>
    public static readonly IReadOnlySet<string> TypeNameRoots = new HashSet<string>(StringComparer.Ordinal)
        { "Grid", "StackLayout", "VerticalStackLayout", "HorizontalStackLayout", "Border", "Frame", "ContentView", "Label", "Image", "Button" };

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
}

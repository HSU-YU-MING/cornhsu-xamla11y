using System.Runtime.CompilerServices;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// **Avalonia 的檔上，哪幾組檢查真的跑過。** 給 `Trust` 與報告算「N 組跑了、M 組沒跑」用。
/// ⚠ 只有量過的那幾組：名稱四組靠 <c>prototype/AvaloniaOracle/facts/avalonia-names.txt</c>，target-size 靠
/// <c>facts/avalonia-sizes.txt</c>（第三輪，FluentTheme 的最小尺寸）。
/// 其餘幾組（鍵盤、焦點、畫面的字）在 Avalonia 上一條都沒量過，**不要為了讓那道門不開火往這裡加**。
/// </summary>
public static class AvaloniaRules
{
    public static readonly string[] Ran = [.. WinUiNameRule.Reports, Checks.TargetSize, Checks.VisibleText, Checks.SameNames, Checks.Mouse, Checks.TabOrder, Checks.SilentStops, Checks.Focus];
}

/// <summary>
/// Avalonia 的名稱規則。每一條都對應 <see cref="AvaloniaNames"/> 那張量到的表；沒量過的一律 <c>Blocked</c>。
///
/// ⚠ 量的是 FluentTheme 底下、headless 平台上 <c>ControlAutomationPeer</c> 交出去的名稱。
/// 名稱是從**畫出來的視覺樹**找第一段字，所以換掉範本、換掉主題、樣式改了內容，答案都可能不同 ——
/// 那幾種一律擋著（下面的 Theme／Style 兩道門），不要拿 FluentTheme 的答案推。
/// </summary>
internal static class AvaloniaNameRule
{
    private static readonly XNamespace Ava = AvaloniaNames.Namespace;

    // ── 擋著的理由（每一句都要在 Zh.Reasons 裡有對應，AvaloniaNameTests 從原始碼抽出來查）──
    private const string ForeignHint = "a control from another namespace that shares an Avalonia control's name; not measured";
    private const string TemplatePartHint = "a part of a control template or a style; not measured on Avalonia";
    private const string AccessibilityViewHint = "AutomationProperties.AccessibilityView is set, which has not been measured on Avalonia";
    private const string UnmeasuredHint = "an Avalonia control no oracle probe has measured yet";
    private const string OtherThemeHint = "the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the names were measured with those five";
    internal const string OutsideStylesHint = "the App.axaml above it includes styles from outside the scanned files";
    private const string NoAppHint = "no App.axaml above it says which theme applies, and the names were measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme";
    private const string OwnTemplateHint = "it sets its own Theme or Template, which may draw different text";
    internal const string UrsaHint = "UrsaSemiTheme restyles this kind inside its ToolBar or ButtonGroup, and that look was not measured";
    internal const string ContainerThemeHint = "the list around it sets its Theme or ItemContainerTheme, which can give its items a look that was not measured";
    private const string StyleHint = "a style or control theme in this project may change its content, template or name";
    private const string DataHint = "the name comes from data at run time";
    private const string LabeledByLostHint = "AutomationProperties.LabeledBy points at an element this tool cannot find";
    private const string LabeledByKindHint = "AutomationProperties.LabeledBy points at an element whose text has not been measured";
    private const string TemplateResourceHint = "its content template is a resource this tool does not follow";
    private const string ContentElementHint = "its content holds an element whose text has not been measured on Avalonia";
    private const string TabHeaderElementHint = "its Header is an element other than TextBlock or Label, which has not been measured";
    private const string TabContentElementHint = "it has no Header and its content is an element, which has not been measured";
    private const string SemiTabContentElementHint = "under SemiTheme and SukiTheme a TabItem's name comes from its Content, and an element as Content has not been measured";
    private const string MenuHeaderElementHint = "its Header is an element other than text or a panel, which has not been measured";
    private const string SemiTabHeaderHint = "under SemiTheme and SukiTheme a TabItem's Header does not become its name (measured); its text Content does, with or without a Header";
    private const string SemiSplitNamedHint =
        "under SemiTheme keyboard focus stops on the SplitButton's inner button, which takes its name from the content; whether a name written on the SplitButton reaches it has not been measured";
    private const string ExpanderNamedHint =
        "the name is on the Expander, but keyboard focus stops on its header button, which stays unnamed; NVDA and Narrator speak the Expander's name when focus moves into it, but the button itself has no name";

    // ── target-size 擋著的理由 ──
    private const string DensityHint = "the App.axaml above it sets FluentTheme's DensityStyle, and sizes were measured with the default density";
    private const string SizeTemplateHint = "a part of a control template or a style; sizes were not measured there on Avalonia";
    private const string SizeOwnTemplateHint = "it sets its own Theme or Template, which may change its minimum size";
    private const string SizeThemeHint = "a ControlTheme in this project replaces the look the theme gives this control, including its minimum size";
    private const string SizeStyleHint = "a style or control theme in this project may set it";
    // ⚠ 主題那兩句要換成講尺寸的版本：名稱那一支的句子寫「名稱是在 FluentTheme 底下量的」，拿來講 target-size 是錯的話
    private const string SizeOtherThemeHint = "the App.axaml above it applies a theme other than FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme or SukiTheme, and the sizes were measured with those five";
    private const string SizeNoAppHint = "no App.axaml above it says which theme applies, and the sizes were measured with FluentTheme, SimpleTheme, SemiTheme, FluentAvaloniaTheme and SukiTheme";
    private const string SizeUnmeasuredHint = "an Avalonia control whose minimum size under the theme no oracle probe has measured yet";

    /// <summary>target-size 的屬性：Avalonia 的檔只讀本地值；樣式可能設它的時候是讀不準（不是沒設）。</summary>
    internal static Resolved SizeValue(Context ctx, XElement e, string property)
    {
        var local = ctx.Project.Styles.LocalValue(e, property);
        if (local.IsSet) return local;
        return Scope.Of(ctx.Project).StyleMaySet(e, property) ? new Resolved(ResolveKind.Unreadable, Why: SizeStyleHint) : Resolved.NotSet;
    }

    /// <summary>
    /// target-size 在 Avalonia 上的門（只對**已經是候選**的元素問，沒寫大小的不進來）。
    /// 回 (理由, 是不是擋著)；null = 照判。
    /// </summary>
    internal static (string Why, bool Blocked)? SizeGate(Context ctx, string file, XElement e)
    {
        var control = e.Name.LocalName;
        if (e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "ControlTheme" or "Styles"))
            return (SizeTemplateHint, false);
        if (!AvaloniaNames.SizeMeasured.Contains(control)) return (SizeUnmeasuredHint, true);
        var scope = Scope.Of(ctx.Project);
        // 主題、密度：專案不會為了這支工具換 → NotJudged（同名稱那一支，坑 144）
        if (scope.ThemeReason(file) is { } theme)
            return (theme switch { OtherThemeHint => SizeOtherThemeHint, NoAppHint => SizeNoAppHint, _ => theme }, false);
        if (scope.DensityReason(file) is { } density) return (density, false);
        if (e.Attribute("Theme") is not null || e.Attribute("Template") is not null || Prop(e, "Theme") is not null || Prop(e, "Template") is not null)
            return (SizeOwnTemplateHint, true);
        if (scope.ReplacesTheme(control)) return (SizeThemeHint, true);
        // UrsaSemiTheme：ToolBar 裡換 Theme、ButtonGroup 裡設 MinHeight、ToolBar 裡的 CheckBox 設 Margin（間距）
        if (scope.UrsaRestyle(e) is { } ursa && ursa.Overlaps(UrsaSizeProps)) return (UrsaHint, true);
        return null;
    }

    private static readonly HashSet<string> UrsaSizeProps = new(StringComparer.Ordinal) { "Theme", "MinHeight", "MinWidth", "Margin" };

    // ── 名稱含畫面的字、名稱一樣共用的（AvaloniaOracle 第四輪，facts/avalonia-texts.txt）──

    /// <summary>
    /// 這個元素的名稱與畫面上的字讀得準嗎：跟名稱那支同一套門（設計期、別的命名空間、範本與樣式裡、
    /// AccessibilityView、主題不是量過的那一個、自己換 Theme／Template／ContentTemplate、專案的樣式改了名稱相關的屬性）。
    /// 讀不準的就**不是候選**（這兩組不在可解析率的分母裡，跟 WPF、WinUI 那兩支一樣）。
    /// </summary>
    internal static bool Comparable(Context ctx, string file, XElement e)
    {
        if (e.Name.Namespace != Ava) return false;
        if (e.Ancestors().Any(a => a.Name.LocalName.StartsWith("Design.", StringComparison.Ordinal)
                                   || a.Name.LocalName is "ControlTemplate" or "Style" or "ControlTheme" or "Styles")) return false;
        if (e.Attribute("AutomationProperties.AccessibilityView") is not null) return false;
        var scope = Scope.Of(ctx.Project);
        if (scope.ThemeReason(file) is not null) return false;
        // SemiTheme：SplitButton 自己拿不到焦點，寫在它上面的名稱到不到裡面那顆鈕沒量過
        if (AvaloniaNames.SemiNoFocus.Contains(e.Name.LocalName) && scope.ThemeOf(file) == "SemiTheme"
            && (e.Attribute("AutomationProperties.Name") is not null || e.Attribute("AutomationProperties.LabeledBy") is not null)) return false;
        foreach (var p in (ReadOnlySpan<string>)["Theme", "Template", "ContentTemplate"])
            if (e.Attribute(p) is not null || Prop(e, p) is not null) return false;
        if (scope.UrsaRestyle(e) is { } ursa && ursa.Contains("Theme")) return false;
        return !scope.StyleMayChange(e);
    }

    /// <summary>
    /// 明寫的名稱：<c>AutomationProperties.Name</c>（只有空白的算沒寫），沒有就是 LabeledBy 指的那段字。
    /// 都沒有、讀不到、被指的字是空的（退回內容，P_LabeledByEmpty）→ null。量過：Name 贏過 LabeledBy、LabeledBy 贏過內容。
    /// </summary>
    internal static string? WrittenName(XDocument doc, XElement e)
    {
        var named = (string?)e.Attribute("AutomationProperties.Name");
        if (AvaloniaNames.NameAttributeCounts(named)) return Markup.IsMarkup(named) ? null : named;
        return (string?)e.Attribute("AutomationProperties.LabeledBy") is { } labeled ? LabelText(doc, labeled).Text : null;
    }

    /// <summary>
    /// 名稱（給名稱一樣那一組）：明寫的名稱，沒有就照名稱那支的內容規則（深度優先的第一段字）。
    /// 只有按鈕家族（DeepContent）走內容；擋著、讀不到、LabeledBy 指不到 → null。
    /// </summary>
    internal static string? SpokenName(XDocument doc, XElement e)
    {
        var named = (string?)e.Attribute("AutomationProperties.Name");
        if (AvaloniaNames.NameAttributeCounts(named)) return Markup.IsMarkup(named) ? null : named;
        if ((string?)e.Attribute("AutomationProperties.LabeledBy") is { } labeled)
        {
            var t = LabelText(doc, labeled);
            if (t.Why is not null) return null;
            if (t.Text is not null) return t.Text;
        }
        if (AvaloniaNames.SourceOf(e.Name.LocalName) != AvaloniaSource.DeepContent) return null;
        var c = ContentOf(e, "Content", "ContentTemplate", directChildren: true);
        return c.Why is null ? c.Text : null;
    }

    /// <summary>
    /// 內容是一段**字串**的時候它是什麼（屬性或內文）；內容是元素、綁定、沒有內容 → null。
    /// 跟 WPF 那支一樣：字在元素裡的不比（好幾段、會藏起來的，畫面上那一段說不準）。
    /// </summary>
    internal static string? StringContent(XElement e)
    {
        if ((string?)e.Attribute("Content") is { } s) return Markup.IsMarkup(s) ? null : s;
        var slot = Prop(e, "Content");
        if (slot is not null) return slot.HasElements ? null : DirectText(slot);
        return e.Elements().Any(c => !Markup.IsPropertyElement(c)) ? null : DirectText(e);
    }

    /// <summary>專案的樣式或型別 ControlTheme 可能設這幾個屬性之一嗎（鍵盤三組用；Template／Theme 不算）。</summary>
    internal static bool StyleMaySet(Context ctx, XElement e, params ReadOnlySpan<string> properties)
    {
        var scope = Scope.Of(ctx.Project);
        foreach (var p in properties)
            if (scope.StyleMaySet(e, p)) return true;
        return false;
    }

    /// <summary>往上最近的 App.axaml 套的不是量過的主題（FluentTheme、SimpleTheme），或看不出來的理由；量過的就是 null。</summary>
    internal static string? ThemeReason(Context ctx, string file) => Scope.Of(ctx.Project).ThemeReason(file);

    /// <summary>
    /// 這個檔套的是哪一套量過的主題：<c>"FluentTheme"</c>、<c>"SimpleTheme"</c>，不是量過的就是 null（<see cref="ThemeReason(Context, string)"/> 不是 null 的那些）。
    /// 兩套的名稱、鍵盤、畫面的字量起來一樣（第七輪），不一樣的只有尺寸的下限與焦點框 —— 那兩組才問這一個。
    /// </summary>
    internal static string? ThemeOf(Context ctx, string file) => Scope.Of(ctx.Project).ThemeOf(file);

    /// <summary><see cref="ThemeOf(Context, string)"/>，從元素找它所在的檔（target-size 的下限算在拿不到檔名的地方）。</summary>
    internal static string? ThemeOf(Context ctx, XElement e) => Scope.Of(ctx.Project).ThemeOf(e);

    /// <summary>專案的樣式可能把它藏起來或停用嗎（名稱一樣那一組用）。</summary>
    internal static bool StyleMayHide(Context ctx, XElement e) => Scope.Of(ctx.Project).StyleMayHide(e);

    /// <summary>焦點那一組用：選得到這個元素、設了 FocusAdorner 的樣式（見 <see cref="Scope.AdornersFor"/>）。</summary>
    internal static List<(XElement Setter, XElement Owner, bool Certain)> AdornersFor(Context ctx, XElement e) => Scope.Of(ctx.Project).AdornersFor(e);

    internal static bool FocusStyleMayApply(Context ctx, XElement e) => Scope.Of(ctx.Project).FocusStyleMayApply(e);

    // ── 「沒有名稱」後面接的那一句 ──
    private const string TipHint = "its ToolTip.Tip does not become the name in Avalonia";
    private const string PlaceholderHint = "PlaceholderText and Watermark do not become the name in Avalonia";
    private const string LabelTargetHint = "a Label's Target does not name it in Avalonia; use AutomationProperties.LabeledBy";
    private const string NoTextHint = "this kind has no plain-text step, so set AutomationProperties.Name";
    private const string TreeItemHint = "in Avalonia a TreeViewItem's Header does not become its name; set AutomationProperties.Name";
    private const string ExpanderHint = "keyboard focus stops on its header button, which reads the Header's text; give the Header text";
    private const string OnOffHint = "OnContent and OffContent do not become the name in Avalonia; set Content or AutomationProperties.Name";
    private const string MenuHeaderHint = "only a text Header becomes a MenuItem's name in Avalonia";
    private const string TabHeaderHint = "only a text, TextBlock or Label Header becomes a TabItem's name in Avalonia";

    /// <summary>往內容裡找字的結果：找到字、擋著（含「來自資料」）、或什麼都沒有。</summary>
    private readonly record struct Seek(string? Text, string? Why)
    {
        public static readonly Seek None = new(null, null);
        public bool IsNone => Text is null && Why is null;
        public static Seek Found(string text) => new(text, null);
        public static Seek Stop(string why) => new(null, why);
    }

    internal static string? CheckOf(string control) =>
        AvaloniaNames.Items.Contains(control) ? Checks.ItemNames
        : AvaloniaNames.Inputs.Contains(control) ? Checks.InputNames
        : AvaloniaNames.Lists.Contains(control) ? Checks.ListNames
        : AvaloniaNames.Interactive.Contains(control) ? Checks.ControlNames
        : null;

    private static Kind KindOf(string check) =>
        check == Checks.InputNames ? Kinds.InputNoName
        : check == Checks.ListNames ? Kinds.ListNoName
        : check == Checks.ItemNames ? Kinds.ItemTypeName
        : Kinds.MissingName;

    public static void Check(Context ctx, XDocument doc, string file, XElement e)
    {
        var control = e.Name.LocalName;
        var check = CheckOf(control);
        if (check is null) return;

        // 設計器專用的預覽（Design.PreviewWith）執行時不存在：不是候選
        if (e.Ancestors().Any(a => a.Name.LocalName.StartsWith("Design.", StringComparison.Ordinal))) return;

        if (e.Name.Namespace != Ava) { ctx.Blocked(check, e, ForeignHint); return; }
        // MenuItem Header="-" 是分隔線
        if (control == "MenuItem" && ((string?)e.Attribute("Header"))?.Trim() == "-") return;

        if (e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "ControlTheme" or "Styles"))
        {
            ctx.Blocked(check, e, TemplatePartHint);
            return;
        }
        if (e.Attribute("AutomationProperties.AccessibilityView") is not null) { ctx.Blocked(check, e, AccessibilityViewHint); return; }

        var source = AvaloniaNames.SourceOf(control);
        if (source is null) { ctx.Blocked(check, e, UnmeasuredHint); return; }
        if (source == AvaloniaSource.SelfNaming) { ctx.Pass(check, e); return; }

        var scope = Scope.Of(ctx.Project);
        // ⚠ 主題沒量過 → NotJudged，不是 Blocked。專案不會為了這支工具換主題（Semi、FluentAvalonia、SimpleTheme…），
        //   而「專案改不了的量不到」進了可解析率的分母就是永遠開火的閘門（XamlFit 坑 157）。語料實測：放進分母時
        //   v2rayN 從 89.5％ 掉到 44.4％、HandyControl 從 91.5％ 掉到 55.9％ —— 預設的 --min-coverage 60 會把兩個
        //   WPF 那半邊答得出來的專案整個擋掉，理由卻是它們的 Avalonia 那半邊用了別的主題。理由照樣數、照樣印。
        if (scope.ThemeReason(file) is { } theme) { ctx.NotJudged(check, e, theme); return; }
        if (e.Attribute("Theme") is not null || e.Attribute("Template") is not null
            || Prop(e, "Theme") is not null || Prop(e, "Template") is not null)
        {
            ctx.Blocked(check, e, OwnTemplateHint);
            return;
        }
        // 外層的清單換了 Theme／ItemContainerTheme：項目拿到的是另一份外觀（Semi 的 LineTabControl → LineTabItem），量的是預設那一份
        if (ContainerThemed(e)) { ctx.Blocked(check, e, ContainerThemeHint); return; }
        // UrsaSemiTheme 把 ToolBar 裡的 Button 換成 Semi 的 BorderlessButton（沒量過）
        if (scope.UrsaRestyle(e) is { } ursa && ursa.Contains("Theme")) { ctx.Blocked(check, e, UrsaHint); return; }
        if (scope.StyleMayChange(e)) { ctx.Blocked(check, e, StyleHint); return; }

        var named = (string?)e.Attribute("AutomationProperties.Name");
        var labeled = (string?)e.Attribute("AutomationProperties.LabeledBy");
        var themeName = scope.ThemeOf(file);
        var semi = themeName == "SemiTheme";

        // SemiTheme：SplitButton 自己拿不到焦點，Tab 停在裡面那顆鈕上（stop|P_SplitButton|Button|Button|Paste），那顆鈕念內容 ——
        // 內容給的名稱照判；寫在 SplitButton 上的名稱到不到那顆鈕沒量過
        if (semi && AvaloniaNames.SemiNoFocus.Contains(control) && (AvaloniaNames.NameAttributeCounts(named) || labeled is not null))
        {
            ctx.Blocked(check, e, SemiSplitNamedHint);
            return;
        }

        // Expander：焦點停在標題那顆切換鈕上，那顆鈕念 Header 的字 —— 明寫在 Expander 上的名稱到不了它（P_ExpanderNameOnly）
        if (source == AvaloniaSource.DeepHeader)
        {
            var h = ContentOf(e, "Header", "HeaderTemplate", directChildren: false);
            if (h.Why is not null) { ctx.Blocked(check, e, h.Why); return; }
            if (h.Text is not null) { Say(ctx, e, doc, control, check, h.Text); return; }
            if (AvaloniaNames.NameAttributeCounts(named) || labeled is not null) { ctx.Blocked(check, e, ExpanderNamedHint); return; }
            Missing(ctx, e, doc, control, check, ExpanderHint);
            return;
        }

        if (AvaloniaNames.NameAttributeCounts(named))
        {
            if (Markup.IsMarkup(named)) { ctx.Blocked(check, e, DataHint); return; }
            Say(ctx, e, doc, control, check, named!);
            return;
        }

        if (labeled is not null)
        {
            var target = LabelText(doc, labeled);
            if (target.Why is not null) { ctx.Blocked(check, e, target.Why); return; }
            if (target.Text is not null) { Say(ctx, e, doc, control, check, target.Text); return; }
            // 被指的字是空的：退回內容（P_LabeledByEmpty）
        }

        switch (source)
        {
            case AvaloniaSource.DeepContent:
                {
                    var c = ContentOf(e, "Content", "ContentTemplate", directChildren: true);
                    if (c.Why is not null) { ctx.Blocked(check, e, c.Why); return; }
                    if (c.Text is not null) { Say(ctx, e, doc, control, check, c.Text); return; }
                    var onOff = control == "ToggleSwitch" && (e.Attribute("OnContent") is not null || e.Attribute("OffContent") is not null
                                                             || Prop(e, "OnContent") is not null || Prop(e, "OffContent") is not null);
                    Missing(ctx, e, doc, control, check, onOff ? OnOffHint : null);
                    return;
                }
            case AvaloniaSource.TabHeader:
                TabItem(ctx, e, doc, control, check, AvaloniaNames.TabItemNamedByContent(themeName));
                return;
            case AvaloniaSource.StringHeader:
                MenuItem(ctx, e, doc, control, check);
                return;
            case AvaloniaSource.HeaderIgnored:
                Missing(ctx, e, doc, control, check, TreeItemHint);
                return;
            default:
                Missing(ctx, e, doc, control, check, NoTextHint);
                return;
        }
    }

    /// <summary>直接裝著它的那個元素（跳過 <c>X.Items</c> 這種屬性元素）本地寫了 Theme 或 ItemContainerTheme。</summary>
    internal static bool ContainerThemed(XElement e)
    {
        var owner = e.Ancestors().FirstOrDefault(a => !a.Name.LocalName.Contains('.', StringComparison.Ordinal));
        return owner is not null && owner.Name.Namespace == Ava
            && (owner.Attribute("Theme") is not null || owner.Attribute("ItemContainerTheme") is not null
                || Prop(owner, "Theme") is not null || Prop(owner, "ItemContainerTheme") is not null);
    }

    private static void TabItem(Context ctx, XElement e, XDocument doc, string control, string check, bool byContent)
    {
        // SemiTheme、SukiTheme：Header 寫成什麼都不是名稱（P_TabItem、P_TabItemTextBlock、P_TabItemLabel、P_TabItemAccess 全是空的）；
        // 名稱是字串的 Content，有沒有 Header 都一樣（P_TabItemContentOnly、P_TabItemHeaderContent 量到 Body —— FluentTheme 上是 Header）
        if (byContent)
        {
            if (e.Attribute("ContentTemplate") is not null || Prop(e, "ContentTemplate") is not null) { ctx.Blocked(check, e, TemplateResourceHint); return; }
            var sc = PlainContent(e);
            if (sc.Why is not null) { ctx.Blocked(check, e, sc.Why == ContentElementHint ? SemiTabContentElementHint : sc.Why); return; }
            if (sc.Text is not null) { Say(ctx, e, doc, control, check, sc.Text); return; }
            var hasHeader = (string?)e.Attribute("Header") is { Length: > 0 } || Prop(e, "Header") is not null;
            Missing(ctx, e, doc, control, check, hasHeader ? SemiTabHeaderHint : null);
            return;
        }
        if (e.Attribute("HeaderTemplate") is not null || Prop(e, "HeaderTemplate") is not null) { ctx.Blocked(check, e, TemplateResourceHint); return; }
        if ((string?)e.Attribute("Header") is { Length: > 0 } header)
        {
            if (Markup.IsMarkup(header)) { ctx.Blocked(check, e, DataHint); return; }
            Say(ctx, e, doc, control, check, header);
            return;
        }
        if (Prop(e, "Header") is { } slot)
        {
            var kids = slot.Elements().ToList();
            if (kids is [var only] && only.Name.Namespace == Ava)
            {
                var kind = only.Name.LocalName;
                if (kind is "TextBlock" or "Label")
                {
                    var t = kind == "TextBlock" ? LeafText(only, null) : PlainContent(only);
                    if (t.Why is not null) { ctx.Blocked(check, e, t.Why); return; }
                    if (t.Text is not null) { Say(ctx, e, doc, control, check, t.Text); return; }
                    Missing(ctx, e, doc, control, check, TabHeaderHint);
                    return;
                }
                // 量過：StackPanel、Border 裡的字不是名稱（P_TabItemStack、P_TabItemBorderText）
                if (AvaloniaNames.Containers.Contains(kind)) { Missing(ctx, e, doc, control, check, TabHeaderHint); return; }
            }
            if (kids.Count == 0 && slot.Value.Trim() is { Length: > 0 } inner) { Say(ctx, e, doc, control, check, inner); return; }
            ctx.Blocked(check, e, TabHeaderElementHint);
            return;
        }
        // 沒有 Header：字串的 Content 就是名稱（P_TabItemContentOnly）
        if (e.Attribute("ContentTemplate") is not null || Prop(e, "ContentTemplate") is not null) { ctx.Blocked(check, e, TemplateResourceHint); return; }
        var c = PlainContent(e);
        if (c.Why is not null) { ctx.Blocked(check, e, c.Why == ContentElementHint ? TabContentElementHint : c.Why); return; }
        if (c.Text is not null) { Say(ctx, e, doc, control, check, c.Text); return; }
        Missing(ctx, e, doc, control, check);
    }

    private static void MenuItem(Context ctx, XElement e, XDocument doc, string control, string check)
    {
        if (e.Attribute("HeaderTemplate") is not null || Prop(e, "HeaderTemplate") is not null) { ctx.Blocked(check, e, TemplateResourceHint); return; }
        if ((string?)e.Attribute("Header") is { Length: > 0 } header)
        {
            if (Markup.IsMarkup(header)) { ctx.Blocked(check, e, DataHint); return; }
            Say(ctx, e, doc, control, check, header);
            return;
        }
        if (Prop(e, "Header") is { } slot)
        {
            var kids = slot.Elements().ToList();
            if (kids.Count == 0 && slot.Value.Trim() is { Length: > 0 } inner) { Say(ctx, e, doc, control, check, inner); return; }
            // 量過：TextBlock、AccessText、StackPanel 當 Header 都不是名稱（P_MenuItemTextBlock、P_MenuItemAccessText、P_MenuItemStack）
            if (kids is [var only] && only.Name.Namespace == Ava
                && (AvaloniaNames.TextLeaves.Contains(only.Name.LocalName) || AvaloniaNames.Containers.Contains(only.Name.LocalName)))
            {
                Missing(ctx, e, doc, control, check, MenuHeaderHint);
                return;
            }
            ctx.Blocked(check, e, MenuHeaderElementHint);
            return;
        }
        Missing(ctx, e, doc, control, check);
    }

    // ── 往內容裡找字 ──

    /// <summary>
    /// 一個有內容的元素（控制項本身、或內容裡的 Label／CheckBox／ContentControl）畫出來的第一段字。
    /// 範本贏過內容（P_BtnTemplate），範本裡的 <c>{Binding}</c> 就是 Content（P_BtnTemplateBound）。
    /// </summary>
    private static Seek ContentOf(XElement el, string prop, string templateProp, bool directChildren)
    {
        var str = (string?)el.Attribute(prop);
        var slot = Prop(el, prop);
        var kids = slot?.Elements().ToList()
                   ?? (directChildren ? [.. el.Elements().Where(c => !Markup.IsPropertyElement(c))] : []);
        var inner = kids.Count == 0 ? DirectText(slot ?? (directChildren ? el : null)) : null;

        if ((string?)el.Attribute(templateProp) is { } tplAttr && !tplAttr.Contains("x:Null", StringComparison.Ordinal))
            return Seek.Stop(TemplateResourceHint);
        if (Prop(el, templateProp) is { } tplSlot)
        {
            if (tplSlot.Elements().ToList() is not [var dt] || dt.Name.LocalName != "DataTemplate") return Seek.Stop(TemplateResourceHint);
            // 範本裡的 {Binding} 代表 Content：只有 Content 是字串時讀得出來
            var standIn = str ?? inner;
            foreach (var c in dt.Elements().Where(c => !Markup.IsPropertyElement(c)))
            {
                var r = Walk(c, standIn ?? (kids.Count > 0 ? "\0" : null));
                if (!r.IsNone) return r;
            }
            return Seek.None;
        }
        if (str is not null) return Markup.IsMarkup(str) ? Seek.Stop(DataHint) : str.Length > 0 ? Seek.Found(str) : Seek.None;
        foreach (var k in kids)
        {
            var r = Walk(k, null);
            if (!r.IsNone) return r;
        }
        return inner is not null ? Seek.Found(inner) : Seek.None;
    }

    /// <summary>只有字串（或內文）的 Content；是元素就擋著。Label 當 TabItem 的 Header、沒有 Header 的 TabItem 用。</summary>
    private static Seek PlainContent(XElement el)
    {
        if ((string?)el.Attribute("Content") is { } s) return Markup.IsMarkup(s) ? Seek.Stop(DataHint) : s.Length > 0 ? Seek.Found(s) : Seek.None;
        var slot = Prop(el, "Content");
        var kids = slot?.Elements().ToList() ?? [.. el.Elements().Where(c => !Markup.IsPropertyElement(c))];
        if (kids.Count > 0) return Seek.Stop(ContentElementHint);
        return DirectText(slot ?? el) is { } t ? Seek.Found(t) : Seek.None;
    }

    /// <summary>深度優先、文件順序；第一段非空的字就是答案（P_BtnDepthFirst、P_BtnFirstEmpty、P_BtnFirstHidden）。</summary>
    private static Seek Walk(XElement el, string? standIn)
    {
        if (el.Name.Namespace != Ava) return Seek.Stop(ContentElementHint);
        var kind = el.Name.LocalName;
        if (AvaloniaNames.TextLeaves.Contains(kind)) return LeafText(el, standIn);
        if (AvaloniaNames.Silent.Contains(kind) || AvaloniaNames.SkippedInputs.Contains(kind)) return Seek.None;
        if (AvaloniaNames.Containers.Contains(kind))
        {
            foreach (var c in Children(el))
            {
                var r = Walk(c, standIn);
                if (!r.IsNone) return r;
            }
            return Seek.None;
        }
        if (AvaloniaNames.Presenters.Contains(kind)) return ContentOf(el, "Content", "ContentTemplate", directChildren: true);
        return Seek.Stop(ContentElementHint);
    }

    /// <summary>面板的子元素：直接寫的，加上 <c>X.Child</c>／<c>X.Children</c> 裡的。其他屬性元素（背景、列定義）不是畫出來的東西。</summary>
    private static IEnumerable<XElement> Children(XElement el)
    {
        foreach (var c in el.Elements())
        {
            if (!Markup.IsPropertyElement(c)) yield return c;
            else if (c.Name.LocalName.EndsWith(".Child", StringComparison.Ordinal) || c.Name.LocalName.EndsWith(".Children", StringComparison.Ordinal))
                foreach (var g in c.Elements()) yield return g;
        }
    }

    /// <summary>TextBlock 自己的字：Text、Inlines 的 Run 接起來（P_BtnRuns「Save all」）、或內文。</summary>
    private static Seek LeafText(XElement block, string? standIn)
    {
        if ((string?)block.Attribute("Text") is { } text)
        {
            if (text.Trim() == "{Binding}" && standIn is not null)
                return standIn == "\0" || Markup.IsMarkup(standIn) ? Seek.Stop(DataHint) : standIn.Length > 0 ? Seek.Found(standIn) : Seek.None;
            if (Markup.IsMarkup(text)) return Seek.Stop(DataHint);
            return text.Length > 0 ? Seek.Found(text) : Seek.None;
        }
        var runs = block.Descendants().Where(d => d.Name.LocalName == "Run").ToList();
        if (runs.Count > 0)
        {
            var parts = runs.Select(r => (string?)r.Attribute("Text") ?? r.Value).ToList();
            if (parts.Any(Markup.IsMarkup)) return Seek.Stop(DataHint);
            var joined = string.Concat(parts);
            return joined.Length > 0 ? Seek.Found(joined) : Seek.None;
        }
        return DirectText(block) is { } t ? Seek.Found(t) : Seek.None;
    }

    private static string? DirectText(XElement? el)
    {
        if (el is null) return null;
        var t = string.Concat(el.Nodes().OfType<XText>().Select(x => x.Value)).Trim();
        return t.Length > 0 ? t : null;
    }

    private static XElement? Prop(XElement el, string property) =>
        Markup.PropertyChildren(el).FirstOrDefault(c => c.Name.LocalName == $"{el.Name.LocalName}.{property}");

    // ── LabeledBy：量過 {Binding #X} 與 ElementName=X，被指的是 TextBlock 或 Label ──

    private static Seek LabelText(XDocument doc, string labeled)
    {
        var name = TargetName(labeled);
        if (name is null) return Seek.Stop(LabeledByLostHint);
        var target = Names.Of(doc).First.GetValueOrDefault(name);
        if (target is null || target.Name.Namespace != Ava) return Seek.Stop(LabeledByLostHint);
        return target.Name.LocalName switch
        {
            "TextBlock" or "SelectableTextBlock" => LeafText(target, null),
            "Label" => PlainContent(target) is { Why: ContentElementHint } ? Seek.Stop(LabeledByKindHint) : PlainContent(target),
            _ => Seek.Stop(LabeledByKindHint),
        };
    }

    /// <summary>
    /// 每份文件一張：每個名字第一個元素（文件順序）、所有 <c>&lt;Label Target=…&gt;</c> 指到的名字。
    /// ⚠ 以前每個 LabeledBy、每個沒名稱的具名元素都把整份文件掃一遍：二次方（自動安全審查抓到的）。WPF 那支早就是一張表（<see cref="NameResolver"/>）。
    /// </summary>
    private sealed class Names
    {
        public readonly Dictionary<string, XElement> First = new(StringComparer.Ordinal);
        public readonly HashSet<string> LabelTargets = new(StringComparer.Ordinal);

        public static Names Of(XDocument doc)
        {
            if (doc.Annotation<Names>() is { } known) return known;
            var names = new Names();
            foreach (var d in doc.Descendants())
            {
                if (Markup.NameOf(d) is { } n) names.First.TryAdd(n, d);
                if (d.Name.LocalName == "Label" && (string?)d.Attribute("Target") is { } t && TargetName(t) is { } target) names.LabelTargets.Add(target);
            }
            doc.AddAnnotation(names);
            return names;
        }
    }

    /// <summary><c>{Binding #X}</c>、<c>{Binding ElementName=X}</c>、<c>{x:Reference X}</c> 指的元素名稱。</summary>
    internal static string? TargetName(string value)
    {
        var v = value.Trim();
        if (!v.StartsWith('{') || !v.EndsWith('}')) return null;
        var body = v[1..^1].Trim();
        foreach (var part in body.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.StartsWith('#')) return part[1..].Split('.')[0];
            if (part.StartsWith("ElementName=", StringComparison.Ordinal)) return part["ElementName=".Length..];
        }
        if (body.StartsWith("x:Reference ", StringComparison.Ordinal)) return body["x:Reference ".Length..].Trim();
        return null;
    }

    // ── 報告 ──

    private static void Missing(Context ctx, XElement e, XDocument doc, string control, string check, string? hint = null)
    {
        var name = Markup.NameOf(e);
        var why =
            name is not null && Names.Of(doc).LabelTargets.Contains(name)
                ? LabelTargetHint
            : (e.Attribute("PlaceholderText") is not null || e.Attribute("Watermark") is not null) && hint == NoTextHint
                ? PlaceholderHint
            : e.Attribute("ToolTip.Tip") is not null || e.Elements().Any(c => c.Name.LocalName == "ToolTip.Tip")
                ? TipHint
            : hint;
        var msg = why is null ? $"<{control}> has no accessible name" : $"<{control}> has no accessible name; {why}";
        ctx.Report(KindOf(check), e, msg, check: check, control: control);
    }

    private static void Say(Context ctx, XElement e, XDocument doc, string control, string check, string text)
    {
        var judged = NameResolver.Judge(text, null);
        switch (judged.Kind)
        {
            case NameKind.Named: ctx.Pass(check, e); return;
            case NameKind.DataBound: ctx.Blocked(check, e, DataHint); return;
            case NameKind.Missing: Missing(ctx, e, doc, control, check); return;
            default:
                ctx.Report(Kinds.MeaninglessName, e, $"<{control}> has an unreadable accessible name ({NameResolver.Escape(judged.Text ?? text)}): {judged.Why}", check: check, control: control);
                return;
        }
    }

    // ── 主題與樣式：量的是 FluentTheme，而名稱是從畫出來的樹找的 ──

    private sealed class Scope
    {
        private static readonly ConditionalWeakTable<Project, Scope> Cache = [];
        private readonly Dictionary<string, string?> _apps = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string?> _themes = new(StringComparer.Ordinal);
        private readonly Dictionary<XDocument, string> _files = [];
        private readonly List<(string[] Alternatives, HashSet<string> Sets)> _styles = [];
        private readonly Dictionary<string, string?> _density = new(StringComparer.Ordinal);
        private readonly HashSet<string> _typedThemes = new(StringComparer.Ordinal);
        private readonly HashSet<string> _ursa = new(StringComparer.Ordinal);
        private readonly List<(string[] Alternatives, XElement Setter, XElement Owner)> _adorners = [];
        private readonly List<string[]> _focusStyles = [];

        /// <summary>樣式會設、而且會動到點擊範圍大小的屬性（target-size 用）。</summary>
        internal static readonly HashSet<string> SizeProps = new(StringComparer.Ordinal)
        {
            "Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight", "Margin", "Padding",
            "Orientation", "Spacing", "ItemSpacing", "LineSpacing", "ItemWidth", "ItemHeight",
        };

        /// <summary>樣式會設、而且會動到名稱的屬性。</summary>
        private static readonly HashSet<string> NameProps = new(StringComparer.Ordinal)
        {
            "Content", "ContentTemplate", "Template", "Theme", "Header", "HeaderTemplate",
            "AutomationProperties.Name", "AutomationProperties.LabeledBy",
        };

        public static Scope Of(Project project) => Cache.GetValue(project, Build);

        private static Scope Build(Project project)
        {
            var scope = new Scope();
            var rels = project.AvaloniaDocs.Select(d => d.File.Replace('\\', '/')).ToList();
            foreach (var d in project.AvaloniaDocs)
                if (d.Root.Document is { } doc) scope._files[doc] = d.File;
            foreach (var d in project.AvaloniaDocs)
            {
                var root = d.Root;
                if (root.Name != Ava + "Application") continue;
                var rel = d.File.Replace('\\', '/');
                string? reason = null;
                var styles = root.Element(Ava + "Application.Styles");
                var fluent = false;
                var simple = false;
                var semiTheme = false;
                var fa = false;
                var suki = false;
                var ursa = false;
                var companionOnly = false;   // 寫了 Semi 的附屬主題（要配 SemiTheme 才算量過）
                foreach (var s in styles?.Elements() ?? [])
                {
                    if (s.Name == Ava + "FluentTheme")
                    {
                        fluent = true;
                        // ⚠ 尺寸是用預設密度量的；Compact 會把 MinHeight 調小（沒量過）
                        if ((string?)s.Attribute("DensityStyle") is { } density && density.Trim() != "Normal") scope._density[Dir(rel)] = DensityHint;
                    }
                    // ⚠ SimpleTheme 第七輪量過（2026-12-23）：名稱、鍵盤、畫面的字跟 FluentTheme 一樣，尺寸與焦點框各有自己的表
                    else if (s.Name == Ava + "SimpleTheme") simple = true;
                    // ⚠ SemiTheme 第八輪量過（2026-12-23，Semi.Avalonia 12.0.1、12.1.0.1、12.2.0 逐列相同）；同一個套件家族裡
                    //   不碰量過那幾種的附屬主題（AvaloniaNames.SemiCompanions，第九輪加 Ursa、AvaloniaEdit）可以一起擺，其餘照舊是別的主題
                    else if (s.Name == AvaloniaNames.SemiNamespace + "SemiTheme") semiTheme = true;
                    else if (s.Name.Namespace == AvaloniaNames.SemiNamespace && AvaloniaNames.SemiCompanions.Contains(s.Name.LocalName))
                    {
                        if (s.Name.LocalName == "UrsaSemiTheme") ursa = true;
                        // ⚠ 附屬主題只在 SemiTheme 底下量過：跟別的主題擺在一起照舊是別的主題
                        companionOnly = true;
                    }
                    // ⚠ FluentAvaloniaTheme、SukiTheme 第九輪量過（2026-12-23）；SukiTheme 跟 FluentTheme 擺在一起（SukiUI 的範例就這樣寫）量起來跟單獨一樣
                    else if (AvaloniaNames.IsFluentAvaloniaTheme(s.Name)) fa = true;
                    else if (AvaloniaNames.IsSukiTheme(s.Name)) suki = true;
                    else if (AvaloniaNames.AnyThemeCompanion(s.Name)) { }
                    else if (s.Name == Ava + "StyleInclude" && SemiInclude((string?)s.Attribute("Source"))) companionOnly = true;
                    else if (s.Name == Ava + "StyleInclude")
                    {
                        if (!Inside((string?)s.Attribute("Source"), rels)) reason ??= OutsideStylesHint;
                    }
                    else if (s.Name != Ava + "Style" && s.Name != Ava + "Styles") reason ??= OtherThemeHint;
                }
                var themes = (fluent && !suki ? 1 : 0) + (simple ? 1 : 0) + (semiTheme ? 1 : 0) + (fa ? 1 : 0) + (suki ? 1 : 0);
                if (themes == 0) reason ??= styles is null ? NoAppHint : OtherThemeHint;
                if (themes > 1) reason ??= OtherThemeHint;   // 兩套疊在一起沒量過
                if (companionOnly && !semiTheme) reason ??= OtherThemeHint;
                if (ursa) scope._ursa.Add(Dir(rel));
                scope._apps[Dir(rel)] = reason;
                scope._themes[Dir(rel)] = reason is not null ? null : suki ? "SukiTheme" : fa ? "FluentAvaloniaTheme" : fluent ? "FluentTheme" : simple ? "SimpleTheme" : "SemiTheme";
            }

            var memo = new Expansion();
            foreach (var d in project.AvaloniaDocs)
                foreach (var el in d.Root.DescendantsAndSelf())
                {
                    // ⚠ 先看它設了什麼，不碰名稱的樣式連選擇器都不展開（展開是唯一貴的那一步）
                    if (el.Name == Ava + "Style" && (string?)el.Attribute("Selector") is { } selector)
                    {
                        if (SetsOf(el) is { } sets) scope._styles.Add((Effective(el, selector, memo), sets));
                        if (AdornerSetter(el) is { } adorner) scope._adorners.Add((Effective(el, selector, memo), adorner, el));
                        if (selector.Contains(":focus", StringComparison.Ordinal)) scope._focusStyles.Add(Effective(el, selector, memo));
                    }
                    else if (el.Name == Ava + "ControlTheme"
                             && ((string?)el.Attribute(XName.Get("Key", Markup.XamlNamespace)))?.Contains("x:Type", StringComparison.Ordinal) == true
                             && Markup.TypeName((string?)el.Attribute("TargetType")) is { } type
                             && SetsOf(el) is { } themeSets)
                        scope._styles.Add(([type], themeSets));
                    if (el.Name == Ava + "ControlTheme"
                        && ((string?)el.Attribute(XName.Get("Key", Markup.XamlNamespace)))?.Contains("x:Type", StringComparison.Ordinal) == true
                        && Markup.TypeName((string?)el.Attribute("TargetType")) is { } adorned
                        && AdornerSetter(el) is { } themeAdorner)
                        scope._adorners.Add(([adorned], themeAdorner, el));
                    // ⚠ 以型別為鍵的 ControlTheme **取代** FluentTheme 給那個型別的預設主題（含最小尺寸），不論它設了什麼
                    if (el.Name == Ava + "ControlTheme"
                        && ((string?)el.Attribute(XName.Get("Key", Markup.XamlNamespace)))?.Contains("x:Type", StringComparison.Ordinal) == true
                        && Markup.TypeName((string?)el.Attribute("TargetType")) is { } replaced)
                        scope._typedThemes.Add(replaced);
                }
            return scope;
        }

        /// <summary>樣式會設、而且會讓元素藏起來或停用的屬性（名稱一樣那一組：兩個不一定同時在）。</summary>
        internal static readonly HashSet<string> VaryProps = new(StringComparer.Ordinal) { "IsVisible", "IsEnabled", "Opacity" };

        /// <summary>樣式會設、而且會動到鍵盤停不停得到、在不在自動化樹上的屬性（鍵盤三組用）。</summary>
        internal static readonly HashSet<string> KeyProps = new(StringComparer.Ordinal)
        {
            "Focusable", "IsTabStop", "KeyboardNavigation.IsTabStop", "KeyboardNavigation.TabNavigation", "AutomationProperties.AccessibilityView",
        };

        /// <summary>這份樣式或 ControlTheme 自己的 <c>FocusAdorner</c> Setter（巢狀樣式裡的不算，那些各自是一份）。</summary>
        private static XElement? AdornerSetter(XElement styleOrTheme) =>
            styleOrTheme.Elements().SelectMany(c => c.Name.LocalName.EndsWith(".Setters", StringComparison.Ordinal) ? c.Elements() : [c])
                .FirstOrDefault(s => s.Name.LocalName == "Setter" && ((string?)s.Attribute("Property"))?.Trim() == "FocusAdorner");

        /// <summary>
        /// 選得到這個元素、而且設了 <c>FocusAdorner</c> 的樣式。<c>Certain</c>：一定套得到 —— 樣式就在元素自己或祖先的
        /// <c>.Styles</c> 裡（同一份檔），選擇器只有型別（可帶 <c>#名字</c>）。其餘（別的檔、ControlTheme、帶 class 或偽類、
        /// 後代選擇器）都只是「可能」：<see cref="Matches"/> 只看最後一段，選擇器讀得比實際寬。
        /// </summary>
        public List<(XElement Setter, XElement Owner, bool Certain)> AdornersFor(XElement e)
        {
            var found = new List<(XElement, XElement, bool)>();
            _adornerSelectors ??= new Selectors(this, _adorners.Select(a => a.Alternatives));
            foreach (var hit in _adornerSelectors.Hits(e))
            {
                var (_, setter, owner) = _adorners[hit.Entry];
                // ⚠ 比對的步數用完時「選得到」只是保守的猜測，不能當成一定套得到
                found.Add((setter, owner, !hit.Guessed && owner.Name == Ava + "Style" && hit.AnyPlain && Applies(owner, e)));
            }
            return found;
        }

        /// <summary>
        /// 整個專案的選擇器比對加起來最多看這麼多字。用完之後，型別對得上（或不限型別）的選項一律當成選得到 ——
        /// 跟 <see cref="AnyElement"/> 同一個方向：擋著比漏看安全。
        /// ⚠ 自動安全審查抓到的：展開的總字數有上限（<see cref="MaxTotalCharacters"/>），比對沒有 ——
        ///   每個元素都把幾百萬字的選項全部比一遍（元素數 × 選項字數）。現在照型別分好、同一種元素（型別、Classes、名字）只比一次，
        ///   真實專案離這個數字很遠。
        /// </summary>
        internal const long MaxMatchCharacters = 100_000_000;
        private long _matchSpent;
        private Selectors? _styleSelectors, _adornerSelectors, _focusSelectors;

        /// <summary>
        /// 一組樣式的選擇器，照「最後一段的型別」分好；同一種元素的答案記住。答案跟每一份逐一 <see cref="Matches"/> 逐字相同
        /// （型別對不上的 <see cref="Matches"/> 本來就回 false，含 <c>/template/</c> 的回 false、含 <c>:is(</c> 的回 true）。
        /// </summary>
        private sealed class Selectors
        {
            private readonly Scope _scope;
            private readonly Dictionary<string, List<(int Entry, string Alternative, bool Plain)>> _typed = new(StringComparer.Ordinal);
            private readonly List<(int Entry, string Alternative, bool Plain)> _untyped = [];
            private readonly List<(int Entry, bool Plain)> _always = [];
            private readonly bool _usesName;
            private readonly Dictionary<string, Hit[]> _memo = new(StringComparer.Ordinal);

            public readonly record struct Hit(int Entry, bool AnyPlain, bool Guessed);

            public Selectors(Scope scope, IEnumerable<string[]> entries)
            {
                _scope = scope;
                var i = 0;
                foreach (var alternatives in entries)
                {
                    foreach (var a in alternatives)
                    {
                        if (a.Contains("/template/", StringComparison.Ordinal)) continue;            // 選的是範本裡的零件：Matches 回 false
                        var plain = PlainType(a);
                        if (a.Contains(":is(", StringComparison.Ordinal)) { _always.Add((i, plain)); continue; }
                        if (a.Contains('#')) _usesName = true;
                        var type = TypeOf(a);
                        if (type.Length == 0) _untyped.Add((i, a, plain));
                        else
                        {
                            if (!_typed.TryGetValue(type, out var list)) _typed[type] = list = [];
                            list.Add((i, a, plain));
                        }
                    }
                    i++;
                }
            }

            /// <summary>跟 <see cref="Matches"/> 同一段：最後一段開頭的型別名（去掉 <c>ns|</c>）；空的是不限型別。</summary>
            private static string TypeOf(string alternative)
            {
                var last = alternative.Split([' ', '>'], StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
                var i = 0;
                while (i < last.Length && (char.IsLetterOrDigit(last[i]) || last[i] is '_' or '|')) i++;
                var type = last[..i];
                if (type.Contains('|')) type = type[(type.IndexOf('|') + 1)..];
                return type;
            }

            /// <summary>選得到 e 的那幾份（照原本的順序），每份記「選到的選項裡有沒有單純型別的」。</summary>
            public Hit[] Hits(XElement e)
            {
                var local = e.Name.LocalName;
                var classAttrs = string.Join(' ', e.Attributes().Select(a => a.Name.LocalName).Where(n => n.StartsWith("Classes.", StringComparison.Ordinal)));
                var signature = string.Join('\u0001', local, (string?)e.Attribute("Classes") ?? "\u0002", classAttrs, _usesName ? Markup.NameOf(e) ?? "\u0002" : "");
                if (_memo.TryGetValue(signature, out var known)) return known;

                var hits = new SortedDictionary<int, (bool AnyPlain, bool Guessed)>();
                foreach (var (entry, plain) in _always) Add(entry, plain, false);
                var candidates = _typed.TryGetValue(local, out var typed) ? _untyped.Concat(typed) : _untyped;
                foreach (var (entry, alternative, plain) in candidates)
                {
                    if (_scope._matchSpent > MaxMatchCharacters) { Add(entry, plain, true); continue; }
                    _scope._matchSpent += alternative.Length;
                    if (Matches(alternative, e)) Add(entry, plain, false);
                }
                return _memo[signature] = [.. hits.Select(h => new Hit(h.Key, h.Value.AnyPlain, h.Value.Guessed))];

                void Add(int entry, bool plain, bool guessed)
                {
                    hits[entry] = hits.TryGetValue(entry, out var was) ? (was.AnyPlain || plain, was.Guessed || guessed) : (plain, guessed);
                }
            }
        }

        private static bool PlainType(string alternative) =>
            System.Text.RegularExpressions.Regex.IsMatch(alternative.Trim(), @"^[A-Za-z_][A-Za-z0-9_|]*(#[A-Za-z0-9_-]+)?$");

        private static bool Applies(XElement style, XElement e) =>
            style.Parent is { } list && list.Name.LocalName.EndsWith(".Styles", StringComparison.Ordinal)
            && list.Parent is { } host && (host == e || e.Ancestors().Contains(host));

        /// <summary>
        /// 專案裡有 <c>:focus</c>／<c>:focus-visible</c>／<c>:focus-within</c> 的樣式選得到它（<c>/template/</c> 之前那一段選它就算）——
        /// 那份樣式可能自己畫焦點（Fc_FocusVisibleStyle 量到看得見）。
        /// </summary>
        public bool FocusStyleMayApply(XElement e)
        {
            _focusSelectors ??= new Selectors(this, _focusStyles.Select(alternatives => alternatives.Select(a =>
            {
                var cut = a.IndexOf("/template/", StringComparison.Ordinal);
                return cut < 0 ? a : a[..cut].Trim();
            }).ToArray()));
            return _focusSelectors.Hits(e).Length > 0;
        }

        /// <summary>選得到 e 的那幾份樣式（照原本的順序）。</summary>
        private IEnumerable<(string[] Alternatives, HashSet<string> Sets)> StylesMatching(XElement e)
        {
            _styleSelectors ??= new Selectors(this, _styles.Select(s => s.Alternatives));
            return _styleSelectors.Hits(e).Select(h => _styles[h.Entry]);
        }

        /// <summary>這份樣式設的屬性；一個名稱相關的都沒有就回 null（那份樣式跟這條規則無關）。</summary>
        private static HashSet<string>? SetsOf(XElement styleOrTheme)
        {
            var sets = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in styleOrTheme.Elements().SelectMany(c => c.Name.LocalName.EndsWith(".Setters", StringComparison.Ordinal) ? c.Elements() : [c]))
                if (s.Name.LocalName == "Setter" && (string?)s.Attribute("Property") is { } p)
                    sets.Add(p.Trim());
            return sets.Overlaps(NameProps) || sets.Overlaps(SizeProps) || sets.Overlaps(VaryProps) || sets.Overlaps(KeyProps) ? sets : null;
        }

        /// <summary>選擇器展開超過這兩個上限就當成「什麼都可能選到」（見 <see cref="AnyElement"/>）。</summary>
        internal const int MaxAlternatives = 256, MaxSelectorLength = 4096;

        /// <summary>
        /// 整個專案所有展開加起來的字數上限。⚠ 上面兩個是**每一份樣式**的上限，而一份樣式卡在上限邊緣
        /// （255 條 × 4 KB）就有 1 MB；幾千份這樣的兄弟樣式照樣吃光記憶體（自動安全審查第二次抓到的）。
        /// 用完之後每一份都回 <see cref="AnyElement"/> —— 擋著，往保守那邊。真實專案離這個數字很遠。
        /// </summary>
        internal const long MaxTotalCharacters = 4_000_000;

        /// <summary>展開的記憶與總預算：每個外層樣式只展開一次，全部加起來不超過 <see cref="MaxTotalCharacters"/>。</summary>
        internal sealed class Expansion
        {
            public Dictionary<XElement, string[]> Memo { get; } = [];
            public long Spent { get; set; }
        }

        /// <summary><see cref="Matches"/> 一律回 true 的選擇器：讀不準的時候擋著，比漏看安全。</summary>
        internal const string AnyElement = ":is(*)";

        /// <summary>
        /// 巢狀樣式的 <c>^</c> 換成外層的選擇器；ControlTheme 裡的換成它的 TargetType。
        /// ⚠ **要有上限**：每一層的逗號選項會跟外層的相乘，一個選項裡還可以有好幾個 <c>^</c>，
        /// 所以幾 KB 的 XAML 就能展開成指數多個、指數長的字串（解析器的深度上限擋不住，因為每一層都很淺）。
        /// 超過 <see cref="MaxAlternatives"/> 或 <see cref="MaxSelectorLength"/> 就回 <see cref="AnyElement"/>，
        /// 那份樣式會擋住所有它可能碰到的元素 —— 往保守那邊。每個外層樣式只展開一次（<paramref name="memo"/>）。
        /// </summary>
        internal static string[] Effective(XElement style, string selector, Expansion memo)
        {
            if (memo.Memo.TryGetValue(style, out var known)) return known;
            var result = memo.Spent > MaxTotalCharacters ? [AnyElement] : Expand(style, selector, memo);
            memo.Spent += result.Sum(r => (long)r.Length);
            memo.Memo[style] = result;
            return result;
        }

        private static string[] Expand(XElement style, string selector, Expansion memo)
        {
            if (selector.Length > MaxSelectorLength) return [AnyElement];
            var parts = selector.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > MaxAlternatives) return [AnyElement];
            if (!selector.Contains('^')) return parts;
            var parent = style.Ancestors().FirstOrDefault(a => a.Name == Ava + "Style" || a.Name == Ava + "ControlTheme");
            var outer = parent is null ? [""]
                : parent.Name == Ava + "ControlTheme" ? [Markup.TypeName((string?)parent.Attribute("TargetType")) ?? ""]
                : (string?)parent.Attribute("Selector") is { } ps ? Effective(parent, ps, memo) : [""];
            if (outer.Contains(AnyElement) || (long)parts.Length * outer.Length > MaxAlternatives) return [AnyElement];
            var result = new List<string>(parts.Length * outer.Length);
            foreach (var p in parts)
            {
                var hats = p.Count(c => c == '^');
                foreach (var o in outer)
                {
                    if (p.Length + (long)hats * o.Length > MaxSelectorLength) return [AnyElement];
                    result.Add(p.Replace("^", o, StringComparison.Ordinal));
                }
            }
            return [.. result];
        }

        public string? ThemeReason(string file)
        {
            var rel = file.Replace('\\', '/');
            string? best = null;
            foreach (var dir in _apps.Keys)
                if ((dir.Length == 0 || rel.StartsWith(dir + "/", StringComparison.Ordinal)) && (best is null || dir.Length > best.Length))
                    best = dir;
            return best is null ? NoAppHint : _apps[best];
        }

        /// <summary>
        /// 這份專案的樣式可能替這個元素設 <paramref name="property"/> 嗎（本地沒寫的時候才問）。
        /// 換掉 Template／Theme 的樣式也算會動最小尺寸（主題的下限就是預設樣式的 Setter）。
        /// </summary>
        public bool StyleMaySet(XElement e, string property)
        {
            foreach (var (_, sets) in StylesMatching(e))
            {
                if (sets.Contains(property)) return true;
                if (property is "MinWidth" or "MinHeight" && (sets.Contains("Template") || sets.Contains("Theme"))) return true;
            }
            return false;
        }

        public string? ThemeOf(string file) =>
            ThemeReason(file) is null && AppOf(file.Replace('\\', '/')) is { } app ? _themes[app] : null;

        public string? ThemeOf(XElement e) => e.Document is { } doc && _files.TryGetValue(doc, out var file) ? ThemeOf(file) : null;

        public bool ReplacesTheme(string control) => _typedThemes.Contains(control);

        /// <summary>
        /// 這個元素在 UrsaSemiTheme 底下、放在它的 ToolBar 或 ButtonGroup 裡，而那裡的樣式會設它的哪些屬性（<see cref="AvaloniaNames.UrsaRestyles"/>）；
        /// 不是就 null。⚠ 只看 Ursa 命名空間的祖先 —— 專案自己同名的 ToolBar 不是。
        /// </summary>
        public HashSet<string>? UrsaRestyle(XElement e)
        {
            if (e.Name.Namespace != Ava || e.Document is not { } doc || !_files.TryGetValue(doc, out var file)) return null;
            if (AppOf(file.Replace('\\', '/')) is not { } app || !_ursa.Contains(app)) return null;
            HashSet<string>? sets = null;
            foreach (var a in e.Ancestors())
                if (a.Name.Namespace == AvaloniaNames.UrsaNamespace && AvaloniaNames.UrsaRestyles.TryGetValue((a.Name.LocalName, e.Name.LocalName), out var props))
                    (sets ??= new HashSet<string>(StringComparer.Ordinal)).UnionWith(props);
            return sets;
        }

        /// <summary>專案的樣式可能把這個元素藏起來、停用、調成透明嗎（名稱一樣那一組用）。</summary>
        public bool StyleMayHide(XElement e) =>
            StylesMatching(e).Any(s => s.Sets.Overlaps(VaryProps));

        public string? DensityReason(string file)
        {
            var rel = file.Replace('\\', '/');
            string? best = null;
            foreach (var dir in _density.Keys)
                if ((dir.Length == 0 || rel.StartsWith(dir + "/", StringComparison.Ordinal)) && (best is null || dir.Length > best.Length))
                    best = dir;
            // ⚠ 要跟 ThemeReason 選到同一個 App：外層 App 設了 Compact、內層 App 沒設的時候，內層的檔不算
            return best is null || AppOf(rel) != best ? null : _density[best];
        }

        private string? AppOf(string rel)
        {
            string? best = null;
            foreach (var dir in _apps.Keys)
                if ((dir.Length == 0 || rel.StartsWith(dir + "/", StringComparison.Ordinal)) && (best is null || dir.Length > best.Length))
                    best = dir;
            return best;
        }

        public bool StyleMayChange(XElement e)
        {
            foreach (var (_, sets) in StylesMatching(e))
            {
                foreach (var p in sets)
                {
                    if (!NameProps.Contains(p)) continue;
                    if (p is "Template" or "Theme") return true;
                    // 本地值贏過樣式（Avalonia 的優先序）；本地沒寫才可能被樣式換掉
                    if (e.Attribute(p) is null && Prop(e, p) is null) return true;
                }
            }
            return false;
        }

        /// <summary>選擇器的最後一段會不會選到這個元素。讀不懂的一律當成會（擋著比漏看安全）。</summary>
        internal static bool Matches(string alternative, XElement e)
        {
            if (alternative.Contains("/template/", StringComparison.Ordinal)) return false;   // 選的是範本裡的零件
            if (alternative.Contains(":is(", StringComparison.Ordinal)) return true;
            var last = alternative.Split([' ', '>'], StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
            var i = 0;
            while (i < last.Length && (char.IsLetterOrDigit(last[i]) || last[i] is '_' or '|')) i++;
            var type = last[..i];
            if (type.Contains('|')) type = type[(type.IndexOf('|') + 1)..];
            if (type.Length > 0 && type != e.Name.LocalName) return false;
            var rest = last[i..];
            // :not(...) 裡的條件不看
            var depth = 0;
            var plain = new System.Text.StringBuilder();
            foreach (var ch in rest)
            {
                if (ch == '(') depth++;
                else if (ch == ')') depth--;
                else if (depth == 0) plain.Append(ch);
            }
            var tokens = System.Text.RegularExpressions.Regex.Matches(plain.ToString(), @"([.#:])([A-Za-z0-9_-]+)");
            var classes = (string?)e.Attribute("Classes");
            var unknownClasses = classes is not null && Markup.IsMarkup(classes);
            var have = new HashSet<string>((classes ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
            foreach (var a in e.Attributes()) if (a.Name.LocalName.StartsWith("Classes.", StringComparison.Ordinal)) have.Add(a.Name.LocalName["Classes.".Length..]);
            foreach (System.Text.RegularExpressions.Match m in tokens)
            {
                var v = m.Groups[2].Value;
                if (m.Groups[1].Value == "." && !unknownClasses && !have.Contains(v)) return false;
                if (m.Groups[1].Value == "#" && Markup.NameOf(e) is { } n && n != v) return false;
            }
            return true;
        }

        private static string Dir(string rel)
        {
            var slash = rel.LastIndexOf('/');
            return slash < 0 ? "" : rel[..slash];
        }

        /// <summary>
        /// Semi 的 DataGrid、ColorPicker 用 StyleInclude 引進來的寫法（v2rayN：<c>avares://Semi.Avalonia.DataGrid/Index.axaml</c>）：
        /// 跟 <c>DataGridSemiTheme</c>、<c>ColorPickerSemiTheme</c> 引的是同一批資源（原始碼對過），所以跟它們一樣算附屬主題。
        /// </summary>
        private static bool SemiInclude(string? source) =>
            source?.Trim() is { } s
            && (s.Equals("avares://Semi.Avalonia.DataGrid/Index.axaml", StringComparison.OrdinalIgnoreCase)
                || s.Equals("avares://Semi.Avalonia.ColorPicker/Index.axaml", StringComparison.OrdinalIgnoreCase));

        /// <summary>樣式引用的路徑在不在掃描範圍裡（跟 XamlFit 的 AvaloniaProject.Inside 同一套比法）。</summary>
        private static bool Inside(string? source, List<string> rels)
        {
            if (string.IsNullOrWhiteSpace(source)) return false;
            var s = source.Trim();
            if (s.StartsWith("avares://Avalonia.Themes.Fluent/", StringComparison.OrdinalIgnoreCase)) return true;
            if ((s.StartsWith("avares://Avalonia.Controls.DataGrid/", StringComparison.OrdinalIgnoreCase)
                 || s.StartsWith("avares://Avalonia.Controls.ColorPicker/", StringComparison.OrdinalIgnoreCase)
                 || s.StartsWith("avares://Avalonia.Controls.TreeDataGrid/", StringComparison.OrdinalIgnoreCase))
                && s.Contains("Fluent", StringComparison.OrdinalIgnoreCase))
                return true;
            if (s.StartsWith("avares://", StringComparison.OrdinalIgnoreCase))
            {
                var slash = s.IndexOf('/', "avares://".Length);
                if (slash < 0) return false;
                s = s[slash..];
            }
            s = s.TrimStart('/');
            if (s.Length == 0) return false;
            return rels.Any(r => r.EndsWith("/" + s, StringComparison.OrdinalIgnoreCase) || r.Equals(s, StringComparison.OrdinalIgnoreCase));
        }
    }
}

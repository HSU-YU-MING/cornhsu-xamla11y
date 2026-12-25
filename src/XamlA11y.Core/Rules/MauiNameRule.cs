using System.Runtime.CompilerServices;
using System.Xml.Linq;
using XamlA11y.Core.Analysis;
using XamlA11y.Core.Xaml;

namespace XamlA11y.Core.Rules;

/// <summary>
/// **.NET MAUI 的檔上，哪幾組檢查真的跑過。** 給 `Trust` 與報告算「N 組跑了、M 組沒跑」用。
/// 名稱那四組是 <c>facts/maui-names.txt</c>，其餘七組是 <c>facts/maui-measure.txt</c>（Measure.xaml），都是 Windows 上量的。
/// ⚠ 有三組在 MAUI 上**跑了但永遠沒有候選**（量出來的，不是沒做）：tab-order 與 silent-stops 要作者寫得出「讓它停／不停」，
///   而 MAUI 10 沒有 IsTabStop、TabIndex；focus 要作者寫得出「關掉焦點框」，而 MAUI 沒有那個開關（透明底、無框線、
///   Focused 視覺狀態量過都還看得見）。**不要為了讓那道門不開火往這裡加**，也不要因為它們沒候選就拿掉。
/// </summary>
public static class MauiRules
{
    public static readonly string[] Ran = [.. WinUiNameRule.Reports, Checks.TargetSize, Checks.Mouse, Checks.TabOrder, Checks.SilentStops, Checks.Focus, Checks.VisibleText, Checks.SameNames];
}

/// <summary>
/// .NET MAUI 的名稱規則（Windows 上的答案）。每一條都對應 <see cref="MauiNames"/> 那張量到的表；沒量過的一律 <c>Blocked</c>。
/// 名稱的優先序是量出來的：<c>SemanticProperties.Description</c>（不是空字串）贏過一切，沒有才看那個型別自己的那一格。
/// </summary>
internal static class MauiNameRule
{
    private static readonly XNamespace Maui = MauiNames.Ns;
    private static readonly XName XKey = XName.Get("Key", MauiNames.XamlNamespace);

    // ── 擋著、不判的理由（每一句都要在 Zh.Reasons 裡有對應，MauiNameTests 從原始碼抽出來查）──
    private const string ForeignHint = "a control from another namespace that shares a .NET MAUI control's name; not measured";
    private const string TemplatePartHint = "a part of a control template or a style; not measured on .NET MAUI";
    private const string UnmeasuredHint = "a .NET MAUI control no oracle probe has measured yet";
    private const string OtherMenuItemHint = "a .NET MAUI MenuItem outside a cell's ContextActions or a Shell's flyout has not been measured";
    private const string ShellTemplateResourceHint = "its Shell.MenuItemTemplate is a binding, a resource or a selector this tool does not follow";
    private const string ShellTemplateRootHint = "the root of its Shell.MenuItemTemplate is a kind whose item names have not been measured";
    private const string MarkupHint = "the text comes from a binding or a resource this tool does not resolve";
    private const string PlatformHint = "the value is set per platform or in an element this tool does not read";
    private const string StyleHint = "a style in this project may set its text, content, template or SemanticProperties.Description";
    private const string OutsideStyleHint = "its style is not in the scanned files";
    private const string OwnTemplateHint = "it sets its own ControlTemplate, which may draw different text";
    private const string ContentElementHint = "its content is an element other than a Label or a layout, which has not been measured";
    private const string TreeBoundHint = "whether it is in the accessibility tree is decided at run time";
    private const string ItemDataHint = "the items are read from the data itself (ToString) at run time, which the XAML cannot tell";
    private const string ItemTemplateResourceHint = "its ItemTemplate is a resource or a selector this tool does not follow";
    private const string ItemRootHint = "the root of its ItemTemplate is a kind whose item names have not been measured";
    private const string UnrealizableHint = "a .NET MAUI control the oracle probed but could not get onto the UIA tree on Windows";
    private const string CellOutsideHint = "a cell outside a TableView has not been measured on .NET MAUI";
    private const string CellDescHint = "SemanticProperties.Description on an EntryCell has not been measured";
    private const string CellsNotInXamlHint = "its cells are not written in the XAML";
    private const string CustomRootHint = "the root of its ItemTemplate is a control of its own, which may set SemanticProperties.Description on itself";

    // ── 「沒有名稱」後面接的那一句 ──
    private const string AutomationHint = "AutomationProperties.Name and LabeledBy do nothing in .NET MAUI on Windows; use SemanticProperties.Description";
    private const string TipHint = "ToolTipProperties.Text does not become the name in .NET MAUI on Windows";
    private const string HintHint = "SemanticProperties.Hint is read as help text, not as the name; use SemanticProperties.Description";
    private const string NoTextHint = "this kind has no text of its own in .NET MAUI, so set SemanticProperties.Description";
    private const string ImageHint = "an image is not a name; set Text or SemanticProperties.Description";
    private const string RadioLayoutHint = "only a string or a single Label as Content becomes a RadioButton's name in .NET MAUI";
    private const string StepperHint = "its two buttons are read as \"-\" and \"+\"; set SemanticProperties.Description";
    private const string TextNotNameHint = "the typed Text is not its name; set Placeholder or SemanticProperties.Description";
    private const string SelectedNotNameHint = "the selected item is not its name; set Title or SemanticProperties.Description";
    private const string TextOnlyHint = "only Text names it in .NET MAUI on Windows; SemanticProperties.Description, AutomationProperties.Name and ToolTipProperties.Text do nothing on it";
    private const string IconHint = "an icon is not a name; set Text";
    private const string ShellTextHint = "only Text names a Shell flyout item in .NET MAUI on Windows; set Text";
    private const string ShellTemplateHint = "set SemanticProperties.Description on the root of Shell.MenuItemTemplate";
    private const string TableHint = "set SemanticProperties.Description";
    private const string EntryCellHint = "its Label and Placeholder are not the name";

    internal static string? CheckOf(string control) =>
        MauiNames.Inputs.Contains(control) ? Checks.InputNames
        : MauiNames.Lists.Contains(control) ? Checks.ListNames
        : MauiNames.Interactive.Contains(control) || MauiNames.Unmeasured.Contains(control) || MauiNames.Unrealizable.Contains(control) ? Checks.ControlNames
        : null;

    private static Kind KindOf(string check) =>
        check == Checks.InputNames ? Kinds.InputNoName
        : check == Checks.ListNames ? Kinds.ListNoName
        : Kinds.MissingName;

    public static void Check(Context ctx, XElement e)
    {
        var control = e.Name.LocalName;
        var check = CheckOf(control);
        if (check is null) return;

        if (e.Name.Namespace != Maui) { ctx.Blocked(check, e, ForeignHint); return; }
        if (e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "Setter"))
        {
            ctx.Blocked(check, e, TemplatePartHint);
            return;
        }
        // AutomationProperties.IsInAccessibleTree="False"：不在樹上（P_ButtonNotInTree），沒有名稱可言 → 不是候選
        var inTree = (string?)e.Attribute("AutomationProperties.IsInAccessibleTree");
        if (inTree is not null && inTree.Trim().Equals("False", StringComparison.OrdinalIgnoreCase)) return;
        // IsVisible="False" 也一樣不在樹上（P_ButtonInvisible）。綁定的照判：看得見的時候就要有名稱
        if (((string?)e.Attribute("IsVisible"))?.Trim().Equals("False", StringComparison.OrdinalIgnoreCase) == true) return;
        if (Markup.IsMarkup(inTree)) { ctx.NotJudged(check, e, TreeBoundHint); return; }

        if (MauiNames.Unmeasured.Contains(control)) { ctx.Blocked(check, e, UnmeasuredHint); return; }
        // 量的是格子的 ContextActions（menu|cell）與 Shell 的側邊選單（facts/maui-shell.txt）；其餘的地方沒量過
        if (control == "MenuItem" && e.Parent?.Name.LocalName.EndsWith(".ContextActions", StringComparison.Ordinal) != true)
        {
            if (ShellOf(e) is not { } shell) { ctx.Blocked(check, e, OtherMenuItemHint); return; }
            // FlyoutBehavior="Disabled"：沒有側邊選單，一個項目都不在樹上（shell|disabled[count]|0 items）。綁定的照判：出現的時候就要有名稱
            if (MauiNames.FlyoutDisabled(shell)) return;
        }
        if (MauiNames.Unrealizable.Contains(control)) { ctx.Blocked(check, e, UnrealizableHint); return; }
        var source = MauiNames.Sources[control];
        // 次要的工具列項目收在「其他選項」那個選單裡，選單沒打開就不實體化（peer|P_TbSecondary|absent）
        if (control == "ToolbarItem" && (string?)e.Attribute("Order") is { } order)
        {
            if (Markup.IsMarkup(order)) { ctx.Blocked(check, e, MarkupHint); return; }
            if (order.Trim().Equals("Secondary", StringComparison.OrdinalIgnoreCase)) { ctx.Blocked(check, e, UnrealizableHint); return; }
        }
        // 格子只在 TableView 裡量過（ListView 的 ItemTemplate 裡的格子念資料，那是 ListView 那一段的事）
        if (source == MauiSource.CellTypeName && !e.Ancestors(Maui + "TableView").Any()) { ctx.Blocked(check, e, CellOutsideHint); return; }

        var styles = Styles.Of(ctx.Project);
        if (styles.Why(e) is { } styled) { ctx.Blocked(check, e, styled); return; }
        if (e.Attribute("ControlTemplate") is not null || Prop(e, "ControlTemplate") is not null) { ctx.Blocked(check, e, OwnTemplateHint); return; }

        NameOf(ctx, e, control, check, source);
        if (MauiNames.TemplatedItems.Contains(control) || control == "ListView") Items(ctx, e, control, styles);
        if (control == "TableView") TableCells(ctx, e);
    }

    /// <summary>
    /// TableView 的格子（item-names）：每一格都念自己的型別名（item|C_Table），Text、Detail、Description 都不算，
    /// 所以這裡**沒有一個屬性修得好**。一個 TableView 報一次，念的是第一格的型別名。
    /// </summary>
    private static void TableCells(Context ctx, XElement e)
    {
        const string check = Checks.ItemNames;
        var cells = e.Descendants().Where(d => d.Name.Namespace == Maui && d.Parent?.Name.LocalName == "TableSection").ToList();
        if (cells.Count == 0) { ctx.NotJudged(check, e, CellsNotInXamlHint); return; }
        var first = cells[0].Name.LocalName;
        if (!MauiNames.Cells.Contains(first)) { ctx.Blocked(check, e, ItemRootHint); return; }
        var spoken = MauiNames.CellTypePrefix + first;
        ctx.Report(Kinds.ItemTypeName, e,
            $"<TableView> cells are read as their type name ({spoken}) on Windows, whatever Text, Detail or Description they set; no property changes that",
            check: check, control: "TableView", spokenName: spoken);
    }

    private static void NameOf(Context ctx, XElement e, string control, string check, MauiSource source)
    {
        // 工具列與選單的項目：Description 也不算，只有 Text（P_TbTextDesc 念的是 Text、P_TbIconDesc 是空的）
        if (source == MauiSource.TextOnly) { TextOnly(ctx, e, control, check); return; }
        if (source == MauiSource.CellTypeName)
        {
            if (e.Attribute("SemanticProperties.Description") is not null || Prop(e, "SemanticProperties.Description") is not null) { ctx.Blocked(check, e, CellDescHint); return; }
            TypeName(ctx, e, control, check, MauiNames.CellTypePrefix + control, EntryCellHint);
            return;
        }
        // SemanticProperties.Description 贏過一切（P_ButtonDesc、P_EntryDesc、P_PickerDesc、P_RadioDesc…）
        var desc = Value(e, "SemanticProperties.Description");
        if (desc.Why is not null) { ctx.Blocked(check, e, desc.Why); return; }
        if (MauiNames.DescriptionCounts(desc.Text)) { Say(ctx, e, control, check, desc.Text!); return; }

        switch (source)
        {
            case MauiSource.SelfNaming:
                ctx.Pass(check, e);
                return;
            case MauiSource.Text:
                {
                    var text = Value(e, "Text");
                    if (text.Why is not null) { ctx.Blocked(check, e, text.Why); return; }
                    if (!string.IsNullOrEmpty(text.Text)) { Say(ctx, e, control, check, text.Text); return; }
                    var image = e.Attribute("ImageSource") is not null || Prop(e, "ImageSource") is not null;
                    Missing(ctx, e, control, check, image ? ImageHint : null);
                    return;
                }
            case MauiSource.Placeholder:
                {
                    var p = Value(e, "Placeholder");
                    if (p.Why is not null) { ctx.Blocked(check, e, p.Why); return; }
                    if (!string.IsNullOrEmpty(p.Text)) { Say(ctx, e, control, check, p.Text); return; }
                    Missing(ctx, e, control, check, e.Attribute("Text") is not null ? TextNotNameHint : null);
                    return;
                }
            case MauiSource.Title:
                {
                    var t = Value(e, "Title");
                    if (t.Why is not null) { ctx.Blocked(check, e, t.Why); return; }
                    if (!string.IsNullOrEmpty(t.Text)) { Say(ctx, e, control, check, t.Text); return; }
                    var selected = e.Attribute("SelectedIndex") is not null || e.Attribute("SelectedItem") is not null;
                    Missing(ctx, e, control, check, selected ? SelectedNotNameHint : null);
                    return;
                }
            case MauiSource.Content:
                RadioContent(ctx, e, control, check);
                return;
            case MauiSource.Stepper:
                Missing(ctx, e, control, check, StepperHint);
                return;
            case MauiSource.List:
                Missing(ctx, e, control, check);
                return;
            case MauiSource.Table:
                TypeName(ctx, e, control, check, MauiNames.TableTypeName, TableHint);
                return;
            default:
                Missing(ctx, e, control, check, NoTextHint);
                return;
        }
    }

    private static void TextOnly(Context ctx, XElement e, string control, string check)
    {
        if (control == "MenuItem" && ShellOf(e) is { } shell) { ShellItem(ctx, e, check, shell); return; }
        var text = Value(e, "Text");
        if (text.Why is not null) { ctx.Blocked(check, e, text.Why); return; }
        if (!string.IsNullOrEmpty(text.Text)) { Say(ctx, e, control, check, text.Text); return; }
        var tried = e.Attribute("SemanticProperties.Description") is not null || Prop(e, "SemanticProperties.Description") is not null
            || e.Attribute("AutomationProperties.Name") is not null || e.Attribute("ToolTipProperties.Text") is not null;
        var icon = e.Attribute("IconImageSource") is not null || Prop(e, "IconImageSource") is not null;
        Missing(ctx, e, control, check, tried ? TextOnlyHint : icon ? IconHint : null, own: true);
    }

    /// <summary>
    /// <c>MenuItem</c> 是 Shell 的直接子元素（或在 <c>Shell.Items</c> 裡）→ 那個 Shell；其餘 null。
    /// ⚠ 只認 MAUI 自己的 <c>Shell</c>：專案的 Shell 子類別當根元素的（<c>local:AppShell</c>）可能自己換範本，沒量過。
    /// </summary>
    private static XElement? ShellOf(XElement e)
    {
        var parent = e.Parent;
        if (parent?.Name == Maui + "Shell.Items") parent = parent.Parent;
        return parent?.Name == Maui + "Shell" ? parent : null;
    }

    /// <summary>
    /// Shell 側邊選單的項目（facts/maui-shell.txt）。預設的樣子只認 Text，**沒有字的念型別名、不是空的**
    /// （shell|locked[3]／[6]／[9]），Description、AutomationProperties.Name、ToolTipProperties.Text 都沒作用。
    /// 換了 <c>Shell.MenuItemTemplate</c>：每一項念型別名（shell|template），除非範本最外層有 Description（shell|template-desc）。
    /// </summary>
    private static void ShellItem(Context ctx, XElement e, string check, XElement shell)
    {
        const string control = "MenuItem";
        var attr = (string?)shell.Attribute("MenuItemTemplate") ?? (string?)shell.Attribute("Shell.MenuItemTemplate");
        var slot = Prop(shell, "Shell.MenuItemTemplate");
        if (attr is not null || slot is not null)
        {
            var template = slot?.Elements().SingleOrDefault() is { } only && only.Name == Maui + "DataTemplate" ? only : null;
            if (template is null) { ctx.Blocked(check, e, ShellTemplateResourceHint); return; }
            var root = template.Elements().FirstOrDefault(c => !Markup.IsPropertyElement(c));
            if (root is null) { ctx.Blocked(check, e, ShellTemplateRootHint); return; }
            // 範本的資料就是這個 MenuItem 自己，所以綁 Text 的 Description 讀得到值：那一項沒有字就念回型別名（shell|template-desc[3]）。
            // 字面值照算（寫在用的地方的是本地值，專案自己的控制項也一樣）；綁別的擋著
            var desc = (string?)root.Attribute("SemanticProperties.Description");
            if (MauiNames.DescriptionCounts(desc))
            {
                if (!Markup.IsMarkup(desc)) { ctx.Pass(check, e); return; }
                if (!BindsText(desc!)) { ctx.Blocked(check, e, MarkupHint); return; }
                var bound = Value(e, "Text");
                if (bound.Why is not null) { ctx.Blocked(check, e, bound.Why); return; }
                if (!string.IsNullOrEmpty(bound.Text)) { Say(ctx, e, control, check, bound.Text); return; }
                TypeName(ctx, e, control, check, MauiNames.ShellItemTypeName, ShellTextHint);
                return;
            }
            if (root.Name != Maui + "Grid") { ctx.Blocked(check, e, ShellTemplateRootHint); return; }
            if (Styles.Of(ctx.Project).Why(root) is { } styled) { ctx.Blocked(check, e, styled); return; }
            TypeName(ctx, e, control, check, MauiNames.ShellItemTypeName, ShellTemplateHint);
            return;
        }
        var text = Value(e, "Text");
        if (text.Why is not null) { ctx.Blocked(check, e, text.Why); return; }
        if (!string.IsNullOrEmpty(text.Text)) { Say(ctx, e, control, check, text.Text); return; }
        var tried = e.Attribute("SemanticProperties.Description") is not null || Prop(e, "SemanticProperties.Description") is not null
            || e.Attribute("AutomationProperties.Name") is not null || e.Attribute("ToolTipProperties.Text") is not null;
        var icon = e.Attribute("IconImageSource") is not null || Prop(e, "IconImageSource") is not null;
        TypeName(ctx, e, control, check, MauiNames.ShellItemTypeName, tried ? TextOnlyHint : icon ? IconHint : ShellTextHint);
    }

    /// <summary><c>{Binding Text}</c>／<c>{Binding Path=Text}</c>：只認這兩種寫法，其餘（轉換器、別的路徑、別的來源）都不算。</summary>
    private static bool BindsText(string markup) =>
        Markup.ExtensionName(markup) == "Binding"
        && Markup.ExtensionBody(markup).Trim() is "Text" or "Path=Text";

    /// <summary>名稱不是空的、是一個型別名（TableView、EntryCell）：螢幕閱讀器念出來的是那串字，不是「沒有名稱」。</summary>
    private static void TypeName(Context ctx, XElement e, string control, string check, string spoken, string hint) =>
        ctx.Report(KindOf(check), e, $"<{control}> is read as its type name ({spoken}) on Windows; {hint}", check: check, control: control, spokenName: spoken);

    /// <summary>
    /// RadioButton：字串的 Content 是名稱（P_RadioText），內容是一個 Label 時是那個 Label 的字（P_RadioView）；
    /// 內容是版面（圖示＋字 P_RadioIconText、兩個 Label P_RadioTwoLabels）名稱是空的。其他元素沒量過。
    /// </summary>
    private static void RadioContent(Context ctx, XElement e, string control, string check)
    {
        // ⚠ 屬性元素 <RadioButton.Content> 裡放元素是常見寫法（P_RadioView），不能走 Value 那條「元素 = 讀不懂」
        var attr = (string?)e.Attribute("Content");
        if (attr is not null)
        {
            if (Markup.IsMarkup(attr)) { ctx.Blocked(check, e, MarkupHint); return; }
            if (Markup.Literal(attr).Length > 0) { Say(ctx, e, control, check, Markup.Literal(attr)); return; }
        }
        var slot = Prop(e, "Content");
        if (slot is not null && !slot.HasElements && slot.Value.Length > 0) { Say(ctx, e, control, check, slot.Value); return; }
        var kids = slot is not null ? slot.Elements().ToList() : Markup.ContentElements(e);
        if (kids.Count == 0) { Missing(ctx, e, control, check); return; }
        if (kids.Count > 1) { Missing(ctx, e, control, check, RadioLayoutHint); return; }
        var only = kids[0];
        if (only.Name.Namespace != Maui) { ctx.Blocked(check, e, ContentElementHint); return; }
        if (only.Name.LocalName == "Label")
        {
            var t = Value(only, "Text");
            if (t.Why is not null) { ctx.Blocked(check, e, t.Why); return; }
            if (!string.IsNullOrEmpty(t.Text)) { Say(ctx, e, control, check, t.Text); return; }
            Missing(ctx, e, control, check);
            return;
        }
        if (only.Name.LocalName.EndsWith("Layout", StringComparison.Ordinal) || only.Name.LocalName is "Grid" or "FlexLayout")
        {
            Missing(ctx, e, control, check, RadioLayoutHint);
            return;
        }
        ctx.Blocked(check, e, ContentElementHint);
    }

    /// <summary>
    /// 項目的名稱（item-names）。CollectionView／CarouselView 的項目由 ItemTemplate 畫：範本最外層沒有
    /// Description 時每一項都念型別名（量過的最外層見 <see cref="MauiNames.TypeNameRoots"/>）；
    /// 最外層有 Description 時念那一段（綁定也一樣：綁的就是那一項的字）。ListView 的項目念資料自己。
    /// </summary>
    private static void Items(Context ctx, XElement e, string control, Styles styles)
    {
        const string check = Checks.ItemNames;
        if (control == "ListView") { ctx.NotJudged(check, e, ItemDataHint); return; }

        var attr = (string?)e.Attribute("ItemTemplate");
        var slot = Prop(e, "ItemTemplate");
        XElement? template = null;
        if (slot is not null)
            template = slot.Elements().SingleOrDefault() is { } only && only.Name == Maui + "DataTemplate" ? only : null;
        else if (attr is not null)
            template = Resource(e, attr);
        if (slot is null && attr is null) { ctx.NotJudged(check, e, ItemDataHint); return; }
        if (template is null) { ctx.Blocked(check, e, ItemTemplateResourceHint); return; }

        var root = template.Elements().FirstOrDefault(c => !Markup.IsPropertyElement(c));
        // 專案自己的 ContentView 子類別沒有 Description 時一樣念型別名（C_RootCustom），有的話念它（C_RootCustomDesc）——
        // 但它可以在自己的類別裡設 Description，那一段這支不跟，所以擋著、理由講這一件
        if (root is null) { ctx.Blocked(check, e, ItemRootHint); return; }
        if (root.Name.Namespace != Maui)
        {
            // 寫在用的地方的 Description 是本地值，贏過類別自己設的（C_RootCustomDesc 念的就是它）
            if (MauiNames.DescriptionCounts((string?)root.Attribute("SemanticProperties.Description"))) ctx.Pass(check, e);
            else ctx.Blocked(check, e, CustomRootHint);
            return;
        }
        var desc = Value(root, "SemanticProperties.Description");
        if (desc.Why == PlatformHint) { ctx.Blocked(check, e, desc.Why); return; }
        // 綁定的 Description 也算：那一項念的就是綁的那段字（C_CollectionTemplateDesc、C_RootStackDesc…）
        if (MauiNames.DescriptionCounts((string?)root.Attribute("SemanticProperties.Description"))) { ctx.Pass(check, e); return; }
        if (styles.Why(root) is { } styled) { ctx.Blocked(check, e, styled); return; }
        var kind = root.Name.LocalName;
        if (MauiNames.DataRoots.Contains(kind)) { ctx.NotJudged(check, e, ItemDataHint); return; }
        if (!MauiNames.TypeNameRoots.Contains(kind)) { ctx.Blocked(check, e, ItemRootHint); return; }
        ctx.Report(Kinds.ItemTypeName, e,
            $"<{control}> items are read as their type name ({MauiNames.ItemTypeName}) on Windows; set SemanticProperties.Description on the root of its ItemTemplate",
            check: check, control: control, spokenName: MauiNames.ItemTypeName);
    }

    /// <summary>同一份檔裡 x:Key 對得上的 DataTemplate（往上找每一層的 Resources）。找不到或不是 DataTemplate → null。</summary>
    private static XElement? Resource(XElement e, string markup)
    {
        var ext = Markup.ExtensionName(markup);
        if (ext is not ("StaticResource" or "DynamicResource")) return null;
        var key = Markup.ExtensionBody(markup).Trim();
        if (e.Document is not { } doc) return null;
        var index = ResourceIndex.Of(doc);
        foreach (var a in e.AncestorsAndSelf())
            if (index.Owners.TryGetValue(a, out var lists))
                foreach (var res in lists)
                    if (index.FirstByKey(res).TryGetValue(key, out var d))
                        return d.Name == Maui + "DataTemplate" ? d : null;
        return null;
    }

    /// <summary>
    /// 每份文件一張：哪些元素有 <c>*.Resources</c> 子元素（照順序）、每一個 Resources 底下每個 x:Key 第一次出現的元素（用到才建）。
    /// 答案跟「往上每一層把子元素與 Resources 整棵掃一遍」逐字相同。
    /// ⚠ 以前每個 CollectionView 找不到鍵就把每一層的子元素與每份 Resources 整棵掃到底：元素數 × 頁面大小（自動安全審查抓到的）。
    /// </summary>
    private sealed class ResourceIndex
    {
        public readonly Dictionary<XElement, List<XElement>> Owners = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<XElement, Dictionary<string, XElement>> _keys = new(ReferenceEqualityComparer.Instance);

        public static ResourceIndex Of(XDocument doc)
        {
            if (doc.Annotation<ResourceIndex>() is { } known) return known;
            var index = new ResourceIndex();
            foreach (var res in doc.Descendants().Where(c => c.Name.LocalName.EndsWith(".Resources", StringComparison.Ordinal)))
            {
                if (res.Parent is not { } owner) continue;
                if (!index.Owners.TryGetValue(owner, out var list)) index.Owners[owner] = list = [];
                list.Add(res);
            }
            doc.AddAnnotation(index);
            return index;
        }

        public Dictionary<string, XElement> FirstByKey(XElement res)
        {
            if (_keys.TryGetValue(res, out var known)) return known;
            var keys = new Dictionary<string, XElement>(StringComparer.Ordinal);
            foreach (var d in res.DescendantsAndSelf())
                if ((string?)d.Attribute(XKey) is { } k) keys.TryAdd(k, d);
            return _keys[res] = keys;
        }
    }

    // ── 名稱以外那七組共用的讀法 ──

    private const string SizeStyleHint = "a style in this project may set its size";
    internal const string SizeTemplateHint = "a part of a control template or a style; not measured on .NET MAUI";
    internal const string SizeOwnTemplateHint = "it sets its own ControlTemplate, which may draw it at another size";

    /// <summary>SizeRule 用 WPF 的屬性名問，MAUI 的叫 *Request。</summary>
    private static string MauiProperty(string property) => property switch
    {
        "Width" => "WidthRequest",
        "Height" => "HeightRequest",
        "MinWidth" => "MinimumWidthRequest",
        "MinHeight" => "MinimumHeightRequest",
        "MaxWidth" => "MaximumWidthRequest",
        "MaxHeight" => "MaximumHeightRequest",
        _ => property,
    };

    /// <summary>
    /// target-size 讀的值：**只讀本地值**（屬性或屬性元素）。標記延伸（OnPlatform、OnIdiom、資源、綁定）、屬性元素裡放元素 → 讀不準；
    /// 沒寫而專案的樣式可能設 → 讀不準（不是沒設）；負數（MAUI 的 -1 = 沒設）→ 沒設。
    /// ⚠ 不走 WPF 的 <c>StyleIndex</c>：它的資源查找會把混用 repo 裡 WPF 的資源解給 MAUI 的元素（Avalonia 那一支同一個理由）。
    /// </summary>
    internal static Resolved SizeValue(Context ctx, XElement e, string property)
    {
        var p = MauiProperty(property);
        var a = (string?)e.Attribute(p);
        if (a is null && Prop(e, p) is { } slot)
        {
            if (slot.HasElements) return new Resolved(ResolveKind.Unreadable, Why: PlatformHint);
            a = slot.Value;
        }
        if (a is not null)
        {
            if (Markup.IsMarkup(a)) return new Resolved(ResolveKind.Unreadable, Why: MarkupHint);
            if (SizeRule.Number(a) is < 0) return Resolved.NotSet;
            return new Resolved(ResolveKind.Value, a.Trim(), Origin: e);
        }
        return Styles.Of(ctx.Project).MaySet(e, new HashSet<string>(StringComparer.Ordinal) { p }) ? new Resolved(ResolveKind.Unreadable, Why: SizeStyleHint) : Resolved.NotSet;
    }

    /// <summary>target-size 在 MAUI 上的門（只對已經是候選的元素問）。回 (理由, 是不是擋著)；null = 照判。</summary>
    internal static (string Why, bool Blocked)? SizeGate(XElement e)
    {
        if (e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "Setter")) return (SizeTemplateHint, false);
        if (e.Attribute("ControlTemplate") is not null || Prop(e, "ControlTemplate") is not null) return (SizeOwnTemplateHint, true);
        return null;
    }

    /// <summary>MAUI 的縮放、旋轉寫在元素自己的屬性上（Scale、ScaleX、Rotation…），自己或祖先有就排出來的大小不是寫的那個。</summary>
    internal static bool Transformed(XElement e) =>
        e.AncestorsAndSelf().Any(a => a.Attributes().Any(x => x.Name.LocalName is "Scale" or "ScaleX" or "ScaleY" or "Rotation" or "RotationX" or "RotationY"));

    /// <summary>名稱含畫面的字、名稱一樣：讀不準的不是候選（範本與樣式裡的、專案樣式改了名稱相關的屬性、自己換範本）。</summary>
    internal static bool Comparable(Context ctx, XElement e)
    {
        if (e.Name.Namespace != Maui) return false;
        if (e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style" or "Setter")) return false;
        if (e.Attribute("ControlTemplate") is not null || Prop(e, "ControlTemplate") is not null) return false;
        if (e.Attribute("AutomationProperties.IsInAccessibleTree") is not null) return false;
        return Styles.Of(ctx.Project).Why(e) is null;
    }

    /// <summary>
    /// 念出來的名稱（量過的順序）：Description（不是空字串）贏過一切，沒有才看那個型別自己的那一格（Text、Placeholder、Title、
    /// RadioButton 的字串內容）。綁定、資源、讀不懂、沒有字 → null。只回答這幾種，其餘（沒有自己的字、型別名）→ null。
    /// </summary>
    internal static string? SpokenName(XElement e)
    {
        var desc = Value(e, "SemanticProperties.Description");
        if (desc.Why is not null) return null;
        if (MauiNames.DescriptionCounts(desc.Text)) return desc.Text;
        var r = MauiNames.Sources.GetValueOrDefault(e.Name.LocalName) switch
        {
            MauiSource.Text => Value(e, "Text"),
            MauiSource.Placeholder => Value(e, "Placeholder"),
            MauiSource.Title => Value(e, "Title"),
            MauiSource.Content => StringContent(e) is { } s ? new Read(s, null) : new Read(null, MarkupHint),
            _ => new Read(null, MarkupHint),
        };
        return r.Why is null && !string.IsNullOrEmpty(r.Text) ? r.Text : null;
    }

    /// <summary>明寫的 Description（字面值、不是空字串）；沒有、綁定、讀不懂 → null。</summary>
    internal static string? WrittenDescription(XElement e)
    {
        var desc = Value(e, "SemanticProperties.Description");
        return desc.Why is null && MauiNames.DescriptionCounts(desc.Text) ? desc.Text : null;
    }

    /// <summary>畫在按鈕上的字：Button 的 Text、RadioButton 的字串 Content（屬性或屬性元素的字）。綁定、元素、沒寫 → null。</summary>
    internal static string? DrawnText(XElement e) => e.Name.LocalName switch
    {
        "Button" => Value(e, "Text") is { Why: null, Text: { Length: > 0 } t } ? t : null,
        "RadioButton" => StringContent(e),
        _ => null,
    };

    private static string? StringContent(XElement e)
    {
        var attr = (string?)e.Attribute("Content");
        if (attr is not null) return Markup.IsMarkup(attr) ? null : Markup.Literal(attr) is { Length: > 0 } l ? l : null;
        var slot = Prop(e, "Content");
        if (slot is not null) return slot.HasElements || slot.Value.Length == 0 ? null : slot.Value;
        return null;
    }

    /// <summary>專案的樣式可能設這幾個屬性之一嗎（鍵盤、名稱一樣用）。</summary>
    internal static bool StyleMaySet(Context ctx, XElement e, IReadOnlySet<string> properties) => Styles.Of(ctx.Project).MaySet(e, properties);

    // ── 讀一個屬性的值 ──

    private readonly record struct Read(string? Text, string? Why);

    /// <summary>屬性或屬性元素的字面值。標記延伸（綁定、x:Static、資源）→ 讀不出來；屬性元素裡放元素（OnPlatform）→ 讀不出來。</summary>
    private static Read Value(XElement e, string property)
    {
        var a = (string?)e.Attribute(property);
        if (a is not null) return Markup.IsMarkup(a) ? new Read(null, MarkupHint) : new Read(Markup.Literal(a), null);
        var slot = Prop(e, property);
        if (slot is null) return new Read(null, null);
        if (slot.HasElements) return new Read(null, PlatformHint);
        return new Read(slot.Value, null);
    }

    /// <summary>&lt;Button.Text&gt; 這種屬性元素（附加屬性 &lt;SemanticProperties.Description&gt; 也認）。</summary>
    private static XElement? Prop(XElement e, string property) =>
        Markup.PropertyChildren(e).FirstOrDefault(c => c.Name.LocalName == (property.Contains('.') ? property : e.Name.LocalName + "." + property));

    // ── 報告 ──

    private static void Missing(Context ctx, XElement e, string control, string check, string? hint = null, bool own = false)
    {
        // own：那一句已經是這一種自己的（工具列、選單只認 Text，下面那串「去用 Description」對它們是錯的指路）
        var why = own ? hint
            : e.Attribute("AutomationProperties.Name") is not null || e.Attribute("AutomationProperties.LabeledBy") is not null ? AutomationHint
            : e.Attribute("ToolTipProperties.Text") is not null ? TipHint
            : e.Attribute("SemanticProperties.Hint") is not null ? HintHint
            : hint;
        var msg = why is null ? $"<{control}> has no accessible name on Windows" : $"<{control}> has no accessible name on Windows; {why}";
        ctx.Report(KindOf(check), e, msg, check: check, control: control);
    }

    private static void Say(Context ctx, XElement e, string control, string check, string text)
    {
        var judged = NameResolver.Judge(text, null);
        switch (judged.Kind)
        {
            case NameKind.Named: ctx.Pass(check, e); return;
            case NameKind.DataBound: ctx.Blocked(check, e, MarkupHint); return;
            case NameKind.Missing: Missing(ctx, e, control, check); return;
            default:
                ctx.Report(Kinds.MeaninglessName, e, $"<{control}> has an unreadable accessible name ({NameResolver.Escape(judged.Text ?? text)}): {judged.Why}", check: check, control: control);
                return;
        }
    }

    // ── 專案的樣式 ──

    /// <summary>
    /// MAUI 檔裡的 <c>&lt;Style&gt;</c>：隱含的（沒有 x:Key）照 TargetType 套、具名的照 <c>Style="{StaticResource 鍵}"</c> 找。
    /// 只回答一件事：它（或它 BasedOn 的）有沒有設 <see cref="MauiNames.NameProperties"/> 之一。
    /// ⚠ 範圍照 MAUI 的資源查找：頁面（不是 Application、不是 ResourceDictionary 的檔）的 <c>X.Resources</c> 裡的
    ///   樣式只管那個 X 底下；App.xaml 與獨立的資源字典管它所在的專案（最近的專案檔）。
    ///   第一版不分範圍，dotnet/maui 一個測試頁（Maui34039.xaml）設了隱含 Button 的 ImageSource，
    ///   整個 repo 的 1,500 多顆 Button 就全部被擋（語料實測）。具名的找不到同範圍的才退回整個掃描範圍：多算只會多擋。
    /// </summary>
    private sealed class Styles
    {
        private static readonly ConditionalWeakTable<Project, Styles> Cache = [];
        private readonly Dictionary<string, List<Scoped>> _implicit = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Scoped>> _keyed = new(StringComparer.Ordinal);
        private readonly Project _project;

        /// <summary>
        /// 整個專案的樣式查詢加起來最多走這麼多步（一步 = 看一份樣式、或掃一個鍵的一份候選）。用完之後一律回保守的答案
        /// （<see cref="Why"/> 回擋著、<see cref="MaySet"/> 回「可能」）—— 多算只會多擋。
        /// ⚠ 自動安全審查抓到的：一份 8 MiB 的資源字典放幾十萬份同型別的隱含樣式、另一頁放幾十萬顆 Button，
        ///   每一顆都把每一份樣式問一遍（元素數 × 樣式數）；BasedOn 兩層各 k 份也是每次 k²。真實專案離這個數字很遠。
        /// </summary>
        internal const long MaxWork = 20_000_000;
        private long _work;

        /// <summary>Owner 不是 null：只管它底下；是 null：管 Project 那個專案（null = 找不到專案檔，當成整個掃描範圍）。Index：在清單裡的位置。</summary>
        private readonly record struct Scoped(XElement Style, XElement? Owner, string? Project, int Index);

        /// <summary>某個型別的隱含樣式，照範圍分好：頁面的照主人、共用的照專案。</summary>
        private sealed class Implicit
        {
            public readonly Dictionary<XElement, List<Scoped>> ByOwner = new(ReferenceEqualityComparer.Instance);
            public readonly List<Scoped> Shared = [];
            public readonly Dictionary<string, List<Scoped>> SharedByProject = new(StringComparer.OrdinalIgnoreCase);
        }

        private readonly Dictionary<string, Implicit> _implicitIndex = new(StringComparer.Ordinal);
        private readonly Dictionary<(XElement, string), bool> _ownSets = [];
        private readonly Dictionary<(List<Scoped>, string), (bool AnyOwn, List<Scoped> Based)> _groups = [];
        private readonly Dictionary<XDocument, string?> _projectOfDoc = new(ReferenceEqualityComparer.Instance);

        public static Styles Of(Project p) => Cache.GetValue(p, x => new Styles(x));

        private Styles(Project p)
        {
            _project = p;
            foreach (var doc in p.MauiDocs)
            {
                var shared = doc.Root.Name.LocalName is "Application" or "ResourceDictionary";
                var project = p.Resw.ProjectOf(doc.File);
                foreach (var s in doc.Root.DescendantsAndSelf().Where(d => d.Name == Maui + "Style"))
                {
                    // <Button.Style><Style …/></Button.Style> 只屬於那一個元素，Why 另外看（Maui34039.xaml 那一種）
                    if (s.Parent?.Name.LocalName.EndsWith(".Style", StringComparison.Ordinal) == true) continue;
                    // 頁面裡的：管 Resources 的主人底下；不在任何 Resources 裡的（少見）管整頁
                    var owner = shared ? null : s.Ancestors().FirstOrDefault(a => a.Name.LocalName.EndsWith(".Resources", StringComparison.Ordinal))?.Parent ?? doc.Root;
                    var key = (string?)s.Attribute(XKey);
                    if (key is not null) Add(_keyed, key, s, owner, project);
                    else if (TargetOf(s) is { } t) Add(_implicit, t, s, owner, project);
                }
            }
            foreach (var (type, list) in _implicit)
            {
                var index = new Implicit();
                foreach (var s in list)
                {
                    if (s.Owner is { } owner)
                    {
                        if (!index.ByOwner.TryGetValue(owner, out var mine)) index.ByOwner[owner] = mine = [];
                        mine.Add(s);
                    }
                    else index.Shared.Add(s);
                }
                _implicitIndex[type] = index;
            }
        }

        private static void Add(Dictionary<string, List<Scoped>> d, string k, XElement style, XElement? owner, string? project)
        {
            if (!d.TryGetValue(k, out var l)) d[k] = l = [];
            l.Add(new Scoped(style, owner, project, l.Count));
        }

        private string? ProjectOf(XElement e) =>
            e.Document is not { } doc ? _project.Resw.ProjectOf(StyleIndex.FileOf(e))
            : _projectOfDoc.TryGetValue(doc, out var known) ? known
            : _projectOfDoc[doc] = _project.Resw.ProjectOf(StyleIndex.FileOf(e));

        private bool Reaches(Scoped s, XElement e) =>
            s.Owner is { } owner
                ? e.AncestorsAndSelf().Contains(owner)
                : s.Project is null || string.Equals(s.Project, ProjectOf(e), StringComparison.OrdinalIgnoreCase);

        /// <summary>步數用完了：丟出去，由 <see cref="Why"/>／<see cref="MaySet"/> 接住回保守的答案。</summary>
        private sealed class OutOfWork : Exception;

        private void Spend(long steps)
        {
            _work += steps;
            if (_work > MaxWork) throw new OutOfWork();
        }

        /// <summary>一次 Why／MaySet 共用的東西：走過的樣式、查過的鍵、整個展開完（而且是 false）的 BasedOn 鍵。</summary>
        private sealed class Call(XElement e, IReadOnlySet<string> properties)
        {
            public readonly XElement Element = e;
            public readonly IReadOnlySet<string> Properties = properties;
            public readonly string PropertiesKey = string.Join('\u0001', properties.Order(StringComparer.Ordinal));
            public readonly HashSet<XElement> Seen = new(ReferenceEqualityComparer.Instance);
            public readonly Dictionary<string, List<XElement>?> Keyed = new(StringComparer.Ordinal);
            public readonly HashSet<string> Expanded = new(StringComparer.Ordinal);
        }

        /// <summary>具名的：同範圍找得到就用那些，找不到退回整個掃描範圍（多算只會多擋）。同一次查詢裡每個鍵只算一次。</summary>
        private List<XElement>? Keyed(string key, Call call)
        {
            if (call.Keyed.TryGetValue(key, out var known)) return known;
            List<XElement>? found = null;
            if (_keyed.TryGetValue(key, out var all))
            {
                Spend(all.Count);
                var near = all.Where(s => Reaches(s, call.Element)).ToList();
                found = [.. (near.Count > 0 ? near : all).Select(s => s.Style)];
            }
            return call.Keyed[key] = found;
        }

        private static string? TargetOf(XElement s)
        {
            var t = (string?)s.Attribute("TargetType");
            if (t is null) return null;
            if (Markup.IsMarkup(t)) t = Markup.ExtensionBody(t);
            var colon = t.LastIndexOf(':');
            return colon >= 0 ? t[(colon + 1)..].Trim() : t.Trim();
        }

        /// <summary>可能設這幾個屬性之一嗎：自己的 &lt;X.Style&gt;、隱含的、具名的（含 BasedOn）；具名的找不到、標記不是資源 → 當成可能（多算只會少判）。</summary>
        public bool MaySet(XElement e, IReadOnlySet<string> properties)
        {
            try { return Answer(new Call(e, properties)) is not Outcome.None; }
            catch (OutOfWork) { return true; }
        }

        public string? Why(XElement e)
        {
            try
            {
                return Answer(new Call(e, MauiNames.NameProperties)) switch
                {
                    Outcome.Sets => StyleHint,
                    Outcome.Outside => OutsideStyleHint,
                    _ => null,
                };
            }
            catch (OutOfWork) { return StyleHint; }
        }

        private enum Outcome { None, Sets, Outside }

        /// <summary>
        /// Why 與 MaySet 共用的那一段。⚠ 一次查詢共用一份「走過的樣式」：同一個鍵可以有好幾份，只限深度的話是 k^10（坑 25 的形狀）。
        /// </summary>
        private Outcome Answer(Call call)
        {
            var e = call.Element;
            if (Prop(e, "Style")?.Elements(Maui + "Style").FirstOrDefault() is { } own) return Sets(own, 0, call) ? Outcome.Sets : Outcome.None;
            if (ImplicitSets(call)) return Outcome.Sets;
            var style = (string?)e.Attribute("Style");
            if (style is null) return Outcome.None;
            if (Markup.ExtensionName(style) is not ("StaticResource" or "DynamicResource")) return Outcome.Outside;
            if (Keyed(Markup.ExtensionBody(style).Trim(), call) is not { } found) return Outcome.Outside;
            foreach (var s in found)
                if (Sets(s, 0, call)) return Outcome.Sets;
            return Outcome.None;
        }

        /// <summary>
        /// 套得到這個元素的隱含樣式裡，有沒有一份（或它 BasedOn 的）設了那幾個屬性。答案跟「照清單順序一份一份問」逐字相同：
        /// 沒有 BasedOn 的那幾份只看自己的 Setter（答案不看元素、不看走過哪些），所以每一群只算一次「有沒有一份設了」；
        /// 有 BasedOn 的照原本的順序一份一份走。
        /// ⚠ 以前每個元素都把整個專案這個型別的每一份隱含樣式問一遍：元素數 × 樣式數（自動安全審查抓到的）。
        /// </summary>
        private bool ImplicitSets(Call call)
        {
            var e = call.Element;
            if (!_implicitIndex.TryGetValue(e.Name.LocalName, out var index)) return false;
            var groups = new List<List<Scoped>>();
            foreach (var a in e.AncestorsAndSelf())
                if (index.ByOwner.TryGetValue(a, out var mine)) groups.Add(mine);
            if (index.Shared.Count > 0)
            {
                var project = ProjectOf(e);
                var projectKey = project ?? "\0";
                if (!index.SharedByProject.TryGetValue(projectKey, out var reaching))
                    index.SharedByProject[projectKey] = reaching =
                        [.. index.Shared.Where(s => s.Project is null || string.Equals(s.Project, project, StringComparison.OrdinalIgnoreCase))];
                groups.Add(reaching);
            }
            var based = new List<Scoped>();
            foreach (var g in groups)
            {
                var (anyOwn, gBased) = Group(g, call);
                if (anyOwn) return true;
                based.AddRange(gBased);
            }
            based.Sort((x, y) => x.Index.CompareTo(y.Index));
            foreach (var s in based)
                if (Sets(s.Style, 0, call)) return true;
            return false;
        }

        private (bool AnyOwn, List<Scoped> Based) Group(List<Scoped> group, Call call)
        {
            if (_groups.TryGetValue((group, call.PropertiesKey), out var known)) return known;
            Spend(group.Count);
            var anyOwn = false;
            var based = new List<Scoped>();
            foreach (var s in group)
            {
                if (s.Style.Attribute("BasedOn") is not null) based.Add(s);
                else if (OwnSets(s.Style, call)) anyOwn = true;
            }
            return _groups[(group, call.PropertiesKey)] = (anyOwn, based);
        }

        /// <summary>這份樣式自己的 Setter（觸發器、視覺狀態裡的也算：執行時會換掉那段字）有沒有設那幾個屬性之一。每份樣式、每組屬性只掃一次。</summary>
        private bool OwnSets(XElement s, Call call)
        {
            if (_ownSets.TryGetValue((s, call.PropertiesKey), out var known)) return known;
            var sets = false;
            foreach (var setter in s.Descendants(Maui + "Setter"))
                if ((string?)setter.Attribute("Property") is { } prop && call.Properties.Contains(prop.Trim())) { sets = true; break; }
            return _ownSets[(s, call.PropertiesKey)] = sets;
        }

        /// <summary>
        /// 走過的不再走：它要嘛回了 false，要嘛整個 Why 已經因為 true 結束了。
        /// 同一個 BasedOn 鍵整個展開完（而且是 false）之後再遇到，它的每一份都已經走過：答案只剩「深度超過上限就是 true」那一條，
        /// 所以直接算，不再把那 k 份一份一份問（以前兩層各 k 份是 k²，自動安全審查抓到的）。
        /// </summary>
        private bool Sets(XElement s, int depth, Call call)
        {
            if (depth > 10) return true;
            if (!call.Seen.Add(s)) return false;
            Spend(1);
            if (OwnSets(s, call)) return true;
            if ((string?)s.Attribute("BasedOn") is { } basedOn)
            {
                if (Markup.ExtensionName(basedOn) is not ("StaticResource" or "DynamicResource")) return true;
                var key = Markup.ExtensionBody(basedOn).Trim();
                if (Keyed(key, call) is not { } parents) return true;
                if (call.Expanded.Contains(key)) return parents.Count > 0 && depth + 1 > 10;
                Spend(parents.Count);
                foreach (var p in parents)
                    if (Sets(p, depth + 1, call)) return true;
                call.Expanded.Add(key);
            }
            return false;
        }
    }
}

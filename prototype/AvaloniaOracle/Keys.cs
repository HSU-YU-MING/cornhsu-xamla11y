// 第五輪：鍵盤三組（mouse-only、not-in-tab-order、silent-tab-stop）要的事實。
// WinUI 第九輪量到兩條跟 WPF 相反的答案（UserControl 預設停不到、寫了 Name 的 ContentControl 會進樹），
// 所以 Avalonia 也不能照抄任何一邊，每一條都要自己量：
//   1. **誰預設停得到 Tab**：從 Kt_Start 真的按 Tab（headless 的鍵盤輸入，不是呼叫 Focus），記下焦點落在哪。
//   2. **停到了在不在自動化樹上**：view| 那一列（IsControlElement），寫法同 avalonia-names.txt。
//      停得到而 ctrl=False 的，螢幕閱讀器停在那裡什麼都不念（silent-tab-stop）。
//   3. **停到了按 Enter、空白鍵，滑鼠的處理器會不會跑**：act| 那幾列。正向對照是 Ka_Button 的 Click，
//      兩個鍵都要讓它計到 1，不然這一輪的按鍵根本沒到，量到的 0 不算數（exit 2）。
//   4. **不進 Tab 也按得到的路**：HotKey 與存取鍵（`_Quit` 再按 Alt+Q）。
//
// 輸出（凍在 facts/avalonia-keys.txt，`--keys facts/avalonia-keys.txt` 逐列比）：
//   tab|<序>|<探針>               焦點依序落在哪；落在範本零件或項目上寫 in:<探針>:<型別>
//   tab|end|<原因>                走到 Kt_End、回到起點、或走了 120 步
//   view|<探針>|ctrl=<IsControlElement>|focus=<IsKeyboardFocusable>
//   act|<探針>|<鍵>|tapped=<次>|pointer=<次>|click=<次>
//   error|<探針>|<例外>           探針寫錯 —— 不是量到的答案
//
// 量到的（Avalonia 12.2.2、FluentTheme、headless，2026-12-22；判定層在 AvaloniaKeyboardRule 與 AvaloniaNames 的鍵盤表）：
//   - 預設停得到：按鈕家族、TextBox、ComboBox、Slider、**SelectableTextBlock**；NumericUpDown、ListBox、TreeView、Expander 停在裡面那一層。
//   - 預設停不到：**ContentControl、UserControl**（WPF 停得到）、TemplatedControl、面板、圖形、TextBlock、Image、Label。
//   - 寫 Focusable="True" 才停；**Label 還要 IsTabStop="True"**；只寫 IsTabStop="True" 不寫 Focusable 停不到。
//   - 停得到卻 ctrl=False：ContentControl、TemplatedControl、Border、面板、圖形 —— **寫了 AutomationProperties.Name 也一樣**
//     （跟 WPF 一樣、跟 WinUI 相反）；AccessibilityView="Control" 放回樹上。UserControl、TextBlock、Image、Label、ItemsControl 在樹上。
//   - IsTabStop、KeyboardNavigation.IsTabStop、Focusable 寫 False，十二種按鈕與輸入框三種寫法都跳過；**NumericUpDown、ListBox 照樣停在裡面**。
//   - Enter／空白鍵：非按鈕的元素停到了，Tapped、PointerPressed 都不跑；Ka_Button 的 Click 是 1（正向對照）。
//   - HotKey 與按住 Alt 的存取鍵連 Focusable="False" 都按得到；**RepeatButton 的存取鍵不按**；先按 Alt 放開再按字母，headless 上都不按。
//   ⚠ 不套主題的對照試過，ToggleSwitch 找不到 PART_MovingKnobs 就崩潰 —— 所以「預設停不停得到」跟主題無不無關沒證明，
//     規則的 mouse-only 在主題不是 FluentTheme 時不判。
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

namespace Oracle
{
    /// <summary>專案自己的 UserControl：裡面一段字，什麼都不設。</summary>
    public class ProbeUserControl : UserControl
    {
        public ProbeUserControl() => Content = new TextBlock { Text = "user control" };
    }

    /// <summary>專案自己的 TemplatedControl（Avalonia 寫自訂控制項的那一種），什麼都不設。</summary>
    public class ProbeControl : TemplatedControl
    {
    }

    /// <summary>專案自己的 ContentControl 子類別，什麼都不設。</summary>
    public class ProbeContentControl : ContentControl
    {
    }
}

internal static class Keys
{
    private const string Ns = " xmlns:o=\"using:Oracle\"";
    private const string Box = "Width=\"120\" Height=\"20\" Background=\"LightGray\"";

    /// <summary>按 Tab 走的那一排。Kt_Start 是起點。</summary>
    public static readonly (string Id, string Xaml)[] Tabs =
    [
        ("Kt_Start", "<Button Name=\"Kt_Start\" Content=\"Start\"/>"),

        // ── 框架的控制項，什麼都不設 ──
        ("Kt_Button", "<Button Name=\"Kt_Button\" Content=\"b\"/>"),
        ("Kt_RepeatButton", "<RepeatButton Name=\"Kt_RepeatButton\" Content=\"r\"/>"),
        ("Kt_ToggleButton", "<ToggleButton Name=\"Kt_ToggleButton\" Content=\"t\"/>"),
        ("Kt_CheckBox", "<CheckBox Name=\"Kt_CheckBox\" Content=\"c\"/>"),
        ("Kt_RadioButton", "<RadioButton Name=\"Kt_RadioButton\" GroupName=\"kt1\" Content=\"r\"/>"),
        ("Kt_ToggleSwitch", "<ToggleSwitch Name=\"Kt_ToggleSwitch\" Content=\"s\"/>"),
        ("Kt_HyperlinkButton", "<HyperlinkButton Name=\"Kt_HyperlinkButton\" Content=\"h\"/>"),
        ("Kt_SplitButton", "<SplitButton Name=\"Kt_SplitButton\" Content=\"sp\"/>"),
        ("Kt_DropDownButton", "<DropDownButton Name=\"Kt_DropDownButton\" Content=\"dd\"/>"),
        ("Kt_TextBox", "<TextBox Name=\"Kt_TextBox\" Width=\"120\"/>"),
        ("Kt_ComboBox", "<ComboBox Name=\"Kt_ComboBox\" Width=\"120\"><ComboBoxItem Content=\"one\"/></ComboBox>"),
        ("Kt_Slider", "<Slider Name=\"Kt_Slider\" Width=\"120\"/>"),
        ("Kt_NumericUpDown", "<NumericUpDown Name=\"Kt_NumericUpDown\" Width=\"160\"/>"),
        ("Kt_ListBox", "<ListBox Name=\"Kt_ListBox\" Height=\"60\"><ListBoxItem Content=\"row\"/></ListBox>"),
        ("Kt_TreeView", "<TreeView Name=\"Kt_TreeView\" Height=\"60\"><TreeViewItem Header=\"node\"/></TreeView>"),
        ("Kt_Expander", "<Expander Name=\"Kt_Expander\" Header=\"more\"/>"),
        ("Kt_ScrollViewer", "<ScrollViewer Name=\"Kt_ScrollViewer\" Height=\"20\"><TextBlock Text=\"a&#10;b&#10;c&#10;d\"/></ScrollViewer>"),

        // ── 不是控制項的，什麼都不設 ──
        ("Kt_ContentControl", "<ContentControl Name=\"Kt_ContentControl\" Content=\"content\"/>"),
        ("Kt_UserControl", "<o:ProbeUserControl Name=\"Kt_UserControl\"/>"),
        ("Kt_Control", $"<o:ProbeControl Name=\"Kt_Control\" {Box}/>"),
        ("Kt_ContentPresenter", "<ContentPresenter Name=\"Kt_ContentPresenter\" Content=\"presenter\"/>"),
        ("Kt_ItemsControl", "<ItemsControl Name=\"Kt_ItemsControl\"><TextBlock Text=\"item\"/></ItemsControl>"),
        ("Kt_Label", "<Label Name=\"Kt_Label\" Content=\"label\"/>"),
        ("Kt_Border", $"<Border Name=\"Kt_Border\" {Box}><TextBlock Text=\"border\"/></Border>"),
        ("Kt_Grid", $"<Grid Name=\"Kt_Grid\" {Box}/>"),
        ("Kt_StackPanel", $"<StackPanel Name=\"Kt_StackPanel\" {Box}/>"),
        ("Kt_Panel", $"<Panel Name=\"Kt_Panel\" {Box}/>"),
        ("Kt_Canvas", $"<Canvas Name=\"Kt_Canvas\" {Box}/>"),
        ("Kt_TextBlock", "<TextBlock Name=\"Kt_TextBlock\" Text=\"text\"/>"),
        ("Kt_SelectableTextBlock", "<SelectableTextBlock Name=\"Kt_SelectableTextBlock\" Text=\"selectable\"/>"),
        ("Kt_Image", "<Image Name=\"Kt_Image\" Width=\"20\" Height=\"20\"/>"),
        ("Kt_Rectangle", "<Rectangle Name=\"Kt_Rectangle\" Fill=\"Gray\" Width=\"20\" Height=\"20\"/>"),
        ("Kt_PathIcon", "<PathIcon Name=\"Kt_PathIcon\" Data=\"M0,0 L10,10\"/>"),
        ("Kt_Viewbox", "<Viewbox Name=\"Kt_Viewbox\" Width=\"40\" Height=\"20\"><TextBlock Text=\"vb\"/></Viewbox>"),
        ("Kt_DockPanel", $"<DockPanel Name=\"Kt_DockPanel\" {Box}/>"),
        ("Kt_WrapPanel", $"<WrapPanel Name=\"Kt_WrapPanel\" {Box}/>"),
        ("Kt_UniformGrid", $"<UniformGrid Name=\"Kt_UniformGrid\" {Box}/>"),
        ("Kt_Ellipse", "<Ellipse Name=\"Kt_Ellipse\" Fill=\"Gray\" Width=\"20\" Height=\"20\"/>"),
        ("Kt_Path", "<Path Name=\"Kt_Path\" Fill=\"Gray\" Data=\"M0,0 L10,10 L0,10 Z\"/>"),

        // ── 不是控制項的，明寫 Focusable="True"（Avalonia 的「讓它停得到」就是這一個） ──
        ("Kt_ContentControlFocusable", "<ContentControl Name=\"Kt_ContentControlFocusable\" Focusable=\"True\" Content=\"content f\"/>"),
        ("Kt_ContentControlFocusableNamed", "<ContentControl Name=\"Kt_ContentControlFocusableNamed\" Focusable=\"True\" AutomationProperties.Name=\"named\" Content=\"content fn\"/>"),
        ("Kt_UserControlFocusable", "<o:ProbeUserControl Name=\"Kt_UserControlFocusable\" Focusable=\"True\"/>"),
        ("Kt_UserControlFocusableNamed", "<o:ProbeUserControl Name=\"Kt_UserControlFocusableNamed\" Focusable=\"True\" AutomationProperties.Name=\"named\"/>"),
        ("Kt_ControlFocusable", $"<o:ProbeControl Name=\"Kt_ControlFocusable\" Focusable=\"True\" {Box}/>"),
        ("Kt_BorderFocusable", $"<Border Name=\"Kt_BorderFocusable\" Focusable=\"True\" {Box}><TextBlock Text=\"border f\"/></Border>"),
        ("Kt_BorderFocusableNamed", $"<Border Name=\"Kt_BorderFocusableNamed\" Focusable=\"True\" AutomationProperties.Name=\"named\" {Box}/>"),
        ("Kt_TextBlockFocusable", "<TextBlock Name=\"Kt_TextBlockFocusable\" Focusable=\"True\" Text=\"text f\"/>"),
        ("Kt_LabelFocusable", "<Label Name=\"Kt_LabelFocusable\" Focusable=\"True\" Content=\"label f\"/>"),
        ("Kt_ImageFocusable", "<Image Name=\"Kt_ImageFocusable\" Focusable=\"True\" Width=\"20\" Height=\"20\"/>"),
        ("Kt_BorderTabStopOnly", $"<Border Name=\"Kt_BorderTabStopOnly\" IsTabStop=\"True\" {Box}/>"),
        ("Kt_GridFocusable", $"<Grid Name=\"Kt_GridFocusable\" Focusable=\"True\" {Box}/>"),
        ("Kt_StackPanelFocusable", $"<StackPanel Name=\"Kt_StackPanelFocusable\" Focusable=\"True\" {Box}/>"),
        ("Kt_PanelFocusable", $"<Panel Name=\"Kt_PanelFocusable\" Focusable=\"True\" {Box}/>"),
        ("Kt_CanvasFocusable", $"<Canvas Name=\"Kt_CanvasFocusable\" Focusable=\"True\" {Box}/>"),
        ("Kt_RectangleFocusable", "<Rectangle Name=\"Kt_RectangleFocusable\" Focusable=\"True\" Fill=\"Gray\" Width=\"20\" Height=\"20\"/>"),
        ("Kt_PathIconFocusable", "<PathIcon Name=\"Kt_PathIconFocusable\" Focusable=\"True\" Data=\"M0,0 L10,10\"/>"),
        ("Kt_ViewboxFocusable", "<Viewbox Name=\"Kt_ViewboxFocusable\" Focusable=\"True\" Width=\"40\" Height=\"20\"><TextBlock Text=\"vbf\"/></Viewbox>"),
        ("Kt_ContentPresenterFocusable", "<ContentPresenter Name=\"Kt_ContentPresenterFocusable\" Focusable=\"True\" Content=\"presenter f\"/>"),
        ("Kt_DockPanelFocusable", $"<DockPanel Name=\"Kt_DockPanelFocusable\" Focusable=\"True\" {Box}/>"),
        ("Kt_WrapPanelFocusable", $"<WrapPanel Name=\"Kt_WrapPanelFocusable\" Focusable=\"True\" {Box}/>"),
        ("Kt_UniformGridFocusable", $"<UniformGrid Name=\"Kt_UniformGridFocusable\" Focusable=\"True\" {Box}/>"),
        ("Kt_EllipseFocusable", "<Ellipse Name=\"Kt_EllipseFocusable\" Focusable=\"True\" Fill=\"Gray\" Width=\"20\" Height=\"20\"/>"),
        ("Kt_PathFocusable", "<Path Name=\"Kt_PathFocusable\" Focusable=\"True\" Fill=\"Gray\" Data=\"M0,0 L10,10 L0,10 Z\"/>"),
        ("Kt_ItemsControlFocusable", "<ItemsControl Name=\"Kt_ItemsControlFocusable\" Focusable=\"True\"><TextBlock Text=\"item f\"/></ItemsControl>"),
        ("Kt_LabelFocusableTabStop", "<Label Name=\"Kt_LabelFocusableTabStop\" Focusable=\"True\" IsTabStop=\"True\" Content=\"label ft\"/>"),
        ("Kt_OwnContentFocusable", "<o:ProbeContentControl Name=\"Kt_OwnContentFocusable\" Focusable=\"True\" Content=\"own cc\"/>"),
        // 修法候選：AccessibilityView="Control" 能不能把停得到卻不在樹上的那幾種放回樹上
        ("Kt_ContentControlFocusableView", "<ContentControl Name=\"Kt_ContentControlFocusableView\" Focusable=\"True\" AutomationProperties.AccessibilityView=\"Control\" Content=\"content fv\"/>"),
        ("Kt_BorderFocusableView", $"<Border Name=\"Kt_BorderFocusableView\" Focusable=\"True\" AutomationProperties.AccessibilityView=\"Control\" {Box}/>"),
        ("Kt_BorderFocusableViewNamed", $"<Border Name=\"Kt_BorderFocusableViewNamed\" Focusable=\"True\" AutomationProperties.AccessibilityView=\"Control\" AutomationProperties.Name=\"named\" {Box}/>"),
        ("Kt_ButtonRawView", "<Button Name=\"Kt_ButtonRawView\" AutomationProperties.AccessibilityView=\"Raw\" Content=\"raw\"/>"),

        // ── 控制項，IsTabStop="False" ──
        ("Kt_NoTabButton", "<Button Name=\"Kt_NoTabButton\" IsTabStop=\"False\" Content=\"nb\"/>"),
        ("Kt_NoTabRepeatButton", "<RepeatButton Name=\"Kt_NoTabRepeatButton\" IsTabStop=\"False\" Content=\"nr\"/>"),
        ("Kt_NoTabToggleButton", "<ToggleButton Name=\"Kt_NoTabToggleButton\" IsTabStop=\"False\" Content=\"nt\"/>"),
        ("Kt_NoTabCheckBox", "<CheckBox Name=\"Kt_NoTabCheckBox\" IsTabStop=\"False\" Content=\"nc\"/>"),
        ("Kt_NoTabRadioButton", "<RadioButton Name=\"Kt_NoTabRadioButton\" GroupName=\"kt2\" IsTabStop=\"False\" Content=\"nr\"/>"),
        ("Kt_NoTabToggleSwitch", "<ToggleSwitch Name=\"Kt_NoTabToggleSwitch\" IsTabStop=\"False\" Content=\"ns\"/>"),
        ("Kt_NoTabHyperlinkButton", "<HyperlinkButton Name=\"Kt_NoTabHyperlinkButton\" IsTabStop=\"False\" Content=\"nh\"/>"),
        ("Kt_NoTabSplitButton", "<SplitButton Name=\"Kt_NoTabSplitButton\" IsTabStop=\"False\" Content=\"nsp\"/>"),
        ("Kt_NoTabDropDownButton", "<DropDownButton Name=\"Kt_NoTabDropDownButton\" IsTabStop=\"False\" Content=\"ndd\"/>"),
        ("Kt_NoTabTextBox", "<TextBox Name=\"Kt_NoTabTextBox\" IsTabStop=\"False\" Width=\"120\"/>"),
        ("Kt_NoTabComboBox", "<ComboBox Name=\"Kt_NoTabComboBox\" IsTabStop=\"False\" Width=\"120\"><ComboBoxItem Content=\"one\"/></ComboBox>"),
        ("Kt_NoTabSlider", "<Slider Name=\"Kt_NoTabSlider\" IsTabStop=\"False\" Width=\"120\"/>"),
        ("Kt_NoTabNumericUpDown", "<NumericUpDown Name=\"Kt_NoTabNumericUpDown\" IsTabStop=\"False\" Width=\"160\"/>"),
        ("Kt_NoTabListBox", "<ListBox Name=\"Kt_NoTabListBox\" IsTabStop=\"False\" Height=\"60\"><ListBoxItem Content=\"nrow\"/></ListBox>"),
        ("Kt_KbNoTabButton", "<Button Name=\"Kt_KbNoTabButton\" KeyboardNavigation.IsTabStop=\"False\" Content=\"kb\"/>"),
        ("Kt_NotFocusableButton", "<Button Name=\"Kt_NotFocusableButton\" Focusable=\"False\" Content=\"nf\"/>"),
        ("Kt_KbNoTabCheckBox", "<CheckBox Name=\"Kt_KbNoTabCheckBox\" KeyboardNavigation.IsTabStop=\"False\" Content=\"kc\"/>"),
        ("Kt_NotFocusableCheckBox", "<CheckBox Name=\"Kt_NotFocusableCheckBox\" Focusable=\"False\" Content=\"nfc\"/>"),
        ("Kt_KbNoTabTextBox", "<TextBox Name=\"Kt_KbNoTabTextBox\" KeyboardNavigation.IsTabStop=\"False\" Width=\"120\"/>"),
        ("Kt_NotFocusableTextBox", "<TextBox Name=\"Kt_NotFocusableTextBox\" Focusable=\"False\" Width=\"120\"/>"),
        ("Kt_KbNoTabComboBox", "<ComboBox Name=\"Kt_KbNoTabComboBox\" KeyboardNavigation.IsTabStop=\"False\" Width=\"120\"><ComboBoxItem Content=\"one\"/></ComboBox>"),
        ("Kt_NotFocusableComboBox", "<ComboBox Name=\"Kt_NotFocusableComboBox\" Focusable=\"False\" Width=\"120\"><ComboBoxItem Content=\"one\"/></ComboBox>"),
        ("Kt_KbNoTabRepeatButton", "<RepeatButton Name=\"Kt_KbNoTabRepeatButton\" KeyboardNavigation.IsTabStop=\"False\" Content=\"nr\"/>"),
        ("Kt_NotFocusableRepeatButton", "<RepeatButton Name=\"Kt_NotFocusableRepeatButton\" Focusable=\"False\" Content=\"nr\"/>"),
        ("Kt_KbNoTabToggleButton", "<ToggleButton Name=\"Kt_KbNoTabToggleButton\" KeyboardNavigation.IsTabStop=\"False\" Content=\"nt\"/>"),
        ("Kt_NotFocusableToggleButton", "<ToggleButton Name=\"Kt_NotFocusableToggleButton\" Focusable=\"False\" Content=\"nt\"/>"),
        ("Kt_KbNoTabRadioButton", "<RadioButton Name=\"Kt_KbNoTabRadioButton\" GroupName=\"kt3\" KeyboardNavigation.IsTabStop=\"False\" Content=\"nr\"/>"),
        ("Kt_NotFocusableRadioButton", "<RadioButton Name=\"Kt_NotFocusableRadioButton\" GroupName=\"kt4\" Focusable=\"False\" Content=\"nr\"/>"),
        ("Kt_KbNoTabToggleSwitch", "<ToggleSwitch Name=\"Kt_KbNoTabToggleSwitch\" KeyboardNavigation.IsTabStop=\"False\" Content=\"ns\"/>"),
        ("Kt_NotFocusableToggleSwitch", "<ToggleSwitch Name=\"Kt_NotFocusableToggleSwitch\" Focusable=\"False\" Content=\"ns\"/>"),
        ("Kt_KbNoTabHyperlinkButton", "<HyperlinkButton Name=\"Kt_KbNoTabHyperlinkButton\" KeyboardNavigation.IsTabStop=\"False\" Content=\"nh\"/>"),
        ("Kt_NotFocusableHyperlinkButton", "<HyperlinkButton Name=\"Kt_NotFocusableHyperlinkButton\" Focusable=\"False\" Content=\"nh\"/>"),
        ("Kt_KbNoTabSplitButton", "<SplitButton Name=\"Kt_KbNoTabSplitButton\" KeyboardNavigation.IsTabStop=\"False\" Content=\"nsp\"/>"),
        ("Kt_NotFocusableSplitButton", "<SplitButton Name=\"Kt_NotFocusableSplitButton\" Focusable=\"False\" Content=\"nsp\"/>"),
        ("Kt_KbNoTabDropDownButton", "<DropDownButton Name=\"Kt_KbNoTabDropDownButton\" KeyboardNavigation.IsTabStop=\"False\" Content=\"ndd\"/>"),
        ("Kt_NotFocusableDropDownButton", "<DropDownButton Name=\"Kt_NotFocusableDropDownButton\" Focusable=\"False\" Content=\"ndd\"/>"),
        ("Kt_KbNoTabSlider", "<Slider Name=\"Kt_KbNoTabSlider\" KeyboardNavigation.IsTabStop=\"False\" Width=\"120\"/>"),
        ("Kt_NotFocusableSlider", "<Slider Name=\"Kt_NotFocusableSlider\" Focusable=\"False\" Width=\"120\"/>"),
        ("Kt_NoTabFocusableContentControl", "<ContentControl Name=\"Kt_NoTabFocusableContentControl\" Focusable=\"True\" IsTabStop=\"False\" Content=\"nf\"/>"),

        // ── 限制 Tab 的容器：兩顆按鈕只停一次嗎 ──
        ("Kt_Once", "<StackPanel Name=\"Kt_Once\" KeyboardNavigation.TabNavigation=\"Once\"><Button Name=\"Kt_OnceA\" Content=\"oa\"/><Button Name=\"Kt_OnceB\" Content=\"ob\"/></StackPanel>"),

        ("Kt_None", "<StackPanel Name=\"Kt_None\" KeyboardNavigation.TabNavigation=\"None\"><Button Name=\"Kt_NoneA\" Content=\"na\"/></StackPanel>"),
        ("Kt_End", "<Button Name=\"Kt_End\" Content=\"End\"/>"),
    ];

    /// <summary>按 Enter／空白鍵的那一排：滑鼠處理器在程式裡掛（XAML 沒有 code-behind 掛不上）。</summary>
    public static readonly (string Id, string Xaml)[] Acts =
    [
        ("Ka_Button", "<Button Name=\"Ka_Button\" Content=\"positive control\"/>"),
        ("Ka_BorderFocusable", $"<Border Name=\"Ka_BorderFocusable\" Focusable=\"True\" {Box}/>"),
        ("Ka_ContentControlFocusable", "<ContentControl Name=\"Ka_ContentControlFocusable\" Focusable=\"True\" Content=\"cc\"/>"),
        ("Ka_UserControlFocusable", "<o:ProbeUserControl Name=\"Ka_UserControlFocusable\" Focusable=\"True\"/>"),
        ("Ka_ControlFocusable", $"<o:ProbeControl Name=\"Ka_ControlFocusable\" Focusable=\"True\" {Box}/>"),
        ("Ka_TextBlockFocusable", "<TextBlock Name=\"Ka_TextBlockFocusable\" Focusable=\"True\" Text=\"tb\"/>"),
        ("Ka_LabelFocusable", "<Label Name=\"Ka_LabelFocusable\" Focusable=\"True\" Content=\"lb\"/>"),
        ("Ka_GridFocusable", $"<Grid Name=\"Ka_GridFocusable\" Focusable=\"True\" {Box}/>"),
        ("Ka_StackPanelFocusable", $"<StackPanel Name=\"Ka_StackPanelFocusable\" Focusable=\"True\" {Box}/>"),
        ("Ka_PanelFocusable", $"<Panel Name=\"Ka_PanelFocusable\" Focusable=\"True\" {Box}/>"),
        ("Ka_ImageFocusable", "<Image Name=\"Ka_ImageFocusable\" Focusable=\"True\" Width=\"20\" Height=\"20\"/>"),
        ("Ka_DockPanelFocusable", $"<DockPanel Name=\"Ka_DockPanelFocusable\" Focusable=\"True\" {Box}/>"),
        ("Ka_WrapPanelFocusable", $"<WrapPanel Name=\"Ka_WrapPanelFocusable\" Focusable=\"True\" {Box}/>"),
        ("Ka_UniformGridFocusable", $"<UniformGrid Name=\"Ka_UniformGridFocusable\" Focusable=\"True\" {Box}/>"),
        ("Ka_EllipseFocusable", "<Ellipse Name=\"Ka_EllipseFocusable\" Focusable=\"True\" Fill=\"Gray\" Width=\"20\" Height=\"20\"/>"),
        ("Ka_PathIconFocusable", "<PathIcon Name=\"Ka_PathIconFocusable\" Focusable=\"True\" Data=\"M0,0 L10,10\"/>"),
        // 不進 Tab 也按得到的路
        ("Ka_HotKey", "<Button Name=\"Ka_HotKey\" IsTabStop=\"False\" HotKey=\"Ctrl+J\" Content=\"hotkey\"/>"),
        ("Ka_HotKeyNotFocusable", "<Button Name=\"Ka_HotKeyNotFocusable\" Focusable=\"False\" HotKey=\"Ctrl+K\" Content=\"hotkey nf\"/>"),
        ("Ka_Access", "<Button Name=\"Ka_Access\" IsTabStop=\"False\" Content=\"_Quit\"/>"),
        ("Ka_AccessNotFocusable", "<Button Name=\"Ka_AccessNotFocusable\" Focusable=\"False\" Content=\"_Zoom\"/>"),
        ("Ka_AccessToggle", "<ToggleButton Name=\"Ka_AccessToggle\" IsTabStop=\"False\" Content=\"_Bold\"/>"),
        ("Ka_AccessCheck", "<CheckBox Name=\"Ka_AccessCheck\" IsTabStop=\"False\" Content=\"_Wrap\"/>"),
        ("Ka_AccessRadio", "<RadioButton Name=\"Ka_AccessRadio\" IsTabStop=\"False\" Content=\"_Yes\"/>"),
        ("Ka_AccessRepeat", "<RepeatButton Name=\"Ka_AccessRepeat\" IsTabStop=\"False\" Content=\"_More\"/>"),
        ("Ka_AccessHyperlink", "<HyperlinkButton Name=\"Ka_AccessHyperlink\" IsTabStop=\"False\" Content=\"_Docs\"/>"),
    ];

    private sealed class Counter { public int Tapped, Pointer, Click; }

    public static int Run(bool check, string? factsPath)
    {
        var lines = new List<string> { $"# Avalonia {typeof(Application).Assembly.GetName().Version}, {OracleApp.ThemeName}, headless; tab probes {Tabs.Length}, act probes {Acts.Length}" };
        var tabPanel = new StackPanel();
        var actPanel = new StackPanel();
        var tabRoots = Tabs.Select(t => Load(t.Id, t.Xaml, tabPanel)).ToList();
        var actRoots = Acts.Select(t => Load(t.Id, t.Xaml, actPanel)).ToList();
        var w = new Window { Width = 1200, Height = 6000, Content = new StackPanel { Children = { tabPanel, actPanel } } };
        w.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        foreach (var (id, root, error) in tabRoots.Concat(actRoots))
        {
            if (error is not null) { lines.Add($"error|{id}|{error}"); continue; }
            if (Find(root!, id) is not { } target) { lines.Add($"absent|{id}"); continue; }
            var p = ControlAutomationPeer.CreatePeerForElement(target);
            lines.Add($"view|{id}|ctrl={p.IsControlElement()}|focus={p.IsKeyboardFocusable()}");
        }

        // ── 1. Tab ──
        var start = tabRoots.First(r => r.Id == "Kt_Start").Root;
        if (start is null) lines.Add("tab|end|no start");
        else
        {
            start.Focus(NavigationMethod.Tab);
            Run();
            var seq = 0;
            for (var i = 0; ; i++)
            {
                if (i == 120) { lines.Add("tab|end|120 steps"); break; }
                Press(w, PhysicalKey.Tab, RawInputModifiers.None);
                var who = w.FocusManager?.GetFocusedElement() is Control f ? Owner(f) : "-";
                if (who == "Kt_Start") { lines.Add("tab|end|back to start"); break; }
                lines.Add($"tab|{++seq:00}|{who}");
                if (who == "Kt_End") { lines.Add("tab|end|reached Kt_End"); break; }
            }
        }

        // ── 2. Enter／空白鍵 ──
        var counters = new Dictionary<string, Counter>();
        foreach (var (id, root, error) in actRoots)
        {
            if (error is not null || Find(root!, id) is not { } t) continue;
            var c = counters[id] = new Counter();
            t.AddHandler(InputElement.PointerPressedEvent, (_, _) => c.Pointer++, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);
            t.AddHandler(InputElement.TappedEvent, (_, _) => c.Tapped++, RoutingStrategies.Bubble, handledEventsToo: true);
            if (t is Button b) b.Click += (_, _) => c.Click++;
        }
        void Report(string id, string key) { var c = counters[id]; lines.Add($"act|{id}|{key}|tapped={c.Tapped}|pointer={c.Pointer}|click={c.Click}"); c.Tapped = c.Pointer = c.Click = 0; }
        var focusable = new[] { "Ka_Button", "Ka_BorderFocusable", "Ka_ContentControlFocusable", "Ka_UserControlFocusable", "Ka_ControlFocusable", "Ka_TextBlockFocusable", "Ka_LabelFocusable",
            "Ka_GridFocusable", "Ka_StackPanelFocusable", "Ka_PanelFocusable", "Ka_ImageFocusable", "Ka_PathIconFocusable",
            "Ka_DockPanelFocusable", "Ka_WrapPanelFocusable", "Ka_UniformGridFocusable", "Ka_EllipseFocusable" };
        foreach (var id in focusable.Where(counters.ContainsKey))
        {
            var t = Find(actRoots.First(r => r.Id == id).Root!, id)!;
            foreach (var (key, phys) in new[] { ("enter", PhysicalKey.Enter), ("space", PhysicalKey.Space) })
            {
                var focused = t.Focus(NavigationMethod.Tab);
                Run();
                if (!focused || !ReferenceEquals(w.FocusManager?.GetFocusedElement(), t)) { lines.Add($"act|{id}|{key}|not focused"); continue; }
                Press(w, phys, RawInputModifiers.None);
                Report(id, key);
            }
        }
        // 不進 Tab 的兩條路：焦點放在起點那顆按鈕上，按快速鍵
        if (start is not null)
        {
            foreach (var (id, key, phys, mods) in new[]
            {
                ("Ka_HotKey", "ctrl-j", PhysicalKey.J, RawInputModifiers.Control),
                ("Ka_HotKeyNotFocusable", "ctrl-k", PhysicalKey.K, RawInputModifiers.Control),
                ("Ka_Access", "alt-q", PhysicalKey.Q, RawInputModifiers.Alt),
                ("Ka_AccessNotFocusable", "alt-z", PhysicalKey.Z, RawInputModifiers.Alt),
                ("Ka_AccessToggle", "alt-b", PhysicalKey.B, RawInputModifiers.Alt),
                ("Ka_AccessCheck", "alt-w", PhysicalKey.W, RawInputModifiers.Alt),
                ("Ka_AccessRadio", "alt-y", PhysicalKey.Y, RawInputModifiers.Alt),
                ("Ka_AccessRepeat", "alt-m", PhysicalKey.M, RawInputModifiers.Alt),
                ("Ka_AccessHyperlink", "alt-d", PhysicalKey.D, RawInputModifiers.Alt),
            })
            {
                if (!counters.ContainsKey(id)) continue;
                start.Focus(NavigationMethod.Tab);
                Run();
                // 存取鍵兩種按法都試：按住 Alt 再按字母、先按一下 Alt 再按字母（Avalonia 兩種都可能接）
                if (mods == RawInputModifiers.Alt)
                {
                    w.KeyPressQwerty(PhysicalKey.AltLeft, RawInputModifiers.None);
                    Press(w, phys, RawInputModifiers.Alt);
                    w.KeyReleaseQwerty(PhysicalKey.AltLeft, RawInputModifiers.Alt);
                    Run();
                    Report(id, key + "-held");
                    start.Focus(NavigationMethod.Tab);
                    Run();
                    Press(w, PhysicalKey.AltLeft, RawInputModifiers.None);
                    Press(w, phys, RawInputModifiers.None);
                    Report(id, key + "-tapped");
                    Press(w, PhysicalKey.Escape, RawInputModifiers.None);
                }
                else
                {
                    w.KeyPressQwerty(PhysicalKey.ControlLeft, RawInputModifiers.None);
                    Press(w, phys, mods);
                    w.KeyReleaseQwerty(PhysicalKey.ControlLeft, mods);
                    Run();
                    Report(id, key);
                }
            }
        }
        w.Close();

        foreach (var l in lines) Console.WriteLine(l);
        // 正向對照：按鍵真的到了嗎
        if (!lines.Contains("act|Ka_Button|enter|tapped=0|pointer=0|click=1") || !lines.Contains("act|Ka_Button|space|tapped=0|pointer=0|click=1"))
        {
            Console.Error.WriteLine("positive control failed: Enter and Space must each click Ka_Button once — the keys did not arrive, every 0 above means nothing");
            return 2;
        }
        if (factsPath is null) return 0;
        if (!check) { File.WriteAllLines(factsPath, lines); Console.Error.WriteLine($"wrote {factsPath}"); return 0; }
        var frozen = File.ReadAllLines(factsPath).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
        var now = lines.Where(l => !l.StartsWith('#')).ToList();
        var missing = frozen.Except(now).ToList();
        var extra = now.Except(frozen).ToList();
        foreach (var m in missing) Console.Error.WriteLine("frozen only:   " + m);
        foreach (var x in extra) Console.Error.WriteLine("measured only: " + x);
        Console.Error.WriteLine(missing.Count + extra.Count == 0 ? $"keys: {now.Count} lines, all match" : $"keys: {missing.Count + extra.Count} difference(s)");
        return missing.Count + extra.Count == 0 ? 0 : 1;
    }

    private static void Run() => Avalonia.Threading.Dispatcher.UIThread.RunJobs();

    private static void Press(Window w, PhysicalKey key, RawInputModifiers mods)
    {
        w.KeyPressQwerty(key, mods);
        w.KeyReleaseQwerty(key, mods);
        Run();
    }

    private static (string Id, Control? Root, string? Error) Load(string id, string xaml, StackPanel into)
    {
        try
        {
            var root = AvaloniaRuntimeXamlLoader.Parse<Control>(Wrap(xaml), typeof(Keys).Assembly);
            into.Children.Add(root);
            return (id, root, null);
        }
        catch (Exception e) { return (id, null, e.GetType().Name + ": " + e.Message.Replace('\r', ' ').Replace('\n', ' ')); }
    }

    /// <summary>焦點落在的元素：它自己或最近的、名字是 Kt_ 開頭的祖先。</summary>
    private static string Owner(Control c)
    {
        for (Visual? v = c; v is not null; v = v.GetVisualParent())
            if (v is Control k && k.Name is { } n && n.StartsWith("Kt_", StringComparison.Ordinal))
                return ReferenceEquals(k, c) ? n : $"in:{n}:{c.GetType().Name}";
        return "other:" + c.GetType().Name;
    }

    private static Control? Find(Control root, string id) =>
        root.Name == id ? root
        : root.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == id)
          ?? root.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == id);

    private static string Wrap(string body)
    {
        var start = body.IndexOf('<') + 1;
        var end = body.IndexOfAny([' ', '/', '>'], start);
        return body.Insert(end, " xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"" + Ns);
    }
}

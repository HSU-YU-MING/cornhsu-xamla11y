// 第二輪：照語料的形狀寫的 XAML 探針，在執行期載入（AvaloniaRuntimeXamlLoader），直接問 AutomationPeer。
// 第一輪（A11y.cs）是程式碼建的控制項、一層深；規則要判的是**寫在 XAML 裡的樣子**，
// 而真實 Avalonia 專案最常見的按鈕是「StackPanel 裡放圖示＋一段字」—— 那種名稱是什麼，第一輪沒量。
//
// 輸出（凍在 facts/avalonia-names.txt，`--names --check` 逐列比）：
//   name|<探針>|<AutomationControlType>|<名稱>     名稱：空的或 null 寫 -；空白、控制字元與非 ASCII 寫成 U+XXXX（主控台編碼吃不掉）
//   view|<探針>|ctrl=<IsControlElement>|focus=<IsKeyboardFocusable>
//   kids|<探針>|<子 peer 的數目>                   螢幕閱讀器在名稱是空的時候會不會往下找，靠這一格解釋
//   inner|<探針>|<型別>|<名稱>|focus=             外殼不是文字框、裡面有一個的（AutoCompleteBox…）：那個文字框念什麼
//   stop|<探針>|<元素型別>|<型別>|<名稱>          自己拿不到鍵盤焦點的（Expander、DatePicker…）：Tab 停的那一個念什麼
//   error|<探針>|<例外>                            探針本身寫錯（屬性不存在）—— 不是量到的答案
//   absent|<探針>                                  載入了但找不到那個元素（沒實體化）
// ⚠ 每一支探針的根都要有 Name="<探針>"（或裡面的元素有），沒有的話印 absent，不會靜靜地少一列。
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

internal static class Probes
{
    private const string Icon = "<PathIcon Data=\"M0,0 L10,10\"/>";

    /// <summary>(探針, 標記)。標記裡用 Name="P_…" 標出要問的那個元素。</summary>
    public static readonly (string Id, string Xaml)[] All =
    [
        // ── 按鈕的內容：一層、兩層、圖示＋字 ──
        ("P_BtnString", "<Button Name=\"P_BtnString\" Content=\"Save\"/>"),
        ("P_BtnInnerText", "<Button Name=\"P_BtnInnerText\">Save</Button>"),
        ("P_BtnTextBlock", "<Button Name=\"P_BtnTextBlock\"><TextBlock Text=\"Save\"/></Button>"),
        ("P_BtnRuns", "<Button Name=\"P_BtnRuns\"><TextBlock><Run Text=\"Save\"/><Run Text=\" all\"/></TextBlock></Button>"),
        ("P_BtnStackIconText", $"<Button Name=\"P_BtnStackIconText\"><StackPanel Orientation=\"Horizontal\">{Icon}<TextBlock Text=\"Save\"/></StackPanel></Button>"),
        ("P_BtnStackTwo", "<Button Name=\"P_BtnStackTwo\"><StackPanel><TextBlock Text=\"Save\"/><TextBlock Text=\"All\"/></StackPanel></Button>"),
        ("P_BtnGridText", "<Button Name=\"P_BtnGridText\"><Grid><TextBlock Text=\"Save\"/></Grid></Button>"),
        ("P_BtnDeep", "<Button Name=\"P_BtnDeep\"><Border><Grid><TextBlock Text=\"Save\"/></Grid></Border></Button>"),
        ("P_BtnLabel", "<Button Name=\"P_BtnLabel\"><Label Content=\"Save\"/></Button>"),
        ("P_BtnIcon", $"<Button Name=\"P_BtnIcon\">{Icon}</Button>"),
        ("P_BtnImage", "<Button Name=\"P_BtnImage\"><Image Width=\"16\" Height=\"16\"/></Button>"),
        ("P_BtnEmpty", "<Button Name=\"P_BtnEmpty\"/>"),
        ("P_BtnAccess", "<Button Name=\"P_BtnAccess\" Content=\"_Save\"/>"),
        ("P_BtnAccessTextEl", "<Button Name=\"P_BtnAccessTextEl\"><AccessText Text=\"_Save\"/></Button>"),
        ("P_BtnSelectable", "<Button Name=\"P_BtnSelectable\"><SelectableTextBlock Text=\"Save\"/></Button>"),

        // ── 按鈕內容的規則：哪一段字、跳不跳過空的與藏起來的、深度優先還是廣度優先 ──
        ("P_BtnFirstEmpty", "<Button Name=\"P_BtnFirstEmpty\"><StackPanel><TextBlock Text=\"\"/><TextBlock Text=\"Save\"/></StackPanel></Button>"),
        ("P_BtnFirstHidden", "<Button Name=\"P_BtnFirstHidden\"><StackPanel><TextBlock IsVisible=\"False\" Text=\"Hidden\"/><TextBlock Text=\"Save\"/></StackPanel></Button>"),
        ("P_BtnDepthFirst", "<Button Name=\"P_BtnDepthFirst\"><StackPanel><Border><TextBlock Text=\"Deep\"/></Border><TextBlock Text=\"Save\"/></StackPanel></Button>"),
        ("P_BtnTextBox", "<Button Name=\"P_BtnTextBox\"><TextBox Text=\"typed\"/></Button>"),
        ("P_BtnCheckBox", "<Button Name=\"P_BtnCheckBox\"><CheckBox Content=\"Inner\"/></Button>"),
        ("P_BtnInnerNamed", $"<Button Name=\"P_BtnInnerNamed\"><StackPanel><PathIcon AutomationProperties.Name=\"Close\" Data=\"M0,0 L10,10\"/></StackPanel></Button>"),
        ("P_BtnImageLabel", "<Button Name=\"P_BtnImageLabel\"><StackPanel><Image Width=\"16\" Height=\"16\"/><Label Content=\"Save\"/></StackPanel></Button>"),
        ("P_BtnTemplate", "<Button Name=\"P_BtnTemplate\" Content=\"Save\"><Button.ContentTemplate><DataTemplate><TextBlock Text=\"Drawn\"/></DataTemplate></Button.ContentTemplate></Button>"),
        ("P_BtnTemplateBound", "<Button Name=\"P_BtnTemplateBound\" Content=\"Save\"><Button.ContentTemplate><DataTemplate><StackPanel><PathIcon Data=\"M0,0 L10,10\"/><TextBlock Text=\"{Binding}\"/></StackPanel></DataTemplate></Button.ContentTemplate></Button>"),
        ("P_BtnNumber", "<Button Name=\"P_BtnNumber\" xmlns:sys=\"clr-namespace:System;assembly=System.Runtime\"><sys:Int32>42</sys:Int32></Button>"),
        ("P_BtnViewbox", "<Button Name=\"P_BtnViewbox\"><Viewbox><TextBlock Text=\"Save\"/></Viewbox></Button>"),
        ("P_BtnTextBlockNamed", "<Button Name=\"P_BtnTextBlockNamed\"><TextBlock AutomationProperties.Name=\"Spoken\" Text=\"Save\"/></Button>"),
        ("P_BtnContentControl", "<Button Name=\"P_BtnContentControl\"><ContentControl Content=\"Save\"/></Button>"),

        // ── 標題型：各自讀什麼 ──
        ("P_TabItemLabel", "<TabControl><TabItem Name=\"P_TabItemLabel\"><TabItem.Header><Label Content=\"General\"/></TabItem.Header></TabItem></TabControl>"),
        ("P_TabItemBorderText", "<TabControl><TabItem Name=\"P_TabItemBorderText\"><TabItem.Header><Border><TextBlock Text=\"General\"/></Border></TabItem.Header></TabItem></TabControl>"),
        ("P_TabItemAccess", "<TabControl><TabItem Name=\"P_TabItemAccess\" Header=\"_General\"/></TabControl>"),
        ("P_TabItemContentOnly", "<TabControl><TabItem Name=\"P_TabItemContentOnly\" Content=\"Body\"/></TabControl>"),
        ("P_TabItemHeaderContent", "<TabControl><TabItem Name=\"P_TabItemHeaderContent\" Header=\"General\" Content=\"Body\"/></TabControl>"),
        ("P_MenuItemAccessText", "<Menu><MenuItem Name=\"P_MenuItemAccessText\"><MenuItem.Header><AccessText Text=\"_Open\"/></MenuItem.Header></MenuItem></Menu>"),
        ("P_MenuItemIconHeader", $"<Menu><MenuItem Name=\"P_MenuItemIconHeader\" Header=\"Open\"><MenuItem.Icon>{Icon}</MenuItem.Icon></MenuItem></Menu>"),
        ("P_TreeViewItemTextBlock", "<TreeView><TreeViewItem Name=\"P_TreeViewItemTextBlock\"><TreeViewItem.Header><TextBlock Text=\"Folder\"/></TreeViewItem.Header></TreeViewItem></TreeView>"),
        ("P_TreeViewItemNamed", "<TreeView><TreeViewItem Name=\"P_TreeViewItemNamed\" AutomationProperties.Name=\"Folder\" Header=\"Folder\"/></TreeView>"),
        ("P_ExpanderStack", $"<Expander Name=\"P_ExpanderStack\"><Expander.Header><StackPanel>{Icon}<TextBlock Text=\"More\"/></StackPanel></Expander.Header></Expander>"),
        ("P_ExpanderIcon", $"<Expander Name=\"P_ExpanderIcon\"><Expander.Header>{Icon}</Expander.Header></Expander>"),
        ("P_ExpanderNameOnly", "<Expander Name=\"P_ExpanderNameOnly\" AutomationProperties.Name=\"Details\"/>"),
        ("P_ExpanderLabeledBy", "<StackPanel><TextBlock Name=\"L9\" Text=\"Details\"/><Expander Name=\"P_ExpanderLabeledBy\" AutomationProperties.LabeledBy=\"{Binding #L9}\"/></StackPanel>"),
        ("P_ExpanderBare", "<Expander Name=\"P_ExpanderBare\"/>"),
        ("P_MenuItemStack", $"<Menu><MenuItem Name=\"P_MenuItemStack\"><MenuItem.Header><StackPanel>{Icon}<TextBlock Text=\"Open\"/></StackPanel></MenuItem.Header></MenuItem></Menu>"),
        ("P_DatePickerNamed", "<DatePicker Name=\"P_DatePickerNamed\" AutomationProperties.Name=\"Birthday\"/>"),
        ("P_ExpanderNamed", "<Expander Name=\"P_ExpanderNamed\" AutomationProperties.Name=\"More\" Header=\"More\"/>"),
        ("P_ExpanderContent", "<Expander Name=\"P_ExpanderContent\" Header=\"More\" Content=\"Body\" IsExpanded=\"True\"/>"),
        ("P_HeaderedContent", "<HeaderedContentControl Name=\"P_HeaderedContent\" Header=\"Title\" Content=\"Body\"/>"),
        ("P_GroupBox", "<HeaderedContentControl Name=\"P_GroupBox\" Header=\"Title\"><TextBox/></HeaderedContentControl>"),
        ("P_ComboItem", "<ComboBox IsDropDownOpen=\"True\"><ComboBoxItem Name=\"P_ComboItem\" Content=\"First\"/></ComboBox>"),
        ("P_ComboNamed", "<ComboBox Name=\"P_ComboNamed\" AutomationProperties.Name=\"Size\"/>"),
        ("P_SliderNamed", "<Slider Name=\"P_SliderNamed\" AutomationProperties.Name=\"Volume\"/>"),
        ("P_ToggleSwitchNamed", "<ToggleSwitch Name=\"P_ToggleSwitchNamed\" AutomationProperties.Name=\"Wi-Fi\"/>"),
        ("P_LabelAccess", "<Label Name=\"P_LabelAccess\" Content=\"_Email\"/>"),
        ("P_UserControlNamed", "<UserControl Name=\"P_UserControlNamed\" AutomationProperties.Name=\"Panel\"><TextBlock Text=\"Hello\"/></UserControl>"),
        ("P_NameTab", "<Button Name=\"P_NameTab\" AutomationProperties.Name=\"&#x9;\" Content=\"Save\"/>"),
        ("P_NameNbsp", "<Button Name=\"P_NameNbsp\" AutomationProperties.Name=\"&#xA0;\" Content=\"Save\"/>"),
        ("P_NameZeroWidth", "<Button Name=\"P_NameZeroWidth\" AutomationProperties.Name=\"&#x200B;\" Content=\"Save\"/>"),
        ("P_ContentSpace", "<Button Name=\"P_ContentSpace\" Content=\" \"/>"),
        ("P_LabeledByEmpty", "<StackPanel><TextBlock Name=\"L5\" Text=\"\"/><Button Name=\"P_LabeledByEmpty\" AutomationProperties.LabeledBy=\"{Binding #L5}\" Content=\"Save\"/></StackPanel>"),
        ("P_LabeledByLabel", "<StackPanel><Label Name=\"L6\" Content=\"Phone\"/><TextBox Name=\"P_LabeledByLabel\" AutomationProperties.LabeledBy=\"{Binding #L6}\"/></StackPanel>"),
        ("P_LabeledByElementName", "<StackPanel><TextBlock Name=\"L7\" Text=\"Phone\"/><TextBox Name=\"P_LabeledByElementName\" AutomationProperties.LabeledBy=\"{Binding ElementName=L7}\"/></StackPanel>"),

        // ── 明寫的名稱、空字串、空白、說明、提示 ──
        ("P_NameWins", "<Button Name=\"P_NameWins\" AutomationProperties.Name=\"Close\" Content=\"Save\"/>"),
        ("P_NameEmpty", "<Button Name=\"P_NameEmpty\" AutomationProperties.Name=\"\" Content=\"Save\"/>"),
        ("P_NameSpace", "<Button Name=\"P_NameSpace\" AutomationProperties.Name=\" \" Content=\"Save\"/>"),
        ("P_NameOnIcon", $"<Button Name=\"P_NameOnIcon\" AutomationProperties.Name=\"Close\">{Icon}</Button>"),
        ("P_TipIcon", $"<Button Name=\"P_TipIcon\" ToolTip.Tip=\"Close\">{Icon}</Button>"),
        ("P_TipContent", "<Button Name=\"P_TipContent\" ToolTip.Tip=\"Close\" Content=\"Save\"/>"),
        ("P_HelpIcon", $"<Button Name=\"P_HelpIcon\" AutomationProperties.HelpText=\"Close\">{Icon}</Button>"),

        // ── LabeledBy 與 Label.Target（XAML 的寫法）──
        ("P_LabeledBy", $"<StackPanel><TextBlock Name=\"L1\" Text=\"Phone\"/><TextBox Name=\"P_LabeledBy\" AutomationProperties.LabeledBy=\"{{Binding #L1}}\"/></StackPanel>"),
        ("P_LabeledByBtn", $"<StackPanel><TextBlock Name=\"L2\" Text=\"Phone\"/><Button Name=\"P_LabeledByBtn\" AutomationProperties.LabeledBy=\"{{Binding #L2}}\">{Icon}</Button></StackPanel>"),
        ("P_LabeledByVsContent", "<StackPanel><TextBlock Name=\"L3\" Text=\"Phone\"/><Button Name=\"P_LabeledByVsContent\" AutomationProperties.LabeledBy=\"{Binding #L3}\" Content=\"Save\"/></StackPanel>"),
        ("P_NameVsLabeledBy", "<StackPanel><TextBlock Name=\"L4\" Text=\"Phone\"/><TextBox Name=\"P_NameVsLabeledBy\" AutomationProperties.Name=\"Email\" AutomationProperties.LabeledBy=\"{Binding #L4}\"/></StackPanel>"),
        ("P_LabelTarget", "<StackPanel><Label Content=\"Email\" Target=\"{Binding #P_LabelTarget}\"/><TextBox Name=\"P_LabelTarget\"/></StackPanel>"),
        ("P_LabelTargetAccess", "<StackPanel><Label Content=\"_Email\" Target=\"{Binding #P_LabelTargetAccess}\"/><TextBox Name=\"P_LabelTargetAccess\"/></StackPanel>"),

        // ── 輸入框 ──
        ("P_TextBoxBare", "<TextBox Name=\"P_TextBoxBare\"/>"),
        ("P_TextBoxText", "<TextBox Name=\"P_TextBoxText\" Text=\"hello\"/>"),
        ("P_TextBoxPlaceholder", "<TextBox Name=\"P_TextBoxPlaceholder\" PlaceholderText=\"Search\"/>"),
        ("P_TextBoxWatermark", "<TextBox Name=\"P_TextBoxWatermark\" Watermark=\"Search\"/>"),
        ("P_TextBoxNamed", "<TextBox Name=\"P_TextBoxNamed\" AutomationProperties.Name=\"Search\"/>"),
        ("P_TextBoxTip", "<TextBox Name=\"P_TextBoxTip\" ToolTip.Tip=\"Search\"/>"),
        ("P_TextBoxInnerLeft", "<TextBox Name=\"P_TextBoxInnerLeft\"><TextBox.InnerLeftContent><TextBlock Text=\"Search\"/></TextBox.InnerLeftContent></TextBox>"),
        ("P_MaskedTextBox", "<MaskedTextBox Name=\"P_MaskedTextBox\" Mask=\"000\"/>"),
        ("P_AutoComplete", "<AutoCompleteBox Name=\"P_AutoComplete\"/>"),
        ("P_AutoCompletePlaceholder", "<AutoCompleteBox Name=\"P_AutoCompletePlaceholder\" PlaceholderText=\"Search\"/>"),
        ("P_NumericBare", "<NumericUpDown Name=\"P_NumericBare\"/>"),
        ("P_NumericPlaceholder", "<NumericUpDown Name=\"P_NumericPlaceholder\" PlaceholderText=\"Count\"/>"),
        ("P_ComboBare", "<ComboBox Name=\"P_ComboBare\"/>"),
        ("P_ComboPlaceholder", "<ComboBox Name=\"P_ComboPlaceholder\" PlaceholderText=\"Pick\"/>"),
        ("P_ComboSelected", "<ComboBox Name=\"P_ComboSelected\" SelectedIndex=\"0\"><ComboBoxItem Content=\"First\"/><ComboBoxItem Content=\"Second\"/></ComboBox>"),
        ("P_SliderBare", "<Slider Name=\"P_SliderBare\"/>"),
        ("P_DatePickerBare", "<DatePicker Name=\"P_DatePickerBare\"/>"),
        ("P_TimePickerBare", "<TimePicker Name=\"P_TimePickerBare\"/>"),
        ("P_CalendarDatePickerBare", "<CalendarDatePicker Name=\"P_CalendarDatePickerBare\"/>"),
        ("P_CalendarDatePickerPlaceholder", "<CalendarDatePicker Name=\"P_CalendarDatePickerPlaceholder\" PlaceholderText=\"Date\"/>"),
        ("P_CalendarBare", "<Calendar Name=\"P_CalendarBare\"/>"),

        // ── 按鈕家族 ──
        ("P_ToggleButton", "<ToggleButton Name=\"P_ToggleButton\" Content=\"Bold\"/>"),
        ("P_RepeatButton", "<RepeatButton Name=\"P_RepeatButton\" Content=\"More\"/>"),
        ("P_CheckBox", "<CheckBox Name=\"P_CheckBox\" Content=\"Remember\"/>"),
        ("P_CheckBoxStack", $"<CheckBox Name=\"P_CheckBoxStack\"><StackPanel Orientation=\"Horizontal\">{Icon}<TextBlock Text=\"Remember\"/></StackPanel></CheckBox>"),
        ("P_CheckBoxBare", "<CheckBox Name=\"P_CheckBoxBare\"/>"),
        ("P_RadioButton", "<RadioButton Name=\"P_RadioButton\" Content=\"A\"/>"),
        ("P_Hyperlink", "<HyperlinkButton Name=\"P_Hyperlink\" Content=\"Docs\"/>"),
        ("P_SplitButton", "<SplitButton Name=\"P_SplitButton\" Content=\"Paste\"/>"),
        ("P_DropDownButton", "<DropDownButton Name=\"P_DropDownButton\" Content=\"More\"/>"),
        ("P_ToggleSplitButton", "<ToggleSplitButton Name=\"P_ToggleSplitButton\" Content=\"Bold\"/>"),
        ("P_ToggleSwitchContent", "<ToggleSwitch Name=\"P_ToggleSwitchContent\" Content=\"Wi-Fi\"/>"),
        ("P_ToggleSwitchOnOff", "<ToggleSwitch Name=\"P_ToggleSwitchOnOff\" OnContent=\"On!\" OffContent=\"Off!\"/>"),
        ("P_ToggleSwitchOnOffChecked", "<ToggleSwitch Name=\"P_ToggleSwitchOnOffChecked\" IsChecked=\"True\" OnContent=\"On!\" OffContent=\"Off!\"/>"),
        ("P_ToggleSwitchBare", "<ToggleSwitch Name=\"P_ToggleSwitchBare\"/>"),

        // ── 頁籤、選單、展開、樹 ──
        ("P_TabItem", "<TabControl><TabItem Name=\"P_TabItem\" Header=\"General\"/></TabControl>"),
        ("P_TabItemStack", $"<TabControl><TabItem Name=\"P_TabItemStack\"><TabItem.Header><StackPanel Orientation=\"Horizontal\">{Icon}<TextBlock Text=\"General\"/></StackPanel></TabItem.Header></TabItem></TabControl>"),
        ("P_TabItemTextBlock", "<TabControl><TabItem Name=\"P_TabItemTextBlock\"><TabItem.Header><TextBlock Text=\"General\"/></TabItem.Header></TabItem></TabControl>"),
        ("P_TabControlBare", "<TabControl Name=\"P_TabControlBare\"><TabItem Header=\"General\"/></TabControl>"),
        ("P_MenuItem", "<Menu><MenuItem Name=\"P_MenuItem\" Header=\"Open\"/></Menu>"),
        ("P_MenuItemAccess", "<Menu><MenuItem Name=\"P_MenuItemAccess\" Header=\"_Open\"/></Menu>"),
        ("P_MenuItemTextBlock", "<Menu><MenuItem Name=\"P_MenuItemTextBlock\"><MenuItem.Header><TextBlock Text=\"Open\"/></MenuItem.Header></MenuItem></Menu>"),
        ("P_MenuBare", "<Menu Name=\"P_MenuBare\"><MenuItem Header=\"Open\"/></Menu>"),
        ("P_Expander", "<Expander Name=\"P_Expander\" Header=\"More\"/>"),
        ("P_ExpanderTextBlock", "<Expander Name=\"P_ExpanderTextBlock\"><Expander.Header><TextBlock Text=\"More\"/></Expander.Header></Expander>"),
        ("P_TreeViewItem", "<TreeView><TreeViewItem Name=\"P_TreeViewItem\" Header=\"Folder\"/></TreeView>"),
        ("P_TreeViewItemStack", $"<TreeView><TreeViewItem Name=\"P_TreeViewItemStack\"><TreeViewItem.Header><StackPanel Orientation=\"Horizontal\">{Icon}<TextBlock Text=\"Folder\"/></StackPanel></TreeViewItem.Header></TreeViewItem></TreeView>"),
        ("P_TreeViewBare", "<TreeView Name=\"P_TreeViewBare\"><TreeViewItem Header=\"Folder\"/></TreeView>"),

        // ── 清單與項目 ──
        ("P_ListBoxBare", "<ListBox Name=\"P_ListBoxBare\"><ListBoxItem Content=\"Row\"/></ListBox>"),
        ("P_ListBoxNamed", "<ListBox Name=\"P_ListBoxNamed\" AutomationProperties.Name=\"Files\"><ListBoxItem Content=\"Row\"/></ListBox>"),
        ("P_ListBoxItem", "<ListBox><ListBoxItem Name=\"P_ListBoxItem\" Content=\"Row\"/></ListBox>"),
        ("P_ListBoxItemTextBlock", "<ListBox><ListBoxItem Name=\"P_ListBoxItemTextBlock\"><TextBlock Text=\"Row\"/></ListBoxItem></ListBox>"),
        ("P_ListBoxItemStack", $"<ListBox><ListBoxItem Name=\"P_ListBoxItemStack\"><StackPanel Orientation=\"Horizontal\">{Icon}<TextBlock Text=\"Row\"/></StackPanel></ListBoxItem></ListBox>"),
        ("P_ListBoxItemIcon", $"<ListBox><ListBoxItem Name=\"P_ListBoxItemIcon\">{Icon}</ListBoxItem></ListBox>"),
        ("P_ItemsControl", "<ItemsControl Name=\"P_ItemsControl\"><TextBlock Text=\"Row\"/></ItemsControl>"),

        // ── 版面與文字 ──
        ("P_TextBlock", "<TextBlock Name=\"P_TextBlock\" Text=\"Hello\"/>"),
        ("P_SelectableTextBlock", "<SelectableTextBlock Name=\"P_SelectableTextBlock\" Text=\"Hello\"/>"),
        ("P_Label", "<Label Name=\"P_Label\" Content=\"Email\"/>"),
        ("P_ContentControlText", "<ContentControl Name=\"P_ContentControlText\" Content=\"Hello\"/>"),
        ("P_ContentControlNamed", "<ContentControl Name=\"P_ContentControlNamed\" AutomationProperties.Name=\"Region\" Content=\"Hello\"/>"),
        ("P_UserControl", "<UserControl Name=\"P_UserControl\"><TextBlock Text=\"Hello\"/></UserControl>"),
        ("P_Border", "<Border Name=\"P_Border\" Width=\"10\" Height=\"10\"/>"),
        ("P_StackPanel", "<StackPanel Name=\"P_StackPanel\"><TextBlock Text=\"Hello\"/></StackPanel>"),
        ("P_Grid", "<Grid Name=\"P_Grid\"><TextBlock Text=\"Hello\"/></Grid>"),
        ("P_Panel", "<Panel Name=\"P_Panel\"><TextBlock Text=\"Hello\"/></Panel>"),
        ("P_Viewbox", "<Viewbox Name=\"P_Viewbox\" Width=\"10\" Height=\"10\"><TextBlock Text=\"Hello\"/></Viewbox>"),
        ("P_PathIcon", "<PathIcon Name=\"P_PathIcon\" Data=\"M0,0 L10,10\"/>"),
        ("P_Image", "<Image Name=\"P_Image\" Width=\"16\" Height=\"16\"/>"),
        ("P_ImageNamed", "<Image Name=\"P_ImageNamed\" Width=\"16\" Height=\"16\" AutomationProperties.Name=\"Logo\"/>"),
        ("P_Rectangle", "<Rectangle Name=\"P_Rectangle\" Width=\"10\" Height=\"10\"/>"),
        ("P_Path", "<Path Name=\"P_Path\" Data=\"M0,0 L10,10\"/>"),
        ("P_Separator", "<Separator Name=\"P_Separator\"/>"),
        ("P_ScrollViewer", "<ScrollViewer Name=\"P_ScrollViewer\" Height=\"40\"><TextBlock Text=\"Hello\"/></ScrollViewer>"),
        ("P_ProgressBar", "<ProgressBar Name=\"P_ProgressBar\"/>"),
        ("P_ProgressBarText", "<ProgressBar Name=\"P_ProgressBarText\" ShowProgressText=\"True\" Value=\"40\"/>"),
    ];

    public static int Run(bool check, string? factsPath)
    {
        var lines = new List<string> { $"# Avalonia {typeof(Application).Assembly.GetName().Version}, {OracleApp.ThemeName}, headless; probes {All.Length}" };
        var panel = new StackPanel();
        var roots = new List<(string Id, Control? Root, string? Error)>();
        foreach (var (id, xaml) in All)
        {
            try
            {
                var root = AvaloniaRuntimeXamlLoader.Parse<Control>(Wrap(xaml));
                panel.Children.Add(root);
                roots.Add((id, root, null));
            }
            catch (Exception e)
            {
                roots.Add((id, null, e.GetType().Name + ": " + OneLine(e.Message)));
            }
        }
        var w = new Window { Width = 1200, Height = 6000, Content = new ScrollViewer { Content = panel } };
        w.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        foreach (var (id, root, error) in roots)
        {
            if (error is not null) { lines.Add($"error|{id}|{error}"); continue; }
            var target = Find(root!, id);
            if (target is null) { lines.Add($"absent|{id}"); continue; }
            var p = ControlAutomationPeer.CreatePeerForElement(target);
            string name;
            try { name = Show(p.GetName()); } catch (Exception e) { name = "!" + e.GetType().Name; }
            lines.Add($"name|{id}|{p.GetAutomationControlType()}|{name}");
            lines.Add($"view|{id}|ctrl={p.IsControlElement()}|focus={p.IsKeyboardFocusable()}");
            int kids;
            try { kids = p.GetChildren().Count; } catch { kids = -1; }
            lines.Add($"kids|{id}|{kids}");
            // 外殼不是文字框的（AutoCompleteBox、NumericUpDown、ComboBox…），鍵盤焦點可能落在裡面那個文字框：
            // 螢幕閱讀器念的是那一個，所以也要量它（WinUI 的 AutoSuggestBox 就是這樣，坑 138）
            if (target is not TextBox && target.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is { } inner)
            {
                var ip = ControlAutomationPeer.CreatePeerForElement(inner);
                lines.Add($"inner|{id}|{ip.GetAutomationControlType()}|{Show(ip.GetName())}|focus={ip.IsKeyboardFocusable()}");
            }
            // 自己拿不到鍵盤焦點的（Expander、DatePicker…），按 Tab 停的是裡面那一個：念的是它
            if (!p.IsKeyboardFocusable()
                && target.GetVisualDescendants().OfType<Control>().FirstOrDefault(d => ControlAutomationPeer.CreatePeerForElement(d).IsKeyboardFocusable()) is { } stop)
            {
                var sp = ControlAutomationPeer.CreatePeerForElement(stop);
                lines.Add($"stop|{id}|{stop.GetType().Name}|{sp.GetAutomationControlType()}|{Show(sp.GetName())}");
            }
        }
        w.Close();

        foreach (var l in lines) Console.WriteLine(l);
        if (factsPath is null) return 0;
        if (!check) { File.WriteAllLines(factsPath, lines); Console.Error.WriteLine($"wrote {factsPath}"); return 0; }

        // 比對：凍結表裡以 # 開頭的是註解；其餘逐列一樣才算過
        var frozen = File.ReadAllLines(factsPath).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
        var now = lines.Where(l => !l.StartsWith('#')).ToList();
        var missing = frozen.Except(now).ToList();
        var extra = now.Except(frozen).ToList();
        foreach (var m in missing) Console.Error.WriteLine("frozen only:   " + m);
        foreach (var x in extra) Console.Error.WriteLine("measured only: " + x);
        Console.Error.WriteLine(missing.Count + extra.Count == 0 ? $"facts: {now.Count} lines, all match" : $"facts: {missing.Count + extra.Count} difference(s)");
        return missing.Count + extra.Count == 0 ? 0 : 1;
    }

    /// <summary>在第一個標籤的名字後面插入預設 xmlns。</summary>
    internal static string Wrap(string body)
    {
        var start = body.IndexOf('<') + 1;
        var end = body.IndexOfAny([' ', '/', '>'], start);
        return body.Insert(end, " xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"");
    }

    internal static Control? Find(Control root, string id) =>
        root.Name == id ? root
        : root.GetLogicalDescendants().OfType<Control>().FirstOrDefault(c => c.Name == id)
          ?? root.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == id);

    /// <summary>空的寫 -；看不見的字元一律寫成 U+XXXX，免得被主控台編碼吃掉、或在凍結表裡看不出差別。</summary>
    internal static string Show(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "-";
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s)
            sb.Append(char.IsWhiteSpace(ch) || char.IsControl(ch) || ch is >= '\u200B' and <= '\u200F' or '\uFEFF' || ch > 0x7E
                ? $"U+{(int)ch:X4}" : ch.ToString());
        return sb.ToString();
    }

    private static string OneLine(string s) => s.Replace('\r', ' ').Replace('\n', ' ');
}

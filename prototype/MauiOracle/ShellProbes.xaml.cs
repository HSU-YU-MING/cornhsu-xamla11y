using Microsoft.Maui.Controls;

namespace MauiOracle;

/// <summary>
/// Shell 側邊選單的探針。項目全在 ShellProbes.xaml；<c>MAUIORACLE_SHELLMENU</c> 的值挑選單怎麼畫（shell-menu.ps1 每一種各開一次）：
/// <list type="bullet">
/// <item><c>locked</c>：選單一直開著（XAML 寫的預設）</item>
/// <item><c>flyout</c>：桌面上的預設（漢堡鈕）。載入之後由這裡把 <c>FlyoutIsPresented</c> 設成 true（使用者按開的同一個狀態）；
/// ⚠ 不從 UIA 按那顆鈕：它的 AutomationId 是 <c>OK</c>、名稱是在地化字串，找它不可靠</item>
/// <item><c>disabled</c>：<c>FlyoutBehavior="Disabled"</c>（語料上有五處）</item>
/// <item><c>template</c>：<c>Shell.MenuItemTemplate</c> 換成文件上那個寫法（Grid ＋ Image ＋ 綁 Text 的 Label）</item>
/// <item><c>template-desc</c>：同上，Grid 上另外綁 <c>SemanticProperties.Description</c></item>
/// </list>
/// </summary>
public partial class ShellProbes : Shell
{
    public ShellProbes()
    {
        InitializeComponent();
        switch (Environment.GetEnvironmentVariable("MAUIORACLE_SHELLMENU"))
        {
            case "flyout":
                FlyoutBehavior = FlyoutBehavior.Flyout;
                Loaded += (_, _) => Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(1), () => FlyoutIsPresented = true);
                break;
            case "disabled": FlyoutBehavior = FlyoutBehavior.Disabled; break;
            case "template": MenuItemTemplate = Template(describe: false); break;
            case "template-desc": MenuItemTemplate = Template(describe: true); break;
        }
    }

    private static DataTemplate Template(bool describe) => new(() =>
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(0.2, GridUnitType.Star)), new ColumnDefinition(new GridLength(0.8, GridUnitType.Star)) } };
        if (describe) grid.SetBinding(SemanticProperties.DescriptionProperty, "Text");
        var image = new Image { HeightRequest = 45 };
        image.SetBinding(Image.SourceProperty, "IconImageSource");
        var label = new Label { VerticalTextAlignment = TextAlignment.Center };
        label.SetBinding(Label.TextProperty, "Text");
        grid.Add(image);
        grid.Add(label, 1);
        return grid;
    });
}

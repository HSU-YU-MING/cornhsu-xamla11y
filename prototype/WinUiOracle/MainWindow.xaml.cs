using Microsoft.UI.Xaml;

namespace WinUiOracle;

/// <summary>
/// 綁給 ListView 的資料。⚠ 四個類別刻意不同，為的是分開四件事：
/// 字串、有覆寫 ToString、**沒有**覆寫 ToString、以及 DisplayMemberPath 指路。
/// </summary>
public sealed class WithToString
{
    public string Label { get; init; } = "";
    public override string ToString() => Label;
}

/// <summary>⚠ 刻意**不**覆寫 ToString —— 要量的就是這種物件在 UIA 樹上叫什麼。</summary>
public sealed class NoToString
{
    public string Label { get; init; } = "";
}

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // ⚠ 這四組的字串每一個都不一樣，所以從 UIA 讀回什麼就看得出它走的是哪一條路。
        C_BoundStrings.ItemsSource = new List<string> { "綁字串一", "綁字串二" };
        C_BoundWithToString.ItemsSource = new List<WithToString>
        {
            new() { Label = "有ToString一" },
            new() { Label = "有ToString二" },
        };
        C_BoundNoToString.ItemsSource = new List<NoToString>
        {
            new() { Label = "沒ToString一" },
            new() { Label = "沒ToString二" },
        };
        C_BoundDisplayMember.ItemsSource = new List<NoToString>
        {
            new() { Label = "顯示成員一" },
            new() { Label = "顯示成員二" },
        };
        // ⚠ 第七輪：TreeViewItem。每一棵都只餵**一個**項目 —— 餵多個的話
        //   同一個 ItemTemplate 會長出多個實例、AutomationId 重複，量到的就分不出是哪一個。
        P_TviHostBare.ItemsSource = new List<NoToString> { new() { Label = "裸的" } };
        P_TviHostContent.ItemsSource = new List<NoToString> { new() { Label = "有內容" } };
        P_TviHostGrid.ItemsSource = new List<NoToString> { new() { Label = "包格子" } };
        P_TviHostIcon.ItemsSource = new List<NoToString> { new() { Label = "只有圖示" } };
        P_TviHostDeep.ItemsSource = new List<NoToString> { new() { Label = "深三層" } };
        P_TviHostTwo.ItemsSource = new List<NoToString> { new() { Label = "兩段字" } };
        P_TviHostReal.ItemsSource = new List<NoToString> { new() { Label = "圖加字" } };
        P_TviHostNamed.ItemsSource = new List<NoToString> { new() { Label = "有名稱" } };
        P_TviHostBound.ItemsSource = new List<NoToString> { new() { Label = "綁進來的字" } };
    }
}

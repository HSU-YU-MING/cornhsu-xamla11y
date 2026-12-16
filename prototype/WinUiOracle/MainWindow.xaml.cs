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
    }
}

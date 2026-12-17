using Microsoft.UI.Xaml.Controls;

namespace WinUiOracle;

/// <summary>
/// 第九輪：一個**專案自己的** UserControl，量它在 WinUI 上停不停得到 Tab、在 UIA 樹上有沒有節點。
/// WPF 上 UserControl 預設停得到、而且沒有 AutomationPeer（SilentRule 的那一類），WinUI 上兩件都沒量過。
/// ⚠ 刻意不用 XAML 寫：多一份 .xaml 就多一個 XamlCompiler 的變數，而要量的只是「UserControl 這個基底」。
/// </summary>
public sealed partial class ProbeUserControl : UserControl
{
    private readonly TextBlock _text = new();

    public ProbeUserControl() => Content = _text;

    /// <summary>每一支的字都不一樣，所以從 UIA 讀回什麼就看得出是哪一支。</summary>
    public string Label
    {
        get => _text.Text;
        set => _text.Text = value;
    }
}

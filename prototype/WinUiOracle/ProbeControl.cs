using Microsoft.UI.Xaml.Controls;

namespace WinUiOracle;

/// <summary>
/// 第九輪：專案自己的**樣板控制項**（直接繼承 Control、沒寫 OnCreateAutomationPeer）。
/// WPF 上這種預設停得到 Tab 而且不在 UIA 樹上（SilentRule 的 "Control" 那一格），WinUI 上沒量過。
/// 範本在 MainWindow.xaml 裡給（沒有範本它什麼都不畫，大小是 0，量到的會是自己的版面）。
/// </summary>
public sealed partial class ProbeControl : Control
{
}

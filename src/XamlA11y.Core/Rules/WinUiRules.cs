using XamlA11y.Core.Analysis;

namespace XamlA11y.Core.Rules;

/// <summary>
/// **WinUI／UWP 的檔案上，哪幾組檢查真的跑過。** 這個清單是給 `Trust` 算那句「N 組跑了、M 組沒跑」
/// 用的，而那句話是使用者判斷「這份報告涵蓋了什麼」的唯一依據。
///
/// ⚠ **這裡每多一組，就代表那一組在 WinUI 上有實量撐著**（憲法第 3 條）：
/// 名稱那四組靠 `facts/winui-names.txt` 的 `name|`／`item|`／`peer|`／`part|` 列（第二～七輪），
/// target-size 靠同一個檔的 `size|` 那 15 列（第八輪：WinUI 預設樣式會把 CheckBox／RadioButton／
/// TextBox 的大小撐到最小值，而 WPF 沒有這種東西）。
/// 鍵盤三組（mouse、tab-order、silent-stops）靠 `tab|`／`act|` 列（第九輪：真的按 Tab、Enter、空白鍵，
/// 量到 UserControl 預設停不到、明寫 Name 會讓 ContentControl 進 UIA 樹 —— 兩條都跟 WPF 相反）。
/// focus 靠 `focus|` 列（第十輪：拍探針自己那一格、焦點移進來前後比像素，量到換範本不會讓焦點框消失、
/// 只動內圈也不會 —— 第一條跟 WPF 的 FocusVisualStyle 相反）。
/// visible-text 靠 `name|P_TipAndName` 與 `P_Vt*`（第十二輪：明寫的 Name 贏過 LabeledBy 也贏過內容，畫面照樣顯示內容），
/// 而兩段字的比法跟 WPF 共用 —— 那是螢幕閱讀器與語音操作的事，不是框架的事。
/// same-names 靠同一批名稱列（名稱從哪裡來量過了，比的只是兩個名稱一不一樣）；語料 0 組是讀得到 .resw 之後量的 0。
///
/// ⚠ **第十二輪之後十一組都在這裡了，而那道 exit 3 的門照舊開火** —— 這個清單從來不是那道門的開關
///   （門看的是 `Foreign`，不是這個清單）。當初不動分母的理由是「其餘規則一條沒跑」，那個理由現在不成立了，
///   所以要不要讓 WinUI 的檔算進分母**是使用者的決定**，不是改這裡就會順便發生的事。
///   `Trust` 那句話在 M=0 的時候改講機制本身（WinUI 的檔不算進分析得到的那一份）。
/// </summary>
public static class WinUiRules
{
    public static readonly string[] Ran =
        [.. WinUiNameRule.Reports, Checks.TargetSize, Checks.Mouse, Checks.TabOrder, Checks.SilentStops, Checks.Focus, Checks.VisibleText, Checks.SameNames];
}

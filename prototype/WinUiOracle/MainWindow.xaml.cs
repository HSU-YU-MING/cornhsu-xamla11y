using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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
    /// <summary>read-names.ps1 先刪掉這個檔再開視窗，所以「檔案不在」= 這一段沒跑到，
    /// 而不是「沒有探針」—— 那是這個 repo 一再踩到的同一個形狀（坑 98）。</summary>
    public static string SizesPath { get; } = Path.Combine(Path.GetTempPath(), "winuioracle-sizes.txt");

    /// <summary>樹下所有的 FrameworkElement。WinUI 沒有 LogicalTreeHelper，所以自己走。</summary>
    private static IEnumerable<FrameworkElement> Descendants(Panel root)
    {
        foreach (var child in root.Children.OfType<FrameworkElement>())
        {
            yield return child;
            if (child is Panel p)
                foreach (var g in Descendants(p))
                    yield return g;
        }
    }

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

        // ⚠⚠ **尺寸要從 App 裡面讀，不能從 UIA 讀。** 第一版拿 UIA 的 BoundingRectangle 量，
        //   12 支裡 10 支回 `offscreen` —— 這支 oracle 的視窗**刻意開在螢幕外**（y = -3953），
        //   而畫面外的元素 UIA 回報的矩形是空的（`IsOffscreen=True`、w/h 是 -Infinity）。
        //   兩個 ComboBox 剛好讀得到，所以第一眼看起來像「只有這兩種量得出來」，
        //   那個誤讀比全部失敗還危險。
        //   `ActualWidth`／`ActualHeight` 是版面排完的結果、**本來就是 DIP**，不必換算縮放，
        //   也不管視窗在哪裡 —— 而 target-size 要比的正是版面排出來的大小。
        SzHost.Loaded += (_, _) =>
        {
            SzHost.UpdateLayout();
            var lines = new List<string>();
            // ⚠ 走 descendants 不走 Children：格子那組探針包在 Grid 裡。
            //   只收 P_Sz 開頭的，所以那個 Grid 跟它的 ColumnDefinition 不會跟著出現。
            foreach (var child in Descendants(SzHost))
                if (child.Name is { Length: > 0 } id && id.StartsWith("P_Sz", StringComparison.Ordinal))
                    lines.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                        $"{id}|{child.ActualWidth:0.#}x{child.ActualHeight:0.#}"));
            File.WriteAllLines(SizesPath, lines);
        };
    }
}

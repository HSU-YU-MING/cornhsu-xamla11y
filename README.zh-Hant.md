# <img src="https://raw.githubusercontent.com/HSU-YU-MING/cornhsu-xamla11y/main/icon.png" width="28" alt=""/> XamlA11y

**WPF、WinUI/UWP、Avalonia、.NET MAUI 的 XAML 靜態無障礙稽核。不開 App 就找出螢幕閱讀器念不出名字、鍵盤到不了的地方，並在 CI 擋住新增的。**

[English](README.md)

```bash
dotnet tool install -g Cornhsu.XamlA11y

xamla11y audit ./src                                    # 先看有什麼
xamla11y audit ./src --write-baseline a11y-baseline.json   # 把今天的記成已知
xamla11y audit ./src --baseline a11y-baseline.json         # 之後只擋新增的

xamla11y fix ./src                                      # 能替你接上名稱的（--write 才會改）
xamla11y walk ./src/Views/Main.xaml                     # 按 Tab 依序停在哪裡、念什麼
```

> 需要 **.NET 10 runtime**。只讀 XML、不相依 WPF，Linux、Windows、macOS 都能跑。
> 還在 **0.x**：請釘確切版本，新版可能改變你會拿到哪些結果。
>
> **檢查 WPF，以及對 WinUI／UWP、Avalonia、.NET MAUI（只量了 Windows）量過的那幾組。** Xamarin.Forms 的檔案會認出來並回報「沒檢查」。

**既有的專案，第二行要在接 CI 之前做。** 多數 WPF 專案的輸入框一個名稱都沒寫，第一次跑會一口氣列出幾十筆。
一上來就紅的閘門會被關掉；先記成已知，之後不再變多、改到哪個畫面就順手修。

---

## 找什麼

### 念不出來

| 種類 | WCAG 2.2（等級） | 預設 | |
|---|---|---|---|
| `missing-name` | 4.1.2 (A), 1.1.1 (A) | fail | 按鈕、核取方塊、頁籤、選單…，螢幕閱讀器沒有名稱可以念。**ToolTip 不是名稱**，WPF 把它當說明文字。 |
| `text-not-in-name` | 4.1.2 (A), 2.5.3 (A) | fail | 畫面上**有**字，但字在 `StackPanel`、`Border`、`AccessText` 裡。WPF 只從字串、`TextBlock`、`ContentControl` 取名稱。頁籤、清單項目念成型別名，超連結什麼都不念。 |
| `meaningless-name` | 4.1.2 (A), 1.1.1 (A) | fail | 名稱是圖示字型的字元、空白、`System.Windows.Controls.TabItem`、或 Geometry 路徑。 |
| `input-no-name` | 4.1.2 (A), 1.3.1 (A) | fail | `TextBox`、`PasswordBox`、`RichTextBox`、`ComboBox`、`Slider`、`DatePicker` 沒有名稱。**`<Label Target=…>` 不會給名稱**（見下）。 |
| `list-no-name` | 4.1.2 (A), 1.3.1 (A) | warn | `ListBox`、`ListView`、`TreeView`、`DataGrid` 沒有名稱。外面包的 `GroupBox` 不算。 |
| `widget-no-name` | 4.1.2 (A) | warn | `ProgressBar`、`Calendar` 沒有名稱（`Menu`、`ToolBar` 是 info）。 |
| `item-type-name` | 4.1.2 (A) | warn | 資料產生的項目念成 `MyApp.Models.Note`：類別沒覆寫 `ToString()`，容器樣式也沒設名稱。**`DisplayMemberPath` 不會給名稱。** |
| `silent-tab-stop` | 4.1.2 (A) | warn | Tab 停得到、螢幕閱讀器沒聲音：沒設 `Focusable="False"` 的 `ContentControl`、沒有 AutomationPeer 的自訂控制項。 |
| `name-differs` | 2.5.3 (A) | warn | 畫面寫「儲存」，名稱卻是「保留這份文件」。用說的操作的人照畫面念。 |
| `recorded-missing-name` | 4.1.2 (A) | warn | 紀錄入口。成功讀取平台無障礙樹，但這個互動元件的名稱為空。 |
| `symbol-name` | 1.1.1 (A) | info | 名稱只有 `×`、`…` 或表情符號。 |
| `same-name` | 2.4.6 (AA) | info | 並排的控制項名稱一樣、做的事不同。 |

### 鍵盤到不了

| 種類 | WCAG 2.2（等級） | 預設 | |
|---|---|---|---|
| `mouse-only` | 2.1.1 (A) | fail | `Border`、`Image`、`TextBlock`… 掛了點按（寫在 XAML，或在它的 code-behind 加的），鍵盤沒有路。 |
| `not-in-tab-order` | 2.1.1 (A) | warn | `IsTabStop="False"` 或 `Focusable="False"`，又沒有存取鍵、`IsDefault`／`IsCancel` 這些看得到的入口。 |
| `task-node-unreachable` | 2.1.1 (A) | warn | 紀錄入口。走完整個按鍵序列，焦點仍未到達任務需要的節點。 |
| `dialog-focus-not-restored` | 2.4.3 (A) | warn | 紀錄入口。紀錄包含關閉前後的焦點，關閉後焦點沒有回到開啟對話框的控制項。 |

### 看不到焦點

| 種類 | WCAG 2.2（等級） | 預設 | |
|---|---|---|---|
| `focus-not-visible` | 2.4.7 (AA) | fail | `FocusVisualStyle` 關掉了，範本與樣式也沒有別的東西畫出焦點。報在關掉的那一行，一次。 |

### 太小

| 種類 | WCAG 2.2（等級） | 預設 | |
|---|---|---|---|
| `small-target` | 2.5.8 (AA) | warn | **你自己設的**大小小於 24 DIP，而且離鄰居太近、用不了間距例外。 |

`xamla11y rules`（也可以寫成 `xamla11y --rules`，跟另外三支對齊）會印同一份清單與修法；每一種的前後寫法在 [docs/修法.md](docs/修法.md)。

三條紀錄規則讓總數來到 18 種，另檢查對話框焦點順序。以 `xamla11y recording <screen.json> <expected-fingerprint.json> <expectations.json>` 讀取已匯出的紀錄。三條預設為警告，採集失敗回 exit 3。[格式、用法與範例](docs/recordings.md)

依據是 **WCAG 2.2 的 A 與 AA**：兩個入口合計觸及 55 條裡的 9 條，靜態入口涵蓋其中 8 條，照 [WCAG2ICT](https://www.w3.org/TR/wcag2ict-22/) 的方式套到桌面軟體。
每一種為什麼是那一條、什麼情況不算違反、跟 EN 301 549／Section 508／台灣規範差在哪、還有什麼要人來看：[docs/標準對照.md](docs/標準對照.md)。
`--standard` 與 `--level` 可以換一個標準（WCAG 2.1、2.0、EN 301 549、Section 508）；HTML、JSON、SARIF 報告也帶 EN 301 549 與 Section 508 的條號。

這**不是** WCAG、EN 301 549 或歐盟無障礙法（EAA）的合規聲明：靜態工具只看得到其中一部分。

## `Label.Target` 不會給名稱

最常見的誤會，所以獨立一節。下面的寫法只讓存取鍵有目標，**TextBox 還是沒有無障礙名稱**：

```xml
<Label Content="_Name" Target="{Binding ElementName=NameBox}"/>
<TextBox x:Name="NameBox"/>
```

在 .NET Framework 4.8 與 .NET 8、9、10、11 用 UI Automation client 實測，Axe-Windows 也會報。要這樣寫：

```xml
<Label x:Name="NameLabel" Content="_Name" Target="{Binding ElementName=NameBox}"/>
<TextBox x:Name="NameBox" AutomationProperties.LabeledBy="{Binding ElementName=NameLabel}"/>
```

浮水印也不會變成名稱（MahApps.Metro 2.4、HandyControl 3.5、WPF-UI 4.3）；唯一的例外是
MaterialDesignThemes 5.3 會把 `HintAssist.Hint` 當名稱，工具認得。

## 自動接上已經有的名稱

```bash
xamla11y fix ./src            # 只說會改什麼，不寫
xamla11y fix ./src --write    # 真的改：先 commit，改完看 diff
```

接的是已經在那裡的：指到輸入框的 `Label`（用 `LabeledBy`）、按鈕畫面上唯一的那段字、短的 `ToolTip`。只加屬性，縮排、編碼、換行都不動。
每一處先在記憶體裡重新稽核，沒有用的、弄出別的問題的就不改。不確定的不接：程式碼或觸發器會換的字、兩段字、一整句說明、快速鍵。
`--guess` 連欄位前面那段字、綁定的字也接：那是猜的，要看過 diff。
`fix` **只改 WPF 的檔**；WinUI、Avalonia、.NET MAUI 的檔一處都不改，那些 finding 留在「剩下要人改的」。
一個 XAML 都沒讀到、或讀到的全都讀不懂時 exit 3，理由跟 `audit` 同一句。

## 走一遍畫面

`xamla11y walk Views/Main.xaml` 照順序列出按 Tab 停在哪裡：第幾行、名稱、NVDA 怎麼念、那裡有什麼問題、哪裡 Tab 進去就出不來。
順序跟真的 WPF 視窗逐案比過。範本、程式碼、資料加進來的不在裡面，要看它們的標成 `?`。
`walk` **只讀 WPF 的檔**：WinUI、Avalonia、.NET MAUI 的檔是 exit 2（`not WPF`）。

## 它讀哪些框架

```bash
xamla11y --rules      # 框架那一節就在裡面，跟「它找什麼」放在一起
```

| | |
|---|---|
| **讀** | WPF |
| **讀，查量過 WinUI 的那幾組** | WinUI／UWP |
| **讀，查量過 Avalonia 的那幾組** | Avalonia |
| **讀，每一組都查 .NET MAUI（只量了 Windows）** | .NET MAUI |
| **找到、點名、不稽核** | Xamarin.Forms |

`.xaml` 與 `.axaml` 都會掃。`.axaml` 是 Avalonia 的慣用副檔名。從來不看 `.axaml` 的工具會對一個 Avalonia 專案說
「找不到 .xaml 檔」，而那句話跟「你把路徑打錯了」長得一模一樣。直接指一個 `.axaml` 檔也行，
得到同一個答案。

這裡的名稱規則是對真的 WPF 視窗、UI Automation、Axe-Windows 與 NVDA 實查出來的。
**宣稱支援而沒有實查過，比不支援糟** —— 所以沒查過的框架是被點名，不是被猜；查過的才判。

WinUI 的名稱是真的對 WinUI 量過的，不是從 WPF 搬過去的。「哪些控制項型別會從內容自動得到名稱」
的預設 `AutomationPeer` 不一樣 —— **WinUI 不會把巢狀內容攤平成一串字，WPF 會**，所以真實 WinUI
專案裡到處都是的那種「圖示配一段字、包在 `StackPanel` 裡」的按鈕，**真的沒有無障礙名稱**。
這是開一個真的 WinUI 視窗、從外面讀 UI Automation 樹量出來的，凍在
`prototype/WinUiOracle/facts/winui-names.txt`（幾支探針、哪幾組會跑，`xamla11y --rules` 會印，兩個都是算出來的，不是手寫的）。

**WinUI 的檔跑的是：名稱那幾組、點擊目標大小、鍵盤那三組，以及焦點看得見。** 每一組都得自己量，因為答案跟 WPF 不一樣：

- **點擊目標大小**：**WinUI 的默認樣式會把幾種控制項撐到最小尺寸，而 WPF 沒有這種東西** ——
  `<CheckBox Width="20"/>` 在 WPF 上真的是 20 寬，在 WinUI 上排出來是 **120** 寬。
- **鍵盤**（只能用滑鼠、Tab 順序、沒聲音的停留點）：在那個視窗裡真的按 Tab、Enter 與空白鍵。
  WinUI 的 `UserControl` 預設**停不到** Tab，而 `AutomationProperties.Name` **會**讓 `ContentControl`
  進 UI Automation 樹 —— 兩條都跟 WPF 相反。只是用來裝別的控制項的 `ContentControl`
  自己**還是**會多一個停留點，排在它們前面，而螢幕閱讀器停在那裡什麼都不念。
- **焦點看得見**：在那個視窗裡，焦點移進每一個控制項前後各拍一張那一格，比有沒有變。
  WinUI 的焦點框畫在控制項**外面**，所以**換掉範本不會讓它消失**（WPF 的焦點框跟著樣式走）。
  讓它消失的是 `UseSystemFocusVisuals="False"`，或把外圈（`FocusVisualPrimaryBrush`）弄成透明、0 粗 ——
  `TextBox`、`PasswordBox`、`ComboBox` 例外，它們自己就看得出焦點。

每一組規則在 WinUI 的檔上都會跑了，而且跟 WPF 的檔一樣算進這支工具分析得到的那一份。
判得出來的比例低於 `--min-coverage`（預設 60%）照樣 exit 3，理由會寫明是這一條。

**Avalonia 的檔每一組規則都跑**，而且是對 Avalonia 本身量的：開一個 headless 的 Avalonia 12（FluentTheme），
直接問每個控制項的 `AutomationPeer` 名稱是什麼、Tab 停在哪一個。Avalonia 跟 WPF 一樣會把巢狀內容攤平成一串字，
但 `Expander` 的焦點停在標題那顆鈕上（名稱寫在 `Expander` 自己身上到不了那顆鈕）、`TreeViewItem` 的 `Header`
不是名稱、`MenuItem` 只認字串的 `Header`，而 `Label.Target`、`Watermark`、`ToolTip.Tip` 都不給名稱。
點擊目標大小另外量過：FluentTheme 會把一些控制項撐大、一些不會，而且跟 WinUI 撐的不是同一批 ——
`<CheckBox Height="20"/>` 排出來是 32 高、`TextBox` 至少 64×32，`RadioButton` 寫 20 寬就是 20（WinUI 上是 120）。
名稱含畫面的字、名稱一樣讀的是 Avalonia 真的畫出來的字：`Content="_Save"` 畫出來是 *Save*，名稱卻留著底線
（`RepeatButton` 照寫的畫）；停不停得到則是真的按 Tab 量的。
鍵盤那三組也是真的按 Tab、Enter、空白鍵量的，有兩個答案跟 WPF 不一樣：`ContentControl`、`UserControl` 要寫
`Focusable="True"` 才停得到 Tab；停得到的 `Border`、`ContentControl` **寫了 `AutomationProperties.Name` 也不在**自動化樹上
（`AutomationProperties.AccessibilityView="Control"` 才把它放回去）。`NumericUpDown`、`ListBox` 寫了 `IsTabStop="False"`
裡面的文字框、項目照樣停，所以不報。
量的是 `AutomationPeer` 那一層；Avalonia 再把它交給 UIA、AT-SPI、NSAccessibility 的那一段沒量過。
名稱、大小與只能用滑鼠只在套 `FluentTheme`、`SimpleTheme`、`SemiTheme`、`FluentAvaloniaTheme` 或 `SukiTheme` 的 `App.axaml` 底下判 —— 別的主題、或檔案上面沒有 `App.axaml`（控制項函式庫）
回報「不判」，不用猜的。每一支探針都在 `SimpleTheme` 底下重量過：名稱、鍵盤、畫面的字量起來一樣，大小與焦點不一樣 ——
`SimpleTheme` 不把 `CheckBox`、`ComboBox`、`TextBox` 撐大（只有 `Slider` 寬撐到 40、`SplitButton` 高撐到 24），焦點框是一條細虛線，
`ComboBox` 寫了 `FocusAdorner="{x:Null}"` 就看不見焦點，所以這兩組各照自己的表判。`SemiTheme`（Semi.Avalonia 12.0.1、12.1.0.1、12.2.0
量起來一樣）不一樣的地方更多，各有自己的表：`TabItem` 的 `Header` 不是名稱（文字的 `Content` 才是，有 Header 也一樣）；`SplitButton` 自己拿不到焦點（Tab 停在裡面那兩顆鈕上，
所以 `IsTabStop="False"` 拿不掉它、寫在它上面的名稱不判）；`RepeatButton` 的存取鍵按得下去；按鈕與輸入框的高撐到 32，
`CheckBox` 與 `TextBox` 的寬不撐。`FluentAvaloniaTheme`（FluentAvaloniaUI 3.1.0）與 `SukiTheme`（SukiUI 7.0.1，疊在 `FluentTheme` 上量起來一樣）也量過，
大小、鍵盤、焦點、畫面的字各照自己的表；`SukiTheme` 的 `TabItem` 跟 `SemiTheme` 一樣看 `Content`。Semi 的附屬主題（`UrsaSemiTheme`、`AvaloniaEditSemiTheme`、
DataGrid 與 ColorPicker 的 include）與 `DialogHostStyles` 疊上去量起來一樣；`UrsaSemiTheme` 改了它的 `ToolBar`、`ButtonGroup` 裡的控制項，那些不判。焦點看得見是比焦點移進來前後的像素：`FocusAdorner="{x:Null}"` 讓 `Button`、`CheckBox`、`Slider`
看不見焦點，`TextBox`、`ComboBox`、`NumericUpDown`、`ListBox` 自己的框還會變色；`FocusAdorner` 不會從容器往下傳。
套這五套主題之一的 Avalonia 檔跟 WPF、WinUI 的檔一樣算進這支工具分析得到的那一份；套別的主題、或上面沒有 `App.axaml` 的不算，
所以 `App.axaml` 套別的主題、或引了掃描範圍外樣式的專案照樣 exit 3。判得出來的比例低於 `--min-coverage`（預設 60%）照樣 exit 3，理由會寫明是這一條。

.NET MAUI 的名稱**只在 Windows 上量過**：一個 WinUI 3 視窗裡放 MAUI 的控制項，從外面讀 UI Automation 樹。
`SemanticProperties.Description` 蓋過一切（寫空字串等於沒寫）；舊的 `AutomationProperties.Name`、`LabeledBy` 在那裡什麼都不做，
`ToolTipProperties.Text` 不是名稱，`SemanticProperties.Hint` 只是說明文字。`Entry`、`Editor` 看 `Placeholder`，`Picker` 看 `Title`，
`RadioButton` 看字串或單一個 `Label` 的內容；`CheckBox`、`Switch`、`Slider`、`ImageButton`、`DatePicker` 只能靠 `Description`。
用 `ItemTemplate` 的 `CollectionView`、`CarouselView`，每一項念的是型別名 `Microsoft.Maui.Controls.Platform.ItemTemplateContext`，
除非範本最外層有 `Description`。`ToolbarItem` 與選單的項目（`MenuFlyoutItem`、`MenuBarItem`）只認 `Text`，`Description` 在它們身上沒有作用；
`TableView` 的每一格都念自己的型別名（`Microsoft.Maui.Controls.TextCell`…），不管寫了什麼；`SwipeItem` 根本上不了 UI Automation 樹。
其餘七組用同一套方式量（`prototype/MauiOracle/facts/maui-measure.txt`）。明寫的 `WidthRequest`／`HeightRequest` 就是排出來的大小，
只有主題會把 `CheckBox` 撐到 120×32、`RadioButton` 撐到 120 寬、`Entry` 與 `Editor` 撐到 64×32 —— 頁面自己寫了
`MinimumWidthRequest`／`MinimumHeightRequest` 就不撐；`StackLayout` 的 `Spacing` 沒寫是 0，Margin 照加。
掛了 `TapGestureRecognizer` 或 `PointerGestureRecognizer` 的 `Label`、`Image`、`Border`、`Grid` 與其他版面一律停不到 Tab，
鍵盤到不了。.NET MAUI 10 沒有 `IsTabStop`、`TabIndex`，也沒有關掉焦點框的開關，所以那幾組幾乎沒有東西可查。
`Button` 的 `Description` 跟它畫出來的 `Text` 對不上就是 `name-differs`。
每一組都會在 MAUI 的檔上跑，但只在 Windows 上量過，所以只有上面的專案檔以 Windows 為目標（目標框架寫了 `-windows`，MAUI 範本就是這樣寫的）的 MAUI 檔，
才算進這支工具分析得到的那一份：只出 Android、iOS 的 MAUI 專案照樣 exit 3。
Android（TalkBack）、iOS 與 Mac Catalyst（VoiceOver）上 MAUI 走的是別的 handler，這台機器量不了 —— MAUI 的每一筆 finding 都寫「在 Windows 上」。

## 能信到什麼程度

- **每條規則都跟真的比過。** 大約 21,000 個答案，對照真的 WPF 視窗、UI Automation client、像素、Axe-Windows、NVDA，沒有一個說錯。
  錄下來的答案跟著測試走，每次改動 CI 都比一遍。
- **看到多少會講。** *可解析率* = 該有答案的元素裡，真的判得出來的比例。低於 `--min-coverage`（60）是 exit 3「結果不可信」，不是 0。
  55 個公開專案與 3 個 App 不設定直接跑，41 個在 85% 以上；沒人說過的控制項庫是「不知道」，用 [`treatAs`](docs/config-schema.md) 宣告。
- **報告上的「NVDA 會念」只寫跑過的。** 朗讀程式（Narrator）只對 Avalonia 的探針跑過，報告上沒有「Narrator 會念」這一行（只有 Avalonia 的 Expander 那一則訊息提到它念什麼）；JAWS 沒跑過。

每個專案的數字：[docs/驗證.md](docs/驗證.md)。

**看不到的**

- C# 建的控制項與掛在上面的事件：會數出來寫在報告上，沒有檢查。只讀 XAML 檔自己的 code-behind，用來發現「它設了這個控制項的名稱或內容」（→ 不知道）、「它會把藏起來的打開」、「它對有名字的元素掛了點按」。
- 視窗資源裡的隱含樣式，套進它裡面放的 `UserControl`。
- 資料給的名稱。`ItemsSource` 產生的項目看得到有沒有東西給名稱，看不到名稱是什麼。
- 讀取順序、即時區域、高對比、名稱**好不好**、圖片是不是裝飾。
- 沒有名稱的 `ItemsControl`（Axe-Windows 會報，多半只是排版）。付費控制項（Telerik、DevExpress、Syncfusion…）都沒量過，一律不知道。
- 大小或鄰居要到執行期才知道的點擊範圍：不判。

## 選項

| | |
|---|---|
| `--html <檔>` | 給人看的一頁，沒有指令碼、不連外：是什麼、為什麼、怎麼修、NVDA 會怎麼念、條號、要人檢查的清單 |
| `--json`、`--sarif`、`--md <檔>` | 完整報告、code scanning、PR 留言用的 Markdown |
| `--standard <標準>`、`--level A\|AA` | `wcag22`（預設）、`wcag21`、`wcag20`、`en301549`（V3.2.1）、`en301549-v4`、`section508` —— [會變什麼](docs/標準對照.md#選一個標準) |
| `--lang en\|zh-Hant` | 主控台、Markdown、HTML 報告的語言。JSON、SARIF、MSBuild 與選項打錯的訊息一律英文 |
| `--title <字>` | HTML 報告的標題，預設是資料夾的名字 |
| `--only <檔\|資料夾>` | 只報這些；直接給 `.xaml` 也一樣。樣式與資源照樣從整個專案讀 |
| `--msbuild` | MSBuild 診斷：`XA0001` 擋下的、`XA0002` 不擋的、`XA0003` 結果不可信 |
| `--baseline`、`--write-baseline <檔>` | 只擋新增的。鍵不含行號。`--baseline` 最多讀 1 MiB（約 5,000 筆） |
| `--prune-baseline` | 把 baseline 裡已經沒有的拿掉。重寫一次會連新的一起記成已知 |
| `--fail-on fail\|warn` | 擋到哪個嚴重度 |
| `--min-coverage <0-100>` | 可解析率低於它就 exit 3 |
| `--config <檔>` | 預設 root 裡的 `xamla11y.config.json`（[欄位](docs/config-schema.md)） |
| `--exclude <字>` | 路徑含這個字的跳過 |

`--config` 與 `--baseline` 不經過落在被檢查的資料夾、目前資料夾或 git checkout 裡的符號連結或 junction 讀（exit 2，說是哪一個）：在那裡 PR 可以把檔案換成連結。三者外面的連結照跟。root 裡那份設定檔一律不經過連結讀。

退出碼：**0** 通過 · **1** 有 `--fail-on` 以上的 · **2** 用法、設定或輸入錯誤 · **3** 結果不可信。

要放過一個元素，在它前面寫註解，**理由必填**，沒寫理由等於沒寫。中間可以隔別的註解，不能隔別的元素或文字。
理由會列在報告上。沒寫理由、停在文字或被註解掉的元素前面、或後面根本沒有元素的沒有作用，執行時會講出來；已經沒有東西要放過的也會講：

```xml
<!-- xamla11y-ignore: 整列才是控制項，這個核取方塊只是顯示狀態 -->
<CheckBox IsChecked="{Binding IsSelected}"/>
```

## GitHub Action

```yaml
permissions:
  contents: read
  pull-requests: write     # PR 留言
  # security-events: write # sarif: true 才要

steps:
  - uses: actions/checkout@v7
  - uses: HSU-YU-MING/cornhsu-xamla11y@v0.10.0
    with:
      root: src
      version: 0.10.0
      baseline: a11y-baseline.json
```

每一筆標在那一行（GitHub 每一步大約只顯示前十筆，報告裡有全部）、Markdown 報告變成一則會原地更新的 PR 留言、JSON、Markdown、HTML 上傳成 artifact，全部出去之後最後才擋。

| 輸入 | 預設 | |
|---|---|---|
| `root` | `.` | 要掃的資料夾 |
| `working-directory` | `.` | `root`、`config`、`baseline` 相對於它；不經過 checkout 裡的符號連結或 junction 進去，進去之前就先查（exit 2） |
| `version` | 跟這一版 Action 一起發的那一版 | 要裝的工具版本；新版工具可能改變判定，所以預設不跟著 NuGet 走 |
| `config` | root 裡的檔 | `xamla11y.config.json`；checkout 裡的符號連結不跟（exit 2） |
| `baseline` | | 進 repo 的 baseline；checkout 裡的符號連結不跟（exit 2） |
| `fail-on` | `fail` | `fail` 或 `warn` |
| `min-coverage` | 設定檔，沒有就 `60` | |
| `comment` | `true` | 貼 PR 留言 |
| `upload-report` | `true` | 上傳 JSON、Markdown、HTML |
| `sarif` | `false` | 上傳 code scanning |
| `artifact-name` | `xamla11y-report` | 也決定 PR 留言是哪一則 |

## 跟三件套一起用

| | 問的問題 |
|---|---|
| [XamlContrast](https://github.com/HSU-YU-MING/cornhsu-xamlcontrast) | 看不看得清楚（顏色對比） |
| [XamlKeys](https://github.com/HSU-YU-MING/cornhsu-xamlkeys) | 找不找得到（資源鍵） |
| [XamlFit](https://github.com/HSU-YU-MING/cornhsu-xamlfit) | 裝不裝得下（文字寬度） |
| **XamlA11y** | 按不按得到、念不念得出來 |

退出碼一樣；四支都有的 Action 輸入（`root`、`working-directory`、`version`、`baseline`、`fail-on`、`min-coverage`、`comment`、
`upload-report`、`sarif`、`artifact-name`）意思也一樣。但輸入不是同一組：XamlContrast 沒有 `config`（它讀 `root` 裡那一份），
另外多了 `strict-palette` 與 `share-stats`；XamlFit 多了 `resx`、`pseudo`、`metrics`、`export-fonts`。
報告檔、artifact、PR 留言、SARIF 工具名各自分開，四支可以放在同一個 job：
[docs/four-tools.md](docs/four-tools.md)；一段設定全部接上用 [cornhsu-xaml-audit](https://github.com/HSU-YU-MING/cornhsu-xaml-audit)。`AutomationProperties.Name` 背後的資源鍵不存在是 XamlKeys 的事，這支把它當成有名稱。

## 授權

MIT。見 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

# XamlA11y — 給接手的人

一句話：**不開 App，就找出鍵盤按不到、螢幕閱讀器念不出來的地方。** WPF 的事實在 `docs/WPF實測.md`。

**界線在「誰去跑」，不在「資料從哪來」。XamlA11y 自己不啟動、不驅動、不注入任何 App。**
靜態入口照舊不開 App；紀錄入口只讀別人的測試已經錄好的操作軌跡，匯出來的資料
一律要帶指紋（哪個 commit、哪個匯出器、四支工具各是哪一版、工作區乾不乾淨），對不上就是不可信。
跟 XamlFit 同一套說法。

共用畫面格式以 `XamlAudit/schemas/screen.schema.json` 為真相源。`schemas/screen.schema.json` 是逐位元組相同的副本，四個工具 repo 的副本要一起換。`samples/shared-screens/` 保留 XamlAudit 樣本，更新格式時一起核對判定。必要節點讀版控中的情境清單。

這份只記**東西在哪、踩過的坑、不要「修正」的設計**，每一條都有實查來源。開工前的規畫書在 `docs/歸檔/`（過時了，只留著看當初怎麼想）。

## 東西在哪

| 要做什麼 | 在哪 |
|---|---|
| 改一種問題的標題、說明、修法、嚴重度、準則、分組 | `data/findings.json`（一種一列，中英文在一起；主控台、報告、`rules`、SARIF 都讀它）。README ×2 與 `docs/standards.md`、`標準對照.md` 的表、`docs/fixes.md`、`修法.md` 的順序由測試核對 |
| 改某一種怎麼判 | `src/XamlA11y.Core/Rules/`，一個檔一項；名稱怎麼算在 `Analysis/NameResolver.cs` |
| 加一種問題 | 見下面「加一種問題」 |
| 每一筆訊息的中文 | `Report/Zh.cs`（照英文句型翻） |
| 報告 | `Report/`，一種格式一個檔；共用的句子在 `Summary.cs`、語言在 `Lang.cs` |
| 指令列 | `src/XamlA11y.Cli/`：`Options`（旗標）、`Setup`（設定檔、標準、語言）、`Target`（看哪裡、`--only`）、`AuditCommand`／`FixCommand`／`WalkCommand`、`Usage`（說明） |
| WinUI 的預設 AutomationPeer 給不給名稱 | `prototype/WinUiOracle`（真的開一個 WinUI 視窗、從外面讀 UIA 樹）；凍在 `facts/winui-names.txt`（`P_` 是單一控制項，`C_` 是項目容器＋它的項目，`size|` 是排出來的大小，`tab|`／`act|` 是第九輪真的按鍵，`focus|` 是第十輪焦點移進來前後比像素，`inner|` 是第十一輪 Group 型探針裡面那個文字框，`sys|` 是第十三輪系統樣式套上去之後的實際值；列數 `xamla11y --rules` 會印，有測試對帳），`powershell -File prototype/WinUiOracle/read-names.ps1` 比對、`-Update` 重貼。⚠ 跟 `UiaOracle` 不同支：那一支是 WPF（`UseWPF`、4768 行），這一支只有五個檔 |
| WinUI 的名稱來源（哪個屬性變成 UIA 的名稱） | `WinUi`（`src/XamlA11y.Core/Analysis/KnownControls.cs`），每一列都來自 `prototype/WinUiOracle` 的實測；`WinUiTableTests` 直接讀 `facts/winui-names.txt` 與 `MainWindow.xaml` 逐列對，所以表跟真值不會漂開。⚠ **`WinUiNameRule` 用它判名稱那四組**（target-size 走 `WinUi.ThemeMinimum`，鍵盤三組走 `WinUiKeyboardRule` 與 `WinUi.TabStops` 那幾張表，焦點走 `WinUiFocusRule` 與 `WinUi.FocusOffHides` 那幾張表；名稱含畫面的字走 `WinUiVisibleTextRule`、名稱一樣走 `WinUiSameNameRule`（第十二輪）。十一組都跑，WinUI 的檔也算進分母（第十二輪之後，見「那道門的分母」那節） |
| 自動修 | `src/XamlA11y.Core/Fix/`：`Fixer`（修什麼、改完重新稽核）、`XamlSource`（只插屬性，其他位元組不動） |
| Tab 走訪 | `src/XamlA11y.Core/Walk/TabWalk.cs`，真值在 `facts/walk.txt` |
| 能不能信（exit 3） | `Report/Trust.cs` |
| 第三方控制項與佈景 | `data/known-controls.json` |
| 測試 | `tests/XamlA11y.Tests/`，一個主題一個檔；共用的在 `Kit.cs` |
| WinUI 的預設樣式把哪些型別撐到最小尺寸 | `WinUi.ThemeMinimum`（`src/XamlA11y.Core/Analysis/KnownControls.cs`），15 支探針凍在 `facts/winui-names.txt` 的 `size\|` 那幾列；`WinUiTableTests` 逐列對 |
| 守「不是二次方」而不看時鐘 | `Kit.Growth`（比成長的次方；門檻與變異的數字見下面那一節） |
| 跟真的 WPF、NVDA 比 | `prototype/UiaOracle/` |
| 把真的專案匯出成共用畫面格式 | `prototype/UiaOracle/ScreenExport.cs`（`uiaoracle export-screen`：accessibility、鍵盤軌跡，加 `--focus` 還有焦點框，加 `--colours` 還有合成顏色，加 `--text` 還有文字量測，加 `--lookups` 還有資源查找，見 `docs/recordings.md`）。**第二支產出端是 XamlFit 的 `prototype/CorpusRender`**（只寫 `text` 那一段，2026-12-09 兩支逐筆對照過） |
| 匯出端怎麼走鍵盤、焦點歸給誰 | `prototype/UiaOracle/OperationTrace.cs`（用 WPF 自己的 `MoveFocus`，不注入按鍵；對照 `TabWalk`） |
| 匯出端怎麼量焦點框看不看得見 | `prototype/UiaOracle/FocusCapture.cs`（比像素；正向對照取最明顯的那一個；文字輸入的插入點拍不到 → readFailed） |
| 匯出端怎麼量實際畫出來的顏色 | `prototype/UiaOracle/ColourCapture.cs`（背景從隱去文字的那一張取樣；算出來的顏色要解釋得了畫面，不然不交） |
| 匯出端怎麼量文字排出來多寬多高 | `prototype/UiaOracle/TextCapture.cs`（字型一定要帶到畫面上；「被切掉」是觀測不是推論；可用寬與可用高**同一趟**取祖先交集 —— `actualHeight` 不是可用高，那是文字自己的高度） |
| Avalonia 的名稱（名稱那四組） | `Rules/AvaloniaNameRule.cs`＋`Analysis/AvaloniaNames.cs`，真值 `prototype/AvaloniaOracle/facts/avalonia-names.txt`（`AvaloniaNameTests` 逐支對），見「Avalonia：名稱那四組接上」 |
| Avalonia 的點擊目標大小 | `SizeRule`（`Fw.Avalonia`）＋`AvaloniaNames.ThemeMinimum`＋`AvaloniaNameRule.SizeGate`，真值 `prototype/AvaloniaOracle/facts/avalonia-sizes.txt`（`--sizes` 重量，`AvaloniaTargetSizeTests` 逐列對），見「Avalonia：target-size 接上」 |
| Avalonia 的鍵盤三組 | `Rules/AvaloniaKeyboardRule.cs`＋`AvaloniaNames` 的鍵盤表，真值 `prototype/AvaloniaOracle/facts/avalonia-keys.txt`（`--keys` 重量，`AvaloniaKeyboardTests` 逐列對），見「Avalonia：鍵盤三組接上」 |
| Avalonia 的名稱含畫面的字、名稱一樣 | `Rules/AvaloniaVisibleTextRule.cs`、`Rules/AvaloniaSameNameRule.cs`＋`AvaloniaNames.Drawn`，真值 `prototype/AvaloniaOracle/facts/avalonia-texts.txt`（`--texts` 重量，`AvaloniaTextRulesTests` 逐支對），見「Avalonia：名稱含畫面的字、名稱一樣接上」 |
| Avalonia 的焦點看得見 | `Rules/AvaloniaFocusRule.cs`＋`AvaloniaNames.FocusOwnLook`／`FocusOffHides`，真值 `prototype/AvaloniaOracle/facts/avalonia-focus.txt`（`--focus` 重量，`AvaloniaFocusTests` 逐支對），見「Avalonia：焦點看得見接上」 |
| .NET MAUI 的名稱（名稱那四組，只量了 Windows） | `Rules/MauiNameRule.cs`＋`Analysis/MauiNames.cs`，真值 `prototype/MauiOracle/facts/maui-names.txt`（`MauiNameTests` 逐支對）；Shell 側邊選單另外在 `facts/maui-shell.txt`（`shell-menu.ps1`，`MauiShellTests`），見「.NET MAUI：名稱那四組接上」 |
| .NET MAUI 的其餘七組（大小、鍵盤三組、焦點、名稱含畫面的字、名稱一樣） | `SizeRule`（`Fw.Maui`）、`Rules/MauiKeyboardRule.cs`、`MauiVisibleTextRule.cs`、`MauiSameNameRule.cs`＋`MauiNames` 的表，真值 `prototype/MauiOracle/facts/maui-measure.txt`（`measure.ps1`，`MauiMeasureTests` 逐列對），見「.NET MAUI：其餘七組接上」 |
| 匯出端怎麼記資源查找 | `prototype/UiaOracle/LookupCapture.cs`（**NotFound 會擋版**：只有資源環境證明得了完整才敢寫，其餘一律 Unknown） |

**名字只有一套**：一種問題一個 slug（`missing-name`…，18 種），收成四組（念不出來、鍵盤到不了、看不到焦點、太小）。
統計與可解析率另外分「檢查」（`control-names`…，見 `findings.json` 的 `checks`，`gate` 的四項才算可解析率）。**沒有 R1、R2 這種編號**，不要加回來。

## WinUI：名稱那四組接上了 —— 下面是當初為什麼停、以及怎麼解開的

⚠ **這一節以下是第二輪當時的紀錄，留著是為了看當初怎麼想的。** 第二輪量到的 40 列回答的是**一個**問題：「哪個屬性會變成 UIA 的名稱」。那個問題答完了，
而且答案跟 WPF 差很多（`Header` 是名稱、`AppBarButton` 看 `Label`、
`PlaceholderText` 只對 `TextBox` 成立、UIA 回報的 ControlType 跟型別名對不太上）。
這些現在都在 `WinUi` 那張表裡，而且有 `WinUiTableTests` 拿真值逐列守著。

⚠ **但是把 WinUI 的檔放進 `Project.Docs` 讓 `NameRules` 跑過它，那一步做不得 ——
而且不是工程量的問題，是沒量過的問題。** `NameResolver`（744 行）在回答的是另一件事：

- 巢狀的內容怎麼攤平成一串字（`<Button><StackPanel><TextBlock/></StackPanel></Button>`）
- 哪些型別在 UIA 樹上**根本沒有節點**（`Wpf.HasPeer`）
- 圖示字型算不算名稱
- 繫結的名稱、資料項目、`ToString()` 變成型別名

這些**每一條都是在 WPF 上量出來的**。把 WPF 的這些行為套到 WinUI 上，
產出來的判定沒有實查撐著 —— 那正是憲法第 3 條要擋的事。

⚠ **這一段寫於第二輪之後，第三輪（2026-12-16）已經把其中三件量掉了** ——
巢狀內容、哪些型別在 UIA 樹上沒有節點、空的 `Name` 跟完全不寫，下一節有答案。
**還沒量的剩一件**：`x:Uid`／資源帶進來的名稱（量不了，原因在下一節）。
⚠ **第十一輪（2026-12-17）已經量掉了**：繞過 MrtCore、自己用 makepri 產 PRI，見「`x:Uid`／`.resw` 接上 WinUI」那一節。

### 第三輪量完了（2026-12-16）—— 四項有答案、一項量不了

| 原本列的 | 結果 |
|---|---|
| 1. 巢狀內容 | ✅ 量到了，**答案跟 WPF 反過來** —— 見下面那一段 |
| 2. 哪些型別在 UIA 樹上沒有節點 | ✅ 7 個：Border、Grid、StackPanel、Viewbox、Rectangle、FontIcon、PathIcon |
| 3. `x:Uid`／資源帶進來的名稱 | ⛔ **這台機器量不了**，原因查到底了 —— 見下面 |
| 4. 空的 `Name=""` 跟完全不寫 | ✅ 空字串＝沒設；**一個空白算數** |
| 5. `ItemsSource` 綁物件的項目 | ✅ 四種都量了，沒 `ToString` 的念出完整型別名 |

#### ⚠⚠ 第一項的答案跟 WPF 反過來，而且它讓規則變得更該做

```
<Button Content="字"/>                                     → 名稱 =「字」
<Button><TextBlock Text="字"/></Button>                    → 名稱 =「字」      一層，可以
<Button><TextBlock><Run/><Run/></TextBlock></Button>       → 兩段直接相接，沒有分隔字元
<Button><StackPanel>…兩個 TextBlock…</StackPanel></Button>  → 名稱是**空的**
<Button><Border><Grid><TextBlock/>…                        → 名稱是**空的**
<Button><StackPanel><FontIcon/><TextBlock/>…               → 名稱是**空的**
```

WPF 會把巢狀的內容攤平成一串字，**WinUI 不會**。所以「圖示 ＋ 一段字包在 StackPanel 裡」
那種按鈕 —— 真實 WinUI 專案裡最常見的那種 —— **真的沒有無障礙名稱**。

⚠ **規則報它不是誤報，是對的。** 而且這代表 WinUI 比 WPF **更需要**這條規則。
不要因為「XAML 上看起來明明有字」就把它當成工具判錯。

#### ⚠ 空白那一種

`AutomationProperties.Name=""` 會被當成**沒設**（名稱退回內容），而 `Name=" "`（一個空白）
**算數**，名稱就真的是那一個空白（U+0020）。所以只檢查「Name 這個屬性有沒有寫」的規則
**會漏掉空白那一種** —— 寫了，而且螢幕閱讀器念出來什麼都沒有。這是靜態分析抓得到、也該抓的。

#### ⛔ 第三項量不了，而這是整件事往下走的真正卡點

⚠ **這一段是第三輪的紀錄。第十一輪繞過去了**（自己用 Windows SDK 的 makepri 產 PRI，不靠 MrtCore 那一步），
下面那句「設計決定，還沒做」也不再適用：現在是讀 `.resw` 照判，讀不到的才擋。

開 `AppxGeneratePriEnabled` 再放一份 `.resw` 進去，建置會以這個收場：

```
MrtCore.PriGen.targets(914,5): error MSB4062:
  無法從組件 …\dotnet\sdk\11.0.100\Microsoft\VisualStudio\v18.0\AppxPackage\
  Microsoft.Build.Packaging.Pri.Tasks.dll 載入 "ExpandPriContent" 工作
```

⚠ **這個 MSB4062 跟 csproj 裡寫的那個「假的」不是同一個。** 既有那個在 target 1446
（`CopyLocalFilesOutputGroup`，封裝用的輸出群組），**exe 已經寫出來之後**才失敗，所以無害；
這個在 **914**，在 exe 產生**之前**，建置是真的失敗、exe 根本沒出來。
整個 `AppxPackage` 目錄在這台機器的 .NET SDK 底下**不存在**（實查過），它隨 Visual Studio 的
UWP／MSIX 元件走，那個元件沒裝（VS 2026 Community 998 個套件裡一個都沒有，好幾 GB）。

**而 `x:Uid` 正是 WinUI 做在地化的那條路。** 一個把名稱放在 `.resw` 的 WinUI 專案，
如果我們照「XAML 上沒看到 Name」去判，會整批誤報。所以它是四項裡唯一真的擋住判定層的一項。

⚠ **但它不一定要靠量測解決。** 靜態分析其實可以這樣答：元素上有 `x:Uid` →
**我們看不到資源裡寫了什麼 → 不判**（憲法第 2 條，「看不到」跟「沒問題」要分得開）。
那條路不需要 PRI、不需要裝幾 GB 的東西，而且比猜它有沒有設名稱誠實。
**這是設計決定，還沒做。**

### 第三輪之前列的五項（原文留著，對照用）

所以這一版**只加表**。要往下做，下一輪 oracle 要量的是（照優先序）：

1. 巢狀內容：`<Button>` 裡放 `<StackPanel>` 包 `<TextBlock>`，UIA 的名稱是什麼
2. 哪些 WinUI 型別在 UIA 樹上沒有節點（WPF 那張 `HasPeer` 的 WinUI 版）
3. `x:Uid`／資源帶進來的名稱（WinUI 的在地化走這條，WPF 沒有）
4. 空的 `AutomationProperties.Name=""` 跟完全不寫，UIA 分不分得出來
5. `ItemsSource` 綁物件的項目（第二輪量到的是「沒實體化的項目讀不到」，不是「沒有名稱」—— 坑 105）

⚠ **不要因為「表都做好了，接上去很快」就接上去。** 接上去的那一刻，
WinUI 的使用者拿到的每一筆 finding 都在宣稱一件沒人量過的事。

## 憲法

1. **靜態分析 + 全量掃描 + CI 退出碼。**（三件套同一條）
   ⚠ 「靜態」指的是**這支工具自己不跑 App**，不是「只准讀 XAML」。量測與操作紀錄也可以由別人的
   測試匯出給它讀（共用格式住在 `XamlAudit`：`schemas/screen.schema.json`）。全量掃描與退出碼兩種入口都一樣。
2. **「工具沒看到」與「看到了沒問題」分得開。** 讀不出來 = `Blocked`（進可解析率分母）；靜態不可能知道 = `NotJudged`（不進分母、但要數）。
   ⚠ 這兩種講的都是**靜態**入口。紀錄入口的「採集失敗」是**第三種**（資料根本沒收到），
   不要硬塞進上面任何一種 —— 它自己一種狀態、不進分母、而且要讓結果不可信。
   為什麼與怎麼做在 `docs/跨平台開工指令.md` 第 0.1 節，**實作前先讀那一節**。
3. **每條規則都拿真的 WPF 對照過。** 加規則、改規則之前先在 `prototype/UiaOracle/facts/` 加案例。
4. **永遠開火的閘門會被關掉。** 預設只擋確定的；哪些擋、哪些警告看 `findings.json` 的 severity。

### 加一種問題

1. `data/findings.json` 加一列（同一組裡先嚴重的）；要新的統計就在 `checks` 也加一項。
2. `Kinds.cs`：`Kinds` 一行，新的檢查再加 `Checks` 一行。
3. 規則寫在 `Rules/`，**在 `Auditor.Run` 接一行（沒接不會報錯）**。先在 `facts/` 加案例。
4. 訊息的中文加進 `Zh.cs`（`ChineseTests` 會擋）。
5. 用到新的準則：`Standards.cs` 的 `Criteria`、`En3`／`En4`／`S508`，與兩份標準文件的條號表。
6. 文件：README ×2 的表、`standards.md`／`標準對照.md` 的表、`fixes.md`／`修法.md` 一節（順序跟表一樣，範例由測試跑）、issue 表單、CHANGELOG 與 README 的數字（`FindingsTableTests` 會擋）。
7. `samples/demo` 與 `verify-demo.sh`，然後 `verify-readme-sample.sh --update`。
8. 測試裡寫死的：`Kit.Everything`、`FindingsTableTests` 的 fail／info／空名稱清單與修法範例、`StandardsTests` 的 `missing` 與準則、`CliTests` 的分組筆數。

## 改規則的流程

1. 在 `prototype/UiaOracle/facts/*.txt` 加案例（項目名稱 `items.txt`、沒聲音的停留點 `silent.txt` 用 `check-items` 單獨跑；走訪 `walk.txt`、畫面的字 `labels.txt` 用 `check-walk`；只能用滑鼠的 `mouse.txt` 用 `check-mouse`）（一行一案，引號寫單引號）。
2. `dotnet build prototype/UiaOracle -c Release`，跑 `uiaoracle check`（約 4 分鐘，會在螢幕左上角開小視窗、搶焦點）。**任何一個 WRONG 都不能放過。**
3. `uiaoracle check-corpus <專案資料夾…>`：真實專案的形狀。`uiaoracle check-windows <專案資料夾…>`：整個檔案連樣式、資源載進真的 WPF（視窗在螢幕外，不搶焦點；49 個專案約 40 分鐘，開四個平行約 15 分鐘）。
   `uiaoracle check-export`：匯出端把名稱的每一種來源寫成什麼（`fixtures/names` → `facts/export-names.txt`）、鍵盤軌跡每一步走到哪（`fixtures/walk` → `facts/export-walk.txt`）、焦點框看不看得見（`fixtures/focus` → `facts/export-focus.txt`，實跑帶 `--focus`）、實際畫出來的顏色（`fixtures/colour` → `facts/export-colour.txt`，實跑帶 `--colours`）、文字排出來多寬（`fixtures/text` → `facts/export-text.txt`，實跑帶 `--text`）、資源查找解析到什麼（`fixtures/lookups` 與 `fixtures/lookups-code` → `facts/export-lookups.txt`、`export-lookups-code.txt`，實跑帶 `--lookups`；兩份 XAML 逐字相同，差一個碰 `MergedDictionaries` 的 `.cs`，守的是「什麼時候才敢寫 NotFound」）—— 動到 `Cleaner`，或焦點、顏色、文字、查找怎麼讀怎麼量就要跑。
   **這七個案例 CI 的 `windows` job 也跑一次**（2026-12-10 起）：`check-export` 收案例名當篩選，不給就全部跑，所以本機這一行一個字都沒變。
   ⚠ **為什麼七個都進得了 CI，是量出來的不是推的。** 原本預期 `focus`／`colour`／`text` 那三個會在 runner 上掛掉或飄 ——
   它們要開真的 WPF 視窗**再讀像素**（焦點框看不看得見、合成出來的顏色、文字排出來多寬），而桌面、DPI、字型都是 runner 說了算。
   實際在 `windows-latest` 上跑出來跟本機**逐字相同**：`names` 3 控制項、`walk` 2 畫面 8 步、`focus` 5（2 量到、1 沒畫、1 讀不到、2 不可信）、
   `colour` 8（2 量到、6 不確定）、`text` 9（7 量到）、`lookups` 16 決定（14 found、2 not found）+ 2 unknown、`lookups-code` 14 決定 + 4 unknown，七個都 0 WRONG。
   ⚠ 查找那兩格的數字 2026-12-10 動過（坑 95 加了四個控制項）：拿舊的 12／10 去對會以為飄了。改固定案例要回來改這一行。
   ⚠ **哪天它因為 runner 的字型或 DPI 變動而紅，先拿上面那組數字對是哪一個案例飄了，把那一個從 ci.yml 那一行拿掉並寫下理由** ——
   一個會隨機紅的閘門會被關掉（憲法第 4 條），而**整行拿掉就等於回到查找那條線沒有 CI 的狀態**，那是這一步要修的事。
   ⚠ `check-export` 的案例名**打錯一律 exit 2**，不當成「沒有符合的案例」靜靜跑完 0 個然後綠：那個綠燈長得跟「七個案例都過了」一模一樣。
   別人的 XAML 一律過 `SafeMarkup`（白名單）才交給 XamlReader；改它之後跑 `uiaoracle check-hostile`。
   名稱的規則大改之後，用真的 NVDA 再走一次：`node prototype/UiaOracle/nvda.mjs … zh_TW` 與 `… en`（各約 4 分鐘，會出聲、搶焦點，先講；只在自己的視窗是前景時按鍵），`nvda-merge.mjs` 合成 `nvda-facts.json`。走訪的另外跑：最後加 `nvda-walk.txt`（各約 3 分鐘），`nvda-merge.mjs --walk` 合成 `nvda-walk-facts.json`。
4. `uiaoracle record tests/XamlA11y.Tests/uia-facts.json`：把 WPF 的答案錄給跨平台的測試。**只錄真值，不錄工具的答案。**
5. `scripts/corpus-fetch.sh` 抓語料（`docs/corpus.tsv`，commit 釘死），`scripts/corpus-run.sh <輸出資料夾>` 前後各一次，`node scripts/corpus-diff.mjs 前 後` 逐類抽樣看原始碼（它比 finding、`resolutionJudged`／`resolutionUnknown` 這兩個整數、報告裡的 `exitCode`、**每一項檢查自己的計數器與卡住／判不了的理由**，以及一邊有另一邊沒有的專案，**沒有容差** —— 見坑 100；⚠ 退出碼：0 = 一樣、1 = 有差異、2 = 跑不起來），然後 `node scripts/corpus-freeze.mjs <輸出>` 與 `node scripts/docs-corpus.mjs <輸出>` **先比對**，看過差異再各跑一次 `--update` 重貼 `docs/corpus.tsv` 的 55 列與 `docs/verification.md`、`驗證.md` 的 33 列。Oracle 抓規則想錯，語料抓規則想漏 —— 兩個都要。
   ⚠ **凍在版控裡的數字有兩張表，涵蓋的範圍不一樣，兩張都要跑**：`docs/corpus.tsv` 是機器讀的，55 列全在（`files`、`findings`、`fail`、`gateJudged`、`gateUnknown`、`exit`）；`docs/verification.md`／`驗證.md` 是給人讀的 33 列（併過的 finding 欄、顯示名稱、作者的三個 App）。 ⚠ **2026-12-16 之前只有後者**，所以 55 個專案裡有 25 個一個數字都沒凍，包含同一天為了證明 `.axaml` 讀得到才加的那六個 Avalonia 專案 —— 加語料專案的時候記得它只進得了前者，後者的 `ROWS` 要自己加。 ⚠ **這兩支 CI 都跑不了**（要 55 個 clone 跟網路），只擋在 `RELEASING.md` 的清單上：漏跑不會有紅燈，只會讓版控裡的數字停在舊的。 ⚠⚠ **2026-12-17 真的漏跑了一次，而且是只跑了其中一張**：第七輪（PR #65）語料多了 3 筆 finding，`docs/verification.md`／`驗證.md` 跟著 `docs-corpus.mjs --update` 更新了，`docs/corpus.tsv` 沒有 —— 於是那張機器讀的表上 nugetpe 停在 139、stylophone 停在 32（真值 141、33），而 **PR #66 整輪驗證也沒發現**，因為我只跑了 `docs-corpus.mjs`。兩張表只跑一張，剩下那一張就安靜地說假話。**所以是兩支都跑，不是「跑語料表那一支」。**
   ⚠ **`corpus-fetch.sh` 抓的副檔名變了，也要重跑這一步 —— 就算一條規則都沒動。** 2026-12-16 實際漏掉：坑 98 讓語料開始抓 `.axaml` 之後，
   v2rayN 的 XAML 檔數從 24 變 53、HandyControl 從 342 變 487（多出來的 29 與 145 個全是 `.axaml`），而表上還是舊數字。
   **可解析率與 finding 一個都沒變**，因為那些檔被正確點名成 Avalonia、沒進稽核 —— 所以這個漂移不會讓任何測試變紅，只會讓文件說謊。
   ⚠ **這張表沒有 CI 守門員，而且放不進去**：它要抓好的語料（8321 個檔、要網路）與三個不公開的 App。所以它只能靠這張清單被記得。

## 第二個入口的共同寫法是**旗標**

```bash
xamla11y --screen <screen.json> --expect-fingerprint <fp.json> --expectations <e.json>
```

四支工具同一個寫法。**為什麼是旗標而不是子指令**：XamlContrast 與 XamlKeys 的第一個位置
參數是掃描根，裸的 `screen` 關鍵字會跟專案裡同名的資料夾撞，而命令列語法是 XamlContrast
1.x 的凍結面（第 1 面）—— 它永遠加不了子指令。以 `-` 開頭的字則永遠不可能是子指令名，
所以旗標是唯一四支都容得下的形狀。（跟 `rules`／`--rules` 同一個推理。）

這支的 `recording` 子指令與三個位置參數 0.1 就有，**留著當別名，不是改名**。三種寫法的
stdout 逐字相同，`The_three_ways_to_name_a_recording_print_the_same_thing` 比的是整份輸出
不是退出碼 —— 只比退出碼的話，三條路各讀了不同的檔也會一起 0。

⚠ **兩種寫法不可以混用**（exit 2）。挑一邊贏的話，另一邊那份畫面資料被靜靜丟掉，
而輸出長得跟讀對了一模一樣。

⚠ **`audit` 沒有旗標白名單**（`walk` 與 `fix` 有），所以 `Options` 一收這三個旗標，
`audit . --screen x` 就會默默忽略它、照常稽核專案。三個指令都擋，而且用的是同一句話
（`Options.RecordingFlag`）—— `fix` 的通用訊息說「belongs to 'xamla11y audit'」，
對這三個是錯的指路，因為 `audit` 也不收。

### 好幾份 `--screen` 與 baseline 的鍵（0.7，2026-12-25 資安掃描）

紀錄入口的 baseline 鍵第二段是 `recording:<情境>@<平台>/<語言>/<主題>/<控制項狀態>/<翻譯模式>/<縮放>/<寬>x<高>`
（`ScreenCombination.Key`）。0.6 只有 `recording:<情境>`，同一個情境的兩個主題是同一把鍵 ——
`--baseline` 套到每一份畫面時，淺色記下的已知債把深色的同一筆也蓋掉。

- ⚠ **組合的八格綱要全部必填、字串都是 `[A-Za-z0-9._-]`**，所以 `@`、`/` 不會跟值撞。數字用 invariant 的 `R`。
  改寫法 = 使用者的 baseline 整份失效，要跟舊寫法的檢查一起改。
- ⚠ **舊的鍵是認出來、exit 2 叫人重寫，不是照讀**：照讀的話每一筆已知債都變成「新的」（CI 紅成一片），
  而 `--prune-baseline` 又永遠清不掉它們（第二段對不上這次的任何一個組合）。
  **沒有遞增 `Baseline.CurrentKeyVersion`**：那一個版本號 `audit` 也在用，遞增會讓每一份靜態的 baseline 一起被拒。
- **兩份量同一個組合 = exit 2**：鍵撞在一起本身不會算錯（聯集），擋它的理由是「匯出端忘了換主題」——
  照判的話報告說兩個主題都錄了，實際只錄了一個。
- **`--write-baseline`／`--prune-baseline` 跟好幾份一起給是可以的**（0.6 是 exit 2，理由正是鍵不帶組合）：
  寫的是聯集、任何一份不可信就整份不寫；清的只限這次錄到的組合，沒給的照留。`--json` 照舊只收一份（報告的形狀是一份紀錄）。
- 測試：`A_baseline_written_for_one_theme_does_not_silence_another`、`Several_screens_write_and_prune_one_baseline_per_combination`、
  `A_baseline_without_the_combination_is_refused_with_a_reason`。鍵改回只有情境 → 前兩條紅（變異驗過）。

## 只查名字的情境：`requiredRules` 沒點名鍵盤就跳過鍵盤那一半（2026-12-28）

ZeroCel 接進打包時回報：選單開著的畫面按 Tab 就會關，錄不到鍵盤操作，而 0.9 對每一個 required node 記「操作不完整」的
採集失敗 → 整份 exit 3。`ScenarioExpectations.RequiredRules` 那時候只解析、驗名字，**程式其他地方一次都沒用到**。

現在 `Auditor.Run`：`requiredRules.XamlA11y` 非空、而且沒有一條的 `Group` 是 `keyboard` → 操作不完整時不記採集失敗，
`RecordingResult.KeyboardNotRequired` 是 true，主控台印「鍵盤沒判」、JSON 有 `summary.keyboardNotRequired`。
「必要節點清單是空的」那一筆也只在要鍵盤時記（那是可達性的前提，名字不靠它）。

- ⚠ **沒寫 `requiredRules` = 全部都要**，照舊嚴格。不要把「沒寫」讀成「只查名字」—— 那會讓每一份忘了寫清單的紀錄靜靜少判一半。
- ⚠ **鍵盤操作是完整的照樣判**：只查名字的意思是「缺了不算失敗」，不是「有了也不看」。
- ⚠ **跳過一定要說出來**：沒判不能讀成「鍵盤沒問題」（憲法第 2 條）。
- 共用格式一個字都沒改（`requiredRules` 本來就在情境清單裡）。
- 測試：`A_names_only_scenario_does_not_need_a_keyboard_sequence`（四種清單 × 沒有操作／操作不完整）、
  `A_names_only_scenario_still_judges_the_keyboard_when_the_sequence_is_complete`。變異驗過兩個方向：
  判斷永遠回「要鍵盤」→ 1 條紅；點名了鍵盤也當成只查名字 → 5 條紅。

## Action 的 Run audit：**不准寫 `working-directory:`**（2026-12-26，照 XamlContrast 2.6.1）

寫了的話 runner 在腳本開始之前就切進那個資料夾 —— PR 可以把它（或上面任何一層）換成連結，連結指到網路分享時，
Windows runner 在任何檢查之前就已經連出去、交出憑證。所以那一步從 workspace 開始跑：先從 `$GITHUB_WORKSPACE` 往內對
working-directory 逐段問 `[ -L ]`（`''`、`.` 略過、`..` 退一層；絕對路徑從自己的根走；只問落在 workspace 裡的那幾段；
Windows、macOS 比前綴不分大小寫），查完才 `cd`。連結或進不去 → `::error`、`exit=2` 寫進 output、step 本身 `exit 0`，
由最後的 Enforce gate 擋（留言、註記、SARIF 看不到報告檔就跳過）。註記排在 `::stop-commands::` 之前才會生效。
整段照 XamlContrast 的 action.yml，改一邊要看另一邊。
`ActionContractTests` 的三條守著：`AWorkingDirectoryThroughALinkIsRefusedBeforeTheAuditRuns`、`AnAbsoluteWorkingDirectoryInsideTheWorkspaceIsCheckedToo`、
`TheAuditStepEntersTheWorkingDirectoryOnlyAfterTheLinkCheck`（harness 不照 `working-directory:` 切資料夾，所以先後只能釘寫法）。
變異驗過：放回那一行、`cd` 搬到檢查前面、拿掉 `-L`，各至少紅一條。

## `dotnet format` 是 CI 的一關（2026-12-10 起）

**送 PR 前跑一次 `dotnet format XamlA11y.slnx`**，不然會為了縮排來回一趟。XamlContrast 從一開始
就有這個 job，另外三支沒有，於是風格一路漂 —— 這一關是把四支拉到同一個位子。

⚠ 它守的是**既有一致的排版**：縮排、空白，以及**初始化一行一個元素**。主觀的風格規則
（`var`、大括號、this 限定）在 `.editorconfig` 裡留 suggestion，刻意不強制改寫。

⚠ **一行塞多個元素的查表會被攤開成一行一個。** 補這一關的時候真的攤了幾張
（最明顯的是對照表那一類），讀起來比原本鬆 —— 那是這一關的代價，不是誰寫錯了。
XamlContrast 早就是這個樣子（實查：它一個一行多元素的初始化都沒有），所以攤開才叫對齊。
⚠ 想把那種表留成一行的話，`.editorconfig` 裡**沒有**關得掉它的那一格（實測加了沒用）。
⚠⚠ **在本機看這一關的時候，`warning` 要跟 `error` 一起數。** CI 這一步的 shell 是 `bash -e`，
`dotnet format --verify-no-changes` 遇到分析器警告就 exit 2 —— **警告在 CI 上等於紅燈**。
本機只 grep `error` 的話，畫面上是乾淨的，推上去才紅。2026-12-17 就是這樣來回了一趟
（`xUnit2030`：`Assert.NotEmpty(x.Where(...))` 要寫成 `Assert.Contains(x, 條件)`）。

本機看到的 **`error WHITESPACE` 不是一個固定的數字，不要拿它當基準值對帳**。Windows 上
`dotnet format` 想要的換行是 CRLF，而 repo 裡的檔案是 LF（`.gitattributes` 釘的），所以
**它每碰到一行就報一次**；行數會隨著程式碼長短而動。CI 跑在 ubuntu，那邊想要的就是 LF，
所以 **CI 上是 0**，而 CI 才是那一關。

⚠ **這一行以前寫「本機的基準值是 24 個」**。2026-12-17 加了 14 行測試之後變成 31，
我當場以為自己弄壞了什麼，查了一輪才確定兩件事：那 7 筆都落在 `[Theory] //` 那種
「註解接在屬性後面」的既有寫法上（格式器本來就想把它們換行），而且**同一棵樹在 CI 上是 0**。
**一個會隨無關改動而變的數字，寫成基準值就是在製造假紅燈**（而且下一個人會為了讓它回到 24
去改一些根本沒問題的地方）。

所以要這樣看 —— **看的是種類，不是數量**：

```bash
dotnet format XamlA11y.slnx --verify-no-changes 2>&1 | grep -oE "(error|warning) [A-Za-z]+[0-9]*" | sort | uniq -c
```

**只能出現 `error WHITESPACE` 這一種。** 任何 `warning`、任何不是 WHITESPACE 的 error，
就是真的要修的（CI 那一步跑在 `bash -e`，分析器警告在 CI 上等於紅燈）。

⚠ 這個錯已經犯過兩次、形狀一次比一次窄：第一次是只數 `WHITESPACE` 沒數別的 error，
第二次是只數 error 沒數 warning。**濾掉的那一類就是會咬你的那一類。**

要留就得整個不要這一關，而那就是回到風格繼續漂。

## 不看時鐘怎麼守複雜度（2026-12-17）

坑 121 之後改的。原本十二處都是 `Assert.True(clock.Elapsed < TimeSpan.FromSeconds(N))`，
而**那個形狀量的是機器現在忙不忙，不是演算法的複雜度**。改法分三種，不是一種：

| 這一條在守什麼 | 改成 | 哪幾條 |
|---|---|---|
| 複雜度（「不是二次方」） | **比成長的次方**（`Kit.Growth`） | `Many_siblings_are_not_quadratic`、`Many_fields_are_not_quadratic`、`Many_labelled_fields_are_not_quadratic`、`Inserting_into_a_one_line_file_is_not_quadratic` |
| 會不會結束，而上限已經把工作量釘死 | **直接拿掉時鐘** | `Doubling_without_stops_ends`、`Many_copies_of_itself_end` |
| 餘裕 16～5000 倍的 | **照舊，但把餘裕寫下來** | 其餘八處 |

### `Kit.Growth`：同一件事做 n 與 4n，回成長的次方

線性是 1、n log n 約 1.1、**二次方是 2**。機器一忙兩邊一起變慢，商不變 —— 這就是它取代
牆鐘預算的理由。細節寫在 `Kit.cs` 的註解裡（**暖機三次**、取最小值而且小大輪流量、兩邊都要大到量得出來、
**準備的那一段不計時**），每一個都是量出來才知道要加的。

⚠⚠ **暖機一次不夠，而且這件事讓 CI 亂紅了好幾個月（2026-12-23 查清楚）**：`Many_fields` 原本寫「乾淨 1.32」，
那是 .NET 分層編譯還沒換上最佳化程式碼、小的那一輪被拖慢的假象。暖機三次以上，**原本的程式碼量到 1.9** ——
`fix` 那條路上真的有四段二次方（`XamlSource.LineStart` 一個字一個字往回走、`Planner.FreshName` 同字根從 1 試起、
`NameResolver.FindNamed` 每次掃整份、`NameResolver.FontOf` 每段字往上問樣式），CI 偶爾紅就是它們冒頭，不是雜訊。
四段都修了（答案不變；`Many_fields` 那一條從約 14 秒變約 1.6 秒，還多跑了兩次暖機）。**閘門偶爾紅的時候，先懷疑它說的是真話。**

⚠ **短的工作量 CPU，不量牆鐘**（`Growth(threadCpu: true)`，`Kit.ThreadCpu`）：小的那一輪短到塞得進一個排程時間片
（約 0.02 秒）、大的那一輪塞不進的時候，機器一忙，大的那一輪每一次都排隊 —— 取最小值、輪流量都救不回來，
乾淨的程式碼加壓量到過 **2.91**。量這條執行緒的 CPU（Windows `QueryThreadCycleTime`、Linux `CLOCK_THREAD_CPUTIME_ID`），
計時那段前後清記憶體、盡量不准整理。⚠ 只算這條執行緒，所以 **`fix` 那一條不能用**（會開別的執行緒）。

⚠ **門檻一律每一處自己訂，而且三個數字都要寫在呼叫的地方**：乾淨安靜、乾淨加壓、**變異在場**。
常數項會把次方往下壓，所以「線性的程式碼量起來剛好是 1」並不成立：

| 測試 | 乾淨安靜 | 乾淨加壓 120 | 變異在場 | 門檻 |
|---|---|---|---|---|
| `Many_siblings_are_not_quadratic` | 0.70～1.09 | 0.79～1.16 | **1.55～1.94**（坑 40 原貌） | 1.4 |
| `Many_fields_are_not_quadratic` | 0.84～0.98 | 0.48～1.03 | **2.35～2.36**（拿掉 `_labels` 的記憶） | 1.5 |
| `Many_labelled_fields_are_not_quadratic`（CPU） | 0.50～1.00 | 0.99～1.02 | **2.02～2.06**（字型）、**1.97～2.00**（名字的表） | 1.5 |
| `Inserting_into_a_one_line_file_is_not_quadratic`（CPU） | 1.04～1.07 | 0.99～1.04 | **2.00**（行首往回走） | 1.5 |

⚠ 數字是 2026-12-23 暖機三次、小大輪流量之後重量的。`Planner.FreshName` 那一段**沒有測試會紅**：拿掉只讓
`Many_fields` 從 0.8 到 1.1（同字根的名字要上千個才看得出來），刻意沒為它另開一條。

⚠⚠ **「量起來很穩」跟「守得住」是兩件事，而這一輪真的分岔過。** `Many_fields` 一開始設
500 → 2,000，量到 1.03～1.11、連抽三次幾乎不動，看起來比 1,000 → 4,000（1.32）漂亮得多，
而且快一半。**但同一個變異在那個大小下只到 1.29，門檻以下 —— 抓不到。** 要不是跑了變異測試，
換來的會是一個又穩又快、而且什麼都沒守的閘門（坑 38）。**所以大小是從變異量出來的，不是挑好看的。**

⚠ **代價寫在這裡**：套件從 11 秒變 17 秒。`Many_fields` 一條就佔 14 秒（暖機 1,000 ＋ 兩次 1,000
＋ 兩次 4,000）。那是「閘門真的會開火」的價錢，不是浪費。⚠ 2026-12-23 四段修完之後 `Many_fields` 一條約 1.6 秒，整個套件 13 秒（4,042 條，最慢的是 `Many_labelled_fields` 約 6 秒）。
⚠ 變異跑起來很慢（插屬性那一條的變異約 5 分鐘），乾淨的都不到幾秒 —— 驗變異的時候放背景跑。

### 拿掉時鐘的那兩條

走訪的工作量由 `TabWalk.MostVisits`（200,000）釘死，而 `"too large"` 出現在輸出裡就是上限真的
開火了 —— **那三行斷言已經把「有沒有結束」答完了**。上限壞掉的時候這兩條是**跑不完**，不是變慢，
所以沒有「慢但會結束」那一段可以量。一個量不到自己要量的東西的預算，留著只會在機器忙的時候自己紅。

### 剩下那八處：餘裕寫在這裡，不要動

`ChineseTests` 1 處（40 倍）、`HtmlReportTests` 1 處（24 倍）、`RobustnessTests` 6 處
（16／22／75／82／102／5000 倍）。120 個負載行程那一輪它們一條都沒紅。

⚠ **`HtmlReportTests.A_git_file_that_points_at_the_network` 的時鐘是它真正的斷言，不要拿掉**：
它守的是「不會真的去連 `192.0.2.1`」，而 5 秒刻意訂在 TCP 逾時以下。那一條不是牆鐘預算，
是用時間當觀測手段。

⚠ **四支的狀況（2026-12-17 實查）**：XamlContrast 0 處、XamlKeys 0 處、XamlFit 1 處
（`A_pathologically_nested_document_is_a_parse_error_not_a_hang`，0.15s／10s = **66 倍**，
跟走訪那兩條同形狀：`SafeXml.MaxDepth` 釘死、`ParseErrors` 已經在斷言）、XamlA11y 8 處。
**所以「四支站在同一個位子」這件事這一條上本來就成立**，不必去動 XamlFit 那一處。

## 「幾乎都不是 WPF」也是不可信，而且訊息不能說錯

`Trust.Why` 以前這樣擋：

```csharp
if (r.Foreign.Count > 0 && r.Foreign.Count + r.ParseErrors.Count == r.Files)  // 舊
```

⚠ 那是個懸崖：**全部**都不是 WPF 才開火，差一個檔就不開。語料裡的 `avalonia` 正好踩在上面 ——
591 個檔裡 588 個是 Avalonia，剩下 3 個是 `tests/BuildTests/BuildTests.WpfHybrid/` 底下真的
WPF 測試檔。那個專案在這裡**還是** exit 3（它的 3 個 WPF 檔裡一個互動元件都沒有，
撞到的是 `Candidates == 0` 那一條），⚠ **但訊息印的是「`none of the 592 XAML file(s) is WPF`」，
而那句話是錯的**：有 3 個是。exit 碼對、理由說錯，而這支工具的整個賣點就是理由。

⚠ **`--min-coverage` 看不到這件事**：不是 WPF 的檔連掃都沒掃，所以它們對 `Resolution` 的
分子跟分母**都是零**。`Resolution` 問「掃到的東西裡判得出來的有多少」，這裡要問的是
「掃到的東西佔專案的多少」—— 另一個問題，所以另外算，而且**這個門不吃 `--min-coverage`**。

線畫在 **10%**（`Trust.MinAnalysedShare`）。⚠ **XamlFit 有同一個常數**
（`CommonOptions.MinAnalysedShare`），值要一樣 —— 同一個 repo 在兩支工具上要得到同一種
「這不是我能回答的專案」（四支支援的都要站在同一個位子，使用者定的）。
10 是實查選的（2026-12-16，這裡 55 個語料專案 ＋ XamlFit 的 55 個）：外來檔佔 100% 的有 8 個、
都已經是 exit 3；這條線在**這裡**一個專案的答案都沒改變（XamlFit 那邊多擋到 `avalonia`，
它本來回 exit 0）。往下拉到 20%／40% 會擋到 `scottplot`、`netsparkle` 這種真的混用、
WPF 那半邊答得出來的 —— 而永遠開火的閘門會被關掉。

測試在 `ResolutionTests`，**線的兩側各一個**：5% WPF → exit 3 並斷言訊息裡的比例，
50% WPF → exit 0。只測會紅的那一側等於沒證明它不會亂紅。
退回舊條件會讓前者紅（實際變異過）。

## WinUI 的判定層：名稱四組 ＋ target-size（2026-12-17 接上）

在這之前 WinUI 的檔整個不被分析，所以「這個 WinUI 按鈕沒有名稱」工具連看都沒看 ——
憲法第 2 條的「工具沒看到」那一邊。三輪量測（69 個探針）把名稱從哪裡來量清楚之後，
`WinUiNameRule` 把那張表接上判定。

**跑的是名稱那四組**（`control-names`／`input-names`／`list-names`／`item-names`）
**加 target-size**（第八輪，見下面那節）與**鍵盤三組**（第九輪，見下面那節）。⚠ 這一段寫於第八輪之前，原文是「**其餘九種一條都不跑**」 —— 那些是對 WPF 實查出來的，套過去就是拿一個框架的事實去判另一個，
而那正是坑 106 那兩筆誤報的形狀。

規則依序問四件事，前三件都是門：

| 順序 | 問什麼 | 答「不知道」的時候 |
|---|---|---|
| 1 | 這個型別需要名稱嗎（四組策展集合） | 不是候選，**連分母都不進**（坑 107） |
| 2 | 這個型別真的有探針量過嗎（`WinUi.Measured`） | `Blocked`：18／35（坑 108） |
| 3 | 它在 `ControlTemplate` 裡嗎 | 四道門，其餘照判（第六輪量過，見下面那節） |
| 4 | 名稱從哪裡來（量到的那張表） | `Blocked`：`x:Uid`、綁定、`LabeledBy` |

⚠ **「這串字念不念得出意思」共用 WPF 那一支**（`NameResolver.Judge`）：那是螢幕閱讀器的事，
不是框架的事，寫第二份只會漂開。字型那一格給 `null` —— WinUI 的圖示字型還沒量過。

### 語料實測（55 個專案，7 列漂移、48 列一筆都沒變）

| 專案 | findings | 退出碼 |
|---|---|---|
| powertoys | 7 → 320 | 1（不變） |
| autodarkmode | 0 → 45 | 3（不變） |
| stylophone | 0 → 31 | 3（不變） |
| livecharts2 | 18 → 27 | 1（不變） |
| nugetpe | 131 → 139 | 1（不變） |
| avalonia | 0 → 3 | 3（不變） |
| **scottplot** | 0 → 1 | **0 → 1** |

⚠ `scottplot` 是唯一退出碼變了的，而且是**真的紅燈**：`Sandbox.WinUI.Desktop/MainPage.xaml` 的
`<NumberBox x:Name="ScaleValueBox">` 旁邊擺了一個 `<TextBlock Text="Scale factor (%)"/>` 當標籤，
但沒有 `Header`、沒有 `AutomationProperties.Name`、沒有 `LabeledBy` —— 螢幕閱讀器念不出任何東西。
`avalonia` 那 3 筆也是同一種（它的 `samples/WinUIEmbedSample` 真的是 WinUI XAML，不是誤判）。

### ⚠ 還沒做的，而且卡點已經不是「沒量過」

- ~~那道門的分母還沒動~~ —— **2026-12-17 量過了，決定是「不動」，理由見下面那節。**
- ~~`ToolTip` 對 WinUI 名稱的影響沒有直接量過~~ —— **2026-12-17 第四輪量過了，見下一節。**
- ~~還沒量的 17 種型別~~ —— **2026-12-17 第五輪量了，12 種接上判定、5 種維持擋著，見下一節。**
- ~~還沒量的：範本零件（`PART_`）~~ —— **2026-12-17 第六輪量過了，見下面那節。WinUI 這邊沒有沒量過的了。**

## 那 17 種沒探針的型別（2026-12-17 第五輪量過）

接判定層的時候，35 種會被判定的型別裡只有 18 種有探針（坑 108）。其餘 17 種走 `Blocked`，
理由是「還沒有探針量過」—— 誠實，但那些型別上的問題一個都查不到，而語料上它們有 164 處。

22 個探針凍在 `facts/winui-names.txt`。**12 種接上判定、5 種維持擋著。**

### ⚠⚠ 最重要的一條：DatePicker 與 TimePicker 自己就有名稱

`P_DatePickerBare`／`P_TimePickerBare` 什麼都沒設，UIA 回報的 Name 是「日期選擇器」「時間選擇器」
—— **框架給的在地化字串**，跟 `ProgressRing` 的「忙碌 」同一類。

那張表把這兩種放在「看 Header」那一組，所以**照表判、沒給 Header 的就會被報「沒有名稱」**。
實測：把它們從 `WinUi.SelfNaming` 拿掉，語料上立刻多 **6 筆假紅燈**（powertoys 4、autodarkmode 2，
每一筆都是 `SettingsCard` 裡的裸選取器）。語料上這兩種共 32 處，其餘 26 處有 Header 本來就會過。

⚠ 同樣**不能比對名稱的字串內容** —— 換英文機器會是 "date picker"，所以只能知道「它有」。

### ⚠ 表上又抓到兩個放錯位置的

`TabViewItem` 看 **Header**、不看 Content（表上原本在 `Contents`，跟 `MenuFlyoutItem` 同一種錯）。
`AppBarToggleButton` 看 **Label**（跟 `AppBarButton` 一樣），原本哪一組都不在。
還有一個是測試抓出來的：`ListBoxItem` 量到看 Content，但它原本哪一組都沒有。

其餘按鈕家族都真的看 Content：`RepeatButton`／`DropDownButton`／`SplitButton`／`ToggleSplitButton`。

### ⚠ 「量了而量到的是量不到」跟「我還沒去量」要講不同的話

新的 `WinUi.Unrealizable`：探針寫了、元素卻不在 UIA 樹上。
`ComboBoxItem`（坑 105）、`MenuFlyoutItem`／`ToggleMenuFlyoutItem`（MenuFlyout 關著就不實體化，
**而這是語料上第二多的一種**，25 ＋ 7 處）、`TreeView`（只給 RootNodes 的 TreeView 整個不在樹上）。

上一輪 `LabeledBy` 那句謊就是理由寫錯：下次讀的人會去補一個補不出來的探針。所以這一組有自己的
理由句，`Zh.cs` 也有對應。

⚠ `TreeViewItem` 一度在「量不出來」那一組，**第七輪已經量掉了**（2026-12-17）。它確實不能直接
當 `TreeView` 的子元素（XamlCompiler 會失敗，實測），但**寫在 `ItemTemplate` 裡就量得到** ——
語料那幾處本來就都是那樣寫的，所以探針也那樣寫。量完之後，**沒有任何一種被判定的型別還沒量過**
（32 種量到、4 種量了而量到的是「上不了 UIA 樹」），`WinUiNameTests` 有一條釘住這件事。

⚠ 順便修一個我自己寫錯的數字：上面原本寫「nugetpe 與 powertoys 共 9 處」。那是 `grep "TreeViewItem"`
的生字串數（含 `Style TargetType`、`EventSetter` 的處理常式名、ResourceDictionary 的 `Source`）。
**真正是元素的只有 5 處，而且是三個專案**：nugetpe 2（`InspectPackage.xaml` 660/679）、
powertoys 2（`ArchiveControl.xaml`）、stylophone 1（`FoldersPage.xaml:25`）。數字是靠把規則改成
吐 `"PROBE:" + control` 跑全語料量出來的，不是數 grep 的行數。

#### `TreeViewItem` 量到的：它跟其他 Content 控制項**不一樣**（兩件事）

**（一）它會往內看一層。** 同樣的形狀，Button 什麼都拿不到：

| 形狀 | Button | TreeViewItem |
|---|---|---|
| `Grid > TextBlock` | `-`（P_NestedGridOnly） | 「格子裡的字」（P_TviGridText） |
| `Border > Grid > TextBlock` | `-`（P_NestedDeep） | 型別名（P_TviDeep） |
| `StackPanel > 兩個 TextBlock` | `-`（P_NestedTwoBlocks） | 型別名（P_TviTwoBlocks） |
| 只有 `FontIcon` | `-`（P_NestedIconAndText） | 型別名（P_TviIconOnly） |

所以那一層**只能給 TreeViewItem**，而且條件是「容器裡剛好一個子元素，而且那個就是 TextBlock」——
套給所有 Content 控制項就是一批假的 Pass。⚠ 一開始我拿 `P_NestedDeep`（三層）去比
`P_TviGridText`（兩層），那是兩個不同形狀，結論不算數；補了同深度的對照組才敢下判斷。

**（二）沒有文字的時候名稱不是空的，是資料物件的 `ToString()`。** 五支探針（`P_TviBare`、
`P_TviIconOnly`、`P_TviGridIconText`、`P_TviTwoBlocks`、`P_TviDeep`）全部量到
`WinUiOracle.NoToString`。所以報告說「沒有名稱」是**假話**，要說「念出來是型別名」。

⚠ 這推翻了 `WinUi.Items` 上面那句概括（「項目容器：沒有文字時名稱是空的，不是 WPF 那樣變成型別名」）。
那句話的量測來源是 `C_ListViewIconOnly`（`ListViewItem`，量到的真的是空的），**但它不適用於
`TreeViewItem`**。同一組裡兩個型別的答案相反，註解已改成逐型別講。

⚠ 探針裡的 `P_TviGridIconText` 是**語料的原形**（nugetpe 的 Grid 同時有圖與字）。原本只寫了
`P_TviGridText`（Grid 裡只有一個 TextBlock），差點就照那個下結論說那 2 處會 Pass ——
補了原形才發現它們落在型別名那條。**探針要照語料的形狀寫，不是照自己想的形狀寫。**

#### 實際災情（三個類別與整條基底鏈都查過，沒有一個覆寫 `ToString`）

| 專案 | 念出來的 | 應該念 |
|---|---|---|
| nugetpe `InspectPackage.xaml` ×2 | `PackageFolder`、`PackageFile` | 資料夾／檔案名稱 |
| stylophone `FoldersPage.xaml:25` | `FilePathViewModel` | 資料夾名稱 |

powertoys 那 2 處有 `AutomationProperties.Name="{x:Bind Name}"`，所以走「名稱來自執行時的資料」，
不是這一條。全語料跑過：5 處「還沒量過」歸零，換成 3 筆真的 finding，其餘專案一筆都沒變。

### 「不認得的控制項」清單以前有 69% 是假的（2026-12-17 修）

`ctx.Blocked(check, e, reason, control)` 的第四個引數**就是**「把這個控制項加進『不認得的
控制項』清單」—— `Judgement.Control` 這個欄位在整個程式裡只有這一個消費者。所以傳它等於說
「我不知道這是什麼，請用 treatAs 告訴我」。

而 `WinUiNameRule` 的 11 個 Blocked 位置裡有 **10 個傳了它卻認得那個控制項**。結果：

```
<Button AutomationProperties.Name="{Binding Label}" />
→ 不認得的控制項：Button ×1（知道是什麼的話寫在 xamla11y.config.json："treatAs": { "Button": "Button" }）
```

**叫人家把 Button 宣告成 Button。** 語料上這樣的位置有 **1351 處**
（powertoys 1168、autodarkmode 97、stylophone 63、nugetpe 23），真正該在清單上的訊號
（`CustomSlider`、`ClickAutomationEventButton` 這種）被埋掉了。修完剩 **7 處**。

⚠ **判定一個字都沒改**：60 個專案的退出碼與 finding 數一筆都沒變。這只動建議。

#### 留著傳 control 的只有兩處，而且是刻意的

| 位置 | 為什麼留著 |
|---|---|
| `!WinUi.Measured.Contains(control)` 且**不在** `Unrealizable` | 真的沒量過，treatAs 幫得上忙 |
| `NameSource` 的 `default:` | 連名稱來源都不知道 |

⚠ `Unrealizable` 那四種（`ComboBoxItem`、`MenuFlyoutItem`、`ToggleMenuFlyoutItem`、`TreeView`）
**也拿掉了**：這個工具認得它們，是量過才知道它們上不了 UIA 樹，寫 treatAs 也不會變。
光這四種就佔了 467 處。

#### ⚠ 量這件事的時候，我自己用錯了尺

一開始我拿 `WinUi.Measured` 當「工具認得嗎」的尺去掃**全部** 60 個專案，得到「2073 處是假的」。
那個數字**是錯的**：WPF 專案裡的 `AppBarButton`、`ToggleSwitch` 是**那些專案自己定義的類別**
（modernwpf 真的有 `AppBarButton.cs`、`ToggleSwitch.cs`），跟 WinUI 同名而已，對它們講
「不認得，請用 treatAs」是**對的建議**。跨框架同名把兩件事混成一件。

正確的做法是看**我改的那支規則實際影響了哪些專案**：只有四個，就是那四個 WinUI 專案，
1351 → 7。以後要量這種「清單裡有多少是假的」，別拿型別表當尺，要看改動實際碰到的範圍。

#### 還剩 7 處沒處理（powertoys），機制不一樣

`CustomSlider ×3`、`ClickAutomationEventButton ×1` 是真的沒量過，建議是對的。
另外 `GridView ×2`、`ToggleSwitch ×1` 是量過的，卻還在清單上 —— 因為 powertoys 自己有一個
`ToggleSwitch.cs`（UI 測試用的輔助類別），`Project.ControlOf` 走 `_classes` 那條回了 null，
根本沒進 WinUI 的規則。**那是另一個機制**（專案自訂了同名類別），3 處對 1351 處，沒混進來修。


#### 還剩 7 處（powertoys）—— ⚠ 上面這段原本寫錯了，2026-12-17 第十三輪查清楚：**7 處全在 WPF 那一邊**

原本寫「`GridView ×2`、`ToggleSwitch ×1` 是量過的 WinUI 型別，因為 powertoys 自己有一個 `ToggleSwitch.cs` 才沒進 WinUI 規則」。
**那是猜的，猜錯了。** 7 處全在 `src/modules/fancyzones/editor/FancyZonesEditor/`，那是一個 **WPF** 專案：

| 清單上的 | 實際是什麼 | 建議對不對 |
|---|---|---|
| `CustomSlider ×3`、`ClickAutomationEventButton ×1` | 專案自己的 WPF 控制項，**各自覆寫了 `OnCreateAutomationPeer`** | 對：名稱由它們自己的程式碼決定，靜態看不到，只能請人用 `treatAs` 講 |
| `GridView ×2`、`ToggleSwitch ×1` | **ModernWpf** 的控制項（`xmlns:ui="http://schemas.modernwpf.com/2019"`） | 對，但可以做得更好：`data/known-controls.json` 沒有 ModernWpf |

⚠ 那個 `ToggleSwitch.cs` 是 `src/common/UITestAutomation` 的 UI 測試輔助類別，跟這 7 處無關。
⚠ ModernWpf 在語料上不只這 3 處：bililive（ToggleSwitch ×21、NumberBox ×7、HyperlinkButton ×6…）、modernflyouts（ToggleSwitch ×12…）、
modernwpf 自己（AppBarButton ×160…）。要接上它得在 `prototype/UiaOracle` 加 `ModernWpfUI` 套件、照 `themes` 模式量（跟 WPF-UI、MahApps 同一套）
—— ⚠ **2026-12-17 做了**，見「ModernWpf 接上」那一節。
### 語料：＋8 筆，每一筆都看過原始 XAML

powertoys 320 → 325、autodarkmode 45 → 47、stylophone 31 → 32。
5 筆 `GridView`（顏色盤、相簿牆這種，容器自己沒有名稱）、3 筆 `DropDownButton`
（內容是 `Grid` 或 `Border`，照第三輪量到的「只讀單一 TextBlock」規則名稱是空的）。
**8 筆全部逐一開原始檔核對過**，沒有一筆站在有名稱的元素上。

⚠ 容器要自己的名稱，**項目有名稱救不了它** —— 量到的就是這樣：`C_GridViewItems` 兩個項目都有
Name，容器自己那一列是 `name|C_GridViewItems|List|-`。這一點我自己在測試裡寫錯過，被測試抓出來。

## ToolTip：WinUI 這邊**連 HelpText 都進不去**（2026-12-17 第四輪量過）

接判定層的時候留了一個洞：工具不把 `ToolTip` 當名稱，而那是照 **WPF** 量到的預設
（`docs/WPF實測.md`：「ToolTip 只給 HelpText」）推的，WinUI 這邊沒有直接量。方向本來就安全
（把它當名稱才是沒實查的主張），但 powertoys 上有 6 筆 finding 的元素帶著 `ToolTip`，值得釘死。

七個探針凍在 `facts/winui-names.txt`：

```
name|P_TipIconOnly|Button|-          圖示配提示（真實世界最常見的那一種）
name|P_TipNoContent|Button|-         什麼內容都沒有，只有提示
name|P_TipTextBox|Edit|-             輸入框沒有 Header、只有提示
name|P_TipRich|Button|-              提示包成元素寫
name|P_TipNone|Button|-              ⚠ 對照組：拿掉提示，結果一模一樣
name|P_TipAndContent|Button|按鈕的內容    有內容的時候以內容為準
name|P_TipAndName|Button|明寫的名稱       有明寫名稱的時候以名稱為準
help|[count]|1 with help text
help|P_ComboBox|下拉的預留文字
```

**答案：ToolTip 不會變成名稱。** 而且 ——

### ⚠ 它連 HelpText 都進不去，**這一點跟 WPF 不一樣**

WPF 量到的是「ToolTip 只給 HelpText」，所以那邊至少還有東西進得了 UIA。WinUI 這邊七個
ToolTip 探針**一個都沒有** HelpText —— 整棵樹上唯一有 HelpText 的是 `P_ComboBox`。
所以一個「只有圖示＋ToolTip」的 WinUI 按鈕，**螢幕閱讀器什麼都拿不到**。
那 6 筆 finding 因此比原本以為的更站得住腳，不是更站不住。

### ⚠ 順便解掉第二輪那個例外為什麼會存在

`help|P_ComboBox|下拉的預留文字` —— 第二輪量到「`PlaceholderText` 在 TextBox 上算、
在 ComboBox 上不算」，當時只知道結果、不知道為什麼。現在知道了：**ComboBox 的那段字確實進了
UIA，只是落在 HelpText 那一格**，而 HelpText 不是名稱。那個例外不是隨機的。

### 判定沒改、只改訊息（跟 XamlFit 坑 187 同一類）

判定本來就不把 ToolTip 當名稱，所以**語料 55 列一列都沒漂**。改的是訊息：寫了 ToolTip 的人
顯然以為自己已經標上去了，所以那句「沒有名稱」後面要把量到的事實講出來 ——
`<Button> 沒有名稱；它有 ToolTip，而 WinUI 的 ToolTip 不會變成名稱，連 HelpText 都不會（量過）`。

⚠ **順手補了一個 PR #59 漏掉的洞**：那一版 `WinUiNameRule` 的訊息與 Blocked 理由
**一句都沒進 `Zh.cs`**，所以 `--lang zh-Hant` 會印英文。七句全部補齊，並加了
`Every_reason_this_rule_gives_has_a_chinese_translation` 守著 —— 拿掉任何一句的中文對應會紅。

### 腳本這一輪多讀了 HelpText

`read-names.ps1` 新增 `help|<id>|<HelpText>` 列，**只有非空的才有列**，所以一定要配
`help|[count]` 那一列 —— 少了它，「腳本根本沒讀到」跟「真的沒有 HelpText」長得一模一樣（坑 98）。
⚠ 只讀 Name 的話，「ToolTip 什麼都沒做」跟「ToolTip 跑去 HelpText 了」也長得一樣，
而那是兩個不同的答案、修法也不同。

## `x:Uid`：WPF 這邊**不要**不判（2026-12-16 量過）

WinUI 的 `x:Uid` 會從 `.resw` 把 `AutomationProperties.Name` 帶進來，而靜態分析看不到資源裡
寫了什麼 —— 所以 WinUI 那邊的答案是「有 `x:Uid` 就不判」。問題是 **WPF 的 XAML 也寫得出
`x:Uid`**（LocBaml 的在地化鍵），如果順手也對 WPF 不判，那是把真的缺名稱默默放過去。

**量了，答案是：WPF 的 `x:Uid` 跟名稱完全無關。** 六個案例凍在
`prototype/UiaOracle/facts/uid.txt`，而且進了 `Check.NameFiles`，所以 `check-names` 每次都比：

```
Uid with content              UIA "Hello"     tool Pass
Uid with no content at all    UIA ∅           tool Finding missing-name
Uid plus explicit Name wins   UIA "Explicit"  tool Pass
Uid on an icon only button    UIA ∅           tool Finding missing-name
no Uid for comparison         UIA "Hello"     tool Pass
facts (names, templates): ok 5, unknown 0, WRONG 0
```

⚠ **這一節的用途是擋住一個看起來很合理的改動。** 哪天有人想「`x:Uid` 表示名稱可能在資源裡，
所以不要判」，這幾列會紅 —— 在 WPF 上那句話是假的。

⚠ **量的是沒有做在地化的那種情形**（沒有 LocBaml、沒有附屬組件）。那正是靜態分析看到一個
`x:Uid` 時的處境。真的跑過 LocBaml 的 app 會把 **Content** 換掉，但換掉的 Content 本來就不在
我們讀的那份 XAML 裡 —— 那是另一件事，沒量過。

### ⚠ 順手量到的：WPF 的 `x:Uid` **會取代執行期的 AutomationId**

第一次量的時候每一個帶 `x:Uid` 的案例都回 `(not in the UIA tree)`，而同樣的案例拿掉
`x:Uid` 就讀得到。原因是 oracle 靠 AutomationId 找探針，而 `x:Uid` 把 `x:Name` 當成
AutomationId 的那個預設**蓋掉了**。最小對照（`x:Name='q'`、`x:Uid='p'`，查找鍵是 `p`）
找得到，所以確定是取代不是消失。

⚠ **這看起來像「這個元素不在樹上」，而那是完全不同的一句話。** 任何拿 AutomationId 當
身分的東西都會被它騙到。這支工具目前**不受影響**（`IdentityOf` 讀的是 XAML 屬性
`AutomationProperties.AutomationId`，不是執行期的值；錄製那條路用的是畫面格式自己的
`nodeId`），但產出端（`uiaoracle export-screen`）寫的 id 是從執行期的 UIA 樹讀的 ——
**不要假設那個 id 等於 XAML 的 `x:Name`**。

## 「候選 0」有兩種，報告以前只講一種（2026-12-17 修）

HTML 報告的「查了什麼」那張表，候選 0 的時候印「沒有東西可查」。但候選 0 有兩種：

| | 意思 | 說「沒有東西可查」對不對 |
|---|---|---|
| 跑過了、沒東西可查 | 這個專案真的沒有清單 | 對 |
| **一個檔都沒跑** | 規則是對 WPF 實查的，專案全是 WinUI／Avalonia | **錯，是假話** |

⚠ **最壞的形狀是純 Avalonia**：`sukiui` 219 個檔一個都沒分析，那張表卻把 **11 組全部**
標成「沒有東西可查」—— 等於白紙黑字發了一張完整的清白證明，給一個它連一個檔都讀不了的專案。

### 量過的

- 全語料 60 個專案裡，**102 組**被誤標，分布在 **10 個專案**（9 個純外來方言 + 1 個）。
  真的跑過、真的沒東西可查的有 162 組，那些的說法沒變。
- 「沒有東西可查」是不是真的錯？把 `autodarkmode` 的 19 個檔的 `using:` 改成 `clr-namespace:`
  （讓它們被當成 WPF）再跑：**`tab-order` 有 5 個候選、`target-size` 有 1 個**。
  ⚠ 其餘 5 組即使當成 WPF 也是 0 候選 —— 但那是「**WPF 形狀的**候選 0」，
  不是「這個專案沒有焦點問題」。WinUI 的焦點標記（`FocusVisualPrimaryBrush`）跟 WPF 的
  （`FocusVisualStyle`）根本不是同一個東西，而 WinUI 版的規則還沒有人寫。
  **所以這個實驗證明得了「有東西可查」，證明不了「沒有」。**

### 修法：記「真的跑過幾個檔」

`CheckStats.Files` —— 這項檢查真的跑過幾個 XAML 檔。三句話分開：

```
沒跑         焦點看得見（沒跑：這個專案沒有它查得了的檔）
跑過了沒東西  焦點看得見（跑過了，沒有東西可查）
有東西       焦點看得見
```

JSON 也多一個 `files` 欄位，消費端才分得出來。

⚠ **這個數字由跑迴圈的那段自己回報**（`Context.RanOn`），不是事後從 `Docs`／`NamesOnlyDocs`
推算的。推算的話，哪天多一群檔案、少呼叫一次，數字會默默變成假的 —— 而假的數字跟真的
數字長得一模一樣。有一條不變式守著：**候選不可能來自沒跑過的檔**
（`candidates > 0 && files == 0` 直接紅），全語料 60 個專案也驗過 0 次違反。

### 判定一個字都沒改

60 個語料專案重跑，退出碼與 finding 筆數沒有任何一個變。這一輪只動報告的說法。

## 那道門的分母：量過了，決定是**不動**（2026-12-17）—— ⚠ 第十二輪之後**改了**，見這一節最後

問題：WinUI 的檔現在名稱那幾組真的會跑、而且會報，那它們要不要算進「分析得到的」那一邊，
讓「只有 X% 是 WPF」那道門不開火？

### 量到的

拿 60 個語料專案算過，**會改變答案的只有兩個**：

| 專案 | 檔數 | 全是 WinUI | 現在 | 讓它進分母 |
|---|---|---|---|---|
| autodarkmode | 19 | 19 | exit 3 | exit 1（47 筆） |
| stylophone | 16 | 16 | exit 3 | exit 1（32 筆） |

其餘 7 個 exit 3 的專案是純 Avalonia（`namesOnly` 是 0），兩種算法都擋。

而在那兩個專案上，**11 組規則裡只有 4 組有候選**（`control-names`、`input-names`、
`list-names`、`item-names`），其餘 7 組是對 WPF 實查出來的、一條都沒跑。

### 為什麼不動

讓它們進分母 → 那兩個專案從 exit 3 變 exit 1 → 使用者把名稱那 47 筆修完 → **exit 0「通過」**。
而**七成的規則從頭到尾沒跑過**。那是假綠燈，比假紅燈壞得多，因為沒有人會來查（坑 98／99）。

這道門存在的理由就是擋「我只看到一部分，卻告訴你沒事」。純 WinUI 專案正是那個情形，
只是「一部分」從 0 變成了 4/11 —— 變多了，但還不是「答得了這個專案」。

⚠ **這不是「以後也不要動」。** 等 WinUI 把其餘那幾組也實查、接上去，這道門自然就該跟著改；
門檻在那時候才有意義。現在改等於拿一個還沒發生的覆蓋率去發通過證明。

### 真正壞掉的是那句話，已經修好

以前這兩種完全不同的情形**共用同一句**「都不是 WPF……結果不可信」：

```
純 Avalonia  219 個 XAML 檔都不是 WPF，結果不可信
純 WinUI      19 個 XAML 檔都不是 WPF（其中 19 個只查了名稱），結果不可信
```

第二句在一個真的查了 19 個檔、報了 47 筆的專案上，看起來像什麼都沒查 —— 括號那段補救不了
句子的主幹。現在分開：

```
純 Avalonia  219 個 XAML 檔都不是 WPF，結果不可信
純 WinUI      19 個 XAML 檔全是 WinUI／UWP：名稱那 4 組真的跑過了，
              但其餘 7 組是對 WPF 實查出來的、一條都沒跑，結果不可信
混用          592 個 XAML 檔只有 0.5% 是 WPF（其中 4 個只查了名稱），結果不可信
```

三句話、三種下一步。這是憲法第 2 條那條線，跟第六輪範本零件那句錯的理由同一類（坑 112）。

⚠ 那句話裡的「4 組跑了、7 組沒跑」是從 `WinUiNameRule.Reports` 算的，不是寫死的 ——
規則哪天多認一組，數字會跟著動。**有測試釘住 `CheckOf` 的回傳值全在那個集合裡**，
因為假的數字跟真的數字長得一模一樣。

### 判定一個字都沒改

60 個語料專案重跑，**退出碼與 finding 筆數沒有任何一個變**。這一輪只動訊息。

### ⚠⚠ 第十二輪之後改了：WinUI 的檔算進分母（2026-12-17，使用者定的）

上面「為什麼不動」的理由是**七成的規則從頭到尾沒跑過**。第十二輪把最後兩組接上之後十一組都跑，那個理由不成立了 ——
留著這道門，它就變成一個看檔案種類、不看分析了什麼的門。

**改法**：`Trust.Why` 的分母改成「這支工具**真的分析的檔**」，跟 XamlFit 的 `AnalysedShare` 同一條
（XamlFit 不分析 WinUI，所以 WinUI 在那邊照舊是外來檔 —— 兩支站在同一個位子，是同一條原則，不是同一個數字）。
⚠ **只在每一組都跑的時候算進去**（`winUiAnalysed = didNotRun == 0`）。哪天拿掉一組，純 WinUI 的專案會自己退回 exit 3、
印回「N 組跑了、M 組沒跑」—— 所以 `WinUiRules.Ran` 現在**就是**這道門的開關。

**假綠燈那個疑慮由可解析率那道門接**，而這是量過的：

| 專案 | 可解析率 | 語料（`--min-coverage 0`） | 預設（60%） |
|---|---|---|---|
| autodarkmode | 53.8% | exit 3 → **1** | **3**：「resolution 53.8% is below --min-coverage 60%」 |
| stylophone | 50.0% | exit 3 → **1** | **3**：「resolution 50.0% is below --min-coverage 60%」 |

用預設值的人拿到的還是 exit 3，**但理由從「這是 WinUI」換成「一半判不出來」**—— 後者是真的、指得到該補哪裡。
其餘 53 個專案一個數字都沒變（finding、計數器、理由全部相同）；avalonia 的那句變成
「only 1.2% of the 592 XAML file(s) is WPF or WinUI/UWP」（它的 WinUIEmbedSample 那幾個檔算進去了）。

順手改掉的兩句假話：console 的「names only: N WinUI/UWP file(s) — the other checks are measured on WPF」
（第十二輪之後就不對了）換成「checked with WinUI's own measurements」；「（其中 N 個只查了名稱）」那段在每一組都跑時不印。
⚠ JSON 的 `namesOnlyFiles` 欄位名**照舊**：那是消費端看得到的介面，名字是歷史。

⚠ 變異驗過五個，四個紅；沒紅的是 `notAnalysed` 的退路（有一組不跑時用舊分母）—— 現在每一組都跑，那條路走不到，
跟 `WinUiNameRule` 那張「沒量過的型別」安全網同一類。**不要因此拿掉它**：它就是上面那句「自己退回」。

## 範本零件與 `AccessibilityView`（2026-12-17 第六輪量過）

WinUI 最後一塊沒量的。第五輪結束時 `ControlTemplate` 裡的元素一律 `Blocked`，理由寫
「名稱從套用範本的元素來（沒量過）」—— 括號裡那四個字就是這一輪要拿掉的。語料上這道門擋住 30 處。

### 量到的：那句話四種情形裡錯三種

| 探針 | XAML | UIA 回報的名稱 |
|---|---|---|
| `P_TplPartBare` | 裸零件，什麼都沒設 | **空的** |
| `P_TplPartUnderNamedHost` | 宿主明寫 `AutomationProperties.Name` | **空的** |
| `P_TplPartBarePresenter` | 內容是光禿的 `<ContentPresenter />` | **空的** |
| `P_TplPartBound` | `Content="{TemplateBinding Content}"` | 宿主的內容 |
| `P_TplPartLiteral` | 零件自己寫死的字 | 零件自己的字 |
| `P_TplPartNamed` | 零件明寫 `AutomationProperties.Name` | 零件明寫的名稱 |

所以**「名稱從宿主流進來」只有最後那種成立**（坑 112）。宿主自己的名稱不會流下去，
光禿的 `ContentPresenter` 也不會把宿主的內容帶進來 —— 第一版把「有 `ContentPresenter` 子元素」
當成擋得有理由，那會擋掉一個真問題。

### 量到的第二件事：框架會在程式碼裡替自己的零件命名

凍結檔多了 `part|` 這一種列，因為判定層靠它：

```
part|NavigationViewBackButton|上一步
part|TogglePaneButton|關閉導覽
part|CloseButton|關閉索引標籤
part|AddButton|新增新的索引標籤
```

這些零件在 XAML 裡一個名稱相關的屬性都沒有，名稱只可能是 WinUI 的程式碼給的，
**而那段程式碼不在被稽核的專案裡**。專案抄了系統範本再改（powertoys 的
`CustomNavigationViewStyle.xaml` 就是），零件名稱照抄，於是那支系統控制項照樣會替它命名。
報這種零件沒有名稱就是假紅燈。

### 判定層：四道門，其餘照判

1. **範本的 `TargetType` 是框架的控制項** → 擋著（上面那四列就是證據）。
   ⚠ 判斷方式是**把前綴解析成命名空間**，不是「我認不認得這個型別」，也不是「有沒有前綴」——
   這兩種寫法各錯一次，都是語料抓到的（坑 113）。
2. **內容走 `TemplateBinding` 從宿主進來** → 擋著（宿主那格有沒有東西這支看不到）。
   `Content="{TemplateBinding X}"` 與帶 `TemplateBinding` 的 `<ContentPresenter>` 子元素兩種寫法都認。
3. **`PART_` 開頭** → 擋著（控制項會拿這個名字 `GetTemplateChild`）。跟 WPF 那一支同一句話。
4. **專案自己的程式碼替它命名**（既有的 `Project.CodeNames`）→ 放過。

其餘照判 —— 量到裸零件就是沒有名稱。

### 順手撞到的：`AccessibilityView="Raw"`

語料上三筆候選都帶這個屬性，而**這支工具以前完全不認得它**。量到的是元素
整個不在 `FindAll` 走的那棵樹上（`peer|P_RawButton|absent`，而一模一樣沒設它的
`P_NotRaw` 在、名稱是空的）。那棵正是螢幕閱讀器走的 control view，所以這不是
「讀不到」而是「它不在」—— 不在樹上的元素沒有名稱可言（坑 114）。

⚠ **「把可互動的控制項藏起來」查過了，結論是：不要寫那條規則（2026-12-17）。**
上面原本寫 powertoys 那個 `<ListView>`「很可能是個真問題」—— **那句話是錯的，我當時沒有
看它周圍的標記**。全語料 189 處 `AccessibilityView="Raw"` 逐處看過之後：

| 標在什麼上 | 處數 | 是不是問題 |
|---|---:|---|
| 裝飾與容器（`FontIcon`、`TextBlock`、`Grid`、`Image`…） | 175 | 不是。藏裝飾正是這個屬性的用途 |
| 可互動控制項，但在 `ControlTemplate` 裡 | 12 | 不是。零件被藏起來、語意由外面那個控制項負責 |
| 可互動控制項，直接寫在畫面上 | **2** | **也不是，見下面** |

那 2 處都在 powertoys 的 `Controls/ContextMenu.xaml`（`ListView` 224、`TextBox` 250），
而它們正上方就是這個：

```xml
<TextBlock x:Name="NarratorAnnouncer" Width="0" Height="0"
           AutomationProperties.AccessibilityView="Content"
           AutomationProperties.LiveSetting="Assertive" />
```

`ContextMenu.xaml.cs:321` 的 `RaiseNarratorNotification` 真的拿它
`RaiseNotificationEvent` —— **powertoys 是刻意自己接管朗讀**，把清單與輸入框移出樹、
改用即時區域主動播報。那是比平均更有無障礙意識的寫法，不是 bug。

**所以這條規則能站的語料是 0 處。** 寫下去就是一條只會誤報的規則 ——
而且會剛好對著整個語料裡最用心處理無障礙的那個地方開火（憲法第 4 條：
永遠開火的閘門會被關掉；XamlFit 的坑 158 也是同一件事：路線圖上的規則要先有語料
證明它卡住了）。

⚠ **這不是「以後也不要寫」**：哪天語料裡出現「可互動、直接寫在畫面上、而且附近沒有任何
即時區域或替代朗讀機制」的位置，再回來看。判斷條件就是上面那張表加這個但書。
### 這一輪在語料上的淨效果：少一筆假紅燈

30 處全部還是擋著或放過，**一筆都沒有變成 finding**。唯一的數字變化是 powertoys
325 → 324（上面那個 `Raw` 的 `<ListView>`）。

聽起來像白做，但換掉的是**理由**：原本 30 處共用一句錯的話，現在分成四種各自成立的話。
照舊那句去補救的人會去找「宿主為什麼沒把名稱傳下來」，而正確答案是「它從來不會傳」。

## target-size 接上 WinUI（2026-12-17 第八輪）

名稱那四組之後第五組。卡點跟前面幾輪一樣是**沒量過**，但量的東西換了一件事：
名稱那張表回答「名稱從哪裡來」，這一輪回答**「明寫的 Width／Height 會不會被主題撞大」**。

### 為什麼 WPF 那支規則不能直接套過來

| 預設樣式 | WinUI 的最小尺寸 | WPF |
|---|---|---|
| CheckBox | **120 × 32** | 無 |
| RadioButton | **120 ×（高沒有）** | 無 |
| TextBox | **64 × 32** | 無 |
| Button／ToggleButton／RepeatButton／PasswordBox／ComboBox | 無 | 無 |

`<CheckBox Width="20"/>` 在 WPF 上真的是 20 寬、該報；在 WinUI 上排出來是 **120** 寬，
照 XAML 寫的數字報就是**假紅燈**，而且剛好只打在那三種上。

⚠ **讀 SDK 的 `generic.xaml` 算證據，但不夠。** 那份裡有 `ComboBoxThemeMinWidth`（64）與
`ComboBoxMinHeight`（32）兩個常數 —— 看名字會以為 ComboBox 有下限，**量到的是明寫的 20 贏**
（那兩個常數用在別處，樣式沒拿它們當 Setter）。`PasswordBox` 同理：直覺會抄 TextBox 的 64×32，
量到的是 20×20。**那兩格是整張表最容易抄錯的，所以它們各有一行測試釘著。**

### 15 支探針（`facts/winui-names.txt` 的 `size|` 那幾列）

八支明寫 `Width="20" Height="20"`、四支什麼都不設（平台預設）、兩支擺在 10 寬的 Grid 格子裡、
一支另外寫 `MinWidth`／`MinHeight`（優先序，見下面）。

```
P_SzButton        20x20     明寫的贏
P_SzToggleButton  20x20     明寫的贏
P_SzRepeatButton  20x20     明寫的贏
P_SzPasswordBox   20x20     明寫的贏   ⚠ 跟 TextBox 不一樣
P_SzComboBox      20x20     明寫的贏   ⚠ 雖然主題裡有那兩個常數
P_SzCheckBox      120x32    兩個方向都被蓋掉
P_SzRadioButton   120x20    ⚠ 只有寬被蓋掉
P_SzTextBox       64x32     兩個方向都被蓋掉
P_SzGridCheckBox  120x32    ⚠ 10 寬的格子卡不住下限
P_SzGridButton    20x20     對照組：格子也卡不住明寫的 20
```

⚠⚠ **尺寸要從 App 裡面讀，不能從 UIA 讀。** 第一版拿 UIA 的 `BoundingRectangle` 量，
12 支裡 **10 支回 `offscreen`** —— 這支 oracle 的視窗**刻意開在螢幕外**（y = −3953），
而畫面外的元素 UIA 回報的矩形是空的（`IsOffscreen=True`、w/h 是 `-Infinity`）。
**兩個 ComboBox 剛好讀得到**，所以第一眼看起來像「只有這兩種量得出來」——
那個誤讀比全部失敗還危險。現在是 `MainWindow.xaml.cs` 的 `SzHost.Loaded` 讀
`ActualWidth`／`ActualHeight`（版面排完的結果、本來就是 DIP、不管視窗在哪裡）寫進
`%TEMP%\winuioracle-sizes.txt`，腳本開窗前先刪掉它 ——
**檔案不在 = 那一段沒跑到**，不是「沒有探針」（坑 98 的形狀）。

⚠ 第一個假設（「探針被擠到看不見的地方」）也是錯的：把它們搬到最前面、面板改橫的，
**10 支照樣 offscreen**。是印出原始值（`w=-Infinity x=Infinity y=-3953`）才找到真正的原因。

### 判定層：下限只抬高「已經有」的那個數字

`SizeRule` 加一個 `winUi` 旗標（不寫第二份 —— 181 行裡真正跟框架有關的只有型別名的來源與這個下限）。

| 改動 | 為什麼 |
|---|---|
| 型別從 `e.Name.LocalName` 讀，不走 `Project.BaseOf` | 那條走的是 WPF 的類別階層 |
| `Bound` 最後套下限 | — |
| ~~`AtLeast` 的下限到位就直接回 true~~ | ~~格子卡不住它~~ —— ⚠ **2026-12-24 推翻**，見「格子會不會裁掉點得到的範圍」 |

⚠⚠ ~~**下限要擺在 `Slot` 之後。**~~ **這一段是錯的（2026-12-24 量過，見「格子會不會裁掉點得到的範圍」）。**
當時量的是 `ActualWidth`：`P_SzGridCheckBox` 排出來確實是 120×32，但 10 寬的格子**把超出去的那一段裁掉**，
沿寬度只有 10 個點點得到。所以順序是**先套下限、再套格子**，這種位置算回 10 才是對的；原本的寫法是假綠燈。

⚠⚠ **沒設大小的仍然不是候選。** 下限是「有寫大小的時候把它撐上去」，不是「沒寫就當 120」——
填進去的話每一個光禿的 CheckBox 都會變成候選，而「沒設 = 平台預設」正是 WCAG 2.5.8 的例外，
也是這條規則的全部前提。`An_unset_size_is_still_not_a_candidate` 守著。

⚠ ~~**順手量到、刻意沒拿來改 `Slot` 的一件事**~~：同一個格子裡 `Width="20"` 的 Button 排出來**也是 20**（`ActualWidth`），
當時據此說「格子卡不住明寫的大小」。**那句話也是錯的**：排出來 20、點得到的只有 10。`Slot` 對 WinUI 本來就對，
錯的是讓下限越過它。

### ⚠⚠ 專案自己寫了 `MinWidth` 就沒有下限，而漏掉這一道是**假綠燈**

量到的：`<CheckBox Width="20" Height="20" MinWidth="32" MinHeight="26"/>` 排出來是 **32×26**，
不是 120×32（`size|P_SzMinCheckBox`）。**本地值贏過樣式 Setter**，而主題的最小尺寸
就是預設樣式的一個 Setter。

⚠ **錯的方向是假綠燈**：無條件套下限的話，`<CheckBox Width="20" MinWidth="16"/>`
會被算成 120 寬然後 **Pass** —— 實際排出來是 20，該進候選的反而拿到通過證明。

⚠ **這個錯語料抓不到，而且差一點就混過去了。** 全語料唯一寫 `MinWidth` 的
是 nugetpe 的 `TreeViewItem.xaml:124`（`MinWidth="32"`），32 ≥ 24，**兩種算法都 Pass** ——
退出碼、finding 數、每一項計數器全部一樣。是插探針印出「下限算出來的」跟「原值」
兩欄並排才看到 `floor=120x|raw=32x` 這一行對不起來。
**語料全綠不是證據，兩個數字並排才是。**

### 那一輪探針印出來的全部候選（74 筆，`PROBE|<型別>|floor=|raw=`）

| 位置 | 原值 | 套下限之後 |
|---|---|---|
| nugetpe `TreeViewItem.xaml:124` | CheckBox 32 寬 | 120（**而且是錯的**，見上面） |
| powertoys `ExplorerItem.xaml:40` | CheckBox 28 寬 | 120（這一筆沒寫 MinWidth，對的） |
| stylophone `LibraryPage.xaml:20` | TextBox 高 30 | 32（對的） |
| 其餘 71 筆 | 28～480 | 一模一樣（下限沒碰到） |

⚠ 語料上**最小的真實目標是 28**，所以下限一筆假紅燈都沒擋到 ——
它擋的是量得出來、語料剛好沒有的那一種。`<CheckBox Width="20"/>` 在 WinUI 上是 120 寬
是量到的事實，照 XAML 的 20 報就是一句假話，只是在等一份有那種寫法的專案。

⚠ **還有一筆值得看**：powertoys `SelectorControl.xaml:31` 的 `<RepeatButton Width="0">`
—— 寬度真的是 **0**，而且 RepeatButton 沒有下限。它沒有變成 finding，因為它在
`ControlTemplate` 裡（`NotJudged`「a template part」），那是對的：
那是 ScrollBar 範本裡的大段減量區，不是使用者按得到的目標。

### ⚠ 量到的最小值全部 ≥ 24，所以後果不是「門檻變嚴」

是**有幾種永遠不可能太小**：CheckBox 與 TextBox 兩個方向都保證 ≥24、RadioButton 的寬保證 ≥120
（高還是可能太小）。`Every_measured_minimum_is_at_least_the_wcag_target` 把這個推論釘在真值上 ——
哪天 WinUI 把某個最小值調到 24 以下，「CheckBox 不可能太小」這句話就不成立，而規則與這份文件都在講那句話。

### ⚠ RadioButton 那個不對稱走進判定的樣子，我兩格都寫錯過

規則只沿著**面板自己的軸**報（`size = horizontal ? w : h`），因為 WCAG 2.5.8 的間距例外
看的是「鄰居往哪個方向擠」：

```
橫著  寬 20 → 120（下限撐的）→ 沿軸那邊 ≥24 → 不報，但高 20 讓它進不了 Pass → NotJudged
直著  高 20（沒有下限）→ 沿軸那邊 <24 → 鄰居貼著 → small-target
```

**同一份標記在 WPF 上兩格都是 small-target**，而那正是這一輪在擋的那一批假紅燈 ——
所以那條測試旁邊有一條 WPF 的對照組（`The_same_markup_really_does_report_twice_on_wpf`）。
沒有它，上面那個 `NotJudged` 看起來只像規則判不出來。

### 那句「N 組跑了、M 組沒跑」從 4／7 變 5／6

`WinUiNameRule.Reports` 換成 `WinUiRules.Ran`（名稱四組 ＋ target-size），**而且句子也要改**：
原本寫「**名稱**那 4 組真的跑過了」，target-size 不是名稱那一組，照原句印就會說成
「名稱那 5 組」。現在是「量過 WinUI 的那 5 組」。

⚠ **那道 exit 3 的門還是不動。** 分母 2026-12-17 量過、決定是不動，理由在上面那節：
名稱四組修完就發「通過」而其餘規則一條沒跑，是假綠燈（坑 98／99）。
**不要為了讓那道門不開火而往 `WinUiRules.Ran` 加東西** —— 這個清單變長只會讓那句話更準確。

### 變異驗過（五個，三個程式碼、兩個腳本）

| 變異 | 抓到的 |
|---|---|
| 拿掉 `Bound` 裡套下限那一行 | 4 條 |
| 拿掉 `Floor` 裡「專案自己寫了 MinWidth 就不套」那一道 | 2 條 |
| `PasswordBox` 抄成跟 `TextBox` 一樣（64, 32） | 2 條 |
| 拿掉 `AtLeast` 裡「下限到位就贏」那兩行 | 1 條 |
| 弄壞一列凍結的尺寸 | `read-names.ps1` exit 1，逐列指出來 |
| 把 `size|*` 從比對過濾器拿掉 | **不是靜音，是永遠紅**（見下面） |

⚠ 最後那個我原本以為是「漂移被靜靜忽略」（坑 98 的形狀），**量出來是相反的**：
凍結的 size 列不再被載入，於是 14 列全部變成「measured only」、每一次都紅。
方向不同但結論一樣 —— **一個永遠開火的閘門會被關掉**（憲法第 4 條），所以新的列種類
還是得加進那個過濾器。理由已經照量到的改寫在腳本的註解裡。

## 鍵盤三組接上 WinUI（2026-12-17 第九輪）

mouse（只能用滑鼠）、tab-order（Tab 到不了）、silent-stops（停到了卻沒聲音）。規則在
`Rules/WinUiKeyboardRule.cs`，**不是把 WPF 那三支套過來** —— 那三支的前提（誰預設停得到 Tab、
Enter 會不會觸發點擊、誰在 UIA 樹上）全是對 WPF 量的，而 WinUI 有兩條答案相反。
跑完之後 `WinUiRules.Ran` 是 8 組，那句話變成「8 組跑了、3 組沒跑」；**那道 exit 3 的門照舊不動**
（還有焦點、名稱一樣、名稱含畫面的字三組沒跑）。

### 怎麼量的

`MainWindow.xaml.cs` 的 `RunKeysAsync`：App **自己**從 `KbStart` 用 `keybd_event` 真的按 Tab，
記下焦點落在哪（`tab|NN|id`）；再把焦點放到掛了滑鼠處理器的探針上按 Enter 與空白鍵，數處理器跑了幾次
（`act|id|enter|tapped=|pointer=|click=`）。
- **每一下之前都確認自己是前景視窗**，不是就寫 `keys|notForeground`、腳本 exit 2 ——
  按鍵落到別人的視窗，量到的會是「什麼都停不到」。
- **正向對照**是同一輪的 Button：Enter 與空白鍵都要讓 Click 計到 1，不然腳本 exit 2（坑 2：沒有正向對照的量測不能用）。
- 腳本先做完 UIA 那一趟，才寫 `%TEMP%\winuioracle-keys-go.txt` 讓 App 開始按鍵 ——
  焦點移動會捲動，而捲動會改變清單裡哪些項目被實體化。
- `RunKeysAsync` 丟例外的話寫 `keys|error|…`，腳本照實印出來（`async void` 裡的例外只會讓 App 消失，看起來像「沒寫檔」）。

### 量到的（`facts/winui-names.txt` 的 `tab|`／`act|` 列）

| | WinUI | WPF |
|---|---|---|
| `UserControl` 預設停得到 Tab 嗎 | **不會**；明寫 `IsTabStop="True"` 才停 | 會 |
| `ContentControl` 寫了 `AutomationProperties.Name` | **進 UIA 樹**（量到 `Group`） | 不進（SilentRule 訊息裡那句 "is not used"） |
| 停到 `ContentControl`／`UserControl`／自訂 `Control` 按 Enter、空白鍵 | `Tapped`／`PointerPressed` 都不跑 | — |
| `IsTabStop="False"` | 十種量過都真的跳過 | — |
| 存取鍵（Alt 再按字母）、`KeyboardAccelerator` | 不進 Tab 也按得下去 | — |
| `TextBlock` 加 `IsTextSelectionEnabled` | 照樣停不到 | — |

⚠⚠ **包著真的控制項的 `ContentControl` 自己還是多一個停留點，排在裡面的控制項前面，而且不在 UIA 樹上。**
語料上的 `ContentControl` 幾乎都不是「內容是一段字」：powertoys AdvancedPastePage 是**沒有 Content、
只有 ContentTemplate**（範本裡是 ToggleSwitch），livecharts2 是空的、等程式碼塞頁面進去。第一批探針只有
「一段字」那種，**照語料的形狀補了四支**（`P_KbCc*`）才敢說那 8 筆是真的：`tab|11|P_KbCcTemplate`、
`tab|12|in:P_KbCcTemplate:Button`。

### 語料：＋27 筆，每一筆都開過原始檔

livecharts2 +4、nugetpe +4、powertoys +17（silent-tab-stop）、autodarkmode +2（mouse-only：一個彩蛋 logo、
一個捐款圖的愛心特效 —— 跟 WPF 那支會對同樣寫法報的一樣）。**退出碼一個都沒變。**
⚠ 第一版是 +32，**有 5 筆是假紅燈**，四種機制，每一種都補了測試：

| 語料上的那一筆 | 漏掉的門 |
|---|---|
| powertoys `TransientSurface` | 隱含樣式只寫 `BasedOn`，`IsTabStop=False` 在具名的那一份 |
| powertoys `IconBox` | 建構式裡 `IsTabStop = false`（`Project.Code.TouchesFocus`） |
| powertoys `IsEnabledTextBlock`、`KeyCharPresenter` | 同 TransientSurface 那一種 |
| powertoys ShortcutGuide「點外面就關閉」的 Grid | 包著**專案自己的**控制項（Esc 在 code-behind 處理）；第一版只認框架型別 |

⚠ **WinUI 的檔不進 `Project.Styles`**（那張索引是 WPF 的），所以這支規則自己掃 WinUI 檔裡的
`Style`，只回答「有沒有設 IsTabStop、設成什麼」：具名樣式找不到 → `NotJudged`「its style is outside the project」；
隱含樣式跟著 `BasedOn` 走；**只認樣式自己的 Setter**（範本裡 VisualState 的 Setter 不算 —— 變異驗過會紅）。

⚠ 剩下的 27 筆裡最值得記的一筆：powertoys Peek 的 `FocusSink`（0×0、`AccessibilityView="Raw"`、
`IsTabStop="True"`，程式碼裡沒有任何地方用到它）。它真的會吃一下 Tab、什麼都不念，所以報它是對的 ——
但那多半是「讓視窗開起來時焦點不要落在第一顆按鈕上」的技巧。修法是另一件事，不是這支工具該判的。

⚠ nugetpe 與 livecharts2 有幾筆在 **Uno** 專案裡。Uno 的 Windows 版本就是 WinUI 3，所以量測適用那一個平台；
Uno 自己在其他平台上的實作沒量過。

### 變異驗過（十一個）

UserControl 改成預設停得到、拿掉「寫了 Name 就進樹」、BasedOn 不跟、類別程式碼動焦點不看、
專案自己的控制項不算容器內容、存取鍵不算鍵盤入口（mouse 與 tab-order 各一）、mouse-only 與 silent 不去重、
樣式 Setter 改回 `Descendants`、UserControl 不必明寫 True 就停 —— 每一個都至少紅 1 條。
README 那句「哪幾組不跑」把 tab order 塞回去，`The_readme_names_exactly_the_groups_that_do_not_run_on_winui` 紅。

## 焦點看得見接上 WinUI（2026-12-17 第十輪）

規則在 `Rules/WinUiFocusRule.cs`，樣式那一段跟鍵盤規則共用 `Rules/WinUiStyles.cs`（第九輪原本寫在
`WinUiKeyboardRule` 裡、只認 `IsTabStop`，這一輪抽出來改成任何屬性都問得了，並回「是哪一行設的」）。
跑完之後 `WinUiRules.Ran` 是 9 組，那句話變成「9 組跑了、2 組沒跑」；**那道 exit 3 的門照舊不動**
（名稱一樣、名稱含畫面的字還沒跑）。

### 怎麼量的

`MainWindow.xaml.cs` 的 `RunFocusAsync`（接在 `RunKeysAsync` 後面，同一個「解鎖、前景」的條件）：
每一支 `P_Fc*` 探針包在自己的 `Border Padding="10"` 裡，焦點放在 `FcNeutral` 拍一張那一格（RenderTargetBitmap），
`Focus(FocusState.Keyboard)` 之後再拍一張，數有幾個像素任一色版差超過 24。
- 腳本把數字收成類別：`0` → `none`、`1～49` → `trace`、`≥100` → `visible`，中間的照原數字印（`faint=N`），
  會變成漂移而不是被歸到某一邊。**凍的是類別不是數字**：數字跟著 DPI 與字型渲染動，類別不會。
- **正向對照**：`P_FcButton`（預設按鈕）要是 `visible`，不然腳本 exit 2（坑 2）。
- `WINUIORACLE_DUMP=<資料夾>` 會把每一張拍到的圖存成 BMP —— 這一輪的兩個錯都是看圖才找到的（坑 132）。

### 量到的（`facts/winui-names.txt` 的 `focus|` 列，44 支）

| | 結果 |
|---|---|
| 預設的 Button、CheckBox、ComboBox、TextBox、Slider、ToggleSwitch、HyperlinkButton、RadioButton | 看得見 |
| **換掉範本**（`Template=`、具名樣式換範本、隱含樣式換範本） | **看得見** ⚠ 跟 WPF 的直覺相反 |
| `UseSystemFocusVisuals="False"`（本地或樣式）：Button、CheckBox、Slider、ToggleSwitch、RadioButton、HyperlinkButton、RepeatButton、AppBarButton | 看不見（一個像素都不變） |
| `UseSystemFocusVisuals="False"`：TextBox、PasswordBox、ComboBox | 看得見（自己的框線會變） |
| 外圈 `FocusVisualPrimaryBrush` 透明／`FocusVisualPrimaryThickness="0"`（深淺兩種主題） | 看不見；ToggleSwitch 是 `trace`（8 個像素） |
| **只動內圈**（Secondary 透明或 0），深淺兩種主題 | **看得見** |
| `{StaticResource UseSystemFocusVisuals}` | 看得見（系統主題裡是 True） |
| ⚠ `{ThemeResource IsApplicationFocusVisualKindReveal}`（Button、CheckBox） | **看不見**（系統主題裡是 False） |
| 自己的 Control、UserControl、ContentControl（預設） | 看不見；有 Focused 狀態但沒程式碼切也看不見；明寫 `UseSystemFocusVisuals="True"` 才看得見 |

### 判定層：只判有人寫了「關掉」的

| 情形 | 結果 |
|---|---|
| 三個開關都沒人寫，或只有 `UseSystemFocusVisuals` 是 True（字面或系統資源） | **不是候選**（坑 134） |
| `mc:Ignorable` 的前綴 | 不在（這個平台上沒有那個元素） |
| 範本零件 | NotJudged |
| `IsTabStop="False"`、`IsEnabled="False"` | NotJudged |
| ContentControl／UserControl／自己的 Control | NotJudged：預設就沒有焦點框，關掉沒有差別；停到了不念的那一半是 silent-stops 的事 |
| 任何一個開關讀不出來（綁定、專案自己定義的資源） | Blocked |
| `UseSystemFocusVisuals="False"`，型別在 `FocusOwnLook` | Pass |
| 同上，型別在 `FocusOffHides` | 看不見 → 下面三道門 |
| 外圈透明或 0，型別在 `FocusRingMeasured` | 看不見 → 下面三道門 |
| 型別不在對應的表上 | Blocked「this kind has not been measured on WinUI」 |
| 看不見，但範本有 `Focused`／`PointerFocused` 狀態 | Blocked（框架會不會切過去沒量過） |
| 看不見，但有 `GotFocus`／`LostFocus` 處理器 | NotJudged |
| 看不見，但 code-behind 改了它的樣子 | Blocked |
| 其餘 | **focus-not-visible**，報在關掉它的那一行；樣式的話一份樣式只報一次 |

### 語料：0 筆 finding

候選只有 powertoys 17 個（原本 WPF 那半邊的 5 個 ＋ 6 個 TextBox 因為 Reveal 那一行而關掉、自己看得出焦點 → Pass；5 個範本零件；
Peek 的 `FocusSink` 那個 ContentControl → 不判），可解析率 32.2% → 32.6%。**全語料真的把焦點關掉、而型別自己又不畫焦點的，一處都沒有。**
⚠ 所以這條規則**沒有語料證明它卡住了什麼**（XamlFit 坑 158 那句話）。做它的理由不一樣：這一組原本在 WinUI 上
**根本不跑**，報告說「沒跑」；現在它跑了、說的每一句都有量測撐著，而它抓的那種寫法（為了好看把焦點框關掉）
量過是真的看不見。**別因為語料是 0 就把它當成白做、拿掉。**

### 變異驗過（十二個）

TextBox 那一類不放過、只寫 True 也算候選、系統資源不認、Focused 狀態不看、樣式每個元素都報一次、
`mc:Ignorable` 不跳過、ContentControl 也判、內圈也當成開關、`FocusOffHides` 少一種、Reveal 寫成 True、
code-behind 只在 WPF 的檔裡找、範本零件也判 —— 每一個都至少紅 1 條。

## `x:Uid`／`.resw` 接上 WinUI（2026-12-17 第十一輪）

上面那句「⛔ 第三項量不了」的卡點是 MrtCore 自己的 PRI 步驟要 VS 的 UWP 元件。**繞法是不靠它**：
`read-names.ps1` 建置完自己用 Windows SDK 的 `makepri.exe` 產 `resources.pri` 放在 exe 旁邊（同一支工具，不用裝 VS）。
⚠ 沒有 `resources.pri` 的話每一支 `x:Uid` 探針都會**安靜地**讀成「資源裡沒有」、視窗照樣開 ——
所以找不到 makepri 是 `Fail`，不是跳過（坑 98 的形狀）。

規則：`Analysis/Resw.cs`（找哪一份、哪一個值）＋ `Rules/WinUiUid.cs`（找不到的時候該擋還是照判）。
名稱、鍵盤（停到了卻沒聲音）兩支都走它。

### 量到的（`facts/winui-names.txt` 的 `P_Uid*`、`P_Ts*`）

| 寫法 | 量到的名稱 |
|---|---|
| `.resw` 給 `Content`，XAML 也寫了 | **`.resw` 的贏** |
| 鍵不在 `.resw` 裡 | 退回 XAML 寫的 |
| `AutomationProperties.Name` 完整寫法（`[using:Microsoft.UI.Xaml.Automation]`）與短寫法 | 兩種都算 |
| `/Other/Key` | 讀 `Other.resw` |
| 鍵的大小寫跟 `x:Uid` 不同 | 照樣找得到 |
| `.resw` 給空的 `AutomationProperties.Name` | 退回內容（跟 XAML 寫 `Name=""` 一樣） |
| `.resw` 給一個空白 | 名稱就是那個空白（跟 XAML 一樣） |
| `.resw` 給空的 `Content`，XAML 有字 | **空的**（`.resw` 的空字串也贏） |
| `.resw` 給 `ToolTipService.ToolTip` | 不是名稱（第四輪的結論照舊） |
| 按鈕裡面 `<TextBlock x:Uid=…/>`，字在 `.resw` | 那段字是名稱 |

### 找哪一份 `.resw`

- `.resw` 歸**往上最近的專案檔**（`.csproj`／`.vbproj`／`.vcxproj`），XAML 也一樣；不同專案的 `.resw` 互不相干。
- 語言從上一層資料夾名認（`en-US`、`zh-Hant`、`lang-en`…），而且要在專案資料夾**底下**；其餘當中性。
  取 en-US → en → 中性 → 其餘照字母。
- ⚠ **各語言對「有沒有名稱」意見不一就擋著**（某一份有 `AutomationProperties.Name`、另一份沒有）。
  只差 `ToolTip` 這種跟名稱無關的不擋。

### 判不出來的，各有各的理由（憲法第 2 條）

| 情形 | 理由 |
|---|---|
| 往上找不到專案檔 | 不知道是哪一份 `.resw` |
| 專案裡沒有 `.resw` | 名稱在這支讀不到的地方 |
| `/File/Key` 指的檔不在專案裡 | — |
| **鍵在自己專案找不到，卻在別的專案的 `.resw` 裡** | 多半是共用的資源，照「找不到就退回 XAML」判會是假紅燈 |
| 鍵的寫法讀不懂（`/a/b/c`、`a/b`、`/Resources/`） | — |

### ToggleSwitch：開關兩邊的字就是名稱（第一輪語料抓到的）

第一次跑語料 ToggleSwitch 一口氣 **+80 筆**。量到的是：沒有 Header 的 ToggleSwitch，
名稱是**目前顯示的那一邊**（關著 `OffContent`、開著 `OnContent`）；**框架預設的「開啟／關閉」不是名稱**
（`P_FcToggleSwitch`）。所以 `WinUi.StateContentNames` 只有 ToggleSwitch，規則照 `IsOn` 讀那一邊；
`IsOn` 是繫結而兩邊只寫一邊 → 擋著（執行時才知道顯示哪一邊）；兩邊都寫 → 讀關的那邊（兩邊都有字）。
⚠ `P_TsOnOnly`（只寫 `OnContent`、`IsOn` 沒寫）存在的理由是**變異**：沒有它，「關著改讀 OnContent」那個錯一條測試都不紅。

### PlaceholderText：表上原本只有 TextBox，量完是三種加一種

| 型別 | 預留字是名稱嗎 |
|---|---|
| TextBox、PasswordBox、RichEditBox | 是 |
| **AutoSuggestBox** | **是，但在裡面那一層** |
| ComboBox、NumberBox、CalendarDatePicker | 不是 |

⚠⚠ AutoSuggestBox 自己是一個 Group，Group 那一列的名稱是**空的**；鍵盤焦點落在它裡面的文字框，
那個文字框的名稱就是預留字。螢幕閱讀器念的是焦點那一個，所以它算有名稱。
腳本因此多了 `inner|<id>|<type>|<name>` 一種列（Group 型探針的第一個 Edit）。
**只看 Group 那一列的話，powertoys 7 個搜尋框全是假紅燈。**
⚠ `TextBox` 的 `Description` 不是名稱（`P_TsDescTextBox`）—— 那一筆 finding 是真的。

### 語料

| 專案 | 可解析率 | findings | 退出碼 |
|---|---|---|---|
| powertoys | 32.6% → **87.7%**（339 → 912／1040） | 341 → 335 | 1（不變） |
| autodarkmode | 54.7% → 53.8% | 49 → 48 | 3（不變） |
| stylophone | 51.9% → 50.0% | 33 → 32 | 3（不變） |

43 筆消失、36 筆新增，**每一筆都開過原始檔與 `.resw`**：
- 消失的：按鈕／勾選框裡面那段字從 `.resw` 來（imageresizer、OOBE 的「Learn more」…）、
  stylophone 的 `PasswordBox` 預留字、autodarkmode 那個 `IsOn` 綁定而只寫了 `OffContent` 的開關（現在擋著）。
- 新增的：ToggleSwitch ×17、只有 ToolTip 的按鈕 ×12、ComboBox ×3、TextBox ×1（只有 `Description`）、
  按鈕 ×1、圖示字元當名稱 ×1、HyperlinkButton ×1 —— 鍵在 `.resw` 裡**真的沒有**名稱那幾個屬性。
  ⚠ ToggleSwitch 那 17 個多半在 `SettingsCard` 裡，畫面上的字在卡片的 Header；但卡片的字不會變成開關的名稱，
  那是另一個元素（跟第五輪 DatePicker 那幾筆同一個形狀）。
- 可解析率下降的那兩個是**往誠實那邊**：原本判得出來的元素，現在知道它的名稱在 `.resw`、而 `IsOn` 是綁定的。

### 變異驗過（十六個）

`.resw` 與 XAML 優先序反過來、鍵分大小寫、前綴不拿掉、en-US 不優先、拿掉語言不一的門、拿掉「只在別的專案」、
沒有專案檔的 `.resw` 不收（坑 139）、外層專案贏、裡面那段字的 `x:Uid` 不看、關著改讀 OnContent、
不看開關兩邊、預留字只給 TextBox、AutoSuggestBox 不算、鍵盤不認 `.resw` 的名稱、`.resw` 的 ToolTip 不提、
沒有專案檔照樣猜 —— 每一個都至少紅 1 條。

## 名稱含畫面的字、名稱一樣接上 WinUI（2026-12-17 第十二輪）

最後兩組。規則在 `Rules/WinUiVisibleTextRule.cs` 與 `Rules/WinUiSameNameRule.cs`，**兩段字怎麼比跟 WPF 共用**
（`LabelRule.Covers`／`Normalize`／`WithoutParentheses`、`LongestLabel`、「至少兩個字母」那道門）——
那是語音操作與螢幕閱讀器的事，不是框架的事。不同的只有「兩段字從哪裡讀」。
跑完之後 `WinUiRules.Ran` 是 **11 組**，`Trust` 那句「N 組跑了、M 組沒跑」在 M=0 時改講機制本身
（WinUI 的檔不算進分析得到的那一份）。那道 exit 3 的門**在這一輪之後改了**（使用者定的），見「那道門的分母」那一節最後。

### 量到的（`facts/winui-names.txt` 的 `P_Vt*`，3 支）

| 探針 | 名稱 |
|---|---|
| `P_VtNameAndLabeled`（Name ＋ LabeledBy ＋ Content） | 明寫的名稱勝 —— **Name 贏過 LabeledBy** |
| `P_VtUidNameAndLabeled`（`.resw` 的 Name ＋ LabeledBy） | 資源給的名稱勝 —— `.resw` 的也贏 |
| `P_VtContentAndLabeled`（LabeledBy ＋ Content） | 被指的那段字 —— **LabeledBy 贏過內容** |

所以名稱規則那張順序表是量過的，而「只有 LabeledBy」的不比（被指元素的字這支不解析）。

### ⚠⚠ 跟 WPF 不一樣的一條：`.resw` 每一種語言各比一次

WPF 那支遇到資源就不比（坑 74：「好幾種語言的資源，看到的只是其中一份」）。**照抄那道門，這組在 WinUI 上等於沒跑**
—— 語料上的候選 12 個全部來自 `.resw`。WinUI 每一份 `.resw` 都讀得到（`Resw.Entry.Languages`），
所以那個理由不成立。做法：
- 名稱含畫面的字：**同一種語言裡**比名稱與畫面的字；任何一種對不上就報，多於一種語言時說是哪一份。
  拿英文名稱去比德文按鈕字會是假紅燈，所以絕不跨語言配對。
- 名稱一樣：每一種語言的名稱接起來當鍵，**每一種都同名**才落在同一組。
- 裡面那段字有自己的 `x:Uid`、又有好幾種語言的：不比（那段字只照挑中的那一份讀，配不成同一種語言的一對）。

### 其餘的門

| 門 | 為什麼 |
|---|---|
| 只看按鈕家族與輸入框（`CheckOf` 是 control-names／input-names） | 跟 WPF 那支同一個範圍 |
| 範本、`ContentTemplate` 換掉（本地或樣式）、樣式在專案外 | 畫面上那段字不一定是 Content |
| 程式碼會改 Content／Header／Label／Name | 比的是一直畫在那裡的字 |
| ⚠ **底線不拿掉** | WPF 的 AccessText 把 `_File` 畫成 File；WinUI 沒有這回事，畫面上就是 `_File` |
| 名稱一樣：會輪流出現的看 `VisualState` 的 `Setter Target="名字.屬性"`、動畫、code-behind | WinUI 沒有樣式觸發器 |
| 名稱一樣：`IsTabStop="False"` | 停不到就不會被念到（WPF 那支看 Focusable） |

### ⚠ 隱含樣式只算同一個專案（`WinUiStyles.Find(…, sameProject: true)`）

第一次跑語料只出 4 筆，**而且剛好是那 4 個見仁見智的**：PowerRename 自己的 `App.xaml` 有一份換掉範本的隱含 Button 樣式，
而 `Find` 不分專案，於是整個 powertoys 的 Button 都被當成「範本換了、不比」，EnvironmentVariables 那個真問題被藏掉。
⚠ 這是**漏報**的方向，語料不會紅、測試也不會紅 —— 是拿第十一輪之後的探針清單（`$S/probe.tsv`）對才看出「應該有的那一筆不在」。
**只給這兩支新規則開**：鍵盤與焦點兩支是用不分專案的版本凍過語料的，順手改會搬它們的基準，那是另一件事。

### 語料：powertoys +5 筆 `name-differs`，退出碼一個都沒變

| 位置 | 畫面 | 名稱 | 判斷 |
|---|---|---|---|
| EnvironmentVariablesMainPage.xaml:484 | Remove duplicates | Remove duplicate PATH entries | **真問題**（語音說「Remove duplicates」不一定對得上） |
| PowerRename MainWindow.xaml:594／602／610／618 | aa／AA／Aa／Aa Aa | Lowercase／Uppercase／Title case／Capitalize each word | 見仁見智：畫面是大小寫的樣本、不是字 |

⚠ 那 4 顆大小寫鈕**跟 WPF 那支會報的一樣**（`Case_samples_follow_the_same_gate_as_wpf` 用同一份標記跑 WPF 做對照）。
四支站在同一個位子：要放過它們就兩邊一起改那道「至少兩個字母」的門，不要只改 WinUI。warn 級，預設不改退出碼。
⚠ ImageResizerPage:47（畫面 Add new size、名稱 Add a new preset）**沒有報**：它寫了 `Style="{ThemeResource AccentButtonStyle}"`，
那是系統的樣式、不在專案裡，讀不準範本有沒有換。保守的方向。⚠ **第十三輪量過系統樣式之後接上了**，見下一節。
名稱一樣：**0 組**（讀得到 `.resw` 之後量的 0；做它的理由跟第十輪焦點那組一樣，這一組在 WinUI 上原本根本不跑）。

### 變異驗過（十八個）

比對永遠通過、只比第一種語言、不說是哪一份、裡面那段字的 `x:Uid` 不看、底線照 WPF 拿掉、code-behind 不看、
兩個字母那道門拿掉、樣式讀不準照比、樣式換範本不看、隱含樣式不分專案；名稱一樣只比第一種語言、空的 Name 也算名稱、
LabeledBy 照比、VisualState 不看、code-behind 不看、`IsTabStop` 不看、做的事一樣也報、GroupName 不分 —— 每一個都至少紅 1 條。
⚠ 一開始還有一個「本地的 Template 屬性不看」沒紅：`WinUiStyles.Find` 本來就先看本地值，那半句是多餘的，拿掉了。

## 系統樣式照量到的答（2026-12-17 第十三輪）

`Style="{ThemeResource AccentButtonStyle}"` 這種鍵專案裡沒有定義，是 WinUI 自己的 `generic.xaml` 給的。
以前 `WinUiStyles.Find` 一律回「樣式在專案外，讀不準」，於是名稱含畫面的字整個不比 ——
第十二輪那筆 ImageResizerPage:47 就是這樣漏掉的。語料上 WinUI 檔用到、會套在控制項上的系統樣式：
AccentButtonStyle 68 處，其餘每一種 1～3 處。

### 怎麼量的

`P_Sys*` 探針（`SysHost`）套上樣式，在 App **裡面**讀套完之後的實際值（跟 `SzHost` 同一個做法，寫進
`%TEMP%\winuioracle-sys.txt`，腳本先刪掉它，「檔案不在」= 那一段沒跑到），外加範本畫出來的每一段字
（視覺樹裡的 `TextBlock`）。焦點框另外用第十輪的像素量法量兩支（`P_FcAccent`、`P_FcDefaultStyle`）。

```
sys|P_SysAccent|tab=True|sfv=True|vis=Visible|ring=2,2,2,2|template=set|drawn=強調的按鈕
sys|P_SysAltClose|tab=True|sfv=True|vis=Visible|ring=2,2,2,2|template=set|drawn=U+E711
focus|P_FcAccent|visible
```

**六份全部一樣**：停得到 Tab、系統焦點框開著、看得見、外圈 2（全是預設值）；**範本換了，但畫出來的字就是 Content**。
`AlternateCloseButtonStyle`、`NavigationViewPaneSearchButtonStyle` 自己在 Setter 裡給了 Content（圖示字元）。

### 判定層

`WinUi.SystemStyles`（六份，各記型別與樣式自己給的 Content）＋ `WinUiStyles.FromSystem`：

| 問什麼 | 答 |
|---|---|
| `Template` | `WinUi.SystemTemplate`（換了，但畫的是 Content）—— 名稱含畫面的字**照比** |
| `Content` | 樣式自己給的那個（多半是沒有） |
| `WinUi.SystemStyleDefaults` 裡的屬性（IsTabStop、UseSystemFocusVisuals、Visibility、焦點框兩格、ContentTemplate） | 沒設（量到是預設值） |
| **其餘任何屬性** | **讀不準** —— 沒量過不能變成「沒設」（`Foreground` 那些這幾份真的改了） |
| 不在表上的鍵、型別對不上 | 讀不準（跟以前一樣） |

`Chain` 走 `BasedOn` 走到專案外的鍵時，以前一律「到此為止」（當成沒人設）；現在**表上的鍵**照上面那張答（型別用專案那份樣式的 `TargetType`），
不在表上的照舊到此為止 —— 那一段動了會搬鍵盤與焦點兩支凍過的語料，不是這一輪的事。

### ⚠ 量不了的那一份

`TabViewCloseButtonStyle` 放在 TabView 外面，視窗一開就以 0xC000027B 結束（它用的 ThemeResource 只在 TabView 自己的資源裡）。
語料上用到它的都在 TabViewItem 的範本裡（範本零件那幾道門管），所以不進表。是**一支一支拿掉探針重跑**才找到是它（坑 142）。
⚠ 量的是 WindowsAppSDK 1.7 的 WinUI 3。UWP（Windows.UI.Xaml 或 WinUI 2）的同名樣式沒量過 —— 跟 Uno 那個但書同一類。

### 語料：powertoys +1 筆，就是那一筆

`name-differs` 候選 6 → 10、通過 1 → 4、finding 5 → 6：多出來的 finding 就是 ImageResizerPage:47
（畫面 Add new size、名稱 Add a new preset），另外 3 顆 AccentButtonStyle 的按鈕比了、名稱含畫面的字、通過。
**其餘 54 個專案、其餘每一組的計數器與理由一個都沒變**（鍵盤、焦點那兩支本來就不會碰到這幾份樣式改過的屬性）。

### 變異驗過（七個）

拿掉「系統範本照比」、拿掉型別比對、沒量過的屬性當成沒設、找不到就不查表、`BasedOn` 那一格讀不準不回、
表上的 Content 改掉、表上少一份 —— 每一個都至少紅 1 條。

## ModernWpf 接上（2026-12-17）

powertoys 那 7 處「不認得的控制項」查完之後，3 處是 ModernWpf（見上面那段更正）。語料上 ModernWpf 不只那 3 處，
bililive、modernflyouts、modernwpf 自己都用，`data/known-controls.json` 原本沒有它。

### 怎麼量的

跟 WPF-UI、MahApps 同一套：`prototype/UiaOracle` 加 `ModernWpfUI` 0.9.6（MIT）、`Host.Ns` 加 `xmlns:mw`、`Parts.Themes` 加
`modernwpf`（`ThemeResources` ＋ `XamlControlsResources`），案例在 `facts/themes.txt` 的 `modernwpf` 那一組。
新增 `uiaoracle check-themes`：只跑佈景那一組並把每一案的判定印出來（`check-names` 只印總數）。**0 WRONG。**

| 量到的 | 怎麼接 |
|---|---|
| `HyperlinkButton`、`DropDownButton`、`SplitButton` 看 Content | 照 Button |
| ⚠ `AppBarButton`、`AppBarToggleButton` **的 `Label` 不是名稱**，在 `CommandBar` 裡也不是（量到空的）—— 跟 WinUI 相反 | 照 Button／ToggleButton |
| `ToggleSwitch`：有 Header 是「Header 目前那一邊」（"Dark Off"），沒有是目前那一邊（關著 OffContent、`IsOn="True"` 是 OnContent），兩邊都沒寫是它自己的 "Off" | 新的 `Wpf.StateToggle`／`NameSource.StateContent`（`NameResolver.StateName`） |
| `GridView`、`ListView` 容器要自己的名稱；`GridViewItem`、`ListViewItem` 看 Content | 照 ListView／ListViewItem |
| `SimpleStackPanel`、圖示（`FontIcon`、`SymbolIcon`、`PathIcon`）不給名稱 | 照 StackPanel／Image |
| `NumberBox`：Header 是名稱、PlaceholderText 不是 | 新的 `Wpf.HeaderedInput`（下一輪接上的，見「小洞收掉的那一輪」） |

⚠ 圖示那三列**不承重**：名字以 `Icon` 結尾的元素本來就被當成圖示（`NameResolver` 那一條），拿掉對應一條測試都不紅（變異驗過）。
留著是因為量過、而且寫明它是什麼。`SimpleStackPanel` 那一列是承重的。
⚠ `ToggleSwitch` 兩邊都沒寫的那種擋著，不報：那個 "Off" 只講狀態、不講它開關什麼，但它是在地化字串、而且確實有名稱 ——
報 `missing-name` 是假話，報「名稱沒意義」又沒有量過螢幕閱讀器怎麼念。

### ⚠⚠ 版本：1.0 的 AppBarButton 拿 Label 當名稱

第一次跑語料，modernwpf（函式庫自己的原始碼）一口氣多了 **123 筆** `missing-name`，全是有 `Label` 的 `AppBarButton`。
**照量到的 0.9.6 那是對的，照那份原始碼那是錯的**：語料釘的 commit 是 1.0.0-rc.1（2026-09），原始碼有一個
`AppBarButtonAutomationPeer`，`GetNameCore` 讀的就是 `Label`；0.9.6 的 `ModernWpf.Controls.dll` 裡沒有這個型別（直接 grep 過）。

所以 ModernWpf 的名稱規則**要看版本**：`known-controls.json` 的 `"namesNeedVersion": true` → `NameResolver.UnmeasuredVersion`，
專案的 `ModernWpfUI` 跟量的不是同一個 major.minor（或找不到、或寫成 MSBuild 屬性）就擋著，理由講量的是哪一版、專案用哪一版。
跟 MaterialDesign 的 `HintAssist.Hint` 同一條版本規則（0.9.4 算 0.9.6）。
⚠ **其他四個函式庫沒有開這個旗標**：它們的對應從來不看版本，那是既有的行為，順手開會搬它們的語料基準。
這次是**看到兩版的原始碼真的不一樣**才開的。

### ⚠ 函式庫的命名空間認得之後，就不再跟函式庫自己的 C# 類別

`Project.ControlOf` 遇到量過的函式庫就只查那張表，表上沒有的回 null —— **不會**再去專案的 C# 找 `class RadioMenuItem : MenuItem`。
這在別人的專案上沒差（函式庫的原始碼不在那裡），但在 modernwpf 自己的 repo 上，原本靠跟 C# 類別得到的 12 筆 finding 消失了
（`RadioMenuItem` ×10 的 name-differs、ModernWpf 自己的 `TreeView` ×2）。那是**推論**：`RadioMenuItem` 沒量到（選單關著不實體化），
1.0 又加了一批自己的 AutomationPeer。消失是往誠實那邊，跟 WPF-UI、MahApps 的處理一樣。

### 語料

| 專案 | 可解析率 | finding | 退出碼 |
|---|---|---|---|
| bililive | 74.3% → **92.1%** | 不變 | 不變 |
| modernflyouts | 65.6% → **88.5%** | 不變 | 不變 |
| powertoys | 87.7% → 87.9% | **+1**：FancyZonesEditor `MainWindow.xaml:337` 選螢幕的 `GridView`，真的沒有名稱 | 不變 |
| modernwpf | 81.2% → 76.8% | −12（上面那一節） | 不變 |

powertoys 另外兩個 `GridView` 用 `LabeledBy` 指到專案自己的 `HeadingTextBlock`，擋著（這支不解析那個類別）。
其餘 51 個專案一個數字都沒變。

### ⚠ 這一輪自己踩的：語料跑到的是變異過的那一版

變異測試最後一個是「拿掉 json 裡的 `namesNeedVersion`」，還原之後**沒有重建 CLI**，而 `corpus-run.sh` 直接執行 `bin/Release` 裡的
`xamla11y`、不會先建置 —— json 是內嵌資源，所以那次語料跑的是沒有版本門的版本，結果跟還沒加門的時候**一模一樣**。
是「加了門、語料卻一個數字都沒動」這件事不合理才去查（`grep -c namesNeedVersion` 那個 dll 是 0）。
**變異測試之後、跑語料之前，`dotnet build src/XamlA11y.Cli -c Release` 一次，並確認輸出有 `xamla11y.dll` 那一行。**

### 小洞收掉的那一輪（2026-12-17）

| 洞 | 量到的 | 怎麼接 |
|---|---|---|
| `NumberBox` | `Header` 是名稱；`PlaceholderText`、`Description` 都不是（`Description` 是照 bililive 的寫法補量的） | 新的 `Wpf.HeaderedInput`（`(headered input)`）：在 `Inputs` 與 `Headers`。WPF 內建的輸入框沒有一種看 Header，所以另開一種，不借 TextBox |
| `RadioMenuItem` | 子選單關著量不到（`(not in tree)`），**直接放在 `Menu` 上量**：看 Header，跟 MenuItem 一樣 | 照 MenuItem |
| `AutoSuggestBox` | 沒接 | 語料上只出現在 modernwpf 自己的 repo，而那裡版本門本來就擋著 —— 接了一筆都不會變 |

⚠ **oracle 的 `Check.Audit` 寫的暫存 csproj 要帶 `ModernWpfUI` 0.9.6**：上一輪加了版本門之後沒帶，`check-themes` 的 ModernWpf 那一組
**全部變成工具 Blocked、0 WRONG** —— 看起來是過了，其實一案都沒比到（坑 98 的形狀）。是 `ok` 從 101 掉到 81 才注意到。

語料：bililive 92.1% → **98.0%**、+7 筆 `input-no-name`（設定頁的 NumberBox 包在專案自己的 `SettingWithDefault` 裡，那個容器的 Header 是另一個元素，
跟 WinUI 的 `SettingsCard` 同一個形狀）；modernflyouts 88.5% → **98.4%**、+2 筆（旁邊一個「X:」「Y:」的 `TextBlock` 當標籤、沒有 `LabeledBy`）。退出碼都沒變。

## `{x:Static}` 的「看起來像圖示」只看類別名（2026-12-17）

以前內容是 `{x:Static …}`、整串含 `Symbol`／`Icon`／`Glyph` 就擋著「看起來像圖示」。語料上會開火的 23 種寫法逐一看過：
**真的圖示，字樣都在類別上**（WPF-UI 的 `SymbolRegular.CaretUp24`、`CommonGlyphs.ChevronUp`）；只在成員上的，類別都是字串資源
（`Strings.Settings_TrayIconEnabled` =「Show icon on system tray area」，從 modernflyouts 釘的那個 commit 讀過 `.resx`）。
還有一筆是巧合：a11yinsights 的 `Resources.mniContentAutomationPropertiesName` —— `mn`**`iCon`**`tent`。

現在：類別有字樣 → 擋著；只有成員有、**類別名以 `Resources`／`Resource`／`Strings`／`ResUI` 結尾** → 當文字；
只有成員有、類別不像資源（`Constants.SaveIcon`）→ 照舊擋著（可能真的是一個圖示字元的常數）。
`NameResolver.StaticLooksLikeIcon`。語料：a11yinsights、dnspy、eartrumpet、modernflyouts、networkmanager 共 16 處從擋著變通過，0 筆新 finding。
⚠ 這是**命名的推論**，跟既有的 `LocalizationRegex`（`{l:Loc …}` 這類標記延伸當文字）同一級；資源裡真的放了一個圖示字元的話會漏，
但那種寫法語料上一處都沒有。

## Avalonia：名稱那四組接上（2026-12-22）

`Rules/AvaloniaNameRule.cs`，名稱從哪裡來在 `Analysis/AvaloniaNames.cs`。真值是 `prototype/AvaloniaOracle`
（Avalonia 12.2.2、FluentTheme、headless，直接問 AutomationPeer，`stop|` 那幾列是 Tab 真的停在哪一個），
149 支探針凍在 `facts/avalonia-names.txt`。`AvaloniaNameTests.Every_probe_agrees_with_the_oracle` 把 `Probes.cs`
的每一支原樣交給規則逐支對：規則說沒有名稱的、oracle 必須也是空的；說通過的、oracle 必須有字（117 支真的比到、擋著的 ≤3）。

### 量到跟 WPF 不一樣的

| | Avalonia |
|---|---|
| 巢狀內容 | **攤平**（跟 WPF 一樣，跟 WinUI 相反）；TextBox 的字不算 |
| `Expander` | 自己拿不到焦點，Tab 停在標題那顆切換鈕，念 Header 往下找到的字。**Name／LabeledBy 寫在 Expander 上，那顆鈕還是空的** → 擋著（NVDA 與 Narrator 在焦點移進來時會念 Expander 的名稱，但那顆鈕自己沒有名稱；見「Narrator 實際念的字」最後） |
| `TreeViewItem` | Header **不是**名稱 |
| `MenuItem` | 只認字串的 Header（包成 TextBlock 就沒有） |
| `TabItem` | 字串、TextBlock、Label 的 Header 算；StackPanel、Border 不算；沒有 Header 時字串的 Content 算 |
| `ToggleSwitch` | 只看 Content；OnContent／OffContent 不是名稱（WinUI 相反） |
| `DatePicker`／`TimePicker` | 自己有名稱（Tab 停在框架自己的欄位鈕上） |
| `Label.Target`、`Watermark`、`PlaceholderText`、`ToolTip.Tip` | 都不給名稱，訊息會講出來 |
| 只有空白的 `AutomationProperties.Name` | 算沒寫（WinUI 相反） |
| 優先序 | Name > LabeledBy > 內容；LabeledBy 指到空的 TextBlock 就退回內容 |

### 門（照順序）

設計期（`Design.PreviewWith`）跳過 → 不是 Avalonia 命名空間的同名控制項擋著 → 範本、Style、ControlTheme 裡的擋著 →
`AccessibilityView` 擋著 → 沒量過的（`DataGrid`）擋著 → **主題不是量過的那一個 → NotJudged** →
本地 Theme／Template 擋著 → 專案的樣式或 ControlTheme 改了 Content／Template／Header／名稱 → 擋著 → 照表判。

⚠⚠ **主題那一道是 NotJudged，不是 Blocked，而這是語料量出來的。** 第一版寫 Blocked，v2rayN 的可解析率 89.5% → 44.4%、
HandyControl 91.5% → 55.9% —— 兩個專案的 WPF 那半邊答得出來，卻因為 Avalonia 那半邊套了 Semi／自己的主題，
在預設 `--min-coverage 60` 下整個 exit 3。專案不會為了這支工具換主題，**那就是「專案改不了的量不到」**（XamlFit 坑 157），
進了分母就是永遠開火的閘門。改成 NotJudged 之後 v2rayN 回到 89.5%、HandyControl 86.1%（剩下的是範本零件與專案樣式，那是真的讀不準）。
⚠ `App.axaml` 的範圍照 XamlFit 那一支（坑 194）：主題看的是**往上最近的 App.axaml 的資料夾**，不是整個掃描範圍。

### 那道 exit 3 的門照舊

其餘七組是對 WPF 量的、在 Avalonia 上一條都不跑，所以 Avalonia 的檔**照舊算外來檔**（`Foreign` 不變），
純 Avalonia 的專案照舊 exit 3，理由換成「名稱那 4 組真的跑過了、其餘 7 組一條都沒跑」—— 跟 WinUI 第八輪之前同一個位子。
`AvaloniaRules.Ran` 就是那句話的真相源，`rules` 的框架那一節也從它算。**不要為了讓門不開火往裡面加東西。**

### 語料：+92 筆、退出碼一個都沒變

avsamples 45、imageglass 33、livecharts2 10、scottplot 4，抽樣開過原始檔：沒有名稱的 TextBox（有的只有 Watermark）、
ComboBox、Slider、NumericUpDown、ListBox、TreeView，圖示按鈕（`PathIcon`），以及計算機那種 `+`／`-` 按鈕（只有符號）。
混用專案的可解析率會動，凍結表兩張都更新了。

### 還沒量的

`DataGrid`（擋著）；主題量了 FluentTheme、SimpleTheme（第七輪）、SemiTheme（第八輪）、FluentAvaloniaTheme 與 SukiTheme（第九輪；其餘不判）；AutomationPeer 交給 UIA／AT-SPI／NSAccessibility 那一段。

## Avalonia：target-size 接上（2026-12-22，AvaloniaOracle 第三輪）

規則照用 `SizeRule`（`Fw.Avalonia`），不寫第二份。不一樣的只有四件，各有量測：

| | 量到的（`prototype/AvaloniaOracle/facts/avalonia-sizes.txt`，15 種 × 4 支 = 60 支） | 規則怎麼用 |
|---|---|---|
| 明寫 `Width="20" Height="20"`（`Sz_*`） | CheckBox、ComboBox、CalendarDatePicker、SplitButton、DropDownButton **高**撐到 32；TextBox、NumericUpDown 撐到 64×32；其餘（含 RadioButton）就是 20×20 | `AvaloniaNames.ThemeMinimum` |
| 另寫 `MinWidth="32" MinHeight="26"`（`SzMin_*`） | 全部 32×26：本地 Min* 贏過主題 | 寫了 Min*（**或樣式可能設**）就不套下限 |
| 擺在 10×10 的 Grid 格子（`SzGrid_*`） | 跟 `Sz_*` 逐列相同：格子不卡明寫的大小 | Avalonia 不套 `Slot` |
| 什麼都不寫（`SzBare_*`） | 平台預設 | 照舊不是候選 |

⚠⚠ **三個框架三種答案，照抄哪一邊都錯**：WPF 沒有下限；WinUI 的 CheckBox 撐到 120×32、RadioButton 寬撐到 120；
Avalonia 的 CheckBox **只有高**、RadioButton **一點都沒撐**。所以橫排的 Avalonia RadioButton 20×20 是 small-target，
WinUI 的同一份標記是 NotJudged。`AvaloniaTargetSizeTests` 兩邊都釘。

### 值從哪裡讀：只讀本地值，樣式可能設的一律讀不準

`StyleIndex.LocalValue` 只讀屬性與屬性元素。WPF 那張樣式索引**不能**拿來解 Avalonia 的元素（選擇器樣式不在裡面，
混用 repo 裡 WPF 的隱含樣式反而會被套上去）。所以 `AvaloniaNameRule.SizeValue`：本地有寫就是它；沒寫而專案的
`<Style Selector>` 或型別 ControlTheme 可能設（`Scope.StyleMaySet`，`SizeProps` 那一串）→ **Unreadable，不是 NotSet**。
樣式換 `Template`／`Theme` 也算可能改 Min*。⚠ 樣式可能設 MinWidth 時下限也不套（`Floor` 那一行，`A_style_that_may_set_min_width_turns_the_floor_off` 守著；
拿掉它 TextBox 20 寬會被撐成 64 然後 Pass —— 假綠燈）。

### 門（`AvaloniaNameRule.SizeGate`，只對已經是候選的元素問）

| 情形 | 結果 |
|---|---|
| 在 ControlTemplate／Style／ControlTheme／Styles 裡 | NotJudged（範本零件，沒量過） |
| 型別不在 `AvaloniaNames.SizeMeasured` | Blocked |
| App.axaml 的主題不是 FluentTheme、上面沒有 App.axaml | NotJudged（跟名稱那支同一條，坑 144；句子換成講尺寸的版本） |
| FluentTheme 設了 `DensityStyle`（不是 Normal） | NotJudged：Compact 會改 MinHeight，沒量過 |
| 元素自己設 `Theme`／`Template` | Blocked |
| 專案有 `x:Key="{x:Type X}"` 的 ControlTheme 給這個型別 | Blocked：它取代了 FluentTheme 給的整份外觀（含下限），不論它設了什麼 |

`StackPanel` 的 `Spacing` 算進間距；設了但讀不懂 → 鄰居位置不知道。`WrapPanel` 設了 `ItemSpacing`／`LineSpacing` → 不知道。
`ToolBar` 只對 WPF 算面板。`Design.PreviewWith` 裡的、別的命名空間的同名控制項不是候選。

### 那句「N 組跑了」從 4／7 變 5／6

`AvaloniaRules.Ran` 加 `Checks.TargetSize`。`Trust`、console（`N group(s) only`）、`rules` 的框架那一段都從它算，
句子裡原本寫死的「名稱那 4 組」「names only」全部換掉了 —— 不然會印「名稱那 5 組」這種假話（坑 127 的形狀）。
⚠ JSON 的 `avaloniaNamesFiles` 欄位名照舊：消費端看得到，名字是歷史。**那道 exit 3 的門照舊。**

### 變異驗過（八個）

Min* 不關下限、沒有門、樣式不看、型別 ControlTheme 不看、密度不看、CheckBox 的下限拿掉、樣式可能設 MinWidth 照套下限、
Avalonia 照套 `Slot` —— 每一個都至少紅 1 條。（「本地 Min* 不關下限」單獨拿掉不紅：WinUI 那條既有的判斷已經涵蓋字面值，
這一行多管的是「讀不準」那一種，由上面那條測試守。）

### 語料：0 筆新 finding、退出碼一個都沒變、兩張凍結表 0 列漂移

target-size 在 7 個有 Avalonia 檔的專案上多了候選：imageglass 5 筆 Pass（`ComboBox MinWidth="200"`，預設高 32，量過）；
其餘 v2rayN 185、handycontrol 27、sukiui 23、ilspy 7、netsparkle 4、avsamples 1 全是 NotJudged ——
幾乎都是「主題不是 FluentTheme」（Semi、SukiUI…），其次是範本零件。**沒有一筆是 Blocked，所以可解析率一個都沒動。**
⚠ 不要把「0 筆 finding」讀成死碼：路徑真的被跑到是測試與變異證明的（上面那一節），語料說的是野外的 Avalonia 專案
多半不套 FluentTheme、或寫的大小本來就夠。

## Avalonia：名稱含畫面的字、名稱一樣接上（2026-12-22，AvaloniaOracle 第四輪）

規則在 `Rules/AvaloniaVisibleTextRule.cs` 與 `Rules/AvaloniaSameNameRule.cs`，共用的讀法在 `AvaloniaNameRule`
（`Comparable`、`WrittenName`、`SpokenName`、`StringContent`、`StyleMayHide`）與 `AvaloniaNames.Drawn`。
**比法跟 WPF、WinUI 共用**（`LabelRule.Covers` 那一套、同一句訊息、同一個鍵），不一樣的只有「兩段字從哪裡讀」。
真值是 `prototype/AvaloniaOracle` 的 `--texts`（`Texts.cs`），凍在 `facts/avalonia-texts.txt`：
`name|`（AutomationPeer 給的名稱）、`drawn|`（排版之後真的畫出來的 TextBlock）、`tab|`（從 `Tb_Start` 真的按 Tab 走到 `Tb_End`）。
`AvaloniaTextRulesTests` 三條真值測試逐支對：畫字探針拿 `Drawn` 去算、Tab 探針每一支複製兩份（做不同事）看報不報。

### 量到的

| | Avalonia |
|---|---|
| `Content="_Save"` | **畫出來是 Save、名稱是 `_Save`**；`Sa_ve` 畫 Save；`__Save` 畫 `_Save` |
| 哪些型別拿掉底線 | Button、ToggleButton、CheckBox、RadioButton、ToggleSwitch、HyperlinkButton、SplitButton、DropDownButton |
| ⚠ `RepeatButton` | **照寫的畫**（`_More`），內容包成 TextBlock 也照寫的畫 |
| 明寫 Name、LabeledBy | 名稱是它，畫面照樣畫 Content（V_NameContent、V_LabeledBy） |
| 內容是元素、第一段字藏起來 | 名稱是藏起來那一段、畫面是另一段（V_HiddenFirst）—— 所以元素內容一律不比 |
| Tab 跳過 | `IsTabStop`、`KeyboardNavigation.IsTabStop`、`Focusable`、`IsEnabled`、`IsVisible` 是 False |
| ⚠ `Opacity="0"` | **照樣停**（看不見卻停得到；名稱一樣照判） |
| 同一個 GroupName 的兩顆 RadioButton | 兩顆都停 |

### 門與取捨

- **讀不準的不是候選**（`Comparable`：設計期、別的命名空間、範本與樣式裡、AccessibilityView、主題不是 FluentTheme、
  自己換 Theme／Template／ContentTemplate、專案的樣式改了名稱相關的屬性）。這兩組不在可解析率的分母裡，跟 WPF、WinUI 一樣。
- **沒量過的型別遇到底線一律不比**（`AvaloniaNames.Drawn` 回 null）：`ToggleSplitButton` 就是。兩個存取鍵、結尾的單一底線也不比。
  ⚠ 名稱那一側**不拿掉**底線（量到名稱留著），`LabelRule.Normalize` 本來就把底線當空白，所以 `_Save` 與 Save 比得過。
- 名稱一樣的名稱照名稱那支的順序（Name > LabeledBy > 內容的深度優先第一段字），**只有按鈕家族走內容**。
- 會輪流出現的：`IsVisible`／`IsEnabled` 不是寫死 True、任何 `Classes.X`、綁定的 `Classes`、專案樣式設了 IsVisible／IsEnabled／Opacity、
  程式碼會改。⚠ 為此 `Scope` 也記「只設 IsVisible／IsEnabled／Opacity」的樣式（`VaryProps`）—— 以前那種樣式不記，因為名稱與大小都用不到。
- ⚠ `Project.CodeBehind` 以前只找 `Docs` 與 `NamesOnlyDocs`，**Avalonia 的檔讀不到自己的 `.axaml.cs`**（坑 133 的同一個形狀，這次在寫測試時就抓到）。
  現在也找 `AvaloniaDocs`。名稱那支與 target-size 不讀程式碼，所以它們的行為沒變。

### 語料：一個數字都沒變，而那是查過的

`corpus-diff.mjs` 兩段都 `no change`、兩張凍結表 0 列漂移。⚠ **不要讀成死碼**：插探針跑 12 個有 Avalonia 檔的專案，
名稱一樣有 **125 個候選走完全程**（avsamples 那幾個 MusicStore、計算機的 + - * /…），只是沒有一組同一容器、同名、做不同事；
名稱含畫面的字有 193 個走到「沒有明寫名稱」、3565 個被門擋下（幾乎全是主題不是 FluentTheme），**沒有一個走到比對**。
路徑真的被跑到是測試與 12 個變異證明的（拿掉底線處理、RepeatButton、Focusable、Classes、樣式、程式碼、主題、LabeledBy、
`.axaml.cs`、VaryProps、ContentTemplate、GroupName —— 每一個都至少紅 1 條）。

## Avalonia：鍵盤三組接上（2026-12-22，AvaloniaOracle 第五輪）

mouse（只能用滑鼠）、tab-order（Tab 到不了）、silent-stops（停到了卻沒聲音）。規則在 `Rules/AvaloniaKeyboardRule.cs`，
量過的表在 `AvaloniaNames` 的鍵盤那一段（`TabStops`、`NotTabStops`、`FocusableStops`、`SilentStops`、`KeysDoNotTap`、
`TabStopFalseMeasured`、`AccessKeyWorks`、`HotKeyWorks`）。真值是 `prototype/AvaloniaOracle/Keys.cs`
（`--keys`），凍在 `facts/avalonia-keys.txt`：`tab|` 從 `Kt_Start` 真的按 Tab 停在哪、`view|` 在不在自動化樹上、
`act|` 按 Enter／空白鍵滑鼠的處理器跑幾次。`AvaloniaKeyboardTests` 前半段逐張表對凍結表（兩個方向都釘），後半段是規則。
跑完之後 `AvaloniaRules.Ran` 是 10 組，那句話變成「10 組跑了、1 組沒跑」（焦點；第六輪接上，見下一節）；**那道 exit 3 的門照舊。**

### 量到跟 WPF、WinUI 不一樣的

| | Avalonia | WPF | WinUI |
|---|---|---|---|
| `ContentControl` 預設停得到 Tab | **不會** | 會 | 會 |
| `UserControl` 預設停得到 Tab | 不會 | 會 | 不會 |
| 停得到的 `ContentControl`／`Border` 寫了 `AutomationProperties.Name` | **還是不在樹上** | 不在 | 進樹 |
| 停得到的 `UserControl` | 在樹上 | — | 不在 |
| 讓它停 | `Focusable="True"`；Label 還要 `IsTabStop="True"`；只寫 `IsTabStop="True"` 不夠 | — | `IsTabStop="True"` |
| 放回樹上 | `AutomationProperties.AccessibilityView="Control"` | — | — |
| `IsTabStop="False"` 的 `NumericUpDown`、`ListBox` | **照樣停在裡面** | — | — |
| `RepeatButton` 的存取鍵 | **按不下去** | — | — |
| `SelectableTextBlock` | 預設就停得到 | — | TextBlock 開選取也停不到 |

### 門

- **mouse-only**：真的控制項（`TabStops` 去掉 SelectableTextBlock、項目、MenuItem）不是候選；型別不在 `NotTabStops` → Blocked。
  依序：根元素、拖曳、包著真的控制項（**含專案自己的類別**，沿 C# 基底走 `Project.AvaloniaBaseOf`）、清單項目範本、
  在真的控制項裡、範本零件 → NotJudged；**主題不是 FluentTheme → NotJudged**（「預設停不停得到」是在 FluentTheme 底下量的，
  不套主題的對照崩潰了所以沒證明跟主題無關）；Focusable／IsTabStop 綁定、本地 Theme、樣式可能設 → NotJudged；
  停得到又有 KeyDown／KeyBindings → NotJudged；停得到而型別不在 `KeysDoNotTap` → Blocked；同一個動作 → NotJudged；
  code-behind 處理按鍵 → Blocked。訊息分「cannot reach it」與「can only focus it, not activate it」。
- **tab-order**：候選只有 `TabStopFalseMeasured`（十二種），沒寫任何開關的不算檢查過（坑 26）。
  `IsTabStop`、`KeyboardNavigation.IsTabStop`、`Focusable` 三種寫法十二種都量過（第一版只量了四種，語料上一百多處落在「沒量過」，補量之後全部是跳過）；
  停用或藏起來的（自己或祖先 `IsEnabled`／`IsVisible` 是 False）不是候選 —— 本來就停不到，imageglass 的唯讀摘要就是這樣被誤報的。存取鍵（量過的五種，**`__` 不算**）、
  Button 的 HotKey、同一個命令（Button 或 KeyBinding）→ Pass。
- **silent-stops**：只看**明寫** `Focusable="True"` 而型別（或專案類別的基底）在 `SilentStops` 的；類別鏈上自己處理 peer 的不是候選。
  `AccessibilityView="Control"` → Pass、別的值 → NotJudged；TabNavigation 是 None／Once 的容器、範本、GotFocus、程式碼、樣式 → NotJudged；
  已經報了 mouse-only 的不重報。專案自己的類別一個類別報一次（跟 WPF、WinUI 同形狀）。
- 樣式查詢走 `Scope.SetsOf`，這一輪多收了 `KeyProps`（Focusable、IsTabStop、KeyboardNavigation.*、AccessibilityView）。
  只會讓多一些樣式被記住，名稱、大小那幾支問的屬性沒變。

### 語料：+10 筆、退出碼與可解析率一個都沒變

sukiui +7、avalonia +3，每一筆都開過原始檔：sukiui 的擬物控制項（GuardedToggle、HingeSlider、RotaryKnob…）與 avalonia 的
KeyEventsPage、WinUIEmbedSample 是**可聚焦、自己處理 KeyDown 的 Canvas／Grid／Border** —— 鍵盤用得了，但不在自動化樹上，
螢幕閱讀器停在那裡什麼都不念，code-behind 也沒有任何 Automation 的東西。avalonia 那 1 筆 not-in-tab-order 是 ButtonsPage 刻意示範的
`KeyboardNavigation.IsTabStop="False"`。tab-order 的候選其餘幾乎全是範本零件（NotJudged）。
⚠ 第一版多 4 筆 imageglass 的假紅燈：`IsEnabled="False" IsHitTestVisible="False" Focusable="False"` 的勾選框是唯讀摘要。
停用的本來就停不到（第四輪量過），所以停用或藏起來的不是候選 —— WPF 那支 TabRule 沒這道門，**沒有順手改它**（會搬它的語料基準）。
⚠ 第一版 `KeyboardNavigation.IsTabStop`／`Focusable` 只量了四種，語料上一百多處落在「沒量過」；補量剩下八種（16 支探針）全部是跳過，
那張四種的表與那道門拿掉了。

### 為什麼 tab-order 與 silent-stops 不套主題門

它們靠的是本地寫的值（`IsTabStop="False"`、`Focusable="True"`）加 AutomationPeer 的程式碼（`IsControlElement`），不是主題給的預設。
主題能改的那一半（樣式設 Focusable／IsTabStop／AccessibilityView）由「樣式可能設」那一道門接。

## Avalonia：焦點看得見接上（2026-12-22，AvaloniaOracle 第六輪）

規則在 `Rules/AvaloniaFocusRule.cs`，兩張表在 `AvaloniaNames`（`FocusOwnLook`、`FocusOffHides`），樣式那一段在 `AvaloniaNameRule`
（`AdornersFor`、`FocusStyleMayApply`）。真值是 `prototype/AvaloniaOracle/Focus.cs`（`--focus`），凍在 `facts/avalonia-focus.txt`：
每一支探針包在自己的 `Border Padding="10"` 裡，焦點放在中性按鈕拍一張那一格，`Focus(NavigationMethod.Tab)` 之後再拍一張，
數任一色版差超過 24 的像素，收成類別（0 → none、<50 → trace、≥100 → visible，中間的照數字印成漂移）。
正向對照是預設 Button（不是 visible 就 exit 2）；`Fc_TabPressed` 是真的按一下 Tab 走進來的，答案跟 `Focus(Tab)` 一樣。
`AVALONIA_ORACLE_DUMP=<資料夾>` 存前後兩張 PNG。`AvaloniaFocusTests.Every_probe_agrees_with_the_oracle` 把 `Focus.cs` 的每一支原樣交給規則對答案。
跑完之後 `AvaloniaRules.Ran` 是 **11 組**。

### 量到的

| | 結果 |
|---|---|
| 什麼都沒寫（含可聚焦的 Border、Grid、TextBlock、ContentControl、UserControl、TemplatedControl） | 看得見 |
| 換掉 `Template` 或 `Theme` | **看得見**（跟 WinUI 一樣，跟 WPF 的直覺相反） |
| `FocusAdorner="{x:Null}"`（本地或樣式）：按鈕家族、Slider、SelectableTextBlock、ListBoxItem、上面那幾種容器 | 看不見 |
| 同上：TextBox、ComboBox、NumericUpDown、ListBox | 看得見（自己的框變色；ListBox 是項目畫的） |
| 換成 `FocusAdornerTemplate`：紅框 | 看得見；`BorderBrush="Transparent"` 看不見 |
| 寫在容器上（`StackPanel FocusAdorner="{x:Null}"`） | 裡面的按鈕**照樣看得見**：不往下傳 |
| 關掉之後另寫 `:focus-visible` 樣式畫框 | 看得見 |
| `AdornerLayer.DefaultFocusAdorner="{x:Null}"` | XAML 載不進來（只能綁定），沒有探針 |

### 判定層：只判有人寫了「關掉」的

本地值先看、再看樣式；本地看得見或所有樣式 Setter 都看得見 → 不是候選（`focus` 是 gate 那一項，灌水的教訓見坑 134）。
接著：範本零件 → NotJudged；主題不是 FluentTheme → NotJudged；停不到（自己或祖先 `IsEnabled`／`IsVisible` 是 False、
`Focusable="False"`、預設停不到的型別沒寫 `Focusable="True"`）→ NotJudged；讀不懂的值 → Blocked；
**樣式不確定套得到**（別的檔、帶 class 或後代選擇器、ControlTheme）→ NotJudged；型別不認得 → Blocked（treatAs）；
`FocusOwnLook` → Pass；不在 `FocusOffHides` → Blocked；專案有 `:focus` 樣式可能套得到 → Blocked；`GotFocus`／`LostFocus` → NotJudged；
程式碼改 FocusAdorner／BorderBrush／Background／Classes → Blocked；其餘報，樣式的話一份報一次。
⚠ 「確定套得到」只認：Style 擺在這個元素或祖先的 `*.Styles` 裡，而選擇器某一段是單純型別（可帶 `#name`）。

### `Trust` 那句話：門照舊，句子換掉

十一組都跑之後「其餘 0 組沒跑」不通，換成講機制（跟 WinUI 第十二輪同一句形狀）：
「all N XAML file(s) are Avalonia: all 11 rule groups ran on them, but Avalonia files do not count toward the share…」。
⚠ 分母在 #87 沒動，**同一天之後改了**，見下一節。
`rules` 的框架那一行在沒有不跑的組時改印「讀，11 組都查」。

### ⚠⚠ 分母：套 FluentTheme 的 Avalonia 檔算進去（2026-12-22，使用者照建議定的）

#87 合併時分母沒動（要使用者決定）。決定是比照 WinUI，但**只算 FluentTheme 底下的**（`AuditResult.AvaloniaMeasured`，
`AvaloniaNameRule.ThemeReason` 是 null 的那些）。理由是量出來的：全部算進去的第一版，一個套 Semi 的純 Avalonia 專案
（`<Button/>`、`<TextBox/>`）每一組都 NotJudged（主題沒量過），`Resolution` 走「全部都是不判 → 100」那條（那條是給綁定名稱這種
執行期資料的，刻意的，**不要改它**），於是 **exit 0**。語料上 fluentavalonia、semi-avalonia、sukiui、ursa 在 `--min-coverage 0` 下也都變 0。
只算 FluentTheme 之後那四個照舊 3，理由換成「N 個檔套的不是 FluentTheme……所以那些檔大多不判」。

| 專案 | 語料（`--min-coverage 0`） | 預設 60% |
|---|---|---|
| avalonia | 3 → **1** | 3：resolution 4.0% |
| imageglass | 3 → **1** | 3：resolution 27.0% |
| avsamples | 3 → **1** | **1**：91.8%，45 筆名稱的 finding 本來就在 |
| semi-avalonia、sukiui、fluentavalonia、ursa | 3（不變） | 3：主題那一句 |

其餘每一個數字都沒動（`per-check counters and reasons: no change`）。⚠ 凍結表的 `exit` 欄跟著變三列。
順手修 #87 留下的假話：console 那句「checked with WinUI's own measurements」對 Avalonia 的檔也印，現在照框架講。
變異驗過五個（全部算、永遠不算、框架名寫死 WinUI、不說主題那一段、主題句拿掉），每一個都至少紅 1 條。

### 語料：0 筆 finding、退出碼與可解析率一個都沒變、兩張凍結表 0 列漂移

候選 538 個（avalonia 299、semi-avalonia 182、fluentavalonia 36、ursa 12、sukiui 9），全部 NotJudged：
主題不是 FluentTheme 394、專案的樣式可能關掉焦點框 76、範本零件 68。語料上本地寫 `FocusAdorner` 的 0 處；
寫在樣式裡的都在主題函式庫（Semi、FluentAvalonia、ursa…），imageglass 那幾份是換成看得見的雙層框（不是候選）。
跟 WinUI 焦點那一組同一句話：**別因為語料是 0 就把它當成白做、拿掉**。

### 變異驗過（二十個）

`FocusOwnLook` 少 TextBox、`FocusOffHides` 少 Button、本地看得見也算候選、樣式全看得見也算、`Applies` 永遠真、單純型別永遠真、
ControlTheme 當確定、預設停不到的不看 Focusable、祖先 IsVisible 不看、`:focus` 樣式不看、`/template/` 不切、框線粗細不看、
樣式每個元素都報、主題門拿掉、本地不贏樣式、程式碼不看、GotFocus 不看、透明當看得見、範本零件也判、讀不懂當關掉 —— 每一個都至少紅 1 條。

## Avalonia：SimpleTheme 接上（2026-12-23，AvaloniaOracle 第七輪）

AvaloniaOracle 加了 `AVALONIA_ORACLE_THEME`（`fluent`／`simple`／`semi`，預設 fluent），同一批探針換主題重量。
凍結檔的第一行寫著量的是哪一套主題，而**比對不看 `#` 那幾行** —— 所以 `Program.Main` 另外擋：拿 SimpleTheme 去比 FluentTheme 的表
（或反過來）是 exit 2，不是一句 drift。SimpleTheme 的表在 `facts/simple/`（五份），測試在 `AvaloniaSimpleThemeTests`。
⚠ 重量要先 `dotnet restore` 拿到 `Avalonia.Themes.Simple` 12.2.2 與 `Semi.Avalonia` 12.2.0（加 `Irihi.Avalonia.Shared` 0.5.0）；
這台機器是從 scratchpad 的三個本機來源還原的。⚠ oracle 寫的凍結檔是 CRLF，`--update` 之後要轉成 LF（repo 釘 LF）。

### SimpleTheme：三份一樣、兩份不一樣

| 表 | 跟 FluentTheme 比 |
|---|---|
| 名稱（149 支） | 只差一列：`stop|P_CalendarBare`（Calendar 裡 Tab 停不進去）。Calendar 不在任何一張表上 |
| 鍵盤、畫面的字 | 逐列相同 |
| 大小 | 明寫 20×20 的只有 `Slider` 寬撐到 40、`SplitButton` 高撐到 24，其餘（含 CheckBox、ComboBox、TextBox、NumericUpDown）就是 20×20。`SzMin_*` 32×26、`SzGrid_*` 同 `Sz_*`（跟 FluentTheme 同兩件） |
| 焦點 | 焦點框是細虛線，預設 Button 只有 83～99 個像素（`faint=`），所以正向對照在 SimpleTheme 收 faint。關掉之後：TextBox、ListBox 看得見；**ComboBox 也看不見**；NumericUpDown 開著關著都是 `trace` |

所以名稱、鍵盤、畫面的字三組照 FluentTheme 的表判（`Names_keys_and_texts_measured_the_same_as_fluent` 逐列釘著 —— 哪天重量多出差異會紅，
那時候這句話就不成立了），大小與焦點照主題挑表：`AvaloniaNames.ThemeMinimum(control, theme)`、`FocusTables(theme)`。
`NumericUpDown` 在 SimpleTheme 上不報（`SimpleFocusFaint`）：沒人關也幾乎看不見，所以看不見不是那一行的錯。

**主題從哪裡讀**：`AvaloniaNameRule.ThemeOf(ctx, file)`（往上最近的 App.axaml，跟 `ThemeReason` 同一個範圍），
target-size 算下限的地方拿不到檔名，所以 `Scope` 另外記 `XDocument → 檔名`（`ThemeOf(ctx, element)`）。
FluentTheme 與 SimpleTheme 疊在同一份 App.axaml 裡 → 照舊「別的主題」（沒量過疊在一起的樣子）。

### Semi：第八輪接上，見下一節

### 語料：0 筆新 finding、退出碼一個都沒變

套 SimpleTheme 的：netsparkle 四個範例 App、ILSpy、avalonia 的 PlatformSanityChecks 與 DesignerSupport.TestApp。
netsparkle 名稱 5 處從「主題沒量過」變通過、大小 4 處改成「只寫了一個方向」；ILSpy 的理由換成「App.axaml 引了掃描範圍外的樣式」
（以前是「別的主題」，現在主題認得了，卡住它的是那一件）；avalonia 1 處改擋著（專案樣式可能改了它）。凍結表兩列漂移（netsparkle、avalonia）。
avalonia 的 ControlCatalog 把三套主題都放在 `Application.Resources` 裡、程式碼切換，照舊不判。

### 變異驗過（九個）

不認 SimpleTheme、兩套疊在一起照判、大小不看主題、Slider／SplitButton 的下限各拿掉、焦點不看主題、ComboBox 不放進關掉就看不見、
NumericUpDown 那道門拿掉、元素找不到檔（`ThemeOf(e)` 回 null）—— 每一個都至少紅 1 條。

## Avalonia：SemiTheme 接上（2026-12-23，AvaloniaOracle 第八輪）

同一批探針換 `AVALONIA_ORACLE_THEME=semi` 重量，凍在 `facts/semi/`（五份），測試在 `AvaloniaSemiThemeTests`。
**Semi.Avalonia 12.0.1、12.1.0.1、12.2.0 三版五份表逐列相同**（語料上 ursa 釘 12.0.1、v2rayN 釘 12.1.0.1）：
csproj 的 `SemiVersion` 屬性（預設 12.2.0）各還原、各建一份（`-p:SemiVersion=12.0.1 -o …`），凍的是 12.2.0，另外兩版拿它 recheck 都是 exit 0。
三版都在 Avalonia 12.2.2 上跑（NuGet 照最低版本解析，12.0.1 拿 Irihi 0.4.0、另外兩版 0.5.0）—— **量的是那三版 Semi 的外觀，不是語料釘的 Avalonia 版本**。
⚠ 還原要加 `-s` 指到 scratchpad 那六個本機來源；換版本之後 `obj/` 跟著換，最後要用 12.2.0 再還原一次。

### 跟 FluentTheme 不一樣的（前四條測試逐列釘著，只差這幾列）

| | Semi | 規則怎麼用 |
|---|---|---|
| `TabItem` | Header（字串、TextBlock、Label、存取鍵）**不是名稱**；**字串的 Content 才是，有 Header 也一樣**（`P_TabItemHeaderContent` 量到 Body，FluentTheme、SimpleTheme 量到 General） | `TabItem(…, semi)`：Content 是元素 → 擋著（沒量過） |
| `SplitButton`／`ToggleSplitButton` | 自己拿不到焦點，Tab 停在裡面那顆鈕上，那顆鈕念內容；`IsTabStop="False"` 也照樣停 | `SemiNoFocus`：名稱寫在它上面 → 擋著（到不到那顆鈕沒量）；焦點 → NotJudged；不是 not-in-tab-order 的候選；名稱含畫面的字不比 |
| `RepeatButton` | 字串內容**拿掉底線**、存取鍵按得下去 | `SemiAccessKeyWorks`、`SemiAccessKeyContent`、`Drawn(…, theme)` |
| 大小 | 按鈕家族、ComboBox、TextBox、NumericUpDown、AutoCompleteBox、CalendarDatePicker 高撐到 32；CheckBox、RadioButton、ToggleSwitch、Slider、HyperlinkButton 不撐 | `SemiThemeMinimum` |
| `DatePicker`／`TimePicker` | 欄位名是「日」「时」（照系統語言給） | 自己有名稱，跟以前一樣不比字串 |
| `NumericUpDown` | 兩顆 RepeatButton 也在 Tab 序裡 | 規則用不到（它本來就是停得到的控制項） |
| `ToggleSwitch` | 只畫目前那一邊（Off） | 規則只比 Content，用不到 |

### 哪些 App.axaml 算 Semi

`<semi:SemiTheme>`（`https://irihi.tech/semi`），可以另外擺 Semi 自己那一家、**不碰量過那幾種**的附屬主題：`SemiPopupAnimations`（只動 Popup 的轉場）、
`ColorPickerSemiTheme`、`DataGridSemiTheme`（只給 ColorView／ColorPicker／DataGrid* 的 ControlTheme，巢狀選擇器都在那幾種的範本裡 —— 讀過原始碼）。
⚠ 這一段寫於第八輪。**第九輪 `UrsaSemiTheme`、`AvaloniaEditSemiTheme` 也算了**（疊上去重量逐列相同；Ursa 的 ToolBar／ButtonGroup 裡那幾種另外擋著），見下一節。
跟 FluentTheme／SimpleTheme 疊在一起的、只寫附屬主題的 → 照舊「別的主題」。

### ⚠⚠ 外層清單換了外觀的項目不判（三套主題都一樣，語料抓到的）

第一次跑語料 semi-avalonia 多了 **36 筆** `item-type-name`，全是 `<TabControl Theme="{DynamicResource LineTabControl}">` 底下的分頁 ——
`LineTabControl` 把 `ItemContainerTheme` 換成 `LineTabItem`，**量的是預設那一份 TabItem**。現在外層（跳過 `X.Items` 這種屬性元素）本地寫了
`Theme` 或 `ItemContainerTheme` 的項目擋著（`AvaloniaNameRule.ContainerThemed`）。FluentTheme、SimpleTheme 的語料一個數字都沒動。
⚠ 預設 TabControl 的 `.ReverseSeparator` 也會換 `ItemContainerTheme`，但那份 `BasedOn` 預設、只改 `BorderThickness`，不擋（class 是綁定的，本來也讀不到）。

### ⚠ 剩下 4 筆是假紅燈，補量之後才知道

擋掉那 36 筆之後剩 4 筆：`TabControlDemo.axaml` 的 `<TabItem Content="Hello 1" Header="文档"/>`。只有 Header、只有 Content 都量過，**兩個都寫沒量過** ——
補 `P_TabItemHeaderContent`，三套主題都重量（`facts/avalonia-names.txt`、`simple/`、`semi/` 各多三列，探針數 148 → 149），Semi 量到 **Body**。
那 4 筆變成通過。**「兩種寫法各自量過」不等於「兩種一起寫」量過**（第五輪 TreeViewItem 的 `P_TviGridIconText` 同一句話）。

### 語料：0 筆新 finding

只有 semi-avalonia 動了（它的 demo 套 SemiTheme ＋ 三個附屬主題）：名稱四組從「主題沒量過」（NotJudged）變成真的判 ——
55 個按鈕通過、4 個分頁通過，其餘多半是它自己的樣式與 ControlTheme（它就是主題函式庫）、自己設 Theme、外層換了外觀 → 擋著。
可解析率 19.5% → 10.6%（gate 判得出來 31 → 86、卡住 128 → 723），**退出碼 3 → 0**（語料 `--min-coverage 0`；預設 60% 下照樣 3，理由換成可解析率）。
ursa（`UrsaSemiTheme`）、v2rayN（`AvaloniaEditSemiTheme` ＋ 範圍外的樣式）照舊不判，只有理由句多了 SemiTheme 三個字。凍結表一列漂移（semi-avalonia）。

### 變異驗過（二十個）

不認 SemiTheme、附屬主題的門放寬、兩套疊在一起照判、大小不看 Semi、Button 的下限拿掉、焦點不看 Semi、SplitButton 焦點那道門、
Tab 序的表不看 Semi、存取鍵的表不看 Semi、畫面的字不看 Semi、分頁 Header 那道門、SplitButton 名稱那道門（名稱與名稱含畫面的字各一）、
`SemiPopupAnimations` 拿掉、外層換外觀那道門（整個拿掉、不看 ItemContainerTheme、不跳過屬性元素）、
分頁 Header 照樣贏、Content 是元素照判、整個 Semi 分頁分支拿掉 —— 每一個都至少紅 1 條。

## Avalonia：Semi 的附屬主題、DialogHostStyles、FluentAvaloniaTheme、SukiTheme 接上（2026-12-23，AvaloniaOracle 第九輪）

`AVALONIA_ORACLE_THEME` 改成 `base+companion+…`：base 是 `simple`／`semi`／`fluentavalonia`／`suki`／`fluent`，
companion 是 `ursa`／`aedit`／`dialoghost`／`suki`（加在 base 後面）。另外多了 `--styles`（`StyleDump.cs`）：傾印套上去的每一份樣式的選擇器與它設的屬性，
用來讀附屬主題碰了哪些控制項。凍結表多兩份：`facts/fluentavalonia/`（FluentAvaloniaUI 3.1.0，語料上 fluentavalonia 釘的就是這一版）、
`facts/suki/`（SukiUI 7.0.1），測試在 `AvaloniaFluentAvaloniaAndSukiTests`（前幾條把「跟 FluentTheme 只差這幾列」釘死）。
⚠ 重量要先 `dotnet restore`，來源是 scratchpad 的 `pkg-*` 那十一個資料夾（每個 `-s` 一個）；oracle 寫的檔是 CRLF，轉 LF 再放進 repo。

### 附屬主題：疊上去重量，五份表逐列相同

| 疊法 | 結果 |
|---|---|
| `semi+ursa`、`semi+aedit+dialoghost` | 跟 `semi` 逐列相同（五份都 recheck 是 exit 0） |
| `fluent+dialoghost`、`simple+dialoghost`、`fluentavalonia+dialoghost`、`suki+dialoghost` | 跟各自的 base 逐列相同 |
| `fluent+suki` | 跟 `suki` 逐列相同 → **FluentTheme ＋ SukiTheme 算 SukiTheme**（SukiUI 的範例就這樣寫） |

所以 `AvaloniaNames.SemiCompanions` 多了 `UrsaSemiTheme`、`AvaloniaEditSemiTheme`，`StyleInclude` 引 `avares://Semi.Avalonia.DataGrid/Index.axaml`／
`…ColorPicker/Index.axaml`（大小寫不分、只認這兩個完整路徑）也算附屬主題；`DialogHostStyles`（`DialogHostAvalonia` 命名空間）五套都可以擺（`AnyThemeCompanion`）。
附屬主題照舊**要配 SemiTheme**，只寫附屬主題、或配別的主題的 → 別的主題。

⚠⚠ **`UrsaSemiTheme` 量起來一樣，不代表它不碰一般控制項。** 探針裡沒有 Ursa 的 `ToolBar`、`ButtonGroup`，所以表一樣是當然的；
`--styles` 傾印出來它的樣式會改裡面的 Button／CheckBox／ComboBox／ToggleButton（`AvaloniaNames.UrsaRestyles`，那五格是傾印讀到的屬性）。
所以 App 套了 UrsaSemiTheme 的，**Ursa 命名空間的 ToolBar／ButtonGroup 祖先底下**那幾種：改了 `Theme` 的名稱擋著（`UrsaHint`）、
改了 `Theme`／`MinHeight`／`MinWidth`／`Margin` 的大小擋著，其餘照判。專案自己的 `l:ToolBar` 不算（只認 `https://irihi.tech/ursa`）。

### FluentAvaloniaTheme：跟 FluentTheme 只差這幾列

| | 量到的 | 規則 |
|---|---|---|
| 名稱 | 逐列相同 | 照 FluentTheme |
| 大小 | `ComboBox`、`CalendarDatePicker` 明寫的 20 **不撐**，其餘同 FluentTheme | `FluentAvaloniaThemeMinimum` |
| 存取鍵 | `CheckBox`、`HyperlinkButton` 按不下去、**底線照畫**；`RepeatButton` 按得下去、拿掉底線 | `FluentAvaloniaAccessKeyWorks`、`DrawTables` |
| Tab | `Slider` 寫了 `IsTabStop`／`KeyboardNavigation.IsTabStop`／`Focusable` 是 False，照樣停在兩顆 RepeatButton 上 | `FluentAvaloniaTabStopFalseMeasured`（少 Slider） |
| 焦點 | 關掉之後 `ComboBox` 看不見 | `FluentAvaloniaFocusOwnLook`／`OffHides` |

### SukiTheme：差得多，各有一張表

| | 量到的 | 規則 |
|---|---|---|
| `TabItem` | 那六列跟 **SemiTheme 逐列相同**（Header 不是名稱、字串 Content 才是） | `TabItemNamedByContent`，Semi 那條路共用 |
| `ListBox` 的 `stop|` | 空的 —— Suki 的 ListBox 範本自己帶了一個空的 ListBoxItem（傾印過），量法挑到它；專案寫的項目照樣有名稱、Tab 序跟 FluentTheme 一樣 | 規則用不到 |
| `ComboBox` 的 `inner|` | 沒有那個文字框 | 規則用不到 |
| 大小 | `ComboBox` 高 45、`TextBox`／`NumericUpDown` 高 36（寬不撐）、`AutoCompleteBox` 寬 100、`Slider` 寬 40、`SplitButton` 高 24；`CheckBox`、`CalendarDatePicker`、`DropDownButton` 不撐 | `SukiThemeMinimum` |
| 存取鍵、畫面的字 | `RepeatButton` 拿掉底線、按得下去（跟 Semi 一樣） | 共用 Semi 那兩張 |
| 焦點 | 關掉之後只有 `ListBox` 看得見；`TextBox` 只剩幾個像素（trace）、`ComboBox` 看不見；`HyperlinkButton`、`NumericUpDown` 沒人關也是 trace | `SukiFocusOwnLook`／`OffHides`、`FocusFaint`（`SukiFaintHint`） |

⚠ 焦點的 `trace` 在 Suki 上**算看不見**（`TextBox` 關掉之後只剩邊緣幾個像素）—— 除非那一種沒人關也是 trace，那種不判。
`Every_focus_probe_agrees_with_the_oracle` 照這一條對答案。

### 順手修掉的假話：鍵盤與焦點兩組的主題理由

`ThemeReason` 回「App.axaml 引了掃描範圍外的樣式」時，鍵盤與焦點兩組照舊只分「沒有 App.axaml」與「別的主題」兩種，
所以 SukiUI 的範例（FluentTheme ＋ SukiTheme 再引一串範圍外的樣式）被講成「套了別的主題」。現在那一句原樣傳下去（`OutsideStylesHint` 改成 internal）。
判定沒變。

### 語料

- **附屬主題**：v2rayN `input-no-name` +273、`list-no-name` +2，可解析率 89.5% → 72.9%，退出碼不變 —— 抽樣開 `AddServer2Window.axaml`：
  TextBox 旁邊擺一個 TextBlock 當標籤、沒有 LabeledBy，跟同一個 repo 的 WPF 那半邊已經在報的同一種。ursa 的理由換成「引了範圍外的樣式」（Ursa.Demo 真的有），其餘 App 照判、0 筆。
- **FluentAvaloniaTheme、SukiTheme**：只有 fluentavalonia（主題函式庫自己）的判定動了 —— 名稱四組從「主題沒量過」（NotJudged）變成擋著
  （幾乎全是它自己的樣式與 ControlTheme，「專案的樣式可能改了它」），gate 判得出來 2 → 2、卡住 142 → 381，
  退出碼 3 → 0（語料 `--min-coverage 0`；預設 60% 下照樣 3，理由換成可解析率）。跟 semi-avalonia 第八輪同一個形狀。
  sukiui 的範例照舊不判（引了範圍外的樣式），只有理由句變了。**0 筆新 finding。**

### 變異驗過

附屬主題九個（Ursa 祖先命名空間、附屬主題要配 Semi、DialogHost、Semi 的 include、名稱的門、比對的門、大小的門、App 要套 Ursa、ButtonGroup 那一列）；
FluentAvalonia／Suki 十八個（畫字表、Tab 表、存取鍵表、TabItem、Suki 的 faint、兩套的焦點表、ComboBox 45、FA 的 ComboBox 不撐、FA 的下限、
Suki 的 clr-namespace 與 `using:SukiUI.` 排除、FluentTheme＋SukiTheme 只算一套、主題名、faint 的理由句、鍵盤與焦點的範圍外理由各一）—— 每一個都至少紅 1 條。
⚠ `ThemeReason(file) is not null ||` 那一段（Ursa 的 scope）變異之後一條都不紅，查了是多餘的（`_ursa` 只記主題成立的 App），拿掉了。

## Avalonia：macOS 的橋接量過了（2026-12-23，`prototype/AvaloniaMacBridge`）

AvaloniaOracle 量的是 AutomationPeer（跨平台共用的那一層）。macOS 的 VoiceOver 讀的是再往下一層：
Avalonia.Native 把 peer 轉成 NSAccessibility。這一輪在真的 Mac（macOS 27.2.1、Apple 晶片）上開**真的桌面視窗**，
放同一批 149 支探針（`Probes.cs` 直接編譯 AvaloniaOracle 那一份，不另抄），兩層各讀一次：

- `macprobe`（`Program.cs`）：視窗排好之後印 peer 那一層，格式同 `facts/avalonia-names.txt` ——
  **478 列跟 headless 的凍結表逐列相同**。「headless 量的表在真視窗上不成立」這個疑慮，在 macOS 上可以拿掉。
- `MacAX`（`MacAX/main.swift`）：從系統的 AX 介面讀 `AXIdentifier` 以 `P_` 開頭的元素
  （Avalonia 把 `Name` 當 AutomationId，再當 AXIdentifier），每支印 AXRole／AXTitle／AXDescription／AXValue／
  AXHelp／AXPlaceholderValue／AXTitleUIElement／焦點可不可設，再加底下 4 層。凍在 `facts/avalonia-mac-ax.txt`。
- `node compare.cjs ../AvaloniaOracle/facts/avalonia-names.txt facts/avalonia-mac-ax.txt` 逐支對。

### 量到的

| | macOS |
|---|---|
| 名稱 | **一對一，橋接不改名稱**：控制項的 peer 名稱就是 `AXTitle`，有名稱的全部對上；`AXDescription` 一支都沒用到 |
| 文字（TextBlock、Label、SelectableTextBlock） | 字在 `AXValue`（macOS 靜態文字的慣例），不在 AXTitle。compare 會把這 4 支列成 DIFF，**不是**橋接改了名稱 |
| 能不能用鍵盤到 | 148 支全部跟 peer 的 `IsKeyboardFocusable` 一致（看 `AXFocused` 可不可設） |
| 沒有名稱的 | AXTitle 也是空的。橋接**不會**從內容補一個名稱出來 |
| `PlaceholderText`／`Watermark` | 變成 `AXPlaceholderValue`，**同時**也是 `AXHelp` |
| `ToolTip.Tip` | 變成 `AXHelp` |
| 角色 | Button → AXButton；Expander → AXDisclosureTriangle（標題那顆是子元素 AXButton，名稱同 `stop|` 那列）；TabItem → AXRadioButton／AXTabButton；ListBoxItem → AXRow；TreeViewItem → AXCell；ComboBox、SplitButton → AXPopUpButton；DatePicker、TimePicker、UserControl → AXUnknown |
| 沒看到 | `P_ComboItem`（`IsDropDownOpen="True"` 的下拉項目）：彈出層是另一個視窗，而從 SSH 開起來的視窗不在前景，下拉沒有開出來 → **沒量到，不是量到沒有** |

### 對規則的意思

- 名稱那四組的判定（誰有名稱、誰沒有）**在 macOS 上照樣成立**，不用分平台。
- ⚠ **`PlaceholderText` 與 `ToolTip.Tip` 在 macOS 上不是名稱，但不是沒人念**：VoiceOver 對空的文字欄位會念佔位字，
  停留時會念 help。規則照舊擋（名稱是空的；佔位字打了字就消失、help 要等）。**不要因為「Mac 上聽得到」就放寬** ——
  WCAG 4.1.2 要的是名稱，不是「有聲音」。
- 還沒量：VoiceOver **實際念出來的字**。要使用者自己開 VoiceOver 與「允許用 AppleScript 控制 VoiceOver」（都是系統設定）。
  最想知道的是「沒有名稱、底下有文字子元素」的那幾支：無名的 ToggleSwitch 底下有 On／Off，包 TextBlock 的 MenuItem
  底下有 Open —— AX 上 AXTitle 是空的，VoiceOver 會不會往下念子元素，這一輪說不出來。
  Windows（UIA）、Linux（AT-SPI）見下兩節；NVDA 實際念的字見再下一節（不往下念）。

### 怎麼重跑（Mac 上）

1. 要 .NET 10 SDK。`AVALONIA_TELEMETRY_OPTOUT=1 dotnet build -c Release`，
   然後 `MACPROBE_OUT=<dir>/peers.txt bin/Release/net10.0/macprobe &`，等 `<dir>/peers.txt.ready` 出現（內容是 PID）。
2. 把 `MacAX/main.swift` 編成 `MacAX.app`：`Info.plist` 放 `Contents/`，執行檔放 `Contents/MacOS/MacAX`，`codesign -s - MacAX.app`。
   ⚠ Swift 要用 Xcode 的 toolchain（`DEVELOPER_DIR=…/Xcode.app/Contents/Developer xcrun swiftc`）：2026 年那版
   Command Line Tools 的 `usr/include/swift` 有兩份 modulemap 都定義 `SwiftBridging`，`import ApplicationServices` 編不過。
3. 系統設定 → 隱私權與安全性 → 輔助使用 → 加入 `MacAX.app`。⚠ **加了之後不要重編**：ad-hoc 簽章一換，權限就失效。
4. `open -W -n MacAX.app --args <PID> <dir>/ax.txt`。⚠ 一定要用 `open` 開 .app，不要從終端機或 SSH 直接跑那個執行檔：
   權限算在「負責的程式」頭上，直接跑會算到終端機或 sshd，`AXIsProcessTrusted` 回 false（輸出檔只有一行 `untrusted`）。
5. `touch <dir>/peers.txt.quit` 關窗（沒碰的話 15 分鐘後自己關）。

⚠ 不在 `XamlA11y.slnx` 裡（同其他 prototype），`format` 那一關檢查不到它。

## Avalonia：Windows 的橋接也量過了（2026-12-23，`prototype/AvaloniaWinBridge`）

同一支 `macprobe`（上一節那個，在 Windows 上照樣跑）開真的桌面視窗，Narrator 與 NVDA 讀的那一層是 UI Automation。
`winuia`（`Program.cs`，`System.Windows.Automation` 的 Raw view）從 UIA 讀 `AutomationId` 以 `P_` 開頭的元素，
欄位跟 MacAX 對得上：ControlType、Name、HelpText、Value、Toggle、LabeledBy、能不能用鍵盤到、算不算控制項元素，再加底下 4 層。
凍在 `facts/avalonia-win-uia.txt`，`node compare.cjs ../AvaloniaOracle/facts/avalonia-names.txt facts/avalonia-win-uia.txt` 逐支對。

### 量到的（Windows 11、縮放 125%）

| | Windows |
|---|---|
| peer 那一層 | 真視窗印的 478 列跟 headless 的凍結表**逐列相同**（同 macOS） |
| 名稱 | 149 支**全部一致**，連 TextBlock／Label 也是（UIA 的 Name 就是字，不像 macOS 放在 AXValue） |
| 能不能用鍵盤到、算不算控制項元素 | 149 支全部跟 peer 的 `IsKeyboardFocusable`／`IsControlElement` 一致 |
| 類型 | 大多一對一；Expander → Group、沒有類型的（None）→ Group、ScrollViewer → Pane、ComboBoxItem → ListItem |
| `ToolTip.Tip`、`AutomationProperties.HelpText` | 都變成 HelpText（`P_TipIcon`、`P_HelpIcon` 名稱是空的、HelpText 是 Close） |
| `PlaceholderText`／`Watermark` | 變成 HelpText（三支都是 Search），名稱照舊是空的 |
| 只有值、沒有名稱的 | `P_TextBoxText` 的 Value 是 hello、`P_MaskedTextBox` 是 ___、`P_ComboSelected` 是 First —— 那是**內容**，不是名稱 |
| `P_ComboItem` | 這次**看得到**（macOS 沒量到的那支），而且出現兩次：彈出層一次、清單一次 |
| 沒有名稱、底下有文字的 | 開關的 On／Off 是底下的 Text 元素（控制項元素、內容元素都算），螢幕閱讀器可能往下念到 —— 同 macOS，念不念要另外量 |

### 對規則的意思

- 名稱那四組的判定在 Windows 上**也**照樣成立：兩個平台的橋接都不改名稱、都不從內容補名稱。不用分平台。
- ⚠ 佔位字與 ToolTip 在 Windows 是 HelpText、在 macOS 是 AXPlaceholderValue／AXHelp —— **兩邊都不是名稱**，
  規則照舊擋（同上一節的理由：WCAG 4.1.2 要的是名稱）。
- ⚠ **Value 不是名稱**：`P_TextBoxText` 名稱空、值是 hello。拿 Value 當名稱的話，使用者打的字就變成了欄位的標籤。

### 怎麼重跑（Windows）

1. `AVALONIA_TELEMETRY_OPTOUT=1 dotnet build -c Release prototype/AvaloniaMacBridge`、`dotnet build -c Release prototype/AvaloniaWinBridge`。
2. `MACPROBE_OUT=<dir>/peers.txt prototype/AvaloniaMacBridge/bin/Release/net10.0/macprobe.exe`（背景），等 `<dir>/peers.txt.ready`（內容是 PID）。
3. `prototype/AvaloniaWinBridge/bin/Release/net10.0-windows/winuia.exe <PID> <dir>/uia.txt`。不用任何權限（UIA 不像 macOS 的 AX 要使用者授權）。
4. `touch <dir>/peers.txt.quit` 關窗。

⚠ Windows only、不在 `XamlA11y.slnx` 裡，`format` 那一關檢查不到它。NVDA 與 Narrator **實際念出來的字**見「NVDA 實際念的字」「Narrator 實際念的字」兩節。
`winuia` 另有兩個給那支腳本用的模式：`winuia focus`（印焦點在哪一支探針）、`winuia front <PID>`（把那個視窗叫到前景）。

## Avalonia：Linux 的橋接也量過了（2026-12-23，`prototype/AvaloniaLinuxBridge`）

Orca 讀的那一層是 AT-SPI：Avalonia.X11 透過 `Avalonia.FreeDesktop.AtSpi` 把 peer 交上 D-Bus 的無障礙匯流排。
同一支 `macprobe` 在 GitHub 的 `ubuntu-24.04` 上開真的視窗（Xvfb），`atspi.py`（Python 的 `gi.repository.Atspi`）
從匯流排讀 `AccessibleId` 以 `P_` 開頭的元素（Avalonia 把 `Name` 當 AutomationId，再交成 AccessibleId），
欄位跟 MacAX、winuia 對得上：角色、名稱、描述、說明、文字內容、值、labelled-by、能不能用鍵盤到，再加底下 4 層。
凍在 `facts/avalonia-linux-atspi.txt`（run 51337239127），`node compare.cjs ../AvaloniaOracle/facts/avalonia-names.txt facts/avalonia-linux-atspi.txt` 逐支對。

### 量到的（Avalonia 12.2.2、at-spi2-core 2.52.0）

| | Linux |
|---|---|
| peer 那一層 | 真視窗印的 478 列跟 headless 的凍結表**逐列相同**（第三個平台，同 macOS、Windows） |
| 有名稱的 | 全部一致，連 TextBlock／Label 也是（字就在 name，不像 macOS 放在 AXValue） |
| ⚠⚠ **沒有名稱的** | **AT-SPI 的名稱是類別名**：`Button`、`TextBox`、`ToggleSwitch`、`Expander`、`StackPanel`……peer 名稱是空的 70 支**全部**這樣，只有空白的 `P_ContentSpace` 也變成 `Button`（零寬空白 `P_NameZeroWidth` 照原樣交） |
| 能不能用鍵盤到 | 149 支全部跟 peer 的 `IsKeyboardFocusable` 一致 |
| `ToolTip.Tip`、`AutomationProperties.HelpText`、`PlaceholderText`／`Watermark` | 同時進 description 與 help（`P_TipIcon` 是 `desc=Close help=Close`），名稱照舊是類別名 |
| 值 | TextBox 的字、ComboBox 選到的那一項在 Text 介面（hello、First）；Slider、NumericUpDown、ProgressBar 在 Value |
| 角色 | Button → push button、ToggleButton／ToggleSwitch → toggle button、TextBox → entry、Expander／Group／None → panel、Custom（DatePicker、UserControl）→ unknown、Tab → page tab list |
| `P_ComboItem` | 出現兩次（彈出層一次、清單一次），同 Windows |

### 對規則的意思

- 名稱那四組的判定在 Linux 上**也**照樣成立：三個平台的橋接都不改有名稱的那些。
- ⚠⚠ **但 Linux 上「沒有名稱」不是空的，是類別名** —— Orca 會念「Button 按鈕」，跟 WPF 的項目容器念型別名同一類。
  規則照舊報（類別名不是名稱，WCAG 4.1.2 要的是告訴使用者它做什麼），訊息講的「沒有名稱」在 Linux 上念出來是類別名。
- ⚠ **以後要寫讀 AT-SPI 的產出端，不能把這個名稱當成「有名稱」**：照字面讀，每一個控制項都有名稱，
  名稱那四組會全部變綠。要拿 peer 那一層（或拿名稱跟類別名比）才分得出來。

### 怎麼重跑（Ubuntu 24.04）

1. 裝 `xvfb at-spi2-core python3-gi gir1.2-atspi-2.0` 與 .NET 10 SDK。
2. `bash prototype/AvaloniaLinuxBridge/run.sh <輸出資料夾>`：它自己 build、開 Xvfb、開新的 D-Bus session、開無障礙匯流排、
   把 `org.a11y.Status` 的 `IsEnabled` 打開（⚠ **Avalonia 看到它才啟動 AT-SPI**，沒打開的話整棵樹不在匯流排上）、
   開 macprobe、跑 `atspi.py`、關窗。輸出 `peers.txt`（peer 那一層）與 `atspi.txt`。
3. 這次是在 GitHub 的機器上跑的：開一個只在自己分支 push 時跑的臨時 workflow（checkout、setup-dotnet 10、apt 裝上面那四個、跑 run.sh、
   把三個檔 cat 到 log），讀完刪分支。**不進 CI**：要虛擬螢幕與無障礙匯流排，而且不在 `XamlA11y.slnx` 裡，`format` 那一關檢查不到。

⚠ 第一次跑 exit 2：找 at-spi-bus-launcher 用 `ls 兩個路徑 | head`，配 `pipefail` 時其中一個不存在就整支停 —— 改成逐一 `[ -x ]`。

### Orca 實際念的字：量不到（2026-12-24，試了五次，收手）

想照 NVDA、Narrator 那兩節的做法，在 GitHub 的 `ubuntu-24.04` 上讓 **Orca 46.1** 走一圈。腳本留著：
`prototype/AvaloniaLinuxBridge/orca.sh`（run.sh 的環境再加 openbox 與 `orca --replace -d braille -d braille-monitor --debug-file=…`）、
`orca-walk.py`（xdotool 按 Tab、從 AT-SPI 問焦點在哪一支探針、從 Orca 的除錯紀錄讀 `SPEECH OUTPUT`）、
`atspi-events.py`（另開一個 AT-SPI 監聽，記每一個焦點事件，當對照）。apt 要多裝 `orca speech-dispatcher xdotool openbox`。
跑法跟 Linux 那一節一樣：只在自己分支 push 時跑的臨時 workflow，讀完刪分支（`tmp/orca` 已刪）。

量到的：

- **Avalonia 有送焦點事件**：`atspi-events.py` 每按一下 Tab 都收到 `object:state-changed:focused`（push button，macprobe 的 pid）。
- 視窗是 active 的：探針視窗的 frame 帶 `active`，`xdotool getactivewindow` 也指著它。
- **Orca 只念了兩句**：「Screen reader on.」與「MacProbe frame.」。第一次按 Tab 它收到按鍵（`KEYBOARD_EVENT … Tab`、`CONSUME: False No handler`、
  `DEFAULT: Interrupting presentation`），**之後一個事件都沒處理**，紀錄只剩每分鐘一次的快取清理；整份紀錄只有 11 個 `EVENT MANAGER: object` 事件。
- 前幾次紀錄寫「Unable to find active window」「Locus of focus is None」；關掉點字（第五次）之後找得到 active window，結果一樣。

**查到這裡為止**：分不出是 Orca 46 跟 Avalonia 的 AT-SPI 實作搭不起來（事件丟在 Orca 的過濾條件裡），還是虛擬機器的環境（沒有音效、speech-dispatcher 的假輸出）讓 Orca 停在中斷語音那一步。
再追要換 Orca 版本或讀它 `event_manager` 的原始碼，每次約 10 分鐘、不保證有結果，所以收手。

⚠ **規則不因此改**：Orca 讀的是上面量過的 AT-SPI 那一層（有名稱的照交、沒有名稱的交類別名），NVDA 與 Narrator 兩個都量到「沒有名稱就只念角色、不往下念」。
Orca 念出不同的字也改不了「沒有名稱就報」這條。哪天要再試，先在一台有桌面的 Ubuntu 上手動開 Orca 確認它念得出 Avalonia 的按鈕，再回來自動化。

## Avalonia：NVDA 實際念的字（2026-12-23，`prototype/AvaloniaWinBridge/nvda-avalonia.mjs`）

上一節量的是 UIA 交出什麼，這一節量**螢幕閱讀器念出什麼**。同一支 `macprobe` 開真視窗，guidepup 開 NVDA（2026.1.1、英文），
從第一支探針開始一直按 Tab，每按一下就用 `winuia focus` 問 UIA 焦點在哪（最近的 `P_` 祖先）—— **焦點在哪一支是問出來的，不是從念的字猜的**。
焦點離開 macprobe 就停手、不再按鍵。走完一圈 170 站，凍在 `facts/avalonia-nvda-en.json`（每一站：探針、焦點元素自己的 AutomationId、類型、念了什麼）。

### 量到的

| | NVDA 念的 |
|---|---|
| 有名稱的 | 就是 UIA 的名稱：「Save, button」。`_Save` 念「Save」（NVDA 預設的符號等級不念底線）；MenuItem 的存取鍵念成快捷鍵「Open, O」 |
| ⚠⚠ **沒有名稱的** | **只念角色**：「button」「edit」「check box, not checked」「toggle button, not pressed」「menu item」「tree view item」「list item」 |
| ⚠⚠ 沒有名稱、底下有字的 | **不往下念**：無名的 ToggleSwitch（底下有 On／Off）念「toggle button, not pressed」；包 TextBlock 的 MenuItem（底下有 Open）念「menu item」；StackPanel 標題的 TabItem 念「tab」。macOS 那一節留著沒答的問題，Windows／NVDA 這邊的答案是**不會** |
| `ToolTip.Tip`、`AutomationProperties.HelpText`、`PlaceholderText`／`Watermark` | 接在角色後面當描述念：「button, Close」「edit, Search」（同 WPF 的坑 44）。名稱還是空的 |
| 值 | 「edit, hello」「combo box, First, collapsed」「slider, 0」 |
| 容器 | 焦點從外面進來時先念容器：「tab control.」「tree view.」「Files, list.」「spin button.」「calendar.」 |
| ⚠ `Expander` | 名稱只寫在 Expander 上時，標題那顆鈕自己沒有名稱，但焦點進來時 NVDA 先念 Expander：「Details, grouping, collapsed. toggle button, not pressed」（`P_ExpanderNameOnly`、`P_ExpanderLabeledBy`） |
| ⚠ `DatePicker`／`TimePicker` | Tab 停在框架的欄位鈕上，念「day, button」「hour, button」。**寫在 DatePicker 上的名稱（`P_DatePickerNamed` 的 Birthday）沒有念出來** |
| `CalendarDatePicker` | 停在裡面的文字框：「button, collapsed. edit, less yyyy slash M slash d greater」—— 念的是預留字，不是名稱 |

### 對規則的意思（這一輪規則一個字都沒改）

- 「沒有名稱」的那些報得對：NVDA 只念得出角色。ToolTip 不是名稱也對：它念得出來，但只當描述。
- ⚠ **`Expander` 的名稱是擋著**（當時的理由是「螢幕閱讀器會不會念 Expander 那一層沒量」，2026-12-24 改成量到的事實）。NVDA 這邊量到了：會念，但只在焦點從外面進來時，
  而且那顆鈕自己還是沒有名稱（Axe 與 WCAG 4.1.2 看的是那顆鈕）。Narrator 也念（見下一節）；Orca、VoiceOver 沒量。決定見下一節最後。
- ⚠ **`DatePicker`／`TimePicker` 算「自己有名稱」**（框架給的欄位名）。NVDA 這邊量到：名稱寫在選擇器上不會被念出來，念的是「day」「hour」。
  規則說「寫了名稱 → 通過」在 NVDA 上不成立。決定見下一節最後。

### 怎麼重跑（Windows，會出聲、搶焦點，約 5 分鐘，先講）

1. build `prototype/AvaloniaMacBridge` 與 `prototype/AvaloniaWinBridge`（同上一節）。
2. `node prototype/AvaloniaWinBridge/nvda-avalonia.mjs <guidepup 的 node_modules> <macprobe.exe> <winuia.exe> <輸出.json> en`。
   NVDA 已經在跑就 exit 2；視窗叫不到前景 exit 3；焦點跑掉 exit 4。NVDA 啟動時彈出的「設定」由 `prototype/reader-popups.ps1` 關掉（本來就開著的不動，坑 156）。
3. 跑完 `git diff` 看念法有沒有變。

⚠ **第一次跑，一則 Windows 通知被念進其中一站**（那一站的字變成通知的內容，而那是使用者的私人訊息）。那一次整份丟掉重跑；
凍結之前要確認每一站的字裡沒有「notification」或通知的內容。要避免就請使用者先開「勿打擾」（那是系統設定）。
⚠ 第一版用「這一站看過了」判斷繞完一圈，結果停在月曆裡：日期鈕沒有 id，上個月的 29 跟這個月的 29 撞在一起。改成「回到第一站」才算繞完。
⚠ 只跑了英文：念法的問題（往不往下念、描述念不念）跟語言無關，WPF 那支跑兩種語言是因為要對中文念法（坑 48）。

## Avalonia：Narrator 實際念的字（2026-12-24，`prototype/AvaloniaWinBridge/narrator-avalonia.ps1`）

NVDA 那一節的兩件事（DatePicker 的名稱不念、Expander 的名稱會念）只量了一個螢幕閱讀器，所以換 Narrator 再走一次。
同一支 `macprobe`、同一個走法（按 Tab、`winuia focus` 問焦點在哪一支探針、焦點離開就停手），走完一圈 **170 站，跟 NVDA 那份逐站對得上**，
凍在 `facts/avalonia-narrator.json`（欄位同 `avalonia-nvda-en.json`）。Narrator 用的是系統語言（這台是 zh-TW），所以狀態詞是中文。

### 怎麼拿到 Narrator 念的字

Narrator 沒有自動化 API（guidepup 不支援）。試過、不行的：**語音回顧**（Narrator 鍵 + Alt + X）真的開得出視窗（`NarratorSpeechRecapDialog`），
但裡面的 XAML island 對外一個元素都不給 —— .NET 的 UIA、原生 IUIAutomation（TlbImp 從 `UIAutomationCore.dll` 產 interop）、
從視窗或兩個子視窗讀、raw 或 control view，都只到空的 Pane。
行得通的：每按一下 Tab，按 **Narrator 鍵 + Ctrl + X**（把剛念的最後一句複製到剪貼簿）再讀剪貼簿。

### 量到的

| | Narrator | NVDA |
|---|---|---|
| 有名稱的 | 就是 UIA 的名稱：「Save, button」 | 一樣 |
| 沒有名稱的 | 只念角色：「button」「edit」「menu item」 | 一樣 |
| 沒有名稱、底下有字的（無名 ToggleSwitch、包 TextBlock 的 MenuItem、StackPanel 標題的 TabItem） | **不往下念**：「button, 關閉」「menu item」「tab item」 | 一樣 |
| `ToolTip.Tip`、`HelpText`、佔位字 | 當描述念：「button, Close」「edit, Search」 | 一樣 |
| ⚠⚠ 名稱寫在 `DatePicker` 上（`P_DatePickerNamed`） | **念出來**：「Birthday custom, day, button」 | 不念：「day, button」 |
| 名稱只寫在 `Expander` 上（`P_ExpanderNameOnly`、`P_ExpanderLabeledBy`） | 念：「Details group, button, 關閉」 | 念：「Details, grouping, collapsed. toggle button…」 |
| 只有一個空白的內容（`P_ContentSpace`） | 「空格, button」 | 「, button」 |
| `_Save` | 複製出來是 `_Save`（語音念不念底線，這個方法分不出來） | 「Save」 |
| 單一個大寫字母 `A` | 「大寫字 A」 | 「A」 |

### 對規則的意思（這一輪規則一個字都沒改）

- 「沒有名稱」、「不往下念」、「ToolTip 不是名稱」三件，兩個螢幕閱讀器一致，規則報得對。
- ⚠ **`DatePicker`／`TimePicker`：兩個螢幕閱讀器意見相反。** 規則把寫在上面的名稱算成有效 —— Narrator 支持、NVDA 不支持。
- ⚠ **`Expander`：兩個都會在焦點進來時念外層的名稱。** 規則現在擋著；可以考慮放寬，但標題那顆鈕自己還是沒有名稱（Axe 與 WCAG 4.1.2 看的是那顆鈕）。

### 2026-12-24 定了：兩件都維持判定，只改說法（使用者照建議定的）

| | 判定 | 為什麼 |
|---|---|---|
| `DatePicker`／`TimePicker` 寫了名稱 | **照舊算有名稱**（通過） | 兩個螢幕閱讀器意見相反，改成報錯等於拿 NVDA 一家的行為去判全部；Narrator 念得出來 |
| 名稱只寫在 `Expander` 上 | **照舊擋著**，理由句換成量到的事實 | 兩個都念，所以「沒量過」是假話；但焦點停的那顆鈕自己沒有名稱，Axe 與 WCAG 4.1.2 看的是那顆鈕，所以不放成通過 |

⚠ 這兩個決定靠的是 **Windows 上的兩個螢幕閱讀器**。Orca、VoiceOver 量出相反的答案時再回來看。
⚠ Expander 那句的理由只改字，**判定、計數器、可解析率一個都不動**（只有 `blockedReasons` 裡那一條的字變）。

### 怎麼重跑（Windows，會出聲、搶焦點、**清掉剪貼簿**，約 10 分鐘，先講）

1. build `prototype/AvaloniaMacBridge` 與 `prototype/AvaloniaWinBridge`（同上一節）。
2. 請使用者先開「勿打擾」（Narrator 會把通知念出來，而通知會落進複製的那一句）。
3. `powershell -NoProfile -STA -ExecutionPolicy Bypass -File prototype/AvaloniaWinBridge/narrator-avalonia.ps1 -ProbeExe <macprobe.exe> -Winuia <winuia.exe> -Out <輸出.json>`。
   剪貼簿上的文字會先存起來、跑完放回去；圖片或檔案放不回去，所以預設拒絕（exit 2），加 `-DiscardClipboard` 才會清掉它。
   Narrator 已經在跑 exit 2；視窗叫不到前景 exit 3；焦點跑掉 exit 4；Narrator 沒起來 exit 5；**念到通知 exit 6、什麼都不寫**。
   ⚠ **結束時用 Narrator 自己的快捷鍵關它（Insert+Esc），再查一次程序還在不在**；還在就在 stderr 大聲說、不回 0（寫完了是 exit 7）——
   `Kill()` 會被拒（權限），以前的 `try { $p.Kill() } catch {}` 把錯吞掉，Narrator 開了一整天。跑完一定看一眼 stderr。
   Narrator 啟動時跳出來的「朗讀程式」首頁由 `prototype/reader-popups.ps1` 縮小（關掉的話 Narrator 會跟著結束），做了什麼印在 stderr（`reader-popups: minimised …`，坑 156）。
4. 跑完 `git diff` 看念法有沒有變（`pid` 每次不同）。

⚠ **念到通知就停，不要手改紀錄**：第一次試跑，一站混進了 Windows 通知（那次是 Claude app 自己的通知標題）。那種內容不能進 repo，
而手動刪掉一段等於改量測，所以腳本看到「通知」或 notification 就整份不寫，開勿打擾重跑。
⚠ 複製出來的那一句會帶兩種跟探針無關的行，腳本照字面拿掉並印出筆數（這次 20 行）：Narrator 對上一次複製的確認「已複製最後一個片語到剪貼簿」，
以及焦點進文字框時輸入法報的「中文／英文輸入模式」。這兩句是 zh-TW Narrator 的字樣，換語言要補。
⚠ UIA 的 `SetFocus` 叫不動視窗（「目標項目無法接收焦點」），要 `ShowWindow` 縮小再還原。
⚠ PowerShell 5.1 讀沒有 BOM 的檔會當 Big5（坑 16），所以腳本是純 ASCII，中文字樣用 `\u` 寫。
⚠ PowerShell 叫不動原生 UIA 的 COM 方法（`FindAll` 找不到），要包在 `Add-Type` 的 C# 裡 —— 試語音回顧時踩到的，腳本裡已經用不到。

## .NET MAUI：名稱那四組接上（只量了 Windows，2026-12-22）

`Rules/MauiNameRule.cs`，名稱從哪裡來在 `Analysis/MauiNames.cs`。真值是 `prototype/MauiOracle`：一個 WinUI 3 視窗裡放 MAUI 的控制項
（`Probes.xaml`），從外面讀 UIA 樹；`powershell -File prototype/MauiOracle/read-names.ps1` 比對、`-Update` 重貼 `facts/maui-names.txt`
（0 = 一樣、1 = 漂移、2 = 跑不起來）。建置要 MAUI 的 NuGet 套件（約 325 MB，這台機器放在 scratchpad 的獨立資料夾，`NUGET_PACKAGES` 指過去）。
`MauiNameTests.Every_probe_agrees_with_the_oracle` 把 `Probes.xaml` 整份交給規則逐支對（兩個方向都釘），清單的項目另一條對。

### 量到的（MAUI 10.0.130，Windows）

| | 結果 |
|---|---|
| `SemanticProperties.Description` | 蓋過一切；`""` 算沒寫、`" "` 算數 |
| 舊的 `AutomationProperties.Name`／`LabeledBy`／`HelpText` | **什麼都不做** |
| `ToolTipProperties.Text` | 不是名稱；`SemanticProperties.Hint` 只給 HelpText |
| Button | `Text`；只有 `ImageSource` 是空的 |
| ImageButton、CheckBox、Switch、Slider、DatePicker | 沒有自己的名稱 |
| TimePicker | 自己有名稱（框架的在地化字串，不比字串內容） |
| RadioButton | 字串或單一個 `Label` 是名稱；版面（Grid、`*StackLayout`…）是空的 |
| Entry、Editor、SearchBar | `Placeholder`（SearchBar 在裡面那個 Edit，Group 自己是空的）；`Entry` 的 `Text` 不是 |
| Picker | `Title` |
| Stepper | 自己不在樹上，兩顆鈕念「-」「+」 |
| `IsInAccessibleTree="False"`、`IsVisible="False"` | 不在樹上 |
| CollectionView／CarouselView ＋ ItemTemplate | 每一項念 `Microsoft.Maui.Controls.Platform.ItemTemplateContext`，**除非範本最外層有 Description**（量了十種最外層） |
| 同上，最外層是 SwipeView | 念資料的 ToString（不判） |
| ListView | 念資料（不判） |

### 門（照順序）

別的命名空間的同名 → Blocked；在 ControlTemplate／Style／Setter 裡 → Blocked；`IsInAccessibleTree` False → 不是候選（綁定 → NotJudged）；
`IsVisible="False"` → 不是候選；沒量過的型別（`MauiNames.Unmeasured`）→ Blocked；專案樣式可能設 `NameProperties` 之一 → Blocked；
自己設 `ControlTemplate` → Blocked；然後照表判。清單項目另一段（item-names）：範本是資源找不到 → Blocked、最外層不是 MAUI → Blocked、
最外層有 Description（綁定也算）→ Pass、最外層有樣式 → Blocked、SwipeView → NotJudged、不在量過的那十種 → Blocked。

### ⚠⚠ 樣式要分範圍，而這是語料量出來的

第一版把所有 MAUI 檔裡的隱含樣式混在一起：dotnet/maui 的一個測試頁（`Maui34039.xaml`）在 `<Button.Style>` 裡設了 `ImageSource`，
**整個 repo 的 Button 全部被擋**（control-names 3,591 個候選裡 2,208 個擋著）。maui-samples 同一件事 1,183 個。
現在照 MAUI 的資源查找：頁面 `X.Resources` 裡的只管 X 底下、`App.xaml` 與獨立 `ResourceDictionary` 管它所在的專案（`Resw.ProjectOf`，最近的專案檔）、
`<Button.Style>` 裡的只管那一顆。修完 dotnet/maui 2,208 → 415、maui-samples 1,183 → 139。具名樣式同範圍找不到才退回整個掃描範圍（多算只會多擋）。
觸發器、視覺狀態裡的 Setter 也算（執行時會換字）。

### 那道 exit 3 的門照舊

其餘七組是對 WPF 量的，MAUI 的檔照舊是外來檔，純 MAUI 專案 exit 3，理由講「4 組跑了、7 組沒跑」（`MauiRules.Ran` 是真相源）。
⚠ 2026-12-23 其餘七組也接上了，分母也動了（以 Windows 為目標的專案才算），見「.NET MAUI：其餘七組接上」。
Android、iOS、Mac Catalyst 走別的 handler，**這台機器量不了**，所以每一句訊息都帶「on Windows」。

### 語料

主語料只有 livecharts2（119 個 MAUI 檔）與 scottplot（5 個）有 MAUI：livecharts2 +3 筆（兩個沒有 `Title` 的 `Picker`、一個 `Slider`），其餘不變。
另外 7 個 MAUI 專案（dotnet/maui、maui-samples、CommunityToolkit.Maui、MAUIsland…，3,348 個檔）不在凍結表裡，只拿來抽樣看：
Slider／CheckBox／Switch／ImageButton 沒有 Description、Entry 沒有 Placeholder、CollectionView 的項目念型別名是最多的幾種，抽到的都對。

### 第二輪：工具列、選單、TableView、滑動項目（2026-12-22）

第一輪留了十種「沒量過」一律擋著，語料上那 7 個 MAUI 專案擋了 726 處。這一輪量掉九種，剩 `MenuItem`（格子的 ContextActions，要在項目上按右鍵才出來）。

⚠⚠ **探針頁改成真的 MAUI App 才量得到工具列。** 第一版是嵌入 API（`ToPlatformEmbedded` 把 MAUI 的頁面轉成 WinUI 元素塞進 WinUI 視窗），
那樣 `ToolbarItem`、`MenuBarItem` **一個節點都沒有**（同一頁的 Label 讀得到）。現在 `App` 是 `MauiWinUIApplication`，視窗裡是
`NavigationPage(BarProbes)`，`BarProbes.xaml` 的內容是 `Probes.xaml`。**原本 181 列一列都沒變**，所以第一輪的答案就是真 App 的答案。
`MAUIORACLE_SHELL=1` 改放進 Shell：工具列與選單列手對過一次，答案一樣（沒凍）。

| 量到的 | 怎麼接 |
|---|---|
| `ToolbarItem`（AppBarButton）：**只有 `Text`**；`Description`、`AutomationProperties.Name`、`ToolTipProperties.Text` 都沒作用；只有圖示的是空的 | `MauiSource.TextOnly`；訊息不說「去用 Description」（`Missing(…, own: true)`） |
| `Order="Secondary"` 收在「其他選項」裡，沒打開就不實體化 | 擋著，跟 SwipeItem 同一句 |
| `MenuFlyoutItem`／`MenuFlyoutSubItem`／`MenuBarItem`：只有 `Text`，`Description` 沒作用；右鍵選單與選單列（從 UIA 打開）兩處都量了 | `TextOnly` |
| `SwipeItem`／`SwipeItemView`：叫 `SwipeView.Open` 之後還是不在樹上；SwipeView 自己也沒有節點 | `MauiNames.Unrealizable` → 擋著，理由講「量了，上不了樹」 |
| `TableView`：沒有 Description 念 `Microsoft.Maui.Controls.TableRoot`（`TableRoot Title` 不算） | `MauiSource.Table`：報 list-names，`spokenName` 是那個型別名 |
| `TableView` 的**每一格**念自己的型別名，`Text`、`Detail`、`Description` 都不算 | 一個 TableView 報一次 `item-type-name`；**沒有屬性修得好**，訊息就這樣講 |
| `EntryCell` 的輸入框念 `Microsoft.Maui.Controls.EntryCell`，`Label`、`Placeholder` 都不是 | input-names；TableView 外面的格子沒量、擋著；寫了 Description 的沒量、擋著 |
| `IndicatorView` 沒有 Description 就不在樹上 | 不是候選 |
| 項目範本最外層 `Entry`、`Rectangle`、`FlexLayout`、`AbsoluteLayout`、`ScrollView` 念型別名 | 進 `TypeNameRoots` |
| 專案自己的 ContentView 子類別當最外層：沒 Description 念型別名，有的話念它 | 寫了 → Pass（本地值贏）；沒寫 → 擋著（那個類別可能自己設，這支不跟類別） |

⚠ **選單的項目與格子 MAUI 不交 AutomationId 給 UIA**（只有 EntryCell 交給裡面的輸入框），所以凍結檔照順序記：
`menu|flyout[i]`、`menu|bar[i]`、`menu|baropen[i]`（第一個選單列項目打開之後），加一列 `menu|[count]`；格子從 `item|C_Table` 讀。
`MauiNameTests.Every_menu_probe_agrees_with_the_oracle` 照同一個順序一支一支對，支數不一樣就紅（順序對不上）。
⚠ 「關著就不實體化」的東西由 `Probes.xaml.cs` 載入後打開（SwipeView.Open、右鍵選單 `ShowAt`），然後寫 `%TEMP%\mauioracle-ready.txt`；
腳本等那個檔才讀 —— 沒有它，「還沒打開」跟「打開了也不在樹上」長得一樣（坑 98 的形狀）。選單列是腳本自己用 `ExpandCollapsePattern` 打開的，**放在最後**：
它一打開，右鍵選單就關了。

語料：主語料一個數字都沒變（livecharts2、scottplot 沒有這幾種）。另外 7 個 MAUI 專案：「沒量過」擋著 726 → 26，新的「上不了樹」222，
finding +73（TableView 與格子、EntryCell、只有圖示的工具列鈕、`Text="?"` 這種只有符號的），抽樣開原始檔都對。
變異驗過九個（TextOnly 認 Description、上不了樹講成沒量過、拿掉 Secondary 那道、拿掉格子、TableView 念空的、ScrollView 不算、
TableView 外的 EntryCell 照判、工具列給「去用 Description」的建議、專案控制項寫了 Description 照擋），每一個都至少紅 1 條。

### 第三輪：格子的 ContextActions（2026-12-23）

語料上 26 處 `MenuItem`：20 處在 `TextCell`／`ViewCell` 的 `ContextActions`，6 處在 Shell。量的是前者（`C_CtxCells`，凍成 `menu|cell[i]`）。

⚠⚠ **選單平常根本不存在。** `CellControl`（MAUI 的 Windows 格子）不掛 `ContextFlyout` 也不掛 attached flyout，
右鍵（`RightTapped`）時才由 `OpenContextMenu(Point)` 現做一個 `MenuFlyout` 打開。所以 `Probes.xaml.cs` 用反射呼叫的就是那個方法 ——
右鍵走的同一條路。⚠ 第一版找「有 ContextFlyout 的元素」，找到的是 **TextBlock 自己的複製選單**（WinUI 的 TextBlock 預設就帶一個）；
現在只認 `MenuFlyout`。找不到就寫 `menu|cell[none]|-|none`，不是「選單沒有項目」。
⚠ 它一打開右鍵選單就關了，而選單列打開的那一份也要先 `Collapse`（不然 cell 那幾列讀到的是選單列的項目 —— 第二次跑真的讀到了）。
所以腳本把別的都讀完才寫 `%TEMP%\mauioracle-cell-go.txt`，頁面打開之後寫 `mauioracle-cell-ready.txt`（內容是從哪個元素打開的）。

量到的：每一項只綁 `Text`（跟 `MenuFlyoutItem` 一樣，`MauiSource.TextOnly`）；`Description`、舊的 `AutomationProperties.Name` 沒作用；
只有圖示的是空的；`IsDestructive` 不影響。**只有寫在 `*.ContextActions` 底下的照這一格判**（Shell 的第四輪另外量了，答案不一樣，見下一節）。
`MauiNames.Unmeasured` 因此是空的 —— 留著當安全網，不要刪。

語料（另外 7 個 MAUI 專案）：26 處裡 14 處通過、6 處的字是綁定、6 處是 Shell（擋著）；0 筆新 finding、退出碼都沒變。主表的 MAUI 檔沒有 `MenuItem`。
變異驗過四個（Shell 的也照判、`MenuItem` 照 Button 那一格認 Description、不算互動元件、照舊當沒量過），每一個都至少紅 2 條。

### 第四輪：Shell 的側邊選單（2026-12-23）

語料上那 6 處 Shell 的 `MenuItem`。`ShellProbes.xaml`（`MAUIORACLE_SHELLMENU=<variant>` 開那一頁，`ShellProbes.xaml.cs` 依 variant 換畫法），
`powershell -File prototype/MauiOracle/shell-menu.ps1` 五種各開一次、照順序讀選單的 `ListItem`（AutomationId 是 `navItem`），比對 `facts/maui-shell.txt`（`-Update` 重貼）。
第 0 項是 `ShellContent` 的正向對照，讀到的第一項不是它就 exit 2；`[count]` 那一列讓「選單沒打開」不會讀成「沒有項目」。
`MauiShellTests.Every_shell_menu_probe_agrees_with_the_oracle` 把 `ShellProbes.xaml` 原樣（加上那兩種範本）交給規則逐支對。

| variant | 量到的 |
|---|---|
| `locked`（XAML 寫的，一直開著）／`flyout`（桌面預設，頁面自己 `FlyoutIsPresented = true`） | 逐列相同：只認 `Text`；`Description`、`AutomationProperties.Name`、`ToolTipProperties.Text` 沒作用；**沒有字的念 `Microsoft.Maui.Controls.Platform.ShellFlyoutItemView`**；`Text=" "` 是那個空白；停用的照樣在 |
| `disabled`（`FlyoutBehavior="Disabled"`） | 0 項 |
| `template`（`Shell.MenuItemTemplate` = Grid ＋ Image ＋ 綁 Text 的 Label） | 每一項念型別名 |
| `template-desc`（同上，Grid 綁 `Description="{Binding Text}"`） | 名稱是那一項的 Text；**沒有 Text 的念回型別名** |

判定（`MauiNameRule.ShellItem`）：`MenuItem` 是 MAUI 的 `Shell` 的直接子元素（或在 `Shell.Items` 裡）才走這條，其餘照舊 `OtherMenuItemHint`；
Shell 自己寫了字面的 `FlyoutBehavior="Disabled"` → 不是候選（綁定的照判：出現的時候就要有名稱）。
沒換範本 → `Text` 有字照判、沒字報「念型別名」（`spokenName` 是那個型別名，提示句分「寫了 Description 之類」「只有圖示」「什麼都沒有」三種）。
換了範本 → 最外層 `Description` 字面值 Pass、`{Binding Text}`／`{Binding Path=Text}` 照那一項的 Text 判、綁別的擋著；沒 Description 的最外層只有 `Grid` 量過（報型別名），
其餘、`MenuItemTemplate` 是屬性值（綁定、資源）都擋著。

⚠ **展開鈕不從 UIA 按**：它的 AutomationId 是 `OK`、名稱是在地化字串（「開啟導覽」），第一版找 `TogglePaneButton` 找不到。改成頁面自己設 `FlyoutIsPresented`，
跟使用者按開是同一個狀態。⚠ 綁定的 Description 一律算 Pass（清單項目範本那一條的寫法）在這裡是錯的：Shell 範本的資料就是那個 `MenuItem`，
`template-desc[3]`（只有 Description、沒有 Text）量到型別名 —— 真值測試第一次跑就抓到。
⚠ 語料上那幾段 `MenuItemTemplate`、`FlyoutBehavior="Disabled"` 幾乎都在 XML 註解裡（egmaui 範本的說明文字），grep 會數到；真的範本只有一處，而且是綁定的。

語料：主表一個數字都沒變；另外 7 個 MAUI 專案的 6 處：TestApp、Issue19831、Issue24203 ×2、Xaminals 通過，ShellFlyoutControlPage ×2 擋著（範本綁定）。0 筆新 finding。
變異驗過十一個（Disabled 不認、`Shell.Items` 不認、不認 Shell、沒字報空名稱、Description 當名稱、範本不看、Grid 那道門、`BindsText` 永遠真、綁定一律通過、提示句不分、
Disabled 的門拿掉），每一個都至少紅 1 條。

### 還沒量的

Android、iOS、Mac Catalyst；Shell 範本最外層 `Grid` 以外的種類、專案自己的 Shell 子類別、樣式設的 `MenuItemTemplate`；`SwitchCell` 裡那顆開關自己的名稱（傾印看到是空的，沒凍、沒報 —— 格子那一筆已經在 TableView 上）；
`DataTemplateSelector`；`EntryCell` 上的 `Description`。

## .NET MAUI：其餘七組接上（只量了 Windows，2026-12-23）

規則：target-size 照用 `SizeRule`（`Fw.Maui`，值從 `MauiNameRule.SizeValue` 讀、門是 `SizeGate`／`Transformed`），
鍵盤在 `Rules/MauiKeyboardRule.cs`，名稱含畫面的字在 `Rules/MauiVisibleTextRule.cs`，名稱一樣在 `Rules/MauiSameNameRule.cs`；
表在 `MauiNames`（`SizeTargets`、`ThemeMinimum`、`TabStops`、`NotTabStops`）。
真值是 `prototype/MauiOracle/Measure.xaml`（`MAUIORACLE_MEASURE=1` 開那一頁），`powershell -File prototype/MauiOracle/measure.ps1` 比對、
`-Update` 重貼 `facts/maui-measure.txt`（286 列；`-NoBuild` 只在確定 exe 是新的時候用，坑 102）。
`MauiMeasureTests` 拿凍結檔逐列對：`size|` 對下限與候選表（兩個方向）、`pos|` 對間距、`tab|`／`act|` 對兩張鍵盤表（兩個方向），
並把整份 `Measure.xaml` 交給規則，每一支量到停不到的點擊探針都要報 `mouse-only`。

### 量到的

| | 結果 |
|---|---|
| 明寫 `WidthRequest="20" HeightRequest="20"`（`Sz_*`） | CheckBox 120×32、RadioButton 120×20、Entry／Editor 64×32，其餘就是 20×20 |
| 另寫 `MinimumWidthRequest="32" MinimumHeightRequest="26"`（`SzMin_*`） | 全部 32×26：本地的 Minimum*Request 贏過主題 |
| 擺在 10×10 的 Grid 格子（`SzGrid_*`） | 跟 `Sz_*` 一樣：格子不卡明寫的大小 |
| 兩顆 20 寬的鈕（`Gap_*`） | StackLayout 家族 `Spacing` 預設 0；`Spacing="3"` ＋ 兩邊 Margin 5、2 = 10；FlexLayout 0 但會換行換方向，不判 |
| 真的按 Tab（`tab|`） | 13 種停得到（Stepper 自己與裡面那兩顆鈕各記一列）；`TimePicker`、`SearchBar` 停在裡面那一個 |
| 掛 Tap／Pointer 辨識器的（`act|`） | Label、Span、Image、Border、Frame、BoxView、ContentView、各種版面 → UIA 上不是控制項；ScrollView、SwipeView、Rectangle、Ellipse、GraphicsView → 焦點進不去。**一個都停不到** |
| 焦點（`focus|`） | 15 種看得見，`Stepper` 外框那一格不變（框架自己的，專案改不了，所以不是候選）；MAUI 10 沒有 `IsTabStop`、`TabIndex`，也沒有關掉焦點框的開關 |
| 名稱與畫面的字（`name|`、`drawn|`） | Button 畫 `Text`、RadioButton 畫字串 `Content`（`TextTransform` 照轉）；名稱是 `Description`（有寫的話） |

### 門與取捨

- **target-size**：沒寫大小的不是候選；寫了 Minimum*Request（或樣式可能設）就沒有下限 —— 樣式可能設時那個方向讀不準，是 NotJudged 不是 Pass
  （`A_style_that_may_set_the_minimum_makes_the_size_unknown`）。`Scale`、`Rotation`… 在自己或祖先上 → NotJudged；範本與樣式裡 → NotJudged；
  自己設 `ControlTemplate` → Blocked。只有 StackLayout 三種算面板。
- **mouse-only**（照 Avalonia 那一支的門序）：真的控制項不是候選；不在 `NotTabStops` 的型別 → Blocked；停用、藏起來、根元素、拖曳類手勢、包著真的控制項、
  清單範本、在真的控制項裡、範本零件、同一個動作有鍵盤到得了的控制項 → 不報；code-behind 碰 `KeyDown`、`HandlerChanged`、`PlatformView` → Blocked。
- **tab-order**：只有舊版寫的 `IsTabStop="False"` 進得來，Blocked（那一版沒量過）。**silent-stops、focus 沒有候選**：MAUI 沒有讓非控制項停下來的開關，也沒有關焦點框的開關。
- **name-differs／same-name**：只比 `Comparable` 的（MAUI 命名空間、不在範本、沒換 `ControlTemplate`、沒寫 `IsInAccessibleTree`、專案樣式沒碰名稱）；
  觸發器、視覺狀態、`IsVisible`／`IsEnabled` 不是寫死 True、樣式設那兩個、code-behind 會改 → 不比。

### 分母：以 Windows 為目標的專案才算（2026-12-23，使用者照建議定的）

十一組都跑，但只在 Windows 上量過，而 MAUI 的使用者多半也要上 Android／iOS（那兩邊走別的 handler）。比照 Avalonia 只算 FluentTheme 底下的：
**往上最近的專案檔把 Windows 當目標**的 MAUI 檔才算進分析得到的那一份（`AuditResult.MauiMeasured`，`Project.TargetsWindows`）。
判斷是那個資料夾裡任何一份專案檔的 `TargetFramework`／`TargetFrameworks` 寫了 `-windows`；範本那種掛在 `IsOSPlatform('windows')` 條件上的也算
（在 Windows 上建置就有那個目標）。「最近的專案檔」跟 `.resw` 同一條（`Resw.ProjectOf`），所以外層出 Windows 不代表裡面那個只出手機的也出。

⚠ **讀不準一律當「不算」**：找不到專案檔、讀不了、目標寫在 `Directory.Build.props` 或屬性裡。多擋一點的代價是 exit 3 加一句講得出原因的話；
算錯的代價是拿 Windows 的量測對一個只出手機的專案發「通過」—— 假綠燈。不算進去的那些，句子會說幾個、為什麼
（「no project file above them targets Windows」／純 MAUI 時「the project of N of them does not target Windows」）。

| | 結果 |
|---|---|
| 主表 55 個專案＋三個 App | 一個數字都沒變（livecharts2、scottplot 混著別的框架，本來就過那道 10% 的門） |
| livecharts2 `samples/MauiSample` 單獨跑 | exit 3 → **1**（三筆名稱的 finding 本來就在） |
| scottplot `Sandbox.Maui` 單獨跑 | 3（理由是「沒有互動元件」，跟分母無關） |
| 另外 7 個 MAUI 專案（`$S/mauicorpus`） | 不變：語料只抓了 `.xaml`，**一份專案檔都沒有**，所以全部不算 —— 這是設計，不是漏 |

變異驗過六個（全部算、永遠不算、不看 `-windows`、不看最近那一份、句子不講 MAUI、分母不扣），每一個都至少紅 1 條。

### 語料

主表 55 個專案加三個 App：一個數字都沒變（livecharts2、scottplot 那 124 個 MAUI 檔裡這七組沒有候選 —— 唯一長得像的是一個 Slider，不是候選）。
另外 7 個公開 MAUI 專案（`$S/mauicorpus`，不在凍結表）：mouse-only +147、same-name +25、name-differs +2、target-size 34 個候選 0 筆，退出碼都沒變，抽樣開原始檔都對。

### 變異驗過（十三個）

CheckBox 沒有下限、SizeTargets 少 Stepper、NotTabStops 少 Label、同一個動作不看、code-behind 不看、Pointer 不算、IsTabStop 不擋、
名稱一樣不看視覺狀態、畫面的字不看觸發器、Spacing 不算、Scale 不看、`x:Name` 不認 2009、IsInAccessibleTree 不看 —— 每一個都至少紅 1 條。

## 格子會不會裁掉點得到的範圍（2026-12-24，四個框架各量一次）

第八輪留了一條「`Slot`（固定大小的 Grid 格子當上界）在 WinUI 上站不住、WPF 沒量過」。這一輪四個框架都量，
而且量的換成**點不點得到**（每 1 DIP 打一次 hit test，看最上面那個是不是它），不再只量 `ActualWidth`。
凍在四份檔，`TargetSizeTests.The_grid_answers_the_rule_relies_on_are_the_measured_ones` 釘住撐著規則的那幾列：

| 框架 | 怎麼量 | 凍在 | 量到的 |
|---|---|---|---|
| WPF | `uiaoracle grid-slot`（`Diag.GridSlot`） | `prototype/UiaOracle/facts/grid-hits.txt` | **裁**：10 寬格子裡 Width=20／30 的 Button、CheckBox 只點得到 10；`LayoutInformation.GetLayoutClip` 是 10 寬；UIA 的框照樣報 20／30 |
| WinUI 3 | `WINUIORACLE_GRIDHITS=<檔>` 開 winuioracle.exe | `prototype/WinUiOracle/facts/winui-grid-hits.txt` | **裁**，連主題撐出來的也裁：`CheckBox Width=20` 排成 120×32，只點得到 10 |
| Avalonia（FluentTheme） | `avaloniaoracle --grid-hits` | `prototype/AvaloniaOracle/facts/avalonia-grid-hits.txt` | **不裁**：30 寬的 Button 整段點得到 |
| MAUI（Windows） | `MAUIORACLE_MEASURE=1 MAUIORACLE_GRIDHITS=<檔>` | `prototype/MauiOracle/facts/maui-grid-hits.txt` | **不裁明寫的大小**（10 寬格子裡 WidthRequest=20 的全點得到 20），**但小格子裡主題的下限撐不開**：Entry 排成 64×32、只點得到 20×20；200 寬的格子裡撐得開（64×32 全點得到） |

所以規則（`SizeRule`）：
- **先套下限、再套格子**：`min(max(明寫, 下限), 格子)`。`AtLeast` 不再「下限到位就回 true」。
- `Slot`（格子當上界）只給 WPF 與 WinUI；Avalonia、MAUI 不套（跟以前一樣）。
- MAUI 的下限先被格子卡住（`EffectiveFloor`：`min(下限, 格子)`），格子的屬性寫法（`ColumnDefinitions="10,*"`）也認（`Cell`）。
  介於 20 與下限之間的格子沒量過，照這個式子算。

⚠⚠ **`ActualWidth` 不是點得到的範圍，UIA 的 `BoundingRectangle` 也不是。** 三個框架三種答案：WPF／WinUI 排出來大、畫出來被裁；
MAUI 排出來大、hit test 只認明寫的那一塊；Avalonia 排多大就點多大。第八輪「格子卡不住下限」那個結論就是只看了第一個數字（坑 155）。
⚠ MAUI 的 CheckBox 量到的數字比外框小（108／14）：勾選框範本有一段背景是 null、點不到。判的是「被裁到 20」還是「撐到下限」，不是那幾個像素。

### 語料

主表 55 個專案、三個 App、另外 7 個 MAUI 專案：`corpus-diff.mjs` 兩段都 `no change`，兩張凍結表 0 列漂移。
語料上沒有「明寫的大小比格子大」的寫法，所以這次修的是**量得出來、語料剛好沒有**的那一種（跟第八輪下限那一節同一句話）。
**不要讀成白做**：方向是假綠燈，`<CheckBox Width="20"/>` 擺在窄格子裡以前會拿到通過證明。

### 變異驗過（四個）

MAUI 的下限不被格子卡（2 條紅）、MAUI 屬性寫法的格子不認（1 條紅）、`Bound` 裡先套格子再套下限（WinUI 那條紅：判定一樣是 NotJudged，
**理由**會變成「只有一半寫在 XAML 裡」—— 所以那條測試連理由一起釘）。`AtLeast` 改回「下限到位就回 true」單獨拿掉不紅：
`Bound` 已經把它算到格子以下，走不到 `AtLeast` 那一段；留著是讓兩處說同一件事。

## 不要「修正」的設計

- **`Label.Target` 不算名稱。** 很多人（包括我們第一版）以為會。實測五個執行期都不會，原始碼也確認：`GetLabeledByCore` 只讀 `AutomationProperties.LabeledBy`。
- **範本裡的文字不算名稱**，所以「範本被換掉」不影響名稱的判定。不要為了「保守」把它改成不知道，那會讓可解析率掉一大截而且是錯的。
- **看不到焦點報在樣式的 Setter，不報在每個用到的元素**：修的地方只有一個。
- **`DataBound` 不進分母**：`Content="{Binding}"` 專案改不了「靜態看不到」。
- **C# 的 `class X : Button` 會自動跟**，但只要那個檔案提到 `AutomationProperties` 或 `OnCreateAutomationPeer` 就整個算不知道。
- **訊息裡的文字一律當不可信輸入**：console 走 `Text.Safe`、Markdown 走 `Code`、HTML 走 `H`。新增輸出點時照做。
- baseline 的鍵不含行號，也不含語言與標準。
- **中文是照英文訊息的句型翻的**（`Zh.cs`）：規則只寫英文。新增或改一句訊息，`Zh.cs` 要跟著加，ChineseTests 會擋。JSON、SARIF、MSBuild 一律英文。
- **台灣的檢測碼不標**：那是給網頁的。EN 301 549 與 508 的條號在 `Standards.cs`，照標準原文查的，文件的表由測試守。EN 301 549 V4.1.1 刊登歐盟公報之後（Deque 預期 2027-01-22）要改兩份標準文件那一列。

## 實查踩過的坑

| # | 坑 | 後果 | 來源 |
|---|---|---|---|
| 1 | 在行程內直接建 AutomationPeer 讀名稱 | `LabeledBy` 與項目容器的答案不對（沒有 client 走過樹，標籤的 peer 還不存在）。要從**另一條執行緒的 UIA client** 讀 | net48 比對 12 案不同 |
| 2 | 模擬按鍵不會讓 WPF 認為「最後的輸入是鍵盤」 | 焦點框根本沒畫，整組量測是 0 —— 連預設的 Button 也是。要打開 `KeyboardNavigation.AlwaysShowFocusVisual`。**沒有正向對照的量測不能用** | focus 第一輪 |
| 3 | Axe-Windows 刻意不掃自己的行程 | 例外訊息是「desktopElements 不能是空的」，看不出原因。開子行程掃 | names --axe |
| 4 | 內容是圖示的 Button 有 `Command=ApplicationCommands.Copy` | 名稱是命令的文字。第一版報 missing-name | Oracle（手寫難例） |
| 5 | TextBox 當 Button 的內容 | 它的 Text 是純文字、會變名稱 | 窮舉 |
| 6 | 只有 InlineUIContainer 的 TextBlock／Hyperlink | 名稱是**一個空白**，不是空的 —— 所以命令的文字也不會補上 | 窮舉 |
| 7 | 項目容器（TabItem、ListBoxItem、TreeViewItem）沒文字 | 名稱是 `ToString()` 的型別名，UIA 的 Name **不是空的** | names |
| 8 | 附加屬性截成最後一段（`hc:IconElement.Height` → `Height`） | 166 筆「按鈕 12 高」誤報。擁有者不是元素自己的基底型別就要整個留著。**XamlFit 的 StyleIndex 也有這個問題** | HandyControl |
| 9 | 「讀不出來」當成「有設」 | 樣式在專案外時 `Resolve` 對任何屬性都回 Unreadable；880 個輸入框因此被當成有 MaterialDesign 的 Hint。要看 `Origin` 是不是 null | NETworkManager |
| 10 | 佈景底下，專案自己的樣式沒寫 BasedOn | 佈景的隱含樣式**整個被取代**，用的是 WPF 內建範本，不是佈景的 | Oracle（check-theme-focus） |
| 11 | 焦點畫在範本引用的另一個範本裡 | MaterialDesign Slider 的光圈在 Thumb 的範本、用 DataTrigger 綁祖先的 IsFocused | focus-themes |
| 12 | `<Hyperlink.Inlines>`、`<FrameworkElement.Style>`、`<ContentControl.Content>` | 屬性元素的擁有者不一定跟元素同名 | Playnite、ILSpy |
| 13 | 互相引用的資源別名 | 堆疊溢位。遞迴的地方都要有深度上限 | CliTests |
| 14 | 佈景的焦點常是動畫 | 拍照前要等（`SettleMilliseconds`），不然看起來沒變 | focus-themes |
| 15 | Bash 的 heredoc 會吃反斜線、指令太長會被截斷 | 寫程式碼檔用 Write 工具；改既有檔案寫一支 `.js` 找錨點取代，找不到要丟例外 | 這一輪踩了四次 |
| 16 | PowerShell 5.1 把沒有 BOM 的檔案當 Big5 讀 | 中文註解吃掉下一行的 `param`。`net48.ps1` 只能用 ASCII | net48.ps1 |
| 17 | XamlContrast 1.8.3 與 XamlFit 0.12.0 以前只認最近的那個 ignore 註解 | 兩支疊在同一個元素上，遠的那個失效。1.9.0、0.13.0（與 XamlKeys 0.4.0）起四支同一條規則、不挑順序，見第 32 條與 docs/four-tools.md | 四支實跑 |
| 18 | 設計期屬性（`d:Content`）、別的 XAML 前綴（`xaml:Null`） | 屬性只比區域名稱就會把設計期的當真。載入時統一處理（`SafeXml.Normalize`） | 獨立審查 |
| 19 | 樣式的型別只比區域名稱 | `TargetType="ui:Button"` 套到 WPF 的 Button。一律用 `Markup.TypeId` | 獨立審查 |
| 20 | 沒人合併的資源字典 | 裡面的隱含樣式套不到任何人。`Project.Link` 算合併關係，程式碼提到檔名的當成看得到 | 獨立審查 |
| 21 | `ElementName` 看進別的範本、指到沒有 peer 的元素 | 名稱範圍一層一層往外找；`Wpf.HasPeer` | 獨立審查 |
| 22 | 內容只在觸發器裡設 | 觸發器沒成立時是空的，基底狀態要一起算 | 獨立審查 |
| 23 | 專案自己的 `local:ApplicationCommands`（Prism 慣例） | 不是 WPF 的命令，要看前綴的命名空間 | 獨立審查 |
| 24 | 焦點規則只看樣式不看用它的元素 | 元素可能換了範本、加回焦點框、不能聚焦。現在逐一看使用者，找不到使用者才看樣式自己 | 獨立審查 |
| 25 | 深度有上限、分支沒有 | 600 位元組的 XAML 跑不完。`NameResolver.MaxSteps` | 獨立審查 |
| 26 | 每個控制項都自動通過 Tab 順序 | 可解析率被灌水，名稱 75% 看不到還是過。Tab 順序只算有設屬性的；可解析率只看會擋的四項 | 獨立審查 |
| 27 | 讀 code-behind 沒去掉註解與字串、分不出讀和寫 | 註解掉的程式也算。`CSharp.Strip` + 要有 `=`（不是 `==`） | 獨立審查 |
| 28 | 降過級的 finding 變嚴重了，baseline 還是蓋住 | 鍵加「~」 | 獨立審查 |
| 29 | MaterialDesign 的 Hint 名稱來自**樣式** | 樣式被換掉、佈景沒合併就沒有。光看套件版本不夠 | 獨立審查 → Oracle 確認 |
| 30 | 疊在按鈕上的 TextBlock 做同一個動作 | 鍵盤本來就有路。同檔有鍵盤控制項綁同一個命令／處理器就不報 | MAA |
| 31 | xunit 的字串 Assert 預設用文化比對 | 軟連字號是可忽略字元，`DoesNotContain` 永遠失敗。要 `StringComparison.Ordinal` | 獨立審查 |
| 32 | 被註解掉的元素在 XML 裡也是註解 | 「註解都跳過、元素才停」會讓前面的 ignore 改壓下一個元素。註解以 `<` 開頭就停，文字也停（處理指令跳過），而且要警告（四件套一致，使用者 2026-11-24 定） | 四支對照實跑 |
| 33 | ToolBar 把直接子元素的隱含樣式換掉 | 隱含樣式給的名稱在工具列裡沒有 —— 偏偏圖示按鈕都在那裡（假通過） | 第二輪審查 → Oracle 確認 |
| 34 | `ItemContainerStyle` 沒算 | 名稱寫在那裡的 TabItem、ListBoxItem 被報「念不出來」 | 第二輪審查 → Oracle 確認 |
| 35 | 樣式觸發器的 Content 壓過本地內容 | 本地值才是贏的 | panuon 語料 |
| 36 | Run 一起判 | 每個 Run 有自己的字型、可以是綁定、文字可以來自它的樣式 | 第二輪審查、check-windows（NuGet Package Explorer） |
| 37 | 「Content = x」就是類別設自己的內容 | 物件初始設定式 `new ToolTip { Content = x, }` 也長這樣；看等號後面先遇到 `;` 還是 `,`／`}` | Playnite |
| 38 | 測試全綠 ≠ 有人守 | 變異測試第一次 120 處只抓到 60；補齊案例之後全新抽樣 150 處抓到 118（剩下多是迴圈上限、防呆這種改了也一樣的）。多數是清單少一項：一項一個案例。`scripts/mutate.mjs` | 變異測試 |
| 42 | 沒人直接用的基底樣式 | 衍生樣式把焦點框加回來了，基底還是被單獨判、報 fail。只要有樣式以它為底、沒有元素直接用它，就不單獨判 | 補測試時發現 |
| 39 | 深度有上限、沒記住答案 | 同名類別互相當基底，142 KB 的 .cs 跑不完。`DerivedFrom` 有記憶 | 第二輪審查 |
| 40 | LINQ to XML 的 `PreviousNode` 是從頭數 | 三萬個兄弟元素 39 秒。用 `Markup.Previous` | 第二輪審查 |
| 41 | XamlReader 會建立 XAML 指名的任何型別 | Oracle 讀的是別人的 XAML。`SafeMarkup` 是白名單、不看清理做了什麼，自己從頭檢查 | 自動安全審查 |
| 43 | 條文對應憑印象寫 | 「輸入框沒名稱」列了 3.3.2（那條要的是看得到的標籤）、「移出 Tab」列了 2.4.3（那條管順序），「畫面有字」漏了 2.5.3。現在等級與名稱跟 W3C 的 JSON 核對，README 與兩份標準文件的表由 `StandardsTests` 守（照 Ramp 的 test:docs） | 2026-11-24 查證 |
| 44 | 說「螢幕閱讀器只念得出按鈕」 | 有 ToolTip 時 NVDA 會把 HelpText 當描述念出來。名稱還是空的（4.1.2、Axe 都算），但話不能說滿 | NVDA 原始碼 → NVDA 2026.2 實跑確認 |
| 45 | Guidepup 的 `press` 預設只收第一句 | 清單項目、頁籤的名字在第二句，看起來像沒念。要 `{ capture: true }` | NVDA 實跑 |
| 46 | 繪圖物件（EllipseGeometry、漸層筆刷、Color）當內容 | 名稱是型別名或色碼，不是空的；第一版說沒有名稱 | NVDA 實跑 → Oracle 確認 |
| 47 | 「關掉的規則不算可解析率」做成 gate 空了就 100 | 全部關掉變成通過。一條都沒開就是 exit 3；輸入框的要連亂碼、只有符號的名稱都關了才算關（它們也算在 `input-names`） | 獨立審查 |
| 48 | NVDA 的念法照控制項型別寫 | RichTextBox 念「文件」不是「編輯區」，有欄位的 ListView 念「資料格」，AccessText 還會念快速鍵。沒跑過的一律不寫（自己的類別、停用的、提示裡有符號的） | 獨立審查、NVDA 實跑 |
| 49 | 報告只說「這支查不到的 17 件」 | 讀起來像其餘都查過了。清單是最常出問題的，要寫明不是 WCAG 剩下的全部 | 獨立審查 |
| 50 | 訊息從尾巴截斷 | 中文照英文的句型翻，尾巴不見就翻不到。`CutMiddle` 截中間 | 獨立審查 |
| 51 | 看不見的字元一個 char 一個 char 看 | BMP 外的標籤字元（U+E00xx）漏掉。用 Rune | 獨立審查 |
| 52 | `DisplayMemberPath` 會給項目名稱 | 不會。名稱是 ToString()，畫面上的字跟它無關；收起來的 ComboBox 也一樣 | Oracle、NVDA 實跑 |
| 53 | 基底型別的 ToString 就是項目念的 | 集合宣告的是基底，裡面放的是子類別：有一個子類別覆寫就不能說「每一項」 | 獨立審查（Flow.Launcher） |
| 54 | 讀 C# 沒記住答案、每一層重掃內容 | 40 KB 跑 95 秒、1 MB 28 秒。集合型別記憶、標記一次掃完配到最裡面的型別 | 獨立審查 |
| 55 | 「有設」用 `IsSet` | 第 9 條又踩一次：24 筆訊息說「ToolTip 不是名稱」，專案裡根本沒有 ToolTip；39 筆說有 DisplayMemberPath。要 `Origin: not null` | 第一次用的人、獨立審查 |
| 56 | 修法文件的範例沒編過 | `MouseLeftButtonUp` 的處理器接不上 `Click`、`ButtonAutomationPeer` 只收 Button、GridView 的 ListView 用 `{x:Type ListViewItem}` 會當。現在「原本／改成」由測試跑，peer 的範例在 Oracle 裡編 | 第一次用的人、獨立審查 |
| 57 | 一個類別報一次，鍵用檔名 | 多一個用它的檔案就變新的。`Finding.KeyFile` | 獨立審查 |
| 58 | 「前面那段字可以當標籤」照著接就看不到問題 | 實際遇到「暫無資料！」「右鍵刪除…」。不像標籤的不提，提的時候說「如果是」 | 第一次用的人 |
| 59 | 同一件事好幾套名字（slug、R 編號、英文標題散在 C#、中文在 Zh.cs） | 加一種要改五個地方，報告、文件、程式各講各的。現在一張表（`findings.json`），照 Ramp 的 rules-map | 2026-11-24 整理 |
| 60 | 整理（搬檔、改名）也會改壞 | 每一步都有對照：52 個專案 11,946 筆逐筆逐欄比、測試案例逐一比、搬測試時字串逐一比（抓到把字串裡的 `Note` 也改名） | 2026-11-24 整理 |
| 61 | OpenACR 草稿做了又拿掉 | 55 條只填得了 8 條，格式用的人極少，而且合規聲明寫錯的代價在使用者身上。條號 JSON、SARIF、HTML 都有，夠用 | 2026-11-24 整理 |

| 62 | 「藏起來、停用」就降一級 | 65 筆裡 36 筆同一個檔案就有觸發器會打開：有問題的專案過關。`Project.ChangesLater`：範本觸發器、動畫、程式碼提到名字（連字串）都算會；沒名字的改不到 | 第三次審查 |
| 63 | 教人「重寫一次 baseline」 | 新的問題一起變成已知。`--prune-baseline` 只拿掉沒有的；沒看到不等於修好（關掉的種類、讀不懂的檔案、不可信都不動） | 第三次審查 |
| 64 | 百分比旁邊印別的數字 | 可解析率只算四項，括號印了十項的：93.8% 旁邊寫 24 與 1。`GateJudged`／`GateBlocked` | 第三次審查 |
| 65 | 標的準則只查了一半 | 2.5.3 寫著有查，其實只查名稱是空的。補 `name-differs` | 第三次審查 |
| 66 | 字在面板裡的頁籤報成「圖示字元」 | 條文標成 1.1.1。名稱不是空的（型別名、空白）也是 `text-not-in-name`，但 `NameIsEmpty` 是 false（11.5.2.5 不標） | 第三次審查 |
| 67 | 自動修只看「改了會有名稱」 | 整句的說明當名稱、專案自己的控制項裡取 x:Name 會 MC3093、跟 code-behind 的欄位撞名、範本裡外是兩個名稱範圍。改完在記憶體裡重新稽核，真的專案改完建置過。**接錯比沒名稱糟**（閘門變綠，以後查不出來）：不確定的一律不接 | QuillNest、Kindling、6 個公開專案、對抗式審查 |
| 70 | 重新稽核過了就當修好 | 「變成看資料」也會讓問題消失。綁定的要 `--guess`，而且印「執行時才知道」 | 對抗式審查 |
| 71 | 寫檔只驗字串 | 宣告 us-ascii 的檔案加中文變「??」。寫之前把位元組解回來比（`XamlSource.ToBytes`） | 對抗式審查 |
| 72 | 記憶路徑只限深度 | 控制項包自己 40 次，843 位元組跑不完。記住走在哪些檔案裡，站數也有上限 | 對抗式審查 |
| 73 | 讀 `.git` 也是讀別人的檔案 | `gitdir: \\\\server\\share` 會替他連線、`ref: ../../x` 讀到外面。只認 refs/、不碰網路、只讀一小段 | 對抗式審查 |
| 74 | 資源比值 | 好幾種語言的資源，看到的只是其中一份。`SameNameRule` 早就寫了，`name-differs` 又犯 | 對抗式審查 |
| 75 | 沒名稱的控制項直接放在 `ItemsControl` 裡 | 名稱不是空的，是型別名；NVDA 念「資料項目」不念「按鈕」。`NameResolver.IsDirectItem`。清單、選單、狀態列另外包一層，不算 | NVDA 走訪 → Oracle 確認 |
| 76 | 走訪只用 `MoveFocus` 驗過 | 真的 Tab 鍵與 NVDA 沒跑過，念法就有一條說錯。`nvda.mjs … nvda-walk.txt` | NVDA 走訪 |
| 68 | 文件裡手寫的「幾種、幾條」沒人守 | 加一種要改的地方漏一半。`The_numbers_in_the_documents_are_right`、`Links_lead_somewhere` | 第三次審查 |
| 69 | README 的相對連結 | nuget.org 不解析。README.md 一律寫完整網址（測試守） | 第三次審查 |
| 77 | 用 `FocusManager.GetFocusedElement(window)` 讀焦點 | `Menu`、`ToolBar` 自己是一個焦點範圍，焦點進去之後 window 那一層回 null —— Kindling 的 WorkspaceView 有 21 個停留點，軌跡卻記成「一步都沒走」。要先看 `Keyboard.FocusedElement`（視窗握著鍵盤焦點時），兩個都讀不到才是 `readFailed` | 匯出端實跑三個 App |
| 79 | 文字輸入框「焦點框看不見」 | 插入點畫在保留的視覺樹外面，`RenderTargetBitmap` 拍不到。七筆「畫不出焦點框」裡有五筆是這一類（Cornea 兩個可編輯 ComboBox、Kindling 三個 TextBox），當成 finding 就是捏造。焦點落在 `TextBoxBase`／`PasswordBox` 上又一個像素都沒變 → `readFailed` | 匯出端實跑三個 App |
| 80 | 正向對照取第一個看得見的 | 拿一個自己都快看不見的當保證。可編輯 ComboBox 的焦點框只有 15 個像素，普通按鈕是 485：對照要取改最多像素的那一個，而整個畫面一個都看不見時全部 `readFailed`（坑 2 的同一條） | 固定案例變異測試 |
| 81 | 把「算出來的顏色」當成「量到的顏色」 | QuillNest 的 CalendarView 有 55 個控制項，`Tag="Active"` 的觸發器把 `Foreground` 設成 `White`、`Background` 設成一個解析成 `#00FFFFFF`（全透明）的 `DynamicResource`：白字留著、底色沒了，量起來是白疊白 1.00:1。算出來的那一組顏色必須解釋得了畫面（每個像素都落在兩色之間、而且有像素靠到前景那一端），不然不交 | 匯出端實跑三個 App |
| 82 | `RenderTargetBitmap` 的字是不滿 alpha 的預乘值 | 229×15 的一行字裡有 932 個像素 alpha 不是 255，底色那一塊是 255。不先疊回背景就比，一整個畫面的正常字都會被判成「解釋不了」 | 同上 |
| 83 | 顏色沿用焦點框那個加 8 像素的框 | 那 8 像素把控制項的邊框吃進取樣框，單一背景的比率從 87% 掉到 45%。焦點框畫在元素外緣，顏色不是 | 同上 |
| 84 | 不透明度在畫底色那一層之上，還硬算前景 | 字與底一起被調暗，螢幕上的字 = 不透明度 × 字色 + (1−不透明度) × 更後面那層，而更後面那層不在圖裡。兩個未知數一條式子 → `readFailed`。只調暗字自己的時候算得出來（Kindling 宣告 `#A0A0A0`、畫出來 `#6d6d6d`，2.89:1） | 固定案例與實跑 |
| 85 | Cleaner 把所有 `*FontFamily` 整個丟掉（註解寫「字型跟名稱無關」，在只匯出名稱的時候是對的） | 固定案例宣告 Segoe UI／Consolas／NoSuchFontFamily，載進視窗之後**全部**是 Microsoft JhengHei UI（這台機器的系統預設）。要量文字的話每一筆寬度都是錯字型的，而消費端會拿同一個錯字型重算、跟自己對上、然後說「放得下」。現在家族名單帶過去，帶不過去的（路徑、`pack://`）記進 `DroppedFonts`，那個畫面整個不量 | 匯出端 text 那一段的 probe |
| 86 | 「被切掉」用「需要的寬度 > 可用寬度」推論 | 那是消費端要判的事，而且兩件事不一樣：溢出框外沒被切，照樣要報（XamlFit 坑 72）。這一版 WPF 沒有 `IsTextTrimmed` 可以問（實查過，只有 `TextTrimming`），觀測的方式是畫出來的 glyph 不等於整個字串 | 同上 |
| 87 | 可用寬度讀元素自己的 `ActualWidth`，或版面配給它的槽 | 兩種在固定案例上各自錯在不同格：被切的那一格槽是面板的寬（345.6 不是 60），溢出的那一格元素自己回報 97.5（它溢出去了）。一路往上取祖先交集才六格全對 | 同上 |
| 88 | `resolvedFontRuns` 從真正那一次渲染的 glyph 讀 | 格式用程式碼要求它剛好切完整個字串（`ScreenSchema.CheckFontRuns`），而被切掉時畫出來的是可見前綴加一個省略號 —— 省略號不是字串裡的字，湊不滿。要關掉裁切再渲染一次，只從那一次讀家族與字數 | 同上（自己的 schema 檢查擋下來，0 份寫出） |
| 89 | 查找查不到就寫 `NotFound` | `NotFound` 是這一段唯一會擋版的狀態（XamlKeys 收成 `RecordedViolation`）。沙箱的資源環境不等於專案的：`LoadDictionary` 遇到找不到的 `Source` **原本默默往下走**、主題載入失敗只在 verbose 印一行，而換主題幾乎都是 code-behind 幹的（沙箱不跑）。要敢寫 `NotFound`，得先證明環境完整（`UnloadedDictionaries` 空、沒搬過範本、專案沒有一個 `.cs` 碰 `MergedDictionaries`／`SetResourceReference`／`.Resources[`／`FindResource`），不然一律 `Unknown` 並把理由印出來 | 兩份只差一個 `.cs` 的固定案例 |
| 90 | 排除 `obj`／`bin` 拿絕對路徑比 | 固定案例自己就住在 `bin/Release/.../fixtures` 底下，整份被濾掉 —— 於是 `lookups-code` 掃不到那個 `.cs`，環境被判成完整，`NotFound` 照寫。手跑（相對路徑）跟 `check-export`（絕對路徑）對同一個資料夾得到相反的答案。要對「相對於專案根」的路徑逐段比 | `check-export` 與手跑不一致 |
| 91 | 查找的範圍只收元素自己的屬性 | 實跑 Cornea：61 個控制項、**0 次查找**。真的 App 的筆刷幾乎都寫在樣式裡。放寬到樣式鏈的 Setter 與自訂範本之後 QuillNest 有 1009 次。但樣式那一半有條線：`ChainsOf` 回好幾條、或鏈有一段在專案外時，「這個控制項會不會查這個鍵」本身就不確定 —— 那種只收自己的屬性，並且計數印出來 | 匯出端實跑兩個 App |
| 78 | 把沙箱排出來的 Tab 順序當成專案的 | Cleaner 為了量得到範本裡的名稱，會把每一份 `DataTemplate` 搬到合成宿主（第 408 行那段）：名稱是真的，位置是我們擺的。真的 App 裡那些控制項跟著資料長出來。有搬過範本的畫面一律 `incomplete`，不然消費端會據此說「鍵盤到得了」 | QuillNest 的 ProjectReviewDialog |
| 92 | **沒有 `x:Name` 的控制項，匯出的 id 指名不到** | 退回 `n<序號>` 是**位置型**的：改一段無關的 XAML 就重新編號，而版控裡的情境清單（`expectations.json`）的 `requiredControls` 與 `controls` 就是用 id 指名控制項的。而且第二支產出端（XamlFit 的 CorpusRender）退回的是 `line<行號>`，兩支的退路**互相也對不起來** —— 拿 Cornea 實跑，61 個控制項裡 32 個（52.5%）拿位置型 id。XamlAudit 的 1.8 因此定了「要寫進情境清單的控制項必須有 `x:Name`」，而這裡的工作是**把數字印出來**（`!! 32 of 61 control(s) have no x:Name…`）：指名不到不能是靜默的。範本長出來的控制項是明文例外（範本裡的 `x:Name` 是另一個名稱範圍，坑 78 的 `incomplete` 蓋住那一塊） | 真 App 實跑（Cornea）+ 兩支產出端對照 |

| 93 | **`.axaml` 不掃，等於一個框架整批看不見** | Avalonia 的範本產生的是 `.axaml`。只收 `.xaml` 的時候，
一個真正的 Avalonia 專案在這支工具眼裡是「找不到 .xaml 檔」—— 而那句話跟「你把路徑打錯了」長得一模一樣，
使用者沒辦法分辨。指一個 `.axaml` 檔更糟：回「not a folder, project or XAML file」，而那明明是一個 XAML 檔。
現在兩種副檔名都掃、`Target` 兩種都收，走既有的 `DialectOf`：點名、不稽核。
**憲法第 2 條要分開的兩件事裡，「工具沒看到」也包括「工具沒去找」。**
⚠ `XamlFiles.Enumerate` 收一組副檔名、走**一趟** —— 分兩趟再接起來會得到兩段各自排好的清單。
⚠ 方言還是只靠命名空間認，不靠副檔名：真的 Avalonia 檔一定宣告自己的 `xmlns`（那個方言沒有隱含的
預設命名空間），而沒有記號的檔案照舊由鄰居投票。`WalkTests.Wrong_targets` 本來釘著「`.axaml` 要被拒絕」，
改這一條的時候它紅了 —— 那正是它的用途，所以是改掉那條斷言並寫下理由，不是刪掉它 | 實跑（Avalonia 專案） |
| 94 | **規則目錄要講它讀哪些框架，而且兩種語言都要** | 使用者問一次就該知道這支讀不讀他的專案，
不用去 README 找。`--rules` 的框架一節寫「讀 WPF」、「找到、點名、不稽核：WinUI／UWP、Avalonia、
MAUI、Xamarin.Forms」，並寫出理由（名稱規則是對真的 WPF 視窗、UIA、Axe-Windows 與 NVDA 實查的，
宣稱支援而沒實查過比不支援糟）。測試兩種語言各跑一次，還釘著 `AutomationPeer` 這個字樣 ——
那是 WinUI 真正的成本（同一套 UIA，但「哪些控制項型別會從內容自動得到名稱」的預設 peer 不一樣），
免得理由以後被縮成一句「不支援」 | 四件套對齊 |
| 95 | **屬性元素形式的資源查找被整個漏掉，而「漏掉」在這裡會變成一句假話** | `<Button.Background><StaticResource ResourceKey="Foo"/></Button.Background>` 的鍵不在 attribute 裡，而產出端（`LookupCapture.cs`）只讀 `element.Attributes()`。原本的註解寫「少收不會說謊」，那只對了一半：漏掉的鍵變成 `KeyNeverObserved`（gap，對的），**但一個控制項的所有資源引用都寫成屬性元素的時候，它拿到空陣列**，而空陣列在 XamlKeys 是 `NoLookupReached` =「這次執行這個控制項一次查找都沒走到」。那是一句斷言，而且是假的。固定案例 `onlypropelem` 把舊行為釘住過：改之前實跑印 `(no lookup)`。做法是**記下鍵、狀態一律 `Unknown`，絕不解析** —— 因為同樣的寫法在語料裡有五種意思（屬性查找 4 筆／`Setter.Value` 0 筆／`.Resources` 裡的別名 2 筆／集合元素 4 筆／動畫影格值 4 筆，49 個專案 6088 個檔，`scripts/corpus-markup-shape.mjs` 跑得出來），分錯的代價是捏造一筆 `NotFound`，也就是假紅燈。`Unknown` 永遠不擋版，所以這條路沒有那個風險 | 語料實查（49 個公開專案）+ 固定案例正反對照 |
| 96 | **`mouse-only` 是 Fail 級，卻一個 WPF 對照案例都沒有** | 六條 Fail 級裡唯一沒進 UiaOracle 的（名稱那四條走 `Agrees`、`focus-not-visible` 走 `FocusCases`）。它宣稱「滑鼠按得到、**鍵盤按不到**」，而「鍵盤到不到得了」是執行期的事。2026-12-15 補了 `facts/mouse.txt` + `check-mouse`，**第一次跑就抓到兩個真的錯**：(1) 那句 `but the keyboard cannot reach it` 在 6／23 個案例上是假的 —— `Focusable="True"`（明寫或隱含樣式）與 `ContentControl`／`ItemsControl`／`HeaderedContentControl`（**預設就在 tab 序裡**）焦點都進得去，只是按下去沒反應；(2) 「自己有鍵盤處理就跳過」那道門只白名單了 `ContentControl`，所以帶 `KeyDown` 的 `ItemsControl` 被報成 **fail** —— **假紅燈**，憲法唯一不容忍的方向。⚠ 判定沒改、只改訊息（跟 XamlFit 坑 187 同一類）：規則已經跳掉所有自己有鍵盤處理的元素，所以報出來的那些確實沒有鍵盤路徑，Tab 推翻不了判定、只推翻得了那句話 —— 所以 **oracle 比的是訊息說了什麼**，不只是報不報。⚠ `MouseTests.Mouse_only_elements` 早就有 `Border Focusable="True"` 那一案，但它釘的是**種類**，所以假話從它底下穿過去了。⚠ 預設會聚焦的那三個是**量**出來的（`Wpf.FocusableNonControls`）：`GroupBox`、`Label`、`StatusBarItem` 一樣是 `Control` 的子類別，Tab 卻進不去。⚠ 給 WPF 的 XAML **不能帶事件屬性**（`XamlReader` 沒有 code-behind 會丟），處理器只加在工具那一邊；那個替換的前提「掛處理器不改變 focusability」由 `attach` 那一組用程式真的掛上去再量一次釘住 | `uiaoracle check-mouse`（23 案） |
| 97 | **修法建議裡那句「Border 永遠不在 UI Automation 樹裡」是對的** | 補坑 96 的時候一起查的，因為 `how` 整句的力道都靠它：四種 Border（光的、設了 `AutomationProperties.Name` 的、`Focusable="True"` 的、兩個都有的）在 UIA 樹裡**都是 0**。所以那句話留著，一個字都沒改。**記下來是為了下次不用再查一次** —— 而且它跟 `TextBlock`、`Image`、`Label`、`GroupBox`、`ItemsControl`、`StatusBarItem`（這些 uia=1）**不一樣**，不要把它讀成「非控制項都不在樹上」 | 同上 |
| 98 | **語料只抓 `.xaml`，而工具掃 `.xaml` 與 `.axaml` —— 所以語料對一整個框架回報「逐筆一致」** | 坑 93 讓工具兩種副檔名都掃了，`scripts/corpus-fetch.sh` 的 sparse 樣式卻停在 `'/**/*.xaml'` —— **clone 裡一個 `.axaml` 都沒有**。於是語料理所當然地全綠，而那個綠燈什麼都沒驗到。 2026-12-16 補上 `'/**/*.axaml'` 之後重抓：**0 個 `.axaml` → 1801 個**。 ➕ 原本那 49 個專案裡有 **7 個**本來就有 `.axaml` 沒抓到（handycontrol 145、ilspy 32、imageglass 63、 livecharts2 125、netsparkle 12、scottplot 28、v2rayn 29）。 ⚠⚠ **`imageglass` 更糟：它 63 個檔全是 `.axaml`、`.xaml` 一個都沒有**，所以一直以來它在語料裡的結果是 `files: 0`、`0 fail, 0 warn, 0 info` —— **一個空的結果長得跟一個乾淨的結果一模一樣**。 一個在清單上、實際上什麼都沒貢獻的語料專案，比沒有那個專案更壞。 ⚠ `sparse-checkout set` 原本寫在 `if [ ! -d "$dir/.git" ]` 守衛**裡面**，所以既有的 clone 永遠停在舊樣式； 而它上面還有一道「已經在這個 commit 就跳過」。兩道都要跨過，所以樣式改成每次重設、**擺在那兩道前面**。 ⚠ 樣式要用**陣列**不能用字串：`$PATTERNS` 不加引號展開在 bash 裡只做斷詞、**不做去引號**， git 會收到字面帶單引號的 `'/**/*.xaml'`、一個檔都配不到 —— **症狀跟這條坑本身一模一樣**。 （2026-12-16 第一版真的寫成字串，實測印出帶引號的 token 才發現。） ⚠ **改任何決定「讀哪些檔」的東西（`XamlFiles.XamlExtensions`），語料的樣式要一起改**， 而且改完要重跑一次完整語料確認差異出現了。**語料回綠不是結論，差異出現才是證據。** ⚠ XamlContrast 1.13 已經踩過一模一樣的這一條（它的 CLAUDE.md 有整節）。**四件套要站在同一個位子**： 剩下兩支（XamlKeys 的 `corpus-run.sh`、XamlFit）也要回頭查自己那份。 | 實跑重抓（55 個專案） |
| 99 | **根元素帶前綴的 Avalonia 檔會被當成 WPF 稽核，而且 `Marked: true` 讓鄰居投票救不回來** | `DialectOf` 只讀 `root.Name.NamespaceName`。`<cont:BaseWindow xmlns="https://github.com/avaloniaui" …>` 的根元素住在 `clr-namespace:` 那個命名空間裡，所以三個 `Contains` 一個都不中；接著掃到 `clr-namespace:` → 回 `(null, true)` = **WPF，而且有記號**。有記號就不進 `ResolveAmbiguous`，所以鄰居全是 Avalonia 也救不回來。⚠ **最小對照（同一份內容，只改根元素的前綴）**：`<Window>` → `foreignFiles=[{"dialect":"Avalonia","files":1}]`、`candidates=0`（正確跳過）；`<c:BaseWindow>` → `foreignFiles=[]`、`candidates=1`（**當 WPF 稽核**）。⚠ **這不是理論上的洞，它真的在開火、而且開在 fail 級**：imageglass 兩筆 finding（含一筆會擋 PR 的 `fail` `input-no-name`）全部來自 `<ui:PhControl>` 根的 `.axaml`。報告裡一個字都沒提 Avalonia，使用者沒有線索知道工具讀錯了框架 —— **假紅燈，憲法唯一不容忍的方向**。⚠ 語料實測（55 個專案）：宣告 avaloniaui 預設命名空間的 2222 個檔裡，**61 個**根元素帶前綴（imageglass 43、ursa 9、sukiui 5、avalonia 2、netsparkle 2）。⚠ **自訂根元素在 Avalonia 很常見**（`UserControl` 的子類別當基底頁面），不是邊角案例 —— 坑 93 立的規矩「方言只靠命名空間認」本身沒錯，錯在**只問根元素自己的命名空間，沒問它宣告了什麼預設命名空間**。⚠ 修法會動到「哪些檔被稽核」，所以會動語料基準，**不要夾帶在別的修正裡**；另外三支的方言偵測（XamlKeys 的 `FrameworkNamespaces`、XamlContrast 的 `DialectScope`、XamlFit）要各自回頭查同一個形狀 ⚠ **已修（2026-12-16）**：`DialectOf` 改成也讀**根元素宣告的預設命名空間**（`GetDefaultNamespace()`），而且擺在 `using:`／`clr-namespace:` 那個啟發法**前面**。 ⚠ **原本這條坑的描述低估了災情，順序也是修法的一部分**：不只「Avalonia 被當成 WPF」—— imageglass 63 個檔裡有 **41 個被判成 WinUI/UWP**，因為啟發法排在前面，掃到 `using:` 就回 WinUI，而那些檔宣告的預設 xmlns 明明是 avaloniaui。 ⚠ 語料實測（55 個專案、8321 個檔）：Avalonia **2173 → 2229**（+56：43 個從 WinUI/UWP 搬回來、13 個從「當 WPF 稽核」搬回來），當 WPF 稽核的 **5514 → 5501**。**5 筆 finding 消失、0 筆新增**。 ⚠⚠ **兩個專案的退出碼變了，兩個都往誠實那邊，而第二個比第一個重要**：imageglass **exit 1 → 3**（那筆會擋別人 PR 的 `fail` 不見了，改成「63 個檔沒有一個是 WPF，結果不可信」）；sukiui **exit 0 → 3** —— **一個假綠燈變成誠實的「我不知道」**，它本來對 219 個 Avalonia 檔報「通過」。假紅燈至少看得見，假綠燈不會有人來查。 ⚠ `DialectOf` 的**第一行**（根元素自己的命名空間）本來沒人守：不帶前綴的根元素兩行都會中，所以拿掉第一行 3381 條**一條都不紅**（實際變異過）。語料裡那種形狀（前綴綁到框架命名空間、預設 xmlns 不是）**0 個** —— 留著的理由是方向（少了它那種檔會被當 WPF 稽核 = 假紅燈那一邊），並補了 `A_root_whose_own_prefix_is_the_framework_namespace_is_named_too` 守它。**兩條測試是最小對照：同一份內容，只差根元素的前綴。** ⚠ **退出碼那一比的第一版是空轉的**：`exitCode` 在 JSON 的**頂層**、不在 `summary` 底下，兩邊都讀到 `undefined` 就永遠不會「不一樣」，於是它印出「沒有專案的退出碼改變」—— 而那句話跟「真的一樣」長得一模一樣。比對腳本要自己擋住「欄位讀不到」（現在會丟例外）。**這跟這條坑本身是同一類：一個空的結果長得跟一個乾淨的結果一樣。** ⚠ 另外三支已查，三支都修了：XamlContrast 是 `Dialect.NotOursNamespace`、XamlFit 是它的坑 188、XamlKeys 是 `XamlScanner.cs` 的 RootedIn（2026-12-24 稽核時對過）。 | 語料加 Avalonia 之後實跑（55 個專案）+ 最小對照 |
| 100 | **`corpus-diff.mjs` 的 `0.4` 容差套在已經捨入過的百分比上，所以它遮掉的比「0.4%」多** | 舊條件是 `Math.abs(B.resolution - A.resolution) > 0.4`，而 `summary.resolution` 在 JSON 裡已經 `Math.Round(x, 1)` —— 要跨過的其實是「捨入後差 ≥ 0.5」。 `wpfsamples`（gate 分母 2,964）實測：從卡住搬 11、12、13 筆到判得出來**都印 `no change`，第 14 筆才印**；按「0.4% 就會說」算只得到 11，少算兩筆。 2026-12-16 在 `0e11211` 上重跑 55 個專案量到的頻寬：46 個有 gate 分母的專案合計 **75 筆**可以悄悄從卡住變成判得出來、**93 筆**可以悄悄反過來，22 個專案一筆都藏不住。 ⚠ **退出碼當時完全沒在比**，而 `sukiui` 這種「整包都不是 WPF」的專案是 **exit 3**（`--min-coverage 0` 也擋不住它，理由是 `result is not trustworthy`）—— 那道門動了，比對不會說話。 ⚠ **改法不是把容差調小**：比 `resolutionJudged`／`resolutionUnknown` 兩個整數，相等就是相等，不需要容差（同 XamlKeys #36）。容差要是為了浮點數，整數沒有那個問題；要是為了「小移動不值得看」，那正是會出事的那一類。 ⚠⚠ **補了整數也沒補完**：那兩個是把每一項 gate 檢查加總的，205 筆「卡住 → 判得出來」配 205 筆反向時兩個整數都不動，而 `Verdict.Blocked` 只加計數器跟一條理由、一筆 finding 都不發（`Finding.cs:81`）。 **實際變異過**：`mahapps` 每一項檢查的 `pass` 與 `blocked` 對調、`blockedReasons` 整個換掉、`summary.blocked` 改成 99999，只要那兩個整數不動就照印 `no change`。**接住那一種的是同一天補上的「每一項檢查」那一段**（`off`、`candidates`、`pass`、`findings`、`suppressed`、`blocked`、`notJudged` 逐個比，加上 `blockedReasons` 與 `notJudgedReasons` 逐條比）。 同一個等量對調再跑一次：`resolution and exit` 照實說 `no change`，而 `counters mahapps/control-names: pass 885 → 845, blocked 55 → 95` 與 `counters mahapps/input-names: pass 0 → 40, blocked 106 → 66` 把它指出來。 ⚠ **不另外比每一項檢查自己的 `resolution`**：那個值由 `pass`／`findings`／`suppressed`／`blocked` 算出來，整數不動它就不會動，比整數嚴格涵蓋它。 ⚠ **`notJudged` 與 `notJudgedReasons` 也要比**：它們不在可解析率的分母裡（「靜態不可能知道」），所以那一整類移動在別的地方一條都看不到。 ⚠ **印出來的兩行各說各的**（`resolution and exit:` 與 `per-check counters and reasons:`）：只印一行 `no change` 的話，上面印了一堆 `counters` 的時候那句話會被讀成「什麼都沒變」—— 等量對調正是這個情況。 ⚠ **`0.4` 查不到理由**：`e779f65`（2026-11-24）建檔就長那樣，commit 訊息與文件一個字都沒提 —— 它不是量出來的，是挑的。 | 實跑 55 個專案 ＋ 變異 |
| 101 | **WinUI oracle 的 `dotnet build` 會以 MSB4062 失敗，而那是假失敗** | 失敗的 target（`CopyLocalFilesOutputGroup`）只是封裝用的輸出群組，`winuioracle.exe`、`Microsoft.WinUI.dll`、兩個 `.xbf` 與全部 projection DLL **在它失敗之前就已經寫好了**，exe 真的開得出窗。我差點拿這個去要「裝 Visual Studio 的 UWP 元件」的授權（好幾 GB）—— **看到 MSB4062 先去輸出資料夾看東西在不在**。繞法試過三個都沒用，寫在 `WinUiOracle.csproj` 的檔頭，不要刪 | 2026-12-16 建 WinUI oracle |
| 102 | **`read-names.ps1 -NoBuild` 會讀到上一次的 exe** | 改了 `MainWindow.xaml` 再帶 `-NoBuild`，量到的是**舊視窗**，而眼睛看的是新 XAML。實際踩到的樣子是「read 0 probes」，但運氣差一點就是**乾淨地通過** —— 跟「`mv` 會讓 `dotnet build` 跳過重建」同一類 | 2026-12-16 驗 read-names.ps1 的四條退出路徑 |
| 103 | **在 Bash 用 `cmd \| tail; echo $?` 讀到的是 `tail` 的離開碼** | 同一天犯兩次：先把 `gh pr checks` 的 8（還在跑）讀成連線失敗，再把 `read-names.ps1` 的 1 讀成 0 —— 第二次差點讓我寫下「比對是假綠燈」這句錯話。要離開碼就**不要接管線**，導到檔案再讀 | 2026-12-16 |
| 104 | **把顯示語言記成一列，結果那一列自己會跳** | `P_ProgressRing` 的名稱是框架自己的在地化字串（zh-TW 上是「忙碌 」，含尾隨空格），所以凍結表只在同一種顯示語言下可比。為了讓這件事自己說明，我把 `CurrentUICulture` 也記成一列、對不上就 exit 2 —— **那個讀數在連續幾次執行之間在 `zh-TW` 與 `en-US` 之間跳**，而量到的名稱每次都是中文那個（41 列對 41 列，只有 culture 那列不同）。那一列量的是**讀取端自己的執行緒**，不是產生名稱的 App。拿掉了：**隨機變紅的閘門就是會被關掉的那種**（憲法第 4 條）。為什麼跳不知道，腳本外面連抽六次都是 `zh-TW`（`InstalledUICulture` 是 `zh-HK`，所以 `en-US` 兩個都不是） | 2026-12-16 量 WinUI 第二輪 |
| 121 | **測試裡有三處牆鐘預算的餘裕窄到會自己紅**（原本這一條寫「12 處」，**那是誇大的，見下面**） | 2026-12-17 在 main（`af5455c`）上重驗時跑出 1 筆失敗、**我沒抓到是哪一條**（輸出導到 `/dev/null` 只留 `tail -1`）。之後連續 13 次全綠，所以差點就寫成「偶發、不明」結案。 ⚠ **追出來了**：`Assert.True(clock.Elapsed < TimeSpan.FromSeconds(N))` 這個形狀當時有 12 處（`node` 掃 `tests/` 數的）。拿 trx 的逐筆時間對預算算餘裕，**真正窄的只有三處**：`RobustnessTests.Many_siblings_are_not_quadratic`（2.57s／10s）、`FixTests.Many_fields_are_not_quadratic`（7.32s／30s）、`WalkTests.Doubling_without_stops_ends`（5.75s／30s）；**其餘九處是 16～5000 倍**。 ⚠⚠ **這一條原本的標題寫「12 個牆鐘預算，是會隨機紅的閘門」，那句話不對**：同一次加壓（120 個負載行程、套件 10s → 74s）只有**兩條**紅，九處一條都沒動。把餘裕 5000 倍的跟 1.8 倍的寫成同一回事，等於把下一個人推去改九個沒問題的地方 —— 跟 #68 那個「基準值 24」是同一種錯（**拿數量當訊號**）。 ⚠ **實際壓出來過**：20 核，開 40 個吃 CPU 的迴圈 → 套件 10s 變 20s、全綠，但 `Many_siblings` 只剩 **1.8 倍**餘裕；開 120 個 → `FixTests.cs:412`（30.97s）與 `RobustnessTests.cs:68`（33.31s）**兩條同時紅**，錯誤訊息就是那串 Elapsed。原本那次只紅 1 筆，對得上「慢得比較少、只有餘裕最小的那條中槍」（**但無法證明**，那次的輸出沒留）。 ⚠ **CI 從來沒紅過**（main 最近 8 次 run 全部 `attempt=1`），所以它只在本機、只在機器忙的時候開火 —— 最容易被當成雜訊的形狀。 ⚠ 跟坑 104 同一條（隨機變紅的閘門會被關掉，憲法第 4 條），差別是 104 看得見所以拿掉了，這三處藏在「跑得夠快」的日子裡。 ⚠ **修法見下面「不看時鐘怎麼守複雜度」那一節**（2026-12-17 做完）：兩條複雜度的改成比成長的次方（`Kit.Growth`），兩條走訪的直接拿掉時鐘（上限釘死、輸出已經在斷言了），剩八處照舊並把餘裕寫下來。 ⚠ 查的過程另外踩到兩個：**Git Bash 的 `grep -c $'\r'` 對純 LF 的檔案照樣回行數**（我因此判斷錯換行方向，拿 node 做「還原」把 `CliTests.cs` 寫成 `\r\r\n`，大了 327 位元組；有備份所以沒進任何 commit —— **判斷換行要用大小比**，`tr -d '\r'` 之後大小一樣 = 本來就是 LF）；以及 **`dotnet build … \| grep error; echo $?` 讀到的是 grep 的退出碼**，我因此以為建置過了、其實跑的是舊的 binary，四條測試「紅」了半天（坑 103 第三次）。 ⚠ 最大的教訓還是：**跑測試不要把輸出丟掉**。第一次失敗如果留了 `--logger trx` 或整份輸出，這一整輪都不必做。 | 2026-12-17 加壓實測（trx 逐筆時間 ＋ 40／120 個負載行程 ＋ 兩個變異） |
| 154 | **MAUI 的 `x:` 是 2009 那個命名空間，`Markup.NameOf` 只認 2006 的** | MAUI 元素的 `x:Name` 一律讀成沒有，於是 `Project.CodeSets` 那幾道「code-behind 改了它／處理了按鍵」的門在 MAUI 上**從來沒開過** —— 名稱那一輪就在，沒有一條測試會紅，因為測試頁沒寫 `x:Name`。是寫鍵盤那一支的 code-behind 測試才發現（坑 133 的同一個形狀，換一個框架又踩一次）。`NameOf` 現在兩個都認；變異驗過 | MAUI 其餘七組 |
| 155 | **拿 `ActualWidth` 當點得到的範圍，結論整個反過來** | 第八輪量到「10 寬格子裡 CheckBox 排出來 120」，於是寫「格子卡不住下限」、讓下限擺在 `Slot` 之後、`AtLeast` 下限到位就回 true —— **而 10 寬的格子把超出去的那一段裁掉，只點得到 10**。`<CheckBox Width="20"/>` 在 10 寬格子裡一直被發通過證明，是假綠燈。同一輪的「Button 20 寬也沒被卡成 10」也是同一個錯。坑 125／126 的同一家族：**量的那個數字要是使用者碰得到的那個**。改量 hit test 之後四個框架四種答案，見「格子會不會裁掉點得到的範圍」 | 2026-12-24 四個框架的 hit test |
| 156 | **螢幕閱讀器一啟動，Windows 自己開的視窗就搶走前景，三支量測腳本一站都沒量就停手（exit 4）** | NVDA 會開「設定 > 協助工具」、Narrator 會開「朗讀程式」首頁（約 10 秒後還會再跳一次）。`nvda.mjs`、`nvda-avalonia.mjs` 原本的做法是「`SystemSettings.exe` 啟動前不在、啟動後在，就 taskkill 它」—— **而 `SystemSettings.exe` 在背景掛著（暫停）很常見**，那道判斷永遠不成立，於是每一下 Tab 都送進設定視窗：靜態那份 87 案錄到 0 案、走訪 28 案錄到 0 案，**exit 0、檔案照寫**（看起來是跑完了）。`narrator-avalonia.ps1` 根本沒處理首頁，exit 4。⚠ 改成 `prototype/reader-popups.ps1`（`reader-popups.mjs` 包給兩支 node 用）：啟動閱讀器**之前**先記下已經開著的視窗，之後只關新冒出來、背後程序是 `SystemSettings` 或 `NarratorQuickStart` 的 `ApplicationFrameWindow`（看 CoreWindow 子視窗的程序，**不看標題** —— 標題是在地化的「設定」「朗讀程式」）。「設定」送 WM_CLOSE；**「朗讀程式」首頁只縮小、不關** —— 關掉它 Narrator 兩秒後就跟著結束（實測），腳本就以「Narrator 沒起來」exit 5。不殺程序、不改「啟動時顯示首頁」的設定。⚠ **關掉閱讀器時「設定」會再跳一次**（約 3 秒後），所以三支腳本都在閱讀器關掉之後多盯 4 秒才停 —— 第一版停得太早，那個視窗留在前景，下一次跑把它當成使用者自己開的、不動它，結果探針視窗叫不到前景（exit 3）。⚠ 「錄到 0 案、exit 0」是坑 98 的形狀：`nvda.mjs` 寫檔前不檢查錄到幾案，所以比對凍結檔才看得出來（整份 `zh`／`en` 變 null）| 2026-12-26 重跑 NVDA、Narrator |
| 153 | **MAUI 的選單項目與格子不交 AutomationId，照 id 找探針會把「念得出來」量成「不在」** | 右鍵選單的六個項目都寫了 `AutomationId`，凍結檔一開始全是 `peer|…|absent` —— 而傾印裡它們明明在、名稱都對。改成照順序記（`menu|`），探針上的 id 拿掉，不然「不在」那一列是假話 | MAUI 第二輪 |
| 152 | **用嵌入 API 量 MAUI，工具列與選單列根本畫不出來** | 第一輪的視窗是 `ToPlatformEmbedded` 轉出來的元素，第二輪放 `ToolbarItem` 進去，一個節點都沒有，看起來像「工具列項目不在樹上」。換成 `MauiWinUIApplication` ＋ NavigationPage 才有 —— **量不到要先懷疑儀器**（坑 125 同一類） | MAUI 第二輪 |
| 151 | **MAUI 的 BasedOn 只限深度、不限分支** | 同一個鍵可以有好幾份樣式（不同檔），一路 BasedOn 下去是 k^10 —— 坑 25 又一次，提交後的自動安全審查抓到的。一次 `Why` 共用一份走過的樣式。⚠ 測試第一版 5 份 × 10 層，舊寫法 2 秒跑完、**照樣綠**；10 份才會卡住（變異驗過）。**守複雜度的測試要先讓它在壞掉的版本上真的紅** | MAUI 那一輪 |
| 150 | **MAUI 的隱含樣式不分範圍，一個測試頁擋掉整個 repo 的 Button** | 見「.NET MAUI：名稱那四組接上」那一節：dotnet/maui 2,208 個擋著，其中絕大多數只因為 `Maui34039.xaml` 在 `<Button.Style>` 裡設了 `ImageSource`。**混在一起「多算只會多擋」，但多擋到 60% 就是把規則關掉** | MAUI 那一輪的語料 |
| 149 | **`<RadioButton.Content>` 裡放元素，被當成讀不懂的屬性值** | 第一版用 `Value()` 讀 Content，屬性元素裡有元素就回 PlatformHint、整個擋著 —— 結果 `P_RadioView`、`P_RadioTwoLabels` 這種量到是空的也不報。屬性與屬性元素要分開讀 | MAUI 探針對照測試 |
| 148 | **`read-names.ps1 -Update` 用 `WriteAllLines` 寫出 CRLF** | repo 釘 LF，凍結檔一更新就整份變了。改 `WriteAllText` ＋ `\n` | MAUI 那一輪 |
| 147 | **ActivityIndicator `IsRunning="True"` 讓 UIA 的 FindAll 卡死** | 動畫一直在改樹，FindAll 回 0x80131505（逾時）。探針裡不放執行中的那種 | MAUI 那一輪 |
| 146 | **UIA 的 Name 是空字串跟這個節點不在，凍結檔要分得開** | 凍結檔用 `[empty]` 標空字串、`peer|…|absent` 標不在，不然 Stepper「自己不在樹上」跟「有節點、名稱是空的」長得一樣 | MAUI 那一輪 |
| 145 | **從 `Probes.cs` 抽探針時沒還原 `$"…"` 的 `{{`／`}}`** | `{{Binding #L1}}` 讀不懂，LabeledBy 那兩支被擋著、**看起來是規則保守，其實是測試沒比到**。是把「擋著的探針」整串印出來才看到。抽取式要分插值字串與一般字串 | Avalonia 名稱那一輪 |
| 144 | **主題沒量過用 Blocked，混用專案的 WPF 那半邊被拖下去** | v2rayN 89.5% → 44.4%、HandyControl 91.5% → 55.9%，預設門檻下兩個整個 exit 3。專案改不了主題 → NotJudged（XamlFit 坑 157 同一條） | Avalonia 名稱那一輪的語料 |
| 143 | **變異測試之後直接跑語料，跑到的是最後一個變異** | 最後一個變異改的是內嵌的 `known-controls.json`，還原之後沒重建，`corpus-run.sh` 又不建置 —— 那次語料跟「還沒加這個功能」一模一樣。是「加了一道門、語料一個數字都沒動」這件事不合理才查到。**跑語料前 `dotnet build src/XamlA11y.Cli -c Release`，看到 `xamla11y.dll` 那一行**（跟 mv 讓 build 跳過重建同一家族） | ModernWpf 那一輪 |
| 142 | **WinUI 視窗一開就崩潰（0xC000027B），看不出是哪一支探針** | 第十三輪加了八支系統樣式探針，視窗開就死，`Loaded` 裡包的 try/catch 也沒寫出任何東西 —— 死在解析 XAML 的時候，還沒到 Loaded。**一支一支拿掉重跑**才找到是 `TabViewCloseButtonStyle`（它的資源只在 TabView 裡）。**generic.xaml 裡找得到那個鍵 ≠ 在別的地方套得上** | 第十三輪 |
| 141 | **探針名字的前綴撞到既有的那一組** | 第十一輪的開關探針一開始叫 `P_Toggle*`，測試用前綴挑「這一輪的探針」，於是把既有的 `P_ToggleButton`／`P_ToggleSwitch` 也算進來，數字對不上。改名 `P_Ts*` 重量。**挑一組探針用的前綴要先 grep 一次凍結表** | 第十一輪 |
| 140 | **makepri 在 Git Bash 裡收到的是被改寫過的路徑** | `/cf` 被 MSYS 當成路徑轉成 `C:/Program Files/Git/cf`，makepri 回 `Unknown option`。從 Bash 叫它要 `export MSYS2_ARG_CONV_EXCL='*'`（`read-names.ps1` 是 PowerShell，沒有這個問題） | 第十一輪 |
| 139 | **找不到主人的 `.resw` 被整份丟掉，於是「鍵在別的專案」看不到** | powertoys 的 PowerRenameUILib 是 C++ 專案（`.vcxproj`），第一版只認 `.csproj`／`.vbproj`，那 21 份 `.resw` 沒進索引；而 Settings.UI 的 `FileCreationButton` 在自己的 `.resw` 找不到、在 PowerRename 那份有 —— 照「哪裡都沒有」判成圖示字元當名稱，**假紅燈**。修法兩半：認 `.vcxproj`（`corpus-fetch.sh` 也要抓它），**以及**還是找不到主人的 `.resw` 也收進索引（只用來回答「別的地方有沒有」）。⚠ 語料抓的副檔名又一次決定了語料能證明什麼（坑 98） | 第十一輪語料 |
| 138 | **一個 Group 的名稱是空的，不代表螢幕閱讀器念不出東西** | AutoSuggestBox 那一列是 `Group|-`，看起來就是沒有名稱；焦點落在它裡面的文字框，而那一個的名稱就是預留字。**只讀探針自己那個節點，會把「念得出來」量成「念不出來」**。腳本現在對 Group 型探針多讀一列 `inner|` | 第十一輪 |
| 137 | **框架預設給的字不是名稱，專案寫的同一個屬性卻是** | ToggleSwitch 的「開啟／關閉」量到不是名稱（`P_FcToggleSwitch`），所以直覺會說「`OnContent`／`OffContent` 不算」——量到的是專案寫了就算。第一次跑語料因此多了 80 筆假紅燈。**同一個屬性，預設值與明寫的值可以是兩個答案**，跟第八輪「主題的 MinWidth 是 Setter、本地值贏」同一家族 | 第十一輪語料 |
| 136 | **測試頁面沒有 `using:` 就被當成 WPF 稽核** | 第十一輪的測試第一次全紅：頁面只宣告了 WinUI 的預設命名空間（跟 WPF 同一個 URI），沒有 `using:` 也沒有 WinUI 鄰居，所以 `DialectOf` 照預設當 WPF，`.resw` 那條路一次都沒走。WinUI 的測試頁要帶一個 `xmlns:l="using:A"` | 第十一輪 |
| 135 | **UWP 的 `.resw` 前綴讓 WinUI 3 啟動就崩潰** | 想量 `[using:Windows.UI.Xaml.Automation]AutomationProperties.Name`（UWP 的寫法）有沒有效，結果視窗一開就以 0xC000027B（XAML 例外）結束 —— WinUI 3 沒有那個命名空間。所以**那個寫法在 WinUI 3 上沒量過，量到的是它會讓 App 當掉**。工具照樣把任何 `[using:…]` 前綴拿掉再比，因為 UWP 專案用那個寫法是對的；**UWP 本身沒量過**，跟 Uno 那個但書同一類 | 第十一輪 |
| 134 | **抄系統樣式抄來的「設成預設值」被算成通過** | powertoys 有 28 行 `<Setter Property="UseSystemFocusVisuals" Value="{StaticResource UseSystemFocusVisuals}"/>`（從 WinUI 的 generic.xaml 抄來的，套到 **244 個元素**），第一版先是全部 Blocked（244 筆，可解析率 32.2% → 26.1%），把資源認成 True 之後又全部變 Pass（32.2% → **44.9%**）—— 兩個方向都錯，後一個是坑 26 那種灌水。寫的值等於預設 = 沒人改，**不是候選**。nugetpe 的 Uno 樣式寫的是字面 `Value="True"`，同一件事 | 第十輪語料 |
| 133 | **WinUI 的檔讀不到自己的 code-behind** | `Project.CodeBehind` 只在 `Docs` 裡找檔，WinUI 的檔在 `NamesOnlyDocs` —— 所以第九輪鍵盤規則那兩道「code-behind 處理了」的門**從來沒開過**，而測試是用「別的 .cs」寫的，沒有一條會紅。是第十輪寫焦點規則的測試、照慣例把程式碼放進 `Page.xaml.cs` 才發現。⚠ **一道門從來沒開過，看起來跟「語料上剛好沒有那種寫法」一模一樣** | 第十輪 |
| 132 | **焦點量測第一版拍錯了地方，兩次** | (1) 從螢幕拍（GetDC＋BitBlt）：預設 Button 量到 **0**，正向對照當場不成立 —— 那一張拍到的根本不是探針（座標換算的事，沒追到底，改用 RenderTargetBitmap 就不需要了）。(2) RenderTargetBitmap 拍整塊再裁：誰的焦點框畫到區域外面，整張圖就變大、原點就移，前後兩張對不齊，**連 `UseSystemFocusVisuals="False"` 的都量到一千多個像素在變**。改成每一支各包一格、只拍那一格，兩張大小不一樣就直接說 `size-changed`。⚠ 兩次都是 `WINUIORACLE_DUMP` 把圖存出來、**用眼睛看**才知道的；數字本身看起來都很合理 | 第十輪 |
| 131 | **WinUI 桌面版的 `FocusManager.TryMoveFocus` 兩個多載都不能用** | 第九輪原本想先用它走一遍當對照：不帶 `FindNextElementOptions` 的丟 COMException（桌面 App 一定要給 SearchRoot），帶了又丟 ArgumentException（Next／Previous 不收 options）。所以只有真的按 Tab 那一份 —— 那本來就是使用者按得到的那一份。⚠ 這個例外丟在 `async void` 裡，第一次的症狀是「App 沒寫檔」，看不出原因；現在 `RunKeysAsync` 外面包一層，把例外寫成 `keys|error|…` | 第九輪 |
| 130 | **WinUI 的檔不進樣式索引，所以「樣式關掉了 Tab」整批看不到** | `Project.Load` 刻意不把 WinUI 檔放進 `Project.Styles`（那是 WPF 的）。名稱規則不需要它，鍵盤規則需要：第一版語料 +32 筆裡 4 筆是樣式或建構式已經設了 `IsTabStop=False` 的自訂控制項。⚠ 其中 3 筆是**隱含樣式只寫 `BasedOn`、Setter 在具名的那一份** —— 跟 WPF 那支 SilentRule 註解裡寫的「函式庫作者的 Generic.xaml 常只寫 BasedOn」一模一樣。**WPF 那邊踩過的坑，換個框架會再踩一次**，寫新框架的規則前先把舊規則的每一道門讀過 | 第九輪語料 |
| 129 | **探針要照語料的形狀寫，第三次** | 第一批 `ContentControl` 探針的內容是一段字，語料上的幾乎都是「只有 ContentTemplate」或「空的、等程式碼塞頁面」。拿前者的答案去背書後者的 25 筆是推論，補了四支照語料寫的探針才是量測（坑 TreeViewItem 那次、第六輪範本零件那次是前兩次） | 第九輪 |
| 128 | **「容器包著真的控制項」只認框架型別名** | powertoys ShortcutGuide 那個 `PointerPressed` 關閉遮罩的 Grid 包著 `MainPaneControl`、`TaskbarPaneControl` —— 專案自己的 UserControl。只看型別名的話它是「空的容器」，報成只能用滑鼠，而 Esc 早就在 code-behind 處理了。要用 `Project.BaseOf` 問它是不是控制項 | 第九輪語料 |
| 127 | **`rules` 那一段的數字與清單沒人守，所以 0.3.0 發出去就對使用者說了假話** | 第八輪把 target-size 接上 WinUI，README ×2、CLAUDE.md、CHANGELOG 全改對了，**只有 `Usage.cs` 的框架那一段沒改** —— 它還寫著「名稱那**四**組」「**七**輪、**143** 支探針」，而且**把「點擊目標大小」列在「還是只對 WPF 查過、一條都不跑」那一串裡**，而它正是剛開始跑的那一組。讀 `rules` 的人會得出「我的 WinUI 專案不可能有 target-size 的 finding」。⚠ **`CliTests.The_rule_catalogue_says_which_frameworks_it_reads` 就是為了擋這一類而寫的，而且上一輪真的擋到過**（它的註解還記著「2026-12-17 實際發生過」）—— 但它釘的是**標籤**（「只查名稱」在不在、WinUI 有沒有留在「不稽核」那一列），**釘不到數字也釘不到清單**。坑 68／115 的同一個形狀：手寫的數字沒人守，而這次連「手寫的清單」都在。⚠ 修法不是把數字改對，是**讓它算出來**：`ran`／`skipped` 從 `Kinds.StaticChecks` 配 `WinUiRules.Ran` 分，跟 `Trust` 那句「N 組跑了、M 組沒跑」同一個真相源（`Trust` 一直都是算的，這一段從來不是）。探針數還是寫在程式裡，但有測試拿凍結表的實際列數對帳。⚠ **寫那條測試的時候自己又踩一次「拿錯尺」**（坑 119）：第一版拿 `File.ReadAllLines(...).Length` = **254** 當探針數，而腳本印的 174 是**非註解的那幾列**（檔裡有上百行 `#` 的量測紀錄）。測試一跑就要求「254 probes」—— 數字對不上腳本，而那正是它要守的東西。⚠ 變異驗過兩個：探針數改回 143 紅 1 條；把 target-size 挪回「不跑」那一串（0.3.0 的原貌）兩種語言各紅 1 條。 | 0.3.0 發版後實際裝起來跑 `rules` 才發現 |
| 126 | **語料全綠，而那個綠燈底下藏著一個假綠燈** | 第八輪的 `Floor` 第一版**無條件**套主題的最小尺寸，所以 `<CheckBox Width="20" MinWidth="16"/>` 會被算成 120 寬然後 **Pass**。量過才知道錯：`MinWidth="32" MinHeight="26"` 的 CheckBox 排出來是 **32×26**（`size|P_SzMinCheckBox`）—— **本地值贏過樣式 Setter**，而主題的最小尺寸就是預設樣式的一個 Setter。⚠⚠ **語料一個數字都沒動**：全 55 個專案裡唯一寫 `MinWidth` 的是 nugetpe `TreeViewItem.xaml:124`（32），32 ≥ 24，兩種算法都 Pass —— 退出碼、finding、每一項計數器與理由全部相同，`corpus-diff.mjs` 說 `no change`。⚠ 抓到它的是**把「算出來的」跟「原值」兩欄並排印**（`floor=120x|raw=32x`），不是語料、不是測試。⚠ 這跟坑 98／99 是同一句話的另一面：那兩條是「空的結果長得跟乾淨的結果一樣」，這一條是**「正確的結果底下可以藏一個錯的中間值」** —— 而錯的方向是假綠燈，沒有人會來查。**語料全綠不是證據，兩個數字並排才是。** | 第八輪實查（74 筆候選逐筆印出來） |
| 125 | **拿 UIA 的 `BoundingRectangle` 量尺寸，而這支 oracle 的視窗開在螢幕外** | 12 支探針裡 **10 支回 `offscreen`**（`IsOffscreen=True`、w/h 是 `-Infinity`、y = −3953），而**兩個 ComboBox 剛好讀得到** —— 所以第一眼看起來像「只有 ComboBox 這一種量得出來」。⚠ **那個誤讀比全部失敗危險**：全部失敗會逼人去查儀器，兩格有數字會讓人下一個型別結論。⚠ 第一個假設（探針被擠到畫面外）也是錯的，把它們搬到最前面、面板改橫的之後照樣 10 支 offscreen；是**印出原始值**才找到真正的原因。要量版面排出來的大小就從 App 裡面讀 `ActualWidth`／`ActualHeight`（本來就是 DIP、不管視窗在哪裡） | 第八輪量 target-size |
| 124 | **讀 SDK 的 `generic.xaml` 算證據，但常數的名字會騙人** | 裡面有 `ComboBoxThemeMinWidth`（64）與 `ComboBoxMinHeight`（32），看名字會以為 ComboBox 有下限 —— 樣式根本沒拿它們當 Setter，**量到的是明寫的 20 贏**。`PasswordBox` 反過來：直覺會抄 TextBox 的 64×32（同一家族、同一份主題），量到的是 20×20。⚠ **常數存在 ≠ 樣式用了它**，而這兩格剛好是整張表最容易抄錯的，所以各有一行測試釘著 | 同上 |
| 123 | **我推薦給使用者的兩組規則，實查之後語料證據是零** | 說 `same-names` 與 `visible-text` 是「最便宜、不用新的量測」，接著把 `WinUiNameRule` 插了探針跑全語料：`name-differs` 的候選 **4 筆、沒有一筆有畫面文字可比**；`same-names` 的 56 個具名元素湊不出**一組**同容器同型別同名的。⚠ 根因是一個數字：那四個 WinUI 專案裡 `x:Uid` 出現 **2526** 次，`AutomationProperties.Name` 只有 **171** 次、其中 **150 次是繫結** —— **兩條規則都要「兩個讀得到的字串」**，而 WinUI 把名字放在 `.resw`。⚠ 這正是 XamlFit 坑 158 那句話（路線圖上的規則要先有語料證明它卡住了），只是這次是我自己先給了建議才去量。**建議也要先量過再出口。** | 第八輪開工前 |
| 122 | **`node -e` 的字串裡有單引號，就會被 shell 吃掉，而且它寫不出東西來也不報錯** | `'facts/winui-names.txt'` 這種字面值讓整段變成 `Unterminated template` 加一串 `command not found`，**檔案一個字都沒改**。坑 15（heredoc 吃反斜線）的同一家族。做法：把腳本寫進 `.cjs` 檔再 `node "$S/x.cjs"`（**`.mjs` 是 ESM，`require` 是 undefined**），需要單引號就 `String.fromCharCode(39)`。⚠ 同一輪還踩到**反引號在 JS 樣板字面值裡**（中文註解裡的 `` `Width="20"` ``）會直接 `SyntaxError` —— 那一種要把替換文字寫進 `<<'EOF'` 的 heredoc 檔，再用 `.cjs` 讀進來拼 | 第八輪 |
| 120 | **判一段標記之前沒看它周圍** | 把 powertoys 的 `<ListView AccessibilityView="Raw">` 寫成「很可能是個真問題」，還列進待辦。它正上方就有一個 `LiveSetting="Assertive"` 的朗讀元素，code-behind 真的在 `RaiseNotificationEvent` —— 人家是刻意自己接管朗讀。**要寫一條規則之前，先把它會開火的每一處連同上下文讀過**；189 處讀完之後，能站的語料是 0 處。 |
| 119 | **量「有多少是假的」卻拿錯尺** | 拿 `WinUi.Measured` 去掃全部 60 個專案，算出「2073 處是假的」。WPF 專案裡的 `AppBarButton` 是**它們自己定義的類別**（modernwpf 真的有 `AppBarButton.cs`），跟 WinUI 同名而已，建議其實是對的。正確的是看改動實際碰到哪些專案（四個，1351 → 7）。**跨框架同名會把兩件事混成一件。** |
| 118 | **引數的意思藏在呼叫端看不到的地方** | `ctx.Blocked(…, control)` 的第四個引數等於「列為不認得的控制項」，但從呼叫端完全看不出來，所以 11 處裡有 10 處傳錯，叫人家把 Button 宣告成 Button（語料 1351 處）。`Judgement.Control` 全程式只有那一個消費者，等於那個引數**就是**那份清單。 |
| 117 | **「沒有東西可查」被拿去講「沒查」** | HTML 報告候選 0 就印「沒有東西可查」，於是純 Avalonia 專案（一個檔都沒分析）的 11 組全部拿到這句話 —— 一張完整的清白證明，發給一個讀不了的專案。⚠ 而那段程式**自己的註解**寫著「看的人要分得出『沒有東西可查』跟『沒查』」，釘它的測試 summary 也這樣寫、斷言卻只做了前者。**註解與測試名稱講對了不代表程式做對了**，這是第三次（坑 112、116 同類） | 全語料 102 組被誤標 |
| 116 | **兩種完全不同的情形共用一句話，括號裡補一段救不了** | 「都不是 WPF……結果不可信」同時給純 Avalonia（一個檔都沒分析）跟純 WinUI（名稱全查過、報了 47 筆）用。後者加了「（其中 19 個只查了名稱）」想補救，但**句子的主幹還是「都不是 WPF」**，讀起來仍然像什麼都沒查。要分成兩句才算分得開 —— 跟坑 112 同一類，而且同樣是「寫得很像有道理」所以沒人質疑 | 那道門的分母這一輪 |
| 115 | **手列的清單抓不到你新加的東西** | `Every_reason_this_rule_gives_has_a_chinese_translation` 的理由清單是手打的，所以第六輪新加的兩句一句都沒被檢查，清單裡還留著一句規則早就不再吐的話。改成從 `WinUiNameRule.cs` 抽字串之後，**立刻抓到 `default:` 分支那句從來沒有中文** —— 跟 PR #59 同一種漏，只是躲在另一條路上。手列的清單等於沒有清單 | 第六輪的變異測試 |
| 114 | **`AccessibilityView="Raw"` 的元素根本不在那棵樹上** | 這支工具以前完全不認得這個屬性（`grep AccessibilityView` 零筆）。量到的是 `peer|P_RawButton|absent` —— 不是「名稱是空的」，是**整個元素不在 `FindAll` 走的那棵樹上**（而那棵正是螢幕閱讀器走的 control view）。powertoys 的 `Controls/ContextMenu.xaml` 那個 `<ListView>` 就是這樣被誤報了一筆 | 第六輪 |
| 113 | **「這是框架的型別嗎」這個判斷我連錯兩次** | 第一次問「KnownControls 認得它嗎」——`TeachingTip` 與 `ScrollBar` 都是框架的、都不在表上，門就開著放過去。第二次改問「TargetType 有沒有前綴」，以為專案自己的型別才要前綴 —— 但 `muxc:` 指的是 `using:Microsoft.UI.Xaml.Controls`，一樣是框架的。**兩次都是語料抓到的，不是測試**。正解是把前綴解析成命名空間再看它指到哪 | 第六輪 |
| 112 | **一句寫得很像有道理的理由，可以四種情形裡錯三種** | 「範本零件的名稱從套用範本的元素流進來」這句話三輪沒人質疑。第六輪量完：裸零件、宿主有名稱的零件、光禿 `ContentPresenter` 的零件，**三種名稱都是空的**，只有內容真的走 `TemplateBinding` 的那一種成立。一律擋著看起來很安全，其實是把真問題跟拿不到混在同一句話裡（憲法第 2 條） | 第六輪 |
| 109 | **框架自己會給名稱的型別，照表判就是假紅燈** | 第五輪量 `DatePicker`／`TimePicker` 的時候撞到的。那張表把這兩種放在「看 Header」，看起來合理 —— 但 `P_DatePickerBare`／`P_TimePickerBare` 什麼都沒設，UIA 回報的 Name 是「日期選擇器」「時間選擇器」，**框架給的在地化字串**，跟 `ProgressRing` 的「忙碌 」同一類。⚠ 實測：把這兩種從 `WinUi.SelfNaming` 拿掉，語料上立刻多 **6 筆假紅燈**（powertoys 4、autodarkmode 2，每一筆都是 `SettingsCard` 裡的裸選取器）。⚠ 而且 `SelfNaming` 原本只有 `NameSource.NoText` 那一條在查 —— 這兩種走的是 `Header`，所以會一路掉到「沒有名稱」。修法是把 `SelfNaming` 移到 `Missing()` 裡統一查，**少放一條就是一批假紅燈，而那很難從測試上看出來**。⚠ 同樣不能比對名稱的字串內容（換英文機器會是 "date picker"）。 | 第五輪實查（22 個探針、55 個語料專案） |
| 110 | **「有探針」不等於「量到了」** | 第五輪補探針時被 `Every_judged_winui_type_has_a_probe_behind_it` 抓出來的：`P_MenuItem` 這個探針確實寫在 `MainWindow.xaml` 裡，所以那條測試（從 XAML 回推探針）認定 `MenuFlyoutItem` 量過了，要求它進 `Measured`。可是 **MenuFlyout 關著的時候項目根本不會被實體化**，那一列凍的是 `peer|P_MenuItem|absent`。把它算成量過，等於把一個拿不到答案的型別放進判定。⚠ 修法：回推的時候先扣掉 `absent` 的探針，並加一組 `WinUi.Unrealizable`（`ComboBoxItem`、`MenuFlyoutItem`、`ToggleMenuFlyoutItem`、`TreeView`）配專屬的理由句 —— **「量了而量到的是量不到」跟「我還沒去量」不是同一件事**，理由寫錯會讓下一個人去補一個補不出來的探針（上一版 `LabeledBy` 那句的同一類）。⚠ 反方向也釘：`Unrealizable` 裡每一種都要有一個 `absent` 的探針證明它，不然那一組會變成「想擋什麼就寫什麼」。 | 第五輪實查 |
| 111 | **容器要自己的名稱，項目有名稱救不了它** | 我自己在第五輪的測試裡寫錯的：`Assert.Empty(WinUi("<GridView><GridViewItem Content=\"一格\"/></GridView>"))` —— 以為項目有名稱容器就沒事。測試紅了，而**錯的是我的預期不是規則**：量到的就是 `name|C_GridViewItems|List|-`，兩個項目都有 Name、容器自己是空的。螢幕閱讀器落在那個格線上時什麼都不會念。語料上 5 筆 `GridView` 的 finding 就是這種（顏色盤、相簿牆）。 | 第五輪寫測試時 |
| 108 | **那張表上「會被判定」的型別有 35 種，真的有探針量過的只有 18 種** | 接 WinUI 判定層的時候發現的。`Interactive`／`Inputs`／`Lists`／`Items` 那幾組是照 WinUI 的型別關係列的 —— 看起來像量測結果，其實是**推論**。沒有門的話規則會對 `MenuFlyoutItem`、`NavigationViewItem`、`TabViewItem`、`GridView`、`TreeView`… 開火（憲法第 3 條：每條規則都要來自實查）。 ⚠ **而且表本身就放錯了一個**：`MenuFlyoutItem` 被放進 `Contents`，可是它的字在 `Text`、不在 `Content` —— 照表判它會永遠說「沒有名稱」。powertoys 上實測，這道門擋掉 15 筆。 ⚠ 修法是 `WinUi.Measured`（18 種），規則第二道就問它。 ⚠ **`ComboBoxItem` 刻意不在名單裡，而它跟其他 17 種不是同一回事**：它不是「還沒量」，是**量過而且量不到** —— ComboBox 關著的時候一個項目都不會被實體化（坑 105），所以那一列凍的是 `[none]`。 ⚠ `WinUiTableTests.Every_judged_winui_type_has_a_probe_behind_it` 從 `MainWindow.xaml` 的探針回推核對，兩個方向都釘：往那幾組加型別卻沒加探針會紅。**名單偷加一個沒探針的型別，變異驗過會紅 2 條。** | 接判定層時實查（55 個語料專案） |
| 107 | **「名稱不會從文字來」跟「所以沒有名稱就是錯」是兩個不同的主張** | WinUI 判定層第一版踩的，而且踩得很大聲：powertoys 上一口氣報了 **669 筆**。量到的 `NoTexts` 那一組講的是「這一種控制項沒有『純文字』那一步」——它回答的是**名稱會從哪裡來**，不是**誰需要名稱**。第一版把這一組直接接到「沒有名稱 → 報」，於是 `<ScrollViewer MaxHeight="200">` 被報成 `list-no-name`。 ⚠ 要名稱的是那四組策展過的集合（跟 WPF 那一支同一個範圍），不是「所有沒有文字步驟的」。修完 669 → 356。 ⚠ 這一條的形狀值得記住：**一張量出來的表，接到判定的時候可以接錯**。表是對的、判定是錯的，而且表上每一格都還驗得過。 ⚠ 另外三個也是接的時候才發現的：**範本零件**（`ControlTemplate` 裡的 `<Button x:Name="ActionButton">`，名稱從套用範本的元素流進來，而範本零件三輪都沒量過 —— powertoys 的 `Styles/TeachingTip.xaml` 實測 6 筆假紅燈）、**`PlaceholderText` 忘了接**（量到「在 TextBox 上算、在 ComboBox 上不算」，是那張表唯一的例外，漏接等於對有名字的 TextBox 報沒名字）、**`LabeledBy` 的理由寫錯**（寫成「沒量過」，可是它**量過而且真的有效** —— 不知道的是被指元素寫了什麼字，所以理由要講那一件，不要講假的）。 | 接判定層時在 powertoys 上實跑 |
| 106 | **兩種命名空間記號都有的時候，答案不是 WPF，是「說不出來」** | `DialectOf` 的 `sawUsing && !sawClr` 判 WinUI，而**兩種都有**就掉到最後一行 `return (null, sawClr)` = **「WPF，而且有記號」**。有記號就不進 `ResolveAmbiguous`，所以鄰居全是 WinUI 也救不回來 —— **跟坑 99 同一個形狀**（說不出框架的檔被當成 WPF，還順便鎖住不讓鄰居投票）。 ⚠ **它真的在開火**：`powertoys` 的 `src/settings-ui/Settings.UI/SettingsXAML/Views/NewPlusPage.xaml` 是貨真價實的 WinUI 頁（五個 `using:`、根元素 `NavigablePage`），只因為多宣告了一個**沒在用的** `xmlns:local="clr-namespace:…ViewModels"` 就被用 WPF 的規則判，**兩筆 finding 全是誤報**：一筆拿 WPF 的「`ContentControl` 沒有 `AutomationPeer`」去講 WinUI 的自訂控制項；另一筆報 `<Button x:Uid="FileCreationButton">` 的名稱是圖示字元 —— 而 **`x:Uid` 正是 WinUI 從 `.resw` 帶名稱進來的那條路**，我們看不到那份資源。 ⚠ 語料實查（55 個專案）：兩種記號都有的檔 **13 個** —— avalonia 10（清一色 Avalonia 的目錄 → 投票判 Avalonia，對）、modernwpf 2（目錄裡一個 Avalonia 檔都沒有 → 留在 WPF，對）、powertoys 1（WinUI 占多數的目錄 → 判 WinUI，對）。三個方向都是對的，所以**修法就是「不要標記號」**，把它交回既有的鄰居投票。 ⚠ **不要改成「兩種都有就一律當 WinUI」**：modernwpf 那兩個檔會被誤判成 WinUI 而整個不稽核。測試三個方向都釘（鄰居是 WinUI／鄰居是 WPF／沒有鄰居可問），**兩種錯法都變異驗過**（改回舊行為紅 1、改成一律 WinUI 也紅 1）。 ⚠ 沒有鄰居可問的時候它仍然是 WPF —— 那是**預設**，不是判定。 ⚠ 語料基準動了一列：powertoys findings **9 → 7**、fail 4 → 3、可解析率的 judged 19 → 18、unknown **16 → 8**，其餘 54 列一筆都沒變 | 語料實跑（55 個專案）＋ 三方向最小對照 |
| 105 | **虛擬化的項目「沒出現」跟「沒有名稱」在 UIA 樹上長得一樣** | `ListView`／`GridView` 會虛擬化，看不到的項目根本不在樹上；`ComboBox` 關著的時候**一個項目都沒有**（即使 `SelectedIndex=0`）。所以少一列的意思是「沒被實體化」而不是「沒有名稱」—— 又一次坑 98／99 的形狀。`read-names.ps1` 用 `item|<id>[none]` 把「一個項目都沒有」寫成一列，不讓它跟乾淨的結果長得一樣；`MainWindow.xaml` 的容器刻意給 `Height`、只放兩三筆 | 2026-12-16 量 WinUI 第二輪 |

## 沒做的、知道的

- **DatePicker／Expander 那兩件是照 Windows 的兩個螢幕閱讀器定的**（2026-12-24，見「Narrator 實際念的字」最後）：
  NVDA 與 Narrator 對 DatePicker 意見相反、對 Expander 一致。Orca、VoiceOver 沒量；量出相反的答案時要回來重看。
- **VoiceOver 實際念什麼沒量**（2026-12-23）：macOS 的 AX 那一層量了（見「Avalonia：macOS 的橋接量過了」），
  名稱一對一；VoiceOver 會不會往下念「沒有名稱的控制項底下的文字子元素」要開 VoiceOver 才知道，那是使用者的系統設定。
- **屬性元素形式的資源查找：記下來，但不解析。** `<X.Prop><StaticResource …/></X.Prop>` 的鍵會以
  `Unknown` 寫進紀錄（坑 95），**刻意不去解析成 Found／NotFound**。語料實查的理由：49 個公開專案、
  6088 個 XAML 檔裡，資源標記當成子元素有五種意思，而「真的是這個控制項的一次屬性查找」只佔少數 ——

  | 寫法 | 意思 | 語料筆數 |
  |---|---|---|
  | `<Window.FontFamily><StaticResource …/>` | 真的是一次屬性查找 | 4 筆 / 3 個專案 |
  | `<Setter.Value><StaticResource …/>` | 樣式 Setter 的值 | **0 筆**（4325 個 `Setter.Value` 裡） |
  | `<X.Resources><StaticResource x:Key=…/>` | 資源**定義**（別名），不是查找 | 2 筆 / 1 個專案 —— 排除 |
  | `<ModelVisual3D.Children><StaticResource …/>` | 往集合裡塞元素 | 4 筆 / 1 個專案 |
  | `<DiscreteObjectKeyFrame.Value><StaticResource …/>` | 動畫關鍵影格的值 | 4 筆 / 1 個專案 |

  數字由 `node scripts/corpus-markup-shape.mjs` 跑出來（語料先 `scripts/corpus-fetch.sh`），不是手數的。

  **為什麼不解析**：要分對這五種才敢解析，分錯就是捏造一筆 `NotFound` —— 而 `NotFound` 是 XamlKeys
  拿來擋版的那一個狀態。為四筆語料證據去冒假紅燈的險不划算。`Unknown` 永遠不擋版，所以現在這條路
  **沒有任何假紅燈的可能**，同時也不再說「一次查找都沒走到」那句假話。
  ⚠ 真 App 的筆刷幾乎都寫在 `ControlTemplate` 裡，而範本那條路本來就走每一層的 attribute
  （`TemplateOfChain`）—— 這就是為什麼這個洞的語料筆數這麼小。**不要把小筆數讀成「語料不夠」。**
  ⚠ `Setter.Value` 那一格是 0，程式碼還是收了它：形狀一樣、收它不多出風險（一律 `Unknown`），
  固定案例也守得住。**不要因為語料是 0 就拿掉。**
  ⚠ 這兩個數字第一次寫錯過，錯法值得記：分母用「配對成功的 `<Setter.Value>…</Setter.Value>`」數
  （4061）而不是開標籤（4325）；命中用「區塊內**任何地方**出現資源元素」數（4）而不是**直接子元素**（0）——
  那 4 筆其實是 `ControlTemplate` 裡的 `<Border.Resources>` 別名，是定義不是查找。
  **「在這個區塊裡」跟「是這個屬性的值」是兩件事**，而寬鬆的那種數法會讓需求看起來比實際大。
- **`prototype/UiaOracle` 不在 `XamlA11y.slnx` 裡，所以 `format` 那一關檢查不到它**（2026-12-10 實查：
  `UiaOracle.cs` 51 筆、`WindowCheck.cs` 38 筆、`Check.cs` 7 筆、`LookupCapture.cs` 4 筆既有抱怨）。
  改這個資料夾的時候自己跑 `dotnet format prototype/UiaOracle/UiaOracle.csproj`，並且**只看自己動過的檔**。
- `ItemsControl` 沒有名稱：Axe 會報，這支不判（多半只是排版）。`ProgressBar`、`Calendar`（警告）、`Menu`、`ToolBar`（info）是 `widget-no-name`。清單、表格、樹是 `list-no-name`，警告、不進可解析率（49 個公開專案與 3 個 App 共 697 筆）。2026-11-24 實跑 QuillNest：Axe 在真的畫面上報的按鈕、輸入框名稱全部對得上，多出來的就是清單（後來做成 `list-no-name`）與「兄弟同名」兩類（後來做成 `same-name`，info）。Kindling、Cornea 同一天用複製品（資料夾改指暫存區）也對過，一樣一個不漏。
- 高度引擎：`small-target` 只用明寫的大小與固定的 Grid 格子。沒設大小的是平台預設，WCAG 2.5.8 有例外，所以不需要算預設高度。
- PresentationFramework.Fluent（.NET 9+ 的 ThemeMode）量過了（`focus-themes`），但沒有套件版本可比對，所以當沒量過。
- `.vb` 的類別繼承不跟（code-behind 的 `.vb` 有讀）。

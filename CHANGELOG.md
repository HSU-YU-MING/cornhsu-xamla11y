# Changelog

All notable changes to this project are documented here.
This project follows [Semantic Versioning](https://semver.org/).

## [0.10.0] - 2026-12-28

### Added
- **只查名字的情境不再因為缺鍵盤紀錄而 exit 3。** 情境清單的 `requiredRules.XamlA11y` 寫了、而且沒有點名任何鍵盤規則
  （`task-node-unreachable`、`dialog-focus-not-restored`）時，沒有完整鍵盤操作的紀錄只判名字，鍵盤那一半跳過，
  主控台印「鍵盤沒判」、JSON 報告多 `summary.keyboardNotRequired`。鍵盤操作是完整的照樣判；沒寫 `requiredRules` 照舊嚴格。
  ZeroCel 接進打包時回報的（2026-12-28）：選單開著時按 Tab 就會關，那種畫面錄不到鍵盤操作。共用格式不用改。

## [0.9.0] - 2026-12-28

### 共用畫面格式
- 副本換成上游第 1.12 條那一版：`combination.platform` 多收 `linux`，控制項可以帶 `enabled`（量的時候停不停用）。
  這支工具讀到 `enabled` 就略過（名稱、字寬、資源查找跟能不能按無關），判定不變；沒有這兩樣的畫面資料結果完全相同。

### Upgrading
- **Action 的 `working-directory` 不再經過 checkout 裡的連結**：那個資料夾、或它上面任何一層落在 checkout 裡的，是符號連結或 junction →
  `::error` 點名是哪一段、不跑稽核、exit 2（由最後的 Enforce gate 擋，中間幾步照「CLI exit 2、沒有報告」的路走）。
  **升級要做的事**：`working-directory` 經過連結的，改寫成真的資料夾。checkout 外面的連結照跟（那是跑的機器自己的）。
- **`working-directory` 不存在或進不去，現在是 `::error` 加 exit 2**（跟連結同一條路），不再是 runner 自己讓那一步失敗。

### Security
- 上面那一條是**先查、再進去**：Run audit 那一步不再寫 `working-directory:`（寫了的話 runner 在腳本開始之前就切進那個資料夾 ——
  經過連結，而且連結指到網路分享時，Windows runner 在任何檢查之前就已經連出去、交出機器的憑證）。現在從 workspace 開始、逐段問 `-L`，
  查完才自己 `cd`。照 XamlContrast 2.6.1 的同一個修正。沒有連結的 `working-directory` 什麼都沒變。

## [0.8.0] - 2026-12-26

### Upgrading
- **明寫的 `--config`／`--baseline` 不再經過範圍裡的連結**（Action 的 `config`／`baseline` 輸入同一條）：檔案自己、或往上任何一層資料夾，
  是落在**被檢查的資料夾、目前目錄、或 git checkout** 裡的符號連結或 junction → exit 2，訊息點名是哪一個連結。
  以前 `--config` 是「跑的人自己指的，照舊跟連結」—— 但在 CI 上那個檔是 PR 送得進來的，連結可以把它換成 runner 上的任何檔。
  三個範圍**外面**的連結照跟（指到共用的設定資料夾是正常用法）。根目錄那份 `xamla11y.config.json` 本來就不跟連結，沒變。
  判斷連結用的是寫報告那一條（`Links.OnTheWay`），不是另一套規則。紀錄入口的範圍是畫面檔的資料夾。
  **升級要做的事**：repo 裡用連結指到別處的 baseline 或設定檔，改成真的檔案，或從範圍外面的路徑指它。
- **`audit --baseline` 最多讀 1 MiB**（跟設定檔同一個上限），超過 → exit 2（`cannot read baseline: the baseline is larger than 1 MiB, so it was not read`）。
  量過語料：一筆約 150～210 位元組，1 MiB 約 5,000 筆；最大的 dnspy 1,692 筆是 346 KB。以前整份讀進記憶體，連到一個不會結束的檔就讀到行程死掉。
  `--write-baseline` 寫出超過 1 MiB 的檔時照寫、exit 0，但印一句說下一次 `--baseline` 會拒絕它。紀錄入口的 baseline 照舊 8 MiB。

### Fixed
- **`--prune-baseline` 清得掉 WinUI／UWP、Avalonia、.NET MAUI 的條目**：以前只把 WPF 的檔算「讀過」，其餘三個框架的條目只要檔還在就永遠清不掉 ——
  修好的那一筆之後又改回來，會被舊條目當成已知債蓋住。只點名、不跑規則的（Xamarin.Forms）照舊不清。
- **exit 3 的理由講對門檻是誰給的**：`minCoverage` 從設定檔來的時候，訊息說「設定檔的 minCoverage」，不再說 `--min-coverage`（使用者根本沒給那個旗標）。
- **`recording` 的輸出不寫進連結的資料夾**：`--json`、`--write-baseline`、清過的 baseline 跟 `audit` 走同一個寫法（目前目錄底下經過連結的資料夾 → exit 2）。以前紀錄入口自己寫一份，沒有這道檢查。

### Security
- 上面三條（明寫輸入的連結、baseline 的大小上限、紀錄入口的輸出資料夾）是 2026-12-26 攻擊面分析的結果。
- `fix` 才收集 C# 裡以 Label 結尾的名字（自動修取新名字時避開撞名用的）；`audit`、`walk` 不再對被稽核的 C# 跑那段比對。輸出與退出碼不變。

### Docs
- `SECURITY.md` 那一列講清楚什麼不跟、什麼照跟，並多一列輸入大小的上限。
- `docs/config-schema.md`：`minCoverage` 另外兩個用處（讀不懂的檔佔多少、一個元素都判不了）、`exclude` 不套用在讀套件版本的專案檔上（以及為什麼）、
  `recording` 只讀 `rules`、`standard`、`level`、`language`。`docs/recordings.md` 同一句。
- `action.yml` 那段註解：`fail-on` 留空是內建的 fail（設定檔沒有這個欄位），不是「交給設定檔」。
- `docs/audit-2026-12-24-surface.md`：`version` 留空裝的是跟這一版 Action 一起發的工具（0.7.0 起），不是最新版；紀錄入口現在也印 `baseline not written`。

## [0.7.0] - 2026-12-26

### Upgrading
- **`recording` 的 baseline 鍵帶整個組合，0.6 寫的要重寫。** 鍵的第二段從 `recording:<情境>` 變成
  `recording:<情境>@<平台>/<語言>/<主題>/<控制項狀態>/<翻譯模式>/<縮放>/<寬>x<高>`。以前同一個情境錄了兩個主題，
  同一筆 finding 是同一把鍵：只錄淺色寫的 baseline 讓深色那份的同一筆也算「已知」、exit 0（2026-12-25 資安掃描）。
  **升級要做的事**：用 0.7 跑一次 `--write-baseline` 重寫。舊的檔會被認出來（exit 2，訊息說 `rewrite it with --write-baseline`），
  不會靜靜地把每一筆已知債都變成「新的」。`audit` 的 baseline 不受影響（`keyVersion` 維持 1）。
- **好幾份 `--screen` 可以一起寫、一起清 baseline**：`--write-baseline` 寫全部的聯集（任何一份不可信就整份不寫、exit 3，逐份點名），
  `--prune-baseline` 只清這次錄到的那幾個組合（沒給的主題照留：沒錄到不等於修好）。以前兩個都是 exit 2。`--json` 照舊只收一份。
- **兩份 `--screen` 量的是同一個組合 → exit 2**（`two --screen files record the same combination`）。多半是匯出端忘了換主題，
  照判的話報告會說「兩個主題都錄了」，而其實只錄了一個。
- **Action 沒寫 `version` 時，裝的是跟這一版 Action 一起發的那一版工具，不再是 NuGet 上最新的。**
  以前 `uses: …@vX.Y.Z` 而沒寫 `version:` 的 workflow，今天跑和下個月跑可能裝到不同版的工具 ——
  什麼都沒改，判定卻自己變了，新工具也可能不認得這一版 Action 傳的旗標。
  寫了 `version:` 的照舊裝你寫的那一版。要跟著最新的走，寫 `version: '0.*'` 這種範圍。
  `scripts/verify-readme-facts.sh` 多守一件事：`action.yml` 的預設版本 = CHANGELOG 最新的已發佈版本（`--update` 一起改）。
- **`-h`／`--help` 只在旗標的位置才算說明**：以前參數裡**任何位置**出現這兩個字（連某個旗標的值、`--` 之後的路徑都算）
  就印說明、exit 0、什麼都沒稽核 —— `audit . --exclude -h` 對一個有 fail 的專案回 0。現在 `--exclude -h` 是排除名字含 `-h` 的檔，
  `audit -- --help` 是稽核一個叫 `--help` 的資料夾，`--title --help` 是用法錯誤（exit 2，`--title needs a value`）。
- **`audit` 的輸出路徑撞到自己的輸入就 exit 2**：`--json`／`--sarif`／`--md`／`--html`／`--write-baseline` 指到 `--baseline`、
  `--config`、或根目錄那份 `xamla11y.config.json`（不存在也算 —— 寫在那裡的報告下一次會被當成設定檔讀），或兩個輸出指到同一個檔。
  以前 `--baseline b.json --json b.json` 回 0、把 baseline 換成報告，下一次就 exit 2。紀錄入口本來就擋，現在兩個入口一樣。
- **`fix` 一個 XAML 都沒讀到、或讀到的全都讀不懂時 exit 3**，理由跟 `audit` 同一句（`no .xaml or .axaml files found`／
  `no XAML file could be parsed — result is not trustworthy`）。以前印「0 change(s)… left for a person: 0 finding(s)」、exit 0，
  像是查過了、沒事。讀得到任何一份就照舊（沒東西可改還是 exit 0）。
- **`recording` 的情境清單照四件套的共同規則讀**（XamlAudit 的 `scenario.schema.json`）：`scenarioFormatVersion` 沒有或不是 1 → exit 2
  （以前不看，版本 2 照讀）；`requiredRules.XamlA11y` 點名這一版沒有的規則 → exit 2，訊息點名是哪一條（以前不看，`["made-up"]` 照樣 exit 0）。
  能點名的只有紀錄入口的三條（`recorded-missing-name`、`task-node-unreachable`、`dialog-focus-not-restored`），靜態規則在這個入口不跑，點名也是 exit 2。
  別支工具的 `requiredRules` 與 `controls` 欄位不看。**升級要做的事：情境清單加一行 `"scenarioFormatVersion": 1`**（demo 那份已經加了）。

### Changed
- **套件、Action 與 README 的一句話說明不再只寫「WPF XAML」**：改成「WPF、WinUI/UWP、Avalonia、.NET MAUI」，NuGet 的標籤也補上這幾個框架。
  判定沒變；只是說明早就跟不上它實際讀的範圍（README 的「它讀哪些框架」一節一直是對的，只有第一行沒改）。

### Fixed
- `--help` 不再說「Only WPF XAML is checked」：`audit` 讀 WPF、WinUI／UWP、Avalonia、.NET MAUI（同一支的 `rules` 一直是這樣說的），
  目標清單補上 `.vbproj`、`.slnx`、`.axaml`，並寫明 `walk` 與 `fix` 只讀 WPF。README 兩份的 `fix`、`walk` 兩節也補上這一句。
- **`fix` 只改 WPF 的檔**：WinUI 的頁跟 WPF 用同一個預設命名空間 URI，以前上面寫了 WPF 形狀的 `ToolTip`、`Label` 就會被提議接上
  WPF 的修法（修法只對 WPF 驗過）。現在 WinUI、Avalonia、.NET MAUI 的 finding 一律留在「剩下要人改的」。
- **.NET MAUI 的每一筆 finding 都說「on Windows」**（README 與 `rules` 一直這樣答應）：名稱那幾組的句子本來就帶，
  其餘幾組（`small-target`、`name-differs`、`mouse-only`…）的句子跟 WPF 共用，以前一個字都沒提 Windows，現在句尾補
  「(measured on Windows)」／「（在 Windows 上量的）」。只動訊息的字，判定、嚴重度、baseline 的鍵都沒變。
- **後面沒有元素的 `xamla11y-ignore` 會警告**（父元素的最後一個子節點、後面只剩文字或註解、根元素之後）：它管不到任何東西，
  以前 `unusedIgnores` 與 `invalidIgnores` 兩邊都看不到它（元素刪掉了、註解留著的那一種）。現在列進 `invalidIgnores`，
  說「has no element after it」；退出碼不變。
- **`--screen` 可以給好幾次**（四件套一致：同一個情境的每個組合一份）：每一份各自判、各自印（前面標檔名），退出碼取最糟的。
  以前第二個 `--screen` 是「--screen was given twice」、exit 2。好幾份時 `--json`、`--write-baseline`、`--prune-baseline` 是用法錯誤
  （報告與 baseline 的形狀是一份紀錄；baseline 的鍵不帶組合），`--baseline` 照收；不同資料夾、其中有設定檔時要給 `--config`。
  只有一份時輸出一個字都沒變。`docs/recordings.md` 補上旗標寫法、設定檔在畫面檔的資料夾找。
- `recording --write-baseline` 跟 `audit` 說同一套話：寫了就說「wrote baseline with N known finding(s) → 檔」；結果不可信時
  stderr 說理由與「baseline not written」、stdout 不印報告、exit 3、不寫（以前成功時一個字都不印，不可信時印了報告卻不說沒寫）。
- `xamla11y --screen … --help` 印說明、exit 0（以前是 exit 2「unknown argument: --help」），跟 `xamla11y recording --help` 一致。

### Security
- **GitHub Action 在 `$RUNNER_TEMP` 底下的空資料夾裡裝工具**，不在 workspace 裡：`dotnet tool install` 會讀目前資料夾往上每一層的
  `nuget.config`，而 workspace 是被稽核的 repo —— PR 帶進來的一份 `nuget.config` 可以把 `Cornhsu.XamlA11y` 換成別的來源的同名套件。
  現在只讀使用者層級與機器層級的 NuGet 設定。**用自己的私有來源裝這支工具的人**要把來源寫進使用者層級的設定
  （`dotnet nuget add source … --configfile ~/.nuget/NuGet/NuGet.Config`），寫在 repo 裡的不再生效。
  CI 的本機來源改寫進使用者層級，workspace 另放一份 `<clear/>` 加不存在來源的 `nuget.config`，Action 讀了它就裝不起來。
- **release.yml 從 tag 來的版本號經由 `env:` 進 shell**：以前直接寫在三個 `run:` 裡（`${{ steps.version.outputs.version }}`），
  tag 名可以帶 `;`、`$(`、反引號，推那樣一個 tag 就是在拿得到 NuGet OIDC 的 job 裡執行指令。NuGet 的臨時金鑰也改走 `env:`。
  發版步驟的順序沒動。
- **連結的專案檔不讀**：判斷 .NET MAUI 專案有沒有把 Windows 當目標時，以前會跟著符號連結讀 `*.csproj`。PR 放一個連到 repo 外面、
  寫了 `-windows` 的連結，就能讓只出手機的專案拿 Windows 的量測算進分母（假綠燈），或指到 `/dev/zero`。現在跟 XAML 檔一樣，連結不讀。
- **報告上的 commit：`.git` 檔指到的網路路徑，每一種寫法都不碰**。以前只擋開頭兩個分隔符（`\\server`、`//server`），
  `gitdir: \??\UNC\server\share\x` 會過，然後替使用者連到那台伺服器（Windows 會送出帳號）。現在開頭是分隔符、第二個字是分隔符或 `?`
  （`\\?\UNC\`、`\??\UNC\`、`\\.\`）一律不讀，組合之後的完整路徑也再看一次。這支讀進來的路徑只有這一處來自被掃的專案
  （設定檔沒有路徑欄位，紀錄入口只開命令列給的檔）。
- **一份 XAML 最多 8 MiB**：以前沒有上限，多大都整份讀進記憶體。超過的當成讀不懂的那一種（算進 `parseErrors`、說「larger than 8 MiB」），
  只有它的話 exit 3。公開語料 8,321 份裡最大的一份約 1 MiB（HandyControl 產生的 `Theme.xaml`），8 倍的餘裕；跟紀錄入口每份輸入的上限同一個數字。
- **PR 寫得出讓稽核跑不完的 XAML 與 C#，約 40 處改掉了**（2026-12-25 自動安全審查）：每個候選都掃整份文件的
  （同一個動作、LabeledBy 找名字、停用的控制項找誰會改它、範本裡同名的標籤、`Label.Target`、面板的前一個鄰居、
  祖先的屬性元素）、每次都把全部樣式掃一遍的（WPF、WinUI、MAUI 的隱含樣式與 BasedOn、觸發器的 Setter、拿掉焦點框的樣式兩兩比）、
  去重用清單查的（合併的字典、類別的基底、主題），以及 C# 基底圖不記答案的指數（k 個一層、深 8 層就是 k⁸）。
  改成每份文件或每次稽核建一次索引、記住答案；**正常的專案 finding、判定、計數器一個都不變**（快取的鍵含所有輸入、照原本的順序）。
  還是可能很貴的幾處改成**有上限、到了就保守地答**：`{Binding Source={Binding …}}` 最多跟 8 層（以前遞迴、沒上限，巢狀幾十萬層是堆疊溢位）、
  名稱的內容候選每個元素最多 20,000 步、MAUI 樣式 2,000 萬步、Avalonia 選擇器 1 億字元、每個 code-behind 檔 30 秒與 2,000 萬字元的迴圈掃描 ——
  到了上限的元素回「不知道」（Blocked），不會變成通過。`tests/XamlA11y.Tests/SecurityScanTests.cs` 用 `Kit.Growth` 守著每一處的成長次方。
- **`--prune-baseline` 不拿 baseline 鍵裡的檔名去碰檔案系統，除非它是掃描根底下的相對路徑**：鍵是 PR 改得到的，以前
  `//server/share/x.xaml` 會被 `File.Exists` 拿去連線（Windows 會送出帳號）。有根的、帶 `:` 或 `\` 的、有 `..` 那一段的，當成「不在了」直接拿掉。
  形狀對的也要**由外往內一段一段看過沒有連結**才去問檔案在不在：`lnk/x.xaml` 的 `lnk` 是連到網路分享的連結時，以前 `File.Exists` 就穿過去了；
  現在那一筆當成「不在了」。
- **報告、baseline、`fix --write` 寫檔改成「同一個資料夾的暫存檔再換上去」**：以前照著輸出位置上的符號連結寫，PR 在那個位置放一個連到
  `~/.bashrc` 的連結，寫進去的就是那個檔。現在換掉的是連結本身（跟紀錄入口本來的寫法一樣）。資料夾不在照舊是錯誤，不替你建。
  **目的地的資料夾**（從目前目錄往下那一路）有一段是符號連結或 junction 的，不寫（exit 2）；目前目錄外面的系統連結（macOS 的 `/tmp`）不算。
- **console 的一行不會以 `::` 開頭**：40 筆以上時清單每一行是「四個空白＋檔名」，而 GitHub Actions 削掉行首空白之後把 `::` 開頭的行當指令 ——
  資料夾叫 `::warning::…` 就是一個 warning。`Text.Safe` 把行首（略過空白）的 `::` 拆成 `\u003a:`，不在行首的不動，正常的輸出一個字都不變。
- **掃描根裡那份 `xamla11y.config.json` 是符號連結的不讀（exit 2，說要用的話以 `--config` 指定）**，設定檔最多 1 MiB（超過 exit 2，
  `larger than 1 MiB`）：以前照著連結讀到 repo 外面的檔、而且沒有上限（連到 `/dev/zero` 就讀不完）。`--config` 是跑的人自己指的，照舊跟連結。
- **掃描根本身是符號連結的不跟（exit 2）**：底下的資料夾本來就不進連結，只有根這一層沒擋 —— 工作流程設 `root: src/App`，PR 把 `src/App`
  換成連到 repo 外面的連結，掃的就是外面。只看 `LinkTarget`（OneDrive 的資料夾也帶 ReparsePoint 屬性，那不算）。
  給的是專案檔或 `.xaml` 的時候，查的是給的那個路徑從目前目錄往下的每一段（由外往內，最後才是檔案自己），而且在去看檔案在不在之前就查。
- **`fix --write` 讀寫的是列舉時拿到的那個檔**，不是從顯示用的相對名字拼回去的路徑：顯示名把 `\` 換成 `/`，Linux／macOS 上一個叫
  `..\..\x.xaml` 的檔拼回去就是掃描範圍外面的 `../../x.xaml`。不在根底下、或是連結的，一律不讀不寫（exit 2，說是哪一個）。
- **往上找 `Directory.Build.props`／`Directory.Packages.props`（套件版本）時連結不跟**，跟 XAML 檔同一條。
- **讀 `.git` 時逐段查連結也把 Windows 的 `\` 當分隔符**：只切 `/` 的話 `a\lnk\HEAD` 是一段，中間的連結沒人查。空的、`.`、`..`、帶根或磁碟代號的段一律不讀。
- **XAML 命名空間的別名不能讓掃描變慢**：以前每一個 `{` 都往後看「最長的別名」那麼長，別名是被掃的檔案定的，一個幾十萬字的別名配同樣多的 `{` 就是二次方。
  現在看到下一個 `{` 就停，`{` 到 `:` 超過 256 字的不當別名（真的專案的前綴是幾個字）。

## [0.6.0] - 2026-12-24

### Upgrading
- **target-size 的判定在 WinUI 與 .NET MAUI 的固定 Grid 格子裡變了**：以前主題的最小尺寸可以越過格子（`<CheckBox Width="20"/>` 在 10 寬的格子裡
  被算成 120 寬然後通過），現在先套最小尺寸、再用格子卡（WinUI）；MAUI 的最小尺寸不超過格子。那些位置從「通過」變成「判不了」，
  不進可解析率的分母、也不會多出 finding。公開語料 55 個專案、三個 App、另外 7 個 MAUI 專案前後一個數字都沒變。
  WPF 與 Avalonia 不受影響。改的是判定，所以升 minor。

### Changed
- Avalonia：名稱只寫在 `Expander` 上的那一種照舊擋著，**理由句換成量到的事實**：以前說「螢幕閱讀器會不會念 Expander 那一層沒量」，
  現在說 NVDA 與 Narrator 在焦點移進來時會念 Expander 的名稱、但焦點停的那顆標題鈕自己沒有名稱（兩個都在 Windows 上實跑過）。
  判定、計數器、可解析率都沒變，只有報告裡那一條理由的字變了。`DatePicker`／`TimePicker` 寫了名稱照舊算有名稱
  （Narrator 念、NVDA 不念，兩個意見相反，不拿一家去判全部）。

### Fixed
- **target-size：WinUI 與 .NET MAUI 擺在固定大小 Grid 格子裡的控制項不再被主題的最小尺寸放過。**
  以前 `<CheckBox Width="20"/>` 放在 10 寬的格子裡，WinUI 照主題算成 120 寬然後**通過** —— 實際上格子把超出去的那一段裁掉，
  只點得到 10（四個框架各開真的視窗、每 1 DIP 打 hit test 量過：WPF 與 WinUI 裁到格子；Avalonia 不裁；
  MAUI 不裁明寫的大小，但小格子裡主題的下限撐不開）。現在先套主題下限、再套格子；MAUI 的下限不超過格子。
  這是**判定變了**：那些位置以前是通過，現在是判不了（Grid 裡排不出鄰居的位置）。WPF 與 Avalonia 的判定沒變。
- **`fix` 在超大或整份寫在同一行的檔上不再變成二次方**：插屬性時找行首改成查表（以前從屬性的位置一個字一個字往回走，
  壓縮過、產生出來的單行 XAML 每插一個就走一次整行）；同一個字根的新名字（`LLabel`、`LLabel2`…）記住試到哪裡，不再每次從頭試；
  `LabeledBy`／`ElementName` 找被指的元素改成每份文件建一次表；字型往上找的結果記住。**判定與修出來的內容一個字都沒變**，只是快：
  守這件事的測試（1,000 與 4,000 個欄位各跑幾次 `fix`）從約 14 秒變約 1.6 秒，而且現在還多跑了兩次暖機。
- 測試 `Many_fields_are_not_quadratic` 在 CI 上偶爾亂紅的原因找到了：暖機不夠，小的那一輪被 JIT 拖慢、把次方壓低，
  原本的程式碼其實接近二次方（暖機夠時量到 1.9）。暖機改成三次、小與大的輪流量；上面那四段裡三段各有一條測試守著（取名那一段拿掉也只慢一點，沒有測試會紅）。

## [0.5.0] - 2026-12-23

### Upgrading
- **Avalonia 套 `FluentAvaloniaTheme` 或 `SukiTheme` 的檔也照判了**：AvaloniaOracle 加了 `AVALONIA_ORACLE_THEME=fluentavalonia`／`suki`，
  同一批探針在 FluentAvaloniaUI 3.1.0（語料上 fluentavalonia 釘的就是這一版）與 SukiUI 7.0.1 底下各量一遍，凍在
  `prototype/AvaloniaOracle/facts/fluentavalonia/`、`facts/suki/`。`SukiTheme` 疊在 `FluentTheme` 上（SukiUI 的範例就這樣寫）五份表跟單獨一樣，所以那種寫法也算 SukiTheme。
  **FluentAvaloniaTheme**：名稱逐列相同；`ComboBox`、`CalendarDatePicker` 明寫的大小**不撐**（其餘跟 FluentTheme 一樣）；
  `CheckBox`、`HyperlinkButton` 的字串內容**照畫底線**、存取鍵按不下去，`RepeatButton` 反過來；`Slider` 寫了 `IsTabStop`／`Focusable` 是 False
  Tab 照樣停在它的兩顆 RepeatButton 上（不是 not-in-tab-order 的候選）；`ComboBox` 關掉 `FocusAdorner` 就看不見焦點。
  **SukiTheme**：`TabItem` 跟 SemiTheme 一樣看字串的 `Content`、`Header` 不是名稱；大小是自己一張表（`ComboBox` 高撐到 45、`TextBox`／`NumericUpDown` 高 36、
  `AutoCompleteBox` 寬 100、`Slider` 寬 40、`SplitButton` 高 24，`CheckBox`、`DropDownButton` 不撐）；`RepeatButton` 拿掉底線、存取鍵按得下去；
  關掉 `FocusAdorner` 之後只有 `ListBox` 看得見（`TextBox`、`ComboBox` 都看不見）；`HyperlinkButton`、`NumericUpDown` 沒人關也幾乎看不見，所以不判。
  兩套都算進「這支工具分析得到的那一份」。「別的主題」那幾句理由改成「不是 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme 或 SukiTheme」。
- **Semi 的附屬主題與 `DialogHostStyles` 可以一起擺了**：`UrsaSemiTheme`、`AvaloniaEditSemiTheme`，以及 `StyleInclude` 引進來的
  `avares://Semi.Avalonia.DataGrid/Index.axaml`、`avares://Semi.Avalonia.ColorPicker/Index.axaml`，疊在 `SemiTheme` 上重量五份表逐列相同；
  `DialogHostStyles`（DialogHost.Avalonia 0.12.3）疊在五套主題上也都逐列相同。⚠ `UrsaSemiTheme` 會改它自己的 `ToolBar`、`ButtonGroup` 裡的控制項
  （讀過樣式），那些位置的名稱、大小照舊不判，其餘照判。
- **鍵盤與焦點兩組的理由改說對**：`App.axaml` 卡住它的是「引了掃描範圍外的樣式」時，這兩組以前講成「套了別的主題」——
  主題量過之後那句是假話（SukiUI 的範例就是 FluentTheme ＋ SukiTheme 再引一串範圍外的樣式）。判定沒變，只改理由。
- **.NET MAUI 的 Shell 側邊選單（`MenuItem`）也照判了**（只量了 Windows）：MauiOracle 多一頁 `ShellProbes.xaml`，
  `prototype/MauiOracle/shell-menu.ps1` 換五種畫法各開一次、照順序讀選單的項目，凍在 `facts/maui-shell.txt`。
  預設的樣子（一直開著、按開的兩種逐列相同）**只認 `Text`**，`SemanticProperties.Description`、`AutomationProperties.Name`、`ToolTipProperties.Text` 都沒作用；
  **沒有字的項目念型別名**（`Microsoft.Maui.Controls.Platform.ShellFlyoutItemView`），不是空的，訊息照實講；停用的照樣在樹上；
  Shell 寫了 `FlyoutBehavior="Disabled"` 的一個項目都不在樹上，所以不是候選。
  換了 `Shell.MenuItemTemplate` 的：每一項都念型別名，除非範本最外層有 `Description`（綁 `Text` 的照那一項的 `Text` 判）；
  最外層量過的只有 `Grid`，其餘與綁定、資源給的範本擋著。專案自己的 Shell 子類別當根元素、頁面上的 `MenuItem` 照舊擋著。
  語料：主表一個數字都沒變；另外 7 個 MAUI 專案那 6 處 Shell 的 `MenuItem` 4 處通過、2 處擋著（那個 Shell 的範本是綁定的），0 筆新 finding。
- **Avalonia 套 `SemiTheme` 的檔也照判了**：AvaloniaOracle 加了 `AVALONIA_ORACLE_THEME=semi`，同一批探針在 Semi.Avalonia
  **12.0.1、12.1.0.1、12.2.0 三版**底下各量一遍（語料上 ursa 釘 12.0.1、v2rayN 釘 12.1.0.1），**五份表三版逐列相同**，凍在
  `prototype/AvaloniaOracle/facts/semi/`。跟 FluentTheme 不一樣的地方各照自己的表判：`TabItem` 的 `Header`（字串、TextBlock、Label 都一樣）
  **不是名稱**，名稱是字串的 `Content`（**有 Header 也一樣** —— FluentTheme 上是 Header 贏；新探針 `P_TabItemHeaderContent`，三套主題都重量了），
  兩樣都沒有的頁籤現在會報；`SplitButton`／`ToggleSplitButton` 自己拿不到焦點、Tab 停在裡面那兩顆鈕上 ——
  所以寫了 `IsTabStop="False"` 的不是 not-in-tab-order 的候選、關掉 `FocusAdorner` 的不判、**寫在它上面的名稱不判**（到不到得了裡面那顆鈕沒量過），
  內容給的名稱照判；`RepeatButton` 的字串內容拿掉底線、存取鍵按得下去；按鈕家族與輸入框的**高撐到 32**，`CheckBox` 與 `TextBox`／`NumericUpDown` 的寬**不撐**。
  Semi 自己那一家、不碰量過那幾種的附屬主題（`SemiPopupAnimations`、`ColorPickerSemiTheme`、`DataGridSemiTheme`）可以一起擺；
  跟別的主題疊在一起的照舊不判（`UrsaSemiTheme` 那時還不算，見上面那一條）。
  外層清單本地寫了 `Theme` 或 `ItemContainerTheme` 的項目改成擋著（三套主題都一樣）：Semi 的 `LineTabControl` 會把分頁換成 `LineTabItem`，
  量的是預設那一份 —— semi-avalonia 的示範頁 36 個分頁全是這種，沒有這道門就是 36 筆沒量過的 finding。
  套 `SemiTheme` 的檔也算進「這支工具分析得到的那一份」。「別的主題」那幾句理由改成「不是 FluentTheme、SimpleTheme 或 SemiTheme」。
- **Avalonia 套 `SimpleTheme` 的檔也照判了**：AvaloniaOracle 加了 `AVALONIA_ORACLE_THEME=simple`，同一批探針在 `SimpleTheme`
  底下重量一遍，凍在 `prototype/AvaloniaOracle/facts/simple/`。**名稱、鍵盤、畫面的字三份表跟 FluentTheme 逐列相同**
  （只差 Calendar 裡面停不停得到 Tab，那一列沒有規則用到），所以那幾組照原本的表判；**大小與焦點不一樣**，各有自己的表：
  `SimpleTheme` 不把 `CheckBox`、`ComboBox`、`TextBox`、`NumericUpDown` 撐大，只有 `Slider` 的寬撐到 40、`SplitButton` 的高撐到 24；
  焦點框是一條細虛線，`FocusAdorner="{x:Null}"` 之後 `ComboBox` 也看不見焦點（FluentTheme 上它自己的框會變色），
  `NumericUpDown` 開著關著都幾乎看不見 —— 那不是關掉的那一行造成的，所以不判。`FluentTheme` 與 `SimpleTheme` 疊在一起的照舊不判。
  套 `SimpleTheme` 的檔也算進「這支工具分析得到的那一份」。「別的主題」那幾句理由改成「不是 FluentTheme 或 SimpleTheme」。
  語料：netsparkle 名稱有 5 處從「主題沒量過」變成通過、大小有 4 處改成「只寫了一個方向」；ILSpy 的那幾處理由換成真正卡住它的那一件
  （`App.axaml` 引了掃描範圍外的樣式）；avalonia 1 處改成擋著（專案的樣式可能改了它）。**0 筆新 finding、退出碼一個都沒變。**
- **.NET MAUI 的檔其餘七組也跑了，十一組都在 MAUI 上跑（只量了 Windows）**：照 `prototype/MauiOracle` 的 `Measure.xaml`
  （`facts/maui-measure.txt` 286 列，`measure.ps1` 比對、`-Update` 重貼）。量到的：明寫的 `WidthRequest`／`HeightRequest` 就是排出來的大小，
  主題只把 `CheckBox` 撐到 120×32、`RadioButton` 撐到 120 寬、`Entry`／`Editor` 撐到 64×32，**頁面自己寫了 `MinimumWidthRequest`／`MinimumHeightRequest` 就不撐**；
  10 寬的 `Grid` 格子卡不住明寫的大小；`StackLayout` 家族的 `Spacing` 沒寫是 0、寫了跟兩邊的 `Margin` 相加，`FlexLayout` 不判。
  真的按 Tab 走：13 種控制項停得到；掛了 `TapGestureRecognizer`／`PointerGestureRecognizer` 的 `Label`、`Span`、`Image`、`Border`、`Frame`、`BoxView`、
  `ContentView`、各種版面、`ScrollView`、`SwipeView`、`Rectangle`、`Ellipse`、`GraphicsView` **一個都停不到** → `mouse-only`
  （同一個動作有按鈕、在清單範本裡、包著真的控制項、拖曳類手勢、code-behind 處理按鍵的不報或擋著）。
  .NET MAUI 10 沒有 `IsTabStop`、`TabIndex`，也沒有關掉焦點框的開關（每一種都拍過焦點移進來前後的像素，只有 `Stepper` 的外框不變 —— 那是框架自己畫的，專案關不掉也開不了），
  所以 `tab-order`、`silent-stops`、`focus` 跑了也幾乎沒有候選；舊版寫的 `IsTabStop="False"` 擋著。
  `Button`／`RadioButton` 的 `Description` 跟畫出來的 `Text` 對不上 → `name-differs`；同一個容器裡念起來一樣、做不同事 → `same-name`。
  **分母**（使用者照建議定的，比照 Avalonia 只算 FluentTheme 底下的）：上面最近的專案檔以 Windows 為目標（`TargetFramework(s)` 寫了 `-windows`，
  範本那種掛在 `IsOSPlatform('windows')` 條件上的也算）的 MAUI 檔，算進「這支工具分析得到的那一份」；只出 Android／iOS、或找不到專案檔的
  照舊不算，那種純 MAUI 專案照樣 exit 3，理由從「4 組跑了、7 組沒跑」換成「每一組都跑了，但只在 Windows 上量過，其中 N 個的專案沒以 Windows 為目標」。
  livecharts2 的 `samples/MauiSample` 單獨跑從 exit 3 變 1（三筆名稱的 finding 本來就在）；整個語料的退出碼一個都沒變（混用專案本來就過那道門）。順手修一個名稱那一輪就在的洞：MAUI 的 `x:` 是 2009 那個命名空間，`x:Name` 以前讀不到，
  所以「code-behind 改了它」那幾道門在 MAUI 上從來沒開過。
  語料：主表 55 個專案加三個 App **一個數字都沒變**（livecharts2、scottplot 那 124 個 MAUI 檔沒有這七組的候選，查過）。
  另外 7 個公開 MAUI 專案（3,348 個檔）：`mouse-only` +147（數字鍵盤上用 `ContentView` 做的刪除鍵、只包圖片的展開列、可以點的 `Span` 連結…）、
  `same-name` +25（同一頁好幾顆一樣字的導覽鈕）、`name-differs` +2，`target-size` 34 個候選 0 筆；名稱那四組一個數字都沒變，退出碼都沒變。
- **.NET MAUI 的檔也判名稱那四組了（只量了 Windows）**：`control-names`、`input-names`、`list-names`、`item-names`，
  照對 MAUI 10.0.130 實量的探針（`prototype/MauiOracle`：一個 WinUI 3 視窗裡放 MAUI 的控制項、從外面讀 UI Automation 樹，
  `facts/maui-names.txt` 凍了 129 支探針）。量到的：`SemanticProperties.Description` 蓋過一切（空字串算沒寫、一個空白算數）；
  **舊的 `AutomationProperties.Name`、`LabeledBy`、`HelpText` 在 Windows 上什麼都不做**；`ToolTipProperties.Text` 不是名稱、`SemanticProperties.Hint` 只是說明文字；
  Button 看 `Text`、只有圖的是空的；`Entry`／`Editor`／`SearchBar` 看 `Placeholder`（`Entry` 打的字不是名稱）、`Picker` 看 `Title`；
  `RadioButton` 看字串或單一個 `Label` 的內容（包成版面就是空的）；`CheckBox`、`Switch`、`Slider`、`ImageButton`、`DatePicker` 只能靠 `Description`；
  `TimePicker` 自己有名稱；`IsInAccessibleTree="False"`、`IsVisible="False"` 的不在樹上。
  **用 `ItemTemplate` 的 `CollectionView`／`CarouselView`，每一項念的是型別名 `Microsoft.Maui.Controls.Platform.ItemTemplateContext`**，
  除非範本最外層有 `Description`（量了十種最外層；`SwipeView` 例外，念資料的 ToString，不判）。
  第二輪（探針頁改成真的 MAUI App，放進 NavigationPage，原本 181 列一列都沒變；Shell 底下對過一次，答案一樣）：
  **`ToolbarItem` 與選單的項目（`MenuFlyoutItem`、`MenuFlyoutSubItem`、`MenuBarItem`）只認 `Text`，`Description` 在它們身上也沒有作用**，只有圖示的沒有名稱；
  收在「其他選項」裡的次要工具列項目沒實體化、擋著。**`TableView` 的每一格都念自己的型別名**（`Microsoft.Maui.Controls.TextCell`…），
  `Text`、`Detail`、`Description` 都改不了，報在 `TableView` 上（`item-names`）；`TableView` 自己沒有 `Description` 念 `Microsoft.Maui.Controls.TableRoot`（`TableRoot` 的 `Title` 不算），
  `EntryCell` 的輸入框念 `Microsoft.Maui.Controls.EntryCell`（`Label`、`Placeholder` 都不是名稱）。`SwipeItem`／`SwipeItemView` 叫 `Open` 之後也不在樹上，
  擋著、理由講「量了，上不了樹」；`IndicatorView` 沒有 `Description` 就不在樹上，不是候選。項目範本最外層多量了 `Entry`、`Rectangle`、`FlexLayout`、
  `AbsoluteLayout`、`ScrollView`（都念型別名）；專案自己的控制項當最外層，寫了 `Description` 照判、沒寫擋著（那個類別可能自己設）。
  範本與樣式裡的、專案樣式可能改了名稱的、綁定的都擋著。
  **格子的 `ContextActions`（`MenuItem`）也量了**（第三輪，`menu|cell`）：右鍵時 MAUI 現做一個選單、每一項只綁 `Text`，
  所以跟其他選單一樣只認 `Text`，`Description` 與舊的 `AutomationProperties.Name` 都沒作用、只有圖示的沒有名稱。
  Shell 的 `MenuItem` 走另一條路，這一版還沒量，照樣擋著（後來量了，見最上面那一條）。
  樣式的範圍照 MAUI 的資源查找：頁面 `Resources` 裡的只管那一頁那個元素底下、`App.xaml` 與資源字典管它所在的專案、寫在 `<Button.Style>` 裡的只管那一顆。
  其餘七組在同一版也接上了（見上一條），整包都是 MAUI 的專案照樣 exit 3；Android（TalkBack）、iOS 與 Mac Catalyst（VoiceOver）走的是別的 handler、沒量過，
  每一筆 MAUI 的 finding 都寫「在 Windows 上」。`rules` 的框架那一段多一列 .NET MAUI，「找到、點名、不稽核」只剩 Xamarin.Forms。
  語料：livecharts2 **+3 筆**（兩個沒有 `Title` 的 `Picker`、一個 `Slider`），退出碼不變、其餘 54 個專案一個數字都沒變。
  另外對 7 個公開 MAUI 專案（dotnet/maui、maui-samples、CommunityToolkit.Maui…，共 3,348 個檔）實跑、抽樣開原始檔看過；
  第二輪在那 7 個上把「沒量過」擋著的 726 處降到 26 處（`MenuItem`），多出 73 筆 finding（TableView 與格子、EntryCell、只有圖示或只有符號的工具列項目、新量的項目範本最外層）；
  第三輪那 26 處裡 14 處通過、6 處的字是綁定、6 處是 Shell 的（擋著），沒有新的 finding、退出碼都沒變。
- **套 FluentTheme 的 Avalonia 檔算進「這支工具分析得到的那一份」了**（跟 WinUI 第十二輪同一條；XamlFit 也是分析了才不算外來）。
  只算 FluentTheme 底下的：套 Semi、SukiUI 這類（或上面沒有 `App.axaml`）的檔幾乎每一組都不判，可解析率會是 0／0 = 100% ——
  全部算進去的話，一個套 Semi 的純 Avalonia 專案會拿到 **exit 0 的假綠燈**（實測過）。那種專案照樣 exit 3，理由換成講主題那一句。
  語料（`--min-coverage 0`）：avalonia、avsamples、imageglass **exit 3 → 1**（各自的 finding 本來就有，現在不再被檔案種類那道門蓋掉），其餘不變；
  預設 60% 底下 avalonia（4.0%）、imageglass（27.0%）照樣 exit 3，理由換成可解析率那一句，avsamples（91.8%）exit 1。
  順手修 #87 留下的一句假話：console 把 Avalonia 的檔說成「照 WinUI 自己的量測檢查」，現在是「照 Avalonia 自己的量測檢查」。
- **Avalonia 的檔也判焦點看得見（`focus`）了，十一組都在 Avalonia 上跑**：照對 Avalonia 12.2.2（FluentTheme、headless Skia）實量的第六輪探針
  （`prototype/AvaloniaOracle/facts/avalonia-focus.txt`：52 支，焦點從中性按鈕移進來前後比那一格的像素，預設 Button 是正向對照，
  另有一支真的按 Tab 走進來的）。只判有人寫了「關掉」的：`FocusAdorner="{x:Null}"`（本地、或確定套得到的樣式），
  或換成一個什麼都不畫的 `FocusAdornerTemplate`。量到的：Button、CheckBox、RadioButton、ToggleSwitch、Slider、ListBoxItem 等關掉就看不見；
  **TextBox、ComboBox、NumericUpDown、ListBox 自己的框還會變色**（Pass）；換掉範本或 Theme 照樣看得見；**`FocusAdorner` 不會從容器往下傳**；
  換成一個看得見的框、或另寫 `:focus-visible` 樣式自己畫，都看得見（前者不是候選、後者擋著）。
  沒量過的型別、讀不懂的值、可能套得到的樣式、程式碼改外觀的都不判或擋著；主題不是 FluentTheme 的不判。
  「N 組跑了、M 組沒跑」那句在十一組都跑時改講機制（分母的事見上一條）。
  語料：**0 筆新 finding、退出碼與可解析率一個都沒變、兩張凍結表 0 列漂移**。候選 538 個（avalonia 299、semi-avalonia 182、fluentavalonia 36、
  ursa 12、sukiui 9）全部不判：幾乎都是主題不是 FluentTheme，其次是專案樣式可能關掉焦點框、範本零件。語料上沒有一處本地寫 `FocusAdorner`，
  寫在樣式裡的都在主題函式庫，imageglass 那幾份是換成一個看得見的雙層框。
- **Avalonia 的檔也判鍵盤三組了**：只能用滑鼠（`mouse`）、Tab 到不了（`tab-order`）、停到了卻沒聲音（`silent-stops`），
  照對 Avalonia 12.2.2（FluentTheme、headless）實量的第五輪探針（`prototype/AvaloniaOracle/facts/avalonia-keys.txt`：
  113 支真的按 Tab 的探針、25 支按 Enter／空白鍵的探針，Button 的 Click 是正向對照）。**不是從 WPF 或 WinUI 搬過來的**，量到不一樣的：
  `ContentControl`、`UserControl` 預設停不到 Tab，寫 `Focusable="True"` 才停（Label 還要 `IsTabStop="True"`）；
  停得到的 `Border`、`ContentControl`、面板、圖形**寫了 `AutomationProperties.Name` 也不在自動化樹上**（WinUI 相反），
  `AccessibilityView="Control"` 才放回去；`NumericUpDown`、`ListBox` 寫了 `IsTabStop="False"` 裡面照樣停，不報；
  HotKey 與按住 Alt 的存取鍵連 `Focusable="False"` 都按得到，**`RepeatButton` 的存取鍵不按**。
  只能用滑鼠那一組只在套 FluentTheme 的 `App.axaml` 底下判（預設停不停得到是在那底下量的）。
  「N 組跑了、M 組沒跑」從 7／4 變 10／1（只剩焦點看得見），`rules` 的框架那一段跟著改；**整包都是 Avalonia 的專案照樣 exit 3**。
  語料：**+10 筆、退出碼與可解析率一個都沒變**，每一筆都開過原始檔 —— sukiui 7 筆、avalonia 2 筆是可聚焦又自己處理按鍵的
  Canvas／Grid／Border（鍵盤用得了，螢幕閱讀器停在那裡沒聲音），avalonia 1 筆是範例刻意示範的 `KeyboardNavigation.IsTabStop="False"`。
  第一版還有 imageglass 4 筆假紅燈（`IsEnabled="False"` 的唯讀勾選框又寫 `Focusable="False"`），停用或藏起來的現在不是候選。
- **Avalonia 的檔也判名稱含畫面的字（`visible-text`）與名稱一樣（`same-names`）了**，照對 Avalonia 12.2.2（FluentTheme、headless）實量的第四輪探針
  （`prototype/AvaloniaOracle/facts/avalonia-texts.txt`：28 支畫字探針、17 支真的按 Tab 的探針）。比法跟 WPF、WinUI 共用，不一樣的只有「兩段字從哪裡讀」：
  畫面那一側照**畫出來的字**（`Content="_Save"` 畫出來是 Save、名稱卻留著底線；`RepeatButton` 照寫的畫，沒量過的型別遇到底線不比）；
  只比字串內容（內容是元素時畫面上那一段說不準：藏起來的字會變名稱）；LabeledBy 也比（Avalonia 讀得到被指的字）。
  名稱一樣的停不停得到是真的按 Tab 量的：`IsTabStop`、`KeyboardNavigation.IsTabStop`、`Focusable`、`IsEnabled`、`IsVisible` 是 False 的跳過，
  `Opacity="0"` 照樣停；`IsVisible`／`IsEnabled` 綁定、條件式的 `Classes.X`、專案樣式會藏起來或停用、程式碼會改的不比。
  「N 組跑了、M 組沒跑」從 5／6 變 7／4，`rules` 的框架那一段跟著改。
  語料：**0 筆新 finding、每一項計數器與退出碼都沒變、兩張凍結表 0 列漂移**。探針實跑確認兩條路都有走到：名稱一樣有 125 個候選走完全程，
  但沒有一組同一容器、同名、做不同事；名稱含畫面的字沒有一個 Avalonia 元素同時明寫名稱又套 FluentTheme。
- **Avalonia 的檔也判點擊目標大小（`target-size`）了**，照對 Avalonia 12.2.2（FluentTheme、headless）實量的 60 支探針
  （`prototype/AvaloniaOracle/facts/avalonia-sizes.txt`）。FluentTheme 會把一些控制項撐大，**而且跟 WinUI 撐的不是同一批**：
  `CheckBox`、`ComboBox` 的高撐到 32（寬不撐）、`TextBox` 撐到 64×32，`RadioButton` 寫 20 就是 20（WinUI 上寬是 120）。
  專案寫了 `MinWidth`／`MinHeight`、或專案的樣式可能設大小 → 不套那個下限；Grid 格子不卡明寫的大小（量過）；
  `StackPanel` 的 `Spacing` 算進間距。主題不是 FluentTheme、設了 `DensityStyle`、範本或樣式裡的元素 → 不判；
  元素自己設 `Theme`／`Template`、專案有型別 ControlTheme 取代這種控制項 → 擋著。
  「N 組跑了、M 組沒跑」從 4／7 變 5／6，console 那句「names only」改成「5 group(s) only」，`rules` 的框架那一段跟著改。
  語料：**0 筆新 finding、退出碼與可解析率一個都沒變**（imageglass 5 筆通過，其餘 Avalonia 專案多半不套 FluentTheme → 不判）。
- **Avalonia 的檔開始判名稱那四組了**（`control-names`、`input-names`、`list-names`、`item-names`）。以前 `.axaml` 只被點名、不稽核；
  現在照對 Avalonia 12.2.2（FluentTheme、headless）實量的 148 支探針判，**不是從 WPF 搬過來的**。量到跟 WPF 不一樣的地方：
  `Expander` 的焦點停在標題那顆鈕上（名稱寫在 `Expander` 自己身上到不了那顆鈕 → 擋著）、`TreeViewItem` 的 `Header` 不是名稱、
  `MenuItem` 只認字串的 `Header`、`TabItem` 的 `Header` 是 `StackPanel` 時沒有名稱、`ToggleSwitch` 的 `OnContent`／`OffContent` 不是名稱、
  `Label.Target`／`Watermark`／`ToolTip.Tip` 都不給名稱（訊息會講出來）、只有空白的 `AutomationProperties.Name` 算沒寫；
  `DatePicker`／`TimePicker` 自己有名稱。
  只在套 `FluentTheme` 的 `App.axaml` 底下判；別的主題、上面沒有 `App.axaml`（控制項函式庫）、或 `App.axaml` 引用了專案外的樣式 → **不判**（不進分母）。
  專案自己的樣式或 ControlTheme 改了內容、範本或名稱 → 擋著。`DataGrid` 沒量過 → 擋著。
  **其餘七組照舊不在 Avalonia 的檔上跑，所以整包都是 Avalonia 的專案照樣 exit 3**，理由換成「名稱那 4 組跑過了、其餘 7 組沒跑」。
  JSON 多一個 `avaloniaNamesFiles`。
  語料（55 個專案）：多 92 筆 finding（avsamples 45、imageglass 33、livecharts2 10、scottplot 4，全是沒有名稱的輸入框、清單、圖示按鈕與只有符號的按鈕），
  0 筆消失、**退出碼一個都沒變**。混用的專案可解析率會動：HandyControl 91.5% → 86.1%（多出來的是 Avalonia 那半邊的範本零件與專案樣式）。

## [0.4.0] - 2026-12-18

### Upgrading
- **ModernWpf（ModernWpfUI 0.9.x）的控制項認得了。** 以前 `xmlns="http://schemas.modernwpf.com/2019"` 的控制項全部列在「不認得的控制項」、名稱不判；
  現在照真的 WPF 視窗量到的判：`HyperlinkButton`、`DropDownButton`、`SplitButton` 看 Content；`AppBarButton`、`AppBarToggleButton`
  **的 `Label` 不是名稱**（0.9.x 量到的，跟 WinUI 相反）；`ToggleSwitch` 看 Header，沒有的話看目前顯示的那一邊（`OffContent`／`OnContent`）；
  `GridView`、`ListView` 容器要自己的名稱。**只對 0.9.x 這樣判**：1.0 的 AppBarButton 改成拿 Label 當名稱，專案用別的版本
  （或找不到版本）時名稱擋著、理由講量的是哪一版。`NumberBox` 看 Header（`PlaceholderText`、`Description` 不是名稱）；`RadioMenuItem` 跟 MenuItem 一樣看 Header。
  語料：bililive 可解析率 74.3% → 98.0%（多 7 筆沒有名稱的 NumberBox）、modernflyouts 65.6% → 98.4%（多 2 筆），
  powertoys 多 1 筆（沒有名稱的 GridView），退出碼都沒變。
- **內容是 `{x:Static 類別.成員}` 時，「看起來像圖示」只看類別名。** 以前整串含 `Icon`／`Symbol`／`Glyph` 就不判，
  於是 `{x:Static Strings.Settings_TrayIconEnabled}` 這種設定頁的文字被當成圖示。現在類別是字串資源（名字以 `Resources`、`Strings` 結尾）
  就當文字判；類別本身像圖示（`SymbolRegular`、`CommonGlyphs`）照舊不判。語料上 5 個專案共 16 處從不判變通過，沒有新的 finding。
- **WinUI／UWP 的檔最後兩組也跑了：名稱含畫面的字（`name-differs`，warn 級）與名稱一樣（`same-name`，info 級）。**
  十一組現在都在 WinUI 上跑。兩組都**不改預設的退出碼**（`--fail-on` 預設只擋 fail）。
  語料多 5 筆 `name-differs`（全在 powertoys）、退出碼一個都沒變。
- **WinUI／UWP 的檔算進「分析得到的」那一份了。** 以前整包都是 WinUI 的專案一律 exit 3（理由是「其餘幾組沒跑」），
  十一組都跑之後那個理由不成立。現在跟 WPF 一樣由可解析率決定：判得出來的低於 `--min-coverage`（預設 60%）照樣 exit 3，
  理由寫的是那一條。語料上 autodarkmode（53.8%）與 stylophone（50.0%）用預設值還是 exit 3、理由換了；
  用 `--min-coverage 0` 的話從 3 變 1。其餘 53 個專案一個數字都沒變。
  console 那行「names only: … the other checks are measured on WPF」改成「checked with WinUI's own measurements」。
- **WinUI／UWP 的 `x:Uid` 會去讀 `.resw` 了。** 以前有 `x:Uid` 的元素一律「讀不出來」，
  現在照 WinUI 的規則找到那一份 `.resw` 的值再判（第十一輪量測）。純 WinUI 的專案**可解析率會大幅上升**
  （語料 powertoys 32.6% → 87.7%），而 finding 會換一批：以前被誤報的（名稱其實在 `.resw` 裡）消失，
  以前被 `x:Uid` 擋住的真問題出現。語料上 43 筆消失、36 筆新增，每一筆都開過原始檔與 `.resw` 核對；
  **退出碼一個都沒變**。
- **WinUI／UWP 的檔多跑三組：只能用滑鼠（`mouse-only`，fail 級）、Tab 到不了（`not-in-tab-order`）、
  停到了卻沒聲音（`silent-tab-stop`）。** 混用 WPF 與 WinUI 的專案可能從 exit 0 變 exit 1。
  純 WinUI 的專案**照舊 exit 3**：名稱一樣、名稱含畫面的字兩組還沒在 WinUI 上量過，一條都不跑。
  語料（55 個公開專案）多 27 筆、退出碼一個都沒變；每一筆都開過原始檔。
- **WinUI／UWP 的檔也跑焦點看得見（`focus-not-visible`，fail 級）。** 只判有人明寫了「關掉」的元素
  （`UseSystemFocusVisuals="False"`、外圈 `FocusVisualPrimaryBrush` 透明或 `FocusVisualPrimaryThickness` 是 0），
  所以沒寫這幾個屬性的專案不會有任何變化。語料上 0 筆 finding、退出碼一個都沒變（關掉的只有 powertoys 的幾個 TextBox —— 它們自己看得出焦點 ——
  與一個 0×0 的焦點收集器，那一種不判）。

### Added
- **WinUI 的系統樣式照量到的答**（第十三輪，`facts/winui-names.txt` 的 `sys|` 列與 `P_FcAccent`、`P_FcDefaultStyle`）。
  `Style="{ThemeResource AccentButtonStyle}"` 這種專案沒定義的鍵，以前一律「樣式在專案外，讀不準」。
  量過的六份（`AccentButtonStyle`、`DefaultButtonStyle`、`ButtonRevealStyle`、`AlternateCloseButtonStyle`、
  `NavigationViewPaneSearchButtonStyle`、`DefaultListViewItemStyle`）：停得到 Tab、系統焦點框開著、看得見，
  **範本換了，但畫出來的字就是 Content** —— 所以名稱含畫面的字照比。不在表上的、套錯型別的照舊讀不準。
  `TabViewCloseButtonStyle` 量不了（放在 TabView 外面視窗會崩潰），不在表上。
- **名稱含畫面的字、名稱一樣接上 WinUI**，靠第十二輪量測（`facts/winui-names.txt` 的 `P_Vt*` 三支）：
  明寫的 `AutomationProperties.Name`（XAML 或 `.resw`）贏過 `LabeledBy`，`LabeledBy` 贏過內容。
  - **`.resw` 每一種語言各比一次。** WPF 那支遇到資源就不比（只看得到其中一份）；WinUI 每一份 `.resw` 都讀得到，
    所以名稱與畫面的字只在同一種語言裡比，任何一種對不上就報，並說是哪一份（`(in the de .resw)`）。
    名稱一樣也是：每一種語言都同名才算。
  - 比法跟 WPF 共用（要包含整個字、括號裡的補充不算、至少兩個字母、最長 60 字），
    只有底線不拿掉 —— WinUI 沒有 WPF 那種 `_` 存取鍵，畫面上就是那個底線。
  - 會輪流出現的看 `VisualState` 的 `Setter Target="名字.屬性"`、動畫與 code-behind（WinUI 沒有樣式觸發器）。
  - 範本或 `ContentTemplate` 換掉的、樣式在專案外的不比；隱含樣式只算同一個專案的
    （別的 App 的 `App.xaml` 換掉 Button 範本不關這個專案的事）。

- **鍵盤三組接上 WinUI**，靠第九輪量測：在真的 WinUI 視窗裡按 Tab、Enter 與空白鍵，
  記焦點停在哪、按下去哪個處理器有跑（`prototype/WinUiOracle/facts/winui-names.txt` 的 `tab|`／`act|` 列）。
  **規則不是從 WPF 搬過去的**，因為有兩條答案相反：
  - `UserControl` 在 WinUI 上預設**停不到** Tab（明寫 `IsTabStop="True"` 才停）。
  - `ContentControl` 寫了 `AutomationProperties.Name` 在 WinUI 上**會**進 UI Automation 樹，
    所以那一種不報；WPF 那邊照舊報。
  - 只是用來裝別的控制項的 `ContentControl`（只有 `ContentTemplate`、或等程式碼塞頁面的空殼）
    自己**還是**多一個停留點、排在裡面的控制項前面，而螢幕閱讀器停在那裡什麼都不念 —— 量過，照語料的寫法量的。
  - 存取鍵與 `KeyboardAccelerator` 不進 Tab 也按得下去，所以兩組都把它們當成鍵盤入口。
  - WinUI 檔裡的樣式也會讀：樣式（含 `BasedOn` 鏈）或類別的程式碼設了 `IsTabStop` 的，照它；
    具名樣式在專案外的，不判。

- **焦點看得見接上 WinUI**，靠第十輪量測：焦點移進每一支探針前後，各拍一張探針自己那一格比像素
  （`facts/winui-names.txt` 的 `focus|` 列，44 支；正向對照的預設 Button 沒變就整輪不算）。
  **規則不是從 WPF 搬過去的**，WinUI 的焦點框是框架畫在控制項外面的那兩圈：
  - **換掉範本不會讓焦點框消失**（WPF 的焦點框跟著樣式走，直覺會以為會）。
  - **只動內圈（Secondary）不會**，深淺兩種主題都量過；外圈（Primary）透明或 0 粗就看不見。
  - `TextBox`、`PasswordBox`、`ComboBox` 關掉系統焦點框照樣看得出焦點（自己的框線會變），不報。
  - 系統主題的資源當值：`{StaticResource UseSystemFocusVisuals}` 是 True，
    `{ThemeResource IsApplicationFocusVisualKindReveal}` **是 False**（抄 Reveal 樣式抄來的那一行等於關掉焦點框）——兩個都量過。
  - 只寫了 True 的不算候選（那是預設值）。抄系統樣式抄來的那一行套到幾百個元素，算成通過就是灌水。
  - 範本裡有 `Focused` 狀態、程式碼改了它的樣子、有焦點處理器的，不判或判不出來。

- **`x:Uid`／`.resw` 接上 WinUI**，靠第十一輪量測：oracle 真的把 `.resw` 編進去（makepri），
  讀 x:Uid 帶進來的名稱（`facts/winui-names.txt` 的 `P_Uid*`）。照量到的規則找：
  - 鍵寫成 `Key` 讀 `Resources.resw`，寫成 `/File/Key` 讀 `File.resw`；大小寫不分；
    `[using:…]` 前綴拿掉再比（`Key.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name`）。
  - `.resw` 歸往上最近的專案檔（`.csproj`／`.vbproj`／`.vcxproj`）；多語言的取 en-US，沒有就取英文、
    中性的、再照字母排第一個。
  - `.resw` 的值贏過 XAML 上寫的；鍵找不到就退回 XAML（都量過）。
  - 按鈕裡面那段 `<TextBlock x:Uid=…/>` 的字也算名稱（跟沒有 x:Uid 的一段字一樣）。
  - **判不出來的照舊擋著，而且各有各的理由**：往上找不到專案檔、專案沒有 `.resw`、指名的 `.resw` 不在、
    鍵只在別的專案的 `.resw` 裡、各語言的 `.resw` 對「有沒有名稱」意見不一、鍵的寫法讀不懂。
  - 鍵盤那組（停到了卻沒聲音）也認 `.resw` 給的 `AutomationProperties.Name`。

### Fixed
- **沒有 Header 的 `ToggleSwitch` 寫了 `OnContent`／`OffContent` 被報成「沒有名稱」**（0.3.0 起）。
  量到的是：關著的時候名稱是 `OffContent`、開著是 `OnContent`；預設的「開啟／關閉」不是名稱。
  現在照 `IsOn` 讀那一邊；`IsOn` 是繫結而兩邊只寫了一邊的，判不出來。
- **`PasswordBox`、`RichEditBox`、`AutoSuggestBox` 寫了 `PlaceholderText` 被報成「沒有名稱」**（0.3.0 起）。
  量到的是這三種的預留字都會變成名稱（`AutoSuggestBox` 的落在焦點所在的那個內層文字框上，
  螢幕閱讀器念的就是那一個）；`NumberBox`、`CalendarDatePicker` 不會，照舊報。
  語料上 stylophone 的 `PasswordBox` 那一筆就是這個。
- **WinUI 的檔讀不到自己的 code-behind**（第九輪的鍵盤規則就有）：`.xaml.cs` 只在 WPF 的檔裡找，
  所以「code-behind 替它處理了按鍵」「程式碼設了 IsTabStop」那幾道門在 WinUI 上從來沒開過。
  語料上這一次沒有因此多出的假紅燈，但寫了 `Card.KeyDown += …` 的 WinUI 專案會被報成只能用滑鼠。
- **鍵盤三組有五句理由沒有中文**（`this kind has not been measured on WinUI` 等），`--lang zh-Hant` 會印英文。
  現在理由直接從規則的原始碼抽出來對 `Zh.cs`，加了新理由忘了翻譯會紅。
- **README 兩句過期的話**：第 24 行還寫「只檢查 WPF，WinUI 回報沒檢查」（0.3.0 起就不對了），
  中文版還寫「八輪、172 支探針」（當時是 174）。現在 README 不寫探針數（`xamla11y --rules` 會印，那個是算的），
  而「哪幾組在 WinUI 上不跑」那一句由 `The_readme_names_exactly_the_groups_that_do_not_run_on_winui`
  拿 `WinUiRules.Ran` 對帳 —— 下一組接上去的時候它會紅。

## [0.3.1] - 2026-12-17

### Fixed
- **`rules` 的框架那一段對 WinUI 說了三句錯話**（0.3.0 發出去就是錯的，只動訊息、判定沒改）。
  - 寫「名稱那**四**組」，實際上跑的是**五**組（名稱四組 ＋ 點擊範圍）
  - 寫「**七**輪、**143** 支探針」，實際上是**八**輪、**174** 支
  - ⚠⚠ 最嚴重的一句：把**點擊目標大小**列進「還是只對 WPF 查過、**一條都不跑**」那一串 ——
    而它正是這一版剛開始在 WinUI 上跑的那一組。讀 `rules` 的人會得出
    「我的 WinUI 專案不可能有 target-size 的 finding」，而它會有。
  ⚠ **README ×2 與 CLAUDE.md 都改對了，就這一段沒改**，因為沒有任何東西在守它：
  `CliTests` 釘的是**標籤**（「只查名稱」），釘不到數字與清單（坑 68／115 的同一個形狀）。
  現在兩個清單都**從 `Kinds.StaticChecks` 與 `WinUiRules.Ran` 算出來**，跟 `Trust` 那句
  「N 組跑了、M 組沒跑」同一個真相源，所以下一組接上去的時候這一段會自己跟著動。
  探針數仍然寫在程式裡，但 `The_winui_probe_count_is_not_typed_by_hand` 會拿凍結表的實際列數對帳。
  ⚠ 兩個變異都驗過：把探針數改回 143 紅 1 條，把 target-size 挪回「不跑」那一串
  （也就是 0.3.0 的原貌）兩種語言各紅 1 條。

## [0.3.0] - 2026-12-17

### Fixed
- **這支工具不再說它不稽核 WinUI —— 它稽核。** 名稱那四組（`control-names`／`input-names`／
  `list-names`／`item-names`）在 WinUI 的檔上真的會跑，而且是對真的 WinUI 視窗量了七輪、
  143 支探針得來的。但 `--rules` 的框架那一節、兩份 README 都還把 WinUI 放在
  「找到、點名、不稽核」那一列 —— 照那句話讀的人會以為 WinUI 專案只會被點名跳過，
  結果拿到一疊 finding。現在分成三列，WinUI 自己一列（這一版發出去是「讀，查名稱與點擊目標大小」
  —— 見下面 Added 那一筆，`target-size` 是同一版加上去的），
  並寫明其餘那幾組（焦點看得見、Tab 順序…）還是只對 WPF 查過、一條都不跑，
  所以整包都是 WinUI 的專案**照樣回 exit 3**：名稱那幾筆是真的，其餘那幾組的沉默不是通過。
  ⚠ **判定與輸出一個字都沒改**，改的只有它怎麼描述自己。憲法第 3 條擋的是「宣稱沒查過的
  支援」，這一筆是反過來的那一邊 —— **查了卻說沒查**，而那同樣會讓人誤判工具的結果。
- **「不認得的控制項」清單不再塞進這個工具其實認得的控制項。** 以前一個名稱綁在資料上的
  `<Button>` 會拿到 `"treatAs": { "Button": "Button" }` 這種建議 —— 叫人家把 Button 宣告成
  Button。原因是 `ctx.Blocked` 的第四個引數就是「列為不認得」，而 WinUI 那支規則 11 個位置
  裡有 10 個傳了它卻認得那個控制項。語料上這樣的位置有 **1351 處**（powertoys 1168、
  autodarkmode 97、stylophone 63、nugetpe 23），把真正該看的訊號埋掉了；修完剩 7 處。
  「量了而量到的是上不了 UIA 樹」的那四種（`ComboBoxItem`、`MenuFlyoutItem`、
  `ToggleMenuFlyoutItem`、`TreeView`，佔 467 處）也拿掉了 —— 工具認得它們，寫 treatAs
  也不會變。⚠ **判定一個字都沒改**：60 個專案的退出碼與 finding 數一筆都沒變，只動建議。

### Added
- **WinUI 的檔現在也查點擊目標大小（`target-size`），這是名稱之外的第一組。**
  WinUI 的預設樣式會把幾種控制項撐到最小尺寸，而 **WPF 一個都沒有** ——
  `<CheckBox Width="20"/>` 在 WPF 上真的是 20 寬、該報；在 WinUI 上排出來是 **120** 寬。
  所以把 WPF 那支規則直接套過來，會對 WinUI 的 `CheckBox`、`RadioButton`、`TextBox`
  整批誤報。量到的（14 支探針，第八輪）：

  | 預設樣式 | 最小寬 | 最小高 |
  |---|---|---|
  | `CheckBox` | 120 | 32 |
  | `RadioButton` | 120 | （沒有） |
  | `TextBox` | 64 | 32 |
  | `Button`／`ToggleButton`／`RepeatButton`／`PasswordBox`／`ComboBox` | （沒有） | （沒有） |

  ⚠ `PasswordBox` **跟 `TextBox` 不一樣**，`ComboBox` 雖然主題裡有 `ComboBoxThemeMinWidth`
  與 `ComboBoxMinHeight` 兩個常數，樣式也沒拿它們當 Setter —— 兩格都是量出來的，不是推的。
  ⚠ 量到的最小值全部 ≥ 24，所以後果不是「門檻變嚴」，是**有幾種永遠不可能太小**。
  ⚠ 沒設大小的仍然不是候選（WCAG 2.5.8 的例外，也是這條規則的全部前提）。
  ⚠ **專案自己寫了 `MinWidth`／`MinHeight` 就沒有下限**（本地值贏過樣式 Setter，也是量過的）。
- **那句「幾組跑了、幾組沒跑」跟著變成 5／6，而且不再叫它們「名稱那幾組」。**
  純 WinUI 專案的理由句以前寫「名稱那 4 組真的跑過了，但其餘 7 組…」，
  `target-size` 不是名稱那一組，照原句印會說成「名稱那 5 組」。
  ⚠ **那道 exit 3 的門沒有變鬆**：整包都是 WinUI 的專案照樣不可信 ——
  五組跑過、六組一條都沒跑，修完那五組就發「通過」會是假綠燈。
- **WinUI 的 `<TreeViewItem>` 沒有文字時，報告會講出它念起來是什麼。** 以前它走「還沒有探針
  量過」那條、整個被擋著。第七輪在真的 WinUI 視窗上量了九支探針，得到兩件它跟其他 Content
  控制項**不一樣**的事：
  1. 它會**往內看一層** —— `<TreeViewItem><Grid><TextBlock Text="字"/></Grid></TreeViewItem>`
     念出來就是那段字。⚠ 同樣形狀的 `<Button>` 念出來是**空的**，所以這一層只給 `TreeViewItem`，
     而且條件是「容器裡剛好一個子元素，而且那個就是 `TextBlock`」。
  2. 沒有文字的時候名稱**不是空的**，是資料物件的 `ToString()`（五支探針全部量到型別名）。
     所以報告不說「沒有名稱」，改說「念出來是型別名（型別）」，並告訴你把字寫進
     `AutomationProperties.Name` 或只放一個 `TextBlock`。範本沒寫 `x:DataType`、或那個型別
     覆寫了 `ToString()` 的時候不報 —— 前者是真的看不到，後者念出來就是人看得懂的字。
  語料上多了 3 筆真的 finding（nugetpe 的套件瀏覽器 2 筆、stylophone 的資料夾瀏覽器 1 筆：
  螢幕閱讀器念的是 `PackageFolder`、`PackageFile`、`FilePathViewModel`，不是檔名；三個類別
  與整條基底鏈都查過，沒有一個覆寫 `ToString`），其餘 58 個專案的退出碼與 finding 數一筆都沒變。
- **第七輪之後，沒有任何一種「會被判定的 WinUI 型別」還沒量過。** 32 種量到了，4 種量了而
  量到的答案是「上不了 UIA 樹」。有一條測試釘住這件事：以後往判定集合加型別卻沒寫探針就會紅，
  而不是讓那些位置默默拿到一句「還沒量過」。

- **`AutomationProperties.AccessibilityView="Raw"` 的元素不再被要求有名稱。** 量到的是這種
  元素**整個不在 UIA 的 control view 上**（`peer|P_RawButton|absent`，而一模一樣沒設它的
  `P_NotRaw` 在、名稱是空的）—— 那棵正是螢幕閱讀器走的樹，所以不在樹上的元素沒有名稱可言。
  這支工具以前完全不認得這個屬性。語料上 powertoys 少一筆假紅燈（`Controls/ContextMenu.xaml`
  那個被標成 `Raw` 的 `<ListView>`）。
  ⚠ 這不代表「把可互動的控制項藏起來」沒問題 —— 那是另一條還沒有人寫的規則。
- **凍結檔多一種 `part|` 列：框架自己在程式碼裡替自己範本的零件命名。**
  `NavigationViewBackButton` → 「上一步」、`TogglePaneButton` → 「關閉導覽」、
  TabView 的 `CloseButton` → 「關閉索引標籤」、`AddButton` → 「新增新的索引標籤」。
  判定層靠它擋住「框架控制項範本裡的零件」。

### Fixed
- **`WinUi.Items` 上面那句概括是假話，已改掉。** 它寫「項目容器沒有文字時名稱是空的（不是
  WPF 那樣變成型別名）」—— 那個量測來源是 `ListViewItem`（真的是空的），但 `TreeViewItem`
  的答案**相反**。同一組裡兩個型別答案不同，註解改成逐型別講。
- 說明文件裡「`TreeViewItem` 語料上共 9 處」是數 `grep` 行數來的（含 `Style TargetType`、
  事件處理常式名、`ResourceDictionary` 的 `Source`）。**真正是元素的只有 5 處、三個專案**，
  數字改成實際量出來的。

### Changed
- **報告不再把「沒查」說成「沒有東西可查」。** HTML 的「查了什麼」那張表，候選 0 一律印
  「沒有東西可查」，但候選 0 有兩種：跑過了真的沒東西，跟**一個檔都沒跑**（規則是對 WPF
  實查的，專案全是 WinUI／Avalonia）。最壞的形狀是純 Avalonia 專案：219 個檔一個都沒分析，
  11 組卻全部被標成「沒有東西可查」—— 一張完整的清白證明，發給一個讀不了的專案。
  現在分成三句（沒跑／跑過了沒東西可查／有東西），JSON 也多一個 `files` 欄位讓消費端分得出來。
  全語料 60 個專案裡有 **102 組**被誤標過，分布在 10 個專案。
  ⚠ `files` 由跑迴圈的那段自己回報，不是事後推算的；有一條不變式守著
  「候選不可能來自沒跑過的檔」。**退出碼與 finding 一個都沒變。**
- **純 WinUI 專案的 exit 3 訊息改成講真話。** 以前它跟「這支工具一個檔都讀不了」共用同一句
  「都不是 WPF……結果不可信」，於是一個真的查了 19 個檔的名稱、而且報了 47 筆的專案，
  看起來像什麼都沒查。現在分成三句：純 WinUI（名稱那 4 組跑過了，其餘 7 組是對 WPF 實查
  出來的、一條都沒跑）、完全讀不懂的方言（都不是 WPF）、混用（只有 X% 是 WPF）。
  句子裡那兩個數字是從 `WinUiNameRule.Reports` 算的，不是寫死的。
  **退出碼與 finding 一個都沒變**（60 個語料專案重跑確認）。
  ⚠ **分母刻意不動**：讓「只查了名稱」算進分母的話，那兩個純 WinUI 專案會從 exit 3 變 exit 1，
  使用者修完名稱那幾筆就拿到 exit 0「通過」—— 而 11 組規則裡有 7 組從頭到尾沒跑過。
  那是假綠燈。理由與量到的數字寫在 `CLAUDE.md`。
- **範本零件的理由從一句錯的話換成四種各自成立的話。** 以前 `ControlTemplate` 裡的元素一律
  `Blocked`，理由寫「名稱從套用範本的元素來（沒量過）」。第六輪量完發現那句話**四種情形裡錯三種**：
  裸零件、宿主有名稱的零件、內容是光禿 `<ContentPresenter />` 的零件，三種名稱都是空的；
  只有內容真的走 `TemplateBinding` 的那一種，名稱才是宿主的內容。現在分成：
  範本的 `TargetType` 是框架控制項（擋著，它的程式碼在專案外）、內容走 `TemplateBinding`
  從宿主進來（擋著，宿主那格有沒有東西看不到）、`PART_` 開頭（擋著，跟 WPF 那一支同一句話）、
  專案自己的程式碼命名（放過），其餘照判。
  **語料上 30 處一筆都沒有變成 finding** —— 換掉的是理由，不是判定。照舊那句去補救的人
  會去找「宿主為什麼沒把名稱傳下來」，而正確答案是「它從來不會傳」。
- **`switch` 的 `default` 分支那句理由補上中文。** 把「每句理由都要有中文」那條測試從手列的
  清單改成從原始碼抽之後立刻抓到的 —— 跟 0.2.0 那次 `--lang zh-Hant` 印英文是同一種漏，
  只是躲在另一條路上。
- **幾乎整個專案都是別的框架時，exit 3 的訊息改成講實際比例，而且門檻從「一個都不是 WPF」
  放寬成「WPF 不到 10%」。** 以前的條件是 `Foreign.Count + ParseErrors.Count == Files` ——
  **全部**都不是 WPF 才擋，差一個檔就不開火。語料裡的 `avalonia` 正好踩在上面：
  591 個檔裡 588 個是 Avalonia，剩下 3 個是 `tests/BuildTests/BuildTests.WpfHybrid/` 底下
  真的 WPF 測試檔。那個專案在這裡確實回 exit 3（它的 3 個 WPF 檔裡一個互動元件都沒有，
  撞到的是「no interactive elements found」那一條），但**訊息說的是
  `none of the 592 XAML file(s) is WPF` —— 那句話本身就說錯了**，有 3 個是。
  現在訊息是 `only 0.5% of the 592 XAML file(s) is WPF`。
  ⚠ **`--min-coverage` 對這件事完全是瞎的**：不是 WPF 的檔連掃都沒掃，
  所以它們對 `Resolution` 的分子跟分母都是零 —— 那是「掃到的東西裡判得出來的有多少」，
  這裡問的是「掃到的東西佔專案的多少」，兩個不同的問題。這個門不吃 `--min-coverage`。
  **語料上一個專案的答案都沒有改變**（55 列、0 列漂移）：這裡的 `Candidates == 0` 那道門
  本來就先把這類專案攔下來了，所以這是把**訊息**修對、順便把那個懸崖填掉。
  10% 是實查選的（這裡 55 個語料專案 ＋ XamlFit 的 55 個），理由寫在 `Trust.cs`。
  XamlFit 同一天改成同一條線、同一個常數值（它那邊 `avalonia` 本來是 exit 0，現在是 3）。

### Added
- **量了那 17 種「會被判定、卻沒有探針」的 WinUI 型別，12 種接上判定。** 22 個探針凍在
  `prototype/WinUiOracle/facts/winui-names.txt`。語料 ＋8 筆 finding（powertoys 320 → 325、
  autodarkmode 45 → 47、stylophone 31 → 32），**每一筆都開原始 XAML 核對過**：
  5 筆 `GridView`、3 筆 `DropDownButton`，沒有一筆站在有名稱的元素上。

  ⚠⚠ **最重要的是沒接上去的那一條：`DatePicker` 與 `TimePicker` 自己就有名稱。**
  什麼都不設時 UIA 回報的 Name 是「日期選擇器」「時間選擇器」—— 框架給的在地化字串，
  跟 `ProgressRing` 同一類。那張表把這兩種放在「看 Header」，**照表判會多 6 筆假紅燈**
  （實測拿掉 `SelfNaming` 就跑出來）。同樣不能比對字串內容，只能知道「它有」。

  ⚠ 表上又抓到放錯位置的：`TabViewItem` 看 `Header` 不看 `Content`、
  `AppBarToggleButton` 看 `Label`、`ListBoxItem` 原本哪一組都不在。

### Fixed
- ⚠ **「量了而量到的是量不到」跟「我還沒去量」原本講同一句話。** 新增 `WinUi.Unrealizable`
  與專屬的理由句：`ComboBoxItem`、`MenuFlyoutItem`／`ToggleMenuFlyoutItem`、`TreeView` 是
  探針寫了而元素不在 UIA 樹上，不是沒去量。理由寫錯會讓下一個人去補一個補不出來的探針
  （上一版 `LabeledBy` 那句的同一類）。

- **量了 WinUI 的 `ToolTip`：它不會變成名稱，而且連 HelpText 都進不去。** 七個探針凍在
  `prototype/WinUiOracle/facts/winui-names.txt`（含一個拿掉 ToolTip 的對照組，結果一模一樣）。
  ⚠ **這一點跟 WPF 不一樣** —— WPF 量到「ToolTip 只給 HelpText」，那邊至少還有東西進得了 UIA；
  WinUI 這邊一個「只有圖示＋ToolTip」的按鈕，**螢幕閱讀器什麼都拿不到**。

  ⚠ 順便解掉第二輪那個例外為什麼會存在：整棵樹上唯一有 HelpText 的是 `P_ComboBox`，
  來源是 `PlaceholderText` —— 所以「PlaceholderText 在 TextBox 上算、在 ComboBox 上不算」
  不是隨機的，ComboBox 的那段字確實進了 UIA，只是落在 HelpText 那一格。

  **判定沒改、只改訊息**（跟 XamlFit 坑 187 同一類），所以**語料 55 列一列都沒漂**。
  訊息現在會講出量到的事實：`<Button> 沒有名稱；它有 ToolTip，而 WinUI 的 ToolTip
  不會變成名稱，連 HelpText 都不會（量過）`。寫了 ToolTip 的人顯然以為自己已經標上去了。

### Fixed
- ⚠ **`WinUiNameRule` 的訊息與理由在中文模式下會印英文**（上一版漏的）。那一版新增的七句
  一句都沒進 `Zh.cs`，所以 `--lang zh-Hant` 原封不動印英文。七句全部補齊，並加了
  `Every_reason_this_rule_gives_has_a_chinese_translation` 守著。

### Added
- **WinUI／UWP 的檔現在會被檢查名稱了**（`WinUiNameRule`）。在這之前它們整個不被分析，
  所以「這個 WinUI 按鈕沒有名稱」工具連看都沒看 —— 憲法第 2 條的「工具沒看到」那一邊。
  三輪量測（69 個探針凍在 `prototype/WinUiOracle/facts/winui-names.txt`）把名稱從哪裡來
  量清楚之後，這一版把那張表接上判定。

  **跑的是名稱那四組**（`control-names`／`input-names`／`list-names`／`item-names`），
  ⚠ **其餘十三種一條都不跑** —— 那些是對 WPF 實查出來的，套過去就是拿一個框架的事實去判
  另一個框架（坑 106 那兩筆誤報就是那個形狀）。報告會分開講：主控台印
  「只查了名稱：278 個 WinUI/UWP 檔」，JSON 多一格 `summary.namesOnlyFiles`。

  ⚠ 規則有三道門，每一道都是接的時候才發現非有不可的：
  1. **誰算候選** —— 第一版把量到的「名稱不會從文字來」當成「所以沒有名稱就是錯」，
     那是兩個不同的主張，結果 `<ScrollViewer MaxHeight="200">` 被報成 `list-no-name`。
     powertoys 上實測 **669 筆**（坑 107）。
  2. **這個型別真的有探針量過嗎** —— 那幾組集合是照型別關係列的，35 種會被判定、
     只有 18 種有探針。`MenuFlyoutItem` 甚至放錯組（它的字在 `Text`、不在 `Content`）。
     沒量過的走「不知道」（坑 108）。
  3. **範本零件** —— `ControlTemplate` 裡的元素名稱從套用範本的那個元素流進來，
     而範本零件三輪都沒量過（powertoys 的 `Styles/TeachingTip.xaml` 實測 6 筆假紅燈）。

  **升級必做**：語料基準動了 7 列（有 WinUI 檔的那 7 個專案），48 列一筆都沒變。
  `scottplot` 的退出碼 **0 → 1** —— 那是真的紅燈：它的 `Sandbox.WinUI.Desktop/MainPage.xaml`
  有一個 `<NumberBox>` 旁邊擺了 `<TextBlock>` 當標籤，但沒有 `Header`／`AutomationProperties.Name`／
  `LabeledBy`，螢幕閱讀器念不出任何東西。專案裡有 WinUI 檔的，這一版會開始對它們報名稱。

- ⚠ **「只有 X% 是 WPF」那道門的訊息會補一句「其中 N 個只查了名稱」**。
  **判定沒改、只改訊息**（跟 XamlFit 坑 187 同一類）：那道門的分母還是 `Foreign`，
  所以退出碼與四支工具的位子完全不變。改訊息是因為一個真的查了 19 個檔、報了 45 筆的專案，
  不能看起來像什麼都沒查。 ⚠ 要不要讓「只查了名稱」算進分母是**另一個決定**，會動到退出碼。

### Fixed
- ⚠ **兩種命名空間記號都有的檔不再被當成 WPF 稽核**（坑 106）。`DialectOf` 原本把
  「同時看到 `using:` 與 `clr-namespace:`」判成「WPF，而且**有記號**」，而有記號就不進
  鄰居投票 —— 所以一個貨真價實的 WinUI 頁只要多宣告一個**沒在用的** `clr-namespace:`，
  就會被用 WPF 的規則判，而且鄰居全是 WinUI 也救不回來。**跟坑 99 同一個形狀。**

  ⚠ **它真的在開火。** `powertoys` 的 `Views/NewPlusPage.xaml` 正是這一種，兩筆 finding
  **全是誤報**：一筆拿 WPF 的「`ContentControl` 沒有 `AutomationPeer`」去講 WinUI 的自訂
  控制項；另一筆報 `<Button x:Uid="FileCreationButton">` 的名稱是圖示字元 ——
  而 **`x:Uid` 正是 WinUI 從 `.resw` 帶名稱進來的那條路**，我們看不到那份資源。

  修法是**不要標記號**，把它交回既有的鄰居投票。語料實查（55 個專案，13 個檔兩種都有）
  三個方向都對：avalonia 的 10 個在清一色 Avalonia 的目錄 → 判 Avalonia；modernwpf 的 2 個
  所在目錄一個 Avalonia 檔都沒有 → 留在 WPF；powertoys 的 1 個在 WinUI 占多數的目錄 → 判 WinUI。
  ⚠ **不要改成「兩種都有就一律當 WinUI」**：modernwpf 那兩個檔會整個不被稽核。
  測試三個方向都釘，兩種錯法都變異驗過。

  **升級必做**：語料基準動了一列 —— `powertoys` findings 9 → 7、fail 4 → 3、
  可解析率的 judged 19 → 18、unknown 16 → 8，其餘 54 列一筆都沒變（已重凍）。
  你的專案如果有「宣告了沒在用的 `clr-namespace:`」的 WinUI 檔，它們會從被稽核變成被點名。

### Added
- **`x:Uid` 在 WPF 上跟名稱無關** —— 六個案例凍在 `prototype/UiaOracle/facts/uid.txt`，
  並加進 `Check.NameFiles`，所以 `check-names` 每次都比（`ok 5, unknown 0, WRONG 0`）。
  ⚠ 這幾列的用途是**擋住一個看起來很合理的改動**：WinUI 那邊的答案是「有 `x:Uid` 就不判」，
  而順手套到 WPF 上是把真的缺名稱默默放過去。 ⚠ 順手量到：**WPF 的 `x:Uid` 會取代執行期的
  AutomationId**，所以「照 AutomationId 找不到這個元素」看起來像「它不在樹上」——
  完全不同的一句話。細節與誰會被它騙到寫在 `CLAUDE.md`。

- **WinUI oracle 第三輪：69 列**（原本 40 列）。補的是規則真正卡住的那四件事，
  而且其中一件的答案**跟 WPF 反過來**：
  - ⚠⚠ **WinUI 的內容命名只有一層深。** `<Button Content="字">` 跟
    `<Button><TextBlock Text="字"/></Button>` 有名稱；中間一隔了版面元素
    （StackPanel／Border／Grid）**名稱就是空的**。WPF 會把巢狀內容攤平，WinUI 不會。
    所以「圖示 ＋ 一段字包在 StackPanel 裡」那種按鈕 —— 真實專案裡最常見的那種 ——
    **真的沒有無障礙名稱**，規則報它不是誤報。兩個 `<Run>` 則是**直接相接**，沒有分隔字元。
  - **UIA 樹上根本沒有節點的 7 個型別**（`WinUi.NoPeer`）：Border、Grid、StackPanel、
    Viewbox、Rectangle、FontIcon、PathIcon。⚠ 這是量的不是推的 —— 每個探針都給了 x:Name
    與看得見的尺寸，再數它在不在樹上。FontIcon／PathIcon 沒有節點，配上「只有一層深」，
    就解釋了為什麼只放圖示的按鈕名稱是空的。真值檔多了一種列（`peer|<id>|absent`）
    與一列計數，因為**「某列不見了」本身不是一個讀得出來的答案**（坑 98／99）。
  - ⚠ **`AutomationProperties.Name=""` 會被當成沒設**（名稱退回內容），
    而 **`Name=" "`（一個空白）算數**，名稱就真的是那一個空白（U+0020）。
    所以只檢查「Name 有沒有寫」的規則**會漏掉空白那一種** —— 寫了，而且念出來什麼都沒有。
  - 綁 `ItemsSource` 的項目：字串用字串、有 `ToString` 用它的結果、
    **沒有 `ToString` 念出型別的完整名稱**（量到 `WinUiOracle.NoToString`，連命名空間）、
    `DisplayMemberPath` 用那個成員。

  變異驗過五種（改深度常數、把 FontIcon 從 `NoPeer` 拿掉、讓空白也算沒設、
  假裝巢狀其實有名稱、假裝沒 `ToString` 也念得出字），各紅 1～2 條，還原後兩個檔逐位元組相同。

  ⚠ **`x:Uid`／`.resw` 這一項量不了，而原因已經查到底**：開 `AppxGeneratePriEnabled`
  之後 `MrtCore.PriGen.targets(914,5)` 報 MSB4062，載不到
  `Microsoft.Build.Packaging.Pri.Tasks.dll` —— 那個檔要的整個 `AppxPackage` 目錄
  在這台機器的 .NET SDK 底下**不存在**（隨 Visual Studio 的 UWP／MSIX 元件走，沒裝）。
  這次的失敗跟既有那個「假的 MSB4062」**不是同一個**：既有那個在 target 1446、
  exe 已經寫出來之後才失敗；這個在 914，**exe 根本沒產生**。

- **WinUI 的名稱來源表**（`WinUi`，在 `KnownControls.cs`）。把 `prototype/WinUiOracle`
  量到的 40 列變成程式讀得到的表：哪個 WinUI 控制項的名稱來自 `Content`、哪個來自 `Header`、
  `AppBarButton` 來自 `Label`、哪些根本拿不到名稱、UIA 實際回報的 ControlType 是什麼。
  ⚠ **跟 WPF 最大的差別是 `Header` 會變成名稱**：WPF 的 TextBox／ComboBox／Slider
  連 Header 這個屬性都沒有，名稱只能靠 `LabeledBy`；WinUI 這一整類自己有 Header，
  而且它**就是** UIA 的名稱。照 WPF 那張表判 WinUI，這一類會整批被報成「沒有名稱」—— 假紅燈。
  ⚠ **表有自己的守門**（`WinUiTableTests`，11 條）：直接讀 `facts/winui-names.txt` 與
  `MainWindow.xaml`，逐列比對「UIA 回報的名字」跟「表說它來自哪個屬性、那個屬性上寫了什麼」，
  兩個方向都比（量到有名字的要對得上來源，量到沒名字的來源也要是空的）。
  不建也不跑那個 prototype，所以 Linux 的 CI 上也跑得動。變異驗過三種（改 `SpokenAs`、
  把 `TextBox` 從 Header 那組拿掉、把 `PlaceholderText` 擴大到 ComboBox），各紅 1～2 條。
  ⚠ **還沒有任何規則用它，WinUI 的檔也還不會被分析。** 量到的是「名稱從哪個屬性來」，
  而 `NameResolver` 要走的是另一件事：巢狀內容怎麼攤平、哪些型別在 UIA 樹上根本沒有節點、
  圖示字型怎麼算、繫結的名稱怎麼處理 —— 那些全是在 WPF 上量的，WinUI 沒量過。
  **沒量過就不要判**（憲法第 3 條），所以這一版只加表，不加判斷。

### Added（原有）
- **A WinUI 3 oracle** (`prototype/WinUiOracle`, five files). It opens a real WinUI window whose controls carry
  **content but no `AutomationProperties.Name`**, and `read-names.ps1` reads the UIA tree from a client to answer
  the one question this repo cannot answer from WPF: *which WinUI control types get a name from their content?*
  The 12 measured rows are frozen in `facts/winui-names.txt`; the script compares by default (exit 1 on drift,
  exit 2 when it could not run, including when it reads 0 probes -- an empty result must never pass as a clean one)
  and `-Update` repastes. No rule uses it yet: this adds the instrument, not the judgement.
  Two things it measured that the documentation does not say: `PlaceholderText` becomes the name on `TextBox` but
  **not** on `ComboBox`, and UIA reports `ToggleButton` and `ToggleSwitch` both as `Button` and
  `HyperlinkButton` as `Hyperlink` -- so a rule keyed on the XAML type name would not match what UIA sees.
  Not in `XamlA11y.slnx` and not in CI: it is Windows-only and its `dotnet build` ends in a *false* MSB4062
  (the packaging output group fails after the exe is already written -- see the csproj header before touching it).
- **The WinUI oracle's second round: 40 rows instead of 12.** The first round only covered controls that carry
  their own content. This adds the cases a rule actually has to decide, and the answers are not what the
  documentation would lead you to write:
  - **A `ToolTip` does not become the name.** An icon-only `Button` with `ToolTipService.ToolTip` set reports an
    empty name. "Add a tooltip and it is accessible" is a common belief, and this is the row that refutes it.
  - **The name comes from the `Content` property, not from the visual tree.** A `Button` whose
    `ControlTemplate` has no `ContentPresenter` at all -- its content is never rendered -- still reports the
    content as its name. So the template cannot tell you whether a name exists, which is also why static
    analysis is enough for this one.
  - **`Header` counts on all ten controls that have one** (`TextBox`, `ComboBox`, `ToggleSwitch`, `Slider`,
    `PasswordBox`, `NumberBox`, `CalendarDatePicker`, `AutoSuggestBox`, `Expander`, `RichEditBox`), which makes
    `ComboBox` + `PlaceholderText` the single exception in the table.
  - **`AutomationProperties.LabeledBy` works and rescues an otherwise empty control.**
  - **The UIA `ControlType` disagrees with the XAML type name in eleven places**, up from three.
  - **One name comes from the framework itself and is localized** (`ProgressRing`), so that row is not portable
    across display languages. Recording the display language as a compared row was tried and removed: the
    reading flapped between two values across consecutive runs while the measured name never moved, so it was
    measuring the reader, not the app. A gate that reddens at random is the kind that gets switched off.
  - **Item containers virtualize**, so a missing item row means "not realized", never "no name"; a closed
    `ComboBox` realizes no items at all. The script writes `item|<id>[none]` rather than let that look clean.

  Still not measured, and so still not rule material: `MenuFlyoutItem`, `NavigationViewItem`, `TabViewItem`,
  `GridView`, `x:Uid` names, an empty `AutomationProperties.Name` versus none, and items bound through
  `ItemsSource` to objects rather than strings.

### Fixed
- **25 of the 55 corpus projects had no frozen numbers at all, and the comparison could not be gated.**
  `docs/corpus.tsv` held only `name`, `repository` and `commit`; the numbers lived in the 33 curated rows of
  `docs/verification.md` / `docs/驗證.md`. The 25 left out included the six Avalonia projects added the same day to
  show `.axaml` is read -- so the thing that fix was proving was itself unfrozen. `docs/corpus.tsv` now carries
  `files`, `findings`, `fail`, `gateJudged`, `gateUnknown` and `exit` for all 55, filled and checked by the new
  `scripts/corpus-freeze.mjs` (compare by default, `--update` to repaste; it refuses to repaste when any project is
  missing a report, because half a round written into the table becomes next round's baseline). The three definition
  columns are never rewritten. The curated 33-row table stays as it is -- it is the one a person reads.
  `scripts/corpus-diff.mjs` now exits 1 when anything differs and 2 when it cannot run, instead of always 0, so it
  can be gated at all; both comparisons are now a step in `RELEASING.md`, which is the only place they can be gated
  (CI cannot run them -- they need 55 clones and the network).
  Maintainer tooling only: no rule, report field or exit code changed.
- **The corpus comparison hid small moves and never compared the exit code.** `scripts/corpus-diff.mjs` named a
  project only when `summary.resolution` moved by more than 0.4, and that percentage is already rounded to one decimal
  in the JSON -- so the real threshold was "0.5 after rounding". Measured over the 55 corpus projects: moving 11, 12 or
  13 gate items from blocked to judged in WPF-Samples (gate denominator 2,964) still printed `no change`; the 14th
  printed. Across the 46 projects that have a gate denominator, **75 items could silently become judged and 93 could
  silently become blocked**. The exit code was not compared at all, so a project like SukiUI -- all Avalonia, which
  exits 3 for `result is not trustworthy` even under `--min-coverage 0` -- could change that verdict in silence.
  The comparison now uses `resolutionJudged` / `resolutionUnknown` as integers with no tolerance, compares the
  report's `exitCode`, names a project present in only one of the two runs, and flags a report whose percentage
  disagrees with its own two parts. `scripts/corpus-run.sh` now clears the previous round's report before each
  project, so one that fails this round disappears instead of looking unchanged.
  **Equal swaps needed a second guard.** Both integers are sums over the gate checks, so one check losing 40 judged
  candidates while another gains 40 moves neither -- and a blocked candidate emits no finding, so the finding diff sees
  nothing either. The comparison now also walks every check in every project: `off`, `candidates`, `pass`, `findings`,
  `suppressed`, `blocked` and `notJudged` one by one, plus `blockedReasons` and `notJudgedReasons` reason by reason
  (that table is where "what this tool cannot see" lives, and `notJudged` is not in the resolution denominator at all,
  so nothing else covers it). The per-check resolution is deliberately not compared -- it is derived from those
  integers, so comparing them covers it. The two verdict lines are printed separately and each says what it covers,
  because one `no change` line above a screen of counter moves reads as "nothing changed".
  Maintainer tooling only: no rule, report field or exit code changed.
- **The corpus tables in `docs/verification.md` / `docs/驗證.md` and the project counts in both READMEs were stale.**
  The corpus grew from 49 to 55 public projects, and the fetch started pulling `.axaml`: v2rayN went from 24 XAML files
  to 53 and HandyControl from 342 to 487. Resolution and findings did not move at all — every added file is correctly
  named as Avalonia and skipped — so **no test went red and only the documents were wrong**.
  ⚠ The oracle row ("49 public projects … 10,398 names") is deliberately left at 49: it records one comparison against a
  real WPF window, and raising that number means re-running the oracle, not editing the text.
- **A XAML file whose root element carries a prefix was audited as the wrong framework.**
  `DialectOf` only read the root element's *own* namespace. In
  `<cont:BaseWindow xmlns="https://github.com/avaloniaui" xmlns:cont="clr-namespace:…">`
  the root element lives in the `clr-namespace:` namespace, so none of the framework checks
  matched; the scan then saw `clr-namespace:` and returned "WPF, marked" — and *marked* means
  neighbour voting never reconsiders the file. It now also reads the **declared default
  namespace**, and does so **before** the `using:`/`clr-namespace:` heuristic.
  ⚠ The ordering is part of the fix, not a tidy-up: 41 of ImageGlass's 63 files were being
  called **WinUI/UWP**, because the heuristic ran first and saw `using:` — while the file's
  declared `xmlns` was Avalonia all along.

### Upgrading
- **Findings can disappear, and an exit code can change in both directions.** Measured over
  55 corpus projects (8,321 XAML files): Avalonia 2,173 → 2,229 files, WinUI/UWP 510 → 467,
  audited-as-WPF 5,514 → 5,501. **5 findings gone, 0 new.** Two projects changed exit code:
  ImageGlass **1 → 3** (a `fail` that would block someone's PR became "none of the 63 XAML
  file(s) is WPF — result is not trustworthy") and SukiUI **0 → 3**.
  ⚠ **SukiUI is the one that matters: a green light became an honest "I cannot tell".** It had
  been reporting *pass* on 219 Avalonia files. A false red is at least visible; nobody goes
  looking behind a false green.
  ⚠ With `--baseline`, the vanished entries show up as paid off. **They were never real
  findings — do not read the drop as progress.**
- **Your project's result can go from a verdict to exit 3.** That is the intended direction:
  if none of the files is WPF, this tool has no business grading them. If you audit a mixed
  tree, the non-WPF files are named in `foreignFiles` and skipped, as before.

## [0.2.0] - 2026-12-15

### Upgrading
- **The `mouse-only` false alarm is gone, so a `fail` can disappear from your report.** An
  `ItemsControl` or `HeaderedContentControl` that handles keys itself (`KeyDown`, `KeyUp`,
  `PreviewKey*`, a `KeyBinding`) used to be reported as `mouse-only` **fail**, because the
  "skips anything with its own keyboard handler" gate only whitelisted `ContentControl`.
  With `--baseline` those entries show up as paid off. ⚠ **That is not a finding you fixed and
  not debt you paid — it was never a real finding.** Do not read the drop as progress.
- **Measured cost: zero.** 49 corpus projects, before and after the fix: `mouse-only` 68 → 68,
  no project changed a single finding, and no message changed either.
  ⚠ **The corpus proves nothing about this path, and "the corpus did not move" is exactly the
  signal that let a dead-code change ship once before.** The reason it is zero is known, not
  mysterious: 17 corpus files use `HeaderedContentControl`, but **zero** elements of those types
  carry a mouse handler at all, so the rule cannot fire there. `uiaoracle check-mouse` (23 cases
  against real WPF windows) is what covers it, and it is what found both bugs.
- **The wording changed for the cases where focus does land.** `but the keyboard cannot reach it`
  became `can only focus it, not activate it` for elements that are in the tab order but do nothing
  when activated. The verdict did not change, and **`Finding.BaselineKey` does not contain the
  message**, so no baseline churns because of this.
- **`audit`, `walk` and `fix` now reject `--screen`, `--expect-fingerprint` and `--expectations`
  (exit 2).** Before, `audit . --screen x` silently ignored the flag and audited the project —
  the output looked completely normal and nothing said the screen data had not been read.
  If a script of yours passes those flags to `audit`, it now fails instead of quietly doing the
  wrong thing. Use the flags on their own (`xamla11y --screen … --expect-fingerprint … --expectations …`).
- **An Avalonia project is no longer "no .xaml files found".** `.axaml` is scanned now: those files
  are found, named and **not audited**, and a scan that is only those files is untrustworthy.
  A WPF project has no `.axaml`, so its file list is byte-identical and its results cannot change.
- Use a separate baseline for each entry. A recording also needs an independently supplied expected capture fingerprint.

### Changed
- **共用畫面格式動了，所以這裡的副本跟著動**（上游
  [cornhsu-xaml-audit#19](https://github.com/HSU-YU-MING/cornhsu-xaml-audit/pull/19)）。
  `schemas/screen.schema.json` 與 `samples/shared-screens/expectations.json` 是上游那兩份的逐位元組
  副本，而 `scripts/verify-shared-format.sh`（CI 會跑）拿上游的 `main` 比對 —— 所以這次改**不是選配**：
  上游一合併，四支同時紅。動的是：
  - `text.availableHeight`（新，選填）：`actualWidth` 真正的垂直對應（祖先交集的高）。
    `screenFormatVersion` 維持 **1**（只增選填欄位）。**沒有任何樣本帶它**，所以這支工具讀到的東西
    一個位元都沒變。
  - `requiredWidth`／`actualWidth`／`actualHeight`／`clipped` 補上 `description`（原本一句說明都沒有）。
    ⚠ `actualWidth` 與 `actualHeight` 是一組**假的對仗**：前者是螢幕上看得到多寬（祖先交集），
    後者是文字自己排出來的高 —— 所以 `lineCount` × 行高 **等於**它，那是恆等式，不是兩個數字相減。
  - 情境清單多 `controls[id].textContrast`，同一格在畫面資料裡是 **false**，匯出端不能自己宣告豁免。
    **這支工具還沒讀它。**
- **漂移把關現在盯第三個檔**：`schemas/scenario.schema.json`（上游新增，情境清單自己的綱要，
  `scenarioFormatVersion` 1）。上游刻意把這個缺口留著 —— 補它要同時改四支的腳本，跟抄新綱要是同一次工，
  也就是這一次。變異驗過：弄壞本機那份副本，把關剛好報一筆 DRIFT。
- The untrustworthy reason for an empty scan now names both extensions (`no .xaml or .axaml files
  found`). Saying only `.xaml` left an Avalonia user unable to tell *the tool did not look* from
  *the tool looked and there is nothing there* — two situations with completely different next steps.

### Added
- **匯出端開始寫 `text.availableHeight`**（`prototype/UiaOracle/TextCapture.cs`）。格式從 12-15 就有這一格，
  但兩支產出端都沒寫過它，所以**沒有任何一份紀錄帶得出來**，消費端（XamlFit）對換行的字一律只能回
  `unverified-height`：欄位有了不等於有資料。
  - **寬與高同一趟量**（`VisibleWidth` → `VisibleBox`）。分兩個函式各走一次的話，兩個數字可以悄悄
    建立在不同的祖先集合上，而那種不一致沒有任何東西會紅。
  - ⚠ **固定案例多一格 `tootall`，而它是這個欄位唯一的證據。** 原本八格量出來
    `actualHeight` 與 `availableHeight` **全部相等**（量到的六格逐一比過），所以光靠它們，
    「`availableHeight` 直接寫 `actualHeight`」這種實作照樣全綠 —— 實際變異過，九格裡只有
    `tootall` 紅。那一格是兩行 37.24 高的字裝在只有 20 高的框裡，而 `clipped` 是 **false**：
    **沒被切完全不代表放得下**，垂直方向跟 XamlFit 的坑 72 是同一件事。
  - `facts/export-text.txt` 多兩欄（文字自己的高、看得到多高）。⚠ 這兩欄原本**一欄都沒有** ——
    連 `actualHeight` 都沒被釘過。
- **第二個入口多一種寫法：`xamla11y --screen <f> --expect-fingerprint <f> --expectations <f>`**。
  三個輸入也可以當旗標給（`recording --screen … --expect-fingerprint … --expectations …`），
  或者連 `recording` 都不用打。`xamla11y recording <screen> <fp> <expectations>` 完全沒變，
  三種寫法的 stdout 逐字相同。

  **為什麼要多這一種**：四件套的第二個入口以前有四種形狀，旗標是唯一四支都容得下的 ——
  XamlContrast 與 XamlKeys 的第一個位置參數是掃描根，裸的關鍵字會跟同名資料夾撞，而命令列
  語法是 XamlContrast 1.x 的凍結面。以 `-` 開頭的字永遠不可能是子指令名，所以方向只能是
  **加別名**，不是改名。

  ⚠ `recording` 子指令與三個位置參數**不會**被移除。

  ⚠ 兩種寫法混用是用法錯誤（exit 2），不是「旗標贏」。挑一邊贏的話，另一邊那份畫面資料
  被靜靜丟掉，而輸出長得跟讀對了一模一樣。
- **`.axaml` is scanned.** It is Avalonia's own file extension, and this tool reads WPF only — so
  scanning it is not about auditing it, it is about **being able to see it**. Before, a real Avalonia
  project was `no .xaml files found` to this tool, and that sentence reads exactly like *you gave me
  the wrong path*. Now those files go down the path that already existed: found, named, not audited,
  and not trustworthy if that is all there is. Passing a single `.axaml` file as the target used to
  be rejected as `not a folder, project or XAML file`; it is now accepted and named.

  A WPF project has no `.axaml`, so its file list is byte-identical and its results cannot change.
- **`rules` / `--rules` now says which frameworks it reads**, in both languages, in the same place it
  says what it looks for: `WPF` under *reads*, and `WinUI/UWP, Avalonia, .NET MAUI, Xamarin.Forms`
  under *found, named, not audited*. The naming rules here were checked against real WPF windows, UI
  Automation, Axe-Windows and NVDA; **claiming a framework without checking it is worse than not
  supporting it**, so those files are named rather than guessed at.

  The section also records what WinUI would actually take: the same UI Automation, so the rules would
  port — but which control types get a name from their content differs by default `AutomationPeer`,
  and that has to be checked against WinUI before the support can be claimed.
- **`--rules` as an alias for the `rules` subcommand.** Byte-identical output; `--lang` works on both,
  and the usage message now names whichever one you typed instead of always saying `rules`.

  The other three tools in the set can only take this as a flag — a bare `rules` keyword would be
  ambiguous with a folder of that name, and for XamlContrast 1.x the command syntax is frozen. The
  subcommand came first here and is not going away, so this is an addition, not a rename.
- **The screen exporter records resource lookups.** `uiaoracle export-screen --lookups` writes the shared format's
  `resourceLookups` section. With this, every optional section of shared format 1 has a producer.

  Unlike the colour and text sections, this one has a state that fails a build: XamlKeys turns `NotFound` into a
  recorded violation. So the dangerous mistake is not missing a broken key but inventing one — a fabricated `NotFound`
  turns a green build red because *this sandbox* was missing a dictionary. `NotFound` is therefore written only when
  the resource environment can be shown to be complete: no dictionary this sandbox failed to load, no hoisted
  templates, and no source file in the project that touches resources from code (theme switching almost always does,
  and the sandbox does not run code-behind). Otherwise every lookup on that screen is `Unknown`, and the exporter says
  why rather than going quiet.

  The positive control is in the fixtures, not in a comment: `fixtures/lookups` and `fixtures/lookups-code` hold the
  same XAML byte for byte and differ only by one `.cs` file calling `MergedDictionaries.Add`. The first reports
  `NotFound` for the dangling key; the second reports `Unknown` for it.

  Two things came out of running it rather than reasoning about it:

  - `Cleaner.LoadDictionary` walked straight past a `Source` it could not resolve, keeping no record, so "this key is
    missing" could not be told apart from "we never loaded the dictionary that defines it".
  - Recording only the element's own attributes gave Cornea 61 controls and zero lookups — real apps put their
    brushes in styles. Including the style chain's setters and the custom template brings QuillNest to 1009.

  *簡單說：查找那一段補上了，四個入口全部有產出端；會擋版的 NotFound 只在證明得了環境完整時才寫。*
- **The screen exporter measures text.** `uiaoracle export-screen --text` writes the shared format's `text` section,
  which until now had no producer at all: XamlFit's reading half (`xamlfit screen`) had never read a real recording.
  Fed the new fixture, it answers `text-clipped` for text that was really cut, `text-overflows` for text wider than its
  box that was not cut, `unverified-fit` for a font it cannot cross-check, and `no-text-section` for the controls this
  exporter will not describe.

  Four findings from building it, each one a thing the obvious implementation gets wrong:

  - The `Cleaner` dropped every `*FontFamily` attribute — correct while accessible names were all this exporter wrote,
    wrong the moment widths matter. The fixture declares `Segoe UI`, `Consolas` and `NoSuchFontFamily`; all three
    loaded as this machine's system default. A family list is now carried through, and a declaration that cannot be
    (a path, a `pack://` uri) marks the whole screen unmeasurable rather than quietly becoming another font.
  - "Clipped" is read off the glyphs drawn, not inferred from the widths: this WPF has no `IsTextTrimmed`, and
    "wider than its box" is a different claim that the consumer has to make separately.
  - Available width is the intersection of every ancestor's box. The element's own width and the layout slot each
    get a different row of the fixture wrong.
  - `resolvedFontRuns` has to partition the string, so it is read from a second render with trimming off — a trimmed
    render draws an ellipsis, which is not a character of the string. The exporter's own schema check caught this.

  *簡單說：匯出端現在會量文字寬度，XamlFit 的畫面入口第一次有真資料可以讀。*
- The package page and SARIF link to https://cornhsu.com/xaml-audit/xamla11y.
- All seven shared samples from XamlAudit are now vendored and checked for drift, and a test asserts this
  tool's verdict for each of its three rules against `expectations.json`'s own columns. `pass.json`,
  `violation.json` and `missing.json` were missing before, which is to say the three samples that carry a
  real pass, a real violation and a real "not measured" for `recorded-missing-name` were the ones not being
  run. The table's answers match this tool on all seven; when upstream changes the table or a sample, the
  test goes red instead of the gap sitting there quietly.
- Add `xamla11y recording` for existing accessibility trees and keyboard traces. XamlA11y now has eighteen kinds of finding across the two entries.
  The three recording rules warn by default. Failed or incomplete capture returns exit 3 and cannot prune a baseline.
- `recording` accepts screen data from a producer that only measured part of a screen. A control without an accessibility
  or focus section is out of scope rather than a capture failure; a screen with no accessibility measurement at all is
  reported once and still returns exit 3, because nothing was judged.
- `scripts/verify-shared-format.sh` checks in CI that the vendored copies of XamlAudit's screen format are byte-identical
  to the upstream originals.
- The screen exporter no longer writes an empty `resourceLookups` for a control. An empty array claims the producer
  looked at that control's resource lookups and this run reached none; neither exporter observes lookups at all, so the
  section is now absent, which is what shared format 1.9 means by it. The committed demo recordings lost that field with
  nothing else changed, and a test holds them to it.

### Fixed
- **`mouse-only` 的訊息在「焦點進得去」的時候說了假話，而且 `ItemsControl` 與
  `HeaderedContentControl` 會被誤報成 fail。** 兩個都是 2026-12-15 拿真的 WPF 視窗
  第一次對照這條規則（`uiaoracle check-mouse`）當場抓到的。

  1. **訊息**：原本只有一句 `but the keyboard cannot reach it`。實測 23 個案例，其中
     **6 個焦點真的進得去**（Tab 停得在那裡）—— `Focusable="True"`（明寫或隱含樣式）、
     以及 `ContentControl`／`ItemsControl`／`HeaderedContentControl` 這三個**預設就在 tab 序裡**的。
     判定本身沒錯（規則早就跳掉所有自己有鍵盤處理的元素，所以報出來的那些確實沒有鍵盤路徑
     可以做同一件事），錯的是那句話。現在分兩種：進不去說 `cannot reach it`，
     進得去說 `can only focus it, not activate it`。
  2. **誤報**：「自己有鍵盤處理就跳過」那一道門原本只白名單了 `ContentControl`，所以
     `<ItemsControl MouseLeftButtonDown="D" KeyDown="K"/>` 照樣被報成 **fail**。
     ⚠ 這是**假紅燈**，也就是憲法唯一不容忍的那個方向。

  ⚠ 「哪些元素預設就進得了 tab 序」是**量**出來的，不是照型別階層推的（`Wpf.FocusableNonControls`）：
  `GroupBox`、`Label`、`StatusBarItem` 一樣是 `Control` 的子類別，Tab 卻進不去。

  修法建議裡那句更強的話 —— 「把 Border 設成 focusable 可以修好 Tab，但 Border 永遠不在
  UI Automation 樹裡」—— 同一輪**查證成立**：四種 Border（含設了 `AutomationProperties.Name`、
  含 `Focusable="True"`）在 UIA 樹裡都是 0。所以 `how` 一個字都沒改。
- **產出端（`prototype/UiaOracle`）不再對屬性元素形式的資源查找說「一次查找都沒走到」。**
  `<Button.Background><StaticResource ResourceKey="Foo"/></Button.Background>` 的鍵不在 attribute 裡，
  而產出端只讀 attribute，所以那個鍵整個漏掉。漏掉本身只是 gap（`KeyNeverObserved`）——
  **但一個控制項的所有資源引用都寫成屬性元素的時候，它拿到的是空陣列**，而空陣列在 XamlKeys
  是 `NoLookupReached`，意思是「這次執行這個控制項一次查找都沒走到」。那是一句斷言，而且是假的。
  語料實查找到真的有人這樣寫（`xamlbehaviors` 的 CheckBox，唯一的資源引用就是
  `<CheckBox.Style><StaticResource …/></CheckBox.Style>`）。

  現在那些鍵會以 `Unknown` 寫進紀錄。⚠ **刻意不解析成 Found／NotFound**：同樣的寫法在語料裡
  有五種意思（屬性查找、`Setter.Value`、`.Resources` 裡的別名、集合元素、動畫影格值），分錯的代價
  是捏造一筆 `NotFound` —— 而那是 XamlKeys 拿來擋版的狀態。`Unknown` 永遠不擋版，所以這條路
  沒有假紅燈。固定案例 `lookups` 與 `lookups-code` 各加四個控制項把正反兩面都釘住。

  語料的分佈（49 個公開專案、6088 個 XAML 檔）：真的是屬性查找的 4 筆 / 3 個專案，`Setter.Value`
  0 筆（4325 個裡），資源別名 2 筆，集合元素 4 筆，動畫影格值 4 筆。數字由新增的
  `scripts/corpus-markup-shape.mjs` 跑得出來，不是手數的。
- **`check-export` 的 `lookups` 這一關會對帳控制項清單了。** 它本來只走 `facts` 的每一行，所以
  固定案例的 XAML 多一個控制項、`facts` 忘了列，它就靜靜跳過 —— 而那個綠燈長得跟「全部對過了」
  一模一樣。`check-names` 早就有這個對帳，這裡補上。
- **`audit`／`walk`／`fix` 現在會拒收 `--screen`、`--expect-fingerprint`、`--expectations`。**
  `audit` 沒有旗標白名單，所以這三個旗標一加進 `Options`，`audit . --screen x` 就會默默
  忽略它、照常稽核專案 —— 輸出看起來完全正常，沒有人會發現那份畫面資料根本沒被讀。
  三個指令共用同一句指路（`Options.RecordingFlag`）：`fix` 原本的通用訊息說
  「belongs to 'xamla11y audit'」，對這三個是錯的，`audit` 也不收它們。

## [0.1.0] - 2026-11-25

First version.

- `xamla11y audit <root>`: fifteen kinds of finding in four groups — names of controls, inputs and lists (WCAG 4.1.2,
  1.1.1, 1.3.1, 2.5.3), items read as their type name and silent tab stops (4.1.2), controls that sound alike (2.4.6), names that differ from the visible text (2.5.3),
  visible focus (2.4.7), mouse-only elements (2.1.1), tab order (2.1.1), target size (2.5.8).
- Every finding names its WCAG 2.2 criteria with their level; `docs/standards.md` says why, when it is not a violation, how
  EN 301 549, Section 508 and Taiwan's rules differ, and what a person still has to check. `--standard` and `--level` choose
  WCAG 2.2, 2.1 or 2.0, EN 301 549 V3.2.1 or V4.1.1, or Section 508; HTML, JSON and SARIF carry the clause numbers.
- `--html`: one self-contained page with why, how to fix, what NVDA says (only where it was run), the clauses and the checks a
  person has to do. `docs/fixes.md`: before and after for
  every finding, linked from SARIF and HTML. `--lang zh-Hant` for the console, Markdown and HTML reports.
- Names follow what WPF does, measured with a UI Automation client on .NET Framework 4.8 and .NET 8–11 and
  checked against Axe-Windows and against what NVDA says: `Label.Target` gives no name, a ToolTip gives no name, text inside a panel
  gives no name, template text gives no name, `MaterialDesignThemes` 5.3's `HintAssist.Hint` does.
- Focus under MahApps.Metro 2.4, MaterialDesignThemes 5.3, HandyControl 3.5 and WPF-UI 4.3 was measured in
  real windows; other themes and versions are unknown unless `themeShowsFocus` vouches for them.
- Subclasses are followed through the project's own C# (`class ExtendedButton : Button`); `treatAs` declares the rest.
- `xamla11y fix`: connects the label, text or ToolTip that is already there, checks every change in memory first, writes only with `--write`.
  `xamla11y walk`: the Tab stops of one file in order, with the name and what NVDA reads, compared with real WPF windows and with NVDA.
- A `.csproj`, `.sln` or single `.xaml` in place of the folder; `--only`. `--prune-baseline` drops what is fixed and accepts nothing new.
- The reports say what was accepted with `xamla11y-ignore` and why, which of those comments are no longer needed, and how many controls are built in C# (not checked).
- JSON, SARIF, Markdown, MSBuild output, baseline without line numbers, resolution gate (exit 3), and a
  GitHub Action with the same inputs as XamlContrast, XamlKeys and XamlFit.

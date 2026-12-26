# XamlA11y 公開介面清單（2026-12-24 全面稽核）

這份是稽核用的清單：**從程式碼讀出來的**，不是從 README 抄的。每一列都寫了出處（檔案），之後的稽核階段拿它對文件、對測試、對另外三支工具。

- 基準：`main` 在 `c31c9ef`，**就是 `v0.6.0` 那個 commit**（`git diff v0.6.0..main` 是空的）。所以下面每一項都已經發佈，**沒有未發佈的改動**。
- 出貨的東西只有兩樣：NuGet 工具 `Cornhsu.XamlA11y`（`src/XamlA11y.Cli` ＋ `src/XamlA11y.Core`，`net10.0`，指令名 `xamla11y`），與 GitHub Action（`action.yml`）。
  `prototype/`、`scripts/` 不出貨，只在最後一節列出它們碰到的東西。

## 1. 指令與退出碼（`src/XamlA11y.Cli/Program.cs`）

退出碼契約寫在 `Program.cs` 開頭：0 通過、1 找到違規、2 用法／設定／輸入檔錯誤、3 結果不可信。

| 寫法 | 做什麼 | 會回的退出碼 | 出處 |
|---|---|---|---|
| （沒有參數） | 印用法 | **2** | `Program.Run` |
| `-h`、`--help`、`help` | 印用法 | 0 | `Program.Run` |
| `--version` | 印版本（`AssemblyInformationalVersion` 去掉 `+` 後面；讀不到是 `0.0.0-dev`） | 0 | `Program.Version` |
| `audit <資料夾｜.csproj｜.vbproj｜.sln｜.slnx｜.xaml｜.axaml> [旗標]` | 稽核 | 0／1／2／3 | `AuditCommand.cs` |
| `fix <同上> [--write] [--guess]` | 列出（`--write` 才寫）能自動補的名稱 | 0／2（**不會回 1 或 3**） | `FixCommand.cs` |
| `walk <file.xaml>` | 一個檔裡 Tab 依序停在哪、念什麼 | 0／2 | `WalkCommand.cs` |
| `recording <screen.json> <expected-fingerprint.json> <expectations.json> [旗標]` | 第二個入口：讀別人錄好的畫面資料 | 0／1／2／3 | `RecordingCommand.cs` |
| `--screen <f> --expect-fingerprint <f> --expectations <f> [旗標]` | 同上，四支共同的寫法（別名，不是改名） | 0／1／2／3 | `RecordingCommand.cs` |
| `rules [--lang en\|zh-Hant]`、`--rules [--lang …]` | 規則目錄與框架說明 | 0；其他參數一律 2 | `Usage.Rules` |
| 其他第一個字 | `unknown command`；那是個資料夾時多一句 `did you mean 'xamla11y audit <folder>'?` | 2 | `Program.Run` |

`audit`／`walk`／`recording`／`fix` 後面**任何位置**出現 `--help` 或 `-h`（包括 `--` 之後）都只印用法、回 0。

`.xaml`／`.axaml` 當目標時：根換成往上最近一個有 `.csproj`／`.vbproj` 的資料夾，那個檔自動加進 `--only`（`Target.Resolve`）。

## 2. 旗標（`src/XamlA11y.Cli/Options.cs`）

共用一個解析器。規則：`--` 之後的字一律是路徑；不以 `-` 開頭的字是根（只能一個，多的是 `unexpected extra argument`）；同一個旗標給兩次是錯（`--exclude`、`--only` 例外）；要值的旗標後面接 `--` 開頭的字或空字串都算沒給值。

| 旗標 | 值與驗證 | 預設 | audit | fix | walk | recording |
|---|---|---|:-:|:-:|:-:|:-:|
| `--json <file>` | 路徑 | — | ✓ | | | ✓ |
| `--sarif <file>` | 路徑 | — | ✓ | | | |
| `--md <file>` | 路徑 | — | ✓ | | | |
| `--html <file>` | 路徑 | — | ✓ | | | |
| `--msbuild` | 開關 | 關 | ✓ | | | |
| `--title <text>` | 任意文字（HTML 標題，也進 JSON 的 `project`） | 資料夾名（`src`、`app`… 帶上一層） | ✓ | | | |
| `--standard <id>` | `wcag22`、`wcag21`、`wcag20`、`en301549`、`en301549-v4`、`section508` | `wcag22` | ✓ | ✓ | ✓ | ✓ |
| `--level <A\|AA>` | 大小寫敏感 | `AA` | ✓ | ✓ | ✓ | ✓ |
| `--lang <en\|zh-Hant>` | 大小寫敏感 | `en` | ✓ | ✓ | ✓ | ✓ |
| `--config <file>` | 檔案要存在 | 根底下的 `xamla11y.config.json`（recording：畫面檔那個資料夾） | ✓ | ✓ | ✓ | ✓ |
| `--exclude <text>` | 可重複；`\` 換 `/`、`./` 去掉；比 `/` 開頭的相對路徑，不分大小寫的子字串 | — | ✓ | ✓ | ✓ | |
| `--only <file\|folder>` | 可重複；對不到任何 XAML 檔是 exit 2 | 全部 | ✓ | ✓ | （內部用） | |
| `--baseline <file>` | 檔案要存在 | — | ✓ | | | ✓ |
| `--write-baseline <file>` | 路徑 | — | ✓ | | | ✓ |
| `--prune-baseline` | 要有 `--baseline` | 關 | ✓ | | | ✓ |
| `--fail-on <fail\|warn>` | | `fail` | ✓ | | | ✓ |
| `--min-coverage <0-100>` | 不變文化數字、有限、0～100 | 60（設定檔的 `minCoverage` 次之） | ✓ | | | |
| `--write` | 開關 | 關 | | ✓ | | |
| `--guess` | 開關 | 關 | | ✓ | | |
| `--screen`、`--expect-fingerprint`、`--expectations <file>` | 三個要一起給，不能跟位置參數混用 | — | ✗（exit 2，`Options.RecordingFlag`） | ✗ | ✗ | ✓ |

白名單：`fix` 只收 `--write --guess --only --exclude --config --lang --standard --level`（其餘回 `belongs to 'xamla11y audit'`）；`walk` 只收 `--exclude --config --lang --standard --level`；`recording` 只收上表打勾的；`audit` 沒有白名單，靠 `--write`／`--guess`／三個紀錄旗標各自擋。

`audit` 自己的互斥（全部 exit 2）：`--baseline` 與 `--write-baseline`；`--write-baseline` 與任何報告旗標或 `--msbuild`；`--only` 與 `--write-baseline`／`--prune-baseline`。
`recording` 的互斥（exit 2）：`--write-baseline` 與 `--baseline`／`--json`；任一輸出路徑等於任一輸入檔（`an output path would overwrite a recording input`）。⚠ `audit` 寫這份文件時**沒有**這一道（見稽核回報）；0.7.0 補上了（`an output path would overwrite an audit input`）。

優先序：旗標 > 設定檔 > 內建預設（`Setup.Load`）。

## 3. 設定檔 `xamla11y.config.json`（`src/XamlA11y.Core/Analysis/A11yConfig.cs`）

允許註解與結尾逗號。不認得的欄位、型別不對、值不對一律 exit 2，訊息點名欄位。

| 欄位 | 型別與驗證 | 預設 |
|---|---|---|
| `$schema` | 字串，工具不看 | — |
| `schemaVersion` | 只能是 1；更大的說「upgrade xamla11y」 | — |
| `exclude` | 字串清單，不能空白 | — |
| `minCoverage` | 0～100 的有限數字 | 60 |
| `treatAs` | 物件：區域名 → **WPF** 已知型別（`Wpf.IsKnownType`），不能帶前綴 | — |
| `rules` | 物件：finding slug → `off`／`info`／`warn`／`fail`；寫成檢查名或分組名時提示改寫成各個 slug | `data/findings.json` 的 severity |
| `standard` | 同 `--standard` | `wcag22` |
| `level` | `A`、`AA` | `AA` |
| `language` | `en`、`zh-Hant` | `en` |
| `themeShowsFocus` | 布林 | `false` |

**沒有** `failOn`、`only`、`title` 這幾格（XamlContrast 的設定檔有 `failOn`）。

## 4. 輸出

### 主控台（`Report/ConsoleReport.cs`、`RecordingReport.Print`、`WalkReport.cs`）
跟著 `--lang`。stdout 是報告；不可信的原因、擋下的筆數、設定檔位置（`config: <path>`）、錯誤訊息走 stderr。訊息裡的使用者文字一律過 `Text.Safe`。

### `--json`（audit，`Report/JsonReport.cs`，`schemaVersion` 1，一律英文）
頂層：`schemaVersion`、`toolVersion`、`mode`（固定 `"audit"`）、`project`、`date`、`commit`（只有給了 `--html` 或 `--json` 才算；讀 `.git`，不執行 git）、`exitCode`、`summary`、`manualChecks`、`suppressed`、`findings`。
`summary`：`files`、`parseErrors`、`parseErrorFiles`、`foreignFiles[{dialect,files}]`、`namesOnlyFiles`、`avaloniaNamesFiles`、`mauiNamesFiles`、`candidates`、`judged`、`blocked`、`notJudged`、`suppressed`、`resolution`（一位小數）、`resolutionJudged`、`resolutionUnknown`、`checks[{check,title,off,candidates,files,pass,findings,suppressed,blocked,notJudged,resolution,blockedReasons,notJudgedReasons}]`、`unknownControls`、`externalThemes`、`excludedFiles`、`unreadableFolders`、`invalidIgnores`、`unusedIgnores`、`builtInCode{controls,mouseHandlers}`、`groups`、`counts`（只有 15 種靜態 finding）、`severities{fail,warn,info}`、`inBaseline`、`reportedAfterBaseline`、`standard`、`level`、`wcagVersion`、`scope`。
每筆 `findings`：`kind`、`group`、`check`、`severity`、`wcag`、`wcagLevels`、`clauses`、`site`、`file`（根相對、正斜線）、`line`、`element`、`identity`、`message`、`help`、`helpUri`、`nvda`。

### `--json`（recording，`Report/RecordingReport.cs`，`schemaVersion` 1，camelCase）
`schemaVersion`、`toolVersion`、`exitCode`、`scenario`、`fingerprint`、`standard`、`level`、`untrusted`（英文原因或省略）、`summary{judged,resolutionDenominator,captureFailed,blocked,notJudged,groups,counts}`（`blocked`、`notJudged` **寫死 0**：紀錄入口的第三種狀態是 `captureFailed`）、`decisions[{check,verdict,stage,kind,severity,known,message,evidence,wcag,clauses,helpUri}]`。沒有 `mode` 欄位。

### `--sarif`（`Report/SarifReport.cs`）
SARIF 2.1.0。`tool.driver`：`name` `XamlA11y`、`informationUri`、`version`、`rules`（15 種靜態 finding，含 `helpUri`、`defaultConfiguration.level`、`properties.tags`、`properties.clauses`）。結果只輸出 warn 以上（info 不進）；等級 fail→`error`、warn→`warning`；`uri` 逐段編碼；`partialFingerprints["xamla11yKey/v1"]` 是 baseline 鍵；訊息裡的方括號與反斜線跳脫。

### `--md`（`Report/MarkdownReport.cs`）
第一行 `## XamlA11y — accessibility audit`（中文 `## XamlA11y 無障礙稽核`），CI 的 `action` job 釘著英文這一行。

### `--html`（`Report/HtmlReport.cs`）
單一頁、不帶腳本與外部檔；標題是 `--title` 或資料夾名。

### `--msbuild`（`Report/MsBuildReport.cs`，印在 stdout）
`<完整路徑>(<行>,1): error XA0001: <slug>: <訊息>`（到 `--fail-on`）、`warning XA0002:`（warn 以上但不擋），exit 3 時多一行 `XamlA11y : error XA0003: the result can't be trusted (exit 3) — see the messages above`。info 不印。

### baseline 檔（`Report/Baseline.cs`）
`{ "keyVersion": 1, "generatedOn": "yyyy-MM-dd", "known": [鍵…] }`。鍵不含行號、語言、標準。`keyVersion` 比 1 大說「太新」；多的欄位是錯。`--prune-baseline` 只拿掉、不加；不可信或一筆都對不上時不動檔案。
audit 直接覆寫輸出檔；recording 先寫同資料夾的 `.xamla11y-<guid>.tmp` 再換名。兩邊都不替使用者建資料夾。

## 5. 壓抑註解

`<!-- xamla11y-ignore: <理由> -->` 放在元素前面；中間可以隔其他註解，不能隔元素、文字或註解掉的元素；沒有理由、擋在文字前、沒有東西可壓的都會在報告裡說出來（`invalidIgnores`、`unusedIgnores`）。

## 6. 規則與檢查（`data/findings.json`，內嵌成 `XamlA11y.Core.findings.json`）

18 種 finding（15 種靜態 ＋ 3 種只在紀錄入口），四組 `names`／`keyboard`／`focus`／`size`：

| slug | 預設 | 組 | 檢查 |
|---|---|---|---|
| `missing-name`、`text-not-in-name`、`meaningless-name` | fail | names | `control-names` |
| `input-no-name` | fail | names | `input-names` |
| `list-no-name`、`widget-no-name` | warn | names | `list-names` |
| `item-type-name` | warn | names | `item-names` |
| `silent-tab-stop` | warn | names | `silent-stops` |
| `name-differs` | warn | names | `visible-text` |
| `recorded-missing-name`（紀錄） | warn | names | `recorded-names` |
| `symbol-name` | info | names | `control-names` |
| `same-name` | info | names | `same-names` |
| `mouse-only` | fail | keyboard | `mouse` |
| `not-in-tab-order` | warn | keyboard | `tab-order` |
| `task-node-unreachable`（紀錄） | warn | keyboard | `task-reachability` |
| `dialog-focus-not-restored`（紀錄） | warn | keyboard | `dialog-focus` |
| `focus-not-visible` | fail | focus | `focus` |
| `small-target` | warn | size | `target-size` |

可解析率只算 `gate` 的四項檢查：`control-names`、`input-names`、`mouse`、`focus`。

框架（`rules` 的 frameworks 段落與 `Report/Trust.cs`）：WPF 全部；WinUI／UWP、Avalonia、.NET MAUI 十一組都跑（`WinUiRules.Ran`、`AvaloniaRules.Ran`、`MauiRules.Ran`），但 Avalonia 只有套 FluentTheme、SimpleTheme、SemiTheme、FluentAvaloniaTheme、SukiTheme 的檔、MAUI 只有專案檔目標框架寫了 `-windows` 的檔算進「分析得到的」那一份；Xamarin.Forms 只點名不稽核。

## 7. exit 3 的條件（`Report/Trust.cs`）

靜態入口，照順序：
1. 一個 `.xaml`／`.axaml` 都沒有。
2. 分析得到的檔不到全部 XAML 的 10%（`MinAnalysedShare`，刻意不給旗標）。
3. 每一個都讀不懂。
4. 讀不懂的比例超過 `--min-coverage` 容許的。
5. 每一種都關掉了。
6. 沒有互動元件（候選 0）。
7. `--min-coverage` > 0、一處都沒判定（`Judged == 0`），而且有卡住的（`Blocked > 0`；全部都是「不判」的話落到下一條）。
8. 可解析率低於 `--min-coverage`。

紀錄入口：有採集失敗，或一處都沒判定。`--write-baseline` 在不可信時不寫檔，兩個入口都印 `baseline not written`、回 3（recording 0.7.0 起才印這一句）。

## 8. 讀的檔、寫的檔、環境變數

讀（全部從根往下，跳過 `.` 開頭、`bin`、`obj`、`node_modules`、含 `.nupkg` 的 `packages` 資料夾、所有符號連結）：
- `*.xaml`、`*.axaml`；同名的 `.xaml.cs`／`.xaml.vb`（code-behind）；所有 `*.cs`（2 MB 以上跳過，`.vb` 的類別繼承不跟）。
- `*.resw`（WinUI 的 `x:Uid`），歸屬看往上最近的 `.csproj`／`.vbproj`／`.vcxproj`。
- `*.csproj`、`*.vbproj`、`*.props`、`*.targets`、`packages.config`（套件版本）；**根往上每一層資料夾**的 `Directory.Packages.props`、`Directory.Build.props`。
- MAUI 檔往上最近的專案檔的 `TargetFramework(s)`。
- `xamla11y.config.json`（或 `--config`）、`--baseline`。兩個都最多 1 MiB（`audit --baseline` 的上限 2026-12-26 才加；紀錄入口的 baseline 是 8 MiB）。明寫的 `--config`／`--baseline` 自己或上層資料夾是連結、而連結落在掃描根、目前目錄或 git checkout 裡 → exit 2（2026-12-26 起；以前照跟）。
- `.git`（根與它的每一層上層：`HEAD`、`commondir`、loose ref、`packed-refs` 小於 20 MB；網路路徑與連結不碰）—— 只在要寫 `--json`／`--html` 時。
- recording：三個輸入檔每個最多 8 MiB。

寫：`--json`、`--sarif`、`--md`、`--html`、`--write-baseline`、`--prune-baseline` 時的 `--baseline`、`fix --write` 改的 XAML 檔（只插屬性，其他位元組不動）。

環境變數：**出貨的程式碼一個都不讀**（`src/` 裡沒有 `GetEnvironmentVariable`）。

## 9. GitHub Action（`action.yml`，composite）

輸入（全部 `required: false`）：

| input | 預設 | 驗證（`Validate inputs`，壞值 exit 2，訊息不印值） |
|---|---|---|
| `root` | `.` | 不能有換行；不能以 `-` 開頭；之後以 `-- "$XA_ROOT"` 傳 |
| `working-directory` | `.` | 不能有換行 |
| `version` | `''`（跟這一版 Action 一起發的那一版工具，寫死在 `action.yml`；0.7.0 起，不是 NuGet 上最新的） | 不能有換行 |
| `config` | `''` | 不能有換行；不能以 `-` 開頭 |
| `baseline` | `''` | 不能有換行；不能以 `-` 開頭 |
| `fail-on` | `''` | `''`、`fail`、`warn`（大小寫敏感） |
| `min-coverage` | `''` | `^([0-9]+(\.[0-9]+)?)?$`，範圍交給 CLI |
| `comment` | `'true'` | `true`／`false` |
| `upload-report` | `'true'` | `true`／`false` |
| `sarif` | `'false'` | `true`／`false` |
| `artifact-name` | `'xamla11y-report'` | `[A-Za-z0-9._-]{1,100}`，不以 `-` 開頭、不全是點 |

**沒有 `outputs:`。** 沒有 `standard`、`level`、`lang`、`exclude`、`only`、`title`、`msbuild` 這幾種輸入（要用就寫進設定檔；`--lang` 只能靠設定檔的 `language`）。

步驟：
1. `Validate inputs`：先刪掉 `$RUNNER_TEMP` 裡上一次留下的四份報告。
2. `Setup .NET`：`actions/setup-dotnet@0f4a354…`（v6.1.0），`10.0.x`。
3. `Install XamlA11y`：`dotnet tool install --tool-path "$RUNNER_TEMP/xamla11y-tool"`，有 `version` 就 `--version`，寫進 `GITHUB_PATH`。
4. `Run audit`：`xamla11y audit --json … --md … --html … [--sarif …] [--config] [--baseline] [--fail-on] [--min-coverage] -- <root>`，輸出包在隨機 token 的 `::stop-commands::` 裡；退出碼寫進 `steps.audit.outputs.exit`（只在這個 Action 內部用）。
5. `Comment report on PR`：只在 `pull_request` 事件且 `comment == 'true'`；`continue-on-error`；以 `<!-- <artifact-name> -->` 找 `github-actions[bot]` 自己的留言更新；超過 60000 位元組截在整行上。
6. `Annotate findings`（`always()`）：`fail`→`::error`、`warn`→`::warning`、其餘→`::notice`，訊息與屬性照 GitHub 規格跳脫。
7. `Make SARIF paths repo-relative`、`Upload SARIF`（`github/codeql-action/upload-sarif@915412f…` v4.39.5，`continue-on-error`；`category` 只在 `artifact-name` 不是預設時給）。
8. `Upload report`（`actions/upload-artifact@cf430e0…` v7.0.2，`if-no-files-found: ignore`）：JSON、Markdown、HTML。
9. `Enforce gate`：`exit "$XA_EXIT"`。

Action 讀的環境：`RUNNER_TEMP`、`GITHUB_OUTPUT`、`GITHUB_PATH`、`GITHUB_WORKSPACE`、`GITHUB_REPOSITORY`、`github.token`（`GH_TOKEN`）、`github.event.pull_request.number`、`github.event_name`。
產物檔名：`$RUNNER_TEMP/xamla11y-report.{json,md,html}`、`$RUNNER_TEMP/xamla11y.sarif`、`$RUNNER_TEMP/xamla11y-comment.md`、`$RUNNER_TEMP/xamla11y.repo.sarif`（暫存）。

## 10. 共用格式與四件套

- `schemas/screen.schema.json`：XamlAudit 的逐位元組副本，內嵌成 `XamlA11y.Core.screen.schema.json`；`schemas/scenario.schema.json` 與 `samples/shared-screens/` 也是副本。`scripts/verify-shared-format.sh`（CI 的 build job）比對。
- XamlAudit 的 `action.yml` 釘 `HSU-YU-MING/cornhsu-xamla11y@c31c9efa5d11147e6b7c6233ee69b31d22db7318 # v0.6.0`、`version: 0.6.0`，傳 `root`、`working-directory`、`fail-on`、`baseline`（來自 `a11y-baseline`）、`comment: 'false'`、`upload-report`、`sarif`、`artifact-name`；**不傳** `config` 與 `min-coverage`。
- `ActionContractTests.Shared`：十個跟另外三支共用的輸入名（`config` 除外，XamlContrast 沒有）。

## 11. 不出貨、但這個 repo 有的

- `prototype/UiaOracle`、`WinUiOracle`、`AvaloniaOracle`、`AvaloniaMacBridge`、`AvaloniaWinBridge`、`AvaloniaLinuxBridge`、`MauiOracle`、`MacOracle`：真的開視窗或讀真的無障礙樹的量測工具（會開視窗、搶焦點、出聲，**這次稽核一個都沒跑**）。它們讀的環境變數：`ORACLE_VERBOSE`、`ORACLE_DUMP`、`ORACLE_TOUCH`、`WINUIORACLE_GRIDHITS`、`WINUIORACLE_DUMP`、`AVALONIA_ORACLE_THEME`、`AVALONIA_ORACLE_DUMP`、`MAUIORACLE_MEASURE`、`MAUIORACLE_SHELL`、`MAUIORACLE_SHELLMENU`、`MAUIORACLE_GRIDHITS`、`MAUIORACLE_DUMP`、`MACPROBE_OUT`。
- `scripts/`：`verify-demo.sh`、`verify-shared-format.sh`、`verify-readme-sample.sh`、`verify-readme-facts.sh`、`release-notes.sh`（CI 跑）；`corpus-*.sh`／`corpus-*.mjs`、`docs-corpus.mjs`（要網路與語料，CI 跑不了）；`mutate.mjs`、`readme-sample.mjs`、`make-icon.py`。

## 12. 跟 v0.6.0 比

`git diff v0.6.0..main` 是空的：**沒有未發佈的介面改動**。

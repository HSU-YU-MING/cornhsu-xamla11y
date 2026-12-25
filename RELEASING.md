# Releasing

**推 tag 就是發版動作。** 其餘由 GitHub Actions 完成（`release.yml`，NuGet Trusted Publishing，沒有長效金鑰）。

**三個 job，權限各自最小**（2026-12-25 拆）：`build`（只讀 repo：核對 CHANGELOG、建置、測試、守門、打包，把套件與 Release 內容上傳成 artifact）→ `publish`（只有它拿得到 OIDC；不 checkout、不建置，只下載那一包推上 nuget.org）→ `github-release`（只有它能寫 repo；一樣只下載那一包）。跑 repo 程式碼與測試的那一段拿不到任何發版憑證。

**乾跑**：Actions → release → Run workflow（`workflow_dispatch`）。只跑 `build`，版號用 CHANGELOG 最新的已發佈版本，產物在那次 run 的 artifact 裡，**什麼都不會發佈**。改了 `release.yml` 之後先乾跑一次再推 tag。

## 版本規則：tag 是唯一真相源

`release.yml` 從 tag 導出版本號再用 `-p:Version=` 覆寫；`src/XamlA11y.Cli/XamlA11y.Cli.csproj` 固定寫 `0.0.0-dev`。
不要改成真的版本號（會跟 tag 漂開），也不要整格刪掉（退回 MSBuild 的 1.0.0）。`ActionContractTests` 守著。

0.x 期間沒有移動式的 major tag；README 教使用者釘確切版本。介面還沒凍結，但改變判定語意照樣升 minor 並在 CHANGELOG 寫 **Upgrading**。

## 每次發布前（CI 不會擋的那些）

- [ ] `CHANGELOG.md` 的版本段落寫完整，日期填好
- [ ] `bash scripts/verify-readme-facts.sh --update`（README 的 Action 範例釘新版；CI 也會擋不一致）
- [ ] 動過 console 輸出：`bash scripts/verify-readme-sample.sh --update`
- [ ] 動過規則：`uiaoracle check`、`check-corpus` 都 0 WRONG（Windows 本機；CI 跑不了），`record` 重錄
- [ ] 動過規則：語料**先比對再重貼**，兩張表都要（順序不能反 —— 先重貼就沒有東西可以比了）：
  ```bash
  bash scripts/corpus-fetch.sh && bash scripts/corpus-run.sh <輸出目錄>
  node scripts/corpus-freeze.mjs <輸出目錄>            # docs/corpus.tsv 的 55 列數字，漂移 exit 1
  node scripts/docs-corpus.mjs <輸出目錄>              # docs/verification.md、驗證.md 的 33 列，不一致 exit 1
  ```
  漂移都看過、確定是這一版該有的之後，兩支各跑一次 `--update` 重貼。
  ⚠ **CI 跑不了這一段**（要 55 個 clone 跟網路），所以它只能擋在這裡 ——
  漏跑不會有任何紅燈，只會讓版控裡的數字停在舊的。
  ⚠ `docs-corpus.mjs` 要 `XAMLA11Y_APPS` 指到作者的三個 App：讀不到那三份報告的時候它**直接丟例外**（不是印漂移），別把堆疊當成判定結果。
- [ ] 佈景套件升版：重跑 `uiaoracle themes`、`focus-themes`，改 `data/known-controls.json` 的版本與 `THIRD-PARTY-NOTICES.md`

## 發版步驟

```bash
git tag v0.1.0
git push origin v0.1.0
```

## 首次發佈的一次性設定

1. GitHub 建 `HSU-YU-MING/cornhsu-xamla11y`（`Directory.Build.props` 的 `RepositoryUrl` 指這裡），推 main，等 CI 綠
2. nuget.org → Trusted Publishing 建一條政策：Package Owner `Cornhsu`、Repository Owner `HSU-YU-MING`、Workflow File `release.yml`、
   Environment 留空、Scope 的 glob `Cornhsu.XamlA11y*` 含「發布新套件」。**政策綁 repo + workflow，不能沿用別支的**
3. GitHub 建 issue 標籤 `false-alarm`、`missed`（issue 表單會用到，不要刪）
4. 新套件 ID 第一次上架約 5～6 分鐘才進安裝索引，別誤判成失敗

## 本機乾跑

```bash
v=0.0.0-local.$(date +%s)
dotnet pack src/XamlA11y.Cli/XamlA11y.Cli.csproj -c Release -o ./artifacts -p:Version=$v
dotnet tool install --tool-path ./artifacts/tool --add-source ./artifacts Cornhsu.XamlA11y --version $v
./artifacts/tool/xamla11y --version
```

一定要 `--version`（不指定會裝到 nuget.org 的正式版）、每次用唯一版本號（同號會拿快取）、用 `--tool-path` 不用 `--global`。

## 發完之後

四合一換新版（`XamlAudit` 的 `bash scripts/bump.sh XamlA11y <這一版>`；四件套的版本只寫在那裡）；GitHub Release 由 `release.yml` 從 CHANGELOG 建；
維護者自己在 repo 外面記的版本表與作品集頁面也要跟著改（不在這個 repo 裡，這裡不列路徑）。

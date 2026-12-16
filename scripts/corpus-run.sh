#!/usr/bin/env bash
# 語料重跑：公開專案（corpus-fetch.sh 抓的 ~/.xamla11y-corpus，commit 釘在 docs/corpus.tsv）與作者的 App。
#
#   scripts/corpus-run.sh <輸出目錄> [名稱…]
#
# 印一張表（Markdown）：每個專案的候選、可解析率、每一種 finding 的筆數。完整 JSON 在輸出目錄。
# 改規則前後各跑一次，用 scripts/corpus-diff.mjs 看哪些 finding 變了。
set -euo pipefail
OUT=$1; shift
HERE=$(cd "$(dirname "$0")/.." && pwd)
CORPUS=${XAMLA11Y_CORPUS:-$HOME/.xamla11y-corpus}
APPS=${XAMLA11Y_APPS:-}
EXE="$HERE/src/XamlA11y.Cli/bin/Release/net10.0/xamla11y"
[ -x "$EXE" ] || EXE="$EXE.exe"
mkdir -p "$OUT"
for dir in "$CORPUS"/*/ ${APPS:+"$APPS"/*/}; do
  name=$(basename "$dir")
  if [ $# -gt 0 ] && ! printf '%s\n' "$@" | grep -qx "$name"; then continue; fi
  # 先清掉上一輪的產出。這一輪對這個專案沒跑成功（當掉、退出碼 2）的話報告根本寫不出來，
  # 舊的 .json 留著就會被 corpus-diff 當成這一輪量到的，然後印「沒有差異」—— 假綠燈。
  # 清掉之後它會從輸出目錄消失，而那是 corpus-diff 的「gone project」在接的。
  rm -f "$OUT/$name.json" "$OUT/$name.txt"
  # 退出碼是判定結果，不是腳本失敗 —— 照跑完，比對交給 corpus-diff（它從報告的 exitCode 讀）。
  "$EXE" audit "$dir" --json "$OUT/$name.json" --min-coverage 0 > "$OUT/$name.txt" 2>&1 || true
done
node "$HERE/scripts/corpus-table.mjs" "$OUT"

#!/usr/bin/env bash
# 抓公開 WPF 專案（docs/corpus.tsv，commit 釘死）：只要 XAML、C#、專案檔，sparse + partial clone。
#
#   scripts/corpus-fetch.sh [名稱…]
#
# 放在 ~/.xamla11y-corpus（或 XAMLA11Y_CORPUS）。已經在那個 commit 的不重抓。
# ⚠ 只是讀文字：不建置、不執行裡面的任何東西。
set -uo pipefail
HERE=$(cd "$(dirname "$0")/.." && pwd)
CORPUS=${XAMLA11Y_CORPUS:-$HOME/.xamla11y-corpus}
mkdir -p "$CORPUS"

# 要抓哪些檔。⚠ **必須跟 src/XamlA11y.Core/Xaml/XamlFiles.cs 的 XamlExtensions 同步**
#   （現在是 .xaml 與 .axaml，坑 93 起兩種都掃）。改那邊就要改這裡，而且改完要**重跑一次
#   完整語料確認差異真的出現**。
# ⚠ 一定要用陣列，不能用字串。字串展開（$PATTERNS 不加引號）在 bash 裡只做斷詞、**不做去引號**，
#   所以 git 會收到字面帶單引號的 '/**/*.xaml' —— 一個檔都配不到，然後整個語料靜靜地變空。
#   而那正好是這整段要防的毛病。（2026-12-16 第一版真的寫成字串，實測印出帶引號的 token 才發現。）
# ⚠ *.resw：WinUI 的 x:Uid 從這裡帶名稱進來（第十一輪）。少了它，WinUiNameRule 會照實說「沒有 .resw」，
#   而語料上的 691 處就停在 Blocked —— 不會紅，只會讓那條路看起來沒人走過。
# ⚠ *.vcxproj：.resw 歸哪個專案是看往上最近的專案檔（Resw.cs）。C++ 的 WinUI 專案（powertoys 的 PowerRenameUILib）
#   少了它就找不到主人。
PATTERNS=('/**/*.xaml' '/**/*.axaml' '/**/*.resw' '/**/*.cs' '/**/*.vb' '/**/*.csproj' '/**/*.vbproj' '/**/*.vcxproj' '/**/*.props' '/**/*.targets' '/**/packages.config')
tail -n +2 "$HERE/docs/corpus.tsv" | tr -d '\r' | while IFS=$'\t' read -r name repo commit _; do
  if [ $# -gt 0 ] && ! printf '%s\n' "$@" | grep -qx "$name"; then continue; fi
  dir="$CORPUS/$name"
  mkdir -p "$dir"
  if [ ! -d "$dir/.git" ]; then
    git -C "$dir" init -q
    git -C "$dir" remote add origin "https://github.com/$repo"
    git -C "$dir" config extensions.partialClone origin
    git -C "$dir" config remote.origin.partialclonefilter blob:none
  fi
  # ⚠ 這一行每次都重設，而且刻意擺在「已經在這個 commit 就跳過」的**前面**。
  #   兩件事都是 XamlContrast 1.13 真的踩出來的（它的 CLAUDE.md 有整節）：
  #   1. 擺在上面那個 init 守衛裡面 → 既有的 clone 永遠停在舊樣式。於是新加的副檔名
  #      在這台機器上「掃 0 個檔然後綠」—— 一個無法重現的綠燈。
  #   2. 樣式必須跟 XamlFiles.XamlExtensions 同步。少了 *.axaml 的時候，一個真正的
  #      Avalonia 專案 clone 下來是空的，而語料會對一個它根本看不到的改動回報「逐筆一致」。
  #      **語料回綠不是結論，差異出現才是證據。**
  #   git sparse-checkout set 自己會重新套用到工作區，所以改了樣式再跑一次就會補齊。
  git -C "$dir" sparse-checkout set --no-cone "${PATTERNS[@]}"
  if [ "$(git -C "$dir" rev-parse HEAD 2>/dev/null)" = "$commit" ]; then echo "have $name"; continue; fi
  for try in 1 2 3; do
    git -C "$dir" fetch -q --depth 1 --filter=blob:none origin "$commit" 2>/dev/null &&
      git -C "$dir" -c core.longpaths=true -c advice.detachedHead=false checkout -q "$commit" 2>/dev/null && { echo "ok   $name"; break; }
    [ "$try" = 3 ] && echo "FAIL $name"
    sleep 5
  done
done

#!/usr/bin/env bash
# 用法（repo 根目錄，Ubuntu 24.04）：bash prototype/AvaloniaLinuxBridge/run.sh <輸出資料夾>
# 要先裝：xvfb at-spi2-core python3-gi gir1.2-atspi-2.0（GitHub 的 ubuntu-24.04 機器 apt 裝得到）與 .NET 10 SDK。
# 開虛擬螢幕 → 開一個新的 D-Bus session → 開無障礙匯流排、把 org.a11y.Status 的 IsEnabled 打開
# （Avalonia 的 AT-SPI 看到它才啟動）→ macprobe 開真視窗 → atspi.py 讀 → 關窗。
set -euo pipefail
OUT="$(mkdir -p "${1:?usage: run.sh <out-dir>}" && cd "$1" && pwd)"
HERE="$(cd "$(dirname "$0")" && pwd)"
if [ -z "${XAMLA11Y_INNER:-}" ]; then
  export AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
  dotnet build -c Release "$HERE/../AvaloniaMacBridge" | tail -n 3
  Xvfb :99 -screen 0 1600x1000x24 >/dev/null 2>&1 &
  XVFB=$!
  trap 'kill $XVFB 2>/dev/null || true' EXIT
  export DISPLAY=:99 XAMLA11Y_INNER=1
  sleep 1
  dbus-run-session -- bash "$0" "$OUT"
  exit $?
fi
LAUNCHER=
for c in /usr/libexec/at-spi-bus-launcher /usr/lib/at-spi2-core/at-spi-bus-launcher; do [ -x "$c" ] && LAUNCHER=$c && break; done
[ -n "$LAUNCHER" ] || { echo "at-spi-bus-launcher not found (apt install at-spi2-core)" >&2; exit 2; }
"$LAUNCHER" --launch-immediately >/dev/null 2>&1 &
for _ in $(seq 1 20); do gdbus introspect --session --dest org.a11y.Bus --object-path /org/a11y/bus >/dev/null 2>&1 && break; sleep 0.5; done
gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus \
  --method org.freedesktop.DBus.Properties.Set org.a11y.Status IsEnabled '<true>' >/dev/null
echo "a11y IsEnabled: $(gdbus call --session --dest org.a11y.Bus --object-path /org/a11y/bus --method org.freedesktop.DBus.Properties.Get org.a11y.Status IsEnabled)"
MACPROBE_OUT="$OUT/peers.txt" "$HERE/../AvaloniaMacBridge/bin/Release/net10.0/macprobe" > "$OUT/probe.log" 2>&1 &
for _ in $(seq 1 120); do [ -f "$OUT/peers.txt.ready" ] && break; sleep 0.5; done
PID=$(cat "$OUT/peers.txt.ready")
echo "macprobe pid $PID"
sleep 3
python3 "$HERE/atspi.py" "$PID" "$OUT/atspi.txt" || echo "atspi.py exit $?"
touch "$OUT/peers.txt.quit"
sleep 2

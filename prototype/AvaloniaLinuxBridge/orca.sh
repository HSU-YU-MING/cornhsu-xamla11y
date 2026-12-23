#!/usr/bin/env bash
# Usage (repo root, Ubuntu 24.04): bash prototype/AvaloniaLinuxBridge/orca.sh <out-dir>
# Needs: xvfb at-spi2-core python3-gi gir1.2-atspi-2.0 orca speech-dispatcher xdotool openbox, and the .NET 10 SDK.
# Same setup as run.sh (virtual screen, new D-Bus session, accessibility bus with IsEnabled on), plus a window
# manager (so the probe window becomes the active one) and Orca with its debug log; orca-walk.py presses Tab
# and reads what Orca spoke from that log.
set -euo pipefail
OUT="$(mkdir -p "${1:?usage: orca.sh <out-dir>}" && cd "$1" && pwd)"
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
openbox >/dev/null 2>&1 &
sleep 1
orca --replace -d braille -d braille-monitor --debug-file="$OUT/orca-debug.log" > "$OUT/orca.log" 2>&1 &
ORCA=$!
sleep 8
echo "orca running: $(kill -0 $ORCA 2>/dev/null && echo yes || echo no)"
MACPROBE_OUT="$OUT/peers.txt" "$HERE/../AvaloniaMacBridge/bin/Release/net10.0/macprobe" > "$OUT/probe.log" 2>&1 &
for _ in $(seq 1 120); do [ -f "$OUT/peers.txt.ready" ] && break; sleep 0.5; done
PID=$(cat "$OUT/peers.txt.ready")
echo "macprobe pid $PID"
sleep 3
python3 "$HERE/atspi-events.py" "$OUT/events.txt" &
EV=$!
sleep 2
python3 "$HERE/orca-walk.py" "$PID" "$OUT/orca-debug.log" "$OUT/orca.json" || echo "orca-walk.py exit $?"
touch "$OUT/peers.txt.quit"
kill $ORCA 2>/dev/null || true
kill $EV 2>/dev/null || true
sleep 2

#!/usr/bin/env python3
# Usage: python3 orca-walk.py <pid> <orca debug log> <out.json>
# Tab through the macprobe window (149 probes) while Orca runs, and record at each stop which probe has focus
# (asked from AT-SPI: the focused element and its nearest ancestor whose AccessibleId starts with P_) and what Orca
# said since the previous key press (the SPEECH OUTPUT lines of Orca's debug log). Same shape as
# prototype/AvaloniaWinBridge/facts/avalonia-nvda-en.json. Keys go through xdotool to the probe window only.
import json
import re
import subprocess
import sys
import time

import gi
gi.require_version("Atspi", "2.0")
from gi.repository import Atspi

pid, log_path, out = int(sys.argv[1]), sys.argv[2], sys.argv[3]
SPEECH = re.compile(r"SPEECH OUTPUT: '(.*)'")


def safe(f, default=None):
    try:
        return f()
    except Exception:
        return default


def app_of(pid):
    desk = Atspi.get_desktop(0)
    for i in range(desk.get_child_count()):
        a = safe(lambda: desk.get_child_at_index(i))
        if a is not None and safe(lambda: a.get_process_id()) == pid:
            return a
    return None


def find_focused(node, depth=0):
    if node is None or depth > 40:
        return None
    states = safe(lambda: node.get_state_set())
    if states is not None and states.contains(Atspi.StateType.FOCUSED):
        return node
    for i in range(safe(lambda: node.get_child_count(), 0) or 0):
        hit = find_focused(safe(lambda: node.get_child_at_index(i)), depth + 1)
        if hit is not None:
            return hit
    return None


def focus(app):
    f = find_focused(app)
    if f is None:
        return None
    own = safe(lambda: f.get_accessible_id()) or "-"
    probe = "-"
    e = f
    while e is not None:
        aid = safe(lambda: e.get_accessible_id()) or ""
        if aid.startswith("P_"):
            probe = aid
            break
        e = safe(lambda: e.get_parent())
    return {"probe": probe, "own": own, "role": safe(lambda: f.get_role_name()) or "-", "name": safe(lambda: f.get_name()) or ""}


def log_size():
    try:
        with open(log_path, "rb") as fh:
            fh.seek(0, 2)
            return fh.tell()
    except OSError:
        return 0


def spoken_since(pos):
    with open(log_path, "rb") as fh:
        fh.seek(pos)
        text = fh.read().decode("utf-8", "replace")
    return [m.group(1) for m in SPEECH.finditer(text)]


app = None
for _ in range(40):
    app = app_of(pid)
    if app is not None:
        break
    time.sleep(0.5)
if app is None:
    print("probe app not on the AT-SPI bus", file=sys.stderr)
    sys.exit(3)

wins = subprocess.run(["xdotool", "search", "--pid", str(pid)], capture_output=True, text=True).stdout.split()
if not wins:
    print("no X window for the probe", file=sys.stderr)
    sys.exit(3)
def dump_states(tag):
    for i in range(app.get_child_count()):
        c = safe(lambda: app.get_child_at_index(i))
        if c is None:
            continue
        st = safe(lambda: c.get_state_set())
        names = [s.value_nick for s in (st.get_states() if st else [])]
        print(f"DIAG {tag}: child {i} role={safe(lambda: c.get_role_name())} name={safe(lambda: c.get_name())} states={names}", file=sys.stderr)


dump_states("before-activate")
for w in wins:
    subprocess.run(["xdotool", "windowfocus", "--sync", w], capture_output=True)
time.sleep(2)
dump_states("after-activate")
print("DIAG active window (xdotool): " + subprocess.run(["xdotool", "getactivewindow", "getwindowpid"], capture_output=True, text=True).stdout.strip(), file=sys.stderr)

stops, first, last, repeat = [], None, "", 0
for _ in range(400):
    pos = log_size()
    subprocess.run(["xdotool", "key", "Tab"], check=True)
    time.sleep(1.5)
    f = focus(app)
    if f is None:
        print(f"no focused element after {len(stops)} stop(s); stopped", file=sys.stderr)
        break
    said = " | ".join(spoken_since(pos))
    key = f"{f['probe']}|{f['own']}|{f['name']}"
    if key == first and len(stops) > 5:
        break
    repeat = repeat + 1 if key == last else 0
    last = key
    if repeat >= 3:
        break
    first = first or key
    stops.append({"probe": f["probe"], "own": f["own"], "role": f["role"], "name": f["name"], "said": said})

with open(out, "w", encoding="utf-8", newline="\n") as fh:
    json.dump({"reader": "orca", "pid": pid, "stops": stops}, fh, ensure_ascii=False, indent=1)
    fh.write("\n")
print(f"{len(stops)} stop(s) -> {out}")

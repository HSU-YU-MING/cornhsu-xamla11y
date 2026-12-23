#!/usr/bin/env python3
# 用法：python3 atspi.py <pid> <輸出檔>
# 從 Linux 的 AT-SPI（Orca 讀的那一層）讀那個程式的無障礙樹：AccessibleId 以 P_ 開頭的元素
# （= Avalonia 探針的 Name，Avalonia 把 AutomationId 交成 AccessibleId）各印一列，底下 4 層也印。
# 欄位跟 MacAX、winuia 對得上：角色、名稱、描述、說明、文字內容、值、labelled-by 的名稱、能不能用鍵盤到。
import sys
import gi
gi.require_version("Atspi", "2.0")
from gi.repository import Atspi

def safe(f, default="-"):
    try:
        v = f()
        return default if v is None or v == "" else v
    except Exception:
        return default

def show(s):
    # 跟 AvaloniaOracle 的凍結表、winuia 同一種寫法：可見 ASCII 照印，其餘（含空白與 |）寫成 U+XXXX
    s = str(s)
    if not s:
        return "-"
    return "".join(c if 0x21 <= ord(c) <= 0x7E and c != "|" else "U+%04X" % ord(c) for c in s)

def text_of(a):
    t = safe(lambda: a.get_text_iface(), None)
    if t is None:
        return "-"
    return safe(lambda: Atspi.Text.get_text(t, 0, Atspi.Text.get_character_count(t)))

def value_of(a):
    v = safe(lambda: a.get_value_iface(), None)
    if v is None:
        return "-"
    return safe(lambda: "%g" % Atspi.Value.get_current_value(v))

def labelled_by(a):
    names = []
    for r in safe(lambda: a.get_relation_set(), []) or []:
        if r.get_relation_type() == Atspi.RelationType.LABELLED_BY:
            for i in range(r.get_n_targets()):
                names.append(safe(lambda: r.get_target(i).get_name()))
    return ",".join(names) or "-"

def row(kind, pid_id, depth, a):
    states = safe(lambda: a.get_state_set(), None)
    focusable = states is not None and states.contains(Atspi.StateType.FOCUSABLE)
    return "|".join([kind, pid_id, str(depth), show(safe(lambda: a.get_role_name())),
                     "name=" + show(safe(lambda: a.get_name())),
                     "desc=" + show(safe(lambda: a.get_description())),
                     "help=" + show(safe(lambda: a.get_help_text())),
                     "text=" + show(text_of(a)),
                     "value=" + show(value_of(a)),
                     "labelledby=" + show(labelled_by(a)),
                     "focusable=" + ("true" if focusable else "false"),
                     "atspiid=" + show(safe(lambda: a.get_accessible_id()))])

def children(a):
    n = safe(lambda: a.get_child_count(), 0) or 0
    return [c for c in (safe(lambda i=i: a.get_child_at_index(i), None) for i in range(n)) if c is not None]

def main():
    if len(sys.argv) != 3:
        print("usage: atspi.py <pid> <out>", file=sys.stderr)
        return 2
    pid, out = int(sys.argv[1]), sys.argv[2]
    desktop = Atspi.get_desktop(0)
    apps = [a for a in children(desktop) if safe(lambda a=a: a.get_process_id(), -1) == pid]
    lines = ["# atspi pid %d, %d application(s) on the desktop, %d match" % (pid, len(children(desktop)), len(apps))]
    visited = [0]

    def sub(a, pid_id, depth):
        if depth > 4:
            return
        for c in children(a):
            lines.append(row("sub", pid_id, depth, c))
            sub(c, pid_id, depth + 1)

    def walk(a, depth):
        visited[0] += 1
        if depth > 80:
            return
        aid = safe(lambda: a.get_accessible_id(), "")
        if isinstance(aid, str) and aid.startswith("P_"):
            lines.append(row("atspi", aid, 0, a))
            sub(a, aid, 1)
        for c in children(a):
            walk(c, depth + 1)

    for app in apps:
        walk(app, 0)
    lines.append("# visited %d" % visited[0])
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    return 0 if apps else 3

sys.exit(main())

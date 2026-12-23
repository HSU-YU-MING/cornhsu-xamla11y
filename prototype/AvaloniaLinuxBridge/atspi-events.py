#!/usr/bin/env python3
# Diagnostic: log every focus-related AT-SPI event (type, source pid, AccessibleId) to a file until killed.
import sys
import gi
gi.require_version("Atspi", "2.0")
from gi.repository import Atspi, GLib

out = open(sys.argv[1], "w", buffering=1)

def on(ev):
    s = ev.source
    try:
        pid = s.get_process_id()
        aid = s.get_accessible_id() or "-"
        role = s.get_role_name()
    except Exception as e:
        pid, aid, role = "?", "?", str(e)
    out.write(f"{ev.type}|{ev.detail1}|{pid}|{aid}|{role}\n")

listener = Atspi.EventListener.new(on)
for t in ["object:state-changed:focused", "object:focus", "focus:", "window:activate", "object:state-changed:active"]:
    listener.register(t)
Atspi.event_main()

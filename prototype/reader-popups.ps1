# Closes the windows Windows opens when a screen reader starts, which take the foreground and make the
# drivers (UiaOracle/nvda.mjs, AvaloniaWinBridge/nvda-avalonia.mjs, AvaloniaWinBridge/narrator-avalonia.ps1) stop
# with exit 4 after 0 cases. A window is recognised by the process behind its frame, not by its title (titles are localized):
#   SystemSettings      Settings > Accessibility, opened when NVDA starts
#   NarratorQuickStart  Narrator Home, opened when Narrator starts (it came back a second time 10 s later)
# Settings is closed (WM_CLOSE). Narrator Home is only minimised: closing it turns Narrator off (measured 2026-12-26:
# Narrator was gone 2 s after its Home got WM_CLOSE), and it is minimised again each time it comes back.
# No process is killed and no setting is changed.
# Windows already on screen when this starts are left alone: a Settings window the user had open stays open.
# Turning the reader off opens Settings once more, about 3 s later, so the drivers stop this 4 s after the reader;
# a Settings window left over from an earlier run counts as already open and is left in front (exit 3 next time).
# The old check (kill SystemSettings.exe only if it was not running before) never fired on a machine where
# SystemSettings.exe stays suspended in the background, so every Tab went to the Settings window (2026-12-26).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File prototype/reader-popups.ps1 -ParentPid <pid>
#
# Prints "ready" once it has looked at the windows already open (start the screen reader after that),
# then "closed <process>" or "minimised <process>" for each window it puts away. Ends when <pid> exits, or after -Minutes.
param([Parameter(Mandatory = $true)][int]$ParentPid, [int]$Minutes = 60)
$ErrorActionPreference = 'Stop'
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class ReaderPopups {
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, EnumProc f, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  static string Cls(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
  // Visible frames of store-style apps (class ApplicationFrameWindow, drawn by ApplicationFrameHost) and the
  // process id behind each: the owner of its Windows.UI.Core.CoreWindow child, 0 while the frame has none yet.
  public static Dictionary<IntPtr, uint> Frames() {
    var r = new Dictionary<IntPtr, uint>();
    EnumWindows((h, l) => {
      if (!IsWindowVisible(h) || Cls(h) != "ApplicationFrameWindow") return true;
      uint owner = 0;
      EnumChildWindows(h, (c, l2) => {
        if (Cls(c) != "Windows.UI.Core.CoreWindow") return true;
        GetWindowThreadProcessId(c, out owner);
        return false;
      }, IntPtr.Zero);
      r[h] = owner;
      return true;
    }, IntPtr.Zero);
    return r;
  }
}
'@
$targets = @('SystemSettings', 'NarratorQuickStart')
$before = @{}
foreach ($h in [ReaderPopups]::Frames().Keys) { $before[$h] = $true }
[Console]::Out.WriteLine('ready')
[Console]::Out.Flush()

$end = (Get-Date).AddMinutes($Minutes)
while ((Get-Date) -lt $end -and (Get-Process -Id $ParentPid -ErrorAction SilentlyContinue)) {
  foreach ($e in [ReaderPopups]::Frames().GetEnumerator()) {
    if ($before.ContainsKey($e.Key) -or $e.Value -eq 0) { continue }
    $name = (Get-Process -Id ([int]$e.Value) -ErrorAction SilentlyContinue).ProcessName
    if ($targets -notcontains $name) { continue }
    if ($name -eq 'NarratorQuickStart') {
      if ([ReaderPopups]::IsIconic($e.Key)) { continue }
      [void][ReaderPopups]::ShowWindow($e.Key, 6)
      [Console]::Out.WriteLine("minimised $name")
    } else {
      [void][ReaderPopups]::PostMessage($e.Key, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
      [Console]::Out.WriteLine("closed $name")
    }
    [Console]::Out.Flush()
  }
  Start-Sleep -Milliseconds 300
}

param(
  [Parameter(Mandatory = $true)][string]$ProbeExe,
  [Parameter(Mandatory = $true)][string]$Winuia,
  [string]$Out = 'avalonia-narrator.json',
  [int]$MaxStops = 400,
  [switch]$DiscardClipboard
)
# What Windows Narrator says while Tab walks the macprobe window (149 probes), one stop at a time.
#
#   powershell -NoProfile -STA -ExecutionPolicy Bypass -File prototype/AvaloniaWinBridge/narrator-avalonia.ps1 `
#     -ProbeExe <macprobe.exe> -Winuia <winuia.exe> [-Out <file.json>] [-DiscardClipboard]
#
# Narrator has no automation API (guidepup does not drive it), and its Speech Recap window (Narrator+Alt+X)
# exposes nothing to UI Automation from outside (an empty XAML island; .NET UIA and native IUIAutomation both tried).
# What works: after each Tab press, Narrator+Ctrl+X copies the last phrase it spoke to the clipboard.
# So this script OVERWRITES THE CLIPBOARD. Text on it is saved first and put back at the end; anything else
# (an image, files) cannot be put back, so the script refuses unless -DiscardClipboard (the clipboard is then cleared).
#
# Which probe has focus is asked from UI Automation (winuia focus), not guessed from the words, like nvda-avalonia.mjs.
# Keys are sent only while the probe window is the foreground window; if focus leaves it, the script stops pressing.
# It speaks and takes focus; it needs an interactive desktop; it is not for CI. Exit codes:
#   0 written, 2 cannot start (Narrator already running, clipboard not text), 3 probe window not ready or not in front,
#   4 focus left the probe window, 5 Narrator did not start, 6 a notification was spoken (nothing written),
#   7 written, but Narrator could not be turned off (it says so on stderr; turn it off by hand), 9 exception.
# Any other code is kept when Narrator cannot be turned off; the stderr warning is printed either way.
# Turn on Do Not Disturb first: Narrator reads notifications aloud and they land in the copied phrase.
# Narrator Home opens when Narrator starts and takes the foreground (exit 4 after 0 stops, 2026-12-26):
# ../reader-popups.ps1 is started before Narrator and minimises it (closing it turns Narrator off); what it did is listed on stderr.
$ErrorActionPreference = 'Stop'
if (-not [IO.Path]::IsPathRooted($Out)) { $Out = Join-Path (Get-Location).Path $Out }
Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class NarratorKeys {
  [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  public static void Down(byte vk, bool ext) { keybd_event(vk, 0, ext ? 1u : 0u, UIntPtr.Zero); }
  public static void Up(byte vk, bool ext) { keybd_event(vk, 0, (ext ? 1u : 0u) | 2u, UIntPtr.Zero); }
  public static uint FrontPid() { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; }
}
'@
# Lines Narrator adds that are about this method, not about the probe (zh-TW Narrator; the file is ASCII, see CLAUDE.md pit 16):
# "copied last phrase to clipboard" (the confirmation of the previous Ctrl+X) and the IME announcing its mode on a text box.
$copied = [regex]::Unescape('\u5df2\u8907\u88fd\u6700\u5f8c\u4e00\u500b\u7247\u8a9e\u5230\u526a\u8cbc\u7c3f')
$imeMode = [regex]::Unescape('^(\u4e2d\u6587|\u82f1\u6587)\u8f38\u5165\u6a21\u5f0f$')
$notice = [regex]::Unescape('\u901a\u77e5|notification')
$sentinel = '__narrator_avalonia_sentinel__'

if (Get-Process Narrator -ErrorAction SilentlyContinue) { [Console]::Error.WriteLine('Narrator is already running; close it first'); exit 2 }
$cb = [System.Windows.Forms.Clipboard]
if (-not $DiscardClipboard -and ($cb::ContainsImage() -or $cb::ContainsFileDropList() -or $cb::ContainsAudio())) {
  [Console]::Error.WriteLine('the clipboard holds an image or files, which cannot be put back; empty it or pass -DiscardClipboard'); exit 2
}
$hadText = $cb::ContainsText()
$saved = if ($hadText) { $cb::GetText() } else { $null }

$dir = Join-Path ([IO.Path]::GetTempPath()) ('narrator-avalonia-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $dir | Out-Null
$peers = Join-Path $dir 'peers.txt'
$env:MACPROBE_OUT = $peers
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
$probe = Start-Process $ProbeExe -PassThru
$t0 = Get-Date
$stops = New-Object System.Collections.Generic.List[object]
$dropped = 0
$popups = $null
$popupsOut = Join-Path $dir 'popups.txt'

function Stop-Narrator {
  # Kill() is refused (Narrator runs with more rights than this script), and the old try/catch swallowed that and
  # left Narrator talking for a whole day. Narrator's own shortcut turns it off: Narrator key (Insert, extended) + Esc.
  # Then look again; if it is still there, say so loudly and do not return success (CLAUDE.md, the section on what Narrator really says).
  # Returns $true when no Narrator is left running.
  for ($try = 0; $try -lt 2 -and @(Get-Process Narrator -ErrorAction SilentlyContinue).Count -gt 0; $try++) {
    [NarratorKeys]::Down(0x2D, $true); [NarratorKeys]::Down(0x1B, $false)
    [NarratorKeys]::Up(0x1B, $false); [NarratorKeys]::Up(0x2D, $true)
    for ($i = 0; $i -lt 20 -and @(Get-Process Narrator -ErrorAction SilentlyContinue).Count -gt 0; $i++) { Start-Sleep -Milliseconds 500 }
  }
  return (@(Get-Process Narrator -ErrorAction SilentlyContinue).Count -eq 0)
}

function Stop-All($code, $why) {
  if ($why) { [Console]::Error.WriteLine($why) }
  $narratorOff = $true
  if (@(Get-Process | Where-Object { $_.ProcessName -eq 'Narrator' -and $_.StartTime -ge $t0 }).Count -gt 0) { $narratorOff = Stop-Narrator }
  if (-not $narratorOff) {
    [Console]::Error.WriteLine('')
    [Console]::Error.WriteLine('!!! NARRATOR IS STILL RUNNING. Turn it off now: Insert+Esc (or Ctrl+Win+Enter). !!!')
    [Console]::Error.WriteLine('')
    if ($code -eq 0) { $code = 7 }
  }
  # Turning a reader off opens Settings again (about 3 s later): keep reader-popups.ps1 running 4 s more, or that window
  # stays in front and the next run takes it for one the user had open.
  if ($popups -and -not $popups.HasExited) { Start-Sleep 4 }
  try { if ($popups -and -not $popups.HasExited) { $popups.Kill() } } catch {}
  if (Test-Path $popupsOut) { foreach ($l in Get-Content $popupsOut) { if ($l -like 'closed *' -or $l -like 'minimised *') { [Console]::Error.WriteLine("reader-popups: $l") } } }
  Set-Content "$peers.quit" ''
  Start-Sleep 2
  try { if (-not $probe.HasExited) { $probe.Kill() } } catch {}
  try { if ($hadText) { $cb::SetText($saved) } else { $cb::Clear() } } catch { [Console]::Error.WriteLine('could not restore the clipboard') }
  if ($dir -and (Test-Path $dir)) { Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue }
  exit $code
}
trap { Stop-All 9 "exception: $_" }

for ($i = 0; $i -lt 120 -and -not (Test-Path "$peers.ready"); $i++) { Start-Sleep -Milliseconds 500 }
if (-not (Test-Path "$peers.ready")) { Stop-All 3 'macprobe did not get ready' }
$probePid = [int](Get-Content "$peers.ready").Trim()

$popupsScript = Join-Path (Split-Path $PSScriptRoot -Parent) 'reader-popups.ps1'
$popups = Start-Process powershell -PassThru -WindowStyle Hidden -RedirectStandardOutput $popupsOut `
  -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$popupsScript`"", '-ParentPid', "$PID")
function Test-PopupsReady { (Test-Path $popupsOut) -and ((Get-Content $popupsOut -Raw) -match 'ready') }
for ($i = 0; $i -lt 60 -and -not (Test-PopupsReady); $i++) { Start-Sleep -Milliseconds 250 }
if (-not (Test-PopupsReady)) { Stop-All 9 'reader-popups.ps1 did not get ready' }
Start-Process "$env:WINDIR\System32\Narrator.exe"
Start-Sleep 7
if (@(Get-Process | Where-Object { $_.StartTime -ge $t0 -and $_.ProcessName -eq 'Narrator' }).Count -eq 0) { Stop-All 5 'Narrator did not start' }

# UIA SetFocus is refused here ("the target element cannot receive focus"); minimise and restore brings it to the front.
$hwnd = (Get-Process -Id $probePid).MainWindowHandle
for ($i = 0; $i -lt 8 -and [NarratorKeys]::FrontPid() -ne $probePid; $i++) {
  if ($i -eq 0) { [NarratorKeys]::ShowWindow($hwnd, 6) | Out-Null; Start-Sleep -Milliseconds 400; [NarratorKeys]::ShowWindow($hwnd, 9) | Out-Null }
  else { [NarratorKeys]::SetForegroundWindow($hwnd) | Out-Null }
  Start-Sleep -Milliseconds 900
}
if ([NarratorKeys]::FrontPid() -ne $probePid) { Stop-All 3 'the probe window did not get the foreground (click it and run again)' }
Start-Sleep 2

$first = $null; $last = ''; $repeat = 0
for ($i = 1; $i -le $MaxStops; $i++) {
  if ([NarratorKeys]::FrontPid() -ne $probePid) { Stop-All 4 "focus left the probe window after $($stops.Count) stop(s); stopped pressing keys" }
  [NarratorKeys]::Down(0x09, $false); [NarratorKeys]::Up(0x09, $false)
  Start-Sleep -Milliseconds 2500
  $f = (& $Winuia focus).Trim().Split('|')
  if ($f[0] -ne "$probePid") { Stop-All 4 "focus left the probe window after $($stops.Count) stop(s); stopped pressing keys" }
  $cb::SetText($sentinel)
  # Narrator key (Insert, an extended key) + Ctrl + X: copy the last spoken phrase
  [NarratorKeys]::Down(0x2D, $true); [NarratorKeys]::Down(0x11, $false); [NarratorKeys]::Down(0x58, $false)
  [NarratorKeys]::Up(0x58, $false); [NarratorKeys]::Up(0x11, $false); [NarratorKeys]::Up(0x2D, $true)
  Start-Sleep -Milliseconds 700
  $raw = if ($cb::ContainsText()) { $cb::GetText() } else { '' }
  if ($raw -eq $sentinel) { $raw = '' }
  $kept = @()
  foreach ($line in ($raw -split "`r?`n")) {
    $t = $line.Trim()
    if ($t -eq '') { continue }
    # Never write a notification: it is someone's message, not the probe. Do not edit it out either; run again.
    if ($t -match $notice) { Stop-All 6 "a notification was spoken at stop $($stops.Count + 1); nothing written (turn on Do Not Disturb and run again)" }
    if ($t -eq $copied -or $t -match $imeMode) { $dropped++; continue }
    $kept += ($t -replace ',\s*$', '')
  }
  $said = $kept -join ' | '
  $key = "$($f[1])|$($f[2])|$($f[4])"
  # A full round: back at the first stop (not "seen before": calendar day buttons have no id and repeat, see nvda-avalonia.mjs)
  if ($key -eq $first -and $stops.Count -gt 5) { break }
  if ($key -eq $last) { $repeat++ } else { $repeat = 0 }
  $last = $key
  if ($repeat -ge 3) { break }
  if (-not $first) { $first = $key }
  $stops.Add([pscustomobject]@{ probe = $f[1]; own = $f[2]; type = $f[3]; name = $f[4]; said = $said })
}

function Json($s) {
  $b = New-Object System.Text.StringBuilder
  [void]$b.Append('"')
  foreach ($c in $s.ToCharArray()) {
    if ($c -eq '"') { [void]$b.Append('\"') }
    elseif ($c -eq '\') { [void]$b.Append('\\') }
    elseif ([int]$c -lt 32) { [void]$b.Append(('\u{0:x4}' -f [int]$c)) }
    else { [void]$b.Append($c) }
  }
  [void]$b.Append('"')
  $b.ToString()
}
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('{')
$lines.Add(' "reader": "narrator",')
$lines.Add(' "pid": ' + $probePid + ',')
$lines.Add(' "stops": [')
for ($i = 0; $i -lt $stops.Count; $i++) {
  $s = $stops[$i]
  $lines.Add('  {')
  $lines.Add('   "probe": ' + (Json $s.probe) + ',')
  $lines.Add('   "own": ' + (Json $s.own) + ',')
  $lines.Add('   "type": ' + (Json $s.type) + ',')
  $lines.Add('   "name": ' + (Json $s.name) + ',')
  $lines.Add('   "said": ' + (Json $s.said))
  $lines.Add('  }' + $(if ($i -lt $stops.Count - 1) { ',' } else { '' }))
}
$lines.Add(' ]')
$lines.Add('}')
[IO.File]::WriteAllText($Out, ($lines -join "`n") + "`n", (New-Object System.Text.UTF8Encoding $false))
Write-Output "$($stops.Count) stop(s) -> $Out ($dropped method line(s) dropped)"
Stop-All 0 $null

# .NET MAUI on Windows: which property becomes the UIA name. Start the oracle window, read its UIA
# tree from a client, print one row per probe, and compare with facts/maui-names.txt. -Update repastes it.
#
#   name|<AutomationId>|<ControlType>|<Name>     one probe, measured on its own ('[empty]' = empty)
#   help|<AutomationId>|<HelpText>               only when not empty; see the count row
#   inner|<AutomationId>|<type>|<name>           a Group probe's first edit box (focus lands there)
#   item|<id>[i]|<ControlType>|<Name>            an item inside a C_ container
#   peer|<AutomationId>|absent|-                 declared in Probes.xaml, NO node in the control view
#   peer|[count]|N declared|M absent             so that "found nothing" cannot read as "nothing absent"
#   menu|<flyout|bar>[i]|<ControlType>|<Name>  the items of each open menu, in order (MAUI does not hand
#                                                a MenuFlyoutItem's or MenuBarItem's AutomationId to UIA)
#   menu|[count]|N flyout|M bar                  so that "no menu opened" cannot read as "no items"
#   help|[count]|N with help text
#
# Keep this file ASCII: Windows PowerShell 5.1 reads BOM-less files as the ANSI code page (same rule as
# WinUiOracle/read-names.ps1). The measured names ARE Chinese -- they are read at run time and written as UTF-8.
#
# ONLY the Windows target is measured. MAUI turns each control into a WinUI 3 control on Windows; Android
# (TalkBack) and iOS/Mac Catalyst (VoiceOver) use other handlers and are not measured here.
#
# Building needs the MAUI and Windows App SDK 1.8 packages from nuget.org (about 325 MB the first time).
# No MAUI workload is needed. Set NUGET_PACKAGES first to keep them out of the global cache.
param([switch]$Update, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false

# exit 2 = could not run, exit 1 = the numbers moved (same contract as WinUiOracle/read-names.ps1)
function Fail([string]$message) { [Console]::Error.WriteLine($message); exit 2 }

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $here 'bin/Release/net10.0-windows10.0.19041.0/win-x64/mauioracle.exe'
$factsPath = Join-Path $here 'facts/maui-names.txt'
$errorPath = Join-Path ([System.IO.Path]::GetTempPath()) 'mauioracle-error.txt'
# Probes.xaml.cs writes this after it has opened the swipe views and the context menu. Without it,
# "not opened yet" and "opened, and still not in the tree" look exactly the same.
$readyPath = Join-Path ([System.IO.Path]::GetTempPath()) 'mauioracle-ready.txt'
$cellGoPath = Join-Path ([System.IO.Path]::GetTempPath()) 'mauioracle-cell-go.txt'
$cellReadyPath = Join-Path ([System.IO.Path]::GetTempPath()) 'mauioracle-cell-ready.txt'

if (-not $NoBuild) {
    Write-Host 'building...'
    & dotnet build $here -c Release *> $null
    if ($LASTEXITCODE -ne 0) { Fail 'dotnet build failed (run it by hand to see why)' }
}
if (-not (Test-Path $exe)) { Fail "no exe at $exe" }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Remove-Item $errorPath -ErrorAction SilentlyContinue
Remove-Item $readyPath -ErrorAction SilentlyContinue
Remove-Item $cellGoPath, $cellReadyPath -ErrorAction SilentlyContinue
$proc = Start-Process -FilePath $exe -PassThru
try {
    $hwnd = [IntPtr]::Zero
    foreach ($i in 1..60) {
        Start-Sleep -Milliseconds 500
        $proc.Refresh()
        if ($proc.HasExited) {
            if (Test-Path $errorPath) { Fail ("the window threw before it opened:`n" + (Get-Content $errorPath -Raw)) }
            Fail "the window exited early (code $($proc.ExitCode))"
        }
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { $hwnd = $proc.MainWindowHandle; break }
    }
    if ($hwnd -eq [IntPtr]::Zero) { Fail 'no window appeared within 30s' }
    # The MAUI page is converted after the window opens; give the handlers and the lists time to realize.
    Start-Sleep -Seconds 3
    foreach ($i in 1..40) { if ((Test-Path $readyPath) -or (Test-Path $errorPath)) { break }; Start-Sleep -Milliseconds 500 }
    if (Test-Path $errorPath) { Fail ("the page threw while opening the menus:`n" + (Get-Content $errorPath -Raw)) }
    if (-not (Test-Path $readyPath)) { Fail 'the page never opened its swipe views and context menu (no ready file within 20s)' }
    Start-Sleep -Seconds 1

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
    if (-not $root) { Fail 'FromHandle gave no UIA element' }
    # WARNING: one FindAll(Descendants) over the whole page times out (0x80131505, measured
    # 2026-12-22): the MAUI page is large and every call is answered on the UI thread. Walking the
    # control view one node at a time keeps each call small. The control view is the same view
    # FindAll walks, so "absent" below still means absent from the view a screen reader walks.
    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    $all = New-Object System.Collections.Generic.List[object]
    $stack = New-Object System.Collections.Generic.Stack[object]
    $stack.Push($root)
    while ($stack.Count -gt 0) {
        $n = $stack.Pop()
        if (-not [object]::ReferenceEquals($n, $root)) { $all.Add($n) }
        $kids = @()
        $c = $walker.GetFirstChild($n)
        while ($null -ne $c) { $kids += $c; $c = $walker.GetNextSibling($c) }
        for ($k = $kids.Count - 1; $k -ge 0; $k--) { $stack.Push($kids[$k]) }
    }
    function Row([object]$e) {
        $type = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
        $name = $e.Current.Name
        # WARNING: not '-' as in WinUiOracle -- a Stepper's minus button is really named "-".
        if ([string]::IsNullOrEmpty($name)) { $name = '[empty]' }
        $name = $name -replace "`r", '\r' -replace "`n", '\n'
        return @($type, $name)
    }
    $rows = @()
    $seen = @{}
    $helpCount = 0
    foreach ($e in $all) {
        $id = $e.Current.AutomationId
        if ($id -notlike 'P_*' -and $id -notlike 'C_*' -and $id -notlike 'L_*') { continue }
        # WARNING: one MAUI control can surface as more than one node with the same AutomationId
        # (a wrapper and the native control). Keep the first, which is the outer one, and say so if
        # a second one disagrees -- silently keeping either would hide which node a reader lands on.
        $r = Row $e
        if ($seen.ContainsKey($id)) {
            if ($seen[$id] -ne "$($r[0])|$($r[1])") { $rows += "dup|$id|$($r[0])|$($r[1])" }
            continue
        }
        $seen[$id] = "$($r[0])|$($r[1])"
        $rows += "name|$id|$($r[0])|$($r[1])"
        $help = $e.Current.HelpText
        if (-not [string]::IsNullOrEmpty($help)) { $rows += "help|$id|$help"; $helpCount++ }
        if ($r[0] -eq 'Group' -or $r[0] -eq 'Custom' -or $r[0] -eq 'Pane') {
            $ec = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                [System.Windows.Automation.ControlType]::Edit)
            $inner = $e.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $ec)
            if ($null -ne $inner) { $ri = Row $inner; $rows += "inner|$id|$($ri[0])|$($ri[1])" }
        }
        if ($id -notlike 'C_*') { continue }
        # WARNING: lists virtualize. A missing item row means "not realized", never "no name";
        # the [none] row keeps "no items at all" from reading as clean (WinUiOracle pit 105).
        $kinds = @([System.Windows.Automation.ControlType]::ListItem,
                   [System.Windows.Automation.ControlType]::DataItem,
                   [System.Windows.Automation.ControlType]::TreeItem)
        $items = @()
        foreach ($k in $kinds) {
            $cond = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $k)
            $items += @($e.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond))
        }
        $i = 0
        foreach ($it in $items) { $ri = Row $it; $rows += "item|$id[$i]|$($ri[0])|$($ri[1])"; $i++ }
        if ($i -eq 0) { $rows += "item|$id[none]|-|[empty]" }
    }
    $rows += "help|[count]|$helpCount with help text"

    # Menus: one row per item, in order, numbered per kind across the page.
    $menuIndex = @{ flyout = 0; bar = 0 }
    $menuCount = @{ flyout = 0; bar = 0 }
    foreach ($e in $all) {
        $ct = $e.Current.ControlType
        if ($ct -eq [System.Windows.Automation.ControlType]::Menu) { $kind = 'flyout' }
        elseif ($ct -eq [System.Windows.Automation.ControlType]::MenuBar) { $kind = 'bar' }
        else { continue }
        $menuCount[$kind]++
        $c = $walker.GetFirstChild($e)
        while ($null -ne $c) {
            if ($c.Current.ControlType -eq [System.Windows.Automation.ControlType]::MenuItem) {
                $ri = Row $c; $rows += "menu|$kind[$($menuIndex[$kind])]|$($ri[0])|$($ri[1])"; $menuIndex[$kind]++
            }
            $c = $walker.GetNextSibling($c)
        }
    }
    $rows += "menu|[count]|$($menuCount['flyout']) flyout|$($menuCount['bar']) bar"

    # A menu bar's own items are realized only when it opens. Open the first one through UIA (the same
    # pattern a screen reader uses) and read the menu that appears. WARNING: done last -- opening it
    # closes the context menu above, so its rows have to be read first.
    $barItem = $null
    foreach ($e in $all) {
        if ($e.Current.ControlType -ne [System.Windows.Automation.ControlType]::MenuBar) { continue }
        $barItem = $walker.GetFirstChild($e)
        break
    }
    $opened = 0
    if ($null -ne $barItem) {
        $pattern = $null
        if ($barItem.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$pattern)) {
            $pattern.Expand()
            Start-Sleep -Milliseconds 1500
            $menus = New-Object System.Collections.Generic.List[object]
            $stack.Push($root)
            while ($stack.Count -gt 0) {
                $n = $stack.Pop()
                if ($n.Current.ControlType -eq [System.Windows.Automation.ControlType]::Menu) { $menus.Add($n); continue }
                $c = $walker.GetFirstChild($n)
                while ($null -ne $c) { $stack.Push($c); $c = $walker.GetNextSibling($c) }
            }
            foreach ($m in $menus) {
                $c = $walker.GetFirstChild($m)
                while ($null -ne $c) {
                    if ($c.Current.ControlType -eq [System.Windows.Automation.ControlType]::MenuItem) {
                        $ri = Row $c; $rows += "menu|baropen[$opened]|$($ri[0])|$($ri[1])"; $opened++
                    }
                    $c = $walker.GetNextSibling($c)
                }
            }
            # Close it again, or the cell menu read below would also find this one.
            $pattern.Collapse()
            Start-Sleep -Milliseconds 500
        }
    }
    if ($opened -eq 0) { $rows += "menu|baropen[none]|-|[empty]" }

    # A cell's ContextActions open only on a right click, and opening them closes the menus above, so
    # they come last: ask the page to open the first cell of C_CtxCells, wait for it to say how, read.
    # 'none' (no platform element carries a flyout) is its own row, never "the menu has no items".
    Set-Content -Path $cellGoPath -Value 'go'
    foreach ($i in 1..40) { if ((Test-Path $cellReadyPath) -or (Test-Path $errorPath)) { break }; Start-Sleep -Milliseconds 250 }
    if (Test-Path $errorPath) { Fail ("the page threw while opening the cell menu:`n" + (Get-Content $errorPath -Raw)) }
    if (-not (Test-Path $cellReadyPath)) { Fail 'the page never opened the cell menu (no ready file within 10s)' }
    $how = (Get-Content $cellReadyPath -Raw).Trim()
    $cellItems = 0
    if ($how -ne 'none') {
        $stack.Push($root)
        while ($stack.Count -gt 0) {
            $n = $stack.Pop()
            if ($n.Current.ControlType -eq [System.Windows.Automation.ControlType]::Menu) {
                $c = $walker.GetFirstChild($n)
                while ($null -ne $c) {
                    if ($c.Current.ControlType -eq [System.Windows.Automation.ControlType]::MenuItem) {
                        $ri = Row $c; $rows += "menu|cell[$cellItems]|$($ri[0])|$($ri[1])"; $cellItems++
                    }
                    $c = $walker.GetNextSibling($c)
                }
                continue
            }
            $c = $walker.GetFirstChild($n)
            while ($null -ne $c) { $stack.Push($c); $c = $walker.GetNextSibling($c) }
        }
    }
    if ($cellItems -eq 0) { $rows += "menu|cell[none]|-|$how" }

    # Which declared probes have NO node in the control view? Read the ids out of Probes.xaml so a
    # probe that is absent gets a row, instead of looking exactly like a probe nobody wrote (pit 98).
    $source = (Get-Content (Join-Path $here 'Probes.xaml') -Raw -Encoding UTF8) + (Get-Content (Join-Path $here 'BarProbes.xaml') -Raw -Encoding UTF8)
    $declared = [regex]::Matches($source, 'AutomationId="([PCL]_[A-Za-z0-9]+)"') |
                ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
    $absent = 0
    foreach ($d in $declared) { if (-not $seen.ContainsKey($d)) { $rows += "peer|$d|absent|[empty]"; $absent++ } }
    $rows += "peer|[count]|$(@($declared).Count) declared|$absent absent"
    if (@($declared).Count -eq 0) { Fail 'read no probe ids out of Probes.xaml' }
    if ($absent -eq @($declared).Count) { Fail 'every probe is absent -- the page did not load' }
}
finally {
    if (-not $proc.HasExited) { $proc.Kill() }
}

$utf8 = New-Object System.Text.UTF8Encoding $false
if ($Update) {
    $head = @()
    if (Test-Path $factsPath) { $head = @([System.IO.File]::ReadAllLines($factsPath, $utf8) | Where-Object { $_ -like '#*' }) }
    # LF, like every text file in this repo (.gitattributes); WriteAllLines would write CRLF on Windows
    [System.IO.File]::WriteAllText($factsPath, ((@($head) + @($rows)) -join "`n") + "`n", $utf8)
    Write-Host "wrote $($rows.Count) rows to $factsPath"
    exit 0
}
if (-not (Test-Path $factsPath)) { $rows | ForEach-Object { Write-Output $_ }; Fail "no $factsPath yet -- run with -Update after reading the rows above" }
$frozen = @([System.IO.File]::ReadAllLines($factsPath, $utf8) | Where-Object { $_ -and $_ -notlike '#*' })
$diff = Compare-Object -ReferenceObject $frozen -DifferenceObject $rows
if ($diff) {
    foreach ($d in $diff) { Write-Output ("{0} {1}" -f ($(if ($d.SideIndicator -eq '=>') { 'measured only:' } else { 'frozen only:  ' })), $d.InputObject) }
    exit 1
}
Write-Output "read $($rows.Count) rows, all equal to facts/maui-names.txt"
exit 0

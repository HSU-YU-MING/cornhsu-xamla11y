# .NET MAUI on Windows: what a screen reader gets for each MenuItem in a Shell flyout. Opens the oracle once per
# flyout variant (MAUIORACLE_SHELLMENU, see ShellProbes.xaml.cs), reads the flyout's items from a UIA client in
# order, and compares with facts/maui-shell.txt. -Update repastes it.
#
#   shell|<variant>[i]|<ControlType>|<Name>   the flyout's items in order ('[empty]' = empty name). MAUI does not
#                                              hand a MenuItem's AutomationId to UIA, so the order IS the identity:
#                                              reorder ShellProbes.xaml and the frozen rows must be repasted.
#   shell|<variant>[count]|N items             so that "the flyout did not open" cannot read as "no items"
#
# Item 0 is the ShellContent "Home" probe: the positive control. A variant whose flyout shows items but not that
# one exits 2 -- the reader is looking at the wrong list.
#
# Keep this file ASCII (Windows PowerShell 5.1 reads BOM-less files as the ANSI code page); the names are
# read at run time and written as UTF-8. Same exit codes as read-names.ps1: 0 equal, 1 moved, 2 could not run.
param([switch]$Update, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
function Fail([string]$message) { [Console]::Error.WriteLine($message); exit 2 }

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $here 'bin/Release/net10.0-windows10.0.19041.0/win-x64/mauioracle.exe'
$factsPath = Join-Path $here 'facts/maui-shell.txt'
$errorPath = Join-Path ([System.IO.Path]::GetTempPath()) 'mauioracle-error.txt'

if (-not $NoBuild) {
    Write-Host 'building...'
    & dotnet build $here -c Release *> $null
    if ($LASTEXITCODE -ne 0) { Fail 'dotnet build failed (run it by hand to see why)' }
}
if (-not (Test-Path $exe)) { Fail "no exe at $exe" }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

function Row([object]$e) {
    $type = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
    $name = $e.Current.Name
    if ([string]::IsNullOrEmpty($name)) { $name = '[empty]' }
    return @($type, ($name -replace "`r", '\r' -replace "`n", '\n'))
}

function Items([object]$root) {
    # the flyout's own list: ListItems whose AutomationId is navItem (NavigationViewItem), in tree order
    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    $found = New-Object System.Collections.Generic.List[object]
    $stack = New-Object System.Collections.Generic.Stack[object]
    $stack.Push($root)
    while ($stack.Count -gt 0) {
        $n = $stack.Pop()
        if ($n.Current.ControlType -eq [System.Windows.Automation.ControlType]::ListItem -and $n.Current.AutomationId -eq 'navItem') { $found.Add($n) }
        $kids = @()
        $c = $walker.GetFirstChild($n)
        while ($null -ne $c) { $kids += $c; $c = $walker.GetNextSibling($c) }
        for ($k = $kids.Count - 1; $k -ge 0; $k--) { $stack.Push($kids[$k]) }
    }
    return ,$found
}

$rows = @()
foreach ($variant in @('locked', 'flyout', 'disabled', 'template', 'template-desc')) {
    Remove-Item $errorPath -ErrorAction SilentlyContinue
    $env:MAUIORACLE_SHELLMENU = $variant
    $proc = Start-Process -FilePath $exe -PassThru
    try {
        $hwnd = [IntPtr]::Zero
        foreach ($i in 1..60) {
            Start-Sleep -Milliseconds 500
            $proc.Refresh()
            if ($proc.HasExited) {
                if (Test-Path $errorPath) { Fail ("$variant threw before it opened:`n" + (Get-Content $errorPath -Raw)) }
                Fail "$variant exited early (code $($proc.ExitCode))"
            }
            if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { $hwnd = $proc.MainWindowHandle; break }
        }
        if ($hwnd -eq [IntPtr]::Zero) { Fail "$variant opened no window within 30s" }
        Start-Sleep -Seconds 4
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
        # 'flyout' (the desktop default) opens its own pane one second after it loads: FlyoutIsPresented = true,
        # the state a user gets by pressing the hamburger button. Its button has AutomationId 'OK' and a localized
        # name, so finding it from here would be guessing.
        $items = Items $root
        $i = 0
        foreach ($it in $items) { $r = Row $it; $rows += "shell|$variant[$i]|$($r[0])|$($r[1])"; $i++ }
        $rows += "shell|$variant[count]|$i items"
        if ($i -gt 0 -and (Row $items[0])[1] -ne [string][char]0x9996 + [char]0x9801) { Fail "$variant`: the first item is not the Home probe -- wrong list" }
    }
    finally {
        if (-not $proc.HasExited) { $proc.Kill() }
    }
}
if (@($rows | Where-Object { $_ -like 'shell|locked`[0`]*' }).Count -eq 0) { Fail 'locked: the always-open flyout showed no items' }

$utf8 = New-Object System.Text.UTF8Encoding $false
if ($Update) {
    $head = @()
    if (Test-Path $factsPath) { $head = @([System.IO.File]::ReadAllLines($factsPath, $utf8) | Where-Object { $_ -like '#*' }) }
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
Write-Output "read $($rows.Count) rows, all equal to facts/maui-shell.txt"
exit 0

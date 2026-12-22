# .NET MAUI on Windows: the seven rule groups other than names. Opens the oracle with MAUIORACLE_MEASURE=1
# (Measure.xaml only), reads the UIA half from outside, lets the app measure the rest from inside, and
# compares with facts/maui-measure.txt. -Update repastes it. Exit 0 = equal, 1 = the numbers moved, 2 = could not run.
#
#   name|<AutomationId>|<ControlType>|<Name>    UIA, from outside ('[empty]' = empty)
#   peer|<AutomationId>|absent|[empty]          declared in Measure.xaml, NO node in the control view
#   pos|<AutomationId>|<x>,<y>|<w>x<h>         MAUI's own layout frame (neighbour gaps)
#   size|<AutomationId>|<w>x<h>|<platform type> laid-out size of the platform control (in-app: offscreen UIA rects are empty)
#   drawn|<AutomationId>|<text / text>          visible TextBlocks under the platform control
#   tab|NNN|<id>                                real Tab presses from Kb_Start (keybd_event)
#   act|<id>|<enter|space>|tapped=|pointer=|click=   handlers run by Enter / Space with focus on it
#   focus|<id>|<none|trace|visible|faint=N>      pixels changed in its cell when focus moves in
#
# WARNING: this presses real keys (Tab, Enter, Space) into its own window and checks before every press
# that the window is in front; if it is not, the run stops with exit 2 instead of typing into another app.
# Keep this file ASCII (Windows PowerShell 5.1 reads BOM-less files as the ANSI code page).
param([switch]$Update, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
function Fail([string]$message) { [Console]::Error.WriteLine($message); exit 2 }

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $here 'bin/Release/net10.0-windows10.0.19041.0/win-x64/mauioracle.exe'
$factsPath = Join-Path $here 'facts/maui-measure.txt'
$tmp = [System.IO.Path]::GetTempPath()
$errorPath = Join-Path $tmp 'mauioracle-error.txt'
$outPath = Join-Path $tmp 'mauioracle-measure.txt'
$goPath = Join-Path $tmp 'mauioracle-measure-go.txt'
$readyPath = Join-Path $tmp 'mauioracle-measure-ready.txt'

if (-not $NoBuild) {
    Write-Host 'building...'
    & dotnet build $here -c Release *> $null
    if ($LASTEXITCODE -ne 0) { Fail 'dotnet build failed (run it by hand to see why)' }
}
if (-not (Test-Path $exe)) { Fail "no exe at $exe" }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
foreach ($p in @($errorPath, $outPath, $goPath, $readyPath)) { Remove-Item $p -ErrorAction SilentlyContinue }
$env:MAUIORACLE_MEASURE = '1'
$proc = Start-Process -FilePath $exe -PassThru
$env:MAUIORACLE_MEASURE = $null
$rows = @()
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
    foreach ($i in 1..60) { if ((Test-Path $readyPath) -or (Test-Path $outPath) -or (Test-Path $errorPath)) { break }; Start-Sleep -Milliseconds 500 }
    if (Test-Path $errorPath) { Fail ("the page threw:`n" + (Get-Content $errorPath -Raw)) }
    if (-not (Test-Path $readyPath)) {
        if (Test-Path $outPath) { Fail ("the page stopped early:`n" + (Get-Content $outPath -Raw -Encoding UTF8)) }
        Fail 'the page never measured its sizes (no ready file within 30s)'
    }

    # UIA half, before any key is pressed (moving focus scrolls)
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    $seen = @{}
    $stack = New-Object System.Collections.Generic.Stack[object]
    $stack.Push($root)
    while ($stack.Count -gt 0) {
        $n = $stack.Pop()
        $id = $n.Current.AutomationId
        if ($id -match '^(Kb|Fc|Vt|Sz|Gap)' -and -not $seen.ContainsKey($id)) {
            $type = $n.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
            $name = $n.Current.Name
            if ([string]::IsNullOrEmpty($name)) { $name = '[empty]' }
            $seen[$id] = "$type|$name"
        }
        $kids = @()
        $c = $walker.GetFirstChild($n)
        while ($null -ne $c) { $kids += $c; $c = $walker.GetNextSibling($c) }
        for ($k = $kids.Count - 1; $k -ge 0; $k--) { $stack.Push($kids[$k]) }
    }
    $source = Get-Content (Join-Path $here 'Measure.xaml') -Raw -Encoding UTF8
    $declared = [regex]::Matches($source, 'AutomationId="((Kb|Fc|Vt|Sz|Gap)[A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
    $absent = 0
    foreach ($d in $declared) {
        if ($seen.ContainsKey($d)) { $rows += "name|$d|$($seen[$d])" } else { $rows += "peer|$d|absent|[empty]"; $absent++ }
    }
    $rows += "peer|[count]|$(@($declared).Count) declared|$absent absent"
    if ($absent -eq @($declared).Count) { Fail 'every probe is absent -- the page did not load' }

    # in-app half: keys and focus
    Set-Content -Path $goPath -Value 'go'
    foreach ($i in 1..360) { if ((Test-Path $outPath) -or $proc.HasExited) { break }; Start-Sleep -Milliseconds 500 }
    if (-not (Test-Path $outPath)) { Fail 'the page never wrote its measurements (180s)' }
    Start-Sleep -Milliseconds 300
    $app = @([System.IO.File]::ReadAllLines($outPath, (New-Object System.Text.UTF8Encoding $false)))
    foreach ($l in $app) {
        if ($l -like 'measure|error|*') { Fail "the page threw while measuring: $l" }
        if ($l -eq 'keys|notForeground') { Fail 'the oracle window lost the foreground; no key was sent to another app. Run it again without touching the keyboard.' }
        if ($l -eq 'keys|not-asked') { Fail 'the page never saw the go file' }
    }
    foreach ($l in $app) {
        # Freeze the focus class, not the pixel count: the count moves with DPI and font rendering.
        if ($l -match '^focus\|([^|]+)\|changed=(\d+)\|') {
            $n = [int]$Matches[2]
            $cls = if ($n -eq 0) { 'none' } elseif ($n -lt 50) { 'trace' } elseif ($n -ge 100) { 'visible' } else { "faint=$n" }
            $rows += "focus|$($Matches[1])|$cls"
        } else { $rows += $l }
    }
    # positive controls (pit 2): a default Button shows a focus ring; Enter and Space click a Button
    if (-not ($rows -contains 'focus|Fc_Button|visible')) { Fail "positive control failed: Fc_Button is not 'visible'`n$($rows -join "`n")" }
    foreach ($k in @('enter', 'space')) {
        if (-not ($rows -contains "act|Kb_ActButton|$k|tapped=0|pointer=0|click=1")) { Fail "positive control failed: $k did not click Kb_ActButton`n$($rows -join "`n")" }
    }
}
finally {
    if (-not $proc.HasExited) { $proc.Kill() }
}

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
Write-Output "read $($rows.Count) rows, all equal to facts/maui-measure.txt"
exit 0

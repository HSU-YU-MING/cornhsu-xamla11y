# WinUI 3 default-AutomationPeer names: start the oracle window, read its UIA tree from a client,
# print one row per probe, and compare with facts/winui-names.txt. -Update repastes the file.
#
# Five row kinds, and the last two exist because a missing row is not a readable answer:
#   name|<id>|<ControlType>|<Name>        one control, measured on its own
#   item|<id>[i]|<ControlType>|<Name>     an item inside a container (the container carries the id)
#   peer|<id>|absent|-                    declared in MainWindow.xaml, NO node in the view
#   help|<id>|<HelpText>                  only when it is not empty; see the count row
#   inner|<id>|<type>|<name>              a Group probe's first text box (focus lands there, not on the Group)
#   part|<AutomationId>|<Name>            a template part the FRAMEWORK named in its own code
#   size|<id>|<W>x<H>                     rendered size in DIPs (P_Sz* probes only)
#   sys|<id>|tab=|sfv=|vis=|ring=|template=|drawn=   a system style's effective values, read in the app (P_Sys*)
#   tab|<NN>|<id>                         the NN-th REAL Tab press from KbStart lands here
#   act|<id>|enter or space|tapped=|pointer=|click=   handler hits after that key on a focused probe
#   focus|<id>|visible or none            does keyboard focus change ANY pixel of the probe's cell
#   peer|[count]|N declared|M absent      so that "found nothing" cannot read as "nothing absent"
#
# Keep this file ASCII: Windows PowerShell 5.1 reads BOM-less files as the ANSI code page, so a
# Chinese comment here would come back mojibake (same rule as net48.ps1). The measured names ARE
# Chinese -- that is fine, they are read at run time and written out as UTF-8.
#
# WARNING: `dotnet build` on WinUiOracle.csproj FAILS with MSB4062 and that failure is a lie --
# the packaging output group fails after the exe is already written. This script therefore checks
# for the exe, never the exit code. The csproj header explains it in full; read it before
# "fixing" anything here.
# WARNING about -NoBuild: it reads whatever exe is already there. Change MainWindow.xaml, pass
# -NoBuild, and you are measuring the PREVIOUS window while looking at the new XAML -- the run comes
# back "read 0 probes" or, worse, clean. Only use -NoBuild when nothing under this folder changed.
# -NamesOnly: read the UIA tree and stop -- no keys, no screen. The keyboard and focus rounds need an
# UNLOCKED desktop (the window must be in front, and the screen is photographed); a locked one
# fails them with exit 2. This compares every other row kind and never repastes the file.
param([switch]$Update, [switch]$NoBuild, [switch]$NamesOnly)
if ($Update -and $NamesOnly) { [Console]::Error.WriteLine("-Update needs the keyboard and focus rows too; drop -NamesOnly"); exit 2 }
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false

# exit 2 means "could not run", exit 1 means "the numbers moved". Write-Error with
# $ErrorActionPreference = 'Stop' throws, and a thrown script exits with 1 -- which would report
# a broken run as drift. So say it and exit explicitly. (XamlFit's corpus-freeze.mjs has the same note.)
function Fail([string]$message) { [Console]::Error.WriteLine($message); exit 2 }

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe  = Join-Path $here 'bin/Release/net10.0-windows10.0.19041.0/win-x64/winuioracle.exe'
$factsPath = Join-Path $here 'facts/winui-names.txt'
$sizesPath = Join-Path ([System.IO.Path]::GetTempPath()) "winuioracle-sizes.txt"
$sysPath = Join-Path ([System.IO.Path]::GetTempPath()) "winuioracle-sys.txt"
$keysPath = Join-Path ([System.IO.Path]::GetTempPath()) "winuioracle-keys.txt"
$keysGoPath = Join-Path ([System.IO.Path]::GetTempPath()) "winuioracle-keys-go.txt"

if (-not $NoBuild) {
    Write-Host 'building (MSB4062 at the end is expected -- see the csproj)...'
    & dotnet build $here -c Release *> $null
}
if (-not (Test-Path $exe)) { Fail "no exe at $exe -- the build failed for a real reason this time" }

# Round eleven: x:Uid. The names come out of Strings/*.resw at run time, through resources.pri next
# to the exe. MrtCore's own PRI step needs the Visual Studio UWP component (see the csproj), so this
# script makes the PRI itself with the Windows SDK's makepri.exe -- same tool, no VS needed.
# WARNING: without resources.pri every x:Uid probe silently reads as "no resource" and the window
# still opens, so a missing makepri must stop the run, not be skipped.
$makepri = @(Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makepri.exe" -ErrorAction SilentlyContinue) +
           @(Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.windows.sdk.buildtools\*\bin\*\x64\makepri.exe" -ErrorAction SilentlyContinue) |
           Sort-Object FullName -Descending | Select-Object -First 1
if (-not $makepri) { Fail 'no makepri.exe (Windows SDK or the microsoft.windows.sdk.buildtools package) -- the x:Uid probes need it' }
$stage = Join-Path ([System.IO.Path]::GetTempPath()) 'winuioracle-pri'
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $stage | Out-Null
Copy-Item (Join-Path $here 'Strings') $stage -Recurse
$priOut = Join-Path (Split-Path -Parent $exe) 'resources.pri'
& $makepri.FullName createconfig /cf "$stage\priconfig.xml" /dq en-US /pv 10.0.0 /o *> $null
& $makepri.FullName new /pr $stage /cf "$stage\priconfig.xml" /of $priOut /in Application /o *> $null
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $priOut)) { Fail "makepri did not write $priOut" }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes


# Delete it first: a stale file from the last run would read exactly like a fresh measurement,
# and pit 102 (-NoBuild reading the previous exe) is the same shape.
Remove-Item $sizesPath -ErrorAction SilentlyContinue
Remove-Item $sysPath -ErrorAction SilentlyContinue
Remove-Item $keysPath -ErrorAction SilentlyContinue
Remove-Item $keysGoPath -ErrorAction SilentlyContinue
$proc = Start-Process -FilePath $exe -PassThru
try {
    $hwnd = [IntPtr]::Zero
    foreach ($i in 1..40) {
        Start-Sleep -Milliseconds 500
        $proc.Refresh()
        if ($proc.HasExited) { Fail "the window exited early (code $($proc.ExitCode))" }
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { $hwnd = $proc.MainWindowHandle; break }
    }
    if ($hwnd -eq [IntPtr]::Zero) { Fail 'no window appeared within 20s' }

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
    if (-not $root) { Fail 'FromHandle gave no UIA element' }

    $rows = @()
    $seen = @{}
    $helpCount = 0
    $sizeCount = 0
    # NOTE -- FindAll walks the CONTROL view, not the raw view (that is what the separate
    # RawViewWalker is for). So a probe that is "absent" below is absent from the very view a
    # screen reader walks. Measured with it: AutomationProperties.AccessibilityView="Raw"
    # makes a probe absent (P_RawButton, P_RawNamed), while the otherwise identical P_NotRaw
    # is present with an empty name -- Raw really takes the element away, so demanding a
    # name on a Raw element would be a false alarm.
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                         [System.Windows.Automation.Condition]::TrueCondition)
    function Row([object]$e) {
        $type = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
        $name = $e.Current.Name
        if ([string]::IsNullOrEmpty($name)) { $name = '-' }
        # A RichTextBlock's name ends in a paragraph break. Written raw, that CR splits the row in the
        # facts file, so the frozen row never equals the measured one -- a drift that is not a drift.
        # Spell line breaks out so every row stays one line.
        $name = $name -replace "`r", '\r' -replace "`n", '\n'
        return @($type, $name)
    }
    foreach ($e in $all) {
        $id = $e.Current.AutomationId
        # P_ = one control, measured on its own. C_ = an item container: its items carry no
        # x:Name, so they have no AutomationId, and walking the container is the only way in.
        if ($id -notlike 'P_*' -and $id -notlike 'C_*') { continue }
        $seen[$id] = $true
        $r = Row $e
        $rows += "name|$id|$($r[0])|$($r[1])"
        # WARNING: reading Name alone cannot tell "the tooltip did nothing" apart from
        # "the tooltip went to HelpText" -- those are different answers with different fixes.
        # Only non-empty help text gets a row, so the count row below keeps a broken read
        # from looking exactly like "no tooltips anywhere".
        $help = $e.Current.HelpText
        if (-not [string]::IsNullOrEmpty($help)) { $rows += "help|$id|$help"; $helpCount++ }
        # WARNING: an AutoSuggestBox is a Group with a text box inside, and keyboard focus lands on
        # the text box -- that is what a screen reader reads. Measuring the Group alone would let a
        # nameless Group hide a named text box (or the other way round), so read the inner one too.
        if ($r[0] -eq 'Group') {
            $ec = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                [System.Windows.Automation.ControlType]::Edit)
            $inner = $e.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $ec)
            if ($null -ne $inner) { $ri = Row $inner; $rows += "inner|$id|$($ri[0])|$($ri[1])" } else { $rows += "inner|$id|[none]|-" }
        }
        if ($id -notlike 'C_*') { continue }
        # WARNING: ListView/GridView virtualize. An item that is not visible is never realized and
        # does not appear in the tree at all, so a MISSING item row means "not realized", never
        # "no name". That is why the containers in MainWindow.xaml are given a Height and only a
        # few items each. The [none] row below keeps "no items at all" from looking like clean.
        $kinds = @([System.Windows.Automation.ControlType]::ListItem,
                   [System.Windows.Automation.ControlType]::TreeItem,
                   [System.Windows.Automation.ControlType]::DataItem,
                   [System.Windows.Automation.ControlType]::TabItem,
                   [System.Windows.Automation.ControlType]::MenuItem)
        $items = @()
        foreach ($k in $kinds) {
            $cond = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $k)
            $items += @($e.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond))
        }
        $i = 0
        foreach ($it in $items) {
            $r = Row $it
            $rows += "item|$id[$i]|$($r[0])|$($r[1])"
            $i++
        }
        if ($i -eq 0) { $rows += "item|$id[none]|-|-" }
    }
    # WARNING -- this block measures a fact the WinUI name rule leans on: WinUI names the parts
    # of its OWN control templates, in code, with localized strings (NavigationViewBackButton ->
    # "Back", TabView's CloseButton -> "Close tab"). A project that restyles a system control
    # copies those part names, so judging such a part as nameless is a FALSE ALARM.
    #
    # Only parts with BOTH an id and a name are listed, and only ones that are not our own
    # probes. The count row keeps "read nothing" from reading as "the framework names nothing".
    $partCount = 0
    $bc = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)
    foreach ($b in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $bc)) {
        $pid2 = $b.Current.AutomationId
        $pnm = $b.Current.Name
        # KbStart/KbEnd are the keyboard walk's own start and end buttons, not framework parts.
        if ($pid2 -like 'P_*' -or $pid2 -like 'C_*' -or $pid2 -like 'Kb*' -or $pid2 -like 'Fc*') { continue }
        if ([string]::IsNullOrEmpty($pid2) -or [string]::IsNullOrEmpty($pnm)) { continue }
        # The pickers' FlyoutButton name trails the header, which differs per probe -- keep the
        # part name only, so the row does not move when an unrelated probe changes.
        if ($pid2 -eq 'FlyoutButton') { continue }
        $key = "part|$pid2|$pnm"
        if ($rows -notcontains $key) { $rows += $key; $partCount++ }
    }
    $rows += "part|[count]|$partCount framework-named"

    # Which probes have NO node in the UIA tree at all? That is the WinUI answer to WPF's
    # Wpf.HasPeer table, and it cannot be read from a row that is simply missing: a missing row
    # looks exactly like a probe nobody wrote (pit 98/99). So read the declared probes straight
    # out of MainWindow.xaml and say present/absent for each one, as a measured row.
    #
    # WARNING -- "absent" has a second cause. An element can be off the tree because it was never
    # realized, because it is collapsed, or because its size is zero, none of which is "no peer".
    # Every P_Peer* probe in MainWindow.xaml is therefore given a visible size. If you add one
    # without a size and it comes back absent, you measured your own layout, not WinUI.
    $declared = @(Select-String -Path (Join-Path $here 'MainWindow.xaml') -Pattern 'x:Name="(P_[A-Za-z0-9_]+|C_[A-Za-z0-9_]+)"' -AllMatches |
        ForEach-Object { $_.Matches } | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
    if ($declared.Count -eq 0) { Fail 'read 0 declared probes out of MainWindow.xaml -- the pattern is broken' }
    $absent = @($declared | Where-Object { -not $seen.ContainsKey($_) })
    foreach ($id in $absent) { $rows += "peer|$id|absent|-" }
    # The count row keeps "the walk found nothing" from reading as "nothing is absent".
    $rows += "peer|[count]|$($declared.Count) declared|$($absent.Count) absent"
    # The sizes are measured INSIDE the app (MainWindow.xaml.cs) and left in this file.
    # WARNING: do not go back to UIA's BoundingRectangle for this. The oracle window is opened
    # off the screen on purpose, and UIA reports an empty rectangle (IsOffscreen=True, width
    # -Infinity) for everything that is not on screen -- 10 of the 12 probes came back empty,
    # while two ComboBoxes happened to read, so the first run looked like "only ComboBox can be
    # measured" rather than "the instrument is wrong". ActualWidth/ActualHeight is the layout
    # result, is already in DIPs, and does not care where the window sits.
    if (-not (Test-Path $sizesPath)) { Fail "the app wrote no sizes file at $sizesPath -- MainWindow's SzHost.Loaded never ran" }
    $sizeLines = @(Get-Content $sizesPath | Where-Object { $_ -match '\S' })
    foreach ($line in $sizeLines) {
        $parts = $line -split '\|', 2
        $rows += "size|$($parts[0])|$($parts[1])"
        $sizeCount++
    }
    # Round thirteen: system styles. Same rule as the sizes: no file = SysHost.Loaded never ran, not "no probes".
    if (-not (Test-Path $sysPath)) { Fail "the app wrote no system-style file at $sysPath -- MainWindow's SysHost.Loaded never ran" }
    $sysCount = 0
    foreach ($line in @(Get-Content $sysPath -Encoding UTF8 | Where-Object { $_ -match '\S' })) { $rows += "sys|$line"; $sysCount++ }
    $rows += "sys|[count]|$sysCount measured"
    # Round nine: the keyboard. The app moves focus itself (REAL Tab presses, then Enter/Space on the probes that carry mouse handlers) and leaves the answers in a file.
    # It waits for this signal so that scrolling to the focused element cannot move which list
    # items are realized while the UIA walk above is still reading them.
    # WARNING: the keys go to the FOREGROUND window. The app checks that it is the foreground window
    # before every single key; if it is not, it stops and says so, and this script exits 2 --
    # a keyboard walk that silently went to somebody else's window would read as "nothing focusable".
    if (-not $NamesOnly) {
    Set-Content -Path $keysGoPath -Value 'go' -Encoding ASCII
    $waited = 0
    while (-not (Test-Path $keysPath) -and $waited -lt 120) { Start-Sleep -Milliseconds 500; $waited++ }
    if (-not (Test-Path $keysPath)) { Fail "the app wrote no keys file at $keysPath within 60s -- RunKeysAsync never finished" }
    $keyLines = @(Get-Content $keysPath -Encoding UTF8 | Where-Object { $_ -match '\S' })
    $keyError = $keyLines | Where-Object { $_ -like 'keys|error|*' } | Select-Object -First 1
    if ($keyError) { Fail "the keyboard round threw inside the app: $keyError" }
    if ($keyLines -contains 'keys|notForeground') { Fail 'the oracle window was not the foreground window, so no key was sent -- leave the machine alone while this runs and try again' }
    $tabCount = 0
    $actCount = 0
    $focusCount = 0
    foreach ($line in $keyLines) {
        $p = $line -split '\|'
        if ($p[0] -eq 'walk' -and $p[1] -eq 'tab') { $rows += "tab|$($p[2])|$($p[3])"; $tabCount++ }
        elseif ($p[0] -eq 'act') { $rows += $line; $actCount++ }
        elseif ($p[0] -eq 'focus') {
            # Round ten: the app counts changed pixels in the probe's own cell, unfocused vs focused.
            # Measured (2026-12-17): every probe is either exactly 0 or 293+, nothing in between, so the
            # frozen row is the class, not the count -- the count moves with DPI and font rendering,
            # the class does not. Anything in between is written out with its number so it shows up
            # as drift instead of being rounded into one side. "trace" (1-49 of 10800 pixels) is a few
            # stray pixels nobody would call a focus ring: a ToggleSwitch with FocusVisualPrimaryThickness=0
            # measured 8 -- the inner ring is a 1 px line hugging the track, almost all of it under the track.
            if ($p[2] -like 'changed=*') {
                $n = [int]($p[2] -replace 'changed=', '')
                $cls = if ($n -eq 0) { 'none' } elseif ($n -lt 50) { 'trace' } elseif ($n -ge 100) { 'visible' } else { "faint=$n" }
                $rows += "focus|$($p[1])|$cls"
            } else { $rows += "focus|$($p[1])|$($p[2])" }
            $focusCount++
        }
    }
    # The positive control: Enter on a plain Button must click it. If it did not, the injected keys
    # never arrived and every zero below is a lie (pit 2: a measurement with no positive control).
    if (-not ($keyLines | Where-Object { $_ -like 'act|P_KbActButton|enter|*click=1*' })) {
        Fail 'positive control failed: Enter did not click P_KbActButton, so the injected keys never arrived'
    }
    # Round ten's positive control: a plain Button must show a focus ring. If it does not, the capture
    # is broken and every "none" below is a lie (pit 2 again).
    if (-not ($rows -contains 'focus|P_FcButton|visible')) {
        Fail 'positive control failed: the default Button showed no focus visual, so the capture itself is broken'
    }
    $rows += "focus|[count]|$focusCount probes"
    $rows += "tab|[count]|$tabCount presses"
    $rows += "act|[count]|$actCount"
    }
    $rows += "help|[count]|$helpCount with help text"
    # Same reason as the help and peer counts: with no row of its own, "the walk never reached
    # the size probes" would look exactly like "there are no size probes".
    $rows += "size|[count]|$sizeCount measured"

    # Sort by the id first so a container and its items stay together, then by the whole row.
    $rows = $rows | Sort-Object @{Expression={$_.Split("|")[1] -replace "\[.*",""}}, @{Expression={$_}}
} finally {
    # Only ever the process this script started, by its own id.
    if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
}

if ($rows.Count -eq 0) {
    # An empty result looks exactly like a clean result -- never let it pass as one.
    Fail 'read 0 probes: every row is missing, so the tree walk itself is broken'
}

$header = Get-Content $factsPath -Encoding UTF8 -ErrorAction SilentlyContinue | Where-Object { $_ -like '#*' -or $_ -eq '' }

if ($Update) {
    $out = @($header) + @($rows)
    [IO.File]::WriteAllText($factsPath, (($out -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding $false))
    "wrote $($rows.Count) probe(s) to facts/winui-names.txt"
    exit 0
}

# The filter below must list EVERY row kind the walk emits. Measured (2026-12-17) by dropping
# size|* from it: the gate does not go quiet, it goes PERMANENTLY RED -- the frozen size rows
# stop being loaded, so all 14 measured ones show up as "measured only" on every run.
# That is the shape the constitution forbids for the opposite reason (a gate that always
# fires gets switched off), so a new row kind still has to be added here, not left out.
$want = @(Get-Content $factsPath -Encoding UTF8 | Where-Object { -not ($NamesOnly -and ($_ -like 'tab|*' -or $_ -like 'act|*' -or $_ -like 'focus|*')) } | Where-Object { $_ -like 'name|*' -or $_ -like 'inner|*' -or $_ -like 'item|*' -or $_ -like 'peer|*' -or $_ -like 'help|*' -or $_ -like 'part|*' -or $_ -like 'size|*' -or $_ -like 'sys|*' -or $_ -like 'tab|*' -or $_ -like 'act|*' -or $_ -like 'focus|*' })
# WARNING -- the one row that is not portable: P_ProgressRing's name comes from the FRAMEWORK, not
# from content and not from the author, and it is localized. Frozen here on a zh-TW display
# language as the Chinese for "Busy", with a trailing space. On an English machine expect "Busy "
# and a drift on that row alone; that is the display language, not a regression.
#
# This script DID record the display language as a compared row, to make that self-explanatory.
# It had to come out: across consecutive runs the reading flapped between zh-TW and en-US while
# the measured name stayed the Chinese one EVERY time, 41 rows against 41 with only the culture
# row differing. So the row was measuring this reader's own thread, not the app that produced the
# name -- noise, and a gate that reddens at random is the kind that gets switched off. Why it
# flaps is NOT known: six bare samples outside this script read zh-TW every time.
$diff = Compare-Object -ReferenceObject $want -DifferenceObject $rows
if ($diff) {
    "drift ($($want.Count) frozen, $($rows.Count) measured):"
    foreach ($d in $diff) { "  {0} {1}" -f $(if ($d.SideIndicator -eq '=>') { 'measured only:' } else { 'frozen only:  ' }), $d.InputObject }
    exit 1
}
"ok: $($rows.Count) probe(s), no drift"
exit 0

# WinUI 3 default-AutomationPeer names: start the oracle window, read its UIA tree from a client,
# print one row per probe, and compare with facts/winui-names.txt. -Update repastes the file.
#
# Three row kinds, and the third one exists because a missing row is not a readable answer:
#   name|<id>|<ControlType>|<Name>        one control, measured on its own
#   item|<id>[i]|<ControlType>|<Name>     an item inside a container (the container carries the id)
#   peer|<id>|absent|-
#   help|<id>|<HelpText>                  only when it is not empty; see the count row                    declared in MainWindow.xaml, NO node in the UIA tree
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
param([switch]$Update, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false

# exit 2 means "could not run", exit 1 means "the numbers moved". Write-Error with
# $ErrorActionPreference = 'Stop' throws, and a thrown script exits with 1 -- which would report
# a broken run as drift. So say it and exit explicitly. (XamlFit's corpus-freeze.mjs has the same note.)
function Fail([string]$message) { [Console]::Error.WriteLine($message); exit 2 }

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe  = Join-Path $here 'bin/Release/net10.0-windows10.0.19041.0/win-x64/winuioracle.exe'
$factsPath = Join-Path $here 'facts/winui-names.txt'

if (-not $NoBuild) {
    Write-Host 'building (MSB4062 at the end is expected -- see the csproj)...'
    & dotnet build $here -c Release *> $null
}
if (-not (Test-Path $exe)) { Fail "no exe at $exe -- the build failed for a real reason this time" }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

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
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                         [System.Windows.Automation.Condition]::TrueCondition)
    function Row([object]$e) {
        $type = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
        $name = $e.Current.Name
        if ([string]::IsNullOrEmpty($name)) { $name = '-' }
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
    $rows += "help|[count]|$helpCount with help text"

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

$want = @(Get-Content $factsPath -Encoding UTF8 | Where-Object { $_ -like 'name|*' -or $_ -like 'item|*' -or $_ -like 'peer|*' -or $_ -like 'help|*' })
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

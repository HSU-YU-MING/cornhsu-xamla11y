# WinUI 3 default-AutomationPeer names: start the oracle window, read its UIA tree from a client,
# print one row per probe, and compare with facts/winui-names.txt. -Update repastes the file.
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
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                         [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($e in $all) {
        $id = $e.Current.AutomationId
        if ($id -notlike 'P_*') { continue }
        $type = $e.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
        $name = $e.Current.Name
        if ([string]::IsNullOrEmpty($name)) { $name = '-' }
        $rows += "name|$id|$type|$name"
    }
    $rows = $rows | Sort-Object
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

$want = @(Get-Content $factsPath -Encoding UTF8 | Where-Object { $_ -like 'name|*' })
$diff = Compare-Object -ReferenceObject $want -DifferenceObject $rows
if ($diff) {
    "drift ($($want.Count) frozen, $($rows.Count) measured):"
    foreach ($d in $diff) { "  {0} {1}" -f $(if ($d.SideIndicator -eq '=>') { 'measured only:' } else { 'frozen only:  ' }), $d.InputObject }
    exit 1
}
"ok: $($rows.Count) probe(s), no drift"
exit 0

# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
<#
.SYNOPSIS
Runs the API trial against the service's kit on this computer, one area after the other.

.DESCRIPTION
A kit has a MariaDB of its own, so a run does not wait for the other tests. The script

  1. waits for the kit: one run at a time for each kit, told apart by the port of ApiAddress in its settings (mutex Global\OpmsApiTrialKit-<port>, held until the end);
  2. waits until fewer than two runs are going on this computer (mutexes Global\OpmsApiTrialRun-1 and -2), and checks the free memory;
  3. runs from a copy of the built test folder, so that a build in the checkout meets no open file;
  4. runs each area by itself, with a limit. An area that is still running after it is stopped (only the processes that this script started), and the kit is reset;
  5. removes the copy and frees the kit, whatever happened.

The result of each area is in the run's own folder, %TEMP%\opms-api-trial\<date-time-port>, as <area>-routed.txt, or <area>-routed-<user>.txt with -User; the logs are beside it. The script names the folder. See tests\ApiTrialTests\README.md. Build tests\ApiTrialTests first.

.PARAMETER Settings
The kit's settings file.

.PARAMETER Reset
The command line that puts the kit back to its start.

.PARAMETER Service
The commit of the service, for its list of known faults.

.PARAMETER ServiceCommand
A program or .cmd file that stops the kit's service with the argument stop, starts it with start, and comes back when that is done (0 when it worked). Without it the actions
that need the service away for a moment are not in the lists.

.PARAMETER Areas
The areas, comma-separated. Reads: what the program reads, both ways compared (tests\ApiTrialTests\README.md, "Reads"). Windows: every window of the program is opened with every area on
(docs\specs\complete-run.md; -Action: only what of the main window has these words; -Results with the folder of a run before goes on after it).
Clicks: the start of the program and the clicks that staff do most, each five times, with the requests and the milliseconds of each (the same document, "The clicks").

.PARAMETER Action
Only the actions (or reads) with these words in their names; several are separated by ;;. Of the reads, those with a word after ! are left out: "!Report, " is every read but
the reports. Such a run never counts as a pass.

.PARAMETER User
A user of the start, trial.dayslimit for example, who does everything. Without it each action has its own user.

.PARAMETER Refusals
Instead of comparing: before each save of an action, the same request is sent as -User (trial.nopermission or trial.oneclinic; the first when none is given), and must be refused.
The result, <area>-routed-refusals-<user>.txt, is for the developers of the service only: give -Results a folder that nobody else reads.

.PARAMETER Together
Instead of comparing: each save of an action that names an ETag is sent four times at the same moment, and only one may be taken. The result is <area>-routed-together.txt.

.PARAMETER WithoutClinics
Only with -Areas Reads: as in a practice without clinics. The preference is set for the run and back at its end. The result is Reads-routed-noclinics.txt.

.PARAMETER ReadsOn
The saves compared as ever, but the routed side also reads through the API, in every area that the release reads so. For one run of its own with -Results: a difference can then be a
read's as well as a save's. The signals (table signalod) are left out, as such a program writes none.

.PARAMETER WithoutDatabase
Only with -Areas Windows or Clicks: as the release without a database. The program signs in with a made-up Windows account, has no connection to a database, and whatever still asks one is refused.

.PARAMETER MinutesPerArea
No action begins after this many minutes; 15 minutes later the area is stopped. Default: 60.

.PARAMETER MinFreeGB
Free memory to begin with. Default: 5.

.PARAMETER WorkFolder
Where the copy goes. Default: %TEMP%\opms-api-trial.

.PARAMETER Results
The folder of the results and logs, for one run only. Default: a new one in %TEMP%\opms-api-trial.

.PARAMETER Unserved
Only with -Areas Windows: a file with the operations that this service does not have yet, one in each line, and a word about it behind a tab. The table marks them.
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)][string]$Settings,
	[Parameter(Mandatory = $true)][string]$Reset,
	[Parameter(Mandatory = $true)][string]$Service,
	[string]$ServiceCommand = '',
	[string]$Areas = 'Procedures,Patients,Appointments',
	[string]$Action = '',
	[string]$User = '',
	[switch]$Refusals,
	[switch]$Together,
	[switch]$WithoutClinics,
	[switch]$ReadsOn,
	[switch]$WithoutDatabase,
	[int]$MinutesPerArea = 60,
	[double]$MinFreeGB = 5,
	[string]$WorkFolder = (Join-Path $env:TEMP 'opms-api-trial'),
	[string]$Results = '',
	[string]$Unserved = ''
)
$ErrorActionPreference = 'Stop'
if ($ServiceCommand -and -not (Test-Path -LiteralPath $ServiceCommand -PathType Leaf)) { throw "-ServiceCommand: there is no file $ServiceCommand." }
if ($WithoutClinics -and $Areas -ne 'Reads') { throw '-WithoutClinics is only for -Areas Reads.' }
if ($WithoutDatabase -and $Areas -notin 'Windows', 'Clicks') { throw '-WithoutDatabase is only for -Areas Windows or Clicks.' }
if (($Refusals -or $Together) -and ($Areas -split ',') -match '^(Reads|Windows|Clicks)$') { throw 'Reads, Windows and Clicks take neither -Refusals nor -Together.' }
if ($ReadsOn -and ($Refusals -or $Together -or ($Areas -split ',') -match '^(Reads|Windows|Clicks)$')) { throw '-ReadsOn is only for the comparison of the saves.' }
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
. (Join-Path $root 'tools\Initialize-BuildEnvironment.ps1')
$vstest = Get-BuildToolPath -Tool VsTest -Toolset 2026
if (-not $vstest) { throw 'vstest.console.exe of Visual Studio 2026 was not found.' }
$built = Join-Path $root 'tests\ApiTrialTests\bin\Debug'
if (-not (Test-Path -LiteralPath (Join-Path $built 'ApiTrialTests.dll'))) { throw "Build tests\ApiTrialTests first: $built has no ApiTrialTests.dll." }

# Only this line of the settings is read here: the file has secrets.
$port = Get-Content -LiteralPath $Settings | Where-Object { $_ -match '^\s*ApiAddress\s*=.*:(\d+)\s*$' } | ForEach-Object { $Matches[1] } | Select-Object -First 1
if (-not $port) { throw 'The settings file has no ApiAddress=server:port.' }
$mutex = New-Object System.Threading.Mutex($false, "Global\OpmsApiTrialKit-$port")
$places = @(1, 2 | ForEach-Object { New-Object System.Threading.Mutex($false, "Global\OpmsApiTrialRun-$_") })
$place = -1
$copy = Join-Path $WorkFolder ('run-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$isTaken = $false
$isGood = $true
try {
	Write-Output 'Waiting for the kit...'
	try { $isTaken = $mutex.WaitOne() } catch [System.Threading.AbandonedMutexException] { $isTaken = $true }
	try { $place = [System.Threading.WaitHandle]::WaitAny([System.Threading.WaitHandle[]]$places) }
	catch [System.Threading.AbandonedMutexException] {
		$exception = $_.Exception
		while ($exception -isnot [System.Threading.AbandonedMutexException]) { $exception = $exception.InnerException }
		$place = $exception.MutexIndex
	}
	$freeGB = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
	Write-Output ('Kit {0} taken {1:HH:mm:ss}, {2:0.0} GB free' -f $port, (Get-Date), $freeGB)
	if ($freeGB -lt $MinFreeGB) { throw ('Not started: {0:0.0} GB of memory are free, {1} are needed.' -f $freeGB, $MinFreeGB) }
	if (-not $Results) { $Results = Join-Path $env:TEMP ('opms-api-trial\{0:yyyyMMdd-HHmmss}-{1}' -f (Get-Date), $port) }
	New-Item -ItemType Directory -Force $WorkFolder, $Results | Out-Null
	Write-Output "Results: $Results"
	Copy-Item -LiteralPath $built -Destination $copy -Recurse
	$env:OPMS_API_TRIAL = $Settings
	$env:OPMS_API_TRIAL_RESET = $Reset
	$env:OPMS_API_TRIAL_BUILD = $Service
	$env:OPMS_API_TRIAL_SERVICE_COMMAND = $ServiceCommand
	$env:OPMS_API_TRIAL_ACTION = $Action
	if ($Refusals -and -not $User) { $User = 'trial.allbutnamed' }
	$env:OPMS_API_TRIAL_USER = $User
	$env:OPMS_API_TRIAL_REFUSALS = if ($Refusals) { '1' } else { '' }
	$env:OPMS_API_TRIAL_TOGETHER = if ($Together) { '1' } else { '' }
	$env:OPMS_API_TRIAL_WITHOUT_CLINICS = if ($WithoutClinics) { '1' } else { '' }
	$env:OPMS_API_TRIAL_READS_ON = if ($ReadsOn) { '1' } else { '' }
	if ($ReadsOn) { Write-Output 'The routed side reads through the API too (-ReadsOn).' }
	$ending = if ($Together) { 'routed-together' } elseif ($Refusals) { "routed-refusals-$User" } elseif ($User) { "routed-$User" } else { 'routed' }
	if ($WithoutClinics) { $ending += '-noclinics' }
	$env:OPMS_API_TRIAL_MINUTES = "$MinutesPerArea"
	$env:OPMS_API_TRIAL_RESULTS = $Results
	$env:OPMS_API_TRIAL_ROOT = $root
	$env:OPMS_API_TRIAL_UNSERVED = $Unserved
	$env:OPMS_API_TRIAL_WITHOUT_DATABASE = if ($WithoutDatabase) { '1' } else { '' }
	$env:VSTEST_TELEMETRY_OPTEDIN = ''
	$env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'
	foreach ($area in ($Areas -split ',')) {
		$env:OPMS_API_TRIAL_AREAS = $area
		$env:OPMS_API_TRIAL_READS = if ($area -ne 'Reads') { '' } elseif ($Action) { $Action } else { 'all' }
		$tests = if ($area -eq 'Reads') { 'ApiTrialTests.ReadsRoutedTests' } elseif ($area -in 'Windows', 'Clicks') { "ApiTrialTests.WindowsRoutedTests.${area}_ThroughTheApi" } else { 'ApiTrialTests.RoutedTests' }
		$log = Join-Path $Results "$area-$ending.log"
		$result = Join-Path $Results "$area-$ending.txt"
		if (Test-Path -LiteralPath $result) { Remove-Item -LiteralPath $result -Force -Confirm:$false }
		$started = Get-Date
		$process = Start-Process -FilePath $vstest -WorkingDirectory $copy -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err" -ArgumentList @(
			('"' + (Join-Path $copy 'ApiTrialTests.dll') + '"'), '/Platform:x64', '"/logger:console;verbosity=normal"', ('"/logger:trx;LogFileName=' + $area + '.trx"'), ('"/ResultsDirectory:' + $Results + '"'), "/TestCaseFilter:FullyQualifiedName~$tests")
		$null = $process.Handle   # keeps the exit code readable
		if (-not $process.WaitForExit(($MinutesPerArea + 15) * 60000)) {
			& taskkill.exe /PID $process.Id /T /F | Out-Null
			Write-Output "$area STOPPED after $($MinutesPerArea + 15) minutes: see how far it came in $area-$ending.txt. The kit is reset."
			& cmd.exe /d /s /c "`"$Reset`"" | Out-Null
			$isGood = $false
			continue
		}
		$minutes = ((Get-Date) - $started).TotalMinutes
		# An area that was not run ends without a failure: only the result says GOOD.
		$state = 'API trial, ' + $area + ': no result, see ' + $log
		if (Test-Path -LiteralPath $result) { $state = Get-Content -LiteralPath $result -TotalCount 2 | Select-Object -Last 1 }
		Write-Output ('{0} (exit {1}, {2:0.0} minutes)' -f $state, $process.ExitCode, $minutes)
		if ($process.ExitCode -ne 0 -or $state -notmatch ': GOOD$') { $isGood = $false }
	}
}
finally {
	# A test host that has just ended may hold its folder for a moment.
	for ($i = 0; $i -lt 20 -and (Test-Path -LiteralPath $copy); $i++) {
		Remove-Item -LiteralPath $copy -Recurse -Force -Confirm:$false -ErrorAction SilentlyContinue
		if (Test-Path -LiteralPath $copy) { Start-Sleep -Milliseconds 500 }
	}
	if ($place -ge 0) { $places[$place].ReleaseMutex() }
	if ($isTaken) { $mutex.ReleaseMutex() }
	Write-Output "DONE ok=$isGood"
}
if (-not $isGood) { exit 1 }

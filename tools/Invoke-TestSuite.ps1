<#
.SYNOPSIS
Runs one test assembly with vstest: in several processes at the same time when its project has a TestParts.txt, else in one.

.DESCRIPTION
Tests that change statics, show windows or use one scratch database take turns inside a process, whatever the computer could do. In processes of
their own they cannot meet. TestParts.txt, beside the project file, names the test classes of each process but the last ("<number> <full name of
the class>"; # begins a comment). The last process runs every class that the file does not name, so no test can be left out: a new class needs
nothing.

The output is that of all processes, one after the other, and at its end one summary like vstest's own ("Total tests:", "Passed:", "Failed:",
"Skipped:", "Total time:") with the sums. The exit code is 0 only when every process ended with 0 and ran a test.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Invoke-TestSuite.ps1 -Dll tests\OpenPmsApiTests\bin\Debug\OpenPmsApiTests.dll -VsTest "...\vstest.console.exe"
#>
param(
	[Parameter(Mandatory)][string]$Dll,
	[Parameter(Mandatory)][string]$VsTest,
	[ValidateSet('x86', 'x64')][string]$Platform = 'x64',
	# As vstest's /logger, e.g. 'console;verbosity=normal' for a line and the time of each test.
	[string]$Logger = '',
	# Default: TestParts.txt of the folder above bin that holds the project.
	[string]$Parts = ''
)
$ErrorActionPreference = 'Stop'

# The filters of the processes: one for each number of the file, then one for every class that it does not name.
function Get-PartFilters([string[]]$Lines) {
	$byPart = @{}
	$seen = @{}
	foreach ($line in $Lines) {
		$text = ($line -replace '#.*$', '').Trim()
		if (-not $text) { continue }
		$m = [regex]::Match($text, '^(\d+)\s+([\w.+]+)$')
		if (-not $m.Success) { throw "TestParts.txt: '$line' is not a number and the full name of a class." }
		$class = $m.Groups[2].Value
		if ($seen.ContainsKey($class)) { throw "TestParts.txt names $class twice: its tests would run twice." }
		$seen[$class] = $true
		$part = [int]$m.Groups[1].Value
		if (-not $byPart.ContainsKey($part)) { $byPart[$part] = @() }
		$byPart[$part] += $class
	}
	$filters = @(foreach ($part in ($byPart.Keys | Sort-Object)) { ($byPart[$part] | ForEach-Object { "ClassName=$_" }) -join '|' })
	if ($seen.Count -gt 0) { $filters += (($seen.Keys | Sort-Object | ForEach-Object { "ClassName!=$_" }) -join '&') }
	return $filters
}

$Dll = (Resolve-Path -LiteralPath $Dll).Path
if (-not $Parts) {
	$folder = Split-Path $Dll
	while ($folder -and (Split-Path $folder -Leaf) -ne 'bin') { $folder = Split-Path $folder }
	if ($folder) { $Parts = Join-Path (Split-Path $folder) 'TestParts.txt' }
}
$filters = @(if ($Parts -and (Test-Path -LiteralPath $Parts -PathType Leaf)) { Get-PartFilters (Get-Content -LiteralPath $Parts) } else { '' })

$start = Get-Date
$folderLogs = Join-Path $env:TEMP ('opms-test-parts-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $folderLogs | Out-Null
$runs = @()
$exit = 0
$sums = [ordered]@{ 'Total tests' = 0; 'Passed' = 0; 'Failed' = 0; 'Skipped' = 0 }
try {
	foreach ($filter in $filters) {
		$arguments = @("`"$Dll`"", "/Platform:$Platform")
		if ($Logger) { $arguments += "`"/logger:$Logger`"" }
		if ($filter) { $arguments += "`"/TestCaseFilter:$filter`"" }
		$log = Join-Path $folderLogs "$($runs.Count + 1).log"
		$process = Start-Process -FilePath $VsTest -ArgumentList $arguments -WorkingDirectory (Split-Path $Dll) -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError ($log + '.err')
		$null = $process.Handle  # cache the handle so ExitCode is available after the process exits
		$runs += [pscustomobject]@{ Number = $runs.Count + 1; Process = $process; Log = $log }
	}
	foreach ($run in $runs) {
		$run.Process.WaitForExit()
		$code = $run.Process.ExitCode
		$text = (Get-Content -LiteralPath $run.Log -Raw) + (Get-Content -LiteralPath ($run.Log + '.err') -Raw)
		# The last summary counts; its lines are printed so that nobody takes them for the whole suite's.
		$summary = [regex]::Matches($text, '(?ms)^Total tests:[ \t]*(\d+).*?^[ \t]*Total time:[^\r\n]*')
		$total = 0
		if ($summary.Count -gt 0) {
			$last = $summary[$summary.Count - 1]
			$total = [int]$last.Groups[1].Value
			$sums['Total tests'] += $total
			foreach ($kind in @('Passed', 'Failed', 'Skipped')) {
				$count = [regex]::Match($last.Value, "(?m)^[ \t]+${kind}:[ \t]*(\d+)")
				if ($count.Success) { $sums[$kind] += [int]$count.Groups[1].Value }
			}
			$text = $text.Remove($last.Index, $last.Length)
		}
		Write-Output "==== Process $($run.Number) of $($runs.Count)"
		Write-Output $text.TrimEnd()
		if ($summary.Count -gt 0) { Write-Output ("Process $($run.Number): " + (($last.Value -split '\r?\n' | ForEach-Object { $_.Trim() }) -join ', ')) }
		if ($code -ne 0) { $exit = $code }
		if ($total -eq 0) {
			Write-Output "Process $($run.Number) ran no test, or ended before its summary: the suite has not run whole."
			if ($exit -eq 0) { $exit = 1 }
		}
	}
	Write-Output ''
	Write-Output "Total tests: $($sums['Total tests'])"
	foreach ($kind in @('Passed', 'Failed', 'Skipped')) { if ($sums[$kind] -gt 0) { Write-Output "     ${kind}: $($sums[$kind])" } }
	Write-Output (' Total time: {0} Minutes' -f ((Get-Date) - $start).TotalMinutes.ToString('0.0000', [Globalization.CultureInfo]::InvariantCulture))
}
finally {
	# Stopped before its end (Ctrl+C, an error): its own processes end with it.
	foreach ($run in $runs) { if (-not $run.Process.HasExited) { & taskkill.exe /T /F /PID $run.Process.Id 2>&1 | Out-Null } }
	Remove-Item -LiteralPath $folderLogs -Recurse -Force -ErrorAction SilentlyContinue
}
exit $exit

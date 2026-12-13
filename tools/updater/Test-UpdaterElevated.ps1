<#
.SYNOPSIS
The updater service's end-to-end check (UPDATE-SVC, docs/specs/update-service.md section 10), for the owner to run elevated on a test
computer. Never on a computer that runs the program: it refuses one.

.DESCRIPTION
Runs the Elevated test of tests\UpdaterServiceTests (ElevatedEndToEndTests), which:
  1. copies the built program (OpenPmsDental\bin\Debug) into "C:\Program Files\Open PMS - Dental E2E" and makes a scratch database
     updsvc_e2e on MariaDB 127.0.0.1:3306 (root, blank password) with only the two tables the updater reads;
  2. runs "OpenPmsDentalUpdater.exe install-quiet" and checks the service (LocalSystem, its path, its access list), the Updater folder's
     access list, and the pipe's "status" answer;
  3. makes the release key with the signer helper (a machine key in the TPM, else the software provider, that cannot be exported);
  4. publishes a signed release of the folder (version 99.0) with the key row, and checks that the service refuses it before trust;
  5. runs the trust step: a question shows the key's fingerprint; answer Yes;
  6. has the service install the release, and checks it was installed; the program then starts against the scratch database and reports
     that it is not a practice database: close it;
  7. changes the published manifest and checks that the service refuses it.
Everything it made is removed at the end: the service, the trusted key, the release key, the test folder and the database.

Build first (from the repository root): the program (OpenPmsDental\OpenPmsDental.csproj) and tests\UpdaterServiceTests, Debug | x64.

.EXAMPLE
Start-Process powershell -Verb RunAs -ArgumentList '-NoProfile -ExecutionPolicy Bypass -File tools\updater\Test-UpdaterElevated.ps1'

.NOTES
Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#>
param(
	# The repository root; the default is two folders above this script.
	[string]$Root = ''
)
$ErrorActionPreference = 'Stop'
if ($Root -eq '') { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
	throw 'Run this elevated (as administrator).'
}
# A test computer only: no program folder, no updater service.
$programFiles = [Environment]::GetFolderPath('ProgramFiles')
if (Test-Path (Join-Path $programFiles 'Open PMS - Dental')) {
	throw 'Open PMS - Dental is installed on this computer. Run this check on a test computer only.'
}
if (Get-Service -Name 'OpenPmsDentalUpdater' -ErrorAction SilentlyContinue) {
	throw 'An updater service is installed on this computer. Run this check on a test computer only.'
}
$build = Join-Path $Root 'OpenPmsDental\bin\Debug'
if (-not (Test-Path (Join-Path $build 'OpenPmsDentalUpdater.exe'))) {
	throw "Build the program first: $build has no OpenPmsDentalUpdater.exe."
}
$testDll = Join-Path $Root 'tests\UpdaterServiceTests\bin\Debug\UpdaterServiceTests.dll'
if (-not (Test-Path $testDll)) {
	throw "Build tests\UpdaterServiceTests first: $testDll is missing."
}
$vstest = Get-ChildItem -Path "${env:ProgramFiles(x86)}\Microsoft Visual Studio", "$env:ProgramFiles\Microsoft Visual Studio" -Recurse -Filter vstest.console.exe -ErrorAction SilentlyContinue |
	Sort-Object FullName -Descending | Select-Object -First 1
if ($null -eq $vstest) { throw 'vstest.console.exe was not found (Visual Studio or its Build Tools).' }

Write-Host 'The trust step will ask whether to trust the new release key: answer Yes.'
Write-Host 'After the update the program starts against the scratch database and reports it: close it.'
$env:OPMS_UPDATER_ELEVATED = '1'
$env:OPMS_UPDATER_E2E_BUILD = $build
try {
	& $vstest.FullName $testDll '/TestCaseFilter:TestCategory=Elevated' '/Platform:x64' '/logger:console;verbosity=detailed'
	$exitCode = $LASTEXITCODE
}
finally {
	Remove-Item Env:\OPMS_UPDATER_ELEVATED -ErrorAction SilentlyContinue
	Remove-Item Env:\OPMS_UPDATER_E2E_BUILD -ErrorAction SilentlyContinue
}
if ($exitCode -ne 0) {
	Write-Host "The check failed (vstest exit code $exitCode). The updater's log is in $env:ProgramData\OpenPMS-Dental\Logger\Updater."
	exit $exitCode
}
Write-Host 'The updater end-to-end check passed.'

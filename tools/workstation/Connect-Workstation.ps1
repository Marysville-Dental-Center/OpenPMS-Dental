# Connects a computer with the practice's OpenPMS API server, from the folder that the server made for the workstations (docs/specs/public-install.md, section 3).
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#
# connect.cmd beside it runs it, as an administrator, with Windows PowerShell 5.1. The folder has:
#   address.txt       one line: the server's name, or name:port
#   office-ca.pem     the certificate of the practice's authority
#   workstation.pfx   the workstations' certificate with its key
#   secrets.txt       one line: PfxPassword=... (UTF-8), which goes to the connection settings tool by the file's name and is never shown
#   OpenPmsDental-<version>-Setup.exe   only if the program is to be installed too where it is missing
#   vc_redist.x64.exe                   only for computers without internet: Microsoft's Visual C++ runtime, which the program needs. Elsewhere it is downloaded from Microsoft where it is missing
# Nothing is asked and nothing is typed. It can be run again at any time. A computer that is connected already stays as it is unless the server of this folder is right.
# -Other (connect.cmd /other): also when this computer is connected with the server of another authority.
#
# Exit code: 0 connected, and the program gets through; 1 not an administrator; 2 the folder is not complete; 3 the program is missing or its setup failed;
# 4 the installed version can't be connected this way; 5 the connection could not be set up; 6 not ready: the program itself, or
# its ordinary users, don't get through; 7 connected with another practice's server, and nothing was changed;
# 8 Microsoft's Visual C++ runtime is missing or too old and could not be installed; 9 this script failed.
# "Nothing was changed" means Open PMS and its settings: the runtime may have been installed by then.
[CmdletBinding()]
param([string]$Folder='',[switch]$Other)
Set-StrictMode -Version 2.0

$script:FirstWithServer=[Version]'1.0'
# The one component of Microsoft that the program needs, at least as new as the tools that the program is built with (Microsoft's rule): an older one lacks files. Without it the program starts, and windows that draw
# with it fail later. A silent setup leaves it out without an exit code of its own.
$script:RuntimeMinimum=[Version]'14.44'
$script:RuntimeName='Microsoft Visual C++ 2015-2022 Redistributable (x64)'
$script:RuntimeFile='vc_redist.x64.exe'
$script:RuntimeUrl='https://aka.ms/vs/17/release/vc_redist.x64.exe'

# What is done with the computer; the tests have their own.
function New-Computer {
	return @{
		IsAdministrator={ (New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) }
		# The program folder: where setup installed it, else the usual place. '' when the program isn't there.
		FindProgram={
			$folders=@()
			$root=[Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine,[Microsoft.Win32.RegistryView]::Registry64)
			try {
				$key=$root.OpenSubKey('SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{D5640A25-F302-4CAD-96DC-84AAA8B22F98}_is1')
				if($null -ne $key) { $folders+=[string]$key.GetValue('InstallLocation'); $key.Dispose() }
			}
			finally { $root.Dispose() }
			$folders+=Join-Path $env:ProgramW6432 'Open PMS - Dental'
			foreach($folder in $folders) { if($folder -ne '' -and (Test-Path -LiteralPath (Join-Path $folder 'OpenPmsDental.exe') -PathType Leaf)) { return $folder.TrimEnd('\') } }
			return ''
		}
		GetVersion={ param([string]$programFolder) [string][System.Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $programFolder 'OpenPmsDental.exe')).ProductVersion }
		# Whether the installed version can do what this script asks: its settings tool has the switch /connectother, by whatever number the version goes.
		KnowsConnect={
			param([string]$programFolder)
			$path=Join-Path $programFolder 'OpenPmsDentalDbSettings.dll'
			if(-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $false }
			$word=-join ('connectother'.ToCharArray() | ForEach-Object { "$_`0" })
			return [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($path)).IndexOf($word,[StringComparison]::Ordinal) -ge 0
		}
		# The newest runtime that is here, or $null: where the setup looks for it, in both views of the registry.
		GetRuntime={
			$newest=$null
			foreach($view in [Microsoft.Win32.RegistryView]::Registry64,[Microsoft.Win32.RegistryView]::Registry32) {
				$root=[Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine,$view)
				try {
					$key=$root.OpenSubKey('SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64')
					if($null -ne $key) {
						if($key.GetValue('Installed') -eq 1) {
							$version=New-Object Version ([int]$key.GetValue('Major',0)),([int]$key.GetValue('Minor',0))
							if($null -eq $newest -or $version -gt $newest) { $newest=$version }
						}
						$key.Dispose()
					}
				}
				finally { $root.Dispose() }
			}
			return $newest
		}
		Download={
			param([string]$url,[string]$path)
			[Net.ServicePointManager]::SecurityProtocol=[Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
			$ProgressPreference='SilentlyContinue'
			Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $path -TimeoutSec 300 -ErrorAction Stop
		}
		# Whether the file is Microsoft's own installer of this runtime, and not only any file that Microsoft has signed.
		IsRuntimeSetup={
			param([string]$file)
			$signature=Get-AuthenticodeSignature -LiteralPath $file
			if($signature.Status -ne 'Valid' -or -not (Test-SubjectOfMicrosoft $signature.SignerCertificate.SubjectName)) { return $false }
			# The signature covers these names.
			$version=[System.Diagnostics.FileVersionInfo]::GetVersionInfo($file)
			return $version.OriginalFilename -eq 'VC_redist.x64.exe' -and $version.ProductName -cmatch '^Microsoft Visual C\+\+ .*Redistributable \(x64\)'
		}
		# A new folder where only administrators can write: what is checked there is what runs.
		FolderForRuntime={ Join-Path $env:ProgramW6432 ('opms_runtime_'+[Guid]::NewGuid().ToString('N')) }
		# Runs a program to its end; its exit code, or -1 when it does not end in time.
		Run={
			param([string]$file,[string]$arguments,[int]$minutes)
			$process=Start-Process -FilePath $file -ArgumentList $arguments -PassThru -ErrorAction Stop
			[void]$process.Handle
			if(-not $process.WaitForExit($minutes*60000)) { $process.Kill(); return -1 }
			return $process.ExitCode
		}
	}
}

function ConvertTo-ReleaseVersion([string]$text) {
	if($text -match '^\s*(\d{1,4}(\.\d{1,4}){1,3})(\s|\+|$)') { return [Version]$Matches[1] }
	return $null
}

# The last line that a program wrote into its log, without the time and its own name.
function Read-LastLine([string]$path) {
	if(-not (Test-Path -LiteralPath $path -PathType Leaf)) { return '' }
	return ([IO.File]::ReadAllText($path).Trim() -replace '^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d \S+ exit=\d+ ','')
}

# The four files, or $null after saying what is missing.
function Read-ConnectionFolder([string]$folder) {
	$files=@{ Address='address.txt'; Ca='office-ca.pem'; Pfx='workstation.pfx'; Secrets='secrets.txt' }
	foreach($name in @($files.Keys | Sort-Object)) {
		$path=Join-Path $folder $files[$name]
		if(-not (Test-Path -LiteralPath $path -PathType Leaf)) { Write-Host "The folder is not complete: $($files[$name]) is missing in $folder."; return $null }
		if((Get-Item -LiteralPath $path).Length -gt 65536) { Write-Host "$($files[$name]) is too large to be what it should be."; return $null }
		$files[$name]=$path
	}
	$address=([IO.File]::ReadAllText($files.Address)).Trim()
	if($address -notmatch '^[A-Za-z0-9]([A-Za-z0-9.-]*[A-Za-z0-9])?(:\d{1,5})?$') { Write-Host 'address.txt must have one line: the name of the server, or name:port, without https://.'; return $null }
	$files.Address=$address
	return $files
}

# The organization of a certificate's subject, whole: a name that only contains Microsoft's is another one.
function Test-SubjectOfMicrosoft([Security.Cryptography.X509Certificates.X500DistinguishedName]$subject) {
	return ($subject.Format($true) -split "\r?\n") -ccontains 'O=Microsoft Corporation'
}

function Test-Runtime([hashtable]$Computer) {
	$version=& $Computer.GetRuntime
	return $null -ne $version -and $version -ge $script:RuntimeMinimum
}

$script:IsRestartNeeded=$false

# Installs the runtime where it is missing or too old, from the file in the folder, else from Microsoft. '' when it is here, else the reason why not.
function Add-Runtime([hashtable]$Computer,[string]$From) {
	if(Test-Runtime $Computer) { return '' }
	$folder=& $Computer.FolderForRuntime
	$copy=Join-Path $folder $script:RuntimeFile
	$isStillRunning=$false
	try {
		[void][IO.Directory]::CreateDirectory($folder)
		$file=Join-Path $From $script:RuntimeFile
		if(Test-Path -LiteralPath $file -PathType Leaf) {
			if((Get-Item -LiteralPath $file).Length -gt 200MB) { return "$script:RuntimeFile in this folder is too large to be Microsoft's installer." }
			# The bytes alone: a copied file would keep the mark of a download, and Windows then asks before it starts.
			[IO.File]::WriteAllBytes($copy,[IO.File]::ReadAllBytes($file))
		}
		else {
			Write-Host "Downloading $script:RuntimeName from Microsoft. Where the internet is blocked, this can take up to 5 minutes to end."
			try { [void](& $Computer.Download $script:RuntimeUrl $copy) }
			catch { return "It could not be downloaded from Microsoft: $($_.Exception.GetBaseException().Message)" }
		}
		if(-not (& $Computer.IsRuntimeSetup $copy)) { return "$script:RuntimeFile is not Microsoft's installer of this runtime, or its signature is not valid, so it was not started." }
		Write-Host "Installing $script:RuntimeName..."
		$code=& $Computer.Run $copy '/install /quiet /norestart' 20
		# Its own helper may go on: the folder is not pulled away from under it.
		$isStillRunning=$code -eq -1
		if(Test-Runtime $Computer) {
			if($code -eq 3010 -or $code -eq 1641) { $script:IsRestartNeeded=$true }
			return ''
		}
		if($isStillRunning) { return 'Its installer did not end within 20 minutes. Restart this computer and run this again.' }
		if($code -eq 1618) { return 'Windows is installing something else at the moment. Run this again in a few minutes.' }
		$version=& $Computer.GetRuntime
		if($null -ne $version -and ($code -eq 0 -or $code -eq 3010 -or $code -eq 1641)) { return "$script:RuntimeFile was installed, and the runtime is still version $version, which is too old. Take a newer file." }
		return "Its installer ended with exit code $code."
	}
	finally { if(-not $isStillRunning) { Remove-Item -LiteralPath $folder -Recurse -Force -ErrorAction SilentlyContinue } }
}

function Write-RuntimeMissing([string]$reason) {
	Write-Host "NOT CONNECTED. Open PMS needs $script:RuntimeName, version $script:RuntimeMinimum or later, and this computer does not have it. Nothing of Open PMS was changed."
	Write-Host $reason
	Write-Host "If this computer has no internet: download it on another one from $script:RuntimeUrl, put the file $script:RuntimeFile into this folder, and run this again."
}

function Invoke-ConnectWorkstation([hashtable]$Computer,[string]$From,[bool]$IsOther) {
	if(-not (& $Computer.IsAdministrator)) {
		Write-Host 'This needs an administrator: right-click connect.cmd and choose "Run as administrator".'
		Write-Host 'Nothing was changed.'
		return 1
	}
	$files=Read-ConnectionFolder $From
	if($null -eq $files) { Write-Host 'Nothing was changed. Have the server make the folder again.'; return 2 }

	$program=& $Computer.FindProgram
	$changed='Nothing was changed.'
	if($program -eq '') {
		$setups=@(Get-ChildItem -LiteralPath $From -Filter 'OpenPmsDental-*-Setup.exe' -File)
		if($setups.Count -ne 1) {
			Write-Host 'Open PMS is not installed on this computer. Install it first, or put its setup (one file, OpenPmsDental-<version>-Setup.exe) into this folder. Then run this again.'
			return 3
		}
		$versionSetup=ConvertTo-ReleaseVersion ($setups[0].Name -replace '^OpenPmsDental-','' -replace '-Setup\.exe$','')
		if($null -eq $versionSetup -or $versionSetup -lt $script:FirstWithServer) {
			Write-Host "$($setups[0].Name) is a version that works without a server, so it was not installed. Put the setup of a newer version into this folder."
			return 3
		}
		$reason=Add-Runtime $Computer $From
		if($reason -ne '') { Write-RuntimeMissing $reason; return 8 }
		Write-Host "Installing Open PMS ($($setups[0].Name)). This takes a few minutes."
		# A downloaded file's mark goes: Windows would ask before the setup starts.
		Unblock-File -LiteralPath $setups[0].FullName -ErrorAction SilentlyContinue
		$code=& $Computer.Run $setups[0].FullName '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-' 30
		$program=& $Computer.FindProgram
		if($code -ne 0 -or $program -eq '') { Write-Host "The setup did not finish (exit code $code). Run it by hand to see why."; return 3 }
		$changed='Open PMS was installed, and not connected.'
	}
	$versionText=& $Computer.GetVersion $program
	$version=ConvertTo-ReleaseVersion $versionText
	if($null -eq $version -or $version -lt $script:FirstWithServer) {
		Write-Host "Open PMS $versionText is installed here. It works with the practice's own database and uses this computer's certificate for that. $changed"
		Write-Host 'Connect this computer after it has a version that works through the server.'
		return 4
	}
	if(-not (& $Computer.KnowsConnect $program)) {
		Write-Host "Open PMS $versionText is installed here, which cannot be connected from this folder. $changed"
		Write-Host 'Update it first, or connect it with OpenPmsDentalDbSettings.exe in the program folder.'
		return 4
	}
	# Also where the program is there already: a silent setup may have left the runtime out.
	$reason=Add-Runtime $Computer $From
	if($reason -ne '') { Write-RuntimeMissing $reason; return 8 }

	$folderLog=Join-Path ([IO.Path]::GetTempPath()) ('opms_connect_'+[Guid]::NewGuid().ToString('N'))
	[void][IO.Directory]::CreateDirectory($folderLog)
	try {
		Write-Host "Connecting with $($files.Address)..."
		$log=Join-Path $folderLog 'settings.log'
		$arguments='/silent '+$(if($IsOther) { '/connectother' } else { '/connect' })+' /apiaddress='+$files.Address+' /ca="'+$files.Ca+'" /pfx="'+$files.Pfx+'" /secretsfile="'+$files.Secrets+'" /log="'+$log+'"'
		$code=& $Computer.Run (Join-Path $program 'OpenPmsDentalDbSettings.exe') $arguments 5
		$lineTool=Read-LastLine $log
		if($code -eq 9) {
			Write-Host 'NOT CONNECTED: this computer is connected with another server.'
			if($lineTool -ne '') { Write-Host $lineTool }
			Write-Host 'If it is to change over to the server of this folder, run: connect.cmd /other'
			return 7
		}
		if($code -ne 0 -and $code -ne 8) {
			Write-Host 'NOT CONNECTED.'
			Write-Host $(switch($code) {
				4 { 'The server did not answer as it should. Is it running, are its name and port right, and has it registered this certificate?' }
				2 { 'One of the files in the folder cannot be used.' }
				5 { 'A certificate was refused.' }
				-1 { 'The connection settings tool did not end.' }
				default { "The connection settings could not be saved (exit code $code)." }
			})
			if($lineTool -ne '') { Write-Host $lineTool }
			return 5
		}
		# The settings are right. Whether the PROGRAM finds them and gets through is a question of its own, and only the program can answer it.
		$log=Join-Path $folderLog 'start.log'
		$codeStart=& $Computer.Run (Join-Path $program 'OpenPmsDental.exe') ('/check-start /log="'+$log+'"') 5
		$line=Read-LastLine $log
		if($codeStart -ne 0 -or $line -eq '') {# a good answer always has its line
			Write-Host 'NOT READY. The connection is set up and the server answers, but Open PMS itself would not start here:'
			Write-Host $(if($line -ne '') { $line } else { "no answer (exit code $codeStart)." })
			return 6
		}
		if($code -eq 8) {
			Write-Host 'NOT READY FOR EVERYBODY. The connection is set up, and Open PMS gets through for an administrator. The people who work here may not get through:'
			Write-Host $lineTool
			return 6
		}
		Write-Host 'CONNECTED.'
		Write-Host $line
		if($lineTool -ne '') { Write-Host $lineTool }# what was saved, and what the tool left behind, if anything
		if($script:IsRestartNeeded) { Write-Host 'Restart this computer before Open PMS is used: Windows puts the runtime in place only then.' }
		return 0
	}
	finally { Remove-Item -LiteralPath $folderLog -Recurse -Force -ErrorAction SilentlyContinue }
}

if($MyInvocation.InvocationName -ne '.') {
	try {
		if($Folder -eq '') { $Folder=$PSScriptRoot }
		$code=Invoke-ConnectWorkstation (New-Computer) $Folder.TrimEnd('\') $Other.IsPresent
	}
	catch {
		Write-Host "This could not be finished: $($_.Exception.GetBaseException().Message)"
		$code=9
	}
	Write-Host ''
	Write-Host 'Whoever has this folder can speak to the server as Open PMS does. Take it away again, and delete it when all computers are connected.'
	exit $code
}

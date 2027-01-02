# Connects a computer with the practice's OpenPMS API server, from the folder that the server made for the workstations (docs/specs/public-install.md, section 3).
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#
# connect.cmd beside it runs it, as an administrator, with Windows PowerShell 5.1. The folder has:
#   address.txt       one line: the server's name, or name:port
#   office-ca.pem     the certificate of the practice's authority
#   workstation.pfx   the workstations' certificate with its key
#   secrets.txt       one line: PfxPassword=... (UTF-8), which goes to the connection settings tool by the file's name and is never shown
#   OpenPmsDental-<version>-Setup.exe   only if the program is to be installed too, where it is missing or where a version before 1.0 is
#   vc_redist.x64.exe                   only for computers without internet: Microsoft's Visual C++ runtime, which the program needs. Elsewhere it is downloaded from Microsoft where it is missing
# Nothing is asked and nothing is typed. It can be run again at any time. A computer that is connected already stays as it is unless the server of this folder is right.
# -Other (connect.cmd /other): also when this computer is connected with the server of another authority.
# -Look (connect.cmd /look): changes nothing, needs no administrator, and says what would stand in the way on this computer (docs/specs/move-an-existing-practice.md, section 4.1). It can be used
# weeks before, with only the two scripts in the folder.
# -Back (connect.cmd /back): puts the version before 1.0 back that this script or its setup replaced, with the connection to the practice's old database, as long as that is kept (30 days, or until the next
# release). It needs the setup of that version in the folder, and none of the other files.
#
# Exit code: 0 connected, and the program gets through; 1 not an administrator; 2 the folder is not complete; 3 the program is missing or its setup failed;
# 4 the installed version can't be connected this way; 5 the connection could not be set up; 6 not ready: the program itself, or
# its ordinary users, don't get through; 7 connected with another practice's server, and nothing was changed;
# 8 Microsoft's Visual C++ runtime is missing or too old and could not be installed; 9 this script failed.
# 10 -Look found something that has to be put right first; 11 -Back: nothing is kept here to go back to.
# "Nothing was changed" means Open PMS and its settings: the runtime may have been installed by then.
[CmdletBinding()]
param([string]$Folder='',[switch]$Other,[switch]$Look,[switch]$Back)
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
		# Whether Open Dental is on this computer, in the folder of its own setup.
		HasOpenDental={
			foreach($folder in ${env:ProgramFiles(x86)},$env:ProgramW6432) { if($folder -and (Test-Path -LiteralPath (Join-Path $folder 'Open Dental\OpenDental.exe') -PathType Leaf)) { return $true } }
			return $false
		}
		# What -Look asks Windows: its name and build, whether it is a server, and the domain ('' for none).
		GetWindows={
			$system=Get-CimInstance Win32_OperatingSystem
			$computer=Get-CimInstance Win32_ComputerSystem
			return @{ Name=[string]$system.Caption; Build=[int]$system.BuildNumber; IsServer=$system.ProductType -ne 1; Domain=$(if($computer.PartOfDomain) { [string]$computer.Domain } else { '' }) }
		}
		# What version 0.5 or later keeps on this computer alone until somebody files it or the server takes it: how many of each, by name. Folders of other people are seen by an administrator only.
		GetWaiting={
			$waiting=[ordered]@{ 'X-ray(s) in Unassigned captures'=0; 'photo(s) in Unsaved photos'=0; 'clock punch(es)'=0 }
			$folder=Join-Path $env:ProgramData 'OpenPMS-Dental\Imaging'
			foreach($pair in @(('X-ray(s) in Unassigned captures','Capture\quarantine'),('photo(s) in Unsaved photos','Photos\unsaved'))) {
				# Beside each picture lies a text about it.
				$waiting[$pair[0]]=@(Get-ChildItem -LiteralPath (Join-Path $folder $pair[1]) -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -ne '.txt' }).Count
			}
			foreach($person in @(Get-ChildItem -LiteralPath (Split-Path $env:PUBLIC) -Directory -ErrorAction SilentlyContinue)) {
				$waiting['clock punch(es)']+=@(Get-ChildItem -LiteralPath (Join-Path $person.FullName 'AppData\Local\OpenPMS-Dental\TimeClock\waiting') -File -ErrorAction SilentlyContinue).Count
			}
			return $waiting
		}
		# '' when something answers there, else the reason. Only whether the way is open: who answers, and whether it knows this computer, is asked when the computer is connected.
		Reach={
			param([string]$name,[int]$port)
			$client=New-Object Net.Sockets.TcpClient
			try {
				if(-not $client.ConnectAsync($name,$port).Wait(5000)) { return 'no answer within 5 seconds' }
				return ''
			}
			catch { return $_.Exception.GetBaseException().Message }
			finally { $client.Dispose() }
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
		# Whether the settings tool can keep the old connection for the way back, as KnowsConnect.
		KnowsKeep={
			param([string]$programFolder)
			$path=Join-Path $programFolder 'OpenPmsDentalDbSettings.dll'
			if(-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $false }
			$word=-join ('keepold'.ToCharArray() | ForEach-Object { "$_`0" })
			return [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($path)).IndexOf($word,[StringComparison]::Ordinal) -ge 0
		}
		# Where -Back puts what the settings tool kept while it changes the program: uninstalling deletes the whole program folder. Only administrators can write beside it, and only they can read it.
		FolderAside={ Join-Path $env:ProgramW6432 'Open PMS - Dental (going back)' }
		NewPrivateFolder={
			param([string]$path)
			$security=New-Object Security.AccessControl.DirectorySecurity
			$security.SetAccessRuleProtection($true,$false)
			foreach($sid in 'S-1-5-18','S-1-5-32-544') {
				$security.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule((New-Object Security.Principal.SecurityIdentifier $sid),'FullControl','ContainerInherit,ObjectInherit','None','Allow')))
			}
			[void][IO.Directory]::CreateDirectory($path,$security)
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

# The one setup in the folder that can work with a server, or $null after saying why there is none.
function Find-Setup([string]$From,[string]$TextNone) {
	$setups=@(Get-ChildItem -LiteralPath $From -Filter 'OpenPmsDental-*-Setup.exe' -File)
	if($setups.Count -ne 1) { Write-Host $TextNone; return $null }
	$version=ConvertTo-ReleaseVersion ($setups[0].Name -replace '^OpenPmsDental-','' -replace '-Setup\.exe$','')
	if($null -eq $version -or $version -lt $script:FirstWithServer) {
		Write-Host "$($setups[0].Name) is a version that works without a server, so it was not installed. Put the setup of a newer version into this folder."
		return $null
	}
	return $setups[0]
}

# A version before 1.0 gives way to the setup in the folder. The setup itself asks the practice's server whether it may (docs/specs/public-install.md, section 1), before it changes a file. Returns 0 or this script's exit code.
function Invoke-Replace([hashtable]$Computer,[IO.FileInfo]$Setup,[hashtable]$Files,[string]$VersionText) {
	Write-Host "Open PMS $VersionText is installed here. Asking the practice's server whether $($Setup.Name) may take its place, and installing it then. This takes a few minutes."
	Unblock-File -LiteralPath $Setup.FullName -ErrorAction SilentlyContinue
	$folder=Join-Path ([IO.Path]::GetTempPath()) ('opms_replace_'+[Guid]::NewGuid().ToString('N'))
	[void][IO.Directory]::CreateDirectory($folder)
	try {
		$log=Join-Path $folder 'setup.log'
		$code=& $Computer.Run $Setup.FullName ('/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /APIADDRESS='+$Files.Address+' /DBCA="'+$Files.Ca+'" /DBPFX="'+$Files.Pfx+'" /DBSECRETSFILE="'+$Files.Secrets+'" /LOG="'+$log+'"') 30
		# 10: the files are there and only the connection was not finished. That is done next, and says what is missing.
		if($code -eq 0 -or $code -eq 10) { return 0 }
		if($code -eq 7) {
			Write-Host "NOT CONNECTED. Nothing was changed: Open PMS $VersionText goes on working as before."
			$reason=Read-SetupReason $log
			if($reason -ne '') { Write-Host $reason }
			return 4
		}
		Write-Host "The setup did not finish (exit code $code). Run it by hand to see why. Look first whether Open PMS still starts."
		return 3
	}
	finally { Remove-Item -LiteralPath $folder -Recurse -Force -ErrorAction SilentlyContinue }
}

# Why the setup stopped, from its log: the text that begins with these words, up to the next line with a time.
function Read-SetupReason([string]$path) {
	if(-not (Test-Path -LiteralPath $path -PathType Leaf)) { return '' }
	$lines=@()
	foreach($line in [IO.File]::ReadAllLines($path)) {
		$isNew=$line -match '^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d+ '
		if($lines.Count -gt 0) {
			if($isNew) { break }
			$lines+=$line.Trim()
		}
		elseif($isNew -and $line.Contains('Nothing was changed on this computer.')) { $lines+='' }
	}
	return (@($lines | Where-Object { $_ -ne '' }) -join "`r`n")
}

$script:KeptFolder='ConnectionSettings\BeforeTheServer'
$script:KeptNote='kept.txt'
$script:KeptConfig='FreeDentalConfig.xml'

# Puts the version before 1.0 back. It can be run again when it was cut off: what was kept lies aside until all is done.
function Invoke-BackWorkstation([hashtable]$Computer,[string]$From) {
	if(-not (& $Computer.IsAdministrator)) {
		Write-Host 'This needs an administrator: open a command window as an administrator and run connect.cmd /back there.'
		Write-Host 'Nothing was changed.'
		return 1
	}
	$setups=@(Get-ChildItem -LiteralPath $From -Filter 'OpenPmsDental-*-Setup.exe' -File | Where-Object {
		$version=ConvertTo-ReleaseVersion ($_.Name -replace '^OpenPmsDental-','' -replace '-Setup\.exe$','')
		$null -ne $version -and $version -lt $script:FirstWithServer })
	if($setups.Count -ne 1) { Write-Host 'Put the setup of the version that was here before (one file, OpenPmsDental-0.5.3-Setup.exe for example) into this folder, and run this again. Nothing was changed.'; return 3 }
	$aside=& $Computer.FolderAside
	$program=& $Computer.FindProgram
	$isAside=Test-Path -LiteralPath (Join-Path $aside $script:KeptNote) -PathType Leaf
	if(-not $isAside) {
		if($program -eq '' -or -not (Test-Path -LiteralPath (Join-Path $program "$script:KeptFolder\$script:KeptNote") -PathType Leaf)) {
			Write-Host 'Nothing is kept on this computer to go back to. It is kept for 30 days, or until the next release, and only where a version before 1.0 was replaced. Nothing was changed.'
			if(& $Computer.HasOpenDental) { Write-Host 'Open Dental is still here: start its old database again, and open it.' }
			return 11
		}
		$log=Join-Path ([IO.Path]::GetTempPath()) ('opms_back_'+[Guid]::NewGuid().ToString('N')+'.log')
		try {
			$code=& $Computer.Run (Join-Path $program 'OpenPmsDentalDbSettings.exe') ('/silent /goback /log="'+$log+'"') 5
			$line=Read-LastLine $log
		}
		finally { Remove-Item -LiteralPath $log -Force -ErrorAction SilentlyContinue }
		if($code -ne 0) { Write-Host "Going back could not begin (exit code $code). $line"; return 3 }
		# What a run before left here without its note is not complete.
		if(Test-Path -LiteralPath $aside) { Remove-Item -LiteralPath $aside -Recurse -Force }
		[void](& $Computer.NewPrivateFolder $aside)
		$files=@(Get-ChildItem -LiteralPath (Join-Path $program $script:KeptFolder) -File | Sort-Object { $_.Name -eq $script:KeptNote })# the note last
		foreach($file in $files) { [IO.File]::WriteAllBytes((Join-Path $aside $file.Name),[IO.File]::ReadAllBytes($file.FullName)) }
	}
	# From here on the version before is needed, whatever happens: a second run goes on from where this one ends.
	$versionText=$(if($program -eq '') { '' } else { & $Computer.GetVersion $program })
	$version=ConvertTo-ReleaseVersion $versionText
	if($program -ne '' -and ($null -eq $version -or $version -ge $script:FirstWithServer)) {
		Write-Host "Uninstalling Open PMS $versionText..."
		$code=& $Computer.Run (Join-Path $program 'uninstall\unins000.exe') '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' 20
		if((& $Computer.FindProgram) -ne '') { Write-Host "Open PMS $versionText could not be uninstalled (exit code $code). Close it on this computer, and run this again. What is needed for going back is kept."; return 3 }
		$program=''
	}
	if($program -eq '') {
		Write-Host "Installing $($setups[0].Name). This takes a few minutes."
		Unblock-File -LiteralPath $setups[0].FullName -ErrorAction SilentlyContinue
		$code=& $Computer.Run $setups[0].FullName '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-' 30
		$program=& $Computer.FindProgram
		if($program -eq '') { Write-Host "The setup did not finish (exit code $code). Run this again. What is needed for going back is kept."; return 3 }
	}
	# The setup found no settings and left them blank. Now they come back, the settings file last.
	$folderSettings=Join-Path $program (Split-Path $script:KeptFolder)
	[void][IO.Directory]::CreateDirectory($folderSettings)
	foreach($file in @(Get-ChildItem -LiteralPath $aside -File | Where-Object { $_.Name -ne $script:KeptNote -and $_.Name -ne $script:KeptConfig })) { [IO.File]::WriteAllBytes((Join-Path $folderSettings $file.Name),[IO.File]::ReadAllBytes($file.FullName)) }
	[IO.File]::WriteAllBytes((Join-Path $program $script:KeptConfig),[IO.File]::ReadAllBytes((Join-Path $aside $script:KeptConfig)))
	Remove-Item -LiteralPath (Join-Path $aside $script:KeptNote) -Force
	Remove-Item -LiteralPath $aside -Recurse -Force
	Write-Host "BACK. Open PMS $(& $Computer.GetVersion $program) is here again, with its connection to the practice's old database."
	Write-Host 'It works once that database runs again. What was entered in the new version since is not in it.'
	return 0
}

# What would stand in the way on this computer. Changes nothing.
function Invoke-LookWorkstation([hashtable]$Computer,[string]$From) {
	$script:isBad=$false
	function Say([string]$mark,[string]$text) { if($mark -eq 'NO') { $script:isBad=$true }; Write-Host ($mark.PadRight(4)+$text) }
	$windows=& $Computer.GetWindows
	if($windows.Build -ge $(if($windows.IsServer) { 20348 } else { 22000 })) { Say 'ok' "$($windows.Name) is new enough." }
	else { Say 'NO' "$($windows.Name) is too old. Open PMS needs Windows 11, or Windows Server 2022." }
	if($windows.Domain -ne '') { Say 'ok' "This computer is in the domain $($windows.Domain)." }
	else { Say 'NO' 'This computer is in no Windows domain. People sign in to Open PMS with their accounts of the domain.' }
	if(Test-Runtime $Computer) { Say 'ok' "$script:RuntimeName is here." }
	else { Say 'do' "$script:RuntimeName is missing or too old. connect.cmd installs it, from this folder or from Microsoft." }

	$setups=@(Get-ChildItem -LiteralPath $From -Filter 'OpenPmsDental-*-Setup.exe' -File)
	$setup=$(if($setups.Count -eq 1) { $setups[0].Name } else { 'the setup of Open PMS, which has to be in this folder then' })
	$program=& $Computer.FindProgram
	if($program -eq '') { Say 'do' "Open PMS is not here. connect.cmd installs it with $setup." }
	else {
		$versionText=& $Computer.GetVersion $program
		$version=ConvertTo-ReleaseVersion $versionText
		if($null -eq $version -or $version -lt $script:FirstWithServer) {
			Say 'do' "Open PMS $versionText is here. Once the practice's server is ready, connect.cmd replaces it with $setup."
			$waiting=& $Computer.GetWaiting
			foreach($what in $waiting.Keys) { if($waiting[$what] -gt 0) { Say 'NO' "$($waiting[$what]) $what on this computer only. Finish that in Open PMS $versionText before the day: the new server doesn't know of it." } }
		}
		else { Say 'ok' "Open PMS $versionText is here. connect.cmd connects it." }
	}
	if(& $Computer.HasOpenDental) { Say 'ok' 'Open Dental is here too. It stays: it is the way back.' }

	$address=Join-Path $From 'address.txt'
	if(-not (Test-Path -LiteralPath $address -PathType Leaf)) { Say 'do' 'The server is not named in this folder yet (address.txt), so the way to it was not tried.' }
	else {
		$address=([IO.File]::ReadAllText($address)).Trim()
		if($address -notmatch '^([A-Za-z0-9](?:[A-Za-z0-9.-]*[A-Za-z0-9])?)(?::(\d{1,5}))?$') { Say 'NO' 'address.txt must have one line: the name of the server, or name:port, without https://.' }
		else {
			$name=$Matches[1]; $port=$(if($Matches[2]) { [int]$Matches[2] } else { 443 })
			$reason=& $Computer.Reach $name $port
			if($reason -eq '') { Say 'ok' "Something answers at $address." }
			else { Say 'NO' "Nothing answers at ${address}: $reason. That is so as long as the server is not running." }
		}
	}
	Write-Host ''
	if($script:isBad) { Write-Host 'Put right what has NO before the day, and run this again. Nothing was changed.'; return 10 }
	Write-Host 'Nothing stands in the way on this computer. Nothing was changed.'
	return 0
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
	$isReplaced=$false
	if($program -eq '') {
		$setup=Find-Setup $From 'Open PMS is not installed on this computer. Install it first, or put its setup (one file, OpenPmsDental-<version>-Setup.exe) into this folder. Then run this again.'
		if($null -eq $setup) { return 3 }
		$reason=Add-Runtime $Computer $From
		if($reason -ne '') { Write-RuntimeMissing $reason; return 8 }
		Write-Host "Installing Open PMS ($($setup.Name)). This takes a few minutes."
		# A downloaded file's mark goes: Windows would ask before the setup starts.
		Unblock-File -LiteralPath $setup.FullName -ErrorAction SilentlyContinue
		$code=& $Computer.Run $setup.FullName '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-' 30
		$program=& $Computer.FindProgram
		if($code -ne 0 -or $program -eq '') { Write-Host "The setup did not finish (exit code $code). Run it by hand to see why."; return 3 }
		$changed='Open PMS was installed, and not connected.'
	}
	$versionText=& $Computer.GetVersion $program
	$version=ConvertTo-ReleaseVersion $versionText
	if($null -eq $version -or $version -lt $script:FirstWithServer) {
		$setup=Find-Setup $From "Open PMS $versionText is installed here. It works with the practice's own database and uses this computer's certificate for that. $changed Put the setup of a version that works through the server (one file, OpenPmsDental-<version>-Setup.exe) into this folder, and run this again."
		if($null -eq $setup) { return 4 }
		$reason=Add-Runtime $Computer $From
		if($reason -ne '') { Write-RuntimeMissing $reason; return 8 }
		$code=Invoke-Replace $Computer $setup $files $versionText
		if($code -ne 0) { return $code }
		$isReplaced=$true
		$changed="Open PMS $versionText was replaced, and this computer is not connected."
		$program=& $Computer.FindProgram
		$versionText=$(if($program -eq '') { '' } else { & $Computer.GetVersion $program })
		$version=ConvertTo-ReleaseVersion $versionText
		if($null -eq $version -or $version -lt $script:FirstWithServer) { Write-Host 'The setup ended, and the program is not as it should be. Run it by hand to see why.'; return 3 }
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
		$arguments='/silent '+$(if($IsOther) { '/connectother' } else { '/connect' })+$(if($isReplaced -and (& $Computer.KnowsKeep $program)) { ' /keepold' } else { '' })+' /apiaddress='+$files.Address+' /ca="'+$files.Ca+'" /pfx="'+$files.Pfx+'" /secretsfile="'+$files.Secrets+'" /log="'+$log+'"'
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
		if(& $Computer.HasOpenDental) { Write-Host "Open Dental is still on this computer. It is the way back: don't work in it." }
		if($script:IsRestartNeeded) { Write-Host 'Restart this computer before Open PMS is used: Windows puts the runtime in place only then.' }
		return 0
	}
	finally { Remove-Item -LiteralPath $folderLog -Recurse -Force -ErrorAction SilentlyContinue }
}

if($MyInvocation.InvocationName -ne '.') {
	try {
		if($Folder -eq '') { $Folder=$PSScriptRoot }
		if($Back) { exit (Invoke-BackWorkstation (New-Computer) $Folder.TrimEnd('\')) }
		if($Look) { exit (Invoke-LookWorkstation (New-Computer) $Folder.TrimEnd('\')) }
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

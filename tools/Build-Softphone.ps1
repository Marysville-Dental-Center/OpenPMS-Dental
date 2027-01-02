<#
.SYNOPSIS
Builds the softphone's native library, opms_sip.dll (x64): PJSIP from its pinned commit, then the program's own C shim
(native\softphone) linked against it statically. docs/specs/crm.md, section 4.1; docs/develop/building.md, "Native dependencies".

.DESCRIPTION
1. tools\Get-NativeDependencies.ps1 fetches PJSIP (pjsip/pjproject on GitHub) at the commit third-party\native-dependencies.json pins and
   checks it (-Offline: from its cache only).
2. PJSIP is built once per configuration in the native dependency folder: <folder>\pjproject\<tag>-<commit12>\build-<hash12>, where the hash
   covers native\softphone\config_site.h and the CMake options below. The fetched tree is copied there with config_site.h put in, configured
   with CMake (Visual Studio 18 2026, x64, toolset v143, Release, static libraries), built and installed into its install folder. A build
   folder whose install folder carries the marker .opms-complete is used as it is. One PJSIP build at a time on the computer (a named mutex).
3. The shim (native\softphone\CMakeLists.txt) is configured against that install and built into native\softphone\bin\x64\<Configuration>\
   opms_sip.dll (and opms_sip.pdb), with opms_sip.sources.txt beside it: a hash of what it was built from, without which a release refuses
   the library (tools\SoftphoneSources.ps1). The program's project copies it next to OpenPmsDental.exe when it is there; a test project copies it too.

The compilers run at below-normal priority (this process lowers itself; child processes inherit it).

Options of the PJSIP build: TLS through Windows Schannel (PJLIB_WITH_SSL=schannel, no OpenSSL); SRTP with the bundled libsrtp; the codecs
G.711 (PCMU, PCMA) and G.722 only; the WMME audio back end (PJSIP's default on Windows desktop; its WASAPI back end needs the C++ parts);
the bundled libresample and Speex (resampling and the echo canceller); no video, no C++ (no pjsua2), no UPnP, no applications or tests.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Softphone.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Softphone.ps1 -Configuration Debug -Offline
#>
[CmdletBinding()]
param(
	[ValidateSet('Release','Debug')][string]$Configuration='Release',
	[string]$Folder='',
	[switch]$Offline,
	[string]$CMake=''
)
$ErrorActionPreference='Stop'
$repoRoot=Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'SoftphoneSources.ps1')
try{ [System.Diagnostics.Process]::GetCurrentProcess().PriorityClass=[System.Diagnostics.ProcessPriorityClass]::BelowNormal }
catch [System.ComponentModel.Win32Exception]{ Write-Host "Could not lower this process's priority: $($_.Exception.Message)" }

function Find-CMake {
	param([string]$Given)
	if($Given){ return $Given }
	$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
	if(Test-Path -LiteralPath $vswhere){
		$found=& $vswhere -latest -products * -version '[18.0,19.0)' -find 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe' | Select-Object -First 1
		if($found -and (Test-Path -LiteralPath $found)){ return $found }
	}
	$onPath=Get-Command 'cmake.exe' -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
	if($onPath){ return $onPath.Source }
	throw 'No CMake: install the C++ CMake tools of Visual Studio Build Tools 2026 (Microsoft.VisualStudio.Component.VC.CMake.Project) or put cmake.exe on PATH.'
}

function Invoke-Tool {
	param([string]$Path,[string[]]$Arguments,[string]$What)
	Write-Host ("> "+$What)
	& $Path @Arguments
	if($LASTEXITCODE -ne 0){ throw "$What failed (exit $LASTEXITCODE)" }
}

$cmakeExe=Find-CMake -Given $CMake
#1. The source at its pinned commit.
$getArgs=@('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'Get-NativeDependencies.ps1'),'-Name','pjproject')
if($Folder){ $getArgs+=@('-Folder',$Folder) }
if($Offline){ $getArgs+='-Offline' }
$line=& powershell @getArgs | Where-Object { $_ -like 'NATIVE-DEP *' } | Select-Object -Last 1
if($LASTEXITCODE -ne 0 -or -not $line){ throw 'Get-NativeDependencies.ps1 did not deliver pjproject.' }
$parts=$line -split ' ',5
$srcFolder=$parts[4]
$commit=$parts[3]
Write-Host "PJSIP $($parts[2]) at $commit in $srcFolder"

#2. PJSIP, once per configuration.
$configSite=Join-Path $repoRoot 'native\softphone\config_site.h'
$pjOptions=@(
	'-DBUILD_SHARED_LIBS=OFF','-DBUILD_TESTING=OFF','-DPJ_WITH_CXX=OFF','-DPJ_BUILD_APPS=OFF',
	'-DPJLIB_WITH_SSL=schannel','-DPJNATH_WITH_UPNP=OFF',
	'-DPJMEDIA_WITH_VIDEO=OFF','-DPJMEDIA_WITH_SRTP=ON','-DSRTP_WITH_OPENSSL=OFF',
	'-DPJMEDIA_WITH_G711_CODEC=ON','-DPJMEDIA_WITH_G722_CODEC=ON','-DPJMEDIA_WITH_L16_CODEC=OFF',
	'-DPJMEDIA_WITH_GSM_CODEC=OFF','-DPJMEDIA_WITH_SPEEX_CODEC=OFF','-DPJMEDIA_WITH_ILBC_CODEC=OFF','-DPJMEDIA_WITH_G7221_CODEC=OFF',
	'-DPJMEDIA_WITH_OPENCORE_AMRNB_CODEC=OFF','-DPJMEDIA_WITH_OPENCORE_AMRWB_CODEC=OFF','-DPJMEDIA_WITH_SILK_CODEC=OFF',
	'-DPJMEDIA_WITH_OPUS_CODEC=OFF','-DPJMEDIA_WITH_BCG729_CODEC=OFF',
	'-DPJMEDIA_WITH_AUDIODEV_WMME=ON','-DPJMEDIA_WITH_AUDIODEV_WASAPI=OFF','-DPJMEDIA_WITH_AUDIODEV_PORTAUDIO=OFF',
	'-DPJMEDIA_WITH_SPEEX_AEC=ON','-DPJMEDIA_WITH_WEBRTC_AEC=OFF',
	'-DPJ_DEP_SRTP=bundled','-DPJ_DEP_Resample=bundled','-DPJ_DEP_Speex=bundled',
	'-DPJ_DEP_GSM=none','-DPJ_DEP_iLBC=none','-DPJ_DEP_G7221=none','-DPJ_DEP_YUV=none','-DPJ_DEP_WebRTC=none','-DPJ_DEP_WebRTC_AEC3=none',
	'-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded$<$<CONFIG:Debug>:Debug>DLL'
)
$generator=@('-G','Visual Studio 18 2026','-A','x64','-T','v143')
$sha=[System.Security.Cryptography.SHA256]::Create()
try{
	$hashInput=[System.IO.File]::ReadAllText($configSite)+"`n"+($pjOptions -join "`n")+"`n"+($generator -join ' ')+"`n"+$Configuration+"`n"+$commit
	$hash=-join ($sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($hashInput.Replace("`r`n","`n"))) | ForEach-Object { $_.ToString('x2') })
}
finally{ $sha.Dispose() }
$buildRoot=Join-Path (Split-Path -Parent $srcFolder) ('build-'+$hash.Substring(0,12))
$installFolder=Join-Path $buildRoot 'install'
$completeMarker=Join-Path $installFolder '.opms-complete'
$mutex=New-Object System.Threading.Mutex($false,'Global\OpenPmsDental-PjsipBuild')
$hasMutex=$false
try{
	try{ $hasMutex=$mutex.WaitOne([TimeSpan]::FromMinutes(60)) }
	catch [System.Threading.AbandonedMutexException]{ $hasMutex=$true }
	if(-not $hasMutex){ throw 'Another PJSIP build has held the lock for an hour.' }
	if(Test-Path -LiteralPath $completeMarker -PathType Leaf){
		Write-Host "PJSIP already built: $installFolder"
	}
	else{
		$buildSrc=Join-Path $buildRoot 'src'
		$cmakeFolder=Join-Path $buildRoot 'cmake'
		if(Test-Path -LiteralPath $buildRoot){ Remove-Item -LiteralPath $buildRoot -Recurse -Force }
		New-Item -ItemType Directory -Force -Path $buildSrc | Out-Null
		& robocopy $srcFolder $buildSrc /MIR /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
		if($LASTEXITCODE -ge 8){ throw "Copying the PJSIP tree failed (robocopy exit $LASTEXITCODE)" }
		Copy-Item -LiteralPath $configSite -Destination (Join-Path $buildSrc 'pjlib\include\pj\config_site.h') -Force
		Invoke-Tool $cmakeExe (@('-S',$buildSrc,'-B',$cmakeFolder)+$generator+$pjOptions+@("-DCMAKE_INSTALL_PREFIX=$installFolder")) 'Configure PJSIP'
		Invoke-Tool $cmakeExe @('--build',$cmakeFolder,'--config',$Configuration,'--parallel','--','/nologo','/v:minimal') 'Build PJSIP'
		Invoke-Tool $cmakeExe @('--install',$cmakeFolder,'--config',$Configuration) 'Install PJSIP'
		Set-Content -LiteralPath $completeMarker -Value $commit -Encoding ascii
	}
}
finally{
	if($hasMutex){ $mutex.ReleaseMutex() }
	$mutex.Dispose()
}

#3. The shim.
$shimSrc=Join-Path $repoRoot 'native\softphone'
$shimBuild=Join-Path $shimSrc ('obj\x64\'+$Configuration)
$shimOut=Join-Path $shimSrc ('bin\x64\'+$Configuration)
Invoke-Tool $cmakeExe (@('-S',$shimSrc,'-B',$shimBuild)+$generator+@("-DCMAKE_PREFIX_PATH=$installFolder","-DOPMS_SIP_OUTPUT_DIR=$shimOut",
	"-DOPMS_PJSIP_COMMIT=$commit",'-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded$<$<CONFIG:Debug>:Debug>DLL')) 'Configure the shim'
Invoke-Tool $cmakeExe @('--build',$shimBuild,'--config',$Configuration,'--parallel','--','/nologo','/v:minimal') 'Build the shim'
$dll=Join-Path $shimOut 'opms_sip.dll'
if(-not (Test-Path -LiteralPath $dll -PathType Leaf)){ throw "No $dll after the build." }
#The DLL may import only Windows' own DLLs and the Visual C++ runtime the setup installs: no OpenSSL or other library found on the build
#computer (libsrtp links an OpenSSL it finds unless told not to; GitHub's images have one).
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$dumpbin=& $vswhere -latest -products * -version '[18.0,19.0)' -find 'VC\Tools\MSVC\**\bin\Hostx64\x64\dumpbin.exe' | Select-Object -First 1
if(-not $dumpbin){ throw 'No dumpbin.exe to check what opms_sip.dll imports.' }
$imports=@(& $dumpbin /nologo /dependents $dll | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^[A-Za-z0-9_.-]+\.dll$' -and $_ -ne (Split-Path -Leaf $dll) })
$allowed='^(kernel32|user32|advapi32|ole32|oleaut32|ws2_32|iphlpapi|secur32|crypt32|bcrypt|ncrypt|winmm|rpcrt4|vcruntime140|vcruntime140_1|vcruntime140d|ucrtbased|msvcp140|api-ms-win-crt-[a-z0-9-]+)\.dll$'
$refused=@($imports | Where-Object { $_ -notmatch $allowed })
if($refused.Count -gt 0){ throw ("opms_sip.dll imports DLLs outside Windows and the Visual C++ runtime: "+($refused -join ', ')) }
Write-Host ("opms_sip.dll imports: "+($imports -join ', '))
Write-SoftphoneRecord $repoRoot $shimOut #what it was built from, for Build-Release.ps1
Write-Output "OPMS-SIP $dll"
exit 0

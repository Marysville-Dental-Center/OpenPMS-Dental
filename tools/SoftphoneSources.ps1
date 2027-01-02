# What opms_sip.dll was built from, kept beside it, so that a release never ships a library older than its sources (docs/develop/release-process.md).
# Dot-sourced by tools\Build-Softphone.ps1, which writes the record, and by tools\Build-Release.ps1, which refuses a library without the right one.
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.

#The record's file, beside opms_sip.dll in native\softphone\bin\x64\<Configuration>.
$SoftphoneRecordName='opms_sip.sources.txt'

#One hash over all that goes into the library: every file of native\softphone, the pinned commits, the release version (its version resource) and the
#build script with its options. Line ends don't count: a checkout may write them either way.
function Get-SoftphoneSourceHash([string]$RepoRoot){
	$paths=@(Get-ChildItem -LiteralPath (Join-Path $RepoRoot 'native\softphone') -File | Sort-Object { $_.Name.ToLowerInvariant() } | ForEach-Object { 'native\softphone\'+$_.Name })
	$paths+=@('third-party\native-dependencies.json','SharedAssemblyInfo.cs','tools\Build-Softphone.ps1')
	$text=New-Object System.Text.StringBuilder
	foreach($path in $paths){
		[void]$text.Append($path.ToLowerInvariant()+"`n"+[System.IO.File]::ReadAllText((Join-Path $RepoRoot $path)).Replace("`r`n","`n")+"`n")
	}
	$sha=[System.Security.Cryptography.SHA256]::Create()
	try{ return -join ($sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($text.ToString())) | ForEach-Object { $_.ToString('x2') }) }
	finally{ $sha.Dispose() }
}

function Write-SoftphoneRecord([string]$RepoRoot,[string]$Folder){
	$dll=(Get-FileHash -LiteralPath (Join-Path $Folder 'opms_sip.dll') -Algorithm SHA256).Hash.ToLowerInvariant()
	[System.IO.File]::WriteAllText((Join-Path $Folder $SoftphoneRecordName),"sources $(Get-SoftphoneSourceHash $RepoRoot)`r`ndll $dll`r`n")
}

#What keeps the library in $Folder out of a release; '' for nothing.
function Get-SoftphoneProblem([string]$RepoRoot,[string]$Folder){
	$build='Build it: powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Softphone.ps1'
	$dll=Join-Path $Folder 'opms_sip.dll'
	if(-not (Test-Path -LiteralPath $dll -PathType Leaf)){ return "No opms_sip.dll in $Folder. $build" }
	$record=Join-Path $Folder $SoftphoneRecordName
	if(-not (Test-Path -LiteralPath $record -PathType Leaf)){ return "Nothing says what $dll was built from ($SoftphoneRecordName is missing beside it). $build" }
	$lines=@([System.IO.File]::ReadAllLines($record))
	if($lines -notcontains ('dll '+(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash.ToLowerInvariant())){ return "$dll is not the library that $SoftphoneRecordName beside it is about. $build" }
	if($lines -notcontains ('sources '+(Get-SoftphoneSourceHash $RepoRoot))){ return "$dll was built from other sources than those here (native\softphone, its pinned PJSIP, the release version or the build script). $build" }
	return ''
}

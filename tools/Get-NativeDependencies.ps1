<#
.SYNOPSIS
Fetches the native dependencies third-party\native-dependencies.json declares, each at exactly its pinned commit, into the native
dependency folder, and checks them. Nothing is committed to this repository.

.DESCRIPTION
For each dependency (or the one -Name names): a bare git repository <folder>\<name>\git caches what was fetched; the pinned commit is
fetched by its SHA from the project's official GitHub repository, and the release tag is fetched too and must name that same commit (a tag
moved upstream stops the build). The commit's tree is then exported (git archive, no .git folder) into <folder>\<name>\<tag>-<commit12>\src,
once: a folder that is already there and carries the marker file .opms-commit with the pinned SHA is used as it is.

The native dependency folder is, in this order: -Folder; the environment variable OPMS_NATIVE_DEPS; the folder "native-dependencies" beside
the offline NuGet folder (OPMS_NUGET_OFFLINE, which tools\Initialize-BuildEnvironment.ps1 finds: on the project's build PC
.git\od-tools\nuget-packages, so this is .git\od-tools\native-dependencies). On GitHub's runners the release build sets OPMS_NATIVE_DEPS to a
cached folder (.github/workflows/release-build.yml).

-Offline fetches nothing: the cached bare repository must already hold the pinned commit (an offline build PC).

It writes one line per dependency: NATIVE-DEP <name> <tag> <commit> <source folder>. Exit code 0 when every dependency is there and checked.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Get-NativeDependencies.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Get-NativeDependencies.ps1 -Name pjproject -Offline
#>
[CmdletBinding()]
param(
	[string]$Name='',
	[string]$Folder='',
	[switch]$Offline
)
$ErrorActionPreference='Stop'
$repoRoot=Split-Path -Parent $PSScriptRoot

function Get-NativeDependencyFolder {
	param([string]$RepoRoot,[string]$Folder)
	if($Folder){ return [System.IO.Path]::GetFullPath($Folder) }
	if($env:OPMS_NATIVE_DEPS){ return [System.IO.Path]::GetFullPath($env:OPMS_NATIVE_DEPS) }
	. (Join-Path $RepoRoot 'tools\Initialize-BuildEnvironment.ps1')
	$environment=Initialize-BuildEnvironment -RepoRoot $RepoRoot
	if(-not $environment.OfflineFolder){
		throw 'No native dependency folder: set OPMS_NATIVE_DEPS (or OPMS_NUGET_OFFLINE, whose sibling native-dependencies is used).'
	}
	return Join-Path (Split-Path -Parent ([System.IO.Path]::GetFullPath($environment.OfflineFolder))) 'native-dependencies'
}

function Invoke-Git {
	param([string[]]$Arguments)
	#git writes progress to stderr: not an error here, the exit code is checked instead.
	$previous=$ErrorActionPreference
	$ErrorActionPreference='Continue'
	try{
		$output=@(& git @Arguments 2>&1 | ForEach-Object { "$_" })
	}
	finally{ $ErrorActionPreference=$previous }
	if($LASTEXITCODE -ne 0){ throw ("git "+($Arguments -join ' ')+" failed (exit $LASTEXITCODE): "+($output -join ' | ')) }
	return $output
}

$manifestPath=Join-Path $repoRoot 'third-party\native-dependencies.json'
$manifest=Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$depsFolder=Get-NativeDependencyFolder -RepoRoot $repoRoot -Folder $Folder
New-Item -ItemType Directory -Force -Path $depsFolder | Out-Null
$found=$false
foreach($dependency in @($manifest.dependencies)){
	if($Name -and $dependency.name -ne $Name){ continue }
	$found=$true
	$depName=[string]$dependency.name
	$tag=[string]$dependency.tag
	$commit=([string]$dependency.commit).ToLowerInvariant()
	$repository=[string]$dependency.repository
	if($depName -notmatch '^[A-Za-z0-9._-]+$'){ throw "Bad dependency name in the manifest: $depName" }
	if($tag -notmatch '^[A-Za-z0-9._-]+$'){ throw "Bad tag for ${depName}: $tag" }
	if($commit -notmatch '^[0-9a-f]{40}$'){ throw "The commit for $depName is not a full SHA-1: $commit" }
	if($repository -notmatch '^https://github\.com/[A-Za-z0-9._-]+/[A-Za-z0-9._-]+\.git$'){ throw "Not a GitHub repository for ${depName}: $repository" }
	$depFolder=Join-Path $depsFolder $depName
	$gitFolder=Join-Path $depFolder 'git'
	$srcParent=Join-Path $depFolder ($tag+'-'+$commit.Substring(0,12))
	$srcFolder=Join-Path $srcParent 'src'
	$marker=Join-Path $srcFolder '.opms-commit'
	if((Test-Path -LiteralPath $marker -PathType Leaf) -and ((Get-Content -LiteralPath $marker -Raw).Trim() -eq $commit)){
		Write-Output "NATIVE-DEP $depName $tag $commit $srcFolder"
		continue
	}
	if(-not (Test-Path -LiteralPath (Join-Path $gitFolder 'HEAD') -PathType Leaf)){
		New-Item -ItemType Directory -Force -Path $gitFolder | Out-Null
		Invoke-Git @('init','--bare','--quiet',$gitFolder) | Out-Null
	}
	if(-not $Offline){
		Write-Host "Fetching $depName $tag ($commit) from $repository"
		Invoke-Git @('-C',$gitFolder,'fetch','--quiet','--no-tags','--depth','1',$repository,$commit) | Out-Null
		Invoke-Git @('-C',$gitFolder,'fetch','--quiet','--no-tags','--depth','1',$repository,"+refs/tags/${tag}:refs/tags/$tag") | Out-Null
		$tagCommit=(Invoke-Git @('-C',$gitFolder,'rev-parse',"refs/tags/$tag^{commit}") | Select-Object -Last 1).Trim()
		if($tagCommit -ne $commit){ throw "The tag $tag of $repository names commit $tagCommit, not the pinned ${commit}: the tag moved upstream. Check it before changing the manifest." }
	}
	$type=(Invoke-Git @('-C',$gitFolder,'cat-file','-t',$commit) | Select-Object -Last 1).Trim()
	if($type -ne 'commit'){ throw "The cache $gitFolder does not hold commit $commit of $depName (run without -Offline once)." }
	#Export into a new folder first, then move it into place: an interrupted export never looks complete.
	$tempParent=$srcParent+'.tmp-'+[Guid]::NewGuid().ToString('N').Substring(0,8)
	New-Item -ItemType Directory -Force -Path $tempParent | Out-Null
	$tarPath=Join-Path $tempParent 'src.tar'
	Invoke-Git @('-C',$gitFolder,'archive','--format=tar','-o',$tarPath,$commit) | Out-Null
	$tempSrc=Join-Path $tempParent 'src'
	New-Item -ItemType Directory -Force -Path $tempSrc | Out-Null
	$tar=Join-Path $env:SystemRoot 'System32\tar.exe'
	& $tar -x -f $tarPath -C $tempSrc
	if($LASTEXITCODE -ne 0){ throw "tar could not unpack $tarPath (exit $LASTEXITCODE)" }
	Remove-Item -LiteralPath $tarPath -Force
	Set-Content -LiteralPath (Join-Path $tempSrc '.opms-commit') -Value $commit -Encoding ascii
	if(Test-Path -LiteralPath $srcParent){ Remove-Item -LiteralPath $srcParent -Recurse -Force }
	Move-Item -LiteralPath $tempParent -Destination $srcParent
	Write-Output "NATIVE-DEP $depName $tag $commit $srcFolder"
}
if(-not $found){ throw "No dependency named '$Name' in $manifestPath" }
exit 0

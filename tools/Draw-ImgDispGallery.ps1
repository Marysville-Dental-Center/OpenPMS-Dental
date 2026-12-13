<#
.SYNOPSIS
  Draws the IMG-DISP-2 gallery (docs/port-notes/IMG-DISP-2.md) in one pass: every changed window at 100% and 150%, before and after, and the
  how-to screenshots.

.DESCRIPTION
  1. Checks that WPF draws in this session (a filled square in a RenderTargetBitmap) and stops with an error when it does not (a disconnected
     or locked desktop draws nothing).
  2. Before: a clean copy of -BeforeCommit (git archive, with the third-party submodules copied from this checkout), its ImagingCaptureTests
     built with tests\ImagingCaptureTests\ImgDispGallery.cs added under IMGDISP_BEFORE, then its galleries drawn into <Out>\before.
  3. After: this checkout's built ImagingCaptureTests draws into <Out>\after, and the how-to screenshots into docs\screenshots.
  4. Writes index.txt in each folder with the pictures made.
  Needs the Debug build of this checkout, MariaDB for the scratch database of the Image Info pictures, and OPMS_NUGET_OFFLINE (or the build
  PC's package folder) for the copy's build. Synthetic data only.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\Draw-ImgDispGallery.ps1 -BeforeCommit c47950318
#>
param(
	[Parameter(Mandatory=$true)][string]$BeforeCommit,
	[string]$Out=(Join-Path $env:TEMP 'imgdisp-gallery'),
	[string]$BeforeRoot=(Join-Path $env:TEMP 'imgdisp-before-src'),
	[switch]$SkipBefore
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$vstest='C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\Common7\IDE\Extensions\TestPlatform\vstest.console.exe'
$msbuild='C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\MSBuild.exe'

#1. WPF must draw here.
$check=@'
Add-Type -AssemblyName PresentationCore,WindowsBase
$dv=New-Object System.Windows.Media.DrawingVisual
$dc=$dv.RenderOpen(); $dc.DrawRectangle([System.Windows.Media.Brushes]::Black,$null,(New-Object System.Windows.Rect 2,2,12,12)); $dc.Close()
$rtb=New-Object System.Windows.Media.Imaging.RenderTargetBitmap 16,16,96,96,([System.Windows.Media.PixelFormats]::Pbgra32)
$rtb.Render($dv); $px=New-Object byte[] 1024; $rtb.CopyPixels($px,64,0); $px[(8*16+8)*4+3]
'@
$alpha=powershell -NoProfile -STA -Command $check
if([int]$alpha -lt 128) {
	throw "WPF DRAWS NOTHING in this session (a disconnected or locked desktop): connect to the desktop and run again."
}

function Invoke-Gallery([string]$dll,[string]$folder,[string]$filter,[string]$howTo) {
	New-Item -ItemType Directory -Force $folder | Out-Null
	$env:OPMS_IMGDISP_GALLERY=$folder
	$env:OPMS_DEVSET_GALLERY=$folder
	if($howTo) { $env:OPMS_UI_DOC_SCREENSHOTS=$howTo } else { Remove-Item Env:OPMS_UI_DOC_SCREENSHOTS -ErrorAction SilentlyContinue }
	Remove-Item Env:OPMS_IMGDISP_GALLERY_DRYRUN -ErrorAction SilentlyContinue
	& $vstest $dll /Platform:x64 "/TestCaseFilter:$filter" '/logger:console;verbosity=normal'
	if($LASTEXITCODE -ne 0) { throw "The gallery tests failed ($dll)." }
	Get-ChildItem $folder -Filter *.png | Sort-Object Name | ForEach-Object { "$($_.Name)`t$($_.Length) bytes" } |
		Set-Content -Path (Join-Path $folder 'index.txt') -Encoding UTF8
}

#2. Before.
if(-not $SkipBefore) {
	$dllBefore=Join-Path $BeforeRoot 'tests\ImagingCaptureTests\bin\Debug\ImagingCaptureTests.dll'
	if(-not (Test-Path (Join-Path $BeforeRoot 'tests\ImagingCaptureTests\ImagingCaptureTests.csproj'))) {
		if(Test-Path $BeforeRoot) { Remove-Item -Recurse -Force $BeforeRoot }
		New-Item -ItemType Directory -Force $BeforeRoot | Out-Null
		$tar=Join-Path $env:TEMP 'imgdisp-before.tar'
		git -C $root archive --format=tar -o $tar $BeforeCommit
		tar -xf $tar -C $BeforeRoot
		Remove-Item $tar
		foreach($sub in 'third-party\PDFsharp','third-party\WeCantSpell.Hunspell','third-party\nhin-d') {
			Copy-Item -Recurse -Force (Join-Path $root "$sub\*") (Join-Path $BeforeRoot $sub)
		}
	}
	#The harness of this checkout, always fresh, under IMGDISP_BEFORE; the copy's own CaptureSettingsGallery stays as it was. The copy's build is
	#incremental after the first.
	$text=[IO.File]::ReadAllText((Join-Path $root 'tests\ImagingCaptureTests\ImgDispGallery.cs'))
	[IO.File]::WriteAllText((Join-Path $BeforeRoot 'tests\ImagingCaptureTests\ImgDispGallery.cs'),"#define IMGDISP_BEFORE`r`n"+$text,
		(New-Object Text.UTF8Encoding($false)))
	foreach($helper in 'HowToCaptureScreenshots.cs') {
		#ExposeTooth is internal here; the copy's file keeps it private, so the copy takes this checkout's.
		Copy-Item -Force (Join-Path $root "tests\ImagingCaptureTests\$helper") (Join-Path $BeforeRoot "tests\ImagingCaptureTests\$helper")
	}
	Push-Location $BeforeRoot
	try {
		. .\tools\Initialize-BuildEnvironment.ps1; Initialize-BuildEnvironment -RepoRoot $BeforeRoot | Out-Null
		& $msbuild tests\ImagingCaptureTests\ImagingCaptureTests.csproj -restore -p:RestoreLockedMode=true -p:Configuration=Debug -p:Platform=x64 -m `
			-nologo -v:m -p:RunAnalyzersDuringBuild=false
		if($LASTEXITCODE -ne 0) { throw 'The copy of the earlier commit did not build.' }
	}
	finally {
		Pop-Location
	}
	Invoke-Gallery $dllBefore (Join-Path $Out 'before') 'FullyQualifiedName~Gallery_ImgDisp|FullyQualifiedName~Gallery_CaptureSettings' $null
}

#3. After, with the how-to screenshots.
$dllAfter=Join-Path $root 'tests\ImagingCaptureTests\bin\Debug\ImagingCaptureTests.dll'
Invoke-Gallery $dllAfter (Join-Path $Out 'after') 'FullyQualifiedName~Gallery_ImgDisp|FullyQualifiedName~Gallery_CaptureSettings|FullyQualifiedName~HowToScreenshots_ImgDisp' `
	(Join-Path $root 'docs\screenshots')
"Pictures: $Out\before and $Out\after (index.txt in each); how-to screenshots: docs\screenshots."

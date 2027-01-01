<#
.SYNOPSIS
  Everything that waits for a connected, unlocked screen, one step after the other: the guides' pictures, the galleries for approval, and the tests that start the program or draw on the screen.

.DESCRIPTION
  Uses the galleries and tests that are there (each is opt-in by a variable); this script only names them, runs one at a time, and writes down what became of it. A step that fails does not stop the
  others, and each can be repeated alone. Synthetic data only: the tests make scratch databases on 127.0.0.1:3306 (root, blank password) and drop them; when a run is stopped for its time, this script drops what that run had made.

  <Out>\results.tsv      step, result, pictures, minutes, note (a repeated step gets a new line)
  <Out>\logs\<step>.txt  what the test run said
  <Out>\guides           the guides' pictures under their names in docs\screenshots; -CopyGuides puts them there too
  <Out>\galleries        <gallery>\before and \after, and <gallery>\page\index.html (tools\New-UiGallery.ps1)
  <Out>\winchk           the results of the window checks (REPORT.md)

  Steps marked "screen" need a session that draws (connected and unlocked, remote desktop too). In another one they are skipped, with that as the result; the other steps run in any session.

.PARAMETER Only
  Names of steps, or the start of names: -Only guide, -Only winchk-A,gallery-badge. Default: all.
.PARAMETER List
  Shows the steps and ends.
.PARAMETER BuildOnly
  Builds what the steps need and ends: needs no screen, so the time with one is for the pictures alone (then -SkipBuild).
.PARAMETER SkipBuild
  The test projects are built already.
.PARAMETER Tree16Bit
  A folder for a checkout of the branch with the 16-bit originals (its tools\Draw-ImgDispGallery.ps1 -Gallery Img16All). If it is not there it is made, from -Commit16Bit. Without it that step is skipped.
.PARAMETER Commit16Bit
  That branch, or its commit: one whose Draw-ImgDispGallery.ps1 knows this gallery.
.PARAMETER Dump
  The dump of the window checks' made-up database (docs\port-notes\UI-0c.md: its patient 1 is "Gatetest, Stage", without whom no check begins). Without it the step winchk-dump makes one
  with less in it (tests\UiRefreshTests\SampleDumpTool.cs), and some checks say what they miss.
.PARAMETER PushTo
  A private git remote (its name or address). After each part (approval, guides, rest) the results so far go there as a commit of their own, on refs/pictures/<part>. Never a public repository: refused for this one's.
.PARAMETER WithoutScreen
  Runs the steps marked "screen" also in a session that draws nothing: what a window check can't see there it says itself (PARTLY).
.PARAMETER Before16Bit
  The commit that branch began on. To be named with -Tree16Bit.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\Make-ReleasePictures.ps1
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\Make-ReleasePictures.ps1 -SkipBuild -Only gallery-select-patient
#>
param([string[]]$Only=@(),[switch]$List,[switch]$BuildOnly,[switch]$SkipBuild,[string]$Out=(Join-Path $env:TEMP 'opms-release-pictures'),[string]$Tree16Bit='',[string]$Commit16Bit='main',[string]$Before16Bit='',[string]$Dump='',[switch]$CopyGuides,[switch]$WithoutScreen,[string]$PushTo='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Only=@($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })

#One step: the test project, which tests, their variables ({0} is the step's own folder), whether it needs the screen, the guides' pictures it makes (file in the step's folder -> name in docs\screenshots),
#and the gallery it makes ('' for none).
$steps=New-Object System.Collections.Generic.List[object]
function Add-Step([string]$name,[string]$project,[string]$filter,[hashtable]$variables,[switch]$Screen,[hashtable]$guides=@{},[string]$gallery='',[int]$minutes=2) {
	$steps.Add([pscustomobject]@{ Name=$name; Project=$project; Filter=$filter; Variables=$variables; Part=$part; Screen=[bool]$Screen; Guides=$guides; Gallery=$gallery; Minutes=$minutes })
}
$fit='FullyQualifiedName~FitGallery.Gallery_SliceWindows'
function Fit([string]$windows,[string]$scale,[hashtable]$more=@{}) {
	$v=@{ OPMS_UI_FIT_GALLERY='{0}'; OPMS_UI_FIT_GALLERY_FONT='program'; OPMS_UI_FIT_GALLERY_WINDOWS=$windows; OPMS_UI_FIT_GALLERY_VISUAL_STYLES='1' }
	if($scale -ne '100') { $v.OPMS_UI_FIT_GALLERY_SCALE='1.5' }
	foreach($key in $more.Keys) { $v[$key]=$more[$key] }
	$v
}

$part='approval'
#1. The galleries for approval; those that need the screen first, so that a lost connection costs the least.
Add-Step 'gallery-type-again' 'UiRefreshTests' 'FullyQualifiedName~Gallery_TypeAgain' @{ OPMS_TYPEAGAIN_GALLERY='{0}' } -Screen -gallery 'G-TYPE-AGAIN'
Add-Step 'gallery-private-fields' 'BPROCTests' 'FullyQualifiedName~PrivateFieldsGallery' @{ OPMS_PRIVATE_FIELDS_GALLERY='{0}' } -Screen -gallery 'G-PRIVATE-FIELDS' -minutes 4
Add-Step 'gallery-select-patient' 'OpenPmsApiTests' 'FullyQualifiedName~SelectPatientWindowTests' @{ OPMS_SELECTPATIENT_GALLERY='{0}' } -Screen -gallery 'G-SELECT-PATIENT' -minutes 4
Add-Step 'gallery-modules' 'OpenPmsApiTests' 'FullyQualifiedName~ImagesModuleTests|FullyQualifiedName~AppointmentsModuleTests|FullyQualifiedName~AccountModuleWindowTests' @{ OPMS_MODULES_GALLERY='{0}' } -Screen -gallery 'G-MODULES' -minutes 6
Add-Step 'gallery-settings-tool' 'UiRefreshTests' $fit (Fit (('api-none','api-ok','api-refused','api-degraded','ca-file','ca-grouppolicy','ca-none' | ForEach-Object { "OpenPmsDentalDbSettings.FormDbSettings#$_" }) -join ',') '100') -gallery 'G-NO-DB-PAGES'
Add-Step 'gallery-settings-tool-150' 'UiRefreshTests' $fit (Fit (('api-none','api-ok','api-refused','api-degraded','ca-file','ca-grouppolicy','ca-none' | ForEach-Object { "OpenPmsDentalDbSettings.FormDbSettings#$_" }) -join ',') '150') -gallery 'G-NO-DB-PAGES'
Add-Step 'gallery-sign-in-150' 'UiRefreshTests' $fit (Fit 'OpenPmsDental.FormLogOn#signin-list,OpenPmsDental.UI.FormPrintPreview#preview-waiting' '150') -gallery 'G-SIGN-IN-AND-PREVIEW'
Add-Step 'gallery-waiting-windows' 'UiRefreshTests' 'FullyQualifiedName~WaitingWindowsGallery' @{ OPMS_WAITING_WINDOWS_GALLERY='{0}' } -gallery 'G-WAITING-WINDOWS' -minutes 8
Add-Step 'gallery-new-messages' 'UiRefreshTests' 'FullyQualifiedName~NewMessagesGallery' @{ OPMS_NEW_MESSAGES_GALLERY='{0}' } -gallery 'G-NEW-MESSAGES' -minutes 3
Add-Step 'gallery-appointment-lists' 'UiRefreshTests' 'FullyQualifiedName~ReadsApptGallery' @{ OPMS_READS_APPT_GALLERY='{0}' } -gallery 'G-READS-APPT' -minutes 6
Add-Step 'gallery-yearly-maximum' 'UiRefreshTests' 'FullyQualifiedName~YearlyMaxGallery' @{ OPMS_YEARLYMAX_GALLERY='{0}' } -gallery 'G-YEARLY-MAX' -minutes 3
Add-Step 'gallery-two-benefits' 'UiRefreshTests' 'FullyQualifiedName~BenefitsTwoGallery' @{ OPMS_BENEFITSTWO_GALLERY='{0}' } -gallery 'G-BENEFITS-TWO' -minutes 3
Add-Step 'gallery-raw-reports' 'UiRefreshTests' 'FullyQualifiedName~QueryWindowTableGallery' @{ OPMS_QUERYTABLE_GALLERY='{0}' } -gallery 'G-QUERY-TABLE' -minutes 3
Add-Step 'gallery-erx-setup' 'UiRefreshTests' 'FullyQualifiedName~ErxSetupGallery' @{ OPMS_ERXSETUP_GALLERY='{0}' } -gallery 'G-ERX-SETUP'
Add-Step 'gallery-cards-and-links' 'BPROCTests' 'FullyQualifiedName~CardWindowsGallery|FullyQualifiedName~ServerLinksGallery' @{ OPMS_SERVER_LINKS_GALLERY='{0}' } -gallery 'G-CARDS-AND-LINKS' -minutes 6
Add-Step 'gallery-security' 'ODOPTSTests' 'FullyQualifiedName~SecurityRoutedGallery' @{ OPMS_ROUTE_SECURITY_GALLERY='{0}' } -gallery 'G-ROUTE-SECURITY-2' -minutes 4
Add-Step 'gallery-badge' 'OpenPmsApiTests' 'FullyQualifiedName~BadgeWindowGallery' @{ OPMS_BADGE_WINDOW_GALLERY='{0}' } -gallery 'G-BADGE-WINDOW'
Add-Step 'gallery-sign-in' 'UiRefreshTests' $fit (Fit 'OpenPmsDental.FormLogOn#signin-list,OpenPmsDental.UI.FormPrintPreview#preview-waiting' '100') -gallery 'G-SIGN-IN-AND-PREVIEW'

$part='guides'
#2. The guides.
Add-Step 'guide-settings-tool' 'UiRefreshTests' $fit (Fit 'OpenPmsDentalDbSettings.FormDbSettings#api-none,OpenPmsDentalDbSettings.FormDbSettings#api-ok' '100') `
	-guides @{ 'FormDbSettings-api-ok.png'='howto-openpms-api-connection-settings.png' }
Add-Step 'guide-settings-tool-setup' 'UiRefreshTests' 'FullyQualifiedName~HowToScreenshots.HowToScreenshots_ForkFeatures' @{ OPMS_UI_DOC_SCREENSHOTS='{0}' } -guides @{ 'howto-db-settings.png'='howto-db-settings.png' } -minutes 3
Add-Step 'guide-clearinghouses' 'UiRefreshTests' $fit (Fit 'OpenPmsDental.FormClearinghouses' '100' @{ OPMS_UI_CLAIMSMOVE_GALLERY_STATE='3' }) -guides @{ 'FormClearinghouses.png'='howto-clearinghouses-claims.png' }
Add-Step 'guide-clearinghouse' 'UiRefreshTests' $fit (Fit 'OpenPmsDental.FormClearinghouseEdit' '100' @{ OPMS_UI_CHAPI_GALLERY_STATE='1' }) -guides @{ 'FormClearinghouseEdit.png'='howto-clearinghouse-openpms-api.png' }
Add-Step 'guide-setup-menu' 'UiRefreshTests' 'FullyQualifiedName~MenuBarGallery.Gallery_SetupAppointments' @{ OPMS_APISET3_GALLERY='{0}' } -guides @{ 'menu-setup-appointments-100.png'='howto-online-scheduling-menu.png' }
Add-Step 'guide-shared-email' 'UiRefreshTests' 'FullyQualifiedName~UniqueEmailGallery' @{ OPMS_UNIQUE_EMAIL_GALLERY='{0}' } -guides @{ 'ue-FormPatientEmailShared-report-100.png'='howto-unique-email-shared.png' }
Add-Step 'guide-claim-payment' 'UiRefreshTests' 'FullyQualifiedName~FB2aScreenshots' @{ OPMS_FB2A_SCREENSHOTS='{0}' } -guides @{ 'fb2a-claim-typing.png'='howto-claim-payment.png' } -minutes 4
Add-Step 'guide-sign-in' 'UiRefreshTests' $fit (Fit 'OpenPmsDental.FormLogOn#signin-list' '100') -guides @{ 'FormLogOn-signin-list.png'='howto-sign-in.png' }
Add-Step 'guide-backup' 'UiRefreshTests' 'FullyQualifiedName~BackupReadingTests' @{ OPMS_BACKUP_GALLERY='{0}' } -guides @{ 'after\backup-100.png'='howto-backup.png' } -gallery 'G-BACKUP'
Add-Step 'guide-server-away' 'UiRefreshTests' 'FullyQualifiedName~NoticeLineTests' @{ OPMS_NOTICELINE_GALLERY='{0}' } -guides @{ 'as-of-100.png'='howto-server-away.png' } -gallery 'G-NOTICE-LINE-2'

$part='rest'
#3. What no other run did: the tests that start the program (every group by itself: a run may take 20 minutes), and those that are skipped where nothing is drawn.
Add-Step 'winchk-dump' 'UiRefreshTests' 'FullyQualifiedName~SampleDumpTool' @{ OPMS_SAMPLE_DUMP='{0}\made-up.sql' }
foreach($group in 'A','B','C','D','E','F','G','H','I','J','K','U','FB4','FB5','FB6','RPTPERIOD') {
	Add-Step "winchk-$group" 'WindowChecksTests' 'ALL' @{ OPMS_WINDOW_CHECKS='1'; OPMS_WINDOW_CHECKS_GROUPS=$group; OPMS_WINDOW_CHECKS_BUDGET_MINUTES='18'; OPMS_WINDOW_CHECKS_DIRECT='1' } -Screen -minutes 6
}
Add-Step 'screen-tooth-chart' 'ToothChartImageTests' 'ALL' @{} -Screen -minutes 12
Add-Step 'screen-tooth-chart-host' 'ToothChartHostTests' 'ALL' @{} -Screen -minutes 6
Add-Step 'screen-ui' 'UiRefreshTests' 'FullyQualifiedName~GridLookTests|FullyQualifiedName~DentalIconTests|FullyQualifiedName~RendererTests|FullyQualifiedName~VisitBarsTests|FullyQualifiedName~WpfFocusTests' @{} -Screen -minutes 4
Add-Step 'screen-eform-pdf' 'PrintGuardTests' 'FullyQualifiedName~EFormPdfGuardTests' @{ OPMS_PRINT_GUARD_WPF='1' } -Screen
Add-Step 'screen-pdf-viewer' 'M2IMGTests' 'FullyQualifiedName~PdfJavascriptWebView2Tests' @{} -Screen
#Last, and only with -Tree16Bit.
Add-Step 'gallery-16-bit' '' '' @{} -Screen -gallery 'G-IMG16ALL' -minutes 30

$chosen=@($steps | Where-Object { $step=$_; $Only.Count -eq 0 -or @($Only | Where-Object { $step.Name -eq $_ -or $step.Name.StartsWith($_+'-') }).Count -gt 0 })
if($List) {
	$chosen | Format-Table Part,Name,Project,@{ n='Needs the screen'; e={ $_.Screen } },@{ n='About (min)'; e={ $_.Minutes } } -AutoSize
	return
}
if($chosen.Count -eq 0) { throw 'No step has such a name; -List shows them.' }

$programFiles=[Environment]::GetFolderPath('ProgramFilesX86')
$vstest=@(Get-ChildItem (Join-Path $programFiles 'Microsoft Visual Studio\18') -Recurse -Filter vstest.console.exe -ErrorAction SilentlyContinue)[0].FullName
$msbuild=@(Get-ChildItem (Join-Path $programFiles 'Microsoft Visual Studio\18') -Directory | ForEach-Object { Join-Path $_.FullName 'MSBuild\Current\Bin\MSBuild.exe' } | Where-Object { Test-Path $_ })[0]
$mysql=@(Get-ChildItem $env:ProgramFiles -Directory -Filter 'MariaDB*' | Sort-Object Name -Descending | ForEach-Object { Join-Path $_.FullName 'bin' } | Where-Object { Test-Path (Join-Path $_ 'mysql.exe') })[0]
if(-not $vstest -or -not $msbuild) { throw 'The Build Tools for Visual Studio 2026 were not found (docs\develop\new-computer.md).' }
if(-not $mysql) { throw 'MariaDB was not found (docs\develop\new-computer.md).' }
$Out=[IO.Path]::GetFullPath($Out)
$dumpFull=if($Dump) { (Resolve-Path $Dump).Path } else { Join-Path $Out 'steps\winchk-dump\made-up.sql' }
$gitDir=[string](git -C $root rev-parse --absolute-git-dir)
if($PushTo) {
	$url=if($PushTo -match '[:/\\]') { $PushTo } else { [string](git -C $root remote get-url $PushTo) }
	if(-not $url -or $url -match '[/\\:]OpenPMS-Dental(\.git)?/?$') { throw 'PushTo: the pictures of what is not released go to a private remote only.' }
}
New-Item -ItemType Directory -Force $Out,(Join-Path $Out 'logs'),(Join-Path $Out 'guides'),(Join-Path $Out 'galleries') | Out-Null
$fileResults=Join-Path $Out 'results.tsv'
if(-not (Test-Path $fileResults)) { Set-Content $fileResults "when`tstep`tresult`tpictures`tminutes`tnote" -Encoding UTF8 }

#The tool of the 16-bit gallery in a process of its own. What it writes to the error stream is no error of this script (Windows PowerShell makes one of it where the stream is redirected).
function Invoke-16Bit([string[]]$arguments,[string]$log) {
	$ErrorActionPreference='Continue'
	& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Tree16Bit 'tools\Draw-ImgDispGallery.ps1') -Gallery Img16All -BeforeCommit $Before16Bit @arguments *> $log
}

#Ends a test run that takes too long, and drops the databases that it had made: those with the process number of one of its processes in their name (docs_screens_<time>_<process>), and those that the window
#checks' own log has as made and not as dropped. Nobody else's: other tests may be running here.
function Stop-Run([int]$processId) {
	$all=@(Get-CimInstance Win32_Process)
	$ids=@($processId)
	for($i=0;$i -lt $ids.Count;$i++) { $ids+=@($all | Where-Object { $_.ParentProcessId -eq $ids[$i] } | ForEach-Object { [int]$_.ProcessId }) }
	& taskkill.exe /T /F /PID $processId | Out-Null
	$names=@($ids | ForEach-Object { $id=$_; & (Join-Path $mysql 'mysql.exe') '-h127.0.0.1' -uroot -N -e 'SHOW DATABASES' | Where-Object { $_ -match "^docs_screens_\d+_$id$" } })
	$logChecks=Join-Path $Out 'winchk\run.log'
	if(Test-Path $logChecks) {
		$text=Get-Content $logChecks -Raw
		$names+=@([regex]::Matches($text,'Created (winchk_\d+)') | ForEach-Object { $_.Groups[1].Value } | Where-Object { $text -notmatch "Dropped $_\b" })
	}
	foreach($name in $names) {
		& (Join-Path $mysql 'mysql.exe') '-h127.0.0.1' -uroot -e "DROP DATABASE IF EXISTS ``$name``"
		Write-Output "Dropped $name, which the stopped run had made."
	}
}

#Whether WPF draws in this session: in a locked or disconnected one RenderTargetBitmap stays empty.
function Test-Screen {
	$check=@'
Add-Type -AssemblyName PresentationCore,WindowsBase
$dv=New-Object System.Windows.Media.DrawingVisual
$dc=$dv.RenderOpen(); $dc.DrawRectangle([System.Windows.Media.Brushes]::Black,$null,(New-Object System.Windows.Rect 2,2,12,12)); $dc.Close()
$rtb=New-Object System.Windows.Media.Imaging.RenderTargetBitmap 16,16,96,96,([System.Windows.Media.PixelFormats]::Pbgra32)
$rtb.Render($dv); $px=New-Object byte[] 1024; $rtb.CopyPixels($px,64,0); $px[(8*16+8)*4+3]
'@
	[int](powershell -NoProfile -STA -Command $check) -ge 128
}

#A picture "<name>-before-<percent>.png" beside "<name>-<percent>.png" goes into before under the other's name; all others into after. Folders before and after of the step stay as they are.
function Copy-Gallery([string]$folder,[string]$target) {
	$before=Join-Path $target 'before'; $after=Join-Path $target 'after'
	foreach($file in @(Get-ChildItem $folder -Recurse -File -Filter *.png)) {
		$name=$file.FullName.Substring($folder.TrimEnd('\').Length+1).Replace('\','-')
		$to=$after
		if($name -match '^before-(.*)$') { $to=$before; $name=$Matches[1]; if($name -match '^(100|150)\.png$') { $name="line-$name" } }
		elseif($name -match '^after-(.*)$') { $name=$Matches[1]; if($name -match '^(100|150)\.png$') { $name="line-$name" } }
		elseif($name -match '^(.*)-before-(100|150)\.png$') { $to=$before; $name="$($Matches[1])-$($Matches[2]).png" }
		elseif($name -match '^(.*)-after-(100|150)\.png$') { $name="$($Matches[1])-$($Matches[2]).png" }
		if($name -notmatch '-(100|150)\.png$') { $name=$name -replace '\.png$','-100.png' }#FitGallery names only the scale of 150%
		New-Item -ItemType Directory -Force $to | Out-Null
		Copy-Item $file.FullName (Join-Path $to $name) -Force
	}
}

#The page of a gallery: before and after beside each other where there is a before.
function New-Page([string]$gallery) {
	$folder=Join-Path $Out "galleries\$gallery"
	$arguments=@{ After=(Join-Path $folder 'after'); Out=(Join-Path $folder 'page'); Name=$gallery; NoZip=$true }
	if(Test-Path (Join-Path $folder 'before')) { $arguments.Before=Join-Path $folder 'before' }
	& (Join-Path $root 'tools\New-UiGallery.ps1') @arguments | Out-Null
}

#The results so far as one commit without a parent, made beside the checkout (an index of its own): nothing of the checkout changes. The steps' working folders stay here.
function Push-Results([string]$part) {
	$ErrorActionPreference='Continue'
	$indexWas=$env:GIT_INDEX_FILE
	$env:GIT_INDEX_FILE=Join-Path $Out 'results.index'
	try {
		if(Test-Path $env:GIT_INDEX_FILE) { Remove-Item $env:GIT_INDEX_FILE }
		$paths=@('results.tsv','guides','galleries','winchk','logs' | Where-Object { Test-Path (Join-Path $Out $_) })
		git -C $Out --git-dir=$gitDir --work-tree=$Out -c core.autocrlf=false -c core.safecrlf=false add -f -- @paths
		$tree=git --git-dir=$gitDir write-tree
		$commit=git --git-dir=$gitDir -c user.name=pictures -c user.email=pictures@example.com commit-tree $tree -m "Pictures and results: $part"
		if(-not $commit) { throw 'No commit was made.' }
		git --git-dir=$gitDir push --force $PushTo "${commit}:refs/pictures/$part"
		Write-Result "push-$part" $(if($LASTEXITCODE -eq 0) { 'done' } else { 'FAILED' }) 0 0 "refs/pictures/$part $commit"
	}
	catch { Write-Result "push-$part" 'FAILED' 0 0 $_.Exception.Message }
	finally { $env:GIT_INDEX_FILE=$indexWas }
}

function Write-Result([string]$name,[string]$result,[int]$pictures,[double]$minutes,[string]$note) {
	$note=($note -replace '[\t\r\n]+',' ')
	$note=$note.Substring(0,[Math]::Min(300,$note.Length))
	Add-Content $fileResults ("{0:HH:mm:ss}`t{1}`t{2}`t{3}`t{4:0.0}`t{5}" -f (Get-Date),$name,$result,$pictures,$minutes,$note) -Encoding UTF8
	Write-Output ("{0,-28} {1,-8} {2,4} pictures {3,5:0.0} min  {4}" -f $name,$result,$pictures,$minutes,$note)
}

#The computer stays awake and its screen on while this runs.
Add-Type -Namespace ReleasePictures -Name Power -MemberDefinition '[System.Runtime.InteropServices.DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);'
[void][ReleasePictures.Power]::SetThreadExecutionState([uint32]2147483651)

if(-not $SkipBuild) {
	. (Join-Path $root 'tools\Initialize-BuildEnvironment.ps1'); Initialize-BuildEnvironment -RepoRoot $root | Out-Null
	Push-Location $root
	try {
		& $msbuild OpenDental.Local.slnf -t:Restore -p:RestoreLockedMode=true -p:Configuration=Debug -p:Platform=x64 -nologo -v:m -nodeReuse:false
		if($LASTEXITCODE -ne 0) { throw 'The packages were not restored.' }
		foreach($project in @($chosen | Where-Object { $_.Project } | ForEach-Object { $_.Project } | Sort-Object -Unique)) {
			Write-Output "Building $project"
			& $msbuild "tests\$project\$project.csproj" -restore:false -p:RunAnalyzersDuringBuild=false -p:Configuration=Debug -p:Platform=x64 -m -nodeReuse:false -v:m -nologo -clp:ErrorsOnly
			if($LASTEXITCODE -ne 0) { Write-Result "build-$project" 'FAILED' 0 0 'Its steps will say so.' }
		}
	}
	finally { Pop-Location }
	#The 16-bit gallery builds two states of its own branch; that needs no screen, so it is done before the first window opens.
	if($Tree16Bit -and @($chosen | Where-Object { $_.Name -eq 'gallery-16-bit' }).Count -gt 0) {
		if(-not (Test-Path $Tree16Bit)) {
			git -C $root worktree add --detach $Tree16Bit $Commit16Bit
			if($LASTEXITCODE -ne 0) { throw "No checkout of $Commit16Bit." }
			git -C $Tree16Bit submodule update --init
			if($LASTEXITCODE -ne 0) { throw 'The submodules of the checkout were not fetched.' }
		}
		Invoke-16Bit @('-PrepareOnly') (Join-Path $Out 'logs\prepare-16-bit.txt')
		if($LASTEXITCODE -ne 0) { Write-Result 'prepare-16-bit' 'FAILED' 0 0 'logs\prepare-16-bit.txt' }
	}
}

if($BuildOnly) { Write-Output 'Built. The same command with -SkipBuild in place of -BuildOnly makes the pictures.'; return }
$galleries=@{}
foreach($part in 'approval','guides','rest') {
$ofPart=@($chosen | Where-Object { $_.Part -eq $part })
if($ofPart.Count -eq 0) { continue }
foreach($step in $ofPart) {
	$from=Get-Date
	$folder=Join-Path $Out "steps\$($step.Name)"
	$log=Join-Path $Out "logs\$($step.Name).txt"
	$set=@{}
	try {
		if($step.Screen -and -not $WithoutScreen -and -not (Test-Screen)) { Write-Result $step.Name 'SKIPPED' 0 0 'This session draws nothing: connect and unlock the screen, then this step again.'; continue }
		if(Test-Path $folder) { Remove-Item $folder -Recurse -Force }
		New-Item -ItemType Directory -Force $folder | Out-Null
		if($step.Name -eq 'gallery-16-bit') {
			if(-not $Tree16Bit) { Write-Result $step.Name 'SKIPPED' 0 0 'Needs -Tree16Bit, a checkout of the branch with the 16-bit originals.'; continue }
			Invoke-16Bit @('-Out',$folder) $log
			$code=$LASTEXITCODE
		}
		else {
			$dll=@("tests\$($step.Project)\bin\Debug","tests\$($step.Project)\bin\x64\Debug" | ForEach-Object { Join-Path $root "$_\$($step.Project).dll" } | Where-Object { Test-Path $_ })[0]
			if(-not $dll) { Write-Result $step.Name 'FAILED' 0 0 "$($step.Project) is not built."; continue }
			if($step.Name -like 'winchk-*' -and $step.Name -ne 'winchk-dump' -and -not (Test-Path $dumpFull)) { Write-Result $step.Name 'SKIPPED' 0 0 'Needs the step winchk-dump, or -Dump.'; continue }
			foreach($key in $step.Variables.Keys) { $set[$key]=[Environment]::GetEnvironmentVariable($key); [Environment]::SetEnvironmentVariable($key,$step.Variables[$key].Replace('{0}',$folder)) }
			if($step.Name -like 'winchk-*' -and $step.Name -ne 'winchk-dump') {
				foreach($pair in @(@('OPMS_WINDOW_CHECKS_DUMP',$dumpFull),@('OPMS_WINDOW_CHECKS_OUT',(Join-Path $Out 'winchk')))) { $set[$pair[0]]=[Environment]::GetEnvironmentVariable($pair[0]); [Environment]::SetEnvironmentVariable($pair[0],$pair[1]) }
			}
			$arguments=@("`"$dll`"",'/Platform:x64','"/logger:console;verbosity=normal"')
			if($step.Filter -ne 'ALL') { $arguments+="`"/TestCaseFilter:$($step.Filter)`"" }
			$process=Start-Process -FilePath $vstest -ArgumentList $arguments -WorkingDirectory (Split-Path $dll) -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
			$null=$process.Handle
			if($process.WaitForExit(1800000)) { $process.WaitForExit(); $code=$process.ExitCode }
			else { Stop-Run $process.Id; $code='stopped after 30 minutes' }
			if((Test-Path "$log.err") -and (Get-Item "$log.err").Length -eq 0) { Remove-Item "$log.err" }
		}
		$text=[string](Get-Content $log -Raw)
		$pictures=@(Get-ChildItem $folder -Recurse -File -Filter *.png)
		$counts=@('Passed','Failed','Skipped' | ForEach-Object { $m=[regex]::Match($text,"(?m)^\s*$($_)\s*:\s*(\d+)"); if($m.Success) { "$($_.ToLower()) $($m.Groups[1].Value)" } }) -join ', '
		$note=$counts
		$isGood=$code -eq 0 -and ($counts -match 'passed' -or $step.Name -eq 'gallery-16-bit')
		if(-not $isGood) { $m=[regex]::Match($text,'(?s)Error Message:\s*(.{1,220})'); $note="exit $code; $counts; "+$(if($m.Success) { $m.Groups[1].Value } else { "see logs\$($step.Name).txt" }) }
		foreach($name in $step.Guides.Keys) {
			$file=Join-Path $folder $name
			if(-not (Test-Path $file)) { $isGood=$false; $note="$($step.Guides[$name]) was not made; $note"; continue }
			Copy-Item $file (Join-Path $Out "guides\$($step.Guides[$name])") -Force
			if($CopyGuides) { Copy-Item $file (Join-Path $root "docs\screenshots\$($step.Guides[$name])") -Force }
		}
		if($step.Gallery) {
			if($pictures.Count -eq 0) { $isGood=$false; $note="no picture; $note" }
			elseif($step.Name -ne 'gallery-16-bit') { Copy-Gallery $folder (Join-Path $Out "galleries\$($step.Gallery)"); $galleries[$step.Gallery]=$true }
		}
		Write-Result $step.Name $(if($isGood) { 'done' } else { 'FAILED' }) $pictures.Count ((Get-Date)-$from).TotalMinutes $note
	}
	catch { Write-Result $step.Name 'FAILED' 0 ((Get-Date)-$from).TotalMinutes $_.Exception.Message }
	finally { foreach($key in $set.Keys) { [Environment]::SetEnvironmentVariable($key,$set[$key]) } }
}
foreach($gallery in ($galleries.Keys | Sort-Object)) {
	try { New-Page $gallery } catch { Write-Result "page-$gallery" 'FAILED' 0 0 $_.Exception.Message }
}
$galleries=@{}
if($PushTo) { Push-Results $part }
}
[void][ReleasePictures.Power]::SetThreadExecutionState([uint32]2147483648)
Write-Output "Done. $fileResults; look at every picture before it is shown to anybody: made-up names only, no computer, user or folder of this one."

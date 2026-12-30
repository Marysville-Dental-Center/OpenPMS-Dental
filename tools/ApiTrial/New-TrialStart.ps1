# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
<#
.SYNOPSIS
Makes the start of the API trial: a dump of a small, made-up practice with old kinds of rows in it.

.DESCRIPTION
Everything comes from this checkout; there is no way to give the script a database or a dump to start from. It

  1. makes a scratch database of its own on the local MariaDB (synth_trial_<time>_<process>_<random>);
  2. loads db\init\new-database.sql, fills it with tools\SyntheticData (the fill command), then runs practice.sql, old-rows.sql, column-rows.sql and read-rows.sql;
  3. with -WithHl7, switches on one HL7 interface, with its folders inside -TrialFolder; then runs left-out-rows.sql;
  4. checks that every outside connection is off, and stops here when one is not;
  5. writes the mark openpms_trial_start (SchemaCommit, Seed, MadeOn) and the dump;
  6. says how many rows each table has, and which tables that the program writes are empty;
  7. drops the scratch database, whatever happened.

The same commit, seed, date and size give the same dump, byte for byte. See tools\ApiTrial\README.md.

.PARAMETER Out
The dump to write, an absolute path or one from the current folder.

.PARAMETER Date
The day the practice is made for: appointments, claims and tasks lie around it. Default: today.

.PARAMETER Seed
The seed of tools\SyntheticData. Default: 20261018, the tool's own.

.PARAMETER Families
Families of tools\SyntheticData, about 2.3 patients each. Default: 120.

.PARAMETER WithHl7
The second start: the same, with an HL7 interface switched on that writes files.

.PARAMETER TrialFolder
With -WithHl7: the trial's own folder, an absolute path. The interface's folders are hl7\in and hl7\out in it. The script does not make them.

.PARAMETER Port
Port of the local MariaDB. The server is always 127.0.0.1. A password, if any, is read from SYNTH_DB_PASSWORD.

.PARAMETER MariaDbBin
Folder of mariadb.exe and mariadb-dump.exe. Default: the newest "MariaDB *" under Program Files.

.PARAMETER SkipBuild
Run the already built tools\SyntheticData\bin\Debug\SyntheticData.exe.

.PARAMETER Force
Write over an existing dump.

.EXAMPLE
.\tools\ApiTrial\New-TrialStart.ps1 -Out C:\trial\start.sql

.EXAMPLE
.\tools\ApiTrial\New-TrialStart.ps1 -Out C:\trial\start-hl7.sql -WithHl7 -TrialFolder C:\trial
#>
[CmdletBinding(PositionalBinding=$false)]
param(
	[Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Out,
	[datetime]$Date=[datetime]::Today,
	[ValidateRange(1,[long]::MaxValue)][long]$Seed=20261018,
	[ValidateRange(1,5000)][int]$Families=120,
	[switch]$WithHl7,
	[string]$TrialFolder='',
	[ValidateRange(1,65535)][int]$Port=3306,
	[string]$MariaDbBin='',
	[switch]$SkipBuild,
	[switch]$Force
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$server='127.0.0.1'
$repoRoot=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
. (Join-Path $repoRoot 'tools\Initialize-BuildEnvironment.ps1')
. (Join-Path $repoRoot 'tools\DevDbTls.ps1')
$initSql=Join-Path $repoRoot 'db\init\new-database.sql'
$invariant=[Globalization.CultureInfo]::InvariantCulture
$day=$Date.ToString('yyyy-MM-dd',$invariant)
$outPath=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
if((Test-Path -LiteralPath $outPath) -and -not $Force){ throw "$outPath exists. Pass -Force to write over it." }
if(-not (Test-Path -LiteralPath (Split-Path -Parent $outPath) -PathType Container)){ throw "The folder of $outPath does not exist." }
if($WithHl7){
	if($TrialFolder -notmatch '^[A-Za-z]:\\[^''"]+$'){ throw '-WithHl7 needs -TrialFolder, an absolute path on a drive of this computer.' }
	$TrialFolder=[IO.Path]::GetFullPath($TrialFolder).TrimEnd('\')
}
elseif($TrialFolder -ne ''){ throw '-TrialFolder is only for -WithHl7.' }

#The commit whose new-database.sql this is.
$schemaCommit=(& git -C $repoRoot rev-parse HEAD)
if($LASTEXITCODE -ne 0 -or $schemaCommit -notmatch '^[0-9a-f]{40}$'){ throw 'The commit of this checkout could not be read.' }
& git -C $repoRoot diff --quiet HEAD -- db/init/new-database.sql
if($LASTEXITCODE -ne 0){ throw "db/init/new-database.sql differs from the commit $schemaCommit. Commit it, or take the committed one, first." }
$changed=@(& git -C $repoRoot status --porcelain -- tools/ApiTrial tools/SyntheticData)
if($changed.Count -gt 0){ Write-Warning ('Not committed: '+(($changed | ForEach-Object { $_.Substring(3) }) -join ', ')+'. The dump is not what the commit alone would give.') }

if($MariaDbBin -eq ''){
	$MariaDbBin=Get-ChildItem -Path (Join-Path $env:ProgramFiles 'MariaDB *\bin\mariadb-dump.exe') -ErrorAction SilentlyContinue | Sort-Object { [version]($_.VersionInfo.FileVersion -replace '[^0-9.].*$','') } |
		Select-Object -Last 1 -ExpandProperty DirectoryName
	if(-not $MariaDbBin){ throw 'mariadb-dump.exe was not found under Program Files. Pass -MariaDbBin.' }
}
$client=Join-Path $MariaDbBin 'mariadb.exe'
$dumper=Join-Path $MariaDbBin 'mariadb-dump.exe'
foreach($tool in $client,$dumper){ if(-not (Test-Path -LiteralPath $tool)){ throw "$tool does not exist." } }

$syntheticData=Join-Path $repoRoot 'tools\SyntheticData\bin\Debug\SyntheticData.exe'
if(-not $SkipBuild){
	$msbuild=Get-BuildToolPath -Tool MSBuild
	if(-not $msbuild){ throw 'MSBuild for Visual Studio 2026 was not found. Install its Build Tools, or pass -SkipBuild.' }
	$null=Initialize-BuildEnvironment -RepoRoot $repoRoot
	& $msbuild (Join-Path $repoRoot 'tools\SyntheticData\SyntheticData.csproj') -nologo -restore '-p:RestoreLockedMode=true' '-p:Configuration=Debug' '-p:Platform=x64' '-nodeReuse:false' '-v:minimal' '-clp:ErrorsOnly'
	if($LASTEXITCODE -ne 0){ throw "Building SyntheticData failed (exit code $LASTEXITCODE)." }
}
if(-not (Test-Path -LiteralPath $syntheticData)){ throw "$syntheticData does not exist. Run without -SkipBuild." }

#The one database this run writes to: its own name, made by this run. Nothing below takes another one.
$database='synth_trial_'+[datetime]::UtcNow.ToString('yyMMddHHmmss',$invariant)+"_${PID}_"+(Get-Random -Minimum 1000 -Maximum 9999)
$isCreated=$false
$connection=@("--host=$server","--port=$Port",'--user=root','--default-character-set=utf8mb3')+@(Get-DevDbTlsClientArguments $server $Port)
#Every session in UTC, so that a time is the same on every computer.
$session="SET SESSION time_zone='+00:00', @trial_day='$day'"
$tempFiles=New-Object System.Collections.Generic.List[string]

function Format-Argument([string]$text){
	if($text -match '[\s"]'){ return '"'+($text -replace '"','\"')+'"' }
	return $text
}

#Runs one of the MariaDB programs with a file as its input, byte for byte; returns what it wrote.
function Invoke-MariaDb([string]$program,[string[]]$arguments,[string]$inputFile){
	$outFile=[IO.Path]::GetTempFileName(); $errFile=[IO.Path]::GetTempFileName()
	$tempFiles.Add($outFile); $tempFiles.Add($errFile)
	$parameters=@{ FilePath=$program; ArgumentList=(($arguments | ForEach-Object { Format-Argument $_ }) -join ' '); Wait=$true; PassThru=$true; NoNewWindow=$true
		RedirectStandardOutput=$outFile; RedirectStandardError=$errFile }
	if($inputFile){ $parameters.RedirectStandardInput=$inputFile }
	$process=Start-Process @parameters
	if($process.ExitCode -ne 0){ throw ((Split-Path -Leaf $program)+' failed: '+[IO.File]::ReadAllText($errFile).Trim()) }
	return [IO.File]::ReadAllText($outFile,[Text.Encoding]::UTF8)
}

function Invoke-SqlFile([string]$path){ $null=Invoke-MariaDb $client ($connection+@("--init-command=$session",$database)) $path }

function Invoke-Sql([string]$sql,[switch]$NoDatabase){
	$file=[IO.Path]::GetTempFileName(); $tempFiles.Add($file)
	[IO.File]::WriteAllText($file,$sql,(New-Object Text.UTF8Encoding($false)))
	$arguments=$connection+@("--init-command=$session",'--batch','--skip-column-names')
	if(-not $NoDatabase){ $arguments+=$database }
	return Invoke-MariaDb $client $arguments $file
}

$previousPassword=$env:MYSQL_PWD
$partPath="$outPath.part"
try{
	$env:MYSQL_PWD="$env:SYNTH_DB_PASSWORD"
	#Without IF NOT EXISTS: a database of that name that is already there is an error, never used.
	$null=Invoke-Sql "CREATE DATABASE ``$database`` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci;" -NoDatabase
	$isCreated=$true
	Write-Host "Scratch database $database, schema of $schemaCommit"
	Invoke-SqlFile $initSql
	& $syntheticData fill --server $server --port $Port --user root --database $database --seed $Seed --as-of $day --families $Families | Out-Host
	if($LASTEXITCODE -ne 0){ throw "SyntheticData failed (exit code $LASTEXITCODE)." }
	foreach($name in 'practice.sql','old-rows.sql','column-rows.sql','read-rows.sql'){
		Write-Host $name
		Invoke-SqlFile (Join-Path $PSScriptRoot $name)
	}
	$school=(Invoke-Sql "SELECT CONCAT(SUM(p.IsInstructor=1),' ',SUM(p.IsInstructor=0 AND p.SchoolClassNum>0)) FROM userod u INNER JOIN provider p ON p.ProvNum=u.ProvNum WHERE u.UserName IN ('trial.instructor','trial.student');").Trim()
	if($school -ne '1 1'){ throw "No dump: trial.instructor and trial.student do not have an instructor and a student as their providers ($school)." }
	if($WithHl7){
		$folder=$TrialFolder.Replace('\','\\')
		$null=Invoke-Sql (@"
INSERT INTO hl7def (HL7DefNum,Description,ModeTx,IncomingFolder,OutgoingFolder,IncomingPort,OutgoingIpPort,FieldSeparator,ComponentSeparator,SubcomponentSeparator,RepetitionSeparator,EscapeCharacter,IsInternal,InternalType,
  InternalTypeVersion,IsEnabled,Note,HL7Server,HL7ServiceName,ShowDemographics,ShowAppts,ShowAccount,SftpUsername,SftpPassword,SftpInSocket)
VALUES (6000001,'HL7 version 2.6',0,'$folder\\hl7\\in','$folder\\hl7\\out','','','|','^','&','~','\\',1,'HL7v2_6','26.2.0.0',1,'The trial''s own','','',3,1,1,'','','');
"@)
	}

	Write-Host 'left-out-rows.sql'
	Invoke-SqlFile (Join-Path $PSScriptRoot 'left-out-rows.sql')

	$checks=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'outside-connections.sql'))
	$allowed=if($WithHl7){ $TrialFolder.Replace('\','\\')+'\\hl7\\' }else{ '' }
	$open=(Invoke-Sql "SET @trial_hl7='$allowed',@trial_mail='';`n$checks").Trim()  # a kit adds the address of its stand-in for mail itself
	if($open -ne ''){ throw "No dump: these outside connections are not off.`n$open" }

	$tables=@((Invoke-Sql "SELECT TABLE_NAME,TABLE_ROWS FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_TYPE='BASE TABLE' ORDER BY TABLE_NAME;").Trim() -split "`r?`n" | ForEach-Object {
		$parts=$_ -split "`t"; [pscustomobject]@{ Name=$parts[0]; Rows=[long]$parts[1] } })
	$null=Invoke-Sql @"
CREATE TABLE openpms_trial_start (SchemaCommit varchar(40) NOT NULL, Seed bigint(20) NOT NULL, MadeOn date NOT NULL) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
INSERT INTO openpms_trial_start VALUES ('$schemaCommit',$Seed,'$day');
"@
	#No comments: they name the server, the scratch database and the time. Rows by primary key, so that the same rows give the same file.
	$null=Invoke-MariaDb $dumper ($connection+@('--routines','--hex-blob','--order-by-primary','--skip-comments',"--result-file=$partPath",$database)) ''
	Move-Item -LiteralPath $partPath -Destination $outPath -Force:$Force

	Write-Host ''
	Write-Host 'Rows:'
	foreach($table in $tables | Where-Object { $_.Rows -gt 0 }){ Write-Host ('  {0,-32} {1,8}' -f $table.Name,$table.Rows) }
	$written=@([IO.File]::ReadAllLines((Join-Path $repoRoot 'tests\ProjectFileTests\DirectWriters.tsv')) | Where-Object { $_ -and -not $_.StartsWith('#') } | ForEach-Object { ($_ -split "`t")[1] } | Sort-Object -Unique)
	$empty=@($tables | Where-Object { $_.Rows -eq 0 -and $written -contains $_.Name } | ForEach-Object { $_.Name })
	Write-Host ''
	Write-Host "Tables the program writes that are empty ($($empty.Count) of $($written.Count)):"
	Write-Host ('  '+($empty -join ', '))
	Write-Host ''
	Write-Host 'Users of the trial (no passwords; the kit sets how they sign in):'
	foreach($line in (Invoke-Sql "SELECT CONCAT(UserNum,'  ',UserName) FROM userod WHERE UserName LIKE 'trial.%' ORDER BY UserNum;").Trim() -split "`r?`n"){ Write-Host "  $line" }
	Write-Host ''
	Write-Host ("{0}: {1:N1} MB, {2} tables with rows, seed {3}, {4}{5}" -f $outPath,((Get-Item -LiteralPath $outPath).Length/1MB),@($tables | Where-Object { $_.Rows -gt 0 }).Count,$Seed,$day,$(if($WithHl7){ ', with HL7' }else{ '' }))
}
finally{
	if($isCreated){
		try{ $null=Invoke-Sql "DROP DATABASE IF EXISTS ``$database``;" -NoDatabase }
		catch{ Write-Warning "The scratch database $database is still there: $($_.Exception.Message)" }
	}
	$env:MYSQL_PWD=$previousPassword
	foreach($file in @($tempFiles)+$partPath){ if(Test-Path -LiteralPath $file){ Remove-Item -LiteralPath $file -Force -Confirm:$false } }
}

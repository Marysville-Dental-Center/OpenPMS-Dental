# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
<#
.SYNOPSIS
Writes column-rows.sql: for the API trial, a row with a zero date for each date column and one with NULL for each text column that may hold it.

.DESCRIPTION
The columns come from the schema (information_schema of a scratch database made from db\init\new-database.sql and old-rows.sql, dropped at the end), so a new column gets its row by running this
again. A column that old-rows.sql has such a row for already gets the name only. For the rest there is a row of its own, in which that one column is odd and the others are as today.

Below and in column-values.txt is what the schema does not say: $leftOut, the tables without such rows; $valuesByColumn, what a column of that name holds in every table; column-values.txt, what the
columns of one table hold.

.EXAMPLE
.\tools\ApiTrial\New-ColumnRows.ps1
#>
[CmdletBinding(PositionalBinding=$false)]
param(
	[ValidateRange(1,65535)][int]$Port=3306,
	[string]$MariaDbBin=''
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$server='127.0.0.1'
$repoRoot=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
. (Join-Path $repoRoot 'tools\DevDbTls.ps1')
if($MariaDbBin -eq ''){
	$MariaDbBin=Get-ChildItem -Path (Join-Path $env:ProgramFiles 'MariaDB *\bin\mariadb.exe') -ErrorAction SilentlyContinue | Sort-Object { [version]($_.VersionInfo.FileVersion -replace '[^0-9.].*$','') } |
		Select-Object -Last 1 -ExpandProperty DirectoryName
	if(-not $MariaDbBin){ throw 'mariadb.exe was not found under Program Files. Pass -MariaDbBin.' }
}
$client=Join-Path $MariaDbBin 'mariadb.exe'

#Tables without rows here. Everything else that has such a column gets one.
$leftOut=@(
	#of features that this program does not have
	'anestheticdata anestheticrecord anesthmedsgiven anesthmedsintake anesthmedsinventory anesthmedsinventoryadj anesthmedsuppliers anesthvsdata apisubscription apptgeneralmessagesent apptnewpatthankyousent',
	'apptremindersent apptthankyousent asapcomm autocommexcludedate branding chatmsg chatuserattach chatuserod cloudaddress confirmationrequest deletedobj eclipboardimagecapture emailsecure',
	'emailsecureattach erouting eroutingaction eroutingactiondef eroutingdef eservicelog eserviceshortguid eservicesignal fhircontactpoint fhirsubscription instructor mobileappdevice',
	'mobiledatabyte mobilenotification msgtopaysent orionproc patientportalinvite paysuitepayment promotion promotionlog registrationkey reseller resellerservice schoolapproval schoolcoursesched sessiontoken',
	'smsphone toothgriddef userweb webschedrecall',
	#what a running program keeps of itself: who is at work, the signals between computers, the installed version, the last maintenance
	'activeinstance databasemaintenance entrylog forkrecordlock loginattempt scheduledprocess signalod updatehistory',
	#the wiki, which is being removed
	'wikilisthist wikipage wikipagehist'
) -split ' ' | Where-Object { $_ }

$patientColumns='PatNum','PatNumCust','PatNumRef','PatNumFrom','PatNumTo','Subscriber'
$valuesByColumn=@{
	AccountNum='7002801'; BillingType='7000010'; CarrierNum='7000001'; ClinicNum='7000001'; CodeNum='7000002'; DiseaseDefNum='{first:diseasedef}'; EmployeeNum='7000001'; FeeSched='7000001'
	IsHidden='1'; InsSubNum='7000001'; LaboratoryNum='{first:laboratory}'; PlanNum='7000001'; PriProv='7000001'; ProvBill='7000001'; ProvNum='7000001'; ProvTreat='7000001'
	SecUserNumEntry='7000001'; SecuUserNumEntry='7000001'; SupplierNum='7000001'; SupplyNum='7002702'; UserNum='7000001'
	#what stands on the table's own patient
	ClaimNum='{own}'; EFormNum='{own}'; OrthoChartRowNum='{own}'; PayNum='{own}'; PayPlanNum='{own}'; PerioExamNum='{own}'; ProcNum='{own}'; SheetNum='{own}'
}
#What the rows of a table stand on: made with the number {own} when the rows name it in this column.
$columnOfOwn=[ordered]@{ patient=''; procedurelog='ProcNum'; claim='ClaimNum'; payment='PayNum'; payplan='PayPlanNum'; sheet='SheetNum'; eform='EFormNum'; orthochartrow='OrthoChartRowNum'; perioexam='PerioExamNum' }
#column-values.txt: "table: column=value | column=value". "own table" is the row {own}; "beside table other" a row of the other table for each row of the table, with the same number.
$valuesByTable=@{}
$valuesOfOwn=@{}
$valuesBeside=@{}
foreach($line in [IO.File]::ReadAllLines((Join-Path $PSScriptRoot 'column-values.txt'))){
	if($line -eq '' -or $line.StartsWith('#')){ continue }
	$name,$list=$line -split ': ',2
	$pairs=[ordered]@{}
	foreach($pair in $list -split ' \| '){ $column,$value=$pair -split '=',2; $pairs[$column]=$value }
	$words=@($name -split ' ')
	if($words[0] -eq 'own'){ $valuesOfOwn[$words[1]]=$pairs }
	elseif($words[0] -eq 'beside'){ if(-not $valuesBeside.ContainsKey($words[1])){ $valuesBeside[$words[1]]=[ordered]@{} }; $valuesBeside[$words[1]][$words[2]]=$pairs }
	else{ $valuesByTable[$name]=$pairs }
}

$invariant=[Globalization.CultureInfo]::InvariantCulture
$database='synth_trial_'+[datetime]::UtcNow.ToString('yyMMddHHmmss',$invariant)+"_${PID}_"+(Get-Random -Minimum 1000 -Maximum 9999)
$connection=@("--host=$server","--port=$Port",'--user=root','--default-character-set=utf8mb3','--batch','--skip-column-names')+@(Get-DevDbTlsClientArguments $server $Port)
$tempFiles=New-Object System.Collections.Generic.List[string]

#Runs a SQL file, byte for byte; returns its rows, each an array of texts.
function Invoke-SqlFile([string]$path,[switch]$NoDatabase){
	$outFile=[IO.Path]::GetTempFileName(); $errFile=[IO.Path]::GetTempFileName()
	$tempFiles.Add($outFile); $tempFiles.Add($errFile)
	$arguments=if($NoDatabase){ $connection }else{ $connection+$database }
	$process=Start-Process -FilePath $client -ArgumentList ($arguments -join ' ') -Wait -PassThru -NoNewWindow -RedirectStandardInput $path -RedirectStandardOutput $outFile -RedirectStandardError $errFile
	if($process.ExitCode -ne 0){ throw ('mariadb.exe failed: '+[IO.File]::ReadAllText($errFile).Trim()) }
	foreach($line in [IO.File]::ReadAllLines($outFile)){ if($line){ ,($line -split "`t") } }
}

function Invoke-Sql([string]$sql,[switch]$NoDatabase){
	$file=[IO.Path]::GetTempFileName(); $tempFiles.Add($file)
	[IO.File]::WriteAllText($file,$sql,(New-Object Text.UTF8Encoding($false)))
	Invoke-SqlFile $file -NoDatabase:$NoDatabase
}

function Get-Value([string]$value,[long]$key,[long]$own,[string]$tableName){
	$value=$value.Replace('{key}',"$key").Replace('{own}',"$own").Replace('{table}',$tableName) -creplace '@dt\b','@day - INTERVAL 10 DAY + INTERVAL 9 HOUR' -creplace '@d\b','@day - INTERVAL 10 DAY'
	foreach($match in [regex]::Matches($value,'\{first:(\w+)\}')){
		$first=$tables[$match.Groups[1].Value].Number
		if($first -eq 0){ throw "$tableName names the first row of $($match.Groups[1].Value), which has none here." }
		$value=$value.Replace($match.Value,"$($first+1)")
	}
	return $value
}

function Get-Insert([string]$tableName,[string[]]$names,[string[]]$rows){
	$known=@($tables[$tableName].Columns | ForEach-Object { $_.Name })
	$unknown=@($names | Where-Object { $known -cnotcontains $_ })
	if($unknown.Count -gt 0){ throw "$tableName has no column $($unknown -join ', ')." }
	return "INSERT INTO $tableName ($($names -join ',')) VALUES`n  $($rows -join ",`n  ");"
}

#The rows with these numbers and values; the other text columns that may be NULL are blank, as the program writes them.
function Get-InsertOf([string]$tableName,$list,[long[]]$keys,[long]$own,[string]$of){
	$pairs=[ordered]@{}
	foreach($name in $list.Keys){ $pairs[$name]=$list[$name] }
	foreach($column in $tables[$tableName].Columns){ if($column.Kind -eq 'text' -and $column.IsNullable -and -not $pairs.Contains($column.Name)){ $pairs[$column.Name]="''" } }
	$rows=@(foreach($key in $keys){ '('+((@("$key")+@($pairs.Values | ForEach-Object { Get-Value $_ $key $own $of })) -join ',')+')' })
	return Get-Insert $tableName (@($tables[$tableName].Key)+@($pairs.Keys)) $rows
}

$previousPassword=$env:MYSQL_PWD
$isCreated=$false
try{
	$env:MYSQL_PWD="$env:SYNTH_DB_PASSWORD"
	Invoke-Sql "CREATE DATABASE ``$database`` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci;" -NoDatabase
	$isCreated=$true
	Invoke-SqlFile (Join-Path $repoRoot 'db\init\new-database.sql')
	Invoke-SqlFile (Join-Path $PSScriptRoot 'old-rows.sql')

	$columns=@(Invoke-Sql @"
SELECT c.TABLE_NAME,c.COLUMN_NAME,c.COLUMN_KEY,IF(c.DATA_TYPE IN ('date','datetime'),'date',IF(c.DATA_TYPE LIKE '%char' OR c.DATA_TYPE LIKE '%text','text','-')),c.IS_NULLABLE
FROM information_schema.COLUMNS c INNER JOIN information_schema.TABLES t ON t.TABLE_SCHEMA=c.TABLE_SCHEMA AND t.TABLE_NAME=c.TABLE_NAME
WHERE c.TABLE_SCHEMA=DATABASE() AND t.TABLE_TYPE='BASE TABLE' AND c.TABLE_NAME<>'openpms_trial_row' AND c.EXTRA NOT LIKE '%GENERATED%' ORDER BY c.TABLE_NAME,c.ORDINAL_POSITION;
"@ | ForEach-Object { [pscustomobject]@{ Table=$_[0]; Name=$_[1]; IsKey=$_[2] -eq 'PRI'; Kind=$_[3]; IsNullable=$_[4] -eq 'YES' } })
	$tables=[ordered]@{}
	foreach($column in $columns){
		if(-not $tables.Contains($column.Table)){ $tables[$column.Table]=[pscustomobject]@{ Name=$column.Table; Key=''; Columns=New-Object System.Collections.Generic.List[object]; Odd=New-Object System.Collections.Generic.List[object]; Number=[long]0 } }
		$tables[$column.Table].Columns.Add($column)
		if($column.IsKey){ $tables[$column.Table].Key=$column.Name }
	}
	$wrong=@(@($leftOut)+@($valuesByTable.Keys)+@($valuesOfOwn.Keys)+@($valuesBeside.Keys) | Where-Object { -not $tables.Contains($_) })
	if($wrong.Count -gt 0){ throw "No table of this name: $($wrong -join ', ')" }

	#Every column that can be odd, and the first row of old-rows.sql that is odd in it.
	$odd=@($columns | Where-Object { -not $_.IsKey -and $leftOut -notcontains $_.Table -and ($_.Kind -eq 'date' -or ($_.Kind -eq 'text' -and $_.IsNullable)) })
	$sql=New-Object Text.StringBuilder
	$null=$sql.AppendLine("SET SESSION sql_mode='';")
	foreach($column in $odd){
		$is=if($column.Kind -eq 'date'){ "='0000-00-00'" }else{ ' IS NULL' }
		$key=$tables[$column.Table].Key
		$null=$sql.AppendLine("SELECT '$($column.Table)','$($column.Name)',MIN(``$key``) FROM ``$($column.Table)`` WHERE ``$($column.Name)``$is AND ``$key``>=7000000;")
	}
	$found=@{}
	foreach($row in Invoke-Sql $sql.ToString()){ if($row[2] -ne 'NULL'){ $found["$($row[0]).$($row[1])"]=$row[2] } }
	$number=0
	foreach($column in $odd){
		if($found.ContainsKey("$($column.Table).$($column.Name)")){ continue }
		$table=$tables[$column.Table]
		if($table.Odd.Count -eq 0){ $number++; $table.Number=7100000+100*$number }
		$table.Odd.Add($column)
		if($table.Odd.Count -gt 99){ throw "More than 99 rows of $($table.Name)." }
	}

	$lines=New-Object System.Collections.Generic.List[string]
	foreach($table in @($tables.Values | Where-Object { $_.Number -gt 0 })){
		$own=$table.Number
		$specific=if($valuesByTable.ContainsKey($table.Name)){ $valuesByTable[$table.Name] }else{ [ordered]@{} }
		$isKeyNamed=$specific.Contains($table.Key)#ehrpatient: its key is the patient's number
		#What every row of the table holds, in the order of its columns; the others have the column's own default.
		$values=[ordered]@{}
		if(-not $isKeyNamed){ $values[$table.Key]='{key}' }
		foreach($column in $table.Columns){
			if($specific.Contains($column.Name)){ $values[$column.Name]=$specific[$column.Name] }
			elseif($column.IsKey){ continue }
			elseif($column.Kind -eq '-' -and $patientColumns -ccontains $column.Name){ $values[$column.Name]='{own}' }
			elseif($column.Kind -eq '-' -and $valuesByColumn.ContainsKey($column.Name)){ $values[$column.Name]=$valuesByColumn[$column.Name] }
			elseif($column.Kind -eq 'text' -and $column.IsNullable){ $values[$column.Name]="''" }#as the program writes it
			elseif($table.Odd -contains $column){ $values[$column.Name]="'0001-01-01'" }
		}
		$wrong=@($specific.Keys | Where-Object { -not $values.Contains($_) })
		if($wrong.Count -gt 0){ throw "$($table.Name) has no column $($wrong -join ', ')." }
		$lines.Add('')
		$lines.Add("-- $($table.Name)")
		$isOnPatient=(@($values.Values) -join ' ').Contains('{own}')
		foreach($parent in $columnOfOwn.Keys){
			$name=$columnOfOwn[$parent]
			$isNamed=if($name -eq ''){ $isOnPatient }else{ $values.Contains($name) -and $values[$name] -eq '{own}' }
			if($isNamed){ $lines.Add((Get-InsertOf $parent $valuesOfOwn[$parent] @($own) $own $table.Name)) }
		}
		$rows=New-Object System.Collections.Generic.List[string]
		$keys=New-Object System.Collections.Generic.List[long]
		foreach($column in $table.Odd){
			$key=$own+$keys.Count+1
			$keys.Add($key)
			$cells=@(foreach($name in $values.Keys){
				if($name -cne $column.Name){ Get-Value $values[$name] $key $own $table.Name }
				elseif($column.Kind -eq 'date'){ "'0000-00-00'" }
				else{ 'NULL' }
			})
			$rows.Add('('+($cells -join ',')+')')
			$found["$($table.Name).$($column.Name)"]="$key"
		}
		$lines.Add((Get-Insert $table.Name @($values.Keys) $rows.ToArray()))
		if($valuesBeside.ContainsKey($table.Name)){
			foreach($name in $valuesBeside[$table.Name].Keys){ $lines.Add((Get-InsertOf $name $valuesBeside[$table.Name][$name] $keys.ToArray() $own $table.Name)) }
		}
	}
	$names=@(foreach($column in $odd){
		"  ('$(if($column.Kind -eq 'date'){ 'zero-date' }else{ 'null-text' })-$($column.Name)','$($column.Table)',$($found["$($column.Table).$($column.Name)"]))"
	})

	$text=@"
/*
Old rows by column, for the trial of the areas (tools/ApiTrial/README.md): for each date column a row with a zero date (0000-00-00), for each text column that may be NULL one with NULL.
Made by New-ColumnRows.ps1 from the schema and column-values.txt: change those, not this file.

Run it once, after old-rows.sql, on which it stands. Its keys are 7,100,000 and higher: each table has a hundred of its own, of which the first is its patient and what else its rows stand on. In
a row one column is odd and the others are as today; what can be hidden is hidden. All of it is made up.

Tables without rows here: $($leftOut -join ' ').

Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
*/

SET NAMES utf8mb3;
SET @day=CAST(COALESCE(@trial_day,CURDATE()) AS DATE);
SET @old_sql_mode=@@SESSION.sql_mode, SESSION sql_mode='';
SET SESSION timestamp=UNIX_TIMESTAMP(@day + INTERVAL 12 HOUR);
$($lines -join "`n")

-- The rows by name: zero-date-<column> and null-text-<column>. A number below 7,100,000 is a row of old-rows.sql.
INSERT INTO openpms_trial_row (Kind,TableName,KeyNum) VALUES
$($names -join ",`n");

SET SESSION timestamp=DEFAULT;
SET SESSION sql_mode=@old_sql_mode;
"@
	[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'column-rows.sql'),($text -replace "`r`n","`n")+"`n",(New-Object Text.UTF8Encoding($false)))
	$countOwn=@($tables.Values | ForEach-Object { $_.Odd }).Count
	Write-Host "column-rows.sql: $($names.Count) columns, $countOwn with a row of their own, in $number tables."
}
finally{
	if($isCreated){
		try{ Invoke-Sql "DROP DATABASE IF EXISTS ``$database``;" -NoDatabase }
		catch{ Write-Warning "The scratch database $database is still there: $($_.Exception.Message)" }
	}
	$env:MYSQL_PWD=$previousPassword
	foreach($file in $tempFiles){ if(Test-Path -LiteralPath $file){ Remove-Item -LiteralPath $file -Force -Confirm:$false } }
}

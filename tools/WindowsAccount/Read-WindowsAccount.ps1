<#
.SYNOPSIS
Reads what the practice's Windows domain says of one account, and writes it into a small file (openpms-windows-account/1), so that whoever looks after the OpenPMS API server can link this account to the first administrator of Open PMS.

.DESCRIPTION
Run it on any computer of the Windows domain, signed in to Windows with an account of the domain. It needs no administrator, no password and nothing to install, and it changes nothing in the domain: it only reads.
The file holds the account's name, the person's name, whether the account is enabled, the domain, and when it was read. It holds no password. It counts for one hour.
There is a file only when the domain has answered. If there is no such account, the file says so.

.PARAMETER AccountName
The account's name in Windows, for example amy. CORP\amy and amy@corp.example.local are taken too.

.PARAMETER Path
Only when the server asks for it: the login path that the practice has stored, exactly as the server shows it. Without it, the script reads the domain itself.

.PARAMETER OutFile
Where the file goes. Without it: openpms-windows-account.json in the present folder.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File .\Read-WindowsAccount.ps1 amy
#>
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
[CmdletBinding()]
param(
	[Parameter(Position=0)][string]$AccountName='',
	[string]$Path='',
	[string]$OutFile='openpms-windows-account.json'
)
Set-StrictMode -Version 2.0

$script:FactsFormat='openpms-windows-account/1'

# The directory. Every attribute as the directory has it; a failure is thrown.
function New-DomainReader {
	return @{
		# The name of the domain that this computer's user is signed in to.
		GetDefaultNamingContext={
			$root=New-Object System.DirectoryServices.DirectoryEntry('LDAP://RootDSE')
			try { return [string]$root.psbase.Properties['defaultNamingContext'].Value }
			finally { $root.psbase.Dispose() }
		}
		# The entry at the path, both values from one reading.
		ReadEntry={
			param([string]$entryPath)
			$entry=New-Object System.DirectoryServices.DirectoryEntry($entryPath)
			try {
				$entry.psbase.RefreshCache([string[]]@('distinguishedName','objectGUID'))
				return @{ DistinguishedName=[string]$entry.psbase.Properties['distinguishedName'].Value; ObjectGuid=[byte[]]$entry.psbase.Properties['objectGUID'].Value }
			}
			finally { $entry.psbase.Dispose() }
		}
		# The users with this name at or below the path: no computer, no group, no contact.
		FindAccounts={
			param([string]$entryPath,[string]$name)
			$entry=New-Object System.DirectoryServices.DirectoryEntry($entryPath)
			$searcher=New-Object System.DirectoryServices.DirectorySearcher($entry,(Get-AccountFilter $name),[string[]]@('sAMAccountName','displayName','name','userAccountControl','accountExpires'),[System.DirectoryServices.SearchScope]::Subtree)
			$results=$null
			try {
				$results=$searcher.FindAll()
				$found=@()
				foreach($result in $results) {
					$account=@{}
					foreach($attribute in 'sAMAccountName','displayName','name','userAccountControl','accountExpires') {
						$values=$result.Properties[$attribute]
						$account[$attribute]=$(if($null -ne $values -and $values.Count -gt 0) { $values[0] } else { $null })
					}
					$found+=$account
				}
				return $found
			}
			finally {
				if($null -ne $results) { $results.Dispose() }
				$searcher.Dispose()
				$entry.psbase.Dispose()
			}
		}
	}
}

# A name as it may stand in a directory's filter (RFC 4515): nothing in it is an operator or a wildcard.
function Get-AccountFilter([string]$name) {
	$text=New-Object System.Text.StringBuilder
	foreach($c in $name.ToCharArray()) {
		if('\*()'.IndexOf($c) -ge 0 -or [int]$c -eq 0) { [void]$text.Append('\').Append(([int]$c).ToString('x2')) }
		else { [void]$text.Append($c) }
	}
	return '(&(objectCategory=person)(objectClass=user)(sAMAccountName='+$text.ToString()+'))'
}

# amy, from CORP\amy or amy@corp.example.local.
function Get-PlainAccountName([string]$typed) {
	$name=$typed.Trim()
	$slash=$name.LastIndexOf('\')
	if($slash -ge 0) { $name=$name.Substring($slash+1) }
	$at=$name.IndexOf('@')
	if($at -ge 0) { $name=$name.Substring(0,$at) }
	return $name.Trim()
}

# As Windows itself has it: not disabled, not expired. 0 and the largest number are "never". A locked account is enabled.
function Test-AccountEnabled($userAccountControl,$accountExpires,[DateTime]$now) {
	if($null -eq $userAccountControl) { throw 'The domain does not say whether the account is enabled.' }
	if(([int]$userAccountControl -band 2) -ne 0) { return $false }
	if($null -eq $accountExpires) { return $true }
	$expires=[long]$accountExpires
	return ($expires -le 0 -or $expires -gt $now.ToFileTimeUtc())
}

# What the file says. Throws when the directory did not answer, or not with what the file needs.
function Get-AccountFacts([hashtable]$Reader,[string]$AskedFor,[string]$StoredPath,[DateTime]$Now) {
	$entryPath=$StoredPath.Trim()
	# Stored without LDAP:// it means the same to the program and to the server; Windows wants it to read.
	if($entryPath -ne '' -and -not $entryPath.StartsWith('LDAP://',[StringComparison]::OrdinalIgnoreCase)) { $entryPath='LDAP://'+$entryPath }
	if($entryPath -eq '') {
		$context=& $Reader.GetDefaultNamingContext
		if([string]::IsNullOrEmpty($context)) { throw 'This computer does not say which Windows domain it belongs to.' }
		$entryPath='LDAP://'+$context
	}
	$entry=& $Reader.ReadEntry $entryPath
	if($null -eq $entry -or [string]::IsNullOrEmpty($entry.DistinguishedName) -or $null -eq $entry.ObjectGuid -or $entry.ObjectGuid.Length -ne 16) { throw "The domain did not say what is at $entryPath." }
	$found=@(& $Reader.FindAccounts $entryPath $AskedFor)
	if($found.Count -gt 1) { throw "The domain has more than one account $AskedFor at $entryPath." }
	$account=$null
	if($found.Count -eq 1) {
		$raw=$found[0]
		if([string]::IsNullOrEmpty([string]$raw['sAMAccountName'])) { throw 'The domain did not say the name of the account.' }
		$displayName=[string]$raw['displayName']
		if($displayName -eq '') { $displayName=[string]$raw['name'] }
		$account=[ordered]@{ Name=[string]$raw['sAMAccountName']; DisplayName=$displayName; IsEnabled=[bool](Test-AccountEnabled $raw['userAccountControl'] $raw['accountExpires'] $Now) }
	}
	return [ordered]@{
		Format=$script:FactsFormat
		ReadAt=$Now.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",[Globalization.CultureInfo]::InvariantCulture)
		Path=$(if($StoredPath -ne '') { $StoredPath } else { $entryPath })
		PathName=[string]$entry.DistinguishedName
		PathGuid=(New-Object System.Guid (,[byte[]]$entry.ObjectGuid)).ToString()
		AskedFor=$AskedFor
		Account=$account
	}
}

# The whole run: 0 and a file, or a message and no file (1: what was typed; 2: the domain; 3: the file).
function Invoke-ReadWindowsAccount([hashtable]$Reader,[string]$Typed,[string]$StoredPath,[string]$File,[DateTime]$Now) {
	$name=Get-PlainAccountName $Typed
	if($name -eq '') {
		Write-Host "Type the account's name in Windows, for example: .\Read-WindowsAccount.ps1 amy"
		Write-Host 'No file was written.'
		return 1
	}
	if($StoredPath -match '://' -and -not $StoredPath.Trim().StartsWith('LDAP://',[StringComparison]::OrdinalIgnoreCase)) {
		Write-Host "The path is not one of a Windows domain (LDAP://...): $StoredPath"
		Write-Host 'No file was written.'
		return 1
	}
	$fullPath=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($File)
	# Only a file of this script is written over.
	if(Test-Path -LiteralPath $fullPath) {
		$isOurs=$false
		if(Test-Path -LiteralPath $fullPath -PathType Leaf) {
			$isOurs=(Get-Item -LiteralPath $fullPath).Length -lt 65536 -and [IO.File]::ReadAllText($fullPath).Contains($script:FactsFormat)
		}
		if(-not $isOurs) {
			Write-Host "There is something else already, which stays as it is: $fullPath"
			Write-Host 'Choose another place with -OutFile. No file was written.'
			return 3
		}
	}
	try { $facts=Get-AccountFacts $Reader $name $StoredPath $Now }
	catch {
		Write-Host "The Windows domain could not be read: $($_.Exception.GetBaseException().Message)"
		Write-Host 'Run this on a computer of the domain, signed in to Windows with an account of the domain. No file was written.'
		return 2
	}
	try { [IO.File]::WriteAllText($fullPath,(ConvertTo-Json -InputObject $facts -Depth 3)+"`r`n",(New-Object System.Text.UTF8Encoding($false))) }
	catch {
		Write-Host "The file could not be written: $($_.Exception.GetBaseException().Message)"
		return 3
	}
	if($null -eq $facts.Account) { Write-Host "The domain has no user account $name at $($facts.Path). The file says so." }
	else {
		$state=$(if($facts.Account.IsEnabled) { 'enabled' } else { 'NOT enabled: it is switched off or has expired' })
		Write-Host "$($facts.Account.Name), $($facts.Account.DisplayName): $state"
	}
	Write-Host "Domain: $($facts.PathName)"
	Write-Host "Written: $fullPath"
	Write-Host 'It holds no password. Take it to the server within the hour.'
	return 0
}

if($MyInvocation.InvocationName -ne '.') {
	exit (Invoke-ReadWindowsAccount (New-DomainReader) $AccountName $Path $OutFile ([DateTime]::UtcNow))
}

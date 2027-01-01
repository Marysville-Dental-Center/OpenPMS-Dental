// tools/WindowsAccount/Read-WindowsAccount.ps1: what the Windows domain says of one account, in a file. Windows PowerShell runs the script against a stand-in for the directory; no test asks a domain.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace SignatureTests {
	[TestClass]
	public class WindowsAccountFactsTests {
		private const string PATH="LDAP://DC=example,DC=local";
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		///<summary>The account as a directory has it; each test says what is different.</summary>
		private const string AMY="@{ sAMAccountName='amy'; displayName='Amy Synthetic'; name='Amy S'; userAccountControl=512; accountExpires=[long]9223372036854775807 }";
		private string _folder="";

		private static string PathScript {
			get {
				DirectoryInfo? directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
				while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"NOTICE"))) {
					directoryInfo=directoryInfo.Parent;
				}
				return Path.Combine(directoryInfo!.FullName,"tools","WindowsAccount","Read-WindowsAccount.ps1");
			}
		}

		private string PathFile => Path.Combine(_folder,"facts.json");

		[TestInitialize]
		public void Begin() {
			_folder=Path.Combine(Path.GetTempPath(),"opms_account_facts_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void End() {
			Directory.Delete(_folder,true);
		}

		///<summary>Runs the script's own code. accounts: what the search finds; entry: what is at the path; context: the domain of who is signed in.</summary>
		private (int exitCode,string output) Run(string typed,string accounts,string storedPath="",string? entry=null,string context="'DC=example,DC=local'",string now="2026-12-29T20:15:00Z") {
			string bytes=string.Join(",",new Guid(GUID).ToByteArray());
			entry??="@{ DistinguishedName=($entryPath -replace '^LDAP://([^/]*/)?',''); ObjectGuid=[byte[]]("+bytes+") }";
			string pathRunner=Path.Combine(_folder,"run.ps1");
			File.WriteAllText(pathRunner,
				"$ErrorActionPreference='Stop'\r\n. "+Quote(PathScript)+"\r\n"
				+"$reader=@{\r\n"
				+"GetDefaultNamingContext={ "+context+" }\r\n"
				+"ReadEntry={ param([string]$entryPath) Write-Host \"ENTRY $entryPath\"; "+entry+" }\r\n"
				+"FindAccounts={ param([string]$entryPath,[string]$name) Write-Host \"FIND $entryPath $(Get-AccountFilter $name)\"; @("+accounts+") }\r\n}\r\n"
				+"$now=[DateTime]::Parse('"+now+"',[Globalization.CultureInfo]::InvariantCulture,[Globalization.DateTimeStyles]::AdjustToUniversal)\r\n"
				+"exit (Invoke-ReadWindowsAccount $reader "+Quote(typed)+" "+Quote(storedPath)+" "+Quote(PathFile)+" $now)\r\n",new UTF8Encoding(true));
			ProcessStartInfo processStartInfo=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe")) { UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true };
			foreach(string argument in new[] { "-NoProfile","-NonInteractive","-ExecutionPolicy","Bypass","-File",pathRunner }) {
				processStartInfo.ArgumentList.Add(argument);
			}
			processStartInfo.Environment.Remove("PSModulePath");//that of the newer PowerShell, when the tests were started from it, hides Windows' own modules
			using Process process=Process.Start(processStartInfo)!;
			System.Threading.Tasks.Task<string> taskError=process.StandardError.ReadToEndAsync();
			string output=process.StandardOutput.ReadToEnd();
			process.WaitForExit();
			Assert.AreEqual("",taskError.Result,output);
			return (process.ExitCode,output);
		}

		private static string Quote(string text) {
			return "'"+text.Replace("'","''")+"'";
		}

		private JsonElement ReadFacts() {
			byte[] arrayBytes=File.ReadAllBytes(PathFile);
			Assert.AreEqual((byte)'{',arrayBytes[0],"No byte order mark.");
			using JsonDocument jsonDocument=JsonDocument.Parse(arrayBytes);
			return jsonDocument.RootElement.Clone();
		}

		private void AssertNoFile(int exitCodeExpected,(int exitCode,string output) run,string text) {
			Assert.AreEqual(exitCodeExpected,run.exitCode,run.output);
			StringAssert.Contains(run.output,text);
			StringAssert.Contains(run.output,"No file was written.");
			Assert.IsFalse(File.Exists(PathFile));
		}

		[TestMethod]
		public void AnAccount_HasEveryMember() {
			(int exitCode,string output)=Run("amy",AMY);
			Assert.AreEqual(0,exitCode,output);
			JsonElement facts=ReadFacts();
			CollectionAssert.AreEqual(new[] { "Format","ReadAt","Path","PathName","PathGuid","AskedFor","Account" },facts.EnumerateObject().Select(x => x.Name).ToArray());
			Assert.AreEqual("openpms-windows-account/1",facts.GetProperty("Format").GetString());
			Assert.AreEqual("2026-12-29T20:15:00Z",facts.GetProperty("ReadAt").GetString());
			Assert.AreEqual(PATH,facts.GetProperty("Path").GetString());
			Assert.AreEqual("DC=example,DC=local",facts.GetProperty("PathName").GetString());
			Assert.AreEqual(GUID,facts.GetProperty("PathGuid").GetString(),"As the program compares it: lower case, no braces.");
			Assert.AreEqual("amy",facts.GetProperty("AskedFor").GetString());
			JsonElement account=facts.GetProperty("Account");
			CollectionAssert.AreEqual(new[] { "Name","DisplayName","IsEnabled" },account.EnumerateObject().Select(x => x.Name).ToArray());
			Assert.AreEqual(("amy","Amy Synthetic",true),(account.GetProperty("Name").GetString(),account.GetProperty("DisplayName").GetString(),account.GetProperty("IsEnabled").GetBoolean()));
			StringAssert.Contains(output,"ENTRY "+PATH);
			StringAssert.Contains(output,"It holds no password.");
		}

		///<summary>The stored path is read and repeated character for character, also a part of the domain, a server's name and other capitals.</summary>
		[TestMethod]
		public void AStoredPath_IsRepeatedAsItIs() {
			const string STORED="ldap://dc1.example.local/OU=Staff, dc=Example,DC=local";
			(int exitCode,string output)=Run("amy",AMY,storedPath:STORED,context:"throw 'not asked'",entry:"@{ DistinguishedName='OU=Staff,DC=example,DC=local'; ObjectGuid=[byte[]](1..16) }");
			Assert.AreEqual(0,exitCode,output);
			JsonElement facts=ReadFacts();
			Assert.AreEqual(STORED,facts.GetProperty("Path").GetString());
			Assert.AreEqual("OU=Staff,DC=example,DC=local",facts.GetProperty("PathName").GetString());
			Assert.AreEqual(new Guid(Enumerable.Range(1,16).Select(x => (byte)x).ToArray()).ToString(),facts.GetProperty("PathGuid").GetString());
			StringAssert.Contains(output,"FIND "+STORED+" ");
		}

		[TestMethod]
		[DataRow("CORP\\amy","amy")]
		[DataRow("amy@corp.example.local","amy")]
		[DataRow("  amy ","amy")]
		public void TheName_AsPeopleTypeIt(string typed,string askedFor) {
			(int exitCode,string output)=Run(typed,AMY);
			Assert.AreEqual(0,exitCode,output);
			Assert.AreEqual(askedFor,ReadFacts().GetProperty("AskedFor").GetString());
			StringAssert.Contains(output,"(&(objectCategory=person)(objectClass=user)(sAMAccountName="+askedFor+"))");
		}

		///<summary>Nothing in a name is an operator of the search, and the search asks as the program's own does.</summary>
		[TestMethod]
		public void AName_IsNoWildcard() {
			const string NAME="a*(b)c";
			(int exitCode,string output)=Run(NAME,"");
			Assert.AreEqual(0,exitCode,output);
			StringAssert.Contains(output,"(sAMAccountName="+WindowsAccountCheck.EscapeForFilter(NAME)+"))");
			Assert.AreEqual(NAME,ReadFacts().GetProperty("AskedFor").GetString());
		}

		///<summary>The domain answered that there is none: that is an answer, so there is a file.</summary>
		[TestMethod]
		public void NoSuchAccount_IsNullInTheFile() {
			(int exitCode,string output)=Run("nobody","");
			Assert.AreEqual(0,exitCode,output);
			Assert.AreEqual(JsonValueKind.Null,ReadFacts().GetProperty("Account").ValueKind);
			StringAssert.Contains(output,"has no user account nobody");
		}

		[TestMethod]
		[DataRow(512,0L,true,"normal, never expires")]
		[DataRow(514,0L,false,"disabled")]
		[DataRow(512,133000000000000000L,false,"expired in 2022")]
		[DataRow(512,157000000000000000L,true,"expires in 2098")]
		[DataRow(528,0L,true,"locked: Windows ends that by itself")]
		public void IsEnabled_AsTheProgramHasIt(int userAccountControl,long accountExpires,bool isEnabled,string what) {
			(int exitCode,string output)=Run("amy",AMY.Replace("512",userAccountControl.ToString()).Replace("9223372036854775807",accountExpires.ToString()));
			Assert.AreEqual(0,exitCode,output);
			Assert.AreEqual(isEnabled,ReadFacts().GetProperty("Account").GetProperty("IsEnabled").GetBoolean(),what);
			DirectoryAccountState directoryAccountState=WindowsAccountCheck.GetState(userAccountControl,userAccountControl,accountExpires,new DateTime(2026,12,29,20,15,0,DateTimeKind.Utc));
			Assert.AreEqual(isEnabled,directoryAccountState!=DirectoryAccountState.Off,what);
			Assert.AreEqual(!isEnabled,output.Contains("NOT enabled"),what);
		}

		///<summary>The person's name: displayName, else the entry's own, else blank. Every character comes through.</summary>
		[TestMethod]
		public void ThePersonsName() {
			Run("amy",AMY.Replace("'Amy Synthetic'","\"Zo\u00eb `\"Zee`\" O'Example\""));
			Assert.AreEqual("Zo\u00eb \"Zee\" O'Example",ReadFacts().GetProperty("Account").GetProperty("DisplayName").GetString());
			Run("amy",AMY.Replace("'Amy Synthetic'","$null"));
			Assert.AreEqual("Amy S",ReadFacts().GetProperty("Account").GetProperty("DisplayName").GetString());
			Run("amy",AMY.Replace("'Amy Synthetic'","$null").Replace("'Amy S'","$null"));
			Assert.AreEqual("",ReadFacts().GetProperty("Account").GetProperty("DisplayName").GetString());
		}

		///<summary>The name is written as the directory has it, not as it was typed.</summary>
		[TestMethod]
		public void TheAccountsName_IsTheDirectorys() {
			Run("AMY",AMY.Replace("'amy'","'Amy'"));
			JsonElement facts=ReadFacts();
			Assert.AreEqual(("AMY","Amy"),(facts.GetProperty("AskedFor").GetString(),facts.GetProperty("Account").GetProperty("Name").GetString()));
		}

		///<summary>A file always means that the domain has answered with all that it needs.</summary>
		[TestMethod]
		public void WithoutAnAnswer_ThereIsNoFile() {
			AssertNoFile(2,Run("amy",AMY,context:"throw 'The server is not operational.'"),"could not be read: The server is not operational.");
			AssertNoFile(2,Run("amy",AMY,context:"''"),"does not say which Windows domain");
			AssertNoFile(2,Run("amy",AMY,entry:"throw 'There is no such object on the server.'"),"There is no such object on the server.");
			AssertNoFile(2,Run("amy",AMY,entry:"@{ DistinguishedName=''; ObjectGuid=[byte[]](1..16) }"),"did not say what is at "+PATH);
			AssertNoFile(2,Run("amy",AMY,entry:"@{ DistinguishedName='DC=example,DC=local'; ObjectGuid=$null }"),"did not say what is at "+PATH);
			AssertNoFile(2,Run("amy","$(throw 'The search was refused.')"),"The search was refused.");
			AssertNoFile(2,Run("amy",AMY.Replace("512","$null")),"does not say whether the account is enabled");
			AssertNoFile(2,Run("amy",AMY+","+AMY),"more than one account");
		}

		///<summary>The program and the server take a stored path without LDAP:// too. Windows is asked with it, and the file repeats what is stored.</summary>
		[TestMethod]
		public void AStoredPathWithoutItsScheme_IsReadWithIt() {
			(int exitCode,string output)=Run("amy",AMY,storedPath:"DC=example,DC=local");
			Assert.AreEqual(0,exitCode,output);
			Assert.AreEqual("DC=example,DC=local",ReadFacts().GetProperty("Path").GetString());
			StringAssert.Contains(output,"ENTRY "+PATH);
		}

		[TestMethod]
		public void WhatIsTyped_IsLookedAtBeforeTheDomainIsAsked() {
			(int exitCode,string output) runBlank=Run("CORP\\",AMY,context:"throw 'asked'");
			AssertNoFile(1,runBlank,"Type the account's name");
			(int exitCode,string output) runPath=Run("amy",AMY,storedPath:"WinNT://CORP");
			AssertNoFile(1,runPath,"is not one of a Windows domain");
			Assert.IsFalse(runPath.output.Contains("ENTRY "),runPath.output);
		}

		///<summary>An earlier file of the script is written over; anything else at that place stays. A failed run leaves an earlier file as it was, with its own time.</summary>
		[TestMethod]
		public void OnlyItsOwnFile_IsWrittenOver() {
			Run("amy",AMY);
			Run("amy",AMY,now:"2026-12-29T20:30:00Z");
			Assert.AreEqual("2026-12-29T20:30:00Z",ReadFacts().GetProperty("ReadAt").GetString());
			Assert.AreEqual(2,Run("amy",AMY,context:"throw 'away'",now:"2026-12-29T21:00:00Z").exitCode);
			Assert.AreEqual("2026-12-29T20:30:00Z",ReadFacts().GetProperty("ReadAt").GetString());
			File.WriteAllText(PathFile,"something else");
			(int exitCode,string output)=Run("amy",AMY);
			Assert.AreEqual(3,exitCode,output);
			Assert.AreEqual("something else",File.ReadAllText(PathFile));
		}

		///<summary>Windows PowerShell 5.1 reads a script without a byte order mark in the computer's code page, so it is ASCII. It asks for no password, changes nothing in the directory and needs no module.</summary>
		[TestMethod]
		public void TheScript_OnlyReads() {
			string source=File.ReadAllText(PathScript);
			Assert.IsTrue(source.All(x => x<128));
			foreach(string word in new[] { "CommitChanges","SetInfo","SetPassword","Get-Credential","SecureString","Import-Module","Read-Host","Invoke-WebRequest","Invoke-Expression",".Add('" }) {
				Assert.IsFalse(source.Contains(word,StringComparison.OrdinalIgnoreCase),word);
			}
			Assert.IsTrue(source.Contains("RefreshCache([string[]]@('distinguishedName','objectGUID'))"),"Name and identifier come from one reading.");
		}
	}
}

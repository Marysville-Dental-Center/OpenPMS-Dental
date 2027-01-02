// PUBLIC-INSTALL (docs/specs/public-install.md, section 3): tools/workstation/Connect-Workstation.ps1 with a stand-in for the computer: nothing is installed, no settings are changed and no certificate is imported.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalDbSettings;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class ConnectWorkstationTests {
		private const string PASSWORD="Synthetic-Horse-7";
		private string _folder;

		[TestInitialize]
		public void SetUp() {
			_folder=Path.Combine(Path.GetTempPath(),"opms connect "+Guid.NewGuid().ToString("N"));//a blank, as on many sticks
			Directory.CreateDirectory(_folder);
			File.WriteAllText(Path.Combine(_folder,"address.txt"),"pms.example.com:8443\r\n");
			File.WriteAllText(Path.Combine(_folder,"office-ca.pem"),"made up");
			File.WriteAllText(Path.Combine(_folder,"workstation.pfx"),"made up");
			File.WriteAllText(Path.Combine(_folder,"secrets.txt"),"PfxPassword="+PASSWORD);
		}

		[TestCleanup]
		public void CleanUp() {
			Directory.Delete(_folder,true);
		}

		private static string FolderScripts {
			get {
				DirectoryInfo directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
				while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"NOTICE"))) {
					directoryInfo=directoryInfo.Parent;
				}
				return Path.Combine(directoryInfo.FullName,"tools","workstation");
			}
		}

		private string FolderRuntime => Path.Combine(_folder,"runtime");

		private static string Quote(string text) {
			return "'"+text.Replace("'","''")+"'";
		}

		///<summary>The script's own code. Each program that it runs is printed as RUN name|arguments; codeTool and codeProgram are their exit codes, lineTool and lineProgram what they write into their log.</summary>
		private (int exitCode,string output,List<string> listRuns) Run(string version="1.0.1",string program="C:\\Program Files\\Open PMS - Dental",bool isAdministrator=true,int codeTool=0,string lineTool="",int codeProgram=0,
			string lineProgram="The program gets through to its sign-in on this computer.",int codeSetup=0,bool isConnectKnown=true,bool isOther=false,string runtime="14.44",bool hasInternet=true,bool isRuntimeSetup=true,int codeRuntime=0,string runtimeAfter="14.44",
			string lineSetup="",string versionAfter="1.0.1",bool hasOpenDental=false)
		{
			string pathRunner=Path.Combine(_folder,"run.ps1");
			File.WriteAllText(pathRunner,"$ErrorActionPreference='Stop'\r\n. "+Quote(Path.Combine(FolderScripts,"Connect-Workstation.ps1"))+"\r\n$script:program="+Quote(program)+"\r\n$script:runtime="+(runtime=="" ? "$null" : "[Version]"+Quote(runtime))+"\r\n$script:version="+Quote(version)+"\r\n$computer=@{\r\nKnowsKeep={ $true }\r\nHasOpenDental={ $"+hasOpenDental.ToString().ToLower()+" }\r\n"
				+"IsAdministrator={ $"+isAdministrator.ToString().ToLower()+" }\r\nFindProgram={ $script:program }\r\nGetVersion={ param([string]$folder) $script:version }\r\nKnowsConnect={ param([string]$folder) $"+isConnectKnown.ToString().ToLower()+" }\r\n"
				+"GetRuntime={ $script:runtime }\r\nIsRuntimeSetup={ param([string]$file) Write-Host \"CHECKED $file|$([IO.File]::ReadAllText($file))\"; $"+isRuntimeSetup.ToString().ToLower()+" }\r\nFolderForRuntime={ "+Quote(FolderRuntime)+" }\r\n"
				+"Download={ param([string]$url,[string]$path) Write-Host \"RUN download|$url\"; "+(hasInternet ? "[IO.File]::WriteAllText($path,'from Microsoft')" : "throw 'The remote name could not be resolved.'")+" }\r\n"
				+"Run={ param([string]$file,[string]$arguments,[int]$minutes)\r\n$name=[IO.Path]::GetFileName($file); Write-Host \"RUN $name|$arguments\"\r\n"
				+"$code=0; $line=''\r\nif($name -eq 'OpenPmsDentalDbSettings.exe') { $code="+codeTool+"; $line="+Quote(lineTool)+" }\r\n"
				+"elseif($name -eq 'vc_redist.x64.exe') { Write-Host \"STARTED $file\"; $code="+codeRuntime+"; if($code -eq 0 -or $code -eq 3010) { $script:runtime=[Version]"+Quote(runtimeAfter)+" } }\r\n"
				+"elseif($name -eq 'OpenPmsDental.exe') { $code="+codeProgram+"; $line="+Quote(lineProgram)+" }\r\nelse { $code="+codeSetup+"; $line="+Quote(lineSetup)+"; if($code -eq 0 -or $code -eq 10) { $script:program='C:\\Program Files\\Open PMS - Dental'; if($arguments -match '/APIADDRESS=') { $script:version="+Quote(versionAfter)+" } } }\r\n"
				+"if($line -ne '' -and $arguments -match '/log=\"([^\"]+)\"') { [IO.File]::WriteAllText($Matches[1],$line) }\r\nreturn $code }\r\n}\r\n"
				+"exit (Invoke-ConnectWorkstation $computer "+Quote(_folder)+" $"+isOther.ToString().ToLower()+")\r\n",new UTF8Encoding(true));
			(int exitCode,string output)=Start(pathRunner);
			return (exitCode,output,output.Split(new[] { "\r\n","\n" },StringSplitOptions.None).Where(x => x.StartsWith("RUN ")).Select(x => x.Substring(4)).ToList());
		}

		private static (int exitCode,string output) Start(string pathRunner) {
			ProcessStartInfo processStartInfo=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe")) { UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true };
			foreach(string argument in new[] { "-NoProfile","-NonInteractive","-ExecutionPolicy","Bypass","-File",pathRunner }) {
				processStartInfo.ArgumentList.Add(argument);
			}
			processStartInfo.Environment.Remove("PSModulePath");
			using(Process process=Process.Start(processStartInfo)) {
				System.Threading.Tasks.Task<string> taskError=process.StandardError.ReadToEndAsync();
				string output=process.StandardOutput.ReadToEnd();
				process.WaitForExit();
				Assert.AreEqual("",taskError.Result,output);
				Assert.IsFalse(output.Contains(PASSWORD),"The password is never shown.");
				return (process.ExitCode,output);
			}
		}

		[TestMethod]
		public void Connected_TheToolThenTheProgramItself() {
			(int exitCode,string output,List<string> listRuns)=Run();
			Assert.AreEqual(0,exitCode,output);
			StringAssert.Contains(output,"\nCONNECTED.");
			StringAssert.Contains(output,"The program gets through to its sign-in on this computer.");
			CollectionAssert.AreEqual(new[] { "OpenPmsDentalDbSettings.exe","OpenPmsDental.exe" },listRuns.Select(x => x.Split('|')[0]).ToArray());
			StringAssert.StartsWith(listRuns[1],"OpenPmsDental.exe|/check-start /log=\"");
			//The tool takes the switches as they are: Windows takes the quotes off, and the four files arrive.
			string arguments=listRuns[0].Split('|')[1];
			DbSettingsArgs dbSettingsArgs=DbSettingsArgs.Parse(System.Text.RegularExpressions.Regex.Matches(arguments,"(?:[^\\s\"]|\"[^\"]*\")+").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Value.Replace("\"","")).ToArray());
			Assert.IsTrue(dbSettingsArgs.IsSilent && dbSettingsArgs.IsConnect && !dbSettingsArgs.IsConnectOther);
			Assert.AreEqual("pms.example.com:8443",dbSettingsArgs.ApiAddress);
			Assert.AreEqual(Path.Combine(_folder,"office-ca.pem"),dbSettingsArgs.CaFile);
			Assert.AreEqual(Path.Combine(_folder,"workstation.pfx"),dbSettingsArgs.PfxFile);
			Assert.AreEqual(Path.Combine(_folder,"secrets.txt"),dbSettingsArgs.SecretsFile);
			Assert.AreEqual("",dbSettingsArgs.GetDatabaseSwitchProblem());
		}

		///<summary>The settings tool's test can be good and the program can still not get through: that is said, and is no success.</summary>
		[TestMethod]
		public void TheProgramDoesNotGetThrough_IsNotConnected() {
			(int exitCode,string output,_)=Run(codeProgram:3,lineProgram:"No client certificate (ClientCertThumbprint).");
			Assert.AreEqual(6,exitCode,output);
			StringAssert.Contains(output,"NOT READY.");
			StringAssert.Contains(output,"No client certificate (ClientCertThumbprint).");
			Assert.IsFalse(output.Contains("\nCONNECTED."),output);
			//Exit code 0 without a word is no answer: a program that ends before it gets to the question ends so.
			(exitCode,output,_)=Run(lineProgram:"");
			Assert.AreEqual(6,exitCode,output);
			StringAssert.Contains(output,"NOT READY.");
		}

		///<summary>The certificate's key can't be read by ordinary users: the check itself runs as an administrator and would not notice.</summary>
		[TestMethod]
		public void AKeyThatUsersCannotRead_IsNotConnectedForEverybody() {
			(int exitCode,string output,List<string> listRuns)=Run(codeTool:8,lineTool:"2026-12-31 10:00:00 OpenPmsDentalDbSettings.exe exit=8 Saved. The users could not be given read access to the key.");
			Assert.AreEqual(6,exitCode,output);
			StringAssert.Contains(output,"NOT READY FOR EVERYBODY.");
			StringAssert.Contains(output,"\nSaved. The users could not be given read access to the key.");
			Assert.AreEqual(2,listRuns.Count);
		}

		///<summary>What the tool left behind changes nothing for the people who work there: else the computer would never count as connected.</summary>
		[TestMethod]
		public void AnyOtherRemarkOfTheTool_StandsUnderConnected() {
			(int exitCode,string output,_)=Run(lineTool:"2026-12-31 10:00:00 OpenPmsDentalDbSettings.exe exit=0 Saved. An earlier key was left aside.");
			Assert.AreEqual(0,exitCode,output);
			StringAssert.Contains(output,"\nCONNECTED.");
			StringAssert.Contains(output,"\nSaved. An earlier key was left aside.");
		}

		[TestMethod]
		public void ConnectedWithAnotherServer_StaysSo_UnlessItIsMeant() {
			(int exitCode,string output,List<string> listRuns)=Run(codeTool:9,lineTool:"This computer is connected with pms.example.org.");
			Assert.AreEqual(7,exitCode,output);
			StringAssert.Contains(output,"connect.cmd /other");
			StringAssert.Contains(output,"This computer is connected with pms.example.org.");
			Assert.AreEqual(1,listRuns.Count);
			(exitCode,output,listRuns)=Run(isOther:true);
			Assert.AreEqual(0,exitCode,output);
			StringAssert.Contains(listRuns[0]," /connectother ");
		}

		[TestMethod]
		public void TheServerDoesNotAnswer_SaysTheToolsWords_AndTheProgramIsNotAsked() {
			(int exitCode,string output,List<string> listRuns)=Run(codeTool:4,lineTool:"2026-12-31 10:00:00 OpenPmsDentalDbSettings.exe exit=4 The OpenPMS API at pms.example.com:8443 did not answer within 20 seconds.");
			Assert.AreEqual(5,exitCode,output);
			StringAssert.Contains(output,"NOT CONNECTED.");
			StringAssert.Contains(output,"\nThe OpenPMS API at pms.example.com:8443 did not answer within 20 seconds.");
			Assert.AreEqual(1,listRuns.Count);
		}

		///<summary>A version before 1.0 shows the same certificate to the practice's database: another one there would lock it out.</summary>
		[TestMethod]
		public void AVersionWithoutAServer_IsLeftAlone() {
			foreach(string version in new[] { "0.5.3","","x" }) {
				(int exitCode,string output,List<string> listRuns)=Run(version:version);
				Assert.AreEqual(4,exitCode,output);
				StringAssert.Contains(output,"Nothing was changed.");
				Assert.AreEqual(0,listRuns.Count);
			}
		}

		private static readonly string _reasonOfSetup="2027-01-01 10:00:00.123   Running OpenPmsDentalDbSettings.exe\r\n2027-01-01 10:00:05.123   Nothing was changed on this computer.\r\n                          \r\n"
			+"                          The server at pms.example.com has not brought the practice's database to this version yet.\r\n2027-01-01 10:00:05.200   Deinitializing Setup.\r\n";

		///<summary>With a setup in the folder it gives way to it. The setup gets the folder's address and files, and asks the practice's server itself; no password is on its command line.</summary>
		[TestMethod]
		public void AVersionWithoutAServer_IsReplacedByTheSetupInTheFolder() {
			File.WriteAllText(Path.Combine(_folder,"OpenPmsDental-1.0.1-Setup.exe"),"made up");
			foreach(int codeSetup in new[] { 0,10 }) {//10: the files are there, and the connection is set up next
				(int exitCode,string output,List<string> listRuns)=Run(version:"0.5.3",codeSetup:codeSetup);
				Assert.AreEqual(0,exitCode,output);
				StringAssert.Contains(output,"\nCONNECTED.");
				CollectionAssert.AreEqual(new[] { "OpenPmsDental-1.0.1-Setup.exe","OpenPmsDentalDbSettings.exe","OpenPmsDental.exe" },listRuns.Select(x => x.Split('|')[0]).ToArray());
				StringAssert.Contains(listRuns[0],"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /APIADDRESS=pms.example.com:8443 /DBCA=\""+Path.Combine(_folder,"office-ca.pem")+"\" /DBPFX=\""+Path.Combine(_folder,"workstation.pfx")
					+"\" /DBSECRETSFILE=\""+Path.Combine(_folder,"secrets.txt")+"\" /LOG=\"");
				StringAssert.Contains(listRuns[1],"|/silent /connect /keepold /apiaddress=","Where the setup did not finish the connection, this save takes the old one out, and it is kept too.");
			}
		}

		///<summary>The server isn't ready: the setup changes nothing, and the person reads why, without the times of the setup's log.</summary>
		[TestMethod]
		public void TheServerRefusesTheReplacement_TheOldVersionStays_AndTheReasonIsSaid() {
			File.WriteAllText(Path.Combine(_folder,"OpenPmsDental-1.0.1-Setup.exe"),"made up");
			(int exitCode,string output,List<string> listRuns)=Run(version:"0.5.3",codeSetup:7,lineSetup:_reasonOfSetup);
			Assert.AreEqual(4,exitCode,output);
			StringAssert.Contains(output,"NOT CONNECTED. Nothing was changed: Open PMS 0.5.3 goes on working as before.\nThe server at pms.example.com has not brought the practice's database to this version yet.\n");
			Assert.IsFalse(output.Contains("2027-01-01") || output.Contains("Deinitializing"),output);
			Assert.AreEqual(1,listRuns.Count,"Neither the settings tool nor the program is asked.");
			(exitCode,output,listRuns)=Run(version:"0.5.3",codeSetup:5);
			Assert.AreEqual(3,exitCode,output);
			StringAssert.Contains(output,"exit code 5");
			//A setup that says it is done and left the old version.
			(exitCode,output,listRuns)=Run(version:"0.5.3",versionAfter:"0.5.3");
			Assert.AreEqual(3,exitCode,output);
			Assert.AreEqual(1,listRuns.Count);
			//A setup that works without a server never goes over anything.
			File.Move(Path.Combine(_folder,"OpenPmsDental-1.0.1-Setup.exe"),Path.Combine(_folder,"OpenPmsDental-0.5.3-Setup.exe"));
			(exitCode,output,listRuns)=Run(version:"0.5.2");
			Assert.AreEqual(4,exitCode,output);
			Assert.AreEqual(0,listRuns.Count);
		}

		///<summary>Open Dental stays, and the person is told so: on each computer where it is, and only there.</summary>
		[TestMethod]
		public void OpenDentalBesideIt_StaysAndIsNamed() {
			(int exitCode,string output,List<string> listRuns)=Run(hasOpenDental:true);
			Assert.AreEqual(0,exitCode,output);
			StringAssert.Contains(output,"Open Dental is still on this computer. It is the way back: don't work in it.");
			Assert.AreEqual(2,listRuns.Count);
			Assert.IsFalse(Run().output.Contains("Open Dental is"));
		}

		///<summary>connect.cmd /look. Nothing is run; the stand-in has no way to.</summary>
		private (int exitCode,string output) Look(string windows="@{ Name='Windows 11 Pro'; Build=26100; IsServer=$false; Domain='corp.example.com' }",string program="",string version="",string waiting="[ordered]@{ 'X-ray(s) in Unassigned captures'=0 }",
			string reach="",bool hasOpenDental=false,string runtime="[Version]'14.44'")
		{
			string pathRunner=Path.Combine(_folder,"look.ps1");
			File.WriteAllText(pathRunner,"$ErrorActionPreference='Stop'\r\n. "+Quote(Path.Combine(FolderScripts,"Connect-Workstation.ps1"))+"\r\n$computer=@{ GetWindows={ "+windows+" }; GetRuntime={ "+runtime+" }; FindProgram={ "+Quote(program)+" }; "
				+"GetVersion={ "+Quote(version)+" }; GetWaiting={ "+waiting+" }; HasOpenDental={ $"+hasOpenDental.ToString().ToLower()+" }; Reach={ param([string]$name,[int]$port) Write-Host \"ASKED ${name}:$port\"; "+Quote(reach)+" } }\r\n"
				+"exit (Invoke-LookWorkstation $computer "+Quote(_folder)+")\r\n",new UTF8Encoding(true));
			return Start(pathRunner);
		}

		[TestMethod]
		public void Look_SaysWhatStandsInTheWay_AndChangesNothing() {
			string[] arrayBefore=Directory.GetFileSystemEntries(_folder);
			(int exitCode,string output)=Look(hasOpenDental:true);
			Assert.AreEqual(0,exitCode,output);
			StringAssert.Contains(output,"ASKED pms.example.com:8443");
			StringAssert.Contains(output,"ok  This computer is in the domain corp.example.com.");
			StringAssert.Contains(output,"do  Open PMS is not here.");
			StringAssert.Contains(output,"ok  Open Dental is here too. It stays: it is the way back.");
			StringAssert.Contains(output,"Nothing stands in the way on this computer.");
			CollectionAssert.AreEquivalent(arrayBefore.Append(Path.Combine(_folder,"look.ps1")).ToArray(),Directory.GetFileSystemEntries(_folder));
			//Each thing that stops a computer, by itself.
			foreach((string what,(int exitCode,string output) result) in new[] {
				("Windows 10 Pro is too old",Look(windows:"@{ Name='Windows 10 Pro'; Build=19045; IsServer=$false; Domain='corp.example.com' }")),
				("Windows Server 2019 is too old",Look(windows:"@{ Name='Windows Server 2019'; Build=17763; IsServer=$true; Domain='corp.example.com' }")),
				("in no Windows domain",Look(windows:"@{ Name='Windows 11 Pro'; Build=26100; IsServer=$false; Domain='' }")),
				("Nothing answers at pms.example.com:8443: no answer within 5 seconds",Look(reach:"no answer within 5 seconds")),
				("2 X-ray(s) in Unassigned captures on this computer only",Look(program:"C:\\x",version:"0.5.3",waiting:"[ordered]@{ 'X-ray(s) in Unassigned captures'=2 }")) })
			{
				Assert.AreEqual(10,result.exitCode,result.output);
				StringAssert.Contains(result.output,what);
				Assert.AreEqual(1,result.output.Split('\n').Count(x => x.StartsWith("NO  ")),result.output);
			}
			Assert.AreEqual(0,Look(windows:"@{ Name='Windows Server 2022'; Build=20348; IsServer=$true; Domain='corp.example.com' }").exitCode);
			//Weeks before, with the two scripts alone, and the runtime still to come.
			foreach(string file in new[] { "address.txt","office-ca.pem","workstation.pfx","secrets.txt" }) {
				File.Delete(Path.Combine(_folder,file));
			}
			(exitCode,output)=Look(program:"C:\\x",version:"0.5.3",runtime:"$null");
			Assert.AreEqual(0,exitCode,output);
			StringAssert.Contains(output,"do  The server is not named in this folder yet");
			StringAssert.Contains(output,"Once the practice's server is ready, connect.cmd replaces it with");
			Assert.IsFalse(output.Contains("ASKED"));
		}

		///<summary>connect.cmd /back with a program folder that is really there: the stand-in uninstalls by deleting it, as the real one does, and installs the version before with blank settings.</summary>
		private (int exitCode,string output,List<string> listRuns) Back(string folderProgram,string version="1.0.5",int codeTool=0,bool isUninstalled=true,bool isInstalled=true,bool hasOpenDental=false) {
			string pathRunner=Path.Combine(_folder,"back.ps1");
			string exe=Path.Combine(folderProgram,"OpenPmsDental.exe");
			File.WriteAllText(pathRunner,"$ErrorActionPreference='Stop'\r\n. "+Quote(Path.Combine(FolderScripts,"Connect-Workstation.ps1"))+"\r\n$script:version="+Quote(version)+"\r\n$computer=@{ IsAdministrator={ $true }; HasOpenDental={ $"+hasOpenDental.ToString().ToLower()
				+" }\r\nFindProgram={ if(Test-Path -LiteralPath "+Quote(exe)+") { "+Quote(folderProgram)+" } else { '' } }\r\nGetVersion={ $script:version }\r\nFolderAside={ "+Quote(Path.Combine(_folder,"aside"))+" }\r\n"
				+"NewPrivateFolder={ param([string]$path) Write-Host \"PRIVATE\"; [void][IO.Directory]::CreateDirectory($path) }\r\nRun={ param([string]$file,[string]$arguments,[int]$minutes)\r\n$name=[IO.Path]::GetFileName($file); Write-Host \"RUN $name|$arguments\"\r\n"
				+"if($name -eq 'OpenPmsDentalDbSettings.exe') { return "+codeTool+" }\r\nif($name -eq 'unins000.exe') { "+(isUninstalled ? "[IO.Directory]::Delete("+Quote(folderProgram)+",$true); return 0" : "return 1")+" }\r\n"
				+(isInstalled ? "[void][IO.Directory]::CreateDirectory("+Quote(folderProgram)+"); [IO.File]::WriteAllText("+Quote(exe)+",''); [IO.File]::WriteAllText("+Quote(Path.Combine(folderProgram,"FreeDentalConfig.xml"))+",'blank'); $script:version='0.5.3'\r\n" : "")
				+"return 0 }\r\n}\r\nexit (Invoke-BackWorkstation $computer "+Quote(_folder)+")\r\n",new UTF8Encoding(true));
			(int exitCode,string output)=Start(pathRunner);
			return (exitCode,output,output.Split(new[] { "\r\n","\n" },StringSplitOptions.None).Where(x => x.StartsWith("RUN ")).Select(x => x.Substring(4)).ToList());
		}

		///<summary>A program folder of version 1.0.5 that replaced 0.5.3, and the setup of 0.5.3 in the folder of the script.</summary>
		private string MakeReplacedProgram() {
			string folderProgram=Path.Combine(_folder,"program");
			string folderKept=Path.Combine(folderProgram,"ConnectionSettings","BeforeTheServer");
			Directory.CreateDirectory(folderKept);
			File.WriteAllText(Path.Combine(folderProgram,"OpenPmsDental.exe"),"");
			File.WriteAllText(Path.Combine(folderProgram,"FreeDentalConfig.xml"),"the new server");
			File.WriteAllText(Path.Combine(folderKept,"FreeDentalConfig.xml"),"the old database "+PASSWORD);
			File.WriteAllText(Path.Combine(folderKept,"office-ca.pem"),"the old authority");
			File.WriteAllText(Path.Combine(folderKept,"imported-client-certificate.txt"),"the old record");
			File.WriteAllText(Path.Combine(folderKept,"kept.txt"),"KeptBy=1.0.5");
			File.WriteAllText(Path.Combine(_folder,"OpenPmsDental-0.5.3-Setup.exe"),"made up");
			File.WriteAllText(Path.Combine(_folder,"OpenPmsDental-1.0.5-Setup.exe"),"made up");//the one that replaced it may lie there still
			return folderProgram;
		}

		private void AssertIsBack(string folderProgram) {
			Assert.AreEqual("the old database "+PASSWORD,File.ReadAllText(Path.Combine(folderProgram,"FreeDentalConfig.xml")));
			Assert.AreEqual("the old authority",File.ReadAllText(Path.Combine(folderProgram,"ConnectionSettings","office-ca.pem")));
			Assert.AreEqual("the old record",File.ReadAllText(Path.Combine(folderProgram,"ConnectionSettings","imported-client-certificate.txt")));
			Assert.IsFalse(Directory.Exists(Path.Combine(_folder,"aside")),"The copy with the password is gone.");
		}

		[TestMethod]
		public void Back_PutsTheVersionBeforeAndItsConnectionBack() {
			string folderProgram=MakeReplacedProgram();
			(int exitCode,string output,List<string> listRuns)=Back(folderProgram);
			Assert.AreEqual(0,exitCode,output);
			StringAssert.Contains(output,"BACK. Open PMS 0.5.3 is here again");
			CollectionAssert.AreEqual(new[] { "OpenPmsDentalDbSettings.exe","unins000.exe","OpenPmsDental-0.5.3-Setup.exe" },listRuns.Select(x => x.Split('|')[0]).ToArray());
			StringAssert.StartsWith(listRuns[0],"OpenPmsDentalDbSettings.exe|/silent /goback /log=");
			StringAssert.Contains(output,"PRIVATE");
			AssertIsBack(folderProgram);
		}

		///<summary>Cut off after the program was uninstalled: the connection lies aside, and the next run ends what this one began.</summary>
		[TestMethod]
		public void Back_CutOffInTheMiddle_GoesOnNextTime() {
			string folderProgram=MakeReplacedProgram();
			(int exitCode,string output,List<string> listRuns)=Back(folderProgram,isInstalled:false);
			Assert.AreEqual(3,exitCode,output);
			StringAssert.Contains(output,"What is needed for going back is kept.");
			Assert.IsFalse(Directory.Exists(folderProgram));
			(exitCode,output,listRuns)=Back(folderProgram);
			Assert.AreEqual(0,exitCode,output);
			CollectionAssert.AreEqual(new[] { "OpenPmsDental-0.5.3-Setup.exe" },listRuns.Select(x => x.Split('|')[0]).ToArray());
			AssertIsBack(folderProgram);
			//And before it: the program is still open, so it can't be uninstalled.
			folderProgram=MakeReplacedProgram();
			(exitCode,output,listRuns)=Back(folderProgram,isUninstalled:false);
			Assert.AreEqual(3,exitCode,output);
			StringAssert.Contains(output,"could not be uninstalled (exit code 1). Close it");
			Assert.AreEqual("the new server",File.ReadAllText(Path.Combine(folderProgram,"FreeDentalConfig.xml")));
			(exitCode,output,listRuns)=Back(folderProgram);
			Assert.AreEqual(0,exitCode,output);
			AssertIsBack(folderProgram);
		}

		[TestMethod]
		public void Back_WithNothingKept_OrWithoutTheOldSetup_ChangesNothing() {
			string folderProgram=MakeReplacedProgram();
			File.Delete(Path.Combine(folderProgram,"ConnectionSettings","BeforeTheServer","kept.txt"));
			(int exitCode,string output,List<string> listRuns)=Back(folderProgram,hasOpenDental:true);
			Assert.AreEqual(11,exitCode,output);
			StringAssert.Contains(output,"Nothing is kept on this computer to go back to.");
			StringAssert.Contains(output,"Open Dental is still here: start its old database again, and open it.");
			Assert.AreEqual(0,listRuns.Count);
			folderProgram=MakeReplacedProgram();
			(exitCode,output,listRuns)=Back(folderProgram,codeTool:3);
			Assert.AreEqual(3,exitCode,output);
			Assert.AreEqual(1,listRuns.Count);
			Assert.IsFalse(Directory.Exists(Path.Combine(_folder,"aside")));
			File.Delete(Path.Combine(_folder,"OpenPmsDental-0.5.3-Setup.exe"));
			(exitCode,output,listRuns)=Back(folderProgram);
			Assert.AreEqual(3,exitCode,output);
			Assert.AreEqual(0,listRuns.Count,"The setup of version 1.0.5 is no way back.");
			Assert.AreEqual("the new server",File.ReadAllText(Path.Combine(folderProgram,"FreeDentalConfig.xml")));
		}

		///<summary>What it asks Windows is there and has the form that it expects, on the computer that runs the tests.</summary>
		[TestMethod]
		public void Look_AsksThisComputer() {
			string pathRunner=Path.Combine(_folder,"asks.ps1");
			File.WriteAllText(pathRunner,". "+Quote(Path.Combine(FolderScripts,"Connect-Workstation.ps1"))+"\r\n$c=New-Computer\r\n$w=& $c.GetWindows\r\n\"$($w.Name -ne '') $($w.Build -ge 10000) $($w.IsServer.GetType().Name) $($w.Domain.GetType().Name) "
				+"$((& $c.GetWaiting).Count) $((& $c.HasOpenDental).GetType().Name) $((& $c.Reach '127.0.0.1' 1) -ne '')\"\r\n",new UTF8Encoding(true));
			(int exitCode,string output)=Start(pathRunner);
			Assert.AreEqual("True True Boolean String 3 Boolean True",output.Trim());
			Assert.AreEqual(0,exitCode);
		}

		///<summary>A version without the switches would open its window, or save before it asks.</summary>
		[TestMethod]
		public void AVersionThatDoesNotKnowTheSwitches_IsLeftAlone() {
			(int exitCode,string output,List<string> listRuns)=Run(version:"1.0",isConnectKnown:false);
			Assert.AreEqual(4,exitCode,output);
			StringAssert.Contains(output,"cannot be connected from this folder. Nothing was changed.");
			Assert.AreEqual(0,listRuns.Count);
		}

		///<summary>How the script finds out: this tool's own file has the word, another file hasn't.</summary>
		[TestMethod]
		public void TheScript_SeesInTheToolWhetherItKnowsTheSwitches() {
			string folderProgram=Path.GetDirectoryName(typeof(DbSettingsArgs).Assembly.Location);
			Assert.IsTrue(File.Exists(Path.Combine(folderProgram,"OpenPmsDentalDbSettings.dll")));
			string folderOther=Path.Combine(_folder,"other");
			Directory.CreateDirectory(folderOther);
			File.Copy(typeof(DataConnectionBase.ApiTls).Assembly.Location,Path.Combine(folderOther,"OpenPmsDentalDbSettings.dll"));
			string pathRunner=Path.Combine(_folder,"knows.ps1");
			File.WriteAllText(pathRunner,". "+Quote(Path.Combine(FolderScripts,"Connect-Workstation.ps1"))+"\r\n$c=New-Computer\r\n\"$(& $c.KnowsConnect "+Quote(folderProgram)+") $(& $c.KnowsConnect "+Quote(folderOther)
				+") $(& $c.KnowsConnect "+Quote(_folder)+")\"\r\n",new UTF8Encoding(true));
			(int exitCode,string output)=Start(pathRunner);
			Assert.AreEqual("True False False",output.Trim());
			Assert.AreEqual(0,exitCode);
		}

		[TestMethod]
		public void WithoutTheProgram_TheSetupInTheFolderInstallsIt() {
			(int exitCode,string output,List<string> listRuns)=Run(program:"");
			Assert.AreEqual(3,exitCode,output);
			StringAssert.Contains(output,"Open PMS is not installed on this computer.");
			File.WriteAllText(Path.Combine(_folder,"OpenPmsDental-0.5.3-Setup.exe"),"made up");
			(exitCode,output,listRuns)=Run(program:"");
			Assert.AreEqual(3,exitCode,output);
			Assert.AreEqual(0,listRuns.Count,"A version that works without a server is not installed.");
			File.Delete(Path.Combine(_folder,"OpenPmsDental-0.5.3-Setup.exe"));
			File.WriteAllText(Path.Combine(_folder,"OpenPmsDental-1.0.1-Setup.exe"),"made up");
			(exitCode,output,listRuns)=Run(program:"");
			Assert.AreEqual(0,exitCode,output);
			CollectionAssert.AreEqual(new[] { "OpenPmsDental-1.0.1-Setup.exe|/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-" },listRuns.Take(1).ToArray(),"No secret and no setting goes through the setup.");
			Assert.AreEqual(3,listRuns.Count);
			Assert.AreEqual(3,Run(program:"",codeSetup:7).exitCode);
			File.WriteAllText(Path.Combine(_folder,"OpenPmsDental-1.0.2-Setup.exe"),"made up");
			Assert.AreEqual(3,Run(program:"").exitCode,"Two setups: which one?");
		}

		///<summary>Microsoft's Visual C++ runtime comes first, before the program or its settings are touched: without it the program started, CONNECTED was said, and windows failed later. One of 2015 or 2017, which many
		///programs bring, lacks a file that ours needs, so it counts as missing.</summary>
		[TestMethod]
		public void TheRuntimeIsMissingOrTooOld_ItIsInstalledFirst() {
			const string SETUP="OpenPmsDental-1.1-Setup.exe";
			File.WriteAllText(Path.Combine(_folder,SETUP),"made up");
			foreach((string program,string runtime) in new[] { ("",""),("C:\\Program Files\\Open PMS - Dental",""),("","14.0"),("C:\\Program Files\\Open PMS - Dental","14.16"),("","14.43") }) {
				(int exitCode,string output,List<string> listRuns)=Run(program:program,runtime:runtime);
				Assert.AreEqual(0,exitCode,output);
				CollectionAssert.AreEqual(new[] { "download|https://aka.ms/vs/17/release/vc_redist.x64.exe","vc_redist.x64.exe|/install /quiet /norestart" },listRuns.Take(2).ToArray(),output);
				CollectionAssert.AreEqual((program=="" ? new[] { SETUP } : new string[0]).Concat(new[] { "OpenPmsDentalDbSettings.exe","OpenPmsDental.exe" }).ToArray(),listRuns.Skip(2).Select(x => x.Split('|')[0]).ToArray(),output);
				Assert.IsFalse(output.Contains("Restart this computer"),output);
				Assert.IsFalse(Directory.Exists(FolderRuntime),"The download is taken away.");
			}
			foreach(string runtime in new[] { "14.44","14.51","15.0" }) {
				(int exitCode,string output,List<string> listRuns)=Run(runtime:runtime,hasInternet:false);
				Assert.AreEqual(0,exitCode,output);
				Assert.AreEqual(2,listRuns.Count,output);
			}
		}

		///<summary>No internet is needed. The file is copied to where only administrators can write, and that copy is what is checked and started: in the folder somebody could change it in between. The copy has no mark of
		///a download, for which Windows would ask before it starts.</summary>
		[TestMethod]
		public void TheRuntimeInTheFolder_IsCheckedAndStartedAsACopy() {
			string path=Path.Combine(_folder,"vc_redist.x64.exe");
			File.WriteAllText(path,"from a stick");
			File.WriteAllText(path+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\n");
			(int exitCode,string output,List<string> listRuns)=Run(runtime:"",hasInternet:false,codeRuntime:3010);
			Assert.AreEqual(0,exitCode,output);
			Assert.AreEqual("vc_redist.x64.exe|/install /quiet /norestart",listRuns[0]);
			string copy=Path.Combine(FolderRuntime,"vc_redist.x64.exe");
			StringAssert.Contains(output,"CHECKED "+copy+"|from a stick");
			StringAssert.Contains(output,"STARTED "+copy);
			int indexConnected=output.IndexOf("\nCONNECTED.",StringComparison.Ordinal);
			Assert.IsTrue(indexConnected>=0 && indexConnected<output.IndexOf("Restart this computer before Open PMS is used",StringComparison.Ordinal),output);
			Assert.IsTrue(File.Exists(path),"It stays for the next computer.");
			//The same step, with a look at the copy's mark before it is taken away.
			string pathRunner=Path.Combine(_folder,"mark.ps1");
			File.WriteAllText(pathRunner,". "+Quote(Path.Combine(FolderScripts,"Connect-Workstation.ps1"))+"\r\nfunction Get-Marks([string]$file) { return @(Get-Item -LiteralPath $file -Stream * | Where-Object { $_.Stream -eq 'Zone.Identifier' }).Count }\r\n"
				+"$script:there=$null\r\n$c=@{ GetRuntime={ $script:there }; FolderForRuntime={ "+Quote(FolderRuntime)+" }; IsRuntimeSetup={ $true }\r\n"
				+"Run={ param([string]$file,[string]$arguments,[int]$minutes) Write-Host \"copy: $(Get-Marks $file)\"; $script:there=[Version]'14.44'; return 0 } }\r\n"
				+"\"result: [$(Add-Runtime $c "+Quote(_folder)+")]\"\r\n\"in the folder: $(Get-Marks "+Quote(path)+")\"\r\n",new UTF8Encoding(true));
			string outputMark=Start(pathRunner).output;
			StringAssert.Contains(outputMark,"copy: 0");
			StringAssert.Contains(outputMark,"result: []");
			StringAssert.Contains(outputMark,"in the folder: 1");
		}

		[TestMethod]
		public void TheRuntimeCannotBeInstalled_NothingIsChanged_AndTheReasonIsSaid() {
			File.WriteAllText(Path.Combine(_folder,"OpenPmsDental-1.1-Setup.exe"),"made up");
			foreach(string program in new[] { "","C:\\Program Files\\Open PMS - Dental" }) {
				(int exitCode,string output,List<string> listRuns)=Run(program:program,runtime:"",hasInternet:false);
				Assert.AreEqual(8,exitCode,output);
				StringAssert.Contains(output,"NOT CONNECTED.");
				StringAssert.Contains(output,"The remote name could not be resolved.");
				StringAssert.Contains(output,"put the file vc_redist.x64.exe into this folder");
				Assert.AreEqual(1,listRuns.Count,output);//the download alone
				(exitCode,output,listRuns)=Run(program:program,runtime:"",isRuntimeSetup:false);
				Assert.AreEqual(8,exitCode,output);
				StringAssert.Contains(output,"is not Microsoft's installer of this runtime");
				Assert.AreEqual(1,listRuns.Count,output);
				foreach((int codeRuntime,string runtimeAfter,string text) in new[] { (1603,"14.44","exit code 1603"),(1618,"14.44","Run this again in a few minutes."),(0,"14.16","still version 14.16, which is too old") }) {
					(exitCode,output,listRuns)=Run(program:program,runtime:"14.0",codeRuntime:codeRuntime,runtimeAfter:runtimeAfter);
					Assert.AreEqual(8,exitCode,output);
					StringAssert.Contains(output,text);
					Assert.AreEqual(2,listRuns.Count,output);
					Assert.IsFalse(Directory.Exists(FolderRuntime));
				}
				(exitCode,output,listRuns)=Run(program:program,runtime:"",codeRuntime:-1);
				Assert.AreEqual(8,exitCode,output);
				StringAssert.Contains(output,"did not end within 20 minutes");
				Assert.IsTrue(Directory.Exists(FolderRuntime),"It may still run.");
				Directory.Delete(FolderRuntime,true);
			}
		}

		///<summary>The script and the setup look for the same runtime in the same place, at least as new as the compiler that builds the program.</summary>
		[TestMethod]
		public void TheRuntime_IsLookedForAsTheSetupDoes() {
			string script=File.ReadAllText(Path.Combine(FolderScripts,"Connect-Workstation.ps1"));
			string folderRepository=Path.Combine(FolderScripts,"..","..");
			string setup=File.ReadAllText(Path.Combine(folderRepository,"installer","OpenPmsDental.iss"));
			foreach(string name in new[] { "VcRedistUrl","VcRedistFile","VcRedistKey","VcRedistName" }) {
				string value=System.Text.RegularExpressions.Regex.Match(setup,"  "+name+" = '([^']+)';").Groups[1].Value;
				Assert.AreNotEqual("",value,name);
				StringAssert.Contains(script,"'"+value+"'",name);
			}
			string minimum=System.Text.RegularExpressions.Regex.Match(script,@"\$script:RuntimeMinimum=\[Version\]'(\d+\.\d+)'").Groups[1].Value;
			StringAssert.Contains(setup,"  VcRedistMajor = "+minimum.Split('.')[0]+";");
			StringAssert.Contains(setup,"  VcRedistMinor = "+minimum.Split('.')[1]+";");
			StringAssert.Contains(File.ReadAllText(Path.Combine(folderRepository,".github","workflows","release-build.yml")),"Microsoft.VisualStudio.Component.VC."+minimum+".","The compiler.");
		}

		///<summary>The script's own looks at this computer, whatever they find, and at a file and a name that are not what they seem.</summary>
		[TestMethod]
		public void TheRuntimesInstaller_IsMicrosoftsAndTheRightOne() {
			string pathRunner=Path.Combine(_folder,"runtime.ps1");
			string copy=Path.Combine(_folder,"vc_redist.x64.exe");
			File.WriteAllText(pathRunner,". "+Quote(Path.Combine(FolderScripts,"Connect-Workstation.ps1"))+"\r\n$c=New-Computer\r\n$v=& $c.GetRuntime\r\n\"version or nothing: $($null -eq $v -or $v -is [Version])\"\r\n"
				+"\"under Program Files: $((& $c.FolderForRuntime).StartsWith($env:ProgramW6432))\"\r\n[IO.File]::WriteAllText("+Quote(copy)+",'made up')\r\n\"not signed: $(& $c.IsRuntimeSetup "+Quote(copy)+")\"\r\n"
				+"$signed=Join-Path $env:SystemRoot 'System32\\WindowsPowerShell\\v1.0\\powershell.exe'\r\n[IO.File]::WriteAllBytes("+Quote(copy)+",[IO.File]::ReadAllBytes($signed))\r\n\"signed by Microsoft, another program: $(& $c.IsRuntimeSetup "+Quote(copy)+")\"\r\n"
				+"foreach($name in 'CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US','CN=x, O=\"Example O=Microsoft Corporation Ltd\", C=US','CN=\"O=Microsoft Corporation\", O=Example, C=US','CN=x, O=microsoft corporation, C=US') {\r\n"
				+"\"subject: $(Test-SubjectOfMicrosoft (New-Object Security.Cryptography.X509Certificates.X500DistinguishedName $name))\" }\r\n",new UTF8Encoding(true));
			(int exitCode,string output)=Start(pathRunner);
			CollectionAssert.AreEqual(new[] { "version or nothing: True","under Program Files: True","not signed: False","signed by Microsoft, another program: False","subject: True","subject: False","subject: False","subject: False" },
				output.Trim().Split(new[] { "\r\n","\n" },StringSplitOptions.None),output);
		}

		[TestMethod]
		public void WhatIsMissing_IsSaidBeforeAnythingIsChanged() {
			(int exitCode,string output,List<string> listRuns)=Run(isAdministrator:false);
			Assert.AreEqual(1,exitCode,output);
			StringAssert.Contains(output,"Run as administrator");
			foreach(string address in new[] { "","https://pms.example.com","pms.example.com /x","pms.example.com\" /password=x","a b" }) {
				File.WriteAllText(Path.Combine(_folder,"address.txt"),address);
				(exitCode,output,listRuns)=Run();
				Assert.AreEqual(2,exitCode,address+output);
				Assert.AreEqual(0,listRuns.Count);
			}
			File.WriteAllText(Path.Combine(_folder,"address.txt"),"pms.example.com");
			foreach(string file in new[] { "office-ca.pem","workstation.pfx","secrets.txt","address.txt" }) {
				File.Move(Path.Combine(_folder,file),Path.Combine(_folder,"aside"));
				(exitCode,output,listRuns)=Run();
				File.Move(Path.Combine(_folder,"aside"),Path.Combine(_folder,file));
				Assert.AreEqual(2,exitCode,file+output);
				StringAssert.Contains(output,file+" is missing");
				Assert.AreEqual(0,listRuns.Count);
			}
		}

		///<summary>Windows PowerShell 5.1 reads a script without a byte order mark in the computer's code page, and cmd needs the line ends.</summary>
		[TestMethod]
		public void TheFiles_AreAscii_AndConnectCmdPassesTheExitCodeOn() {
			string cmd=File.ReadAllText(Path.Combine(FolderScripts,"connect.cmd"));
			Assert.IsTrue(cmd.All(x => x<128) && File.ReadAllText(Path.Combine(FolderScripts,"Connect-Workstation.ps1")).All(x => x<128));
			Assert.IsFalse(cmd.Replace("\r\n","").Contains('\n'));
			StringAssert.Contains(cmd,"-File \"%~dp0Connect-Workstation.ps1\" %other% %look% %back%\r\nset code=%errorlevel%\r\n");
			StringAssert.Contains(cmd,"exit /b %code%");
		}

		///<summary>The server's package takes the scripts from a commit by their SHA-256, and refuses connect.cmd without Windows line ends. With -text Git stores and gives out the bytes as they are here, whatever core.autocrlf
		///says.</summary>
		[TestMethod]
		public void TheScripts_AreStoredWithWindowsLineEnds_AndGitConvertsNone() {
			string folderRepo=Path.GetFullPath(Path.Combine(FolderScripts,"..",".."));
			string[] arrayAttributes=File.ReadAllLines(Path.Combine(folderRepo,".gitattributes"));
			foreach(string path in new[] { "tools/workstation/connect.cmd","tools/workstation/Connect-Workstation.ps1","tools/WindowsAccount/Read-WindowsAccount.ps1" }) {
				CollectionAssert.Contains(arrayAttributes,path+" -text");
				string text=Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(folderRepo,path.Replace('/',Path.DirectorySeparatorChar))));
				StringAssert.EndsWith(text,"\r\n",path);
				Assert.IsFalse(text.Replace("\r\n","").Any(x => x=='\r' || x=='\n'),path);
			}
		}
	}
}

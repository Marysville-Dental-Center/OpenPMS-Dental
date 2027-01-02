// Help > Update's states, the notice in Alerts, its interval setting and the log folder (UPDATE-CHECK, docs/specs/update-check.md sections 4,
// 5 and 7; the owner's answers of 2026-12-12). Pure logic and source scans; no database, no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Workflow;

namespace ReleaseFlowTests {
	[TestClass]
	public class UpdateCheckTests {
		private static readonly DateTime _dateTimeOld=new DateTime(2026,12,1,10,0,0,DateTimeKind.Utc);
		private static readonly DateTime _dateTimeNew=new DateTime(2026,12,10,10,0,0,DateTimeKind.Utc);

		private static ReleaseIdentity Running(string version,string buildId,DateTime? buildUtc=null) {
			return new ReleaseIdentity { ReleaseVersion=version,BuildId=buildId,BuildUtc=buildUtc??DateTime.MinValue };
		}

		private static ReleaseManifest Published(string version,string buildId,DateTime? buildUtc=null) {
			return new ReleaseManifest { Product=ReleaseManifest.PRODUCT_NAME,ReleaseVersion=version,BuildId=buildId,BuildUtc=buildUtc??DateTime.MinValue,
				PublishedUtc=_dateTimeNew,PublishedBy="WORKSTATION-01" };
		}

		///<summary>Each row of the design's table 4.2, from ForkReleases.Decide: the same build is up to date with no button; a newer published build
		///offers Update; a newer build here offers Publish This Build where the rules let this computer publish, and is refused where another computer
		///is the update server; nothing published; an unreadable manifest; a Debug build. The texts say "Open PMS" or nothing, never Open Dental.</summary>
		[TestMethod]
		public void Evaluate_GivesTheStartupRulesState_AndTheOneAction() {
			UpdateCheckResult result=UpdateCheck.Evaluate(Published("0.4","same",_dateTimeNew),"",Running("0.4","same",_dateTimeNew),UpdateServerRole.OtherComputer,
				false,"WORKSTATION-01");
			Assert.AreEqual(UpdateCheckState.UpToDate,result.State);
			Assert.AreEqual(UpdateCheck.MessageUpToDate,result.Message);
			Assert.AreEqual("",result.ActionText);
			StringAssert.StartsWith(result.ThisComputer,"0.4, build same, built ");
			StringAssert.Contains(result.Published,"published ");
			StringAssert.EndsWith(result.Published," by WORKSTATION-01");
			Assert.AreEqual("WORKSTATION-01",result.UpdateServer);
			result=UpdateCheck.Evaluate(Published("0.4","new",_dateTimeNew),"",Running("0.3.1","old",_dateTimeOld),UpdateServerRole.OtherComputer,false,"WORKSTATION-01");
			Assert.AreEqual(UpdateCheckState.UpdateAvailable,result.State);
			Assert.AreEqual(UpdateCheck.ActionUpdate,result.ActionText);
			result=UpdateCheck.Evaluate(Published("0.4","new",_dateTimeNew),"",Running("0.3.1","old",_dateTimeOld),UpdateServerRole.AnyWorkstation,false,"");
			Assert.AreEqual(UpdateCheckState.UpdateAvailable,result.State,"Any computer pulls a newer build too.");
			StringAssert.StartsWith(result.UpdateServer,"Not named");
			result=UpdateCheck.Evaluate(Published("0.3.1","old",_dateTimeOld),"",Running("0.4","new",_dateTimeNew),UpdateServerRole.AnyWorkstation,false,"");
			Assert.AreEqual(UpdateCheckState.PublishAvailable,result.State);
			Assert.AreEqual(UpdateCheck.ActionPublish,result.ActionText);
			result=UpdateCheck.Evaluate(Published("0.3.1","old",_dateTimeOld),"",Running("0.4","new",_dateTimeNew),UpdateServerRole.ThisComputer,false,"WORKSTATION-01");
			Assert.AreEqual(UpdateCheckState.PublishAvailable,result.State);
			Assert.AreEqual("WORKSTATION-01 (this computer)",result.UpdateServer);
			result=UpdateCheck.Evaluate(Published("0.3.1","old",_dateTimeOld),"",Running("0.4","new",_dateTimeNew),UpdateServerRole.OtherComputer,false,"WORKSTATION-01");
			Assert.AreEqual(UpdateCheckState.Refused,result.State,"A newer build here, another computer is the update server.");
			Assert.AreEqual("",result.ActionText);
			Assert.AreNotEqual("",result.Message);
			result=UpdateCheck.Evaluate(null,"",Running("0.4","new",_dateTimeNew),UpdateServerRole.OtherComputer,false,"WORKSTATION-01");
			Assert.AreEqual(UpdateCheckState.NothingPublished,result.State);
			Assert.AreEqual("None",result.Published);
			result=UpdateCheck.Evaluate(null,"",Running("0.4","new",_dateTimeNew),UpdateServerRole.AnyWorkstation,false,"");
			Assert.AreEqual(UpdateCheckState.PublishAvailable,result.State,"Nothing published: any computer publishes.");
			result=UpdateCheck.Evaluate(null,"The release manifest names another product.",Running("0.4","new"),UpdateServerRole.ThisComputer,false,"WORKSTATION-01");
			Assert.AreEqual(UpdateCheckState.Refused,result.State);
			Assert.AreEqual("Not readable",result.Published);
			StringAssert.Contains(result.ThisComputer,"build time not known");
			result=UpdateCheck.Evaluate(Published("0.4","new",_dateTimeNew),"",Running("0.3.1","old",_dateTimeOld),UpdateServerRole.OtherComputer,true,"WORKSTATION-01");
			Assert.AreEqual(UpdateCheckState.DebugBuild,result.State);
			Assert.AreEqual("",result.ActionText);
			foreach(string text in new[] { result.Message,UpdateCheck.MessageUpToDate,UpdateCheck.GetNoticeText("0.4"),UpdateCheck.GetIntervalProblem("x") }) {
				Assert.IsFalse(text.Contains("Open Dental"),text);
			}
			Assert.AreEqual("abcdef012345",UpdateCheck.FormatRelease("0.4","abcdef0123456789",DateTime.MinValue).Split(new[] { "build " },StringSplitOptions.None)[1]
				.Split(',')[0],"The build id's first twelve characters.");
		}

		///<summary>UPDATE-SVC section 5.6: Sign and Publish only on the named update server that holds the key, for the published release of its own
		///build that is not signed with that key (not signed, another key, a signature that does not match); never on another computer, without the
		///key, for another build, in a Debug build, or when it is signed. The question after Create Release Key follows the same rule.</summary>
		[TestMethod]
		public void AddSigning_OnlyTheKeyHoldingUpdateServer_ForItsOwnUnsignedBuild() {
			ReleaseManifest releaseManifest=Published("0.4","same",_dateTimeNew);
			ReleaseIdentity releaseIdentity=Running("0.4","same",_dateTimeNew);
			Func<PublishedSignatureState,ReleaseSigningPlan,UpdateServerRole,ReleaseIdentity,bool,UpdateCheckResult> funcRun=(signature,plan,role,running,isDebug) => {
				UpdateCheckResult result=UpdateCheck.Evaluate(releaseManifest,"",running,role,isDebug,"UPDATE-SERVER");
				UpdateCheck.AddSigning(result,releaseManifest,running,signature,plan,role,isDebug);
				return result;
			};
			foreach(PublishedSignatureState signature in new[] { PublishedSignatureState.NotSigned,PublishedSignatureState.SignedWithOtherKey,
				PublishedSignatureState.WrongSignature })
			{
				UpdateCheckResult result=funcRun(signature,ReleaseSigningPlan.ThisComputer,UpdateServerRole.ThisComputer,releaseIdentity,false);
				Assert.AreEqual(UpdateCheckState.SignAvailable,result.State,signature.ToString());
				Assert.AreEqual(UpdateCheck.ActionSign,result.ActionText);
				Assert.AreEqual(UpdateCheck.MessageSign,result.Message);
				Assert.IsTrue(UpdateCheck.IsSignOffered(releaseManifest,releaseIdentity,signature,ReleaseSigningPlan.ThisComputer,UpdateServerRole.ThisComputer,false));
			}
			Assert.AreEqual(UpdateCheckState.UpToDate,funcRun(PublishedSignatureState.SignedWithPublishedKey,ReleaseSigningPlan.ThisComputer,
				UpdateServerRole.ThisComputer,releaseIdentity,false).State,"Signed with the key: up to date.");
			Assert.AreEqual(UpdateCheckState.UpToDate,funcRun(PublishedSignatureState.NotSigned,ReleaseSigningPlan.OtherComputer,UpdateServerRole.ThisComputer,
				releaseIdentity,false).State,"Another computer holds the key.");
			Assert.AreEqual(UpdateCheckState.UpToDate,funcRun(PublishedSignatureState.NotSigned,ReleaseSigningPlan.NoKey,UpdateServerRole.ThisComputer,
				releaseIdentity,false).State,"No key.");
			Assert.AreEqual(UpdateCheckState.UpToDate,funcRun(PublishedSignatureState.NotSigned,ReleaseSigningPlan.ThisComputer,UpdateServerRole.OtherComputer,
				releaseIdentity,false).State,"Not the update server.");
			Assert.AreEqual(UpdateCheckState.UpToDate,funcRun(PublishedSignatureState.NotSigned,ReleaseSigningPlan.ThisComputer,UpdateServerRole.AnyWorkstation,
				releaseIdentity,false).State,"No update server named.");
			Assert.AreEqual(UpdateCheckState.DebugBuild,funcRun(PublishedSignatureState.NotSigned,ReleaseSigningPlan.ThisComputer,UpdateServerRole.ThisComputer,
				releaseIdentity,true).State,"Debug.");
			UpdateCheckResult resultNewer=funcRun(PublishedSignatureState.NotSigned,ReleaseSigningPlan.ThisComputer,UpdateServerRole.ThisComputer,
				Running("0.4.1","newer",_dateTimeNew.AddDays(1)),false);
			Assert.AreEqual(UpdateCheckState.PublishAvailable,resultNewer.State,"Another build: Publish This Build, which signs.");
			Assert.IsFalse(UpdateCheck.IsSignOffered(releaseManifest,Running("0.4.1","newer"),PublishedSignatureState.NotSigned,ReleaseSigningPlan.ThisComputer,
				UpdateServerRole.ThisComputer,false));
			Assert.IsFalse(UpdateCheck.IsSignOffered(null,releaseIdentity,PublishedSignatureState.NothingPublished,ReleaseSigningPlan.ThisComputer,
				UpdateServerRole.ThisComputer,false));
			StringAssert.StartsWith(UpdateCheck.GetSignNowQuestion(),"Sign the published release now?");
			foreach(string text in new[] { UpdateCheck.MessageSign,UpdateCheck.ActionSign,UpdateCheck.GetSignNowQuestion() }) {
				Assert.IsFalse(text.Contains("Open Dental"),text);
			}
		}

		///<summary>A release 0.4 published over Remote Desktop names the session's client: the Published row says so in that session; a real computer
		///name, a session on the console, or another client's name is shown as it is.</summary>
		[TestMethod]
		public void MarkRemoteClientPublisher_SaysTheNameIsTheRemoteClients() {
			ReleaseManifest releaseManifest=Published("0.4","same",_dateTimeNew);
			releaseManifest.PublishedBy="CLIENT-PC";
			UpdateCheckResult result=UpdateCheck.Evaluate(releaseManifest,"",Running("0.4","same"),UpdateServerRole.ThisComputer,false,"UPDATE-SERVER");
			string published=result.Published;
			UpdateCheck.MarkRemoteClientPublisher(result,releaseManifest,"UPDATE-SERVER","client-pc");
			StringAssert.StartsWith(result.Published,published+" (this Remote Desktop session's client");
			foreach(string[] names in new[] { new[] { "UPDATE-SERVER","UPDATE-SERVER" },new[] { "UPDATE-SERVER","OTHER-CLIENT" },new[] { "UPDATE-SERVER","" } }) {
				result=UpdateCheck.Evaluate(releaseManifest,"",Running("0.4","same"),UpdateServerRole.ThisComputer,false,"UPDATE-SERVER");
				UpdateCheck.MarkRemoteClientPublisher(result,releaseManifest,names[0],names[1]);
				Assert.AreEqual(published,result.Published,string.Join("/",names));
			}
			releaseManifest.PublishedBy="UPDATE-SERVER";
			result=UpdateCheck.Evaluate(releaseManifest,"",Running("0.4","same"),UpdateServerRole.ThisComputer,false,"UPDATE-SERVER");
			published=result.Published;
			UpdateCheck.MarkRemoteClientPublisher(result,releaseManifest,"UPDATE-SERVER","CLIENT-PC");
			Assert.AreEqual(published,result.Published,"The server's own name.");
		}

		///<summary>The notice in Alerts: only when another build is named and the startup rules would update to it; the manifest is read only then; never
		///for a Debug build or a computer that may keep its newer build.</summary>
		[TestMethod]
		public void GetNotice_OnlyForABuildThisComputerWouldUpdateTo() {
			int countReads=0;
			Func<ReleaseManifest> funcNew=() => { countReads++; return Published("0.4","new",_dateTimeNew); };
			Assert.AreEqual("",UpdateCheck.GetNotice(null,funcNew,Running("0.3.1","old"),UpdateServerRole.OtherComputer,false));
			Assert.AreEqual("",UpdateCheck.GetNotice(Running("0.3.1","old"),funcNew,Running("0.3.1","old"),UpdateServerRole.OtherComputer,false));
			Assert.AreEqual(0,countReads,"The same build: the manifest is not read.");
			Assert.AreEqual(UpdateCheck.GetNoticeText("0.4"),UpdateCheck.GetNotice(Running("0.4","new"),funcNew,Running("0.3.1","old",_dateTimeOld),
				UpdateServerRole.OtherComputer,false));
			Assert.AreEqual(1,countReads);
			Assert.AreEqual("",UpdateCheck.GetNotice(Running("0.4","new"),funcNew,Running("0.3.1","old",_dateTimeOld),UpdateServerRole.OtherComputer,true),"Debug.");
			Func<ReleaseManifest> funcOld=() => Published("0.3.1","old",_dateTimeOld);
			Assert.AreEqual("",UpdateCheck.GetNotice(Running("0.3.1","old"),funcOld,Running("0.4","new",_dateTimeNew),UpdateServerRole.AnyWorkstation,false),
				"A newer build here is published, not pulled.");
			StringAssert.Contains(UpdateCheck.GetNoticeText("0.4"),"Help > Update");
		}

		///<summary>UpdateCheckMinutes: default 30 (no row or a value that does not read), 0 off, at most a day; what a person types is checked.</summary>
		[TestMethod]
		public void IntervalSetting_Default30_ZeroOff_Bounded() {
			Assert.AreEqual("UpdateCheckMinutes",UpdateCheck.KEY_INTERVAL_MINUTES);
			Assert.AreEqual(30,UpdateCheck.ParseIntervalMinutes(null));
			Assert.AreEqual(30,UpdateCheck.ParseIntervalMinutes(""));
			Assert.AreEqual(30,UpdateCheck.ParseIntervalMinutes("abc"));
			Assert.AreEqual(30,UpdateCheck.ParseIntervalMinutes("-5"));
			Assert.AreEqual(30,UpdateCheck.ParseIntervalMinutes("1441"));
			Assert.AreEqual(0,UpdateCheck.ParseIntervalMinutes("0"));
			Assert.AreEqual(5,UpdateCheck.ParseIntervalMinutes(" 5 "));
			Assert.AreEqual(1440,UpdateCheck.ParseIntervalMinutes("1440"));
			Assert.AreEqual("",UpdateCheck.GetIntervalProblem("0"));
			Assert.AreEqual("",UpdateCheck.GetIntervalProblem("45"));
			Assert.AreNotEqual("",UpdateCheck.GetIntervalProblem(""));
			Assert.AreNotEqual("",UpdateCheck.GetIntervalProblem("-1"));
			Assert.AreNotEqual("",UpdateCheck.GetIntervalProblem("2000"));
			Assert.AreNotEqual("",UpdateCheck.GetIntervalProblem("1.5"));
		}

		///<summary>The notice's row in the Alerts window: From "This computer", only Open (Help > Update), nothing to read, acknowledge or delete.</summary>
		[TestMethod]
		public void AlertList_ComputerRow_OnlyOpens() {
			AlertListRow alertListRow=AlertList.GetComputerRow(UpdateCheck.GetNoticeText("0.4"));
			Assert.AreEqual(AlertListKind.Computer,alertListRow.Kind);
			Assert.AreEqual(AlertList.FromComputer,alertListRow.From);
			Assert.AreEqual(AlertListActions.Open,AlertList.GetActions(alertListRow,null));
			Assert.AreEqual(alertListRow.Description,AlertList.GetDetail(alertListRow,WorkflowTime.Utc,x => ""));
			Assert.AreEqual(0,AlertList.GetToAcknowledge(new[] { alertListRow }).Count);
			Assert.AreEqual("",alertListRow.Number,"No stored alert, no number.");
			Assert.AreEqual(AlertList.NoteAcknowledgeComputer,AlertList.GetAcknowledgeNote(new[] { alertListRow }));
		}

		///<summary>Logs (owner, 2026-12-12, "One shared folder"): the computer's folder when this user can write it, else the user's own; a real probe.
		///</summary>
		[TestMethod]
		public void LogFolder_SharedWhenWritable_ElseTheUsers() {
			Assert.AreEqual(@"C:\Shared",CodeBase.Logger.ChooseComputerLogDirectory(@"C:\Shared",@"C:\User",x => true));
			Assert.AreEqual(@"C:\User",CodeBase.Logger.ChooseComputerLogDirectory(@"C:\Shared",@"C:\User",x => false));
			string folder=TestPaths.NewTempFolder("logger_probe");
			try {
				Assert.IsTrue(CodeBase.Logger.CanWriteFolder(Path.Combine(folder,"Logger")));
				Assert.AreEqual(0,Directory.GetFiles(Path.Combine(folder,"Logger")).Length,"The probe file is deleted.");
				File.WriteAllText(Path.Combine(folder,"file"),"");
				Assert.IsFalse(CodeBase.Logger.CanWriteFolder(Path.Combine(folder,"file","Logger")),"A file where the folder would be.");
			}
			finally {
				Directory.Delete(folder,true);
			}
			string logger=FileCopierStartTests.StripComments(TestPaths.ReadSource("CodeBase","Utilities","Logger.cs"));
			StringAssert.Contains(logger,"Environment.SpecialFolder.CommonApplicationData),ProgramNames.ProgramDataFolderName,\"Logger\")");
			StringAssert.Contains(logger,"Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,\"Logger\")");
			Assert.IsFalse(logger.Contains("CombinePaths(AppDomain.CurrentDomain.BaseDirectory,\"Logger\")"),"Never the program folder.");
			Assert.IsFalse(logger.Contains("CombinePaths(AppDomain.CurrentDomain.BaseDirectory,\"Errors - \""),"ParseLogs follows the logs.");
			string iss=TestPaths.ReadSource("installer","OpenPmsDental.iss");
			StringAssert.Contains(iss,"ExpandConstant('{commonappdata}\\OpenPMS-Dental\\Logger')");
			StringAssert.Contains(iss,"' /grant *S-1-5-32-545:(OI)(CI)M /Q'");
			Assert.IsTrue(Regex.IsMatch(iss,@"AddSoftphoneFirewallRule;\s+OpenLoggerFolder;"),"After the files are in.");
		}

		///<summary>The program's side: the re-activation pulls a new build (the same rules) before it ends; the check thread starts with the others; the
		///notice counts in Alerts (n) and Open on it opens Help > Update; Update Setup saves the interval as the program's setting.</summary>
		[TestMethod]
		public void Program_ReactivationPulls_CheckRuns_NoticeCounts() {
			string main=FileCopierStartTests.StripComments(TestPaths.ReadSource("OpenPmsDental","Main Modules","FormOpenDental.cs"));
			string events=FileCopierStartTests.StripComments(TestPaths.ReadSource("OpenPmsDental","Main Modules","FormOpenDentalEvents.cs"));
			int indexPull=events.IndexOf("PrefL.PullPublishedRelease(isSilent:false);",StringComparison.Ordinal);
			int indexKill=events.IndexOf("ProcessKillCommand();",indexPull<0 ? 0 : indexPull,StringComparison.Ordinal);
			Assert.IsTrue(indexPull>0 && indexKill>indexPull,"The re-activation pulls first, and ends only if the copier did not take over.");
			//READS-L5: by what the OpenPMS API says of this program.
			StringAssert.Contains(events,"if(runningProgramCheck.IsNewBuildPublished) {");
			StringAssert.Contains(TestPaths.ReadSource("OpenPmsDentalBusiness","Misc","ForkRelease","RunningProgramCheck.cs"),"new RunningProgramCheck { IsNewBuildPublished=true,");
			StringAssert.Contains(main,"AlertList.GetProgramUnread(_alertLines.Items.Count,_alertLines.Reads.Count)+GetUpdateNoticeCount()");
			StringAssert.Contains(main,"_formAlerts.UpdateNotice=_updateNotice;");
			StringAssert.Contains(main,"if(_formAlerts.IsUpdateNoticeOpened) {");
			StringAssert.Contains(TestPaths.ReadSource("OpenPmsDental","Main Modules","FormOpenDentalThreads.cs"),"() => BeginUpdateCheckThread());");
			string check=FileCopierStartTests.StripComments(TestPaths.ReadSource("OpenPmsDental","Main Modules","FormOpenDentalUpdateCheck.cs"));
			StringAssert.Contains(check,"UpdateCheck.ParseIntervalMinutes(ForkSettings.GetCachedOrDefault(UpdateCheck.KEY_INTERVAL_MINUTES,null))");
			StringAssert.Contains(check,"ForkVersions.ReadState()");
			Assert.IsFalse(Regex.IsMatch(check,@"PullRelease|PullPublishedRelease"),"The check never updates while someone works.");
			string setup=TestPaths.ReadSource("OpenPmsDental","Forms","FormUpdateSetup.cs");
			StringAssert.Contains(setup,"SettingKey=UpdateCheck.KEY_INTERVAL_MINUTES");
			StringAssert.Contains(setup,"UpdateCheck.GetIntervalProblem(textUpdateCheckMinutes.Text)");
			string update=FileCopierStartTests.StripComments(TestPaths.ReadSource("OpenPmsDental","Forms","FormUpdate.cs"));
			StringAssert.Contains(update,"PrefL.PullPublishedRelease(isSilent:false);");
			StringAssert.Contains(update,"PrefL.CopyFromHereToUpdateFiles(");
			Assert.IsFalse(update.Contains("Open Dental"),"Help > Update names no Open Dental.");
			string designer=TestPaths.ReadSource("OpenPmsDental","Forms","FormUpdate.designer.cs");
			foreach(string name in new[] { "butCheck","butDownload","textWebsitePath","textUpdateCode","groupBuild","groupBeta","groupStable","groupAlpha","panelClassic" }) {
				Assert.IsFalse(Regex.IsMatch(designer,@"\b"+name+@"\b"),name+": Open Dental's download controls are consolidated away.");
			}
		}
	}
}

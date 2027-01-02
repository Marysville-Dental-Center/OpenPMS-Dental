// HL7-GUARD (docs/specs/api-hl7.md, section 5, step 1), with a database and the windows: what of the practice's setup counts as exchanging HL7 messages, an update that
// stops before its first step, and the boxes of HL7 Defs and eClinicalWorks that stay off. The areas are switched on as the other tests do (FuncIsRoutedOverride); this
// suite has no OpenPMS API, so it can never say that it exchanges messages. Made-up rows on this run's scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ODOPTSTests {
	[TestClass]
	public class Hl7GuardTests {
		private const string DOES_NOT_EXCHANGE="The OpenPMS API could not be asked whether it exchanges them";

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			SetEcw(false);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			FormOpenDental.ExitCode=0;
			if(ScratchDb.SkipReason!=null) {
				return;
			}
			DataCore.NonQ("DELETE FROM hl7def");
			SetEcw(false);
		}

		private static void SetEcw(bool isEnabled) {
			DataCore.NonQ("UPDATE program SET Enabled="+POut.Bool(isEnabled)+" WHERE ProgName='"+ProgramName.eClinicalWorks+"'");
			HL7Defs.RefreshCache();
			Programs.RefreshCache();
		}

		private static void EnableDefinition(HL7InternalType hL7InternalType) {
			HL7Defs.EnableInternalForTests(hL7InternalType);
			HL7Defs.RefreshCache();
		}

		private static void SwitchOnPatients() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;
		}

		[TestMethod]
		public void Enabled_TheDefinition_ElseEClinicalWorks_AndTheLab() {
			Assert.AreEqual(0,Hl7InterfaceGuard.GetEnabled().Count);
			SetEcw(true);
			CollectionAssert.AreEqual(new[] { Hl7Exchange.EcwOlder },Hl7InterfaceGuard.GetEnabled());
			EnableDefinition(HL7InternalType.HL7v2_6);
			CollectionAssert.AreEqual(new[] { Hl7Exchange.Definition },Hl7InterfaceGuard.GetEnabled(),"A definition takes over from the program link.");
			EnableDefinition(HL7InternalType.MedLabv2_3);
			CollectionAssert.AreEqual(new[] { Hl7Exchange.Definition,Hl7Exchange.MedLab },Hl7InterfaceGuard.GetEnabled());
		}

		#region Update
		private static readonly string[] _arrayMarkPrefs={ "DataBaseVersion","ProgramVersion",ForkVersions.PREF_OD_SCHEMA_COMPAT };

		///<summary>The program's steps with one more that is not on the database; it counts how often the steps were run.</summary>
		private sealed class OneMoreStep:IForkMigrationRunner {
			private const string LEVEL="2099010101";
			private readonly IForkMigrationRunner _runner;
			public int CountRuns;

			public OneMoreStep(IForkMigrationRunner runner) {
				_runner=runner;
			}

			public string LatestLevel => LEVEL;

			public List<string> GetLevels() {
				return _runner.GetLevels().Append(LEVEL).ToList();
			}

			public int CompareLevels(string levelA,string levelB) {
				return _runner.CompareLevels(levelA,levelB);
			}

			public void RunPending(Action<string> actionLog) {
				CountRuns++;
			}
		}

		///<summary>An update of the database without a person, as PrefL runs it at the start of a new version: whether it went on, and how often steps were run.</summary>
		private static (bool isDone,int countRuns) Update() {
			IForkMigrationRunner runner=ForkMigrationHandOff.Runner;
			OneMoreStep oneMoreStep=new OneMoreStep(runner);
			FormOpenDental.ExitCode=0;
			ForkMigrationHandOff.Runner=oneMoreStep;
			//As on an adopted database, which an update starts from; this suite's has the steps of the fork without the marks of an adoption.
			string?[] arrayMarks=_arrayMarkPrefs.Select(x => ScratchDb.GetPrefRaw(x)).ToArray();
			foreach(string prefName in _arrayMarkPrefs) {
				ScratchDb.SetPrefRaw(prefName,prefName==ForkVersions.PREF_OD_SCHEMA_COMPAT ? "26.2.0" : ForkVersions.SentinelVersion.ToString(4));
			}
			try {
				bool isDone=(bool)typeof(PrefL).GetMethod("RunForkMigrations",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object?[] { true,ForkVersions.ReadState(),null })!;
				return (isDone,oneMoreStep.CountRuns);
			}
			finally {
				ForkMigrationHandOff.Runner=runner;
				for(int i=0;i<_arrayMarkPrefs.Length;i++) {
					if(arrayMarks[i]==null) {
						DataCore.NonQ("DELETE FROM preference WHERE PrefName='"+_arrayMarkPrefs[i]+"'");
						continue;
					}
					ScratchDb.SetPrefRaw(_arrayMarkPrefs[i],arrayMarks[i]!);
				}
				Prefs.RefreshCache();
			}
		}

		[TestMethod]
		public void Update_WithHl7AndPatientsMoved_StopsBeforeItsFirstStep() {
			EnableDefinition(HL7InternalType.HL7v2_6);
			SwitchOnPatients();
			string logs=DataCore.GetScalar("SELECT COUNT(*) FROM securitylog");
			Assert.AreEqual((false,0),Update());
			Assert.AreEqual(Hl7InterfaceGuard.EXIT_CODE_UPDATE,FormOpenDental.ExitCode);
			Assert.AreEqual(logs,DataCore.GetScalar("SELECT COUNT(*) FROM securitylog"));
		}

		[TestMethod]
		public void Update_WithoutHl7_OrWithoutSuchAnArea_GoesOn() {
			SwitchOnPatients();
			Assert.AreEqual((true,1),Update(),"No HL7 messages at this practice; exit code "+FormOpenDental.ExitCode);
			ApiRouting.FuncIsRoutedOverride=null;//as the program is today
			EnableDefinition(HL7InternalType.HL7v2_6);
			Assert.AreEqual((true,1),Update(),"No area the messages write is in this build.");
			Assert.AreEqual(0,FormOpenDental.ExitCode);
		}

		///<summary>At a practice in Canada the update stops at the same place, whatever its claims' setting says: by the computer's region, and by the practice's own.</summary>
		[TestMethod]
		public void Update_InCanada_StopsBeforeItsFirstStep_OnceTheApiKeepsTheClaims() {
			IReadOnlyList<ApiArea>? listAreasOld=ApiRouting.AreasInThisBuildOverride;
			CultureInfo cultureInfoOld=Thread.CurrentThread.CurrentCulture;
			string? regionOld=ScratchDb.GetPrefRaw(nameof(PrefName.LanguageAndRegion));
			try {
				ApiRouting.AreasInThisBuildOverride=Array.Empty<ApiArea>();//as the program is today
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-CA");
				Assert.AreEqual((true,1),Update());
				ApiRouting.AreasInThisBuildOverride=new[] { ApiArea.Procedures,ApiArea.InsuranceSetup };
				Assert.AreEqual((false,0),Update());
				Assert.AreEqual(ClaimsLegacySetting.EXIT_CODE_CANADA,FormOpenDental.ExitCode);
				Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotInstalled,ClaimsLegacySetting.GetCanadaReasonNotToUpdate(isAfterSteps:false));
				Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotStarted,ClaimsLegacySetting.GetCanadaReasonNotToUpdate(isAfterSteps:true),"Before the release is published: no way back to the version before.");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				ScratchDb.SetPrefRaw(nameof(PrefName.LanguageAndRegion),"fr-CA");
				Assert.AreEqual((false,0),Update(),"The update server has another region than the practice.");
				ScratchDb.SetPrefRaw(nameof(PrefName.LanguageAndRegion),"en-US");
				Assert.AreEqual((true,1),Update());
			}
			finally {
				ScratchDb.SetPrefRaw(nameof(PrefName.LanguageAndRegion),regionOld??"");
				Thread.CurrentThread.CurrentCulture=cultureInfoOld;
				ApiRouting.AreasInThisBuildOverride=listAreasOld;
			}
		}
		#endregion Update

		#region Windows
		///<summary>Opens the window, ticks its Enabled box as a click does, and answers what it said and whether the box is still ticked.</summary>
		private static (List<string> listMessages,bool isTicked) Tick(Func<Form> funcMakeForm) {
			bool isTicked=false;
			List<string> listMessages=AccessRig.Run(() => {
				using Form form=funcMakeForm();
				form.ShowDialog();
			},actionWindow:form => {
				OpenPmsDental.UI.CheckBox checkBox=AccessRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkEnabled");
				checkBox.Checked=true;
				AccessRig.Call(form,"checkEnabled_Click");
				isTicked=checkBox.Checked;
				form.Close();
			});
			return (listMessages,isTicked);
		}

		private static Form MakeHl7Def(HL7InternalType hL7InternalType) {
			return new FormHL7DefEdit { HL7DefCur=HL7Defs.GetDeepInternalList().First(x => x.InternalType==hL7InternalType) };
		}

		private static Form MakeEcw() {
			return new FormEClinicalWorks { ProgramCur=Programs.GetCur(ProgramName.eClinicalWorks) };
		}

		[TestMethod]
		public void Hl7Defs_ADefinitionStaysOff_WithTheReason_ALabsDoesNot() {
			SwitchOnPatients();
			(List<string> listMessages,bool isTicked)=Tick(() => MakeHl7Def(HL7InternalType.HL7v2_6));
			Assert.IsFalse(isTicked);
			Assert.AreEqual(1,listMessages.Count,string.Join("|",listMessages));
			StringAssert.StartsWith(listMessages[0],"This cannot be turned on. This version saves patients and families through the OpenPMS API");
			StringAssert.Contains(listMessages[0],DOES_NOT_EXCHANGE);
			(listMessages,isTicked)=Tick(() => MakeHl7Def(HL7InternalType.MedLabv2_3));
			Assert.IsTrue(isTicked);
			Assert.AreEqual(0,listMessages.Count);
			ApiRouting.FuncIsRoutedOverride=null;//as the program is today
			(listMessages,isTicked)=Tick(() => MakeHl7Def(HL7InternalType.HL7v2_6));
			Assert.IsTrue(isTicked);
			Assert.AreEqual(0,listMessages.Count);
		}

		[TestMethod]
		public void EClinicalWorks_StaysOff_WithoutADefinition() {
			SwitchOnPatients();
			(List<string> listMessages,bool isTicked)=Tick(MakeEcw);
			Assert.IsFalse(isTicked);
			Assert.AreEqual(1,listMessages.Count,string.Join("|",listMessages));
			StringAssert.Contains(listMessages[0],DOES_NOT_EXCHANGE);
			ApiRouting.FuncIsRoutedOverride=null;
			(listMessages,isTicked)=Tick(MakeEcw);
			Assert.IsTrue(isTicked);
			Assert.IsFalse(listMessages.Any(x => x.Contains("OpenPMS API")),string.Join("|",listMessages));
		}

		///<summary>Runs the window with the API exchanging the messages, or not (version 1.0.0 of it); returns what it said.</summary>
		private static List<string> RunWindow(bool isExchanged,Func<Form> funcMakeForm,Action<Form> actionWindow) {
			OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.FuncIsExchangedOverride=x => isExchanged;
			try {
				return AccessRig.Run(() => {
					using Form form=funcMakeForm();
					form.ShowDialog();
				},actionWindow:form => {
					actionWindow(form);
					form.Close();
				});
			}
			finally {
				OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.FuncIsExchangedOverride=null;
			}
		}

		///<summary>Once the API exchanges the messages its server must reach the folders, so one on this computer's own disk is refused. Before, as ever.</summary>
		[TestMethod]
		public void Hl7Defs_Folders_MustBeOnAShare_OnceTheApiExchangesTheMessages() {
			(string messages,bool isValid) Validate(bool isExchanged,string folder) {
				bool isValid=false;
				List<string> listMessages=RunWindow(isExchanged,() => MakeHl7Def(HL7InternalType.HL7v2_6),form => {
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkEnabled").Checked=true;
					AccessRig.Get<Control>(form,"textInPathOrSocket").Text=folder;
					AccessRig.Get<Control>(form,"textOutPathSocketOrDir").Text=folder;
					isValid=(bool)form.GetType().GetMethod("ValidateData",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,null)!;
				});
				return (string.Join("|",listMessages),isValid);
			}
			(string messages,bool isValid)=Validate(true,@"C:\Messages");
			Assert.IsFalse(isValid);
			StringAssert.StartsWith(messages,"The folder must be on a share");
			Assert.AreEqual(("",true),Validate(true,@"\\server\messages"));
			Assert.AreEqual(("",true),Validate(false,@"C:\Messages"));
		}

		///<summary>The older eClinicalWorks messages go through folders too. Standalone has no folder in, so what its hidden box holds doesn't count.</summary>
		[TestMethod]
		public void EClinicalWorks_Folders_MustBeOnAShare_OnceTheApiExchangesTheMessages() {
			string Save(string mode,string folderIn,string folderOut) {
				List<string> listMessages=RunWindow(true,MakeEcw,form => {
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkEnabled").Checked=true;
					AccessRig.Get<RadioButton>(form,mode).Checked=true;
					AccessRig.Get<Control>(form,"textHL7FolderIn").Text=folderIn;
					AccessRig.Get<Control>(form,"textHL7FolderOut").Text=folderOut;
					AccessRig.Call(form,"SaveToDb");
				});
				return string.Join("|",listMessages);
			}
			StringAssert.StartsWith(Save("radioModeTight",@"C:\In",@"\\server\out"),"The folder must be on a share");
			StringAssert.StartsWith(Save("radioModeFull",@"\\server\in",@"D:\Out"),"The folder must be on a share");
			StringAssert.StartsWith(Save("radioModeTight",@"\\localhost\in",@"\\server\out"),"This names whatever computer reads it");
			Assert.AreEqual("",Save("radioModeStandalone",@"C:\In",@"\\server\out"));
			Assert.AreEqual("",Save("radioModeTight",@"\\server\in",@"\\server\out"));
		}

		///<summary>HL7 Message Edit offers a failed message once more, by its direction, and only with an API that can do it.</summary>
		[TestMethod]
		public void Hl7Message_ProcessAgain_OrSendAgain_OnlyForAFailedOne() {
			string GetButton(bool isExchanged,HL7MessageStatus hL7MessageStatus) {
				string text="";
				RunWindow(isExchanged,() => new FormHL7MsgEdit { HL7MsgCur=new HL7Msg { HL7MsgNum=41,HL7Status=hL7MessageStatus,MsgText="MSH|",Note="" } },form => {
					OpenPmsDental.UI.Button button=AccessRig.Get<OpenPmsDental.UI.Button>(form,"butRetry");
					text=button.Visible ? button.Text : "";
				});
				return text;
			}
			Assert.AreEqual("Process Again",GetButton(true,HL7MessageStatus.InFailed));
			Assert.AreEqual("Send Again",GetButton(true,HL7MessageStatus.OutFailed));
			Assert.AreEqual("",GetButton(true,HL7MessageStatus.InProcessed));
			Assert.AreEqual("",GetButton(false,HL7MessageStatus.InFailed),"Version 1.0.0 of the API can't.");
		}

		///<summary>Staff read what became of a message, not the name that it has in the database.</summary>
		[TestMethod]
		public void AMessagesStatus_IsInWordsOfStaff() {
			Assert.AreEqual("To Be Sent, Sent, Not Sent, Processed, Not Processed",string.Join(", ",Enum.GetValues<HL7MessageStatus>().Select(x => Hl7InterfaceL.GetTextOfStatus(x))));
			RunWindow(true,() => new FormHL7MsgEdit { HL7MsgCur=new HL7Msg { HL7MsgNum=41,HL7Status=HL7MessageStatus.InFailed,MsgText="MSH|",Note="" } },form =>
				Assert.AreEqual("Not Processed",AccessRig.Get<TextBox>(form,"textHL7Status").Text));
		}
		#endregion Windows

		#region Read in the source: a service and a publish that no test can start
		private static void AssertBefore(string source,string first,string then) {
			int index=source.IndexOf(first,StringComparison.Ordinal);
			Assert.IsTrue(index>=0,"Not found: "+first);
			Assert.IsTrue(source.IndexOf(then,StringComparison.Ordinal)>index,first+" comes before "+then);
		}

		[TestMethod]
		public void Service_AsksBeforeTheDatabaseTheFoldersAndTheConnections() {
			string source=ScratchDb.ReadRepoFile("OpenPmsDentalHL7","ServiceHL7.cs");
			source=source.Substring(source.IndexOf("public void StartManually()",StringComparison.Ordinal));
			AssertBefore(source,"Hl7InterfaceGuard.GetReasonServiceStops()","Hl7EventLog.Write(reasonStops");
			AssertBefore(source,"throw new ApplicationException(reasonStops);","document.Load(pathXml);");
			AssertBefore(source,"throw new ApplicationException(reasonStops);","SetDb(");
		}

		[TestMethod]
		public void Publish_AsksBeforeItAnnouncesTheRelease() {
			string source=ScratchDb.ReadRepoFile("OpenPmsDental","Logic","PrefL.cs");
			source=source.Substring(source.IndexOf("case ReleaseAction.Publish:",StringComparison.Ordinal));
			AssertBefore(source,"!CheckHl7Exchange(isSilent,isAfterSteps:true)","return PublishRelease(");
		}
		#endregion Read in the source: a service and a publish that no test can start
	}
}

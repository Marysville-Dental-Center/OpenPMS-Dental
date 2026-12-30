// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 3 to 9): dictation's rules without a flow: whether dictation is there and why not (the
// capabilities and the practice's settings), the prompt, the places and how text joins a note, the texts of section 6, the worn microphone's
// buttons, the devices' list, and My dictations. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DictationRulesTests {
		private static readonly CultureInfo _us=CultureInfo.GetCultureInfo("en-US");

		#region Whether dictation is there
		private static SpeechSetup Read(DictationRig rig,bool hasPermission=true,SpeechSetup? speechSetupKnown=null) {
			return SpeechSetup.Read(true,x => hasPermission && x==EnumPermType.SpeechDictate,() => rig.Session,new ApiETags(),speechSetupKnown,rig.ListLog.Add);
		}

		private static void Set(DictationRig rig,JsonNode? enabled,JsonNode? folder) {
			rig.Server.Settings.AddEntry(new SystemSetting { Part="Speech",Key="Speech.Enabled",Kind="Setting",Type="Boolean",Label="Dictation" },enabled);
			rig.Server.Settings.AddEntry(new SystemSetting { Part="Speech",Key="Speech.DictationFolder",Kind="Setting",Type="Text",Label="Dictation folder" },folder);
		}

		[TestMethod]
		public void Setup_FromTheCapabilitiesAndTheTwoSettings() {
			using DictationRig rig=new DictationRig();
			Set(rig,false,@"\\server\share");
			SpeechSetup speechSetup=Read(rig);
			Assert.AreEqual(SpeechState.TurnedOff,speechSetup.State);
			Assert.IsFalse(SpeechEntry.IsShown(speechSetup));
			Set(rig,true,"");
			Assert.AreEqual(SpeechState.TurnedOff,Read(rig).State,"No folder named: off.");
			Set(rig,"yes",@"\\server\share");
			Assert.AreEqual(SpeechState.TurnedOff,Read(rig).State,"A value of another type is not a yes.");
			Set(rig,true,@"C:\Dictation");
			speechSetup=Read(rig);
			Assert.AreEqual(SpeechState.BadFolder,speechSetup.State);
			Assert.IsTrue(SpeechEntry.IsShown(speechSetup));
			StringAssert.Contains(SpeechEntry.GetUnavailableText(speechSetup),DictationFolder.TextNotShared);
			Set(rig,true,@"\\server\share");
			rig.Server.Settings.AddEntry(new SystemSetting { Part="Speech",Key="Speech.RetentionDays",Kind="Setting",Type="Integer",Label="Days" },14);
			speechSetup=Read(rig);
			Assert.AreEqual(SpeechState.Available,speechSetup.State);
			Assert.AreEqual(@"\\server\share",speechSetup.Folder!.Path);
			Assert.AreEqual(14,speechSetup.RetentionDays);
			Assert.IsTrue(speechSetup.HasTranscriber && speechSetup.HasDevices && speechSetup.HasSpeakingProvider);
			Assert.IsTrue(SpeechEntry.IsUsable(speechSetup));
			rig.Fake.IsNewer=false;
			speechSetup=Read(rig);
			Assert.IsTrue(SpeechEntry.IsUsable(speechSetup),"An older API still takes dictation.");
			Assert.IsFalse(speechSetup.HasTranscriber || speechSetup.HasDevices || speechSetup.HasSpeakingProvider);
			rig.Fake.IsPartEnabled=false;
			Assert.AreEqual(SpeechState.NotServed,Read(rig).State);
		}

		[TestMethod]
		public void Setup_NoPermissionAsksNothing_NotAnsweringKeepsWhatWasRead() {
			using DictationRig rig=new DictationRig();
			Set(rig,true,@"\\server\share");
			rig.Server.ClearRequests();
			SpeechSetup speechSetup=Read(rig,hasPermission:false);
			Assert.AreEqual(SpeechState.NoPermission,speechSetup.State);
			Assert.IsFalse(SpeechEntry.IsShown(speechSetup));
			Assert.AreEqual(0,rig.Server.GetRequests().Count);
			Assert.AreEqual(SpeechState.Off,SpeechSetup.Read(false,x => true,() => throw new InvalidOperationException(),new ApiETags()).State);
			SpeechSetup speechSetupRead=Read(rig);
			Func<ApiSession> funcDown=() => throw new ApiUnavailableException("getCapabilities","The OpenPMS API did not answer.");
			speechSetup=SpeechSetup.Read(true,x => true,funcDown,new ApiETags(),speechSetupRead,rig.ListLog.Add);
			Assert.AreEqual(SpeechState.Available,speechSetup.State);
			Assert.IsTrue(SpeechEntry.IsShown(speechSetup),"Never taken away while staff work.");
			Assert.AreEqual(SpeechEntry.TextNotAnswering,SpeechEntry.GetUnavailableText(speechSetup));
			Assert.IsTrue(speechSetupRead.IsAnswering,"The one read before is not changed.");
			Assert.AreEqual(SpeechState.Unavailable,SpeechSetup.Read(true,x => true,funcDown,new ApiETags(),null,rig.ListLog.Add).State);
			Assert.IsFalse(SpeechEntry.IsShown(null));
		}
		#endregion Whether dictation is there

		#region The prompt
		[TestMethod]
		public void PracticeTerms_AreAskedOfTheApi_OrThereAreNone_NeverOfTheDatabase() {
			using DictationRig rig=new DictationRig();
			Set(rig,true,@"\\server\share");
			Assert.IsTrue(Read(rig).HasPracticeTerms);
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			try {
				rig.Server.ClearRequests();
				CollectionAssert.AreEqual(new[] { "PFM","Comp" },SpeechPrompt.ReadTerms(() => rig.Session,true));
				Assert.AreEqual(1,rig.Server.GetRequests().Count);
				rig.Fake.HasPracticeTerms=false;
				Assert.IsFalse(Read(rig).HasPracticeTerms);
				rig.Server.ClearRequests();
				Assert.AreEqual(0,SpeechPrompt.ReadTerms(() => rig.Session,false).Count);
				Assert.AreEqual(0,rig.Server.GetRequests().Count);
				Assert.AreEqual(0,SpeechPrompt.ReadTerms(() => throw new ApiUnavailableException("getSpeechTranscriber","The OpenPMS API did not answer."),true).Count,"A dictation goes on without them.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void Prompt_Bounded_TheMostUsedLast_NothingOfThePatient() {
			List<string> listTerms=Enumerable.Range(1,80).Select(x => "Term"+x.ToString("00",CultureInfo.InvariantCulture)).ToList();
			listTerms.Insert(1,"TERM01");
			listTerms.Insert(2,"");
			listTerms.Insert(3,"A description much longer than any abbreviation is");
			listTerms.Insert(4,"PFM\r\nCrn");
			string prompt=SpeechPrompt.Build(listTerms,"Avery Example, DDS",ToothNumberingNomenclature.Universal);
			Assert.IsTrue(prompt.Length<=SpeechPrompt.MaxLength,prompt.Length.ToString(CultureInfo.InvariantCulture));
			Assert.IsTrue(prompt.Length>SpeechPrompt.MaxLength-10,"The room is used.");
			StringAssert.StartsWith(prompt,"Avery Example, DDS. Teeth #1 to #32, #A to #T. Surfaces MO, DO, MOD");
			StringAssert.EndsWith(prompt,"Term02, PFM Crn, Term01.");
			Assert.IsFalse(prompt.Contains("Term80") || prompt.Contains("description") || prompt.Contains('\n'));
			StringAssert.Contains(SpeechPrompt.Build(new string[0],"",ToothNumberingNomenclature.FDI),"#11 to #48");
			Assert.IsTrue(SpeechPrompt.Build(new string[0],new string('x',500),ToothNumberingNomenclature.Palmer).Length<=SpeechPrompt.MaxLength);
			//Nothing that makes the prompt takes a patient, so nothing of one can be in it.
			foreach(MethodInfo methodInfo in typeof(SpeechPrompt).GetMethods(BindingFlags.Public|BindingFlags.Static)) {
				Assert.IsFalse(methodInfo.GetParameters().Any(x => x.Name!.Contains("pat",StringComparison.OrdinalIgnoreCase) || x.ParameterType==typeof(Patient)),methodInfo.Name);
			}
		}
		#endregion The prompt

		#region Places
		[TestMethod]
		public void Target_ToAJobAndBack() {
			foreach(DictationPlaceKind kind in new[] { DictationPlaceKind.ProcedureNote,DictationPlaceKind.GroupNote,DictationPlaceKind.AppendNote }) {
				SpeechPlace speechPlace=new DictationTarget(kind,12,345).ToPlace();
				Assert.AreEqual("Note",speechPlace.Field);
				DictationTarget dictationTarget=DictationTarget.FromJob(new SpeechJob { Kind="Note",PatNum=12,Place=speechPlace });
				Assert.AreEqual(kind,dictationTarget.Kind);
				Assert.AreEqual(345L,dictationTarget.ProcNum);
			}
			Assert.IsNull(new DictationTarget(DictationPlaceKind.ProcedureNote,12,0).ToPlace().Keys,"A procedure not saved yet has no key.");
			Assert.ThrowsExactly<InvalidOperationException>(() => new DictationTarget(DictationPlaceKind.Unknown,12,0).ToPlace());
			//Another client's place, or a hostile one.
			foreach(string json in new[] { "{\"Window\":\"FormOther\",\"Field\":\"Note\"}","{\"Window\":\"FormProcEdit\",\"Field\":\"Other\"}" }) {
				Assert.AreEqual(DictationPlaceKind.Unknown,DictationTarget.GetKind(JsonSerializer.Deserialize<SpeechPlace>(json,ApiJson.Options),out _),json);
			}
			foreach(string keys in new[] { "[1]","{\"ProcNum\":\"345\"}","{\"ProcNum\":-1}","{\"ProcNum\":1.5}","{}","null" }) {
				SpeechPlace speechPlace=JsonSerializer.Deserialize<SpeechPlace>("{\"Window\":\"FormProcEdit\",\"Field\":\"Note\",\"Keys\":"+keys+"}",ApiJson.Options)!;
				Assert.AreEqual(DictationPlaceKind.ProcedureNote,DictationTarget.GetKind(speechPlace,out long procNum));
				Assert.AreEqual(0L,procNum,keys);
			}
			Assert.AreEqual(DictationPlaceKind.Unknown,DictationTarget.FromJob(new SpeechJob { Kind="Perio",Place=new DictationTarget(DictationPlaceKind.ProcedureNote,1,2).ToPlace() }).Kind);
		}

		[TestMethod]
		public void OpenAs_TheRecord_OrAppendWhenSigned_OrTheChart() {
			DictationTarget proc=new DictationTarget(DictationPlaceKind.ProcedureNote,12,345);
			Assert.AreEqual(DictationOpenAs.EditProcedure,proc.GetOpenAs(true,false));
			Assert.AreEqual(DictationOpenAs.AppendNote,proc.GetOpenAs(true,true));
			Assert.AreEqual(DictationOpenAs.ChartAndCopyText,proc.GetOpenAs(false,false),"Deleted since.");
			Assert.AreEqual(DictationOpenAs.GroupNote,new DictationTarget(DictationPlaceKind.GroupNote,12,345).GetOpenAs(true,false));
			Assert.AreEqual(DictationOpenAs.AppendNote,new DictationTarget(DictationPlaceKind.AppendNote,12,345).GetOpenAs(true,true));
			Assert.AreEqual(DictationOpenAs.ChartAndCopyText,new DictationTarget(DictationPlaceKind.ProcedureNote,12,0).GetOpenAs(true,false));
		}

		[TestMethod]
		public void Insertion_AtTheCursor_WithASpaceOrALine() {
			Assert.AreEqual("Crown prep.",DictationInsertion.Get("",0," Crown prep.\r\n"));
			Assert.AreEqual(" Crown prep.",DictationInsertion.Get("Arrived.",8,"Crown prep."));
			Assert.AreEqual("Crown prep.",DictationInsertion.Get("Arrived.\r\n",10,"Crown prep."));
			Assert.AreEqual("Crown prep. ",DictationInsertion.Get("Arrived.",0,"Crown prep."));
			Assert.AreEqual("shade A2",DictationInsertion.Get("()",1,"shade A2"));
			Assert.AreEqual("\r\nOne.\r\nTwo.\r\n",DictationInsertion.Get("ab",1,"One.\nTwo."));
			Assert.AreEqual("",DictationInsertion.Get("ab",1," \u0000 "));
			Assert.AreEqual(" x",DictationInsertion.Get("ab",99,"x"),"A cursor past the end is the end.");
		}

		[TestMethod]
		public void VisitNote_InFront_ThenTheGroupNote_ThenTheOneProcedure() {
			DictationTarget front=new DictationTarget(DictationPlaceKind.AppendNote,12,1);
			DictationTarget group=new DictationTarget(DictationPlaceKind.GroupNote,12,2);
			DictationTarget proc=new DictationTarget(DictationPlaceKind.ProcedureNote,12,3);
			DictationTarget[] none=Array.Empty<DictationTarget>();
			Assert.AreSame(front,DictationVisitNote.Choose(front,new[] { group },new[] { proc }));
			Assert.AreSame(group,DictationVisitNote.Choose(null,new[] { group },new[] { proc }));
			Assert.AreSame(proc,DictationVisitNote.Choose(null,none,new[] { proc }));
			Assert.IsNull(DictationVisitNote.Choose(null,none,new[] { proc,proc }));
			Assert.IsNull(DictationVisitNote.Choose(null,new[] { group,group },new[] { proc }));
			Assert.IsNull(DictationVisitNote.Choose(null,none,none));
		}
		#endregion Places

		#region Texts
		[TestMethod]
		public void Texts_Where_AndHowLong() {
			DateTime date=new DateTime(2026,12,21);
			Assert.AreEqual("Procedure note, #3 D2392, 12/21/2026",DictationTexts.GetWhere(DictationPlaceKind.ProcedureNote,"3","D2392",date,_us));
			Assert.AreEqual("Procedure note, D1110, 12/21",DictationTexts.GetWhere(DictationPlaceKind.ProcedureNote,"","D1110",date,_us,isShort:true));
			Assert.AreEqual("Group note, 12/21/2026",DictationTexts.GetWhere(DictationPlaceKind.GroupNote,"","~GRP~",date,_us));
			Assert.AreEqual("21/12",DictationTexts.FormatDate(date,CultureInfo.GetCultureInfo("en-GB"),true));
			Assert.AreEqual("0:42",DictationTexts.FormatLength(TimeSpan.FromSeconds(42.5)));
			Assert.AreEqual("29:58",DictationTexts.FormatLength(DictationJobFlow.LimitStop));
		}

		[TestMethod]
		public void Texts_FailuresAsDesigned() {
			foreach((string reason,string text,bool canRetry) in new[] {
				("no_speech","Nothing was heard in the recording.",false),("missing_file","The recording could not be reached.",true),
				("wrong_hash","The recording could not be read. Dictate it again.",false),("bad_format","The recording could not be read. Dictate it again.",false),
				("bad_name","The recording could not be read. Dictate it again.",false),("outside_folder","The recording could not be read. Dictate it again.",false),
				("engine_error","The transcription computer could not finish it.",true),("lease_lapsed","The transcription computer could not finish it.",true),
				("a_later_reason","The transcription computer could not finish it.",true) })
			{
				DictationFailure dictationFailure=DictationTexts.GetFailure(reason);
				Assert.AreEqual(text,dictationFailure.Text,reason);
				Assert.AreEqual(canRetry,dictationFailure.CanRetry,reason);
				Assert.AreEqual(!canRetry,dictationFailure.CanDictateAgain,reason);
			}
		}

		[TestMethod]
		public void Texts_TheTranscriptionComputer() {
			Assert.AreEqual("",DictationTexts.GetTranscriber(null));
			Assert.AreEqual("",DictationTexts.GetTranscriber(new SpeechTranscriber { State="Ready" }));
			Assert.AreEqual(DictationTexts.Offline+" "+DictationTexts.FolderUnreachable,
				DictationTexts.GetTranscriber(new SpeechTranscriber { State="Offline",Problem="FolderUnreachable" }));
			Assert.AreEqual("Ready",DictationTexts.GetTranscriberState(new SpeechTranscriber { State="Ready" }));
			Assert.AreEqual("Example GPU",DictationTexts.GetTranscriberDevice(new SpeechTranscriber { Device="Gpu",DeviceName="Example GPU" },out bool isWarning));
			Assert.IsFalse(isWarning);
			Assert.AreEqual("Working without the graphics card: much slower",DictationTexts.GetTranscriberDevice(new SpeechTranscriber { Device="Cpu" },out isWarning));
			Assert.IsTrue(isWarning);
			Assert.AreEqual("",DictationTexts.GetTranscriberDevice(new SpeechTranscriber { State="Loading" },out isWarning));
			Assert.IsFalse(isWarning);
		}
		#endregion Texts

		#region The worn microphone
		private const long ProvA=4;
		private const long ProvB=5;

		private static List<SpeechDevice> MakeDevices() {
			SpeechDevice MakeButtons(string key,long provNum) => new SpeechDevice { Kind="Buttons",DeviceKey=key,Name="Buttons "+key,ProvNum=provNum,
				Buttons=SpeechButtonActions.All.Select((x,i) => new SpeechDeviceButton { Button="Key.F"+(13+i).ToString(CultureInfo.InvariantCulture),Action=x }).ToList() };
			return new List<SpeechDevice> {
				new SpeechDevice { Kind="Microphone",DeviceKey="mic-a",Name="Microphone A",ProvNum=ProvA },
				new SpeechDevice { Kind="Microphone",DeviceKey="mic-b",Name="Microphone B",ProvNum=ProvB },
				MakeButtons("btn-a",ProvA),MakeButtons("btn-b",ProvB) };
		}

		private static DictationMicrophone Mic(string key) {
			return new DictationMicrophone { DeviceKey=key,DeviceId="id-"+key,IsKeyUnique=true,Name=key };
		}

		private static DictationButtonDecision Press(string deviceKey,string action,Action<DictationButtonContext>? actionMore=null) {
			DictationButtonContext context=new DictationButtonContext { Devices=MakeDevices(),Microphones=new[] { Mic("mic-a"),Mic("desk") },PatNum=12,
				VisitNote=new DictationTarget(DictationPlaceKind.GroupNote,12,345) };
			actionMore?.Invoke(context);
			string button="Key.F"+(13+SpeechButtonActions.All.ToList().IndexOf(action)).ToString(CultureInfo.InvariantCulture);
			return DictationButtons.Decide(new DictationButtonPress { DeviceKey=deviceKey,Button=button },context);
		}

		[TestMethod]
		public void Buttons_StartEndSwitch() {
			DictationButtonDecision start=Press("btn-a","Note");
			Assert.AreEqual(DictationButtonResult.Start,start.Result);
			Assert.AreEqual("id-mic-a",start.DeviceId);
			Assert.AreEqual(ProvA,start.ProvNum);
			Assert.AreEqual(345L,start.Target!.ProcNum);
			Assert.AreEqual(DictationTone.Started,start.Tone);
			//The same button ends it, whatever is selected or open by then.
			DictationButtonDecision end=Press("btn-a","Note",x => { x.ModeUnderWay="Note"; x.ProvNumUnderWay=ProvA; x.PatNum=0; x.WindowInTheWay="Edit Payment"; x.UnavailableText="Down."; });
			Assert.AreEqual(DictationButtonResult.End,end.Result);
			Assert.AreEqual(DictationTone.Ended,end.Tone);
			//Another mode's button ends it and starts its own.
			DictationButtonDecision change=Press("btn-a","Perio",x => { x.ModeUnderWay="Note"; x.ProvNumUnderWay=ProvA; });
			Assert.AreEqual(DictationButtonResult.Switch,change.Result);
			Assert.AreEqual("Perio",change.Action);
			Assert.IsNull(change.Target);
		}

		[TestMethod]
		public void Buttons_ActOnTheModeUnderWayOnly() {
			foreach((string mode,string action,DictationButtonResult result) in new[] {
				("","Pause",DictationButtonResult.Ignored),("Note","Pause",DictationButtonResult.Act),("Note","Undo",DictationButtonResult.Ignored),
				("Note","Back",DictationButtonResult.Ignored),("Note","NextTooth",DictationButtonResult.Ignored),("Treatment","Pause",DictationButtonResult.Act),
				("Perio","Undo",DictationButtonResult.Act),("Perio","Back",DictationButtonResult.Act),("Perio","NextTooth",DictationButtonResult.Act),
				("Observations","Undo",DictationButtonResult.Act),("Observations","Back",DictationButtonResult.Act),("Observations","Pause",DictationButtonResult.Act),
				("Observations","NextTooth",DictationButtonResult.Ignored) })
			{
				Assert.AreEqual(result,Press("btn-a",action,x => x.ModeUnderWay=mode).Result,mode+" "+action);
			}
		}

		[TestMethod]
		public void Buttons_Refused_WithWhy() {
			foreach((string action,Action<DictationButtonContext> actionMore,string message) in new (string,Action<DictationButtonContext>,string)[] {
				("Treatment",x => x.PatNum=0,DictationButtons.TextNoPatient),
				("Observations",x => x.PatNum=0,DictationButtons.TextNoPatient),
				("Perio",x => x.WindowInTheWay="Edit Payment","Finish Edit Payment first."),
				("Treatment",x => { x.ModeUnderWay="Treatment"; x.ProvNumUnderWay=ProvB; },DictationButtons.TextOtherProvider),
				("Note",x => x.UnavailableText="No permission.","No permission."),
				("Note",x => x.Microphones=new[] { Mic("mic-b") },DictationDevices.TextNotTheirMicrophone),
				("Note",x => { x.ModeUnderWay="Note"; x.ProvNumUnderWay=ProvB; },DictationButtons.TextOtherProvider),
				("Pause",x => { x.ModeUnderWay="Note"; x.ProvNumUnderWay=ProvB; },DictationButtons.TextOtherProvider),
				("Note",x => x.PatNum=0,DictationButtons.TextNoPatient),
				("Note",x => x.WindowInTheWay="Edit Payment","Finish Edit Payment first."),
				("Note",x => x.VisitNote=null,DictationVisitNote.TextNone) })
			{
				DictationButtonDecision decision=Press("btn-a",action,actionMore);
				Assert.AreEqual(DictationButtonResult.Refused,decision.Result,message);
				Assert.AreEqual(message,decision.Message);
				Assert.AreEqual(DictationTone.NotStarted,decision.Tone);
			}
			//A device or button of nobody: silence.
			Assert.AreEqual(DictationButtonResult.Ignored,Press("keyboard","Note").Result);
			Assert.AreEqual(DictationButtonResult.Ignored,Press("","Note").Result);
			Assert.AreEqual(DictationButtonResult.Ignored,Press("mic-a","Note").Result);
			Assert.AreEqual(DictationButtonResult.Ignored,Press("btn-a","Note",x => x.Devices[2].Buttons[3].Action="A later action").Result);
		}

		[TestMethod]
		public void Microphone_WhoseItIs_AndWhoSpeaks() {
			List<SpeechDevice> listDevices=MakeDevices();
			DictationMicrophoneChoice Choose(string[] keys,long provNumPressed,string deviceIdComputer,long provNumUser) =>
				DictationDevices.ChooseMicrophone(listDevices,keys.Select(Mic).ToList(),provNumPressed,deviceIdComputer,provNumUser);
			void Check(DictationMicrophoneChoice choice,string deviceId,long provNum,string message) {
				Assert.AreEqual("",choice.Problem,message);
				Assert.AreEqual(deviceId,choice.DeviceId,message);
				Assert.AreEqual(provNum,choice.ProvNum,message);
			}
			Check(Choose(new[] { "mic-a","mic-b" },ProvB,"",0),"id-mic-b",ProvB,"Of several, the one whose buttons were pressed.");
			Check(Choose(new[] { "desk" },ProvB,"id-desk",0),"id-desk",ProvB,"No assigned one connected: the computer's, and the provider who pressed.");
			Check(Choose(new[] { "desk","mic-a" },0,"id-desk",0),"id-mic-a",ProvA,"On the screen: the assigned one connected.");
			Check(Choose(new[] { "mic-a","mic-b" },0,"",ProvB),"id-mic-b",ProvB,"Of several, the signed-in provider's.");
			Check(Choose(new[] { "mic-a","mic-b","desk" },0,"id-desk",0),"id-desk",0,"Of several and nobody's: the computer's own.");
			Check(Choose(new[] { "mic-a","mic-b" },0,"id-mic-b",0),"id-mic-b",ProvB,"The computer's own is assigned: its provider speaks.");
			Check(Choose(new[] { "desk" },0,"id-gone",0),"",0,"Not connected now: Windows' default.");
			CollectionAssert.AreEqual(new[] { "btn-a","btn-b" },DictationDevices.GetKeysListened(listDevices));
		}

		[TestMethod]
		public void Devices_WhatSetupRefuses() {
			List<SpeechDevice> listDevices=MakeDevices();
			Assert.AreEqual("",DictationDevices.GetListProblem(listDevices));
			Assert.AreEqual("",DictationDevices.GetAddProblem(listDevices,"mic-c",true));
			StringAssert.Contains(DictationDevices.GetAddProblem(listDevices,"mic-a",false),"another of the same model");
			StringAssert.Contains(DictationDevices.GetAddProblem(listDevices,"mic-a",true),"already");
			Assert.AreNotEqual("",DictationDevices.GetAddProblem(listDevices,"",true));
			Assert.AreEqual("",DictationDevices.GetButtonAdvice(new DictationButtonPress { Button="Key.F13" }));
			StringAssert.Contains(DictationDevices.GetButtonAdvice(new DictationButtonPress { Button="Key.Enter",ActsElsewhere=true }),"F13 to F24");
			foreach(Action<List<SpeechDevice>> actionBreak in new Action<List<SpeechDevice>>[] { x => x[1].DeviceKey="mic-a",x => x[0].ProvNum=0,x => x[0].Name=" ",
				x => x[0].Kind="Lamp",x => x[2].Buttons[1].Button=x[2].Buttons[0].Button,x => x[2].Buttons[0].Action="",x => x[2].Buttons[0].Button="a b" })
			{
				listDevices=MakeDevices();
				actionBreak(listDevices);
				Assert.AreNotEqual("",DictationDevices.GetListProblem(listDevices));
			}
		}

		[TestMethod]
		public void Devices_ReadAndSaved_AChangeElsewhereIsSaid() {
			using DictationRig rig=new DictationRig();
			Assert.AreEqual(0,rig.Client.ListDevices(out string eTag).Count);
			List<SpeechDevice> listSaved=rig.Client.SetDevices(MakeDevices(),eTag,out string eTagNew);
			Assert.AreEqual(4,listSaved.Count);
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => rig.Client.SetDevices(MakeDevices(),eTag,out _));
			Assert.AreEqual(SpeechClient.MessageDevicesChanged,ex.Message);
			Assert.AreEqual(8,rig.Client.ListDevices(out eTag)[2].Buttons.Count);
			Assert.AreEqual(eTagNew,eTag);
			Assert.AreEqual("Ready",rig.Client.GetTranscriber().State);
			Assert.AreEqual(0,rig.Client.GetQueue().Waiting);
		}
		#endregion The worn microphone

		#region My dictations
		[TestMethod]
		public void MyDictations_RowsAndCount() {
			DateTimeOffset dateTimeNow=new DateTimeOffset(2026,12,26,18,0,0,TimeSpan.Zero);
			SpeechJob Job(long jobNum,string state,long author,long? provNum,int hoursAgo,string? reason=null) => new SpeechJob { JobNum=jobNum,Kind="Note",State=state,
				PatNum=12,AuthorUserNum=author,ProvNum=provNum,Place=new DictationTarget(DictationPlaceKind.ProcedureNote,12,345).ToPlace(),AudioSeconds=42.4m,
				DateTimeCreated=dateTimeNow.AddHours(-hoursAgo),DateTimeExpires=dateTimeNow.AddHours(-hoursAgo).AddDays(7),
				Failure=reason==null ? null : new SpeechFailure { Reason=reason } };
			List<SpeechJob> listJobs=new List<SpeechJob> { Job(1,"Ready",7,null,130),Job(2,"Failed",7,null,2,"missing_file"),Job(3,"Waiting",7,null,1),
				Job(4,"Ready",9,ProvA,3),Job(5,"Ready",9,ProvB,4),Job(6,"Ready",7,null,5),Job(7,"Accepted",7,null,6),Job(8,"Failed",7,null,7,"no_speech") };
			long[] arrayAccepted={ 6 };//its note is saved, its accept on its way
			Assert.AreEqual(4,MyDictationsLogic.GetCount(listJobs,7,ProvA,arrayAccepted),"1, 2, 8, and 4 which an assistant recorded for this provider.");
			List<MyDictationRow> listRows=MyDictationsLogic.GetRows(listJobs,0,7,ProvA,arrayAccepted,x => "Jane Sample",
				x => x.ProcNum==345 ? "Procedure note, #3 D2392, 12/21" : "",dateTimeNow,TimeZoneInfo.Utc,_us);
			CollectionAssert.AreEqual(new long[] { 3,2,4,8,1 },listRows.Select(x => x.JobNum).ToArray(),"The newest first.");
			MyDictationRow rowOld=listRows.Last();
			Assert.AreEqual("Jane Sample",rowOld.Patient);
			Assert.AreEqual("Procedure note, #3 D2392, 12/21",rowOld.Where);
			Assert.AreEqual("0:42",rowOld.Length);
			Assert.AreEqual("Ready to review",rowOld.State);
			Assert.AreEqual("Deleted on 12/28 if not reviewed",rowOld.Deleted);
			Assert.IsTrue(rowOld.CanCopyText && rowOld.CanThrowAway && !rowOld.CanRetry);
			MyDictationRow rowFailed=listRows[1];
			Assert.AreEqual("",rowFailed.Deleted);
			Assert.AreEqual("The recording could not be reached.",rowFailed.State);
			Assert.IsTrue(rowFailed.CanRetry && !rowFailed.CanCopyText);
			Assert.IsFalse(listRows[3].CanRetry,"Nothing was heard: transcribing again does not help.");
			Assert.IsFalse(listRows[0].CanThrowAway || listRows[0].CanRetry || listRows[0].CanCopyText);
			CollectionAssert.AreEqual(new long[] { 5 },MyDictationsLogic.GetRows(listJobs,ProvB,7,ProvA,arrayAccepted,x => "",x => "",dateTimeNow,TimeZoneInfo.Utc,_us)
				.Select(x => x.JobNum).ToArray());
			Assert.AreEqual("Dictations (4)",MyDictationsLogic.GetToolbarText(4));
			Assert.AreEqual("Dictations (99+)",MyDictationsLogic.GetToolbarText(100));
			Assert.AreEqual("Dictations",MyDictationsLogic.GetToolbarText(0));
		}

		[TestMethod]
		public void MyDictations_ShowList_AndWhenRead() {
			List<SpeechReviewAssistant> listAssistants=new List<SpeechReviewAssistant> { new SpeechReviewAssistant { UserNum=7,ProvNums=new List<long> { 5,4,5,1 } },
				new SpeechReviewAssistant { UserNum=8,ProvNums=new List<long> { 9 } } };
			List<MyDictationsShow> listShow=MyDictationsLogic.GetShowList(listAssistants,7,1,x => x==4 ? "Zoe Sample" : "Avery Example");
			CollectionAssert.AreEqual(new[] { "Mine","Avery Example","Zoe Sample" },listShow.Select(x => x.Text).ToArray());
			DateTimeOffset dateTimeNow=DateTimeOffset.UtcNow;
			Assert.IsTrue(MyDictationsLogic.IsReadDue(null,dateTimeNow,true));
			Assert.IsFalse(MyDictationsLogic.IsReadDue(dateTimeNow.AddMinutes(-5),dateTimeNow,true));
			Assert.IsTrue(MyDictationsLogic.IsReadDue(dateTimeNow.AddMinutes(-1),dateTimeNow,false));
			Assert.IsFalse(MyDictationsLogic.IsReadDue(dateTimeNow.AddSeconds(-59),dateTimeNow,false));
		}

		[TestMethod]
		public void Client_ListsPageByPage_WithoutTranscripts() {
			using DictationRig rig=new DictationRig();
			for(int i=0;i<130;i++) {
				rig.Fake.Add(DictationRig.UserNum,i%2==0 ? "Ready" : "Accepted",x => x.Transcript="Example.");
			}
			rig.Fake.Add(99,"Ready");
			List<SpeechJob> listJobs=rig.Client.ListJobs();
			Assert.AreEqual(65,listJobs.Count);
			Assert.IsTrue(listJobs.All(x => x.Transcript==null));
			Assert.AreEqual(130,rig.Client.ListJobs(new[] { "Ready","Accepted" }).Count);
			Assert.AreEqual(2,rig.Fake.ListCalls.Count(x => x=="GET /speech/jobs")-1);
		}
		#endregion My dictations
	}
}

// SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md): the dictations that become lines, in the main window's host against the tests' fake API: recorded and
// sent as a job of their own kind, the draft asked for when the text arrives and only while the practice has drafts on, the lines in the Chart's list (or the window they were
// dictated in) by themselves or with Add to List, the text as dictated always there, late answers dropped, the worn microphone's Treatment, and nothing of a patient in what is
// sent, logged or written to a file. The Chart is a stand-in; the real one is tested in tests/FB2Tests. No microphone. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using Tone=OpenPmsDentalBusiness.Api.Speech.DictationTone;

namespace OpenPmsApi.Tests {
	///<summary>A window that a dictation fills.</summary>
	public sealed class FakeDraftPlace:IDictationDraftPlace {
		public DictationPlaceKind Kind { get; }
		public bool IsClosed { get; set; }
		public DictationListResult? Taken { get; private set; }
		public string Text { get; private set; }="";

		public FakeDraftPlace(DictationPlaceKind dictationPlaceKind) {
			Kind=dictationPlaceKind;
		}

		public Form? Window => null;
		public DictationTarget? GetTarget() => IsClosed ? null : new DictationTarget(Kind,DictationRig.PatNum,0);
		public DictationProcedure? GetProcedure() => null;
		public Rectangle GetNoteBounds() => Rectangle.Empty;
		public bool TryOpen(DictationTarget dictationTarget) => !IsClosed;
		public void Insert(long jobNum,string text) => Text+=text;

		public bool TryTakeDraft(DictationListResult dictationListResult) {
			Taken=IsClosed ? null : dictationListResult;
			return !IsClosed;
		}
	}

	[TestClass]
	public class ListDictationTests {
		private const string SAID="Crown on fourteen, shade A2, for Xaviera Recognisable. Two weeks from now.";

		#region Kit
		///<summary>What the language model answers: one line of the kind asked for.</summary>
		private static JsonNode Answer(SpeechDraftRequest speechDraftRequest,string transcript) {
			JsonArray quotes=new JsonArray(Quote(transcript,transcript));
			JsonArray questions=new JsonArray("Before the root canal?");
			switch(speechDraftRequest.Kind) {
				case "TreatmentPlan":
				case "CompleteProcedure":
					return new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["Kind"]="PlannedTreatment",["ToothNum"]="14",["CodeNum"]=201,["Units"]=1,["Quotes"]=quotes,["Verified"]=true }),
						["Note"]=null,["Questions"]=questions };
				case "NextSteps":
					return new JsonObject { ["Steps"]=new JsonArray(new JsonObject { ["Kind"]="Task",["Text"]="Call about the crown",["Quotes"]=quotes,["Verified"]=true }),["Questions"]=questions };
				case "LabSlip":
					return new JsonObject { ["Restoration"]="Crown",["Teeth"]=new JsonArray("14"),["Shade"]="A2",["DueDate"]="two weeks from now",["Quotes"]=quotes,["Verified"]=true,["Questions"]=questions };
				default:
					return new JsonObject { ["Flags"]=new JsonArray(new JsonObject { ["Kind"]="Allergy",["Text"]="Latex",["Quotes"]=quotes,["Verified"]=true }),["Questions"]=questions };
			}
		}

		private static JsonObject Quote(string transcript,string text) {
			int offset=transcript.IndexOf(text,StringComparison.Ordinal);
			return new JsonObject { ["Text"]=text,["Verified"]=offset>=0,["Offset"]=offset,["Length"]=text.Length,["Start"]=null };
		}

		private static DictationHostRig Make(bool areDraftsOn=true) {
			DictationHostRig rig=new DictationHostRig();
			rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder(),areDraftsOn:areDraftsOn);
			rig.Rig.Fake.AreDraftsOn=areDraftsOn;
			rig.Rig.Fake.FuncDraft=Answer;
			rig.WearDevices();
			rig.Host.Start();
			return rig;
		}

		private static void Record(DictationHostRig rig,DictationPlaceKind kind,long procNum=0) {
			rig.Host.DictateList(kind,DictationRig.PatNum,procNum,null);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			rig.Host.StopRecorded();
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
		}

		///<summary>The text of the dictation in the window arrives; its lines can have closed the window by the time this returns.</summary>
		private static long Transcribe(DictationHostRig rig) {
			long jobNum=rig.Desk.Window.Flow.Job!.JobNum;
			rig.Rig.Fake.Transcribe(jobNum,SAID);
			rig.Rig.Clock.Advance(DictationJobFlow.PollStreamUp);
			rig.Desk.Window.Flow.Tick();
			return jobNum;
		}

		private static string Lines(FakeObservationPlace place) {
			return string.Join(" ",place.Exam.ListLines.Concat(place.Orders.ListLines).Select(x => x.KindText));
		}

		private static SpeechJob Job(DictationHostRig rig,long jobNum) {
			return rig.Rig.Fake.Get(jobNum);
		}
		#endregion Kit

		#region From the recording to the list
		[TestMethod]
		[DataRow(DictationPlaceKind.Treatment,0L,"TreatmentPlan","Plan Question")]
		[DataRow(DictationPlaceKind.Treatment,345L,"CompleteProcedure","Plan Question")]
		[DataRow(DictationPlaceKind.NextSteps,0L,"NextSteps","Task Question")]
		[DataRow(DictationPlaceKind.LabCase,0L,"LabSlip","Lab case")]
		[DataRow(DictationPlaceKind.MedHistory,0L,"MedHistory","Allergy Question")]
		public void EachKind_IsAJobOfItsOwn_AndItsLinesComeByThemselves(DictationPlaceKind kind,long procNum,string kindOfJob,string lines) {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			Record(rig,kind,procNum);
			Assert.AreEqual(0,rig.Rig.Fake.ListDraftBodies.Count,"Nothing is asked before the text is there.");
			Assert.IsNull(rig.Desk.Window.Options.Drafts,"No Summary and no Filled Template of it.");
			long jobNum=Transcribe(rig);
			Assert.AreEqual(kindOfJob,Job(rig,jobNum).Kind);
			Assert.AreEqual(1,rig.Rig.Fake.ListDraftBodies.Count);
			Assert.AreEqual(lines,Lines(place));
			Assert.IsTrue(rig.Desk.Window.IsClosed,"The window has nothing more to say.");
			Assert.AreEqual("Ready",Job(rig,jobNum).State,"The job waits until its lines are dealt with: they are in this computer's memory only.");
			DictationTarget dictationTarget=DictationTarget.FromJob(Job(rig,jobNum));
			Assert.AreEqual((kind,procNum),(dictationTarget.Kind,dictationTarget.ProcNum),"It opens as what it is from Dictations, on another computer too.");
			rig.Host.ExamsDone(new[] { jobNum });
			Assert.AreEqual("Accepted",Job(rig,jobNum).State);
			Assert.AreEqual(kindOfJob,Job(rig,jobNum).AcceptedDraftKind);
		}

		///<summary>The accept is kept with its draft's kind while the API is away.</summary>
		[TestMethod]
		public void TheAccept_NamesItsDraft_AlsoAfterTheApiWasAway() {
			using DictationRig rig=new DictationRig();
			foreach(string kind in new[] { "TreatmentPlan","CompleteProcedure","NextSteps","LabSlip","MedHistory" }) {
				long jobNum=rig.Fake.Add(DictationRig.UserNum,"Ready").JobNum;
				rig.MakeOutbox().QueueAccept(jobNum,kind);
				rig.MakeOutbox().SendAccepts(rig.Client);
				Assert.AreEqual(kind,rig.Fake.Get(jobNum).AcceptedDraftKind);
			}
		}

		[TestMethod]
		public void WhatIsSent_NamesNoPatient_AndNothingSaidIsLoggedOrWritten() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			rig.Rig.Fake.FuncDraft=(x,y) => new JsonObject { ["Items"]="Xaviera Recognisable",["Steps"]=5,["Flags"]="Xaviera Recognisable" };
			foreach(DictationPlaceKind kind in DictationListKinds.All.Where(DictationListKinds.IsDrafted)) {
				Record(rig,kind);
				Transcribe(rig);
			}
			Assert.AreEqual("",Lines(place),"A draft that is none gives no line.");
			string sent=string.Join("\n",rig.Rig.Fake.ListDraftBodies);
			Assert.IsFalse(sent.Contains("Recognisable") || sent.Contains("fourteen") || sent.Contains("\"PatNum\"") || sent.Contains("Jane"),"The API adds the transcript itself.");
			Assert.IsFalse(rig.Rig.ListLog.Any(x => x.Contains("Recognisable") || x.Contains("fourteen") || x.Contains("Jane")),string.Join("\n",rig.Rig.ListLog));
			Assert.IsFalse(Directory.GetFiles(rig.Rig.FolderTemp,"*",SearchOption.AllDirectories).Any(x => File.ReadAllText(x).Contains("fourteen")),"Never on the disk.");
		}

		///<summary>Made while the Chart shows somebody else, or another module: nothing of it goes there, and Add to List opens the right chart.</summary>
		[TestMethod]
		public void AnotherPatientMeanwhile_OrAnotherModule_TheLinesWaitInTheWindow() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			Record(rig,DictationPlaceKind.Treatment);
			place.PatNum=99;
			Transcribe(rig);
			Assert.IsFalse(rig.Desk.Window.IsClosed);
			Assert.AreEqual("",Lines(place));
			Assert.AreEqual(DictationListKinds.MadeForList,rig.Desk.Window.Options.ListDraft!.StatusText);
			Assert.AreEqual(DictationHost.TextObservationsNotOpened,rig.Desk.Window.Options.FuncAddLines(),"The Chart stayed with the other patient: their lines wait, for one.");
			Assert.AreEqual("",Lines(place));
			place.PatNum=DictationRig.PatNum;
			place.IsShown=false;
			rig.Desk.TitleBlocking="\"Edit Payment\"";
			Assert.AreEqual("Finish \"Edit Payment\" first.",rig.Desk.Window.Options.FuncAddLines());
			rig.Desk.TitleBlocking="";
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddLines());
			Assert.AreEqual("Plan Question",Lines(place));
			Assert.IsTrue(rig.Desk.Window.IsClosed);
			Assert.IsNull(rig.Host.GetRecorded(DictationRig.PatNum));
		}

		///<summary>What someone typed in the window is not closed away with it.</summary>
		[TestMethod]
		public void ACorrectedText_KeepsTheWindow() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			Record(rig,DictationPlaceKind.Treatment);
			rig.Desk.Window.HasCorrectedText=true;
			Transcribe(rig);
			Assert.IsFalse(rig.Desk.Window.IsClosed);
			Assert.AreEqual("",Lines(place));
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddLines());
			Assert.AreEqual("Plan Question",Lines(place));
		}

		[TestMethod]
		public void OpenedAgainFromDictations_TheDraftOnTheJobIsUsed_AndOnceOnly() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			Record(rig,DictationPlaceKind.NextSteps);
			Transcribe(rig);
			rig.Host.ShowMyDictations();
			Assert.AreEqual(1,rig.Desk.MyDictations!.FuncRows(0).Count,"It waits there too.");
			rig.Desk.MyDictations.ActionOpen(rig.Desk.MyDictations.FuncRows(0).Single());
			Assert.AreEqual("Task Question",Lines(place),"The same dictation twice is not in the list twice.");
			Assert.AreEqual(DictationListKinds.InListAlready,rig.Desk.Window.Options.FuncAddLines());
			place.Orders.Clear();
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddLines());
			Assert.AreEqual("Task Question",Lines(place));
			Assert.AreEqual(1,rig.Rig.Fake.ListDraftBodies.Count,"Asked for once.");
		}
		#endregion From the recording to the list

		#region Of which day, and what is on the chart of it
		///<summary>A recording begun before midnight is of that day, whenever it was sent, transcribed and opened; from Dictations it is counted from when it was sent.</summary>
		[TestMethod]
		public void TheDayItWasDictated_IsTheRecordings() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			DateTime dateBegun=rig.Rig.Clock.GetLocalNow().Date;
			Record(rig,DictationPlaceKind.Treatment);
			rig.Rig.Clock.Advance(TimeSpan.FromHours(30));
			long jobNum=Transcribe(rig);
			Assert.AreEqual(dateBegun,place.DateDictated);
			void OpenAgain() {
				place.Exam.Clear();
				rig.Host.ShowMyDictations();
				rig.Desk.MyDictations!.ActionOpen(rig.Desk.MyDictations.FuncRows(0).Single());
				if(!rig.Desk.Window.IsClosed) {
					rig.Desk.Window.Options.FuncAddLines();
				}
			}
			Job(rig,jobNum).DateTimeCreated=rig.Rig.Clock.GetUtcNow();
			OpenAgain();
			Assert.AreEqual(dateBegun,place.DateDictated,"The job says when it was recorded, though it was sent the day after.");
			Job(rig,jobNum).Place.Keys=null;
			Job(rig,jobNum).DateTimeCreated=new DateTimeOffset(DateTime.Today.AddDays(-3).AddSeconds(5));
			Job(rig,jobNum).AudioSeconds=60;
			OpenAgain();
			Assert.AreEqual(DateTime.Today.AddDays(-4),place.DateDictated,"One that does not say: a minute long, and sent five seconds after midnight.");
		}

		///<summary>The text of a dictation of yesterday is for yesterday's visit, not for the note of today's.</summary>
		[TestMethod]
		public void TheTextOfAnotherDay_GoesIntoThatVisitsNote() {
			using DictationHostRig rig=Make(areDraftsOn:false);
			_=new FakeObservationPlace(rig);
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Records.VisitNote=DictationHostRig.GroupNote(777);
			DateTime dateBegun=rig.Rig.Clock.GetLocalNow().Date;
			Record(rig,DictationPlaceKind.Treatment);
			rig.Rig.Clock.Advance(TimeSpan.FromHours(30));
			Transcribe(rig);
			string problem=rig.Desk.Window.Options.FuncAddToNote(SAID);
			StringAssert.Contains(problem,dateBegun.ToShortDateString());
			rig.Records.DictVisitNotes[dateBegun]=DictationHostRig.GroupNote(778);
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(SAID));
			Assert.AreEqual("note GroupNote 778",rig.Desk.ListOpened.Last());
		}

		///<summary>The program ended between the chart and the accept: after the next start its lines wait for a person, until the job is closed.</summary>
		[TestMethod]
		public void WhatIsOnTheChart_IsKnownAfterARestart() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			Record(rig,DictationPlaceKind.Treatment);
			long jobNum=Transcribe(rig);
			rig.Host.NoteOnChart(new[] { jobNum });
			Assert.IsFalse(rig.Rig.MakeOutbox(api:"other.example.com").GetOnChart().Contains(jobNum),"Another practice database's job of that number is another one.");
			rig.Host.Stop();
			Assert.IsFalse(rig.Host.IsOnChart(jobNum));
			rig.Host.Start();
			Assert.IsTrue(rig.Host.IsOnChart(jobNum));
			rig.Host.ShowMyDictations();
			rig.Desk.MyDictations!.ActionOpen(rig.Desk.MyDictations.FuncRows(0).Single());
			if(!rig.Desk.Window.IsClosed) {
				rig.Desk.Window.Options.FuncAddLines();
			}
			IChartLine chartLine=place.Exam.ListLines.First(x => x.KindText=="Plan");
			Assert.IsFalse(chartLine.IsTicked);
			Assert.IsTrue(chartLine.ListMarks.Any(x => x.StartsWith("Some of this dictation was added before",StringComparison.Ordinal)));
			Assert.IsFalse(Directory.GetFiles(rig.Rig.FolderOutbox).Any(x => File.ReadAllText(x).Contains("fourteen")));
			rig.Host.ExamsDone(new[] { jobNum });
			Assert.AreEqual("Accepted",Job(rig,jobNum).State);
			Assert.AreEqual(0,rig.Rig.MakeOutbox().GetOnChart().Count);
		}
		#endregion Of which day, and what is on the chart of it

		#region Without lines
		[TestMethod]
		public void WithDraftsOff_NothingIsAsked_AndTheTextGoesIntoTheVisitsNote() {
			using DictationHostRig rig=Make(areDraftsOn:false);
			FakeObservationPlace place=new FakeObservationPlace(rig);
			rig.Records.VisitNote=DictationHostRig.GroupNote(777);
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			Record(rig,DictationPlaceKind.Treatment);
			StringAssert.Contains(rig.Desk.Window.Options.Where,DictationListKinds.OnlyText,"Said before anything is spoken.");
			long jobNum=Transcribe(rig);
			Assert.AreEqual(0,rig.Rig.Fake.ListDraftBodies.Count,"Nothing leaves the practice.");
			Assert.AreEqual(DictationListKinds.DraftsOff,rig.Desk.Window.Options.ListDraft!.StatusText);
			Assert.IsFalse(rig.Desk.Window.Options.ListDraft.CanTryAgain);
			DictationRecorded dictationRecorded=rig.Host.GetRecorded(DictationRig.PatNum)!;
			Assert.IsTrue(dictationRecorded.IsProblem);
			Assert.AreEqual("No lines",ObservationView.Create(null,false,"",dictationRecorded).State);
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(SAID));
			Assert.AreEqual("note GroupNote 777",rig.Desk.ListOpened.Last());
			Assert.AreEqual(SAID,rig.Desk.PlaceOpened.Note);
			rig.Host.NoteSaved(rig.Desk.PlaceOpened.ListInserted);
			Assert.AreEqual("Accepted",Job(rig,jobNum).State);
			Assert.IsNull(Job(rig,jobNum).AcceptedDraftKind);
			Assert.AreEqual("",Lines(place));
		}

		[TestMethod]
		public void WithoutANoteOfTheVisit_TheTextStaysToBeCopied() {
			using DictationHostRig rig=Make(areDraftsOn:false);
			_=new FakeObservationPlace(rig);
			Record(rig,DictationPlaceKind.Treatment);
			long jobNum=Transcribe(rig);
			Assert.AreEqual(DictationListKinds.NoVisitNote,rig.Desk.Window.Options.FuncAddToNote(SAID));
			Assert.IsFalse(rig.Desk.Window.IsClosed);
			Assert.AreEqual("Ready",Job(rig,jobNum).State);
		}

		[TestMethod]
		public void ARefusal_SaysWhy_AndTryAgainAsksAgain() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			Record(rig,DictationPlaceKind.Treatment);
			rig.Rig.Fake.DraftRefusal=(503,"provider_unavailable");
			Transcribe(rig);
			DictationListDraft dictationListDraft=rig.Desk.Window.Options.ListDraft!;
			StringAssert.Contains(dictationListDraft.StatusText,"not answering");
			Assert.IsTrue(dictationListDraft.CanTryAgain);
			rig.Rig.Fake.DraftRefusal=(422,"context_too_large");
			dictationListDraft.TryAgain();
			Assert.AreEqual(DictationListKinds.ListsTooLong,dictationListDraft.StatusText);
			Assert.IsFalse(dictationListDraft.CanTryAgain);
			rig.Rig.Fake.DraftRefusal=(0,"");
			dictationListDraft.TryAgain();
			Assert.AreEqual("",Lines(place),"What cannot help is not asked again.");
		}

		[TestMethod]
		public void NothingInTheDraft_IsSaid_AndTheTextStays() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			rig.Rig.Fake.FuncDraft=(x,y) => new JsonObject { ["Items"]=new JsonArray(),["Note"]="Only a note.",["Questions"]=new JsonArray() };
			Record(rig,DictationPlaceKind.Treatment);
			Transcribe(rig);
			Assert.AreEqual(DictationListKinds.GetNothingFound(DictationPlaceKind.Treatment),rig.Desk.Window.Options.ListDraft!.StatusText);
			Assert.IsTrue(rig.Desk.Window.Options.ListDraft.CanTryAgain);
			Assert.AreEqual("",Lines(place));
			Assert.IsFalse(rig.Desk.Window.IsClosed);
		}

		///<summary>Closed, dictated again, thrown away or logged off while the draft is made: its answer is nowhere.</summary>
		[TestMethod]
		public void ALateDraft_IsDropped() {
			foreach(Action<DictationHostRig> action in new Action<DictationHostRig>[] { x => x.Desk.Window.CloseNow(),x => x.Desk.Window.Flow.ThrowAway(),x => x.Host.Stop(),
				x => x.Desk.Window.Options.ActionDictateAgain() })
			{
				using DictationHostRig rig=Make();
				FakeObservationPlace place=new FakeObservationPlace(rig);
				Record(rig,DictationPlaceKind.Treatment);
				rig.Rig.Fake.FuncDraft=(x,y) => {
					rig.Rig.QueueHeld.Clear();
					return Answer(x,y);
				};
				rig.Rig.IsHeld=true;
				rig.Rig.Fake.Transcribe(rig.Desk.Window.Flow.Job!.JobNum,SAID);
				rig.Rig.Clock.Advance(DictationJobFlow.PollStreamUp);
				rig.Desk.Window.Flow.Tick();
				while(rig.Desk.Window.Flow.State!=DictationFlowState.Ready && rig.Rig.QueueHeld.Count>0) {
					rig.Rig.QueueHeld.Dequeue()();
				}
				Assert.AreEqual(DictationDraftState.Making,rig.Desk.Window.Options.ListDraft!.State);
				List<Action> listDrafting=rig.Rig.QueueHeld.ToList();
				rig.Rig.IsHeld=false;
				action(rig);
				listDrafting.ForEach(x => x());
				Assert.AreEqual("",Lines(place));
			}
		}
		#endregion Without lines

		#region The worn microphone
		[TestMethod]
		public void TheWornTreatmentButton_OpensTheTab_Records_AndEnds() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			rig.Press(DictationHostRig.ButtonTreatment);
			Assert.AreEqual("observations "+DictationRig.PatNum,rig.Desk.ListOpened.Single());
			Assert.AreEqual((DictationPlaceKind.Treatment,0L),(rig.Desk.Window.Flow.Target.Kind,rig.Desk.Window.Flow.Target.ProcNum));
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			Assert.AreEqual("{worn}",rig.Rig.Recorder.DeviceId);
			DictationRecorded dictationRecorded=rig.Host.GetRecorded(DictationRig.PatNum)!;
			Assert.AreEqual("Recording Treatment",ObservationView.Create(null,false,"",dictationRecorded).State+" "+ObservationView.Create(null,false,"",dictationRecorded).Large);
			Assert.IsNull(rig.Host.GetRecorded(99),"Another patient's chart says nothing of it.");
			rig.Press(DictationHostRig.ButtonPause);
			Assert.IsTrue(rig.Desk.Window.Flow.IsPaused);
			rig.Press(DictationHostRig.ButtonPause);
			rig.Press(DictationHostRig.ButtonUndo);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State,"Undo has nothing to take back in a recording.");
			rig.Press(DictationHostRig.ButtonTreatment);
			Assert.AreEqual(DictationFlowState.Waiting,rig.Desk.Window.Flow.State);
			CollectionAssert.AreEqual(new[] { Tone.Started,Tone.Ended },rig.ListTones);
			Transcribe(rig);
			Assert.AreEqual("Plan Question",Lines(place));
			Assert.AreEqual(3L,place.ListProvNumsRead.Single(),"The wearer of the buttons is who spoke.");
		}

		[TestMethod]
		public void TheWornTreatmentButton_ThatCannotStart_SaysWhy() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			place.Problem=ObservationTexts.OtherProvider;
			rig.Press(DictationHostRig.ButtonTreatment);
			Assert.AreEqual(ObservationTexts.OtherProvider,place.NoticeShown);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			Assert.AreEqual(0,rig.Desk.ListWindows.Count);
			place.Problem="";
			place.PatNum=99;
			rig.Press(DictationHostRig.ButtonTreatment);
			Assert.AreEqual(DictationHost.TextObservationsNotOpened,rig.Desk.Window.Flow.StatusText);
			Assert.AreEqual(0,rig.Rig.ListRecorders.Count);
		}

		///<summary>Each mode's button ends the other's and starts its own.</summary>
		[TestMethod]
		public void TreatmentAndExam_EachEndsTheOther() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			rig.Press(DictationHostRig.ButtonTreatment);
			rig.Press(DictationHostRig.ButtonObservations);
			Assert.AreEqual(1,rig.Rig.Fake.ListJobs.Count,"The treatment is sent.");
			Assert.IsTrue(rig.Host.IsObserving);
			rig.Host.DictateList(DictationPlaceKind.Treatment,DictationRig.PatNum,0,null);
			Assert.AreEqual(DictationHost.TextObservationsUnderWay,rig.Desk.ListMessages.Last(),"One recorder at a time.");
			rig.Host.StopObservationsNow();
			rig.Host.DictateList(DictationPlaceKind.Treatment,DictationRig.PatNum,0,null);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			Assert.AreEqual(DictationTexts.FinishFirst,rig.Host.StartObservations(0));
			Assert.IsFalse(place.Session.IsOn);
		}
		#endregion The worn microphone

		#region A window that a dictation fills
		[TestMethod]
		public void DictatedInItsWindow_TheDraftFillsIt() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			FakeDraftPlace draftPlace=new FakeDraftPlace(DictationPlaceKind.LabCase);
			rig.Host.DictateInto(draftPlace);
			Assert.IsTrue(rig.Host.IsRecordingFor(draftPlace));
			Assert.IsNull(rig.Host.GetRecorded(DictationRig.PatNum),"It is not the Chart's.");
			Assert.IsFalse(rig.Host.CanClose(draftPlace,isSaving:false),"The window waits for a recording under way.");
			rig.Host.DictateInto(draftPlace);
			long jobNum=Transcribe(rig);
			Assert.AreEqual("LabSlip",Job(rig,jobNum).Kind);
			Assert.AreEqual(OrderKind.LabCase,draftPlace.Taken!.Orders!.Items.Single().Kind);
			Assert.AreEqual("",Lines(place));
			Assert.IsTrue(rig.Desk.Window.IsClosed);
			Assert.AreEqual("Ready",Job(rig,jobNum).State,"Until that window is saved.");
		}

		[TestMethod]
		public void ItsWindowClosedMeanwhile_ItWaitsInDictations_ForTheChartsList() {
			using DictationHostRig rig=Make();
			FakeObservationPlace place=new FakeObservationPlace(rig);
			FakeDraftPlace draftPlace=new FakeDraftPlace(DictationPlaceKind.LabCase);
			rig.Host.DictateInto(draftPlace);
			rig.Host.DictateInto(draftPlace);
			long jobNum=rig.Desk.Window.Flow.Job!.JobNum;
			draftPlace.IsClosed=true;
			rig.Host.PlaceClosed(draftPlace);
			Assert.IsTrue(rig.Desk.Window.IsClosed);
			rig.Rig.Fake.Transcribe(jobNum,SAID);
			rig.Host.ShowMyDictations();
			MyDictationRow myDictationRow=rig.Desk.MyDictations!.FuncRows(0).Single();
			rig.Desk.MyDictations.ActionOpen(myDictationRow);
			Assert.AreEqual("Lab case",Lines(place));
			Assert.IsNull(draftPlace.Taken);
		}

		[TestMethod]
		public void AsDictated_IntoItsWindow_WhenThereIsNoDraft() {
			using DictationHostRig rig=Make(areDraftsOn:false);
			FakeDraftPlace draftPlace=new FakeDraftPlace(DictationPlaceKind.MedHistory);
			rig.Host.DictateInto(draftPlace);
			rig.Host.DictateInto(draftPlace);
			Transcribe(rig);
			Assert.AreEqual("",rig.Desk.Window.Options.FuncAddToNote(SAID));
			Assert.AreEqual(SAID,draftPlace.Text);
		}
		#endregion A window that a dictation fills

		#region Places
		///<summary>A job's place is untrusted: only this build's own fields and kinds are taken, and a procedure's number only for a treatment.</summary>
		[TestMethod]
		public void Places_AreReadBack() {
			foreach(DictationPlaceKind kind in DictationListKinds.All) {
				SpeechPlace speechPlace=new DictationTarget(kind,12,345).ToPlace();
				SpeechJob speechJob=new SpeechJob { PatNum=12,Place=speechPlace,Kind=DictationListKinds.GetJobKind(kind,345) };
				Assert.AreEqual((kind,kind==DictationPlaceKind.Treatment ? 345L : 0L),(DictationTarget.FromJob(speechJob).Kind,DictationTarget.FromJob(speechJob).ProcNum));
				speechJob.Kind="Note";
				Assert.AreEqual(DictationPlaceKind.Unknown,DictationTarget.FromJob(speechJob).Kind,"A job of another kind is not one of its place.");
			}
			Assert.AreEqual(DictationPlaceKind.Unknown,DictationTarget.GetKind(new SpeechPlace { Window="ControlChart",Field="Prescription" },out _));
			Assert.AreEqual(DictationPlaceKind.Unknown,DictationTarget.GetKind(new SpeechPlace { Window="FormProcEdit",Field="Treatment" },out _));
		}

		[TestMethod]
		public void Places_AreNamed() {
			System.Globalization.CultureInfo cultureInfo=new System.Globalization.CultureInfo("en-US",false);
			string Where(DictationPlaceKind kind,string procCode="") {
				return DictationTexts.GetWhere(kind,procCode=="" ? "" : "14",procCode,new DateTime(2026,12,1),cultureInfo);
			}
			Assert.AreEqual("Treatment, for the chart",Where(DictationPlaceKind.Treatment));
			Assert.AreEqual("Treatment done, #14 Z201",Where(DictationPlaceKind.Treatment,"Z201"));
			Assert.AreEqual("Next Steps; Lab Case; Medical History",string.Join("; ",new[] { DictationPlaceKind.NextSteps,DictationPlaceKind.LabCase,DictationPlaceKind.MedHistory }.Select(x => Where(x))));
		}
		#endregion Places
	}
}

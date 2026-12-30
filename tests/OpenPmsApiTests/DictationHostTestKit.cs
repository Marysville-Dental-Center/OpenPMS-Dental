// SCRIBE-1c: what the tests of dictation's host and windows share: DictationHost with the dictation rig (the fake API, a dictation folder, an outbox, a
// clock, a recorder), and fakes for the main window, the note boxes, the database, the microphones and the worn buttons. No window is shown, no
// microphone opened, no keyboard listened to. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using Tone=OpenPmsDentalBusiness.Api.Speech.DictationTone;

namespace OpenPmsApi.Tests {
	///<summary>The Dictation window as the host drives it, without WPF.</summary>
	public sealed class FakeDictationWindow:IDictationWindow {
		public DictationWindowOptions Options { get; }
		public event Action? Ended;
		public bool HasCorrectedText { get; set; }
		public string CorrectedText { get; set; }="";
		public bool IsClosed { get; private set; }
		public int CountAsked { get; private set; }
		public int CountForward { get; private set; }
		public string NoticeShown { get; private set; }="";

		public DictationJobFlow Flow {
			get {
				return Options.Flow;
			}
		}

		public FakeDictationWindow(DictationWindowOptions dictationWindowOptions) {
			Options=dictationWindowOptions;
			Flow.Changed+=() => {//as the window: it goes when the flow closed
				if(Flow.State==DictationFlowState.Closed) {
					CloseNow();
				}
			};
		}

		public void AskOnClose() {
			CountAsked++;
		}

		public void BringForward() {
			CountForward++;
		}

		public void CloseNow() {
			if(IsClosed) {
				return;
			}
			IsClosed=true;
			Ended?.Invoke();
		}

		public void RefreshSpeaker() {
		}

		public void Notice(string text) {
			NoticeShown=text;
		}
	}

	///<summary>A note box that takes dictation.</summary>
	public sealed class FakeNotePlace:IDictationNotePlace {
		public Form? Window { get; set; }
		public DictationTarget? Target { get; set; }
		///<summary>Edit Procedure's, while its own note takes no text.</summary>
		public DictationProcedure? Procedure { get; set; }
		public string Note { get; private set; }="";
		public List<long> ListInserted { get; }=new List<long>();

		public FakeNotePlace(DictationTarget? dictationTarget) {
			Target=dictationTarget;
		}

		public DictationTarget? GetTarget() {
			return Target;
		}

		public DictationProcedure? GetProcedure() {
			return Target==null ? Procedure : null;
		}

		public Rectangle GetNoteBounds() {
			return new Rectangle(100,100,400,200);
		}

		public bool TryOpen(DictationTarget dictationTarget) {
			return Target?.ProcNum==dictationTarget.ProcNum;
		}

		public void Insert(long jobNum,string text) {
			ListInserted.Add(jobNum);
			Note+=text;
		}
	}

	public sealed class FakeDictationDesk:IDictationDesk {
		public long PatNumSelected { get; set; }=DictationRig.PatNum;
		public Form? FormBlocking { get; set; }
		public string TitleBlocking { get; set; }="";
		public List<FakeDictationWindow> ListWindows { get; }=new List<FakeDictationWindow>();
		public List<string> ListMessages { get; }=new List<string>();
		///<summary>"note GroupNote 345", "chart 12", in order.</summary>
		public List<string> ListOpened { get; }=new List<string>();
		public string Toolbar { get; private set; }="";
		///<summary>The note box of a note the host opens; null: its window does not open.</summary>
		public FakeNotePlace? PlaceOpened { get; set; }
		public MyDictationsUi? MyDictations { get; private set; }
		///<summary>What PrepareNote answers, and how often it was asked.</summary>
		public string ProblemNote { get; set; }="";
		public int CountPrepared { get; private set; }
		///<summary>Thrown when a Dictation window is opened, as Windows does when its owner is gone.</summary>
		public Exception? ExceptionOpening { get; set; }

		public FakeDictationWindow Window {
			get {
				return ListWindows.Last();
			}
		}

		public Form? GetBlockingWindow(out string title) {
			title=TitleBlocking;
			return FormBlocking;
		}

		public Form? FormActive { get; set; }

		public Form? GetActiveWindow() {
			return FormActive;
		}

		///<summary>The window the last note opened over.</summary>
		public Form? FormOwnerOfNote { get; private set; }

		public bool OpenNewNote(DictationProcedure dictationProcedure,Action<IDictationNotePlace> actionShown,Form? formOwner) {
			FormOwnerOfNote=formOwner;
			ListOpened.Add("new note for "+dictationProcedure.ProcNum);
			if(PlaceOpened==null) {
				return false;
			}
			PlaceOpened.Target=DictationHostRig.GroupNote(888);
			actionShown(PlaceOpened);
			return true;
		}

		public IDictationWindow OpenWindow(DictationWindowOptions dictationWindowOptions) {
			Assert.IsTrue(ListWindows.All(x => x.IsClosed),"One Dictation window at a time.");
			if(ExceptionOpening!=null) {
				throw ExceptionOpening;
			}
			ListWindows.Add(new FakeDictationWindow(dictationWindowOptions));
			return Window;
		}

		public void SetToolbar(string text) {
			Toolbar=text;
		}

		public void ShowMessage(string text) {
			ListMessages.Add(text);
		}

		public void OpenPatientChart(long patNum) {
			ListOpened.Add("chart "+patNum);
		}

		public string PrepareNote(DictationTarget dictationTarget) {
			CountPrepared++;
			return ProblemNote;
		}

		public bool OpenNote(DictationTarget dictationTarget,DictationOpenAs dictationOpenAs,Action<IDictationNotePlace> actionShown,Form? formOwner=null) {
			Assert.AreEqual("",ProblemNote,"A note's window never opens past a draft in its row.");
			FormOwnerOfNote=formOwner;
			ListOpened.Add("note "+dictationOpenAs+" "+dictationTarget.ProcNum);
			if(PlaceOpened==null) {
				return false;
			}
			PlaceOpened.Target=dictationTarget;
			actionShown(PlaceOpened);
			return true;
		}

		///<summary>The Perio Chart the host opens; null: it does not open.</summary>
		public IPerioVoicePlace? PerioOpened { get; set; }

		public IPerioVoicePlace? OpenPerioChart(long patNum) {
			ListOpened.Add("perio "+patNum);
			return PerioOpened;
		}

		///<summary>SCRIBE-2b: the Chart's Dictation tab the host opens; null: it does not open.</summary>
		public IObservationPlace? ObservationsOpened { get; set; }

		public IObservationPlace? OpenObservations(long patNum) {
			ListOpened.Add("observations "+patNum);
			return ObservationsOpened;
		}

		///<summary>READS-CHART: how far the Chart is.</summary>
		public DictationChartState ChartState { get; set; }=DictationChartState.Shown;

		public DictationChartState GetChartState(long patNum) {
			return ChartState;
		}

		///<summary>SCRIBE-3: the auto note the user picks, null for none.</summary>
		public AutoNote? AutoNotePicked { get; set; }

		public AutoNote? PickTemplate(Form? formOwner) {
			return AutoNotePicked;
		}

		public void ShowMyDictations(MyDictationsUi myDictationsUi) {
			MyDictations=myDictationsUi;
		}

		public void RefreshMyDictations() {
		}

		public void CloseMyDictations() {
			MyDictations=null;
		}
	}

	public sealed class FakeDictationRecords:IDictationRecords {
		public DictationOpenAs OpenAs { get; set; }=DictationOpenAs.GroupNote;
		public DictationTarget? VisitNote { get; set; }
		///<summary>The notes of other days' visits.</summary>
		public Dictionary<DateTime,DictationTarget> DictVisitNotes { get; }=new Dictionary<DateTime,DictationTarget>();

		public DictationTarget? GetVisitNoteOf(long patNum,DateTime date) {
			return DictVisitNotes.GetValueOrDefault(date.Date);
		}
		public long ProvNumOfPatient { get; set; }=4;

		public string GetPatientName(long patNum) {
			return patNum==0 ? "" : "Jane Sample";
		}

		public string GetWhere(DictationTarget dictationTarget,bool isShort) {
			return dictationTarget.Kind==DictationPlaceKind.Unknown ? "Dictation" : isShort ? "Group note, 12/21" : "Group note, 12/21/2026";
		}

		public long GetProvNum(DictationTarget dictationTarget) {
			return ProvNumOfPatient;
		}

		public List<KeyValuePair<long,string>> GetSpeakers() {
			return new List<KeyValuePair<long,string>> { new KeyValuePair<long,string>(3,"Alex Example, DDS"),new KeyValuePair<long,string>(4,"Robin Specimen, DMD") };
		}

		public string GetProviderName(long provNum) {
			return GetSpeakers().FirstOrDefault(x => x.Key==provNum).Value??"";
		}

		public DictationOpenAs GetOpenAs(DictationTarget dictationTarget) {
			return dictationTarget.Kind==DictationPlaceKind.Unknown ? DictationOpenAs.ChartAndCopyText : DictationListKinds.IsDrafted(dictationTarget.Kind) ? DictationOpenAs.ExamList : OpenAs;
		}

		public DictationTarget? GetVisitNote(long patNum) {
			return VisitNote;
		}

		public DictationNoteChoice NoteOfProcedure { get; set; }=DictationNoteChoice.Refused("not asked for");
		public int CountNoteOfProcedure { get; private set; }

		public DictationNoteChoice GetNoteOfProcedure(long patNum,long procNum,long aptNum=0) {
			CountNoteOfProcedure++;
			return NoteOfProcedure;
		}
	}

	public sealed class FakeWornButtons:IDictationButtonSource {
		public event Action<DictationButtonPress>? Pressed;
		public IReadOnlyCollection<string>? DeviceKeys { get; private set; }=Array.Empty<string>();
		public bool IsDisposed { get; private set; }

		public void SetDevices(IReadOnlyCollection<string>? deviceKeys) {
			DeviceKeys=deviceKeys;
		}

		///<summary>A press, heard only of a device asked for.</summary>
		public void Press(string deviceKey,string button) {
			if(DeviceKeys==null || DeviceKeys.Contains(deviceKey)) {
				Pressed?.Invoke(new DictationButtonPress { DeviceKey=deviceKey,Button=button });
			}
		}

		public void Dispose() {
			IsDisposed=true;
		}
	}

	///<summary>DictationHost over the dictation rig.</summary>
	public sealed class DictationHostRig:IDisposable {
		public const string KeyButtons="bt:buttons-of-provider-3";
		public const string KeyMicrophone="bt:microphone-of-provider-3";
		public const string ButtonNote="Key.F13";
		public const string ButtonPause="Key.F14";
		public const string ButtonPerio="Key.F15";
		public const string ButtonUndo="Key.F16";
		public const string ButtonObservations="Key.F17";
		public const string ButtonTreatment="Key.F18";
		private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _queueWindow=new System.Collections.Concurrent.ConcurrentQueue<Action>();
		private readonly int _threadId=Environment.CurrentManagedThreadId;
		public DictationRig Rig { get; }=new DictationRig();
		public FakeDictationDesk Desk { get; }=new FakeDictationDesk();
		public FakeDictationRecords Records { get; }=new FakeDictationRecords();
		public FakeWornButtons Buttons { get; }=new FakeWornButtons();
		public List<Tone> ListTones { get; }=new List<Tone>();
		public DictationComputerSettings Computer { get; }=new DictationComputerSettings();
		public bool IsHoldToTalk { get; set; }
		///<summary>SCRIBE-3: what the user sees first, and the auto notes chosen, as they are saved.</summary>
		public DictationDraftChoice DraftChoice { get; set; }=new DictationDraftChoice();
		public List<long> ListTemplatesSaved { get; }=new List<long>();
		public SpeechSetup Setup { get; set; }
		public List<DictationMicrophone> ListMicrophones { get; }=new List<DictationMicrophone> {
			new DictationMicrophone { DeviceId="{desk}",DeviceKey="usb:desk",Name="Desk microphone",IsDefault=true } };
		public DictationHost Host { get; }
		///<summary>SCRIBE-5b: the last recorder a Perio Chart opened.</summary>
		public FakePerioRecorder? LiveRecorder { get; private set; }
		///<summary>How often the user was said to use the program, by speaking or a worn button.</summary>
		public int CountActivity { get; private set; }
		public long UserNum { get; set; }=DictationRig.UserNum;
		///<summary>As ApiConnection's: the sign-in under way; EndSignIn ends it, and opens another user's session for the next.</summary>
		private long _generationSignIn;
		private ApiSession _apiSessionNow;

		///<summary>Logs off; userNumNext signs in next (Host.Start).</summary>
		public void EndSignIn(long userNumNext) {
			Host.Stop();
			_generationSignIn++;
			UserNum=userNumNext;
			_apiSessionNow=ApiSession.Open(Rig.Transport,TimeProvider.System,userNumNext,ApiAuthMethod.Password,"WS-EXAMPLE");
		}

		private Func<ApiSession> GetSignInSession() {
			long generationSignIn=_generationSignIn;
			return () => generationSignIn==_generationSignIn ? _apiSessionNow
				: throw new ApiException(ApiOperations.CreateAuthSession.OperationId,0,"signed_out","","The sign-in ended.");
		}

		public int CountTermsRead { get; private set; }

		public DictationHostRig(IDictationDesk? dictationDesk=null,IDictationRecords? dictationRecords=null) {
			Setup=SpeechSetup.ForTests(Rig.MakeFolder());
			_apiSessionNow=Rig.Session;
			Host=new DictationHost(new DictationHostParts(GetSignInSession,dictationRecords??Records,new Microphones(this),Buttons,Rig.MakeRecorder,(funcSession,x) => {
				Assert.IsTrue(Rig.IsInBackground,"The setup is read off the UI thread.");
				return Setup;
			},() => Rig.MakeOutbox(UserNum)) {
				FuncUser=() => (UserNum,3),
				ActionActivity=() => {
					Assert.IsFalse(Rig.IsInBackground,"Told on the UI thread.");
					CountActivity++;
				},
				FuncReadComputer=() => Computer,
				FuncReadHoldToTalk=x => {
					Assert.IsTrue(Rig.IsInBackground,"The database is asked off the UI thread.");
					return IsHoldToTalk;
				},
				FuncReadTerms=(funcSession,hasPracticeTerms) => {
					Assert.IsTrue(Rig.IsInBackground,"The database or the API is asked off the UI thread.");
					CountTermsRead++;
					return new List<string> { "PFM" };
				},
				FuncReadPrompt=(provNum,listTerms) => {
					Assert.AreEqual("PFM",string.Join(",",listTerms));
					return Rig.Prompt;
				},
				FuncReadDraftChoice=x => {
					Assert.IsTrue(Rig.IsInBackground,"The database is asked off the UI thread.");
					return DraftChoice;
				},
				ActionSaveTemplate=(userNum,autoNoteNum) => {
					Assert.IsTrue(Rig.IsInBackground,"The database is asked off the UI thread.");
					ListTemplatesSaved.Add(autoNoteNum);
				},
				FuncReadAutoNote=x => AutoNotes.GetWhere(y => y.AutoNoteNum==x).FirstOrDefault(),
				FuncReadProcedures=x => new List<Procedure>(),
				FuncListRequest=GetListRequest,
				FuncLiveRecorder=() => LiveRecorder=new FakePerioRecorder(),ActionSay=(x,actionDone) => actionDone(),
				Events=Rig.Events,ActionTone=ListTones.Add,TimeProvider=Rig.Clock,ActionBackground=Rig.InBackground,ActionInvoke=OnUi,ActionLog=Rig.ListLog.Add,
			},dictationDesk??Desk);
		}

		///<summary>SCRIBE-4b, SCRIBE-6: the lists of a practice with one crown code and one provider.</summary>
		private DictationDraftRequest GetListRequest(DictationTarget dictationTarget) {
			Assert.IsTrue(Rig.IsInBackground,"The practice's lists are read off the UI thread.");
			OpenPmsDentalBusiness.Speech.Charting.PracticeCodes practiceCodes=new OpenPmsDentalBusiness.Speech.Charting.PracticeCodes();
			practiceCodes.ListProcedureCodes.Add(new ProcedureCode { CodeNum=201,ProcCode="Z201",TreatArea=TreatmentArea.Tooth });
			TreatmentDraftLists treatmentDraftLists=TreatmentDraftLists.Create(practiceCodes,Array.Empty<Def>(),Array.Empty<Def>(),"",ToothNumberingNomenclature.Universal);
			return dictationTarget.Kind==DictationPlaceKind.Treatment ? DictationDraftRequest.ForTreatment(treatmentDraftLists,dictationTarget.ProcNum>0)
				: DictationDraftRequest.ForOrders(DictationListKinds.GetJobKind(dictationTarget.Kind,0),ToothNumberingNomenclature.Universal,treatmentDraftLists,
					new[] { new Provider { ProvNum=3,Abbr="AEX" } });
		}

		///<summary>What a live phrase's own threads give waits for the test's (Pump), as for a window's; all else is done at once.</summary>
		private void OnUi(Action action) {
			if(Environment.CurrentManagedThreadId==_threadId) {
				Rig.OnUi(action);
			}
			else {
				_queueWindow.Enqueue(action);
			}
		}

		///<summary>Does what waits for the test's thread.</summary>
		public void Pump() {
			while(_queueWindow.TryDequeue(out Action? action)) {
				Rig.OnUi(action);
			}
		}

		///<summary>Provider 3 wears a microphone, connected here, and buttons: Note, Pause and Perio.</summary>
		public void WearDevices(bool isMicrophoneConnected=true) {
			Rig.Fake.ListDevices.Add(new SpeechDevice { DeviceKey=KeyMicrophone,Name="Worn microphone",Kind=DictationDevices.KindMicrophone,ProvNum=3 });
			SpeechDevice speechDevice=new SpeechDevice { DeviceKey=KeyButtons,Name="Worn buttons",Kind=DictationDevices.KindButtons,ProvNum=3 };
			speechDevice.Buttons.Add(new SpeechDeviceButton { Button=ButtonNote,Action=SpeechButtonActions.Note });
			speechDevice.Buttons.Add(new SpeechDeviceButton { Button=ButtonPause,Action=SpeechButtonActions.Pause });
			speechDevice.Buttons.Add(new SpeechDeviceButton { Button=ButtonPerio,Action=SpeechButtonActions.Perio });
			speechDevice.Buttons.Add(new SpeechDeviceButton { Button=ButtonUndo,Action=SpeechButtonActions.Undo });
			speechDevice.Buttons.Add(new SpeechDeviceButton { Button=ButtonObservations,Action=SpeechButtonActions.Observations });
			speechDevice.Buttons.Add(new SpeechDeviceButton { Button=ButtonTreatment,Action=SpeechButtonActions.Treatment });
			Rig.Fake.ListDevices.Add(speechDevice);
			if(isMicrophoneConnected) {
				ListMicrophones.Add(new DictationMicrophone { DeviceId="{worn}",DeviceKey=KeyMicrophone,Name="Worn microphone" });
			}
		}

		public void Press(string button) {
			Buttons.Press(KeyButtons,button);
		}

		///<summary>The dictation in the window is transcribed as text.</summary>
		public long Transcribe(string text) {
			long jobNum=Desk.Window.Flow.Job!.JobNum;
			Rig.Fake.Transcribe(jobNum,text);
			Desk.Window.Flow.OnJobChangedForTests(Rig,jobNum);
			return jobNum;
		}

		public static DictationTarget GroupNote(long procNum=DictationRig.ProcNum) {
			return new DictationTarget(DictationPlaceKind.GroupNote,DictationRig.PatNum,procNum);
		}

		private sealed class Microphones:IDictationMicrophones {
			private readonly DictationHostRig _dictationHostRig;

			public Microphones(DictationHostRig dictationHostRig) {
				_dictationHostRig=dictationHostRig;
			}

			public List<DictationMicrophone> GetMicrophones() {
				Assert.IsTrue(_dictationHostRig.Rig.IsInBackground,"The microphones are listed off the UI thread.");
				return _dictationHostRig.ListMicrophones;
			}
		}

		public void Dispose() {
			Host.Dispose();
			Rig.Dispose();

		}
	}

	public static class DictationHostRigExtensions {
		///<summary>The flow hears of its job by the clock: the rig's one event source is the host's and the flow's in turn, so no event is relied on.
		///</summary>
		public static void OnJobChangedForTests(this DictationJobFlow dictationJobFlow,DictationRig dictationRig,long jobNum) {
			dictationRig.Clock.Advance(DictationJobFlow.PollStreamUp);
			dictationJobFlow.Tick();
			Assert.AreEqual(DictationFlowState.Ready,dictationJobFlow.State,"Job "+jobNum);
		}
	}
}

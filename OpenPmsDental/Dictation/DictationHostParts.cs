// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 4 and 9; port note SCRIBE-1c): what DictationHost works with, as seams: a note box that takes
// dictation, the main window, and the parts (the API, the database, the hardware, the threads). The program's own are in FormOpenDentalDictation.cs and
// DictationNoteBox.cs; the tests give fakes, so the host's rules run without a window, a microphone or a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDental {
	///<summary>A note box that takes dictation.</summary>
	public interface IDictationNotePlace {
		///<summary>The window the note box is in.</summary>
		Form? Window { get; }
		///<summary>Where its text goes now; null while the note cannot be typed in.</summary>
		DictationTarget? GetTarget();
		///<summary>While the note cannot be typed in: the window's procedure, whose visit's group note takes the text instead (Edit Procedure); null for
		///any other window, and while GetTarget gives one.</summary>
		DictationProcedure? GetProcedure();
		///<summary>The note box on the screen.</summary>
		Rectangle GetNoteBounds();
		///<summary>Whether the note box takes text for this note now; it is opened again when it was closed meanwhile and still can be. False for a box
		///that holds another note by now.</summary>
		bool TryOpen(DictationTarget dictationTarget);
		///<summary>Puts a dictation's text at the cursor, remembers the job until the note is saved, and gives the note the keyboard.</summary>
		void Insert(long jobNum,string text);
	}

	///<summary>SCRIBE-5b: a Perio Chart window with voice charting.</summary>
	public interface IPerioVoicePlace {
		Form Window { get; }
		long PatNum { get; }
		PerioVoiceSession Session { get; }
		///<summary>READS-CHART: the window is open and its exams are still coming; there is no Session yet. It is added to the host (AddPerio) once they are there.</summary>
		bool IsOpening => false;
		///<summary>What stands in the way of starting now, shown in the window with its choices (the exam selected is not today's): "" when nothing does.
		///canAddExam: the worn Perio button was pressed, so that no exam of today is no question while the user may add one (IsExamToAdd).</summary>
		string GetQuestion(bool canAddExam);
		///<summary>GetQuestion's "" waits for AddTodaysExam, once there is a microphone.</summary>
		bool IsExamToAdd { get; }
		///<summary>Adds today's exam as the window's Add does, and shows that; never a second one of today. Gives what still stands in the way, as
		///GetQuestion: the exam could not be added.</summary>
		string AddTodaysExam(out bool isAdded);
		///<summary>Shows why nothing started, or why a worn button did nothing.</summary>
		void Notice(string text);
	}

	///<summary>How it is known whose words the microphone hears.</summary>
	public enum DictationSpeaker {
		///<summary>The patient's appointment, or the patient, says who it would be.</summary>
		Guessed,
		///<summary>The microphone chosen is this provider's.</summary>
		OfMicrophone,
		///<summary>The button of this provider's worn microphone was pressed.</summary>
		Pressed
	}

	///<summary>SCRIBE-2b: the Chart module's Dictation tab, where an exam is dictated onto the tooth chart.</summary>
	public interface IObservationPlace {
		///<summary>The patient the Chart shows, 0 for none.</summary>
		long PatNum { get; }
		ObservationSession Session { get; }
		///<summary>Why this provider (0: not known yet) cannot dictate for the patient shown now, "" when they can.</summary>
		string GetStartProblem(long provNum);
		///<summary>Gives the session the exam of patient patNum, dictated by provNum as far as dictationSpeaker says. "", or why not.</summary>
		string PrepareStart(long patNum,long provNum,DictationSpeaker dictationSpeaker);
		///<summary>A recording's text, dictated on dateDictated, read into the list of the patient shown.</summary>
		void ReadTranscript(string text,long jobNum,long provNum,DateTime dateDictated);
		///<summary>The tab is what the Chart shows now, and the Chart is the module on the screen.</summary>
		bool IsShown { get; }
		///<summary>SCRIBE-4b, SCRIBE-6: a draft's lines, at the end of the list of the patient shown. "", or why not. provNum: who spoke, 0 when it does not matter.</summary>
		string AddDraft(DictationListResult dictationListResult,long provNum);
		///<summary>A log off that could not ask: the lines go, and this says which, for the same user when they are back; "" when there were none.</summary>
		string TakeNotAdded();
		///<summary>Shows why nothing started, or why a worn button did nothing.</summary>
		void Notice(string text);
	}

	///<summary>What the host needs of the main window.</summary>
	public interface IDictationDesk {
		///<summary>The patient selected, 0 for none.</summary>
		long PatNumSelected { get; }
		///<summary>The blocking window in front, null for none; title: its title, or words for a message that has none, "" when nothing blocks.</summary>
		Form? GetBlockingWindow(out string title);
		///<summary>The program's window that has the keyboard, null while another program has it.</summary>
		Form? GetActiveWindow();
		IDictationWindow OpenWindow(DictationWindowOptions dictationWindowOptions);
		///<summary>The toolbar's button: "Dictations (3)", or "" for none.</summary>
		void SetToolbar(string text);
		void ShowMessage(string text);
		void OpenPatientChart(long patNum);
		///<summary>Before a note's window opens: saves the note typed in its row of Progress Notes, with its questions, as every other way to that window
		///does. "" when dictationTarget's window may open now, else why not: the user went back to the row, or the note has a draft there the window would
		///not know of.</summary>
		string PrepareNote(DictationTarget dictationTarget);
		///<summary>Opens a note's window, blocking as always, over formOwner (null: the main window), and calls actionShown with its note box once it is on
		///the screen. False when it was not opened.</summary>
		bool OpenNote(DictationTarget dictationTarget,DictationOpenAs dictationOpenAs,Action<IDictationNotePlace> actionShown,Form? formOwner=null);
		///<summary>The same for a group note made now for the visit of dictationProcedure, as the Chart's Group Note menu item makes one: cancelled, the
		///note is gone again.</summary>
		bool OpenNewNote(DictationProcedure dictationProcedure,Action<IDictationNotePlace> actionShown,Form? formOwner);
		///<summary>SCRIBE-5b: the Perio Chart of the selected patient, opened as the Chart's Perio Chart button does, or brought forward when it is open. Null
		///when it did not open.</summary>
		IPerioVoicePlace? OpenPerioChart(long patNum);
		///<summary>SCRIBE-2b: the Chart of this patient, on its Dictation tab; null when it did not open, or another patient stayed because their lines wait.</summary>
		IObservationPlace? OpenObservations(long patNum);
		///<summary>READS-CHART: how far the Chart is that OpenPerioChart or OpenObservations went to.</summary>
		DictationChartState GetChartState(long patNum) {
			return DictationChartState.Shown;
		}
		///<summary>SCRIBE-3: the user picks one of the practice's auto notes to fill, in a blocking window over formOwner; null when they did not.</summary>
		AutoNote? PickTemplate(Form? formOwner);
		void ShowMyDictations(MyDictationsUi myDictationsUi);
		///<summary>The jobs were read again: My dictations, when it is open.</summary>
		void RefreshMyDictations();
		void CloseMyDictations();
	}

	///<summary>The main window, for the note windows to find the host by (DictationHost.Find).</summary>
	public interface IDictationHostWindow {
		DictationHost? DictationHost { get; }
	}

	///<summary>What the host works with.</summary>
	public sealed class DictationHostParts {
		///<summary>Asked at each sign-in: what gives that sign-in's API session, and refuses once it has ended (ApiConnection.GetSession with its
		///generation). Work still on its way at log off so never runs as the next user.</summary>
		public Func<Func<ApiSession>> FuncSignInSession { get; }
		public IDictationRecords Records { get; }
		public IDictationMicrophones Microphones { get; }
		public IDictationButtonSource ButtonSource { get; }
		public Func<IDictationRecorder> FuncRecorder { get; }
		///<summary>SCRIBE-5b: a recorder for live phrases, which writes no file.</summary>
		public Func<IDictationRecorder> FuncLiveRecorder { get; set; }=MicrophoneRecorder.CreateLive;
		///<summary>SCRIBE-5b: transcribes a live phrase with its prompt; null for the OpenPMS API's (SpeechClient.TranscribePhrase). For the galleries.</summary>
		public Func<SpokenPhrase,string,CancellationToken,PhraseAnswer>? FuncTranscribe { get; set; }
		///<summary>Says a text aloud, then calls the action, on any thread.</summary>
		public Action<string,Action> ActionSay { get; set; }=SpokenReadings.Say;
		///<summary>SpeechSetup.Read, with the sign-in's session and the last one known. In the background.</summary>
		public Func<Func<ApiSession>,SpeechSetup?,SpeechSetup> FuncReadSetup { get; }
		///<summary>The signed-in user's outbox, made at each sign-in.</summary>
		public Func<DictationOutbox> FuncOutbox { get; }
		///<summary>The signed-in user and the provider they are, 0 for none.</summary>
		public Func<(long userNum,long provNum)> FuncUser { get; set; }=() => (0,0);
		///<summary>This computer's microphone, key and tones. In the background.</summary>
		public Func<DictationComputerSettings> FuncReadComputer { get; set; }=() => new DictationComputerSettings();
		///<summary>Whether the user holds Dictate while they speak, instead of pressing it twice. In the background.</summary>
		public Func<long,bool> FuncReadHoldToTalk { get; set; }=x => false;
		///<summary>SCRIBE-3: what the user sees first of a text to check, and the auto note they filled last. In the background, as the five below.</summary>
		public Func<long,DictationDraftChoice> FuncReadDraftChoice { get; set; }=x => new DictationDraftChoice();
		///<summary>Keeps the auto note a user filled last (userNum, autoNoteNum).</summary>
		public Action<long,long> ActionSaveTemplate { get; set; }=(x,y) => { };
		public Func<ToothNumberingNomenclature> FuncToothNumbering { get; set; }=() => ToothNumberingNomenclature.Universal;
		///<summary>An auto note by its number, null when it is gone.</summary>
		public Func<long,AutoNote?> FuncReadAutoNote { get; set; }=x => null;
		///<summary>The procedures attached to the note dictated into; null when it has none to ask for.</summary>
		public Func<DictationTarget,List<Procedure>?> FuncReadProcedures { get; set; }=x => null;
		///<summary>SCRIBE-4b, SCRIBE-6: what the draft of lines is asked with: the practice's lists. In the background.</summary>
		public Func<DictationTarget,DictationDraftRequest> FuncListRequest { get; set; }=DictationDraftRequest.ForList;
		///<summary>Who may review for whom, with the sign-in's session. In the background.</summary>
		public Func<Func<ApiSession>,List<SpeechReviewAssistant>> FuncReadAssistants { get; set; }=x => new List<SpeechReviewAssistant>();
		///<summary>SpeechPrompt.ReadTerms, with the sign-in's session. In the background; kept for the sign-in.</summary>
		public Func<Func<ApiSession>,bool,List<string>> FuncReadTerms { get; set; }=(funcSession,hasPracticeTerms) => new List<string>();
		///<summary>SpeechPrompt.BuildForPractice of a provider, with these terms. In the background; kept for the sign-in.</summary>
		public Func<long,List<string>,string> FuncReadPrompt { get; set; }=(provNum,listTerms) => "";
		public IDictationEvents? Events { get; set; }
		///<summary>Calls the action, on the UI thread, when the practice's speech settings changed; null with no event stream.</summary>
		public Func<Action,IDisposable?> FuncSubscribeSettings { get; set; }=x => null;
		public Func<ICommSoundOutput?> FuncSoundOutput { get; set; }=() => null;
		public Action<DictationTone> ActionTone { get; set; }=x => { };
		///<summary>False on an idle computer: nothing is asked then, so the user's session can end (as the CRM's refresh).</summary>
		public Func<bool> FuncIsUserActive { get; set; }=() => true;
		///<summary>The user speaks a dictation, or a worn button's press was taken: they use the program, as with a key or the mouse. On the UI thread.
		///</summary>
		public Action ActionActivity { get; set; }=() => { };
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		///<summary>Runs a result on the UI thread, later (Control.BeginInvoke).</summary>
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;

		public DictationHostParts(Func<Func<ApiSession>> funcSignInSession,IDictationRecords dictationRecords,IDictationMicrophones dictationMicrophones,
			IDictationButtonSource dictationButtonSource,Func<IDictationRecorder> funcRecorder,Func<Func<ApiSession>,SpeechSetup?,SpeechSetup> funcReadSetup,
			Func<DictationOutbox> funcOutbox)
		{
			FuncSignInSession=funcSignInSession;
			Records=dictationRecords;
			Microphones=dictationMicrophones;
			ButtonSource=dictationButtonSource;
			FuncRecorder=funcRecorder;
			FuncReadSetup=funcReadSetup;
			FuncOutbox=funcOutbox;
		}
	}
}

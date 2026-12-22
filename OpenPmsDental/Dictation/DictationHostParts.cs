// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 4 and 9; port note SCRIBE-1c): what DictationHost works with, as seams: a note box that takes
// dictation, the main window, and the parts (the API, the database, the hardware, the threads). The program's own are in FormOpenDentalDictation.cs and
// DictationNoteBox.cs; the tests give fakes, so the host's rules run without a window, a microphone or a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	///<summary>A note box that takes dictation.</summary>
	public interface IDictationNotePlace {
		///<summary>The window the note box is in.</summary>
		Form? Window { get; }
		///<summary>Where its text goes now; null while the note cannot be typed in.</summary>
		DictationTarget? GetTarget();
		///<summary>The note box on the screen.</summary>
		Rectangle GetNoteBounds();
		///<summary>Whether the note box takes text for this note now; it is opened again when it was closed meanwhile and still can be. False for a box
		///that holds another note by now.</summary>
		bool TryOpen(DictationTarget dictationTarget);
		///<summary>Puts a dictation's text at the cursor, remembers the job until the note is saved, and gives the note the keyboard.</summary>
		void Insert(long jobNum,string text);
	}

	///<summary>What the host needs of the main window.</summary>
	public interface IDictationDesk {
		///<summary>The patient selected, 0 for none.</summary>
		long PatNumSelected { get; }
		///<summary>The blocking window in front, null for none; title: its title, or words for a message that has none, "" when nothing blocks.</summary>
		Form? GetBlockingWindow(out string title);
		IDictationWindow OpenWindow(DictationWindowOptions dictationWindowOptions);
		///<summary>The toolbar's button: "Dictations (3)", or "" for none.</summary>
		void SetToolbar(string text);
		void ShowMessage(string text);
		void OpenPatientChart(long patNum);
		///<summary>Opens a note's window, blocking as always, and calls actionShown with its note box once it is on the screen. False when it was not
		///opened.</summary>
		bool OpenNote(DictationTarget dictationTarget,DictationOpenAs dictationOpenAs,Action<IDictationNotePlace> actionShown);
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
		public SpeechClient Client { get; }
		public IDictationRecords Records { get; }
		public IDictationMicrophones Microphones { get; }
		public IDictationButtonSource ButtonSource { get; }
		public Func<IDictationRecorder> FuncRecorder { get; }
		///<summary>SpeechSetup.Read, with the last one known. In the background.</summary>
		public Func<SpeechSetup?,SpeechSetup> FuncReadSetup { get; }
		///<summary>The signed-in user's outbox, made at each sign-in.</summary>
		public Func<DictationOutbox> FuncOutbox { get; }
		///<summary>The signed-in user and the provider they are, 0 for none.</summary>
		public Func<(long userNum,long provNum)> FuncUser { get; set; }=() => (0,0);
		///<summary>This computer's microphone, key and tones. In the background.</summary>
		public Func<DictationComputerSettings> FuncReadComputer { get; set; }=() => new DictationComputerSettings();
		///<summary>Whether the user holds Dictate while they speak, instead of pressing it twice. In the background.</summary>
		public Func<long,bool> FuncReadHoldToTalk { get; set; }=x => false;
		///<summary>Who may review for whom. In the background.</summary>
		public Func<List<SpeechReviewAssistant>> FuncReadAssistants { get; set; }=() => new List<SpeechReviewAssistant>();
		///<summary>SpeechPrompt.ReadForPractice of a provider. In the background; kept for the sign-in.</summary>
		public Func<long,string> FuncReadPrompt { get; set; }=x => "";
		public IDictationEvents? Events { get; set; }
		///<summary>Calls the action, on the UI thread, when the practice's speech settings changed; null with no event stream.</summary>
		public Func<Action,IDisposable?> FuncSubscribeSettings { get; set; }=x => null;
		public Func<ICommSoundOutput?> FuncSoundOutput { get; set; }=() => null;
		public Action<DictationTone> ActionTone { get; set; }=x => { };
		///<summary>False on an idle computer: nothing is asked then, so the user's session can end (as the CRM's refresh).</summary>
		public Func<bool> FuncIsUserActive { get; set; }=() => true;
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		///<summary>Runs a result on the UI thread, later (Control.BeginInvoke).</summary>
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;

		public DictationHostParts(SpeechClient speechClient,IDictationRecords dictationRecords,IDictationMicrophones dictationMicrophones,
			IDictationButtonSource dictationButtonSource,Func<IDictationRecorder> funcRecorder,Func<SpeechSetup?,SpeechSetup> funcReadSetup,
			Func<DictationOutbox> funcOutbox)
		{
			Client=speechClient;
			Records=dictationRecords;
			Microphones=dictationMicrophones;
			ButtonSource=dictationButtonSource;
			FuncRecorder=funcRecorder;
			FuncReadSetup=funcReadSetup;
			FuncOutbox=funcOutbox;
		}
	}
}

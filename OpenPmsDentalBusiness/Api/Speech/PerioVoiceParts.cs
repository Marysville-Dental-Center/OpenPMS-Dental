// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3): what PerioVoiceSession works with and what it shows: the Perio Chart as voice charting uses it,
// the parts it is given (the microphone, the transcription, the threads, the clock), its states and the marks it leaves on the chart. No window here: the
// program's own are in OpenPmsDental (ContrPerio.Voice.cs, FormPerio.VoiceCharting.cs, DictationHost.Perio.cs), the tests give fakes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum PerioVoiceState {
		Off,
		Starting,
		Listening,
		///<summary>Asked for with Pause or by voice, or by itself after a while without entries.</summary>
		Paused,
		///<summary>"Repeat" is said aloud: the microphone is closed meanwhile, since it would hear the numbers.</summary>
		Speaking,
		///<summary>Stopped; what was said before is still being read.</summary>
		Finishing,
	}

	///<summary>What a button of the panel or of the worn microphone asks of the chart.</summary>
	public enum PerioVoiceButton { Undo,Back,Repeat,NextTooth }

	///<summary>The Perio Chart as voice charting uses it. Every member is called on the window's thread. A method that cannot do what it is asked gives false.
	///</summary>
	public interface IPerioVoiceChart:IPerioPath {
		///<summary>The exam selected (PerioExamNum), 0 for none.</summary>
		long ExamNum { get; }
		///<summary>Why nothing can be entered in the exam selected (PerioVoiceTexts.NoExam, ReadOnlyExam); "" when it can be.</summary>
		string ExamProblem { get; }
		///<summary>A window or message over the chart waits for the operator.</summary>
		bool IsCovered { get; }
		///<summary>Why these actions are not to be done with the chart as it is set (Ging Marg +, a reversed direction), "" when they are.</summary>
		string GetProblem(IReadOnlyList<PerioAction> listPerioActions);
		///<summary>Enters, clears, flags or skips, at the site the action names and nowhere else.</summary>
		bool Do(PerioAction perioAction);
		bool Select(PerioSite perioSite);
		void SetTriplets(bool isOn);
		///<summary>Adds an exam, as the window's own button does, with its questions; the window then calls PerioVoiceSession.ExamChanged.</summary>
		void CreateExam(bool isCopy);
	}

	public enum PerioVoiceMarkKind {
		///<summary>A number may have been missed: the readings may be one place off.</summary>
		Check,
		///<summary>The readings may have been the name of Tooth.</summary>
		MaybeTooth,
		///<summary>A reading over 9.</summary>
		High,
	}

	///<summary>Readings the operator is to look at, until they are changed, or said to be right.</summary>
	public sealed class PerioVoiceMark {
		public PerioVoiceMarkKind Kind { get; }
		public IReadOnlyList<PerioReadingAt> Readings { get; }
		public int Tooth { get; }

		public PerioVoiceMark(PerioVoiceMarkKind kind,IReadOnlyList<PerioReadingAt> listReadings,int tooth=0) {
			Kind=kind;
			Readings=listReadings;
			Tooth=tooth;
		}
	}

	public sealed class PerioVoiceOptions {
		public IPerioVoiceChart Chart { get; }
		///<summary>Makes a recorder that writes no file.</summary>
		public Func<IDictationRecorder> FuncRecorder { get; }
		///<summary>Transcribes one phrase with a prompt, waiting for it, on a background thread (SpeechClient.TranscribePhrase).</summary>
		public Func<SpokenPhrase,string,CancellationToken,PhraseAnswer> FuncTranscribe { get; }
		///<summary>The transcription computer's state, or null when the API does not tell; asked in the background before each start.</summary>
		public Func<SpeechTranscriber?> FuncReadTranscriber { get; set; }=() => null;
		public ToothNumberingNomenclature Numbering { get; set; }
		///<summary>Says a text aloud, then calls the action, on the window's thread, also when it could not be said.</summary>
		public Action<string,Action> ActionSpeak { get; set; }=(x,actionDone) => actionDone();
		///<summary>How long the tone at MicrophoneOpened plays; zero without one.</summary>
		public Func<TimeSpan> FuncToneTime { get; set; }=() => TimeSpan.Zero;
		///<summary>Asked at each start: after so long with nothing entered and no button it pauses itself, so that a microphone forgotten in the room is
		///closed; zero for never.</summary>
		public Func<TimeSpan> FuncIdleTime { get; set; }=() => TimeSpan.FromMinutes(DictationComputerSettings.DefaultPerioPauseMinutes);
		///<summary>The user speaks: they use the program, as with a key or the mouse. On the window's thread.</summary>
		public Action ActionActivity { get; set; }=() => { };
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		///<summary>Runs a result on the window's thread, later and in order (Control.BeginInvoke).</summary>
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;
		public PhraseCutterOptions Cutter { get; set; }=new PhraseCutterOptions();
		public PhraseQueueOptions Queue { get; set; }=new PhraseQueueOptions();

		public PerioVoiceOptions(IPerioVoiceChart perioVoiceChart,Func<IDictationRecorder> funcRecorder,
			Func<SpokenPhrase,string,CancellationToken,PhraseAnswer> funcTranscribe)
		{
			Chart=perioVoiceChart;
			FuncRecorder=funcRecorder;
			FuncTranscribe=funcTranscribe;
		}
	}
}

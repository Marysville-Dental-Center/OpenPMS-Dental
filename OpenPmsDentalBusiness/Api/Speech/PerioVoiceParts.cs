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
	///<summary>Of every window that charts by voice (LiveVoiceSession); named for the first one that did.</summary>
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

	public sealed class PerioVoiceOptions:LiveVoiceOptions {
		public IPerioVoiceChart Chart { get; }
		///<summary>Says a text aloud, then calls the action, on the window's thread, also when it could not be said.</summary>
		public Action<string,Action> ActionSpeak { get; set; }=(x,actionDone) => actionDone();

		public PerioVoiceOptions(IPerioVoiceChart perioVoiceChart,Func<IDictationRecorder> funcRecorder,
			Func<SpokenPhrase,string,CancellationToken,PhraseAnswer> funcTranscribe):base(funcRecorder,funcTranscribe)
		{
			Chart=perioVoiceChart;
		}
	}
}

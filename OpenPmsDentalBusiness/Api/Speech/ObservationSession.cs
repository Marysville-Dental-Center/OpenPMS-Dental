// SCRIBE-2b (docs/specs/scribe-structured-entry.md, sections 1 and 4; docs/port-notes/SCRIBE-2b.md): an exam called out live, without a window. LiveVoiceSession gives
// the texts of what was said, in their order; the conditions reader reads them into the pending list of the exam it was started for (DictatedExam). An exam is of one
// patient, and the session keeps to the one it was started with: what comes late for it can only come into its own list, and once it is stopped nothing comes at all.
// Nothing here writes to the database. What is said is patient data: it is in HeardLast and the list and nowhere else, never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	public sealed class ObservationOptions:LiveVoiceOptions {
		///<summary>After so long without a word, the last words of a phrase no longer wait for what may follow ("crown on fourteen, nineteen").</summary>
		public TimeSpan QuietToFinish { get; set; }=TimeSpan.FromSeconds(4);

		public ObservationOptions(Func<IDictationRecorder> funcRecorder,Func<SpokenPhrase,string,CancellationToken,PhraseAnswer> funcTranscribe):base(funcRecorder,funcTranscribe) {
		}
	}

	///<summary>The Chart module's voice charting. Every public member is used on the window's thread.</summary>
	public sealed class ObservationSession:LiveVoiceSession {
		private readonly ObservationOptions _options;
		private readonly string _prompt;
		private List<int> _listIdsLast=new List<int>();

		public ObservationSession(ObservationOptions observationOptions):base(observationOptions) {
			_options=observationOptions;
			_prompt=ObservationPrompt.Get(observationOptions.Numbering);
		}

		#region What the window shows
		///<summary>The exam it reads into: that of the last start.</summary>
		public DictatedExam? Exam { get; private set; }

		///<summary>The lines the last phrase added or changed, as they are now.</summary>
		public IReadOnlyList<ObservationItem> ItemsLast {
			get {
				return Exam==null ? new List<ObservationItem>() : Exam.Items.ListItems.Where(x => _listIdsLast.Contains(x.Id)).ToList();
			}
		}

		///<summary>The measurements the last phrase was, as their line of the note has them; "" for any other.</summary>
		public string NoteLast { get; private set; }="";

		///<summary>The last phrase, or button, took something back.</summary>
		public bool IsLastUndone { get; private set; }
		#endregion What the window shows

		///<summary>Whose exam the next start is for. Not while it is on: a microphone never goes over from one patient to another.</summary>
		public void SetExam(DictatedExam dictatedExam) {
			if(IsOn) {
				throw new InvalidOperationException("Voice charting is on.");
			}
			Exam=dictatedExam;
			ForgetLast();
		}

		///<summary>The lines are gone, or the exam is: nothing of it is shown as heard any more.</summary>
		public void ForgetLast() {
			_listIdsLast.Clear();
			NoteLast="";
			IsLastUndone=false;
			IsLastEntered=false;
			HeardLast="";
			NoticeText="";
			RaiseChanged();
		}

		///<summary>Undo, of the tab or of the worn microphone: it takes back the last phrase once that is read, as the word does.</summary>
		public void Undo() {
			if(Exam==null) {
				return;
			}
			if(State!=PerioVoiceState.Listening && State!=PerioVoiceState.Paused) {
				if(!IsOn) {
					Apply(Exam.Undo(),null);
					RaiseChanged();
				}
				return;
			}
			DoInOrder(() => Apply(Exam.Undo(),null));
		}

		#region LiveVoiceSession
		private protected override string Prompt {
			get {
				return _prompt;
			}
		}

		private protected override string TextFailed {
			get {
				return ObservationTexts.Failed;
			}
		}

		private protected override string PrepareStart() {
			ForgetLast();
			return Exam==null ? ObservationTexts.NoPatient : "";
		}

		private protected override void OnStarted() {
			Exam!.StartAnew();
		}

		private protected override void ReadPhrase(PhraseHeard phraseHeard,long end) {
			ExamAnswer examAnswer=Exam!.Read(phraseHeard);
			Apply(examAnswer,phraseHeard.Text??"");
			if(examAnswer.IsStop) {
				EndAsked();
			}
		}

		///<summary>words: null for a button, and for what is read once nothing followed.</summary>
		private void Apply(ExamAnswer examAnswer,string? words) {
			HeardLast=words??HeardLast;
			IsLastUndone=examAnswer.IsUndone;
			//Words that were not caught or not understood can make an earlier line doubtful. They are not that line: it is not shown as what was just heard.
			bool isOnlyDoubted=!examAnswer.IsAnyAdded && (examAnswer.IsLost || examAnswer.ListNotRead.Count>0);
			NoteLast=examAnswer.TextNote;
			bool isRead=(examAnswer.ListItems.Count>0 && !isOnlyDoubted) || NoteLast!="";
			_listIdsLast=isRead ? examAnswer.ListItems.Select(x => x.Id).ToList() : new List<int>();
			IsLastEntered=isRead;
			if(isRead || examAnswer.IsUndone || examAnswer.ListNotRead.Count>0) {
				NoteEntered();
			}
			NoticeText=isRead || examAnswer.IsUndone ? ""
				: examAnswer.IsLost ? ObservationTexts.NotCaughtOnce
				: examAnswer.ListNotRead.Count>0 ? ObservationTexts.GetNotRead(examAnswer.ListNotRead[examAnswer.ListNotRead.Count-1].Reason) : "";
			if(Exam!.Items.ListChangedAfterSaving.Count>0) {
				//"No, fifteen", or "undo", of a line that was added meanwhile: the chart is as it was, and that must be seen now.
				Exam.Items.ClearChangedAfterSaving();
				_listIdsLast.Clear();
				IsLastUndone=false;
				IsLastEntered=false;
				NoticeText=ObservationTexts.OnChartAlready;
				NoteEntered();
			}
		}

		private protected override void OnTick(TimeSpan timeSpanQuiet) {
			if(Exam!.WordsHeld!="" && timeSpanQuiet>=_options.QuietToFinish) {
				Apply(Exam.Finish(),null);
				RaiseChanged();
			}
		}

		private protected override void OnFinished() {
			FinishHeld();
		}

		private protected override void OnWordsLost() {
			Exam?.Lost();
		}

		private protected override void OnEnded() {
			FinishHeld();
		}

		///<summary>What waited is read as it stands, or given back as said: nothing that was heard disappears at the end.</summary>
		private void FinishHeld() {
			if(Exam!=null && Exam.WordsHeld!="") {
				Apply(Exam.Finish(),null);
			}
		}
		#endregion LiveVoiceSession
	}
}

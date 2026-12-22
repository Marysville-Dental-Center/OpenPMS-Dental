// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3; scribing.md, section 9): the review of a recorded visit's note, without a window. The
// note is asked for when the review is opened, and one the job already has is used again. Each section is ticked by the reviewer as it stands, or left out;
// changing a section takes its tick away, and one with a sentence not found in the conversation is never ticked with the others. Only when every section
// kept is ticked is there a text for the visit's group note, with its headings and who reviewed it. That text is all that leaves the review: no code, tooth,
// surface or number of the conversation goes anywhere as data.
// The window puts the text into the group note as a dictation's (DictationInsertion, DictationNoteInserts), and the job is accepted, which deletes the
// recording, by the note as it was saved and never here (DictationOutbox.QueueAccept with VisitNoteText.DraftKind).
// Every public member is called on the UI thread, and Changed comes on it. Nothing here logs a transcript or a note.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum VisitSectionState {
		///<summary>Not looked at yet, or changed since.</summary>
		Open,
		///<summary>Ticked by the reviewer as it stands.</summary>
		Confirmed,
		///<summary>Not in the note.</summary>
		LeftOut,
	}

	///<summary>A section under review.</summary>
	public sealed class VisitNoteSection {
		private readonly DictationDraftText _dictationDraftText;
		public VisitSectionKind Kind { get; }
		public VisitSectionState State { get; internal set; }

		internal VisitNoteSection(VisitSectionText visitSectionText) {
			Kind=visitSectionText.Kind;
			_dictationDraftText=visitSectionText.Text;
		}

		public string Heading {
			get {
				return VisitTexts.GetHeading(Kind);
			}
		}

		///<summary>With the reviewer's corrections.</summary>
		public string Text {
			get {
				return _dictationDraftText.Text;
			}
		}

		public string TextMade {
			get {
				return _dictationDraftText.TextMade;
			}
		}

		public bool IsCorrected {
			get {
				return Text!=TextMade;
			}
		}

		///<summary>Its text was taken out: it is in the note no more than one left out.</summary>
		public bool IsKept {
			get {
				return State!=VisitSectionState.LeftOut && Text.Trim()!="";
			}
		}

		///<summary>Its sentences, each with its words in the conversation and its mark.</summary>
		public IReadOnlyList<DictationDraftSpan> Sentences {
			get {
				return _dictationDraftText.Spans;
			}
		}

		///<summary>What to check, in the text's order; VisitTexts.GetWhyMarked says why.</summary>
		public List<DictationDraftSpan> GetMarked() {
			return _dictationDraftText.GetMarked();
		}

		///<summary>The sentence at a place of the text, null for none.</summary>
		public DictationDraftSpan? FindAt(int index) {
			return _dictationDraftText.FindAt(index);
		}

		internal void Edit(string text) {
			_dictationDraftText.Edit(text);
		}

		internal DictationDraftTextKept GetKept() {
			return _dictationDraftText.GetKept();
		}

		internal void Restore(DictationDraftTextKept dictationDraftTextKept) {
			_dictationDraftText.Restore(dictationDraftTextKept);
		}
	}

	///<summary>What goes into the visit's group note: words, and which job they are from. Immutable.</summary>
	public sealed class VisitNoteText {
		public long JobNum { get; }
		public string Text { get; }
		///<summary>What the accept says the note was made from (DictationOutbox.QueueAccept).</summary>
		public string DraftKind {
			get {
				return DictationDraftRequest.KindAmbientNote;
			}
		}

		internal VisitNoteText(long jobNum,string text) {
			JobNum=jobNum;
			Text=text;
		}
	}

	///<summary>The reviewer's changes with the marks of what they did not change, for the next window of the same recording when this one closes without its
	///user. In memory alone. The ticks are not kept: each section is looked at again.</summary>
	public sealed class VisitNoteKept {
		internal long JobNum;
		internal readonly Dictionary<VisitSectionKind,(string textMade,DictationDraftTextKept text,bool isLeftOut)> DictSections=
			new Dictionary<VisitSectionKind,(string textMade,DictationDraftTextKept text,bool isLeftOut)>();
	}

	public sealed class VisitNoteOptions {
		public SpeechClient Client { get; }
		///<summary>The practice's; in the background.</summary>
		public Func<ToothNumberingNomenclature> FuncToothNumbering { get; set; }=() => ToothNumberingNomenclature.Universal;
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;

		public VisitNoteOptions(SpeechClient speechClient) {
			Client=speechClient;
		}
	}

	///<summary>One review: make it with the recording's Ready job (SpeechClient.GetJob, or DictationJobFlow.Job once Ready), then Ask.</summary>
	public sealed class VisitNoteReview:IDisposable {
		private readonly SpeechJob _speechJob;
		private readonly VisitNoteOptions _options;
		private readonly VisitNoteKept? _visitNoteKept;
		private List<VisitNoteSection> _listSections=new List<VisitNoteSection>();
		private DictationDraftProblem? _dictationDraftProblem;
		///<summary>The request under way; an answer to another is dropped.</summary>
		private CancellationTokenSource? _cancellationTokenSource;
		private bool _isOver;

		public VisitNoteReview(SpeechJob speechJob,VisitNoteOptions visitNoteOptions,VisitNoteKept? visitNoteKept=null) {
			_speechJob=speechJob;
			_options=visitNoteOptions;
			_visitNoteKept=visitNoteKept?.JobNum==speechJob.JobNum ? visitNoteKept : null;
			Transcript=DictationInsertion.Clean(speechJob.Transcript).Trim();
		}

		///<summary>What is shown changed.</summary>
		public event Action? Changed;

		#region What the window shows
		///<summary>Whether a job of My dictations is a recorded visit's: it is reviewed here, not as a dictation.</summary>
		public static bool IsVisit(SpeechJob speechJob) {
			return speechJob.Kind==SpeechClient.KindAmbient;
		}

		public DictationDraftState State { get; private set; }

		///<summary>What was said, as it is shown beside the note: the sentences' quotes are places in it. It is never put into a note by itself.</summary>
		public string Transcript { get; }

		///<summary>The sections something was said for, in the note's order.</summary>
		public IReadOnlyList<VisitNoteSection> Sections {
			get {
				return _listSections;
			}
		}

		///<summary>What the draft asks, listed only: a question holds nothing up (owner, 2026-12-21).</summary>
		public IReadOnlyList<string> Questions { get; private set; }=Array.Empty<string>();

		public string StatusText {
			get {
				switch(State) {
					case DictationDraftState.Making:
						return VisitTexts.MakingNote;
					case DictationDraftState.Failed:
						return _dictationDraftProblem!.Text;
					case DictationDraftState.Made:
						return VisitTexts.ReadFirst;
				}
				return "";
			}
		}

		public bool CanTryAgain {
			get {
				return State==DictationDraftState.Failed && _dictationDraftProblem!.CanTryAgain && !_isOver;
			}
		}

		///<summary>Why Add to Note is not there, "" when it is.</summary>
		public string AddRefusal {
			get {
				if(State!=DictationDraftState.Made || _isOver) {
					return StatusText;
				}
				int countOpen=_listSections.Count(x => x.IsKept && x.State!=VisitSectionState.Confirmed);
				if(countOpen>0) {
					return VisitTexts.GetToConfirm(countOpen);
				}
				return _listSections.Any(x => x.IsKept) ? "" : VisitTexts.NothingInNote;
			}
		}

		public bool CanAdd {
			get {
				return !_isOver && AddRefusal=="";
			}
		}

		///<summary>Whether closing loses the reviewer's changes.</summary>
		public bool HasCorrections {
			get {
				return !_isOver && _listSections.Any(x => x.IsCorrected);
			}
		}
		#endregion What the window shows

		#region What the reviewer does
		///<summary>Ticks a section as it stands. "" when it is ticked; else what to ask first (sentences are still marked): with a yes to it, call it again
		///with areMarksChecked. A section with no text is left out, not ticked.</summary>
		public string Confirm(VisitSectionKind visitSectionKind,bool areMarksChecked=false) {
			VisitNoteSection? visitNoteSection=Find(visitSectionKind);
			if(visitNoteSection==null || visitNoteSection.Text.Trim()=="") {
				return "";
			}
			int countMarked=visitNoteSection.GetMarked().Count;
			if(countMarked>0 && !areMarksChecked) {
				return VisitTexts.GetAskOnConfirm(countMarked);
			}
			SetState(visitNoteSection,VisitSectionState.Confirmed);
			return "";
		}

		///<summary>Ticks every section kept that has nothing marked. One with a sentence not found in the conversation is only ticked for itself.</summary>
		public void ConfirmUnmarked() {
			foreach(VisitNoteSection visitNoteSection in _listSections.Where(x => !_isOver && x.IsKept && x.GetMarked().Count==0)) {
				visitNoteSection.State=VisitSectionState.Confirmed;
			}
			Changed?.Invoke();
		}

		///<summary>Takes a section's tick away, or puts one left out back.</summary>
		public void Reopen(VisitSectionKind visitSectionKind) {
			SetState(Find(visitSectionKind),VisitSectionState.Open);
		}

		public void LeaveOut(VisitSectionKind visitSectionKind) {
			SetState(Find(visitSectionKind),VisitSectionState.LeftOut);
		}

		///<summary>The reviewer typed: text is the section's whole text. Its tick was for the text before.</summary>
		public void SetText(VisitSectionKind visitSectionKind,string text) {
			VisitNoteSection? visitNoteSection=Find(visitSectionKind);
			if(visitNoteSection==null || visitNoteSection.Text==text) {
				return;
			}
			visitNoteSection.Edit(text);
			if(visitNoteSection.State==VisitSectionState.Confirmed) {
				SetState(visitNoteSection,VisitSectionState.Open);
			}
		}

		///<summary>Add to Note: the text for the visit's group note, null while AddRefusal says why not. userName: the reviewer's, the signed-in user. The
		///review is over; the job is accepted when the note is saved with the text in it.</summary>
		public VisitNoteText? Add(string userName) {
			if(!CanAdd) {
				return null;
			}
			VisitNoteText visitNoteText=new VisitNoteText(_speechJob.JobNum,GetText(userName));
			End();
			return visitNoteText;
		}

		///<summary>The same text, to copy where no note can be opened; "" while AddRefusal says why not. The review goes on and the job stays.</summary>
		public string GetText(string userName) {
			return CanAdd ? Compose(_listSections.Where(x => x.IsKept),userName) : "";
		}

		private static string Compose(IEnumerable<VisitNoteSection> listSections,string userName) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(VisitNoteSection visitNoteSection in listSections) {
				stringBuilder.Append(visitNoteSection.Heading).Append(":\r\n").Append(DictationInsertion.Clean(visitNoteSection.Text).Trim()).Append("\r\n");
			}
			string name=string.Join(" ",DictationInsertion.Clean(userName).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
			return stringBuilder.Append(VisitTexts.WrittenFrom).Append(name).ToString();
		}

		private VisitNoteSection? Find(VisitSectionKind visitSectionKind) {
			return _isOver ? null : _listSections.FirstOrDefault(x => x.Kind==visitSectionKind);
		}

		private void SetState(VisitNoteSection? visitNoteSection,VisitSectionState visitSectionState) {
			if(visitNoteSection==null || visitNoteSection.State==visitSectionState) {
				return;
			}
			visitNoteSection.State=visitSectionState;
			Changed?.Invoke();
		}

		///<summary>For the next window of this recording, when this one closes without its user.</summary>
		public VisitNoteKept GetKept() {
			VisitNoteKept visitNoteKept=new VisitNoteKept { JobNum=_speechJob.JobNum };
			foreach(VisitNoteSection visitNoteSection in _listSections) {
				visitNoteKept.DictSections[visitNoteSection.Kind]=(visitNoteSection.TextMade,visitNoteSection.GetKept(),visitNoteSection.State==VisitSectionState.LeftOut);
			}
			return visitNoteKept;
		}
		#endregion What the reviewer does

		#region Making the note
		///<summary>Asks for the note, or again after a failure (CanTryAgain).</summary>
		public void Ask() {
			if(_isOver || (State!=DictationDraftState.None && !CanTryAgain)) {
				return;
			}
			State=DictationDraftState.Making;
			_dictationDraftProblem=null;
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();//not disposed: the request may still look at it, and it holds nothing
			_cancellationTokenSource=cancellationTokenSource;
			_options.ActionBackground(() => {
				VisitDraft? visitDraft=Make(cancellationTokenSource.Token,out DictationDraftProblem? dictationDraftProblem);
				_options.ActionInvoke(() => {
					if(!ReferenceEquals(_cancellationTokenSource,cancellationTokenSource)) {
						return;//nobody waits for it any more
					}
					_cancellationTokenSource=null;
					_dictationDraftProblem=dictationDraftProblem;
					State=visitDraft==null ? DictationDraftState.Failed : DictationDraftState.Made;
					if(visitDraft!=null) {
						_listSections=visitDraft.Sections.Select(x => new VisitNoteSection(x)).ToList();
						Questions=visitDraft.Questions;
						PutKept();
					}
					Changed?.Invoke();
				});
			});
			Changed?.Invoke();
		}

		///<summary>The changes of an earlier window, where the note is still the one they were made in.</summary>
		private void PutKept() {
			foreach(VisitNoteSection visitNoteSection in _listSections) {
				if(_visitNoteKept==null || !_visitNoteKept.DictSections.TryGetValue(visitNoteSection.Kind,out (string textMade,DictationDraftTextKept text,bool isLeftOut) kept)
					|| kept.textMade!=visitNoteSection.TextMade)
				{
					continue;
				}
				visitNoteSection.Restore(kept.text);
				visitNoteSection.State=kept.isLeftOut ? VisitSectionState.LeftOut : VisitSectionState.Open;
			}
		}

		///<summary>In the background: the note the job already has, or a new one. Null with why there is none.</summary>
		private VisitDraft? Make(CancellationToken cancellationToken,out DictationDraftProblem? dictationDraftProblem) {
			dictationDraftProblem=null;
			try {
				string transcript=_speechJob.Transcript??"";
				SpeechDraft? speechDraftBefore=_speechJob.Drafts?.FirstOrDefault(x => x!=null && x.Kind==DictationDraftRequest.KindAmbientNote);
				if(speechDraftBefore!=null) {
					try {
						return VisitNoteReader.Read(speechDraftBefore,transcript);
					}
					catch(InvalidDataException ex) {
						Log("the note on the job was not used: "+ex.Message);
					}
				}
				DictationDraftRequest dictationDraftRequest=DictationDraftRequest.ForAmbientNote(_options.FuncToothNumbering());
				cancellationToken.ThrowIfCancellationRequested();
				return VisitNoteReader.Read(_options.Client.CreateDraft(_speechJob.JobNum,dictationDraftRequest,cancellationToken),transcript);
			}
			catch(OperationCanceledException) {
				dictationDraftProblem=new DictationDraftProblem(VisitTexts.NoteFailed,true);//dropped: nobody waits for it
			}
			catch(ApiException ex) {
				Log("no note: "+ex.ToLogLine());
				dictationDraftProblem=VisitTexts.GetNoteProblem(ex);
			}
			catch(InvalidDataException ex) {//its message says what is wrong, none of the note's words
				Log("a note was refused: "+ex.Message);
				dictationDraftProblem=new DictationDraftProblem(VisitTexts.NoteUnusable,true);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log("no note: "+ex.GetType().Name);//the type alone: a database's message can quote values
				dictationDraftProblem=new DictationDraftProblem(VisitTexts.NoteFailed,true);
			}
			return null;
		}

		private void Log(string text) {
			_options.ActionLog("Recorded visit (speech job "+_speechJob.JobNum.ToString(CultureInfo.InvariantCulture)+"): "+text);
		}

		///<summary>The recording was added to its note, thrown away or closed on another computer: nothing can be added from here any more.</summary>
		public void End() {
			_isOver=true;
			_cancellationTokenSource?.Cancel();
			_cancellationTokenSource=null;
			Changed?.Invoke();
		}

		///<summary>The window closes: the request under way is dropped. The note stays on its job.</summary>
		public void Dispose() {
			if(!_isOver) {
				End();
			}
		}
		#endregion Making the note
	}
}

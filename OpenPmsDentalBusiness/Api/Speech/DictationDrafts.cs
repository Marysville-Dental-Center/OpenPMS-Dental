// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5; docs/port-notes/SCRIBE-3.md): what the Dictation window shows of a text to check when the
// practice has drafts on, without a window: As Dictated, Summary or Filled Template. A draft is asked for when it is first shown: one the user chose to see
// first (Show first) as soon as the text is there. One the job already has is used again. While it is made, and when it fails, the dictated text is there
// to be used. Each of the three keeps the user's corrections while another is shown. An answer that comes after the template was changed, the dictation closed or Dictate Again is dropped. The program
// never calls the language model's provider: the practice's API does (createSpeechDraft). Every public member is called on the UI thread, and Changed
// comes on it. Nothing here logs a transcript or a draft.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum DictationView {
		AsDictated,
		Summary,
		FilledTemplate,
	}

	public enum DictationDraftState {
		///<summary>Not asked for yet; always of As Dictated.</summary>
		None,
		///<summary>Filled Template with no auto note chosen.</summary>
		ChooseTemplate,
		Making,
		Made,
		Failed,
	}

	///<summary>What a user sees first, and the auto note they filled last. Immutable.</summary>
	public sealed class DictationDraftChoice {
		public DictationView View { get; }
		///<summary>0 for none, and for one that is no longer there.</summary>
		public long AutoNoteNum { get; }
		public string AutoNoteName { get; }

		public DictationDraftChoice(DictationView dictationView=DictationView.AsDictated,long autoNoteNum=0,string autoNoteName="") {
			View=dictationView;
			AutoNoteNum=autoNoteNum;
			AutoNoteName=autoNoteName;
		}
	}

	///<summary>What a window that closes without its user leaves of the drafts: the view, the template and the texts they corrected with their marks (null:
	///not). In memory alone; the drafts themselves are on the job.</summary>
	public sealed class DictationDraftsKept {
		public DictationDraftChoice Choice { get; }
		public DictationDraftTextKept? TextSummary { get; }
		public DictationDraftTextKept? TextTemplate { get; }

		public DictationDraftsKept(DictationDraftChoice dictationDraftChoice,DictationDraftTextKept? textSummary,DictationDraftTextKept? textTemplate) {
			Choice=dictationDraftChoice;
			TextSummary=textSummary;
			TextTemplate=textTemplate;
		}
	}

	///<summary>A line of what to check: a marked sentence or blank, or a question (Span null).</summary>
	public sealed class DictationCheck {
		public string What { get; }
		public string Why { get; }
		public DictationDraftSpan? Span { get; }

		public DictationCheck(string what,string why,DictationDraftSpan? dictationDraftSpan) {
			What=what;
			Why=why;
			Span=dictationDraftSpan;
		}
	}

	public sealed class DictationDraftOptions {
		public SpeechClient Client { get; }
		public DictationDraftChoice Choice { get; set; }=new DictationDraftChoice();
		///<summary>The API fills a template from any dictated note, and answers by place (Feature TemplateAnswers).</summary>
		public bool HasTemplateAnswers { get; set; }
		///<summary>What is taken out before sending is named by its kind (Feature PlaceholderKinds).</summary>
		public bool HasPlaceholderKinds { get; set; }
		///<summary>The practice's; in the background, as the three below.</summary>
		public Func<ToothNumberingNomenclature> FuncToothNumbering { get; set; }=() => ToothNumberingNomenclature.Universal;
		///<summary>An auto note by its number, null when it is gone.</summary>
		public Func<long,AutoNote?> FuncReadAutoNote { get; set; }=x => null;
		///<summary>The procedures attached to the note dictated into, null for a note that is not a procedure's.</summary>
		public Func<List<Procedure>?> FuncReadProcedures { get; set; }=() => null;
		///<summary>What an earlier window of this dictation left, once; on the UI thread.</summary>
		public Func<DictationDraftsKept?> FuncTakeKept { get; set; }=() => null;
		///<summary>The user chose this auto note: it is the one offered next time.</summary>
		public Action<long,string> ActionTemplateChosen { get; set; }=(x,y) => { };
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;

		public DictationDraftOptions(SpeechClient speechClient) {
			Client=speechClient;
		}
	}

	///<summary>The three texts of one Dictation window.</summary>
	public sealed class DictationDrafts {
		private readonly DictationJobFlow _dictationJobFlow;
		private readonly DictationDraftOptions _options;
		private readonly Slot _slotSummary=new Slot(DictationView.Summary);
		private readonly Slot _slotTemplate=new Slot(DictationView.FilledTemplate);
		private long _jobNum;
		private string _textDictatedMade="";
		private string _textDictated="";

		///<summary>One draft, being made or made.</summary>
		private sealed class Slot {
			public readonly DictationView View;
			public DictationDraftState State;
			public DictationDraftText? Draft;
			public DictationDraftProblem? Problem;
			///<summary>The user's text of an earlier window with its marks, put over the draft once it is there.</summary>
			public DictationDraftTextKept? TextKept;
			///<summary>The question about its marks was asked.</summary>
			public bool IsAsked;
			///<summary>The request under way; an answer to another is dropped.</summary>
			public CancellationTokenSource? CancellationTokenSource;

			public Slot(DictationView dictationView) {
				View=dictationView;
			}

			public void Clear() {
				Cancel();
				State=DictationDraftState.None;
				Draft=null;
				Problem=null;
				TextKept=null;
				IsAsked=false;
			}

			public void Cancel() {
				CancellationTokenSource?.Cancel();//not disposed: the request may still look at it, and it holds nothing
				CancellationTokenSource=null;
				if(State==DictationDraftState.Making) {
					State=DictationDraftState.None;
				}
			}
		}

		///<summary>Make it before the window: it hears of the flow's changes first.</summary>
		public DictationDrafts(DictationJobFlow dictationJobFlow,DictationDraftOptions dictationDraftOptions) {
			_dictationJobFlow=dictationJobFlow;
			_options=dictationDraftOptions;
			Choice=dictationDraftOptions.Choice;
			dictationJobFlow.Changed+=FollowFlow;
		}

		///<summary>What is shown, or its text, changed otherwise than by SetText.</summary>
		public event Action? Changed;

		#region What the window shows
		///<summary>The view shown first and the auto note chosen.</summary>
		public DictationDraftChoice Choice { get; private set; }
		public DictationView View { get; private set; }

		private Slot? SlotShown {
			get {
				return View==DictationView.Summary ? _slotSummary : View==DictationView.FilledTemplate ? _slotTemplate : null;
			}
		}

		public DictationDraftState State {
			get {
				return SlotShown?.State??DictationDraftState.None;
			}
		}

		///<summary>A draft is shown; else the dictated text is, whatever View says.</summary>
		public bool IsDraftShown {
			get {
				return State==DictationDraftState.Made;
			}
		}

		///<summary>The line over the text, "" as dictated.</summary>
		public string StatusText {
			get {
				switch(State) {
					case DictationDraftState.ChooseTemplate:
						return DictationDraftTexts.ChooseTemplate;
					case DictationDraftState.Making:
						return View==DictationView.Summary ? DictationDraftTexts.MakingSummary : DictationDraftTexts.MakingTemplate;
					case DictationDraftState.Failed:
						return SlotShown!.Problem!.Text;
					case DictationDraftState.Made:
						return DictationDraftTexts.GetDraftLine(SlotShown!.Draft!.GetMarked().Count,SlotShown.Draft.CountOpen,_textDictated!=_textDictatedMade);
				}
				return "";
			}
		}

		public bool CanTryAgain {
			get {
				return State==DictationDraftState.Failed && SlotShown!.Problem!.CanTryAgain;
			}
		}

		///<summary>The text shown, with the user's corrections.</summary>
		public string Text {
			get {
				return IsDraftShown ? SlotShown!.Draft!.Text : _textDictated;
			}
		}

		///<summary>The text as dictated, with the user's corrections.</summary>
		public string TextDictated {
			get {
				return _textDictated;
			}
		}

		///<summary>The dictation as it was transcribed, which the quotes' places are in.</summary>
		public string TextTranscribed {
			get {
				return _textDictatedMade;
			}
		}

		///<summary>What the note is made from when the text shown is added: the draft's kind, "" for the dictated text.</summary>
		public string DraftKind {
			get {
				return !IsDraftShown ? "" : View==DictationView.Summary ? DictationDraftRequest.KindSummary : DictationDraftRequest.KindTemplate;
			}
		}

		///<summary>What to check in the draft shown: its marks in the text's order, then its questions.</summary>
		public List<DictationCheck> GetChecks() {
			if(!IsDraftShown) {
				return new List<DictationCheck>();
			}
			DictationDraftText dictationDraftText=SlotShown!.Draft!;
			return dictationDraftText.GetMarked().Select(x => new DictationCheck(x.What,DictationDraftTexts.GetWhy(x),x))
				.Concat(dictationDraftText.Questions.Select(x => new DictationCheck(x,DictationDraftTexts.Question,null))).ToList();
		}

		///<summary>The sentence or blank at a place of the draft shown, null for none.</summary>
		public DictationDraftSpan? FindAt(int index) {
			return IsDraftShown ? SlotShown!.Draft!.FindAt(index) : null;
		}
		#endregion What the window shows

		#region What the user does
		///<summary>Shows a view. A draft is asked for the first time it is shown, also again after it was cancelled.</summary>
		public void Show(DictationView dictationView) {
			if(_dictationJobFlow.State!=DictationFlowState.Ready) {
				return;
			}
			View=dictationView;
			if(SlotShown!=null && SlotShown.State==DictationDraftState.None) {
				Ask(SlotShown);
			}
			Changed?.Invoke();
		}

		///<summary>Whether choosing another auto note loses the user's changes: the window asks first.</summary>
		public bool IsTemplateCorrected {
			get {
				return IsCorrected(_slotTemplate);
			}
		}

		///<summary>Fills this auto note. The request under way for another is dropped.</summary>
		public void SetTemplate(long autoNoteNum,string autoNoteName) {
			if(_dictationJobFlow.State!=DictationFlowState.Ready || autoNoteNum==0) {
				return;
			}
			if(autoNoteNum!=Choice.AutoNoteNum || _slotTemplate.State!=DictationDraftState.Made) {
				_slotTemplate.Clear();
			}
			Choice=new DictationDraftChoice(Choice.View,autoNoteNum,autoNoteName);
			_options.ActionTemplateChosen(autoNoteNum,autoNoteName);
			Show(DictationView.FilledTemplate);
		}

		public void TryAgain() {
			if(!CanTryAgain) {
				return;
			}
			Ask(SlotShown!);
			Changed?.Invoke();
		}

		///<summary>The user typed in the text shown.</summary>
		public void SetText(string text) {
			if(IsDraftShown) {
				SlotShown!.Draft!.Edit(text);
			}
			else {
				_textDictated=text;
			}
		}

		///<summary>The dictated text as the user corrected it before (an earlier window).</summary>
		public void SetTextDictated(string text) {
			_textDictated=text;
		}

		///<summary>Whether a text was corrected here and is nowhere else: textCopied is the text last put on the clipboard.</summary>
		public bool HasCorrections(string textCopied) {
			return (_textDictated!=_textDictatedMade && _textDictated!=textCopied) || IsCorrected(_slotSummary,textCopied) || IsCorrected(_slotTemplate,textCopied);
		}

		private static bool IsCorrected(Slot slot,string textCopied="") {
			return slot.State==DictationDraftState.Made && slot.Draft!.Text!=slot.Draft.TextMade && slot.Draft.Text!=textCopied;
		}

		///<summary>Before the user is asked about their changes, or when the dictation was closed on another computer: a text that was corrected, and not copied
		///yet, is the one shown, so none is lost unseen.</summary>
		public void ShowCorrected(string textCopied) {
			if(Text!=textCopied && Text!=(IsDraftShown ? SlotShown!.Draft!.TextMade : _textDictatedMade)) {
				return;
			}
			View=IsCorrected(_slotSummary,textCopied) ? DictationView.Summary : IsCorrected(_slotTemplate,textCopied) ? DictationView.FilledTemplate
				: DictationView.AsDictated;
		}

		///<summary>Add to Note with marks left: what to ask, once for each draft; "" to go on.</summary>
		public string TakeAskOnAdd() {
			if(!IsDraftShown || SlotShown!.IsAsked) {
				return "";
			}
			int count=SlotShown.Draft!.GetMarked().Count;
			if(count==0) {
				return "";
			}
			SlotShown.IsAsked=true;
			return DictationDraftTexts.GetAskOnAdd(count);
		}

		///<summary>For the next window of this dictation, when this one closes without its user.</summary>
		public DictationDraftsKept GetKept() {
			return new DictationDraftsKept(new DictationDraftChoice(View,Choice.AutoNoteNum,Choice.AutoNoteName),
				IsCorrected(_slotSummary) ? _slotSummary.Draft!.GetKept() : null,IsCorrected(_slotTemplate) ? _slotTemplate.Draft!.GetKept() : null);
		}
		#endregion What the user does

		#region Making a draft
		///<summary>A text to check came, or the dictation went on: what was asked for it is not wanted any more.</summary>
		private void FollowFlow() {
			if(_dictationJobFlow.State!=DictationFlowState.Ready) {
				_slotSummary.Cancel();
				_slotTemplate.Cancel();
				if(_dictationJobFlow.State==DictationFlowState.Recording) {
					_jobNum=0;//Dictate Again: the texts before are thrown away
					_slotSummary.Clear();
					_slotTemplate.Clear();
					View=DictationView.AsDictated;
				}
				return;
			}
			long jobNum=_dictationJobFlow.Job!.JobNum;
			if(jobNum==_jobNum) {
				if(SlotShown?.State==DictationDraftState.None) {
					Show(View);//Dictate Again did not start: the draft it cancelled is wanted after all
				}
				return;
			}
			_jobNum=jobNum;
			_textDictatedMade=_dictationJobFlow.Text;
			_textDictated=_textDictatedMade;
			_slotSummary.Clear();
			_slotTemplate.Clear();
			DictationDraftsKept? dictationDraftsKept=_options.FuncTakeKept();
			DictationView dictationViewFirst=Choice.View;
			if(dictationDraftsKept!=null) {
				dictationViewFirst=dictationDraftsKept.Choice.View;
				if(dictationDraftsKept.Choice.AutoNoteNum!=0) {
					Choice=new DictationDraftChoice(Choice.View,dictationDraftsKept.Choice.AutoNoteNum,dictationDraftsKept.Choice.AutoNoteName);
				}
				_slotSummary.TextKept=dictationDraftsKept.TextSummary;
				_slotTemplate.TextKept=dictationDraftsKept.TextTemplate;
			}
			Show(dictationViewFirst);
		}

		///<summary>What came of asking.</summary>
		private sealed class Made {
			public DictationDraftText? Draft;
			public DictationDraftProblem? Problem;
		}

		private void Ask(Slot slot) {
			slot.Cancel();
			slot.Draft=null;
			slot.Problem=null;
			slot.IsAsked=false;
			SpeechJob speechJob=_dictationJobFlow.Job!;
			if(slot.View==DictationView.FilledTemplate) {
				if(speechJob.Kind!=SpeechClient.KindTemplate && !(_options.HasTemplateAnswers && speechJob.Kind==SpeechClient.KindNote)) {
					slot.Problem=new DictationDraftProblem(DictationDraftTexts.OldJob,false);
					slot.State=DictationDraftState.Failed;
					return;
				}
				if(Choice.AutoNoteNum==0) {
					slot.State=DictationDraftState.ChooseTemplate;
					return;
				}
			}
			slot.State=DictationDraftState.Making;
			long autoNoteNum=slot.View==DictationView.FilledTemplate ? Choice.AutoNoteNum : 0;
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			slot.CancellationTokenSource=cancellationTokenSource;
			_options.ActionBackground(() => {
				Made made=Make(speechJob,autoNoteNum,cancellationTokenSource.Token);
				_options.ActionInvoke(() => {
					if(!ReferenceEquals(slot.CancellationTokenSource,cancellationTokenSource)) {
						return;//nobody waits for it any more
					}
					slot.CancellationTokenSource=null;
					slot.Draft=made.Draft;
					slot.Problem=made.Problem;
					slot.State=made.Draft==null ? DictationDraftState.Failed : DictationDraftState.Made;
					if(made.Draft!=null && slot.TextKept!=null) {
						made.Draft.Restore(slot.TextKept);
						slot.TextKept=null;
					}
					Changed?.Invoke();
				});
			});
		}

		///<summary>In the background: the request from the practice's lists, the draft the job already has or a new one, and its text.</summary>
		private Made Make(SpeechJob speechJob,long autoNoteNum,CancellationToken cancellationToken) {
			try {
				ToothNumberingNomenclature toothNumbering=_options.FuncToothNumbering();
				DictationDraftRequest dictationDraftRequest;
				List<Procedure>? listProcedures=null;
				if(autoNoteNum==0) {
					dictationDraftRequest=DictationDraftRequest.ForSummary(toothNumbering,_options.HasPlaceholderKinds);
				}
				else {
					AutoNote? autoNote=_options.FuncReadAutoNote(autoNoteNum);
					if(autoNote==null) {
						return Fail(DictationDraftTexts.TemplateGone,false);
					}
					dictationDraftRequest=DictationDraftRequest.ForTemplate(toothNumbering,AutoNoteTemplate.Build(autoNote),_options.HasTemplateAnswers,
						_options.HasPlaceholderKinds);
					if(dictationDraftRequest.Prompts.Count==0) {
						return Fail(DictationDraftTexts.NothingToFill,false);
					}
					listProcedures=_options.FuncReadProcedures();
				}
				string transcript=speechJob.Transcript??"";
				SpeechDraft? speechDraftBefore=speechJob.Drafts?.FirstOrDefault(x => x!=null && DictationDraftReader.IsFor(x,dictationDraftRequest));
				if(speechDraftBefore!=null) {
					try {
						return new Made { Draft=DictationDraftReader.Read(speechDraftBefore,dictationDraftRequest,transcript,listProcedures) };
					}
					catch(InvalidDataException ex) {
						Log(speechJob,"the draft on the job was not used: "+ex.Message);
					}
				}
				cancellationToken.ThrowIfCancellationRequested();
				SpeechDraft speechDraft=_options.Client.CreateDraft(speechJob.JobNum,dictationDraftRequest,cancellationToken);
				return new Made { Draft=DictationDraftReader.Read(speechDraft,dictationDraftRequest,transcript,listProcedures) };
			}
			catch(OperationCanceledException) {
				return Fail(DictationDraftTexts.Failed,true);//dropped: nobody waits for it
			}
			catch(ApiException ex) {
				Log(speechJob,"no draft: "+ex.ToLogLine());
				return new Made { Problem=DictationDraftTexts.GetProblem(ex) };
			}
			catch(InvalidDataException ex) {//its message says what is wrong, none of the draft's words
				Log(speechJob,"a draft was refused: "+ex.Message);
				return Fail(DictationDraftTexts.Unusable,true);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log(speechJob,"no draft: "+ex.GetType().Name);//the type alone: a database's message can quote values
				return Fail(DictationDraftTexts.Failed,true);
			}
		}

		private static Made Fail(string text,bool canTryAgain) {
			return new Made { Problem=new DictationDraftProblem(text,canTryAgain) };
		}

		private void Log(SpeechJob speechJob,string text) {
			_options.ActionLog("Dictation (speech job "+speechJob.JobNum.ToString(CultureInfo.InvariantCulture)+"): "+text);
		}
		#endregion Making a draft
	}
}

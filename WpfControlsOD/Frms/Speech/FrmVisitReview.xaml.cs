// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): the review of a recorded visit's note, a window of its own:
// the note's sections one above the other, each with its tick, beside what was said, what to check and what the note itself asks. It draws what
// VisitNoteReview says and passes the presses on. Until the recording is written out it shows why it waits (DictationJobFlow, as a dictation's). A text
// goes into the visit's group note, by the host, once every section kept is ticked; the recording is deleted when that note is saved. The texts are the
// patient's: nothing here is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What a review is opened with. The host fills it.</summary>
	public sealed class VisitReviewWindowOptions {
		///<summary>Follows the job until it is written out, and throws it away.</summary>
		public DictationJobFlow Flow { get; }
		public string PatientName { get; set; }="";
		///<summary>"Recorded visit, 12/21/2026".</summary>
		public string Where { get; set; }="";
		///<summary>The review of the job once it is Ready.</summary>
		public Func<SpeechJob,VisitNoteReview> FuncMakeReview { get; }
		///<summary>Add to Note: puts the reviewed text into the visit's group note; "" when it did, else why not, and the review goes on.</summary>
		public Func<VisitNoteReview,string> FuncAddToNote { get; set; }=x => "";
		///<summary>The reviewed text to copy, where there is no note to put it in.</summary>
		public Func<VisitNoteReview,string> FuncGetText { get; set; }=x => "";
		public System.Windows.Forms.Form? FormOwner { get; set; }

		public VisitReviewWindowOptions(DictationJobFlow dictationJobFlow,Func<SpeechJob,VisitNoteReview> funcMakeReview) {
			Flow=dictationJobFlow;
			FuncMakeReview=funcMakeReview;
		}
	}

	///<summary>The review as its host sees it; a fake in the host's tests.</summary>
	public interface IVisitReviewWindow {
		event Action? Ended;
		///<summary>Null until the recording is written out.</summary>
		VisitNoteReview? Review { get; }
		void BringForward();
		void CloseNow();
	}

	public partial class FrmVisitReview:FrmODBase,IVisitReviewWindow {
		private readonly VisitReviewWindowOptions _options;
		private readonly DictationJobFlow _flow;
		private readonly DispatcherTimer _dispatcherTimer=new DispatcherTimer(DispatcherPriority.Normal) { Interval=TimeSpan.FromMilliseconds(250) };
		private readonly List<VisitSectionPanel> _listPanels=new List<VisitSectionPanel>();
		private DictationMarkLayer? _markLayerSaid;
		private List<(VisitSectionKind kind,DictationDraftSpan span,string why)> _listChecks=new List<(VisitSectionKind,DictationDraftSpan,string)>();
		private DictationDraftSpan? _spanShown;
		private int _indexQuote;
		private string _notice="";
		private bool _canCopy;
		private WindowQuestion? _question;
		private Action? _actionFirst;
		private Action? _actionSecond;
		private Action? _actionLeft;
		private bool _isClosing;
		private bool _isEnded;

		///<summary>Asked at the foot of the window, in place of the buttons.</summary>
		private sealed class WindowQuestion {
			public string Text="";
			public string Yes="";
			public string No="";
			public bool IsYesAtLeft;
			public Action ActionYes=() => { };
		}

		public FrmVisitReview(VisitReviewWindowOptions visitReviewWindowOptions) {
			_options=visitReviewWindowOptions;
			_flow=visitReviewWindowOptions.Flow;
			InitializeComponent();
			Load+=FrmVisitReview_Load;
			FormClosing+=FrmVisitReview_FormClosing;
			FormClosed+=(sender,e) => End();
			PreviewKeyDown+=FrmVisitReview_PreviewKeyDown;
			_dispatcherTimer.Tick+=(sender,e) => _flow.Tick();
			gridChecks.SelectionCommitted+=(sender,e) => ShowCheck();
			gridChecks.SizeChanged+=(sender,e) => FillChecks();
			gridQuestions.SizeChanged+=(sender,e) => FillQuestions();
			EscClosesWindow=false;
		}

		public VisitNoteReview? Review { get; private set; }

		public event Action? Ended;

		private void FrmVisitReview_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text=_options.PatientName=="" ? "Review Visit Note" : "Review Visit Note - "+_options.PatientName;
			labelPatient.Text=_options.PatientName;
			labelPatient.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			labelWhere.Text=_options.Where;
			gridChecks.BeginUpdate();
			gridChecks.Columns.Add(new GridColumn("Sentence",200) { IsWidthDynamic=true });
			gridChecks.Columns.Add(new GridColumn("Why",130));
			gridChecks.EndUpdate();
			gridQuestions.BeginUpdate();
			gridQuestions.Columns.Add(new GridColumn("To answer in the note, or not",200) { IsWidthDynamic=true });
			gridQuestions.EndUpdate();
			_markLayerSaid=new DictationMarkLayer(textSaid.textBox) { Margin=textSaid.Margin };
			System.Windows.Controls.Grid.SetRow(_markLayerSaid,2);
			gridRight.Children.Add(_markLayerSaid);
			if(_formFrame!=null) {//null when a test raises Load without a frame
				_formFrame.Owner=_options.FormOwner;
				_formFrame.MinimumSize=new System.Drawing.Size(_formFrame.Width*4/5,_formFrame.Height*4/5);
				_formFrame.FormClosing+=FormFrame_FormClosing;
				_formFrame.Disposed+=(sender2,e2) => End();
			}
			_flow.Changed+=Draw;
			_dispatcherTimer.Start();
			Draw();
		}

		#region Drawing
		private void Draw() {
			if(_isClosing || _markLayerSaid==null) {
				return;
			}
			if(_flow.State==DictationFlowState.Closed) {
				CloseNow();
				return;
			}
			if(_flow.State==DictationFlowState.Ready && Review==null) {
				Review=_options.FuncMakeReview(_flow.Job!);
				textSaid.Text=Review.Transcript;
				Review.Changed+=Draw;
				Review.Ask();//draws: Changed
				return;
			}
			bool isMade=Review!=null && Review.State==DictationDraftState.Made;
			bool isFailed=Review!=null && Review.State==DictationDraftState.Failed;
			bool isGone=_flow.State==DictationFlowState.Failed;//thrown away or added on another computer, or it could not be written out
			gridPanes.Visibility=Review!=null ? Visibility.Visible : Visibility.Collapsed;
			columnNote.Width=isMade ? new GridLength(6,GridUnitType.Star) : new GridLength(0);
			labelStatus.Text=isGone ? VisitTexts.GetJobProblem(_flow.Job,_flow.StatusText) : Review==null ? VisitTexts.GetWaiting(_flow.StatusText) : Review.StatusText;
			labelStatus.ColorText=UiTheme.GetColorWpf(isGone || isFailed ? EnumUiColor.Danger : EnumUiColor.Text);
			labelStatus.FontSize=isMade ? FontSize : UiTheme.FONT_SIZE_WPF_TITLE;
			labelStatus.Height=Review==null ? 120 : 36;
			butTryAgain.Visible=Review!=null && !isGone && Review.CanTryAgain;
			DrawSections(isMade && !isGone);
			DrawChecks(isMade);
			DrawButtons(isMade,isGone);
		}

		private void DrawSections(bool isOn) {
			if(Review==null) {
				return;
			}
			if(!Review.Sections.Select(x => x.Kind).SequenceEqual(_listPanels.Select(x => x.Kind))) {
				panelSections.Children.Clear();
				_listPanels.Clear();
				foreach(VisitNoteSection visitNoteSection in Review.Sections) {
					VisitSectionPanel visitSectionPanel=new VisitSectionPanel(visitNoteSection);
					visitSectionPanel.Ticked+=() => Tick(visitSectionPanel.Kind);
					visitSectionPanel.LeaveOutPressed+=() => LeaveOut(visitSectionPanel.Kind);
					visitSectionPanel.Edited+=() => Edit(visitSectionPanel);
					visitSectionPanel.CursorMoved+=() => ShowWords(visitSectionPanel.Kind,Find(visitSectionPanel.Kind)?.FindAt(visitSectionPanel.TextNote.SelectionStart));
					_listPanels.Add(visitSectionPanel);
					panelSections.Children.Add(visitSectionPanel);
				}
			}
			foreach(VisitSectionPanel visitSectionPanel in _listPanels) {
				visitSectionPanel.Draw(Find(visitSectionPanel.Kind)!,isOn && _question==null && !_flow.IsBusy);
			}
		}

		private VisitNoteSection? Find(VisitSectionKind visitSectionKind) {
			return Review?.Sections.FirstOrDefault(x => x.Kind==visitSectionKind);
		}

		private void DrawChecks(bool isMade) {
			_listChecks=!isMade ? new List<(VisitSectionKind,DictationDraftSpan,string)>() : Review!.Sections.Where(x => x.State!=VisitSectionState.LeftOut)
				.SelectMany(x => x.GetMarked().Select(y => (x.Kind,y,VisitTexts.GetWhyMarked(y.Mark)))).ToList();
			int countQuestions=isMade ? Review!.Questions.Count : 0;
			gridChecks.Visible=_listChecks.Count>0;
			rowChecks.Height=new GridLength(_listChecks.Count>0 ? 3 : 0,GridUnitType.Star);
			gridQuestions.Visible=countQuestions>0;
			rowQuestions.Height=new GridLength(countQuestions>0 ? 2.4 : 0,GridUnitType.Star);
			FillChecks();
			FillQuestions();
		}

		private void FillChecks() {
			if(_markLayerSaid==null) {
				return;
			}
			int indexSelected=gridChecks.GetSelectedIndex();
			gridChecks.BeginUpdate();
			gridChecks.ListGridRows.Clear();
			foreach((VisitSectionKind kind,DictationDraftSpan span,string why) in _listChecks) {
				GridRow gridRow=new GridRow();
				string text=Find(kind)!.Text;
				gridRow.Cells.Add(VisitTexts.GetHeading(kind)+": "+text.Substring(Math.Min(span.Start,text.Length),Math.Min(span.Length,Math.Max(0,text.Length-span.Start))));
				gridRow.Cells.Add(why);
				gridChecks.ListGridRows.Add(gridRow);
			}
			gridChecks.EndUpdate();
			if(indexSelected>=0 && indexSelected<_listChecks.Count) {
				gridChecks.SetSelected(indexSelected);
			}
		}

		private void FillQuestions() {
			if(_markLayerSaid==null) {
				return;
			}
			gridQuestions.BeginUpdate();
			gridQuestions.ListGridRows.Clear();
			foreach(string question in Review?.Questions??Array.Empty<string>()) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(question);
				gridQuestions.ListGridRows.Add(gridRow);
			}
			gridQuestions.EndUpdate();
		}

		private void DrawButtons(bool isMade,bool isGone) {
			bool isBusy=_flow.IsBusy;
			string message=_question!=null ? _question.Text : _notice!="" ? _notice : _flow.Problem!="" ? _flow.Problem : isMade && !isGone ? Review!.AddRefusal : "";
			labelMessage.Text=message;
			labelMessage.ColorText=UiTheme.GetColorWpf(_question==null && (_notice!="" || _flow.Problem!="") && message!=DictationTexts.Copied ? EnumUiColor.Danger : EnumUiColor.Text);
			if(_question!=null) {
				WindowQuestion windowQuestion=_question;
				SetButton(butFirst,windowQuestion.IsYesAtLeft ? windowQuestion.No : windowQuestion.Yes,true,out _actionFirst,windowQuestion.IsYesAtLeft ? EndQuestion : windowQuestion.ActionYes);
				SetButton(butSecond,windowQuestion.IsYesAtLeft ? "" : windowQuestion.No,true,out _actionSecond,EndQuestion);
				SetButton(butLeft,windowQuestion.IsYesAtLeft ? windowQuestion.Yes : "",true,out _actionLeft,windowQuestion.ActionYes);
				return;
			}
			bool canThrowAway=(_flow.Actions & DictationActions.ThrowAway)!=0;
			SetButton(butLeft,canThrowAway || (isBusy && isMade) ? "Throw Away" : "",!isBusy,out _actionLeft,AskThrowAway);
			if(isMade && !isGone) {
				SetButton(butFirst,"Add to Note",!isBusy && Review!.CanAdd,out _actionFirst,AddToNote);
				if(_canCopy && Review!.CanAdd) {//every section is ticked: there is nothing left to tick
					SetButton(butSecond,"Copy Text",!isBusy,out _actionSecond,CopyText);
					return;
				}
				bool canTick=Review!.Sections.Any(x => x.IsKept && x.State==VisitSectionState.Open && x.GetMarked().Count==0);
				SetButton(butSecond,TextTickAll,!isBusy && canTick,out _actionSecond,Review.ConfirmUnmarked);
				return;
			}
			bool canRetry=isGone && (_flow.Actions & DictationActions.Retry)!=0;
			SetButton(butFirst,canRetry ? "Retry" : "Close",!isBusy,out _actionFirst,canRetry ? (Action)_flow.Retry : Close);
			SetButton(butSecond,canRetry ? "Close" : "",true,out _actionSecond,Close);
		}

		public const string TextTickAll="Tick What Is Not Marked";

		///<summary>text "" hides it.</summary>
		private static void SetButton(Button button,string text,bool isEnabled,out Action? actionKept,Action action) {
			button.Visible=text!="";
			button.Text=text;
			button.IsEnabled=isEnabled;
			actionKept=text=="" || !isEnabled ? null : action;
		}
		#endregion Drawing

		#region What the reviewer does
		private void Tick(VisitSectionKind visitSectionKind) {
			_notice="";
			if(Find(visitSectionKind)?.State==VisitSectionState.Confirmed) {
				Review!.Reopen(visitSectionKind);
				return;
			}
			string ask=Review!.Confirm(visitSectionKind);
			if(ask=="") {
				return;//drawn by its Changed
			}
			ShowWords(visitSectionKind,Find(visitSectionKind)!.GetMarked().First());
			Ask(new WindowQuestion { Text=VisitTexts.GetHeading(visitSectionKind)+": "+ask,Yes="It Is Right",No="Go Back",ActionYes=() => {
				_question=null;
				Review!.Confirm(visitSectionKind,areMarksChecked:true);
			} });
		}

		private void LeaveOut(VisitSectionKind visitSectionKind) {
			_notice="";
			if(Find(visitSectionKind)?.State==VisitSectionState.LeftOut) {
				Review!.Reopen(visitSectionKind);
			}
			else {
				Review!.LeaveOut(visitSectionKind);
			}
		}

		private void Edit(VisitSectionPanel visitSectionPanel) {
			_notice="";
			Review!.SetText(visitSectionPanel.Kind,visitSectionPanel.TextNote.Text);
			Draw();
		}

		///<summary>A line of the list: its sentence, and its words in what was said; pressed again, the next words it rests on.</summary>
		private void ShowCheck() {
			int index=gridChecks.GetSelectedIndex();
			if(index<0 || index>=_listChecks.Count) {
				return;
			}
			(VisitSectionKind kind,DictationDraftSpan span,string _)=_listChecks[index];
			_listPanels.First(x => x.Kind==kind).Select(span);
			ShowWords(kind,span);
		}

		private void ShowWords(VisitSectionKind visitSectionKind,DictationDraftSpan? dictationDraftSpan) {
			bool isAgain=dictationDraftSpan!=null && dictationDraftSpan==_spanShown;
			_spanShown=dictationDraftSpan;
			foreach(VisitSectionPanel visitSectionPanel in _listPanels) {
				visitSectionPanel.SetNow(visitSectionPanel.Kind==visitSectionKind ? dictationDraftSpan : null);
			}
			if(dictationDraftSpan==null || dictationDraftSpan.Quotes.Count==0) {
				textSaid.Select(0,0);
				_markLayerSaid!.SetNow(0,0);
				return;
			}
			_indexQuote=isAgain ? (_indexQuote+1)%dictationDraftSpan.Quotes.Count : 0;
			DictationQuote dictationQuote=dictationDraftSpan.Quotes[_indexQuote];
			textSaid.Select(dictationQuote.Start,dictationQuote.Length);
			int line=textSaid.textBox.GetLineIndexFromCharacterIndex(dictationQuote.Start);
			if(line>=0) {
				textSaid.textBox.ScrollToLine(line);
			}
			_markLayerSaid!.SetNow(dictationQuote.Start,dictationQuote.Length);
		}

		private void AddToNote() {
			string problem=_options.FuncAddToNote(Review!);
			if(problem!="") {
				_notice=problem;
				_canCopy=problem.StartsWith(VisitTexts.NoVisitNote,StringComparison.Ordinal);
				Draw();
			}
		}

		private void CopyText() {
			try {
				System.Windows.Clipboard.SetText(_options.FuncGetText(Review!));
				_notice=DictationTexts.Copied;
			}
			catch(ExternalException) {//another program holds the clipboard
				_notice="The text could not be copied. Try again.";
			}
			Draw();
		}

		private void AskThrowAway() {
			Ask(new WindowQuestion { Text=VisitTexts.AskThrowAway,Yes="Throw Away",No="Keep It",IsYesAtLeft=true,ActionYes=() => {
				_question=null;
				_flow.ThrowAway();
			} });
		}

		private void Ask(WindowQuestion windowQuestion) {
			_question=windowQuestion;
			Draw();
		}

		private void EndQuestion() {
			_question=null;
			Draw();
		}

		private void butTryAgain_Click(object? sender,EventArgs e) {
			Review?.Ask();
		}

		private void butFirst_Click(object? sender,EventArgs e) {
			_actionFirst?.Invoke();
		}

		private void butSecond_Click(object? sender,EventArgs e) {
			_actionSecond?.Invoke();
		}

		private void butLeft_Click(object? sender,EventArgs e) {
			_actionLeft?.Invoke();
		}

		///<summary>Presses the button of this text, as a click does; false when it is not there or off (the tests).</summary>
		public bool Press(string text) {
			Button? button=new[] { butFirst,butSecond,butLeft }.FirstOrDefault(x => x.Visible && x.IsEnabled && x.Text==text);
			(button==butFirst ? _actionFirst : button==butSecond ? _actionSecond : button==butLeft ? _actionLeft : null)?.Invoke();
			return button!=null;
		}

		///<summary>The sections on the screen, for the tests.</summary>
		public IReadOnlyList<VisitSectionPanel> Panels {
			get {
				return _listPanels;
			}
		}

		private void FrmVisitReview_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key!=Key.Escape) {
				return;
			}
			e.Handled=true;
			if(_question!=null) {
				EndQuestion();
				return;
			}
			Close();
		}
		#endregion What the reviewer does

		#region Closing
		public void CloseNow() {
			if(_isClosing) {
				return;
			}
			_isClosing=true;
			if(_formFrame==null) {
				End();//never shown
				return;
			}
			System.Windows.Forms.Form? formOwner=_options.FormOwner;
			Close();
			if(formOwner!=null && !formOwner.IsDisposed && formOwner.Visible) {
				formOwner.Activate();
			}
		}

		private void FormFrame_FormClosing(object? sender,System.Windows.Forms.FormClosingEventArgs e) {
			if(e.CloseReason==System.Windows.Forms.CloseReason.WindowsShutDown || e.CloseReason==System.Windows.Forms.CloseReason.TaskManagerClosing) {
				_isClosing=true;
				e.Cancel=false;
			}
		}

		///<summary>Closing loses nothing: the note stays on its job, and the corrections are kept for the next time (the host), so nothing is asked.</summary>
		private void FrmVisitReview_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			_isClosing=true;
		}

		private void End() {
			if(_isEnded) {
				return;
			}
			_isEnded=true;
			_isClosing=true;
			_dispatcherTimer.Stop();
			_flow.Changed-=Draw;
			if(Review!=null) {
				Review.Changed-=Draw;
			}
			Ended?.Invoke();
		}
		#endregion Closing
	}
}

// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5; docs/port-notes/SCRIBE-3.md): what the Dictation window shows of a text to check while the
// practice has drafts on: Show (As Dictated, Summary, Filled Template), a line that says what the text is, the marks over the draft, the list of what to
// check, and the dictation under it with the words a sentence rests on selected. It draws what DictationDrafts says; without one the window is as before.
// The window is larger while a draft is shown (never smaller again), beside the note as it opened unless the user moved it. A draft is shown as text only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmDictation {
		///<summary>The height of the row with Show.</summary>
		private const double _heightShow=29;
		///<summary>The window with a draft in it, at 96 DPI.</summary>
		private const double _widthWithDraft=640;
		private const double _heightWithDraft=600;
		private DictationMarkLayer? _dictationMarkLayer;
		///<summary>Over the dictation: the words the sentence looked at rests on.</summary>
		private DictationMarkLayer? _dictationMarkLayerWords;
		private bool _isSettingText;
		private bool _isPicking;
		private bool _isGrown;
		///<summary>Where the window was put when it opened; empty without a frame.</summary>
		private System.Drawing.Rectangle _rectangleOpened;
		///<summary>What the list shows, so it is filled again only when that changed.</summary>
		private List<DictationCheck> _listChecks=new List<DictationCheck>();
		private DictationDraftSpan? _spanShown;
		private int _indexQuote;

		///<summary>A draft was chosen but is not there: what can be added is the dictated text, and the button says so.</summary>
		private bool IsDictatedInstead {
			get {
				return _drafts!=null && !_isTextKept && _drafts.View!=DictationView.AsDictated && !_drafts.IsDraftShown;
			}
		}

		private void InitializeDrafts() {
			foreach(FrameworkElement frameworkElement in new FrameworkElement[] { labelShow,comboShow,labelTemplate,butTemplate,labelDraft,butTryAgain,gridChecks,
				labelDictated,textDictated })
			{
				frameworkElement.Visibility=Visibility.Collapsed;
			}
			_dictationMarkLayer=new DictationMarkLayer(textTranscript.textBox);
			gridPanes.Children.Add(_dictationMarkLayer);
			if(_drafts==null) {
				return;
			}
			Height+=_heightShow;
			comboShow.Items.Add("As Dictated",DictationView.AsDictated);
			comboShow.Items.Add("Summary",DictationView.Summary);
			comboShow.Items.Add("Filled Template",DictationView.FilledTemplate);
			comboShow.SelectionChangeCommitted+=comboShow_SelectionChangeCommitted;
			gridChecks.BeginUpdate();
			gridChecks.Columns.Add(new GridColumn("What",300) { IsWidthDynamic=true });
			gridChecks.Columns.Add(new GridColumn("Why",230));
			gridChecks.EndUpdate();
			gridChecks.SelectionCommitted+=(sender,e) => ShowCheck();
			//Its columns are fitted when it is filled: with another height it may have lost, or got, its scroll bar.
			gridChecks.SizeChanged+=(sender,e) => FillChecks(isKeepingSelection:true);
			SizeChanged+=(sender,e) => {
				if(e.WidthChanged && _dispatcherTimer.IsEnabled) {
					Draw();//the line over the text wraps anew
				}
			};
			textTranscript.TextChanged+=textTranscript_TextChanged;
			textTranscript.textBox.SelectionChanged+=textTranscript_SelectionChanged;
			_dictationMarkLayerWords=new DictationMarkLayer(textDictated.textBox) { Margin=textDictated.Margin };
			System.Windows.Controls.Grid.SetRow(_dictationMarkLayerWords,2);
			gridPanes.Children.Add(_dictationMarkLayerWords);
		}

		#region Drawing
		///<summary>The text of the view shown. The user's own of an earlier window comes over the dictated text once. A dictation closed on another computer
		///while a text of it was corrected here keeps that text on the screen.</summary>
		private void DrawTextOfDrafts(DictationDrafts dictationDrafts) {
			if(_isTextKept) {
				return;
			}
			if(_flow.State==DictationFlowState.Failed && _textFlow!="" && dictationDrafts.HasCorrections("")) {
				dictationDrafts.ShowCorrected("");
				SetText(dictationDrafts.Text);
				_isTextKept=true;
				ShowWords(null);//the dictation is no longer under it
				return;
			}
			if(_flow.Text!=_textFlow) {
				_textFlow=_flow.Text;
				string textCorrection=_textFlow=="" ? "" : _options.FuncTakeCorrection();
				if(textCorrection!="") {
					dictationDrafts.SetTextDictated(textCorrection);
				}
			}
			if(_flow.State==DictationFlowState.Ready) {
				SetText(dictationDrafts.Text);
			}
		}

		///<summary>Another text, not the user's typing: Undo does not bring back the one before.</summary>
		private void SetText(string text) {
			if(textTranscript.Text==text) {
				return;
			}
			_isSettingText=true;
			try {
				textTranscript.textBox.IsUndoEnabled=false;
				textTranscript.Text=text;
				textTranscript.textBox.IsUndoEnabled=true;
			}
			finally {
				_isSettingText=false;
			}
			ShowWords(null);
		}

		///<summary>Draws the row with Show, the line under it and the panes; gives where the text starts.</summary>
		private double DrawDrafts(bool isReady) {
			const double topText=83;
			if(_drafts==null) {
				return topText;
			}
			bool isShown=isReady && !_isTextKept;
			bool isDraft=isShown && _drafts.IsDraftShown;
			if(isDraft) {
				GrowForDraft();
			}
			bool isTemplate=isShown && _drafts.View==DictationView.FilledTemplate;
			labelShow.Visible=isShown;
			comboShow.Visible=isShown;
			comboShow.IsEnabled=!_flow.IsBusy;
			if(comboShow.SelectedIndex!=(int)_drafts.View) {
				comboShow.SelectedIndex=(int)_drafts.View;
			}
			labelTemplate.Visible=isTemplate;
			labelTemplate.Text=_drafts.Choice.AutoNoteName;
			butTemplate.Visible=isTemplate;
			butTemplate.IsEnabled=!_flow.IsBusy;
			string line=isShown ? _drafts.StatusText : "";
			bool isFailed=isShown && _drafts.State==DictationDraftState.Failed;
			butTryAgain.Visible=isShown && _drafts.CanTryAgain;
			butTryAgain.IsEnabled=!_flow.IsBusy;
			labelDraft.Visible=line!="";
			labelDraft.Text=line;
			labelDraft.ColorText=UiTheme.GetColorWpf(isFailed ? EnumUiColor.Danger : EnumUiColor.Text);
			labelDraft.Margin=new Thickness(8,topText+_heightShow,butTryAgain.Visible ? 100 : 8,0);
			labelDraft.Height=Math.Max(butTryAgain.Visible ? 24 : 18,GetTextHeight(labelDraft));
			//What is not the draft asked for is read only: it is corrected as As Dictated.
			textTranscript.ReadOnly=IsDictatedInstead;
			textDictated.Visible=isDraft;
			labelDictated.Visible=isDraft;
			labelDictated.Text=IsPlayedFromPassages ? DictationDraftTexts.DictatedTitleHeard : DictationDraftTexts.DictatedTitle;
			if(isDraft && textDictated.Text!=_drafts.TextTranscribed) {
				textDictated.Text=_drafts.TextTranscribed;
			}
			DrawChecks(isDraft);
			return topText+(isShown ? _heightShow : 0)+(line=="" ? 0 : labelDraft.Height+4);
		}

		///<summary>The height of a label's wrapped text at the width the window gives it.</summary>
		private double GetTextHeight(Label label) {
			double width=(ActualWidth>0 ? ActualWidth : Width)-label.Margin.Left-label.Margin.Right;
			label.Height=double.NaN;
			label.InvalidateMeasure();
			label.Measure(new Size(width+label.Margin.Left+label.Margin.Right,double.PositiveInfinity));
			return Math.Ceiling(label.DesiredSize.Height-label.Margin.Top-label.Margin.Bottom);
		}

		///<summary>The marks over the text and the list of what to check; the panes share the room.</summary>
		private void DrawChecks(bool isDraft) {
			List<DictationCheck> listChecks=isDraft ? _drafts!.GetChecks() : new List<DictationCheck>();
			_dictationMarkLayer!.SetMarks(listChecks.Where(x => x.Span!=null).Select(x => (x.Span!.Start,x.Span.Length)).ToList());
			bool isSame=listChecks.Select(x => (x.What,x.Span)).SequenceEqual(_listChecks.Select(x => (x.What,x.Span)));
			gridChecks.Visible=listChecks.Count>0;
			rowText.Height=new GridLength(5,GridUnitType.Star);
			rowChecks.Height=new GridLength(listChecks.Count>0 ? 3 : 0,GridUnitType.Star);
			rowDictated.Height=new GridLength(isDraft ? 3 : 0,GridUnitType.Star);
			if(isSame) {
				return;
			}
			_listChecks=listChecks;
			FillChecks(isKeepingSelection:false);
		}

		private void FillChecks(bool isKeepingSelection) {
			int indexSelected=isKeepingSelection ? gridChecks.GetSelectedIndex() : -1;
			gridChecks.BeginUpdate();
			gridChecks.ListGridRows.Clear();
			foreach(DictationCheck dictationCheck in _listChecks) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(dictationCheck.What);
				gridRow.Cells.Add(dictationCheck.Why);
				gridRow.Tag=dictationCheck;
				gridChecks.ListGridRows.Add(gridRow);
			}
			gridChecks.EndUpdate();
			if(indexSelected>=0 && indexSelected<_listChecks.Count) {
				gridChecks.SetSelected(indexSelected);
			}
		}

		///<summary>Larger, for the draft, what to check and the dictation; at its place beside the note unless the user moved or sized it.</summary>
		private void GrowForDraft() {
			if(_isGrown) {
				return;
			}
			_isGrown=true;
			if(_formFrame==null) {
				Width=_widthWithDraft;//not shown in a frame: a test
				Height=_heightWithDraft;
				return;
			}
			if(_formFrame.WindowState!=System.Windows.Forms.FormWindowState.Normal) {
				return;
			}
			System.Drawing.Rectangle rectangleArea=System.Windows.Forms.Screen.FromControl(_formFrame).WorkingArea;
			System.Drawing.Rectangle rectangleNow=_formFrame.Bounds;
			int width=Math.Min(rectangleArea.Width,Math.Max(rectangleNow.Width,_rectangleOpened.Width+ScaleFormValue((float)_widthWithDraft)-ScaleFormValue(520)));
			int height=Math.Min(rectangleArea.Height,Math.Max(rectangleNow.Height,
				_rectangleOpened.Height+ScaleFormValue((float)_heightWithDraft)-ScaleFormValue(316+(float)_heightShow)));
			System.Drawing.Size size=new System.Drawing.Size(width,height);
			if(rectangleNow==_rectangleOpened && _options.FormOwner!=null && !_options.FormOwner.IsDisposed) {
				_formFrame.Bounds=DictationWindowPlace.Get(size,_options.FormOwner.Bounds,_options.RectangleNote,rectangleArea,ScaleFormValue(4));
				return;
			}
			_formFrame.Bounds=new System.Drawing.Rectangle(Math.Max(rectangleArea.Left,Math.Min(rectangleNow.Left,rectangleArea.Right-width)),
				Math.Max(rectangleArea.Top,Math.Min(rectangleNow.Top,rectangleArea.Bottom-height)),width,height);
		}
		#endregion Drawing

		#region What the user does
		private void comboShow_SelectionChangeCommitted(object? sender,EventArgs e) {
			if(comboShow.SelectedIndex<0 || _drafts==null) {
				return;
			}
			_notice="";
			_drafts.Show((DictationView)comboShow.SelectedIndex);
			if(_drafts.State==DictationDraftState.ChooseTemplate) {
				PickTemplate();
			}
		}

		private void butTemplate_Click(object? sender,EventArgs e) {
			PickTemplate();
		}

		///<summary>One of the practice's auto notes. While its window is open this one is not blocked (KeepEnabled), so a second is not opened, and what the
		///dictation came to meanwhile counts.</summary>
		private void PickTemplate() {
			if(_isPicking || _drafts==null) {
				return;
			}
			_isPicking=true;
			AutoNote? autoNote;
			try {
				autoNote=_options.FuncPickTemplate(_formFrame);
			}
			finally {
				_isPicking=false;
			}
			if(autoNote==null || _isClosing || _flow.State!=DictationFlowState.Ready) {
				return;
			}
			_notice="";
			if(_drafts.IsTemplateCorrected && autoNote.AutoNoteNum!=_drafts.Choice.AutoNoteNum) {
				Ask(DictationDraftTexts.AskOtherTemplate,null,new DictationWindowButton { Text="Go Back",Action=EndQuestion },
					new DictationWindowButton { Text="Fill Another",Action=() => {
						_question=null;
						_drafts.SetTemplate(autoNote.AutoNoteNum,autoNote.AutoNoteName);
					} });
				return;
			}
			_drafts.SetTemplate(autoNote.AutoNoteNum,autoNote.AutoNoteName);
		}

		private void butTryAgain_Click(object? sender,EventArgs e) {
			_drafts?.TryAgain();
			_listDraft?.TryAgain();
		}

		private void textTranscript_TextChanged(object? sender,EventArgs e) {
			if(_isSettingText || _drafts==null || (_flow.State!=DictationFlowState.Ready && !_isTextKept)) {
				return;
			}
			_drafts.SetText(textTranscript.Text);
			if(_drafts.IsDraftShown && !_isTextKept) {
				labelDraft.Text=_drafts.StatusText;
				DrawChecks(true);
				_dictationMarkLayer!.SetNow(_spanShown?.Start??0,_spanShown?.Length??0);//its words moved
			}
		}

		///<summary>The cursor went to another place of the draft: the words that sentence or blank rests on are selected in the dictation.</summary>
		private void textTranscript_SelectionChanged(object sender,RoutedEventArgs e) {
			if(_isSettingText || _isTextKept || _drafts==null || !_drafts.IsDraftShown || textTranscript.SelectionLength>0) {
				return;
			}
			DictationDraftSpan? dictationDraftSpan=_drafts.FindAt(textTranscript.SelectionStart);
			if(dictationDraftSpan!=_spanShown) {
				ShowWords(dictationDraftSpan);
			}
		}

		///<summary>A line of the list: its words in the draft, and what they rest on; pressed again, the next words they rest on.</summary>
		private void ShowCheck() {
			if(!(gridChecks.SelectedTag<DictationCheck>() is DictationCheck dictationCheck) || dictationCheck.Span==null) {
				return;
			}
			_isSettingText=true;//not the user's cursor
			try {
				Select(textTranscript,dictationCheck.Span.Start,dictationCheck.Span.Length);
			}
			finally {
				_isSettingText=false;
			}
			ShowWords(dictationCheck.Span);
		}

		private void ShowWords(DictationDraftSpan? dictationDraftSpan) {
			bool isAgain=dictationDraftSpan!=null && dictationDraftSpan==_spanShown;
			_spanShown=dictationDraftSpan;
			_dictationMarkLayer!.SetNow(dictationDraftSpan?.Start??0,dictationDraftSpan?.Length??0);
			if(dictationDraftSpan==null || dictationDraftSpan.Quotes.Count==0) {
				textDictated.Select(0,0);
				_dictationMarkLayerWords!.SetNow(0,0);
				return;
			}
			_indexQuote=isAgain ? (_indexQuote+1)%dictationDraftSpan.Quotes.Count : 0;
			DictationQuote dictationQuote=dictationDraftSpan.Quotes[_indexQuote];
			Select(textDictated,dictationQuote.Start,dictationQuote.Length);
			_dictationMarkLayerWords!.SetNow(dictationQuote.Start,dictationQuote.Length);
		}

		private static void Select(TextBox textBox,int start,int length) {
			textBox.Select(start,length);
			int line=textBox.textBox.GetLineIndexFromCharacterIndex(start);
			if(line>=0) {
				textBox.textBox.ScrollToLine(line);
			}
		}
		#endregion What the user does
	}
}

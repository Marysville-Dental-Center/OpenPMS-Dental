// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/port-notes/SCRIBE-7.md): the one window of the claim narrative, the referral
// letter and the visit summary. On the left what it is written from, ticked, and the text itself; on the right the draft, editable, with its marks, what
// to check, and a visit summary's aftercare with a tick of its own. It draws what DocumentDraft says and passes the presses on. What a document is used
// for (the claim's note, a letter, print, e-mail, Images) is a button its opener gives (DocumentUse): nothing is saved, printed, sent or filed without
// one, and each asks its own window and permission. An ordinary window, not modal. Its questions are asked in it. The text is kept while it is open
// only, and nothing here is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What came of using a document.</summary>
	public sealed class DocumentUseResult {
		public bool IsUsed { get; private set; }
		///<summary>What to say in the window, "" for nothing.</summary>
		public string Message { get; private set; }="";
		public bool IsClosing { get; private set; }

		///<summary>isClosing: the window has nothing left to do.</summary>
		public static DocumentUseResult Used(string message,bool isClosing=false) {
			return new DocumentUseResult { IsUsed=true,Message=message,IsClosing=isClosing };
		}

		///<summary>The user went back, or why it did not work.</summary>
		public static DocumentUseResult NotUsed(string message="") {
			return new DocumentUseResult { Message=message };
		}
	}

	///<summary>A button that uses the document.</summary>
	public sealed class DocumentUse {
		public string Text { get; }
		///<summary>Gets the text as it goes out, and the window it is in for a window over it.</summary>
		public Func<string,System.Windows.Forms.Form?,DocumentUseResult> FuncUse { get; }

		public DocumentUse(string text,Func<string,System.Windows.Forms.Form?,DocumentUseResult> funcUse) {
			Text=text;
			FuncUse=funcUse;
		}
	}

	///<summary>The claim's note a narrative goes into.</summary>
	public sealed class DocumentClaimNote {
		public ClaimNoteRoom Room { get; }
		///<summary>What the note has now.</summary>
		public Func<string> FuncGet { get; }
		///<summary>Puts it in; "" when it did, else why not.</summary>
		public Func<string,string> FuncSet { get; }

		public DocumentClaimNote(ClaimNoteRoom claimNoteRoom,Func<string> funcGet,Func<string,string> funcSet) {
			Room=claimNoteRoom;
			FuncGet=funcGet;
			FuncSet=funcSet;
		}
	}

	///<summary>What a document's window is opened with.</summary>
	public sealed class DocumentWindowOptions {
		public DocumentDraft Draft { get; }
		public string PatientName { get; set; }="";
		///<summary>"Claim of 12/3/2026 to Example Dental Benefits".</summary>
		public string Where { get; set; }="";
		///<summary>The first at the far right. At most three, two with ClaimNote.</summary>
		public List<DocumentUse> ListUses { get; set; }=new List<DocumentUse>();
		///<summary>Null but for a narrative.</summary>
		public DocumentClaimNote? ClaimNote { get; set; }
		///<summary>Whether the user may change the practice's own aftercare; says which permission is needed when they may not.</summary>
		public Func<bool> FuncMayKeepAftercare { get; set; }=() => true;
		///<summary>Which codes the aftercare is kept for: chosen in a small window over the one given; null when the user went back.</summary>
		public Func<IReadOnlyList<DocumentCode>,System.Windows.Forms.Form?,List<long>?> FuncPickCodes { get; set; }=FrmAftercareKeep.Pick;
		///<summary>The window the document was asked for in, which owns this one; null for none.</summary>
		public System.Windows.Forms.Form? FormOwner { get; set; }

		public DocumentWindowOptions(DocumentDraft documentDraft) {
			Draft=documentDraft;
		}
	}

	public partial class FrmDocumentDraft:FrmODBase {
		public const string TextPutInNote="Put in Claim Note";
		private const string _ticked="X";
		private readonly DocumentWindowOptions _options;
		private readonly DocumentDraft _draft;
		private DictationMarkLayer _markLayerDraft=null!;
		private DictationMarkLayer _markLayerAftercare=null!;
		private DictationMarkLayer _markLayerSources=null!;
		///<summary>The buttons shown now: the first at the far right, then to its left; and the one at the left.</summary>
		private List<WindowButton> _listButtons=new List<WindowButton>();
		private WindowButton? _buttonLeft;
		private Question? _question;
		private string _notice="";
		private bool _isNoticeGood;
		private bool _isSettingText;
		private bool _isClosing;
		private bool _isAnswered;
		private bool _isEnded;
		private List<DocumentCheck> _listChecks=new List<DocumentCheck>();
		private DictationDraftSpan? _spanShown;
		private int _indexQuote;

		private sealed class WindowButton {
			public string Text="";
			public Action Action=() => { };
			public bool IsEnabled=true;
		}

		///<summary>A question asked at the foot of the window, in place of the buttons.</summary>
		private sealed class Question {
			public string Text="";
			public List<WindowButton> ListButtons=new List<WindowButton>();
			public WindowButton? ButtonLeft;
		}

		public FrmDocumentDraft(DocumentWindowOptions documentWindowOptions) {
			_options=documentWindowOptions;
			_draft=documentWindowOptions.Draft;
			InitializeComponent();
			Load+=FrmDocumentDraft_Load;
			FormClosing+=FrmDocumentDraft_FormClosing;
			FormClosed+=(sender,e) => End();
			gridSources.CellClick+=gridSources_CellClick;
			gridSources.CellDoubleClick+=gridSources_CellDoubleClick;
			gridChecks.SelectionCommitted+=(sender,e) => ShowCheck();
			gridSources.SizeChanged+=(sender,e) => FillSources();
			gridChecks.SizeChanged+=(sender,e) => FillChecks();
			comboVisit.SelectionChangeCommitted+=comboVisit_SelectionChangeCommitted;
			textDraft.TextChanged+=textDraft_TextChanged;
			textAftercare.TextChanged+=textAftercare_TextChanged;
			textDraft.textBox.SelectionChanged+=textDraft_SelectionChanged;
			SizeChanged+=(sender,e) => {
				if(e.WidthChanged) {
					Draw();//the lines over the texts wrap anew
				}
			};
		}

		public DocumentDraft Draft {
			get {
				return _draft;
			}
		}

		///<summary>The window closed, however it did.</summary>
		public event Action? Ended;

		#region Opening
		private void FrmDocumentDraft_Load(object? sender,EventArgs e) {
			Lang.F(this);
			DrawTitle();
			labelPatient.Text=_options.PatientName;
			labelPatient.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			labelWhere.Text=_options.Where;
			if(_formFrame!=null) {//null when a test raises Load without a frame
				_formFrame.Owner=_options.FormOwner;
				_formFrame.MinimumSize=_formFrame.Size;
				_formFrame.FormClosing+=FormFrame_FormClosing;
				_formFrame.Disposed+=(sender2,e2) => End();//the owner was closed by force: no closing event comes
			}
			gridSources.BeginUpdate();
			gridSources.Columns.Add(new GridColumn("Use",34,HorizontalAlignment.Center));
			gridSources.Columns.Add(new GridColumn("What",200) { IsWidthDynamic=true });
			gridSources.Columns.Add(new GridColumn("Where",150));
			gridSources.EndUpdate();
			gridChecks.BeginUpdate();
			gridChecks.Columns.Add(new GridColumn("What",260) { IsWidthDynamic=true });
			gridChecks.Columns.Add(new GridColumn("Why",250));
			gridChecks.EndUpdate();
			_markLayerDraft=AddMarkLayer(textDraft);
			_markLayerAftercare=AddMarkLayer(textAftercare);
			_markLayerSources=AddMarkLayer(textSources);
			_draft.Changed+=Draw;
			Draw();
			_draft.Open();
		}

		private static DictationMarkLayer AddMarkLayer(TextBox textBox) {
			DictationMarkLayer dictationMarkLayer=new DictationMarkLayer(textBox.textBox);
			dictationMarkLayer.SetBinding(MarginProperty,new System.Windows.Data.Binding(nameof(Margin)) { Source=textBox });
			dictationMarkLayer.SetBinding(VisibilityProperty,new System.Windows.Data.Binding(nameof(Visibility)) { Source=textBox });
			System.Windows.Controls.Grid grid=(System.Windows.Controls.Grid)textBox.Parent;
			System.Windows.Controls.Grid.SetRow(dictationMarkLayer,System.Windows.Controls.Grid.GetRow(textBox));
			grid.Children.Add(dictationMarkLayer);
			return dictationMarkLayer;
		}
		#endregion Opening

		#region Drawing
		private void Draw() {
			if(_isClosing || !IsLoadedOnce) {
				return;
			}
			bool isWriting=_draft.State==DocumentDraftState.Writing;
			bool hasDraft=_draft.Main!=null;
			DrawTitle();
			DrawVisit();
			FillSources();
			SetText(textSources,_draft.Sources.Count==0 ? "" : _draft.TextSources);
			labelSources.Text=!hasDraft ? DocumentDraftTexts.SourceTitle : _draft.AreSourcesChanged ? DocumentDraftTexts.SourceChanged : DocumentDraftTexts.SourceTitleWritten;
			labelSources.Height=hasDraft ? 18 : 34;//one line, or two
			textSources.Margin=new Thickness(0,hasDraft ? 28 : 44,0,0);
			checkOwn.Visible=_draft.HasOwnAftercare;
			checkOwn.Text=DocumentDraftTexts.GetUseOwn(_draft.CodesWithoutOwn);
			checkOwn.Checked=_draft.IsOwnAftercareWanted;
			checkOwn.IsEnabled=!isWriting && _question==null;
			rowOwn.Height=new GridLength(_draft.HasOwnAftercare ? 28 : 0);
			DrawStatus(isWriting,hasDraft);
			textDraft.Visible=hasDraft;
			textDraft.ReadOnly=isWriting;
			textAftercare.ReadOnly=isWriting;
			if(hasDraft && SetText(textDraft,_draft.Main!.Text)) {
				ShowWords(null);
			}
			DrawAftercare(isWriting);
			DrawChecks();
			DrawLength();
			rowChange.Height=new GridLength(hasDraft ? 34 : 0);
			labelChange.Visible=hasDraft;
			textChange.Visible=hasDraft;
			textChange.ReadOnly=isWriting;
			butWriteAgain.Visible=hasDraft;
			butWriteAgain.IsEnabled=!isWriting && _question==null;
			DrawButtons();
		}

		///<summary>"Visit Summary, 12/8/2026 - Jane Sample": two visits of a patient can be open side by side.</summary>
		private void DrawTitle() {
			string title=DocumentDraftTexts.GetTitle(_draft.Kind);
			if(_draft.Kind==DocumentKind.VisitSummary && _draft.DateVisit!=default) {
				title+=", "+_draft.DateVisit.ToString("d",CultureInfo.CurrentCulture);
			}
			title=_options.PatientName=="" ? title : title+" - "+_options.PatientName;
			if(Text!=title) {
				Text=title;
			}
		}

		///<summary>Load has made the columns and layers; a size change before it draws nothing.</summary>
		private bool IsLoadedOnce {
			get {
				return _markLayerSources!=null;
			}
		}

		private void DrawVisit() {
			bool isShown=_draft.Kind==DocumentKind.VisitSummary;
			rowVisit.Height=new GridLength(isShown ? 29 : 0);
			labelVisit.Visible=isShown;
			comboVisit.Visible=isShown;
			comboVisit.IsEnabled=_draft.State==DocumentDraftState.Choosing || _draft.State==DocumentDraftState.ReadFailed;
			if(comboVisit.Items.Count!=_draft.Visits.Count) {
				comboVisit.Items.Clear();
				foreach(DateTime dateVisit in _draft.Visits) {
					comboVisit.Items.Add(dateVisit.ToString("d",CultureInfo.CurrentCulture),dateVisit);
				}
			}
			int index=_draft.Visits.ToList().IndexOf(_draft.DateVisit);
			if(comboVisit.SelectedIndex!=index) {
				comboVisit.SelectedIndex=index;
			}
		}

		private void DrawStatus(bool isWriting,bool hasDraft) {
			string text;
			bool isProblem=false;
			if(isWriting) {
				text=DocumentDraftTexts.Writing;
			}
			else if(_draft.Problem!="") {
				text=_draft.Problem;
				isProblem=true;
			}
			else if(hasDraft) {
				text=DocumentDraftTexts.GetDraftLine(_draft.GetChecks().Count);
			}
			else {
				text=_draft.GetWriteProblem();
				isProblem=_draft.State!=DocumentDraftState.Reading && text!="";
				text=text=="" ? DocumentDraftTexts.Choose : text;
			}
			labelStatus.Text=text;
			labelStatus.ColorText=UiTheme.GetColorWpf(isProblem ? EnumUiColor.Danger : EnumUiColor.Text);
			labelStatus.FontSize=hasDraft ? FontSize : UiTheme.FONT_SIZE_WPF_TITLE;
			labelStatus.Height=Math.Max(18,GetTextHeight(labelStatus));
			rowStatus.Height=new GridLength(labelStatus.Height+6);
		}

		///<summary>The height of a label's wrapped text at the width the right pane gives it.</summary>
		private double GetTextHeight(Label label) {
			double widthWindow=ActualWidth>0 ? ActualWidth : Width;
			double width=(widthWindow-16)*0.6-6;
			label.Height=double.NaN;
			label.InvalidateMeasure();
			label.Measure(new Size(Math.Max(50,width),double.PositiveInfinity));
			return Math.Ceiling(label.DesiredSize.Height);
		}

		private void DrawAftercare(bool isWriting) {
			bool isShown=_draft.Aftercare!=null;
			rowText.Height=new GridLength(5,GridUnitType.Star);
			rowAftercare.Height=new GridLength(isShown ? 4 : 0,GridUnitType.Star);
			labelAftercare.Visible=isShown;
			textAftercare.Visible=isShown;
			checkAftercare.Visible=isShown;
			butKeep.Visible=isShown;
			butTakeOut.Visible=isShown;
			if(!isShown) {
				return;
			}
			SetText(textAftercare,_draft.Aftercare!.Text);
			labelAftercare.Text=_draft.IsAftercareOwn ? DocumentDraftTexts.AftercareOwnTitle : DocumentDraftTexts.AftercareTitle;
			checkAftercare.Checked=_draft.IsAftercareTicked;
			checkAftercare.IsEnabled=!isWriting && _question==null;
			butKeep.Text=IsOwnUnchanged ? "Stop Using This" : "Use This Next Time";
			butKeep.IsEnabled=!isWriting && _question==null;
			butTakeOut.IsEnabled=!isWriting && _question==null;
		}

		private bool IsOwnUnchanged {
			get {
				return _draft.IsAftercareOwn && _draft.Aftercare!=null && _draft.Aftercare.Text==_draft.Aftercare.TextMade;
			}
		}

		///<summary>The characters of a narrative as the claim's note, and what its printed form shows.</summary>
		private void DrawLength() {
			bool isShown=_options.ClaimNote!=null && _draft.Main!=null;
			labelLength.Visible=isShown;
			textDraft.Margin=new Thickness(0,0,0,isShown ? 20 : 0);
			if(!isShown) {
				return;
			}
			ClaimNoteRoom claimNoteRoom=_options.ClaimNote!.Room;
			string note=ClaimNoteRoom.ToNote(textDraft.Text);
			bool isOver=note.Length>claimNoteRoom.Max;
			string text=note.Length.ToString(CultureInfo.CurrentCulture)+" of "+claimNoteRoom.Max.ToString(CultureInfo.CurrentCulture)+" characters";
			int countPrinted=isOver ? note.Length : claimNoteRoom.CountPrinted(note);
			if(isOver) {
				text+=": too long for the claim's note. Shorten it, or attach it.";
			}
			else if(countPrinted<note.Length) {
				text+=". The claim form prints the first "+countPrinted.ToString(CultureInfo.CurrentCulture)+".";
			}
			labelLength.Text=text;
			labelLength.ColorText=UiTheme.GetColorWpf(isOver || countPrinted<note.Length ? EnumUiColor.Danger : EnumUiColor.TextSecondary);
		}

		///<summary>Another text, not the user's typing: Undo does not bring back the one before. False when it is there already.</summary>
		private bool SetText(TextBox textBox,string text) {
			if(textBox.Text==text) {
				return false;
			}
			_isSettingText=true;
			try {
				textBox.textBox.IsUndoEnabled=false;
				textBox.Text=text;
				textBox.textBox.IsUndoEnabled=true;
			}
			finally {
				_isSettingText=false;
			}
			return true;
		}

		private void FillSources() {
			if(!IsLoadedOnce) {
				return;
			}
			int indexSelected=gridSources.GetSelectedIndex();
			gridSources.BeginUpdate();
			gridSources.ListGridRows.Clear();
			foreach(DocumentSource documentSource in _draft.Sources) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(documentSource.IsTicked ? _ticked : "");
				gridRow.Cells.Add(documentSource.What);
				gridRow.Cells.Add(documentSource.From);
				gridSources.ListGridRows.Add(gridRow);
			}
			gridSources.EndUpdate();
			if(indexSelected>=0 && indexSelected<_draft.Sources.Count) {
				gridSources.SetSelected(indexSelected);
			}
		}

		private void DrawChecks() {
			List<DocumentCheck> listChecks=_draft.GetChecks();
			SetMarks(_markLayerDraft,listChecks,false);
			SetMarks(_markLayerAftercare,listChecks,true);
			bool isSame=listChecks.Select(x => (x.What,x.Why,x.IsInAftercare)).SequenceEqual(_listChecks.Select(x => (x.What,x.Why,x.IsInAftercare)));
			_listChecks=listChecks;
			bool canConfirm=listChecks.Any(x => x.CanConfirm);
			gridChecks.Visible=listChecks.Count>0;
			butConfirm.Visible=canConfirm;
			gridChecks.Margin=new Thickness(0,6,canConfirm ? 82 : 0,0);
			rowChecks.Height=new GridLength(listChecks.Count>0 ? 3 : 0,GridUnitType.Star);
			if(!isSame || gridChecks.ListGridRows.Count!=listChecks.Count) {
				FillChecks();
			}
			butConfirm.IsEnabled=_question==null && _draft.State==DocumentDraftState.Written && GetCheckSelected()?.CanConfirm==true;
		}

		private static void SetMarks(DictationMarkLayer dictationMarkLayer,List<DocumentCheck> listChecks,bool isInAftercare) {
			List<DocumentCheck> listHere=listChecks.Where(x => x.Length>0 && x.IsInAftercare==isInAftercare).ToList();
			//A blank or a dose in a sentence that is marked itself is not tinted twice.
			dictationMarkLayer.SetMarks(listHere.Where(x => x.Kind==DocumentCheckKind.NotFound || !listHere.Any(y => y.Kind==DocumentCheckKind.NotFound && x.Start>=y.Start
				&& x.Start+x.Length<=y.Start+y.Length)).Select(x => (x.Start,x.Length)).ToList());
		}

		private void FillChecks() {
			if(!IsLoadedOnce) {
				return;
			}
			int indexSelected=gridChecks.GetSelectedIndex();
			gridChecks.BeginUpdate();
			gridChecks.ListGridRows.Clear();
			foreach(DocumentCheck documentCheck in _listChecks) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(documentCheck.What);
				gridRow.Cells.Add(documentCheck.Why);
				gridChecks.ListGridRows.Add(gridRow);
			}
			gridChecks.EndUpdate();
			if(indexSelected>=0 && indexSelected<_listChecks.Count) {
				gridChecks.SetSelected(indexSelected);
			}
		}

		private DocumentCheck? GetCheckSelected() {
			return _listChecks.ElementAtOrDefault(gridChecks.GetSelectedIndex());
		}
		#endregion Drawing

		#region Buttons
		private void DrawButtons() {
			_buttonLeft=null;
			_listButtons=new List<WindowButton>();
			string message=_notice;
			bool isGood=_isNoticeGood;
			if(_question!=null) {
				message=_question.Text;
				isGood=true;
				_buttonLeft=_question.ButtonLeft;
				_listButtons=_question.ListButtons;
			}
			else if(_draft.State==DocumentDraftState.Writing) {
				_buttonLeft=new WindowButton { Text="Stop",Action=_draft.StopWriting };
				message="";
			}
			else if(_draft.Main==null) {
				_listButtons.Add(new WindowButton { Text="Write",Action=() => _draft.Write(),IsEnabled=_draft.GetWriteProblem()=="" });
			}
			else {
				_buttonLeft=new WindowButton { Text="Throw Away",Action=Close };
				if(_options.ClaimNote!=null) {
					_listButtons.Add(new WindowButton { Text=TextPutInNote,Action=PutInNote,
						IsEnabled=ClaimNoteRoom.ToNote(textDraft.Text).Length<=_options.ClaimNote.Room.Max });
				}
				_listButtons.AddRange(_options.ListUses.Select(x => new WindowButton { Text=x.Text,Action=() => Use(x) }));
			}
			SetButton(butFirst,_listButtons.ElementAtOrDefault(0));
			SetButton(butSecond,_listButtons.ElementAtOrDefault(1));
			SetButton(butThird,_listButtons.ElementAtOrDefault(2));
			SetButton(butLeft,_buttonLeft);
			labelMessage.Text=message;
			labelMessage.Visible=message!="";
			labelMessage.ColorText=UiTheme.GetColorWpf(isGood ? EnumUiColor.Text : EnumUiColor.Danger);
			labelMessage.Margin=new Thickness(butLeft.Visible ? 120 : 8,0,8+126*Math.Max(1,_listButtons.Count),6);
		}

		private static void SetButton(Button button,WindowButton? windowButton) {
			button.Visible=windowButton!=null;
			if(windowButton!=null) {
				button.Text=windowButton.Text;
				button.IsEnabled=windowButton.IsEnabled;
			}
		}

		private void butFirst_Click(object? sender,EventArgs e) {
			Press(_listButtons.ElementAtOrDefault(0));
		}

		private void butSecond_Click(object? sender,EventArgs e) {
			Press(_listButtons.ElementAtOrDefault(1));
		}

		private void butThird_Click(object? sender,EventArgs e) {
			Press(_listButtons.ElementAtOrDefault(2));
		}

		private void butLeft_Click(object? sender,EventArgs e) {
			Press(_buttonLeft);
		}

		private void Press(WindowButton? windowButton) {
			if(windowButton!=null && windowButton.IsEnabled) {
				if(_question==null) {
					_notice="";
				}
				windowButton.Action();
			}
		}

		///<summary>Presses the button of this text at the foot, as a click does; false when it is not there or off (the tests).</summary>
		public bool Press(string text) {
			WindowButton? windowButton=_listButtons.Append(_buttonLeft).FirstOrDefault(x => x!=null && x.Text==text && x.IsEnabled);
			Press(windowButton);
			return windowButton!=null;
		}

		private void Ask(string text,WindowButton? buttonLeft,params WindowButton[] arrayButtons) {
			_question=new Question { Text=text,ButtonLeft=buttonLeft,ListButtons=arrayButtons.ToList() };
			Draw();
		}

		private void EndQuestion() {
			_question=null;
			Draw();
		}

		public void Notice(string text,bool isGood=false) {
			_notice=text;
			_isNoticeGood=isGood;
			Draw();
		}

		///<summary>Whether the text may go out: says why not, and asks once about sentences still marked (actionAgain then goes on).</summary>
		private bool MayUse(Action actionAgain) {
			string problem=_draft.GetUseProblem();
			if(problem!="") {
				Notice(problem);
				return false;
			}
			string ask=_draft.TakeAskOnUse();
			if(ask=="") {
				return true;
			}
			Ask(ask,null,new WindowButton { Text="Go Back",Action=EndQuestion },new WindowButton { Text="Use It",Action=() => {
				EndQuestion();
				actionAgain();
			} });
			return false;
		}

		private void Use(DocumentUse documentUse) {
			if(!MayUse(() => Use(documentUse))) {
				return;
			}
			Finish(documentUse.FuncUse(_draft.GetText(),_formFrame));
		}

		private void Finish(DocumentUseResult documentUseResult) {
			if(_isClosing) {
				return;//closed while a window over it was open
			}
			if(documentUseResult.IsUsed) {
				_draft.MarkUsed();
			}
			if(documentUseResult.IsUsed && documentUseResult.IsClosing) {
				CloseNow();
				return;
			}
			Notice(documentUseResult.Message,documentUseResult.IsUsed);
		}

		///<summary>Into the claim's note, which may have words of its own already.</summary>
		private void PutInNote() {
			if(!MayUse(PutInNote)) {
				return;
			}
			string note=ClaimNoteRoom.ToNote(_draft.GetText());
			string noteBefore=_options.ClaimNote!.FuncGet().Trim();
			if(noteBefore=="" || noteBefore==note) {
				SetNote(note);
				return;
			}
			string noteBoth=noteBefore+" "+note;
			int countOver=noteBoth.Length-_options.ClaimNote.Room.Max;
			Ask("The claim's note has words already."+(countOver<=0 ? "" : " With them it would be "+countOver.ToString(CultureInfo.CurrentCulture)+" characters too long."),null,
				new WindowButton { Text="Add After Them",Action=() => SetNote(noteBoth),IsEnabled=countOver<=0 },
				new WindowButton { Text="Replace Them",Action=() => SetNote(note) },new WindowButton { Text="Go Back",Action=EndQuestion });
		}

		private void SetNote(string note) {
			_question=null;
			string problem=_options.ClaimNote!.FuncSet(note);
			Finish(problem=="" ? DocumentUseResult.Used("",isClosing:true) : DocumentUseResult.NotUsed(problem));
		}
		#endregion Buttons

		#region What the user does
		private void gridSources_CellClick(object? sender,GridClickEventArgs e) {
			if(e.Col==0) {
				ToggleSource(e.Row);
			}
		}

		private void gridSources_CellDoubleClick(object? sender,GridClickEventArgs e) {
			if(e.Col!=0) {
				ToggleSource(e.Row);
			}
		}

		private void ToggleSource(int index) {
			if(_question==null && index>=0 && index<_draft.Sources.Count) {
				_notice="";
				_draft.Tick(index,!_draft.Sources[index].IsTicked);
			}
		}

		private void comboVisit_SelectionChangeCommitted(object? sender,EventArgs e) {
			if(comboVisit.SelectedIndex>=0 && comboVisit.SelectedIndex<_draft.Visits.Count) {
				_draft.SetVisit(_draft.Visits[comboVisit.SelectedIndex]);
			}
		}

		private void checkOwn_Click(object? sender,EventArgs e) {
			_draft.SetOwnAftercareWanted(checkOwn.Checked==true);
		}

		private void butWriteAgain_Click(object? sender,EventArgs e) {
			_notice="";
			if(_draft.IsCorrected) {
				Ask(DocumentDraftTexts.AskWriteAgain,null,new WindowButton { Text="Write Again",Action=() => {
					_question=null;
					WriteAgain();
				} },new WindowButton { Text="Go Back",Action=EndQuestion });
				return;
			}
			WriteAgain();
		}

		private void WriteAgain() {
			_draft.Write(textChange.Text);
		}

		private void textDraft_TextChanged(object? sender,EventArgs e) {
			if(_isSettingText || _isClosing) {
				return;
			}
			_draft.SetMain(textDraft.Text);
			DrawTyped();
			_markLayerDraft.SetNow(_spanShown?.Start??0,_spanShown?.Length??0);//its words moved
		}

		private void textAftercare_TextChanged(object? sender,EventArgs e) {
			if(_isSettingText || _isClosing) {
				return;
			}
			_draft.SetAftercare(textAftercare.Text);
			butKeep.Text=IsOwnUnchanged ? "Stop Using This" : "Use This Next Time";
			DrawTyped();
		}

		///<summary>What typing changes; the texts themselves are not touched.</summary>
		private void DrawTyped() {
			_notice="";
			DrawStatus(false,true);
			DrawChecks();
			DrawLength();
			if(_question==null) {
				DrawButtons();
			}
		}

		///<summary>The cursor went to another sentence: the words its paragraph rests on are shown in what it was written from.</summary>
		private void textDraft_SelectionChanged(object sender,RoutedEventArgs e) {
			if(_isSettingText || _isClosing || textDraft.SelectionLength>0) {
				return;
			}
			DictationDraftSpan? dictationDraftSpan=_draft.FindAt(textDraft.SelectionStart);
			if(dictationDraftSpan!=_spanShown) {
				ShowWords(dictationDraftSpan);
			}
		}

		///<summary>A line of the list: its words in the text; pressed again, the next words they rest on.</summary>
		private void ShowCheck() {
			DocumentCheck? documentCheck=GetCheckSelected();
			butConfirm.IsEnabled=_question==null && documentCheck?.CanConfirm==true && _draft.State==DocumentDraftState.Written;
			if(documentCheck==null || documentCheck.Length==0) {
				return;
			}
			TextBox textBox=documentCheck.IsInAftercare ? textAftercare : textDraft;
			_isSettingText=true;//not the user's cursor
			try {
				Select(textBox,documentCheck.Start,documentCheck.Length);
			}
			finally {
				_isSettingText=false;
			}
			_markLayerAftercare.SetNow(documentCheck.IsInAftercare ? documentCheck.Start : 0,documentCheck.IsInAftercare ? documentCheck.Length : 0);
			if(documentCheck.Kind!=DocumentCheckKind.NotFound && !documentCheck.IsInAftercare) {
				_spanShown=null;
				_markLayerDraft.SetNow(documentCheck.Start,documentCheck.Length);
				return;
			}
			ShowWords(documentCheck.IsInAftercare ? null : _draft.FindAt(documentCheck.Start));
		}

		private void ShowWords(DictationDraftSpan? dictationDraftSpan) {
			bool isAgain=dictationDraftSpan!=null && dictationDraftSpan==_spanShown;
			_spanShown=dictationDraftSpan;
			_markLayerDraft.SetNow(dictationDraftSpan?.Start??0,dictationDraftSpan?.Length??0);
			if(dictationDraftSpan==null || dictationDraftSpan.Quotes.Count==0) {
				textSources.Select(0,0);
				_markLayerSources.SetNow(0,0);
				return;
			}
			_indexQuote=isAgain ? (_indexQuote+1)%dictationDraftSpan.Quotes.Count : 0;
			DictationQuote dictationQuote=dictationDraftSpan.Quotes[_indexQuote];
			if(dictationQuote.Start+dictationQuote.Length>textSources.Text.Length) {
				return;
			}
			Select(textSources,dictationQuote.Start,dictationQuote.Length);
			_markLayerSources.SetNow(dictationQuote.Start,dictationQuote.Length);
		}

		private static void Select(TextBox textBox,int start,int length) {
			textBox.Select(start,length);
			int line=textBox.textBox.GetLineIndexFromCharacterIndex(start);
			if(line>=0) {
				textBox.textBox.ScrollToLine(line);
			}
		}

		private void butConfirm_Click(object? sender,EventArgs e) {
			DocumentCheck? documentCheck=GetCheckSelected();
			if(documentCheck?.CanConfirm==true) {
				_notice="";
				_draft.Confirm(documentCheck);
			}
		}

		private void checkAftercare_Click(object? sender,EventArgs e) {
			_notice="";
			_draft.TickAftercare(checkAftercare.Checked==true);
		}

		private void butTakeOut_Click(object? sender,EventArgs e) {
			_notice="";
			_draft.TakeOutAftercare();
		}

		///<summary>The aftercare as reviewed becomes the practice's own for the procedures chosen; one that is the practice's own already is no longer
		///used.</summary>
		private void butKeep_Click(object? sender,EventArgs e) {
			_notice="";
			if(!_options.FuncMayKeepAftercare()) {
				return;
			}
			if(IsOwnUnchanged) {
				Ask("Stop using the practice's own text for these procedures? The next visit summaries get a drafted one again.",null,
					new WindowButton { Text="Stop Using It",Action=() => {
						EndQuestion();
						_draft.ForgetAftercare((isDone,text) => Notice(text,isDone));
					} },new WindowButton { Text="Go Back",Action=EndQuestion });
				return;
			}
			//A problem of the text is said before the procedures are asked for.
			string problem=_draft.GetKeepProblem(_draft.Codes.Take(1).Select(x => x.CodeNum).ToList());
			if(problem!="") {
				Notice(problem);
				return;
			}
			List<long>? listCodeNums=_options.FuncPickCodes(_draft.Codes,_formFrame);
			if(listCodeNums==null || _isClosing) {
				return;
			}
			problem=_draft.GetKeepProblem(listCodeNums);
			if(problem!="") {
				Notice(problem);
				return;
			}
			_draft.KeepAftercare(listCodeNums,(isDone,text) => Notice(text,isDone));
		}
		#endregion What the user does

		#region Closing
		///<summary>A text that went nowhere as it stands now is in the window, or is being written.</summary>
		public bool HasUnusedText {
			get {
				return _draft.HasUnusedText;
			}
		}

		///<summary>Closes without a question.</summary>
		public void CloseNow() {
			if(_isClosing) {
				return;
			}
			_isClosing=true;
			_isAnswered=true;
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

		///<summary>Windows shuts down: nothing asks.</summary>
		private void FormFrame_FormClosing(object? sender,System.Windows.Forms.FormClosingEventArgs e) {
			if(e.CloseReason==System.Windows.Forms.CloseReason.WindowsShutDown || e.CloseReason==System.Windows.Forms.CloseReason.TaskManagerClosing) {
				_isClosing=true;
				e.Cancel=false;
			}
		}

		private void FrmDocumentDraft_FormClosing(object? sender,CancelEventArgs e) {
			if(_isAnswered || !_draft.HasUnusedCorrections) {
				_isClosing=true;
				return;
			}
			e.Cancel=true;
			Ask(DocumentDraftTexts.AskChanges,new WindowButton { Text="Close",Action=CloseNow },new WindowButton { Text="Go Back",Action=EndQuestion });
		}

		private void End() {
			if(_isEnded) {
				return;
			}
			_isEnded=true;
			_isClosing=true;
			_draft.Changed-=Draw;
			_draft.Close();
			Ended?.Invoke();
		}
		#endregion Closing
	}
}

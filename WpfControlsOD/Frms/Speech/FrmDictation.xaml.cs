// SCRIBE-1c (docs/specs/scribe-1-dictation.md, section 2; port note SCRIBE-1c): the Dictation window. It draws what DictationJobFlow says (the state,
// its text, its buttons) and passes the presses on; what happens is the flow's and the host's (DictationHost). One ordinary window, not modal, owned
// by the window dictation was started from. The button at the left throws something away and stands alone, so a gloved finger aiming at the default
// button at the right cannot hit it; it asks first, in this window (no box in front of a recording that goes on). Esc and X close, and ask while a
// recording is under way. The window's title and texts name the patient; nothing here is logged. What it shows of drafts while the practice has them on
// (SCRIBE-3) is in FrmDictation.Drafts.cs; Play, and from a place in the text, in FrmDictation.Passages.cs.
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
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What a Dictation window is opened with. The host fills it.</summary>
	public sealed class DictationWindowOptions {
		public DictationJobFlow Flow { get; }
		public string PatientName { get; set; }="";
		///<summary>"Group note, 12/21/2026".</summary>
		public string Where { get; set; }="";
		///<summary>Who can be chosen as speaking, ProvNum and name; empty when the API takes no speaking provider: the line is then not shown.</summary>
		public List<KeyValuePair<long,string>> ListSpeakers { get; set; }=new List<KeyValuePair<long,string>>();
		///<summary>False when the note cannot be opened (its record is gone): Copy Text instead of Add to Note.</summary>
		public bool CanAddToNote { get; set; }=true;
		///<summary>SCRIBE-2b: an exam for the tooth chart: Add to List instead of Add to Note.</summary>
		public bool IsForExam { get; set; }
		///<summary>Puts the corrected text into the note; "" when it did, else why not.</summary>
		public Func<string,string> FuncAddToNote { get; set; }=x => "";
		public Action ActionDictateAgain { get; set; }=() => { };
		///<summary>SCRIBE-3: As Dictated, Summary and Filled Template; null while the practice has drafts off.</summary>
		public DictationDrafts? Drafts { get; set; }
		///<summary>SCRIBE-4b: the lines made of the text, for the Chart's list or the window it was dictated in; null for a note and for an exam.</summary>
		public DictationListDraft? ListDraft { get; set; }
		///<summary>SCRIBE-4b: puts those lines where they belong; "" when it did, else why not.</summary>
		public Func<string> FuncAddLines { get; set; }=() => "";
		///<summary>SCRIBE-3: the user picks an auto note to fill, in a blocking window over the one given; null when they did not.</summary>
		public Func<System.Windows.Forms.Form?,AutoNote?> FuncPickTemplate { get; set; }=x => null;
		///<summary>The user's own corrections of this dictation kept from a window that closed without them, "" for none; asked once, with the text.
		///</summary>
		public Func<string> FuncTakeCorrection { get; set; }=() => "";
		///<summary>For Play; null when this computer plays nothing (tests).</summary>
		public ICommSoundOutput? SoundOutput { get; set; }
		///<summary>Which passage is heard goes by it.</summary>
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;
		///<summary>The key, with its Ctrl and Shift, that also stops and sends (Setup > Chart > Dictation, This Computer); None for none.</summary>
		public System.Windows.Forms.Keys KeyDictate { get; set; }
		///<summary>The window dictation was started from, which owns this one; null for none.</summary>
		public System.Windows.Forms.Form? FormOwner { get; set; }
		///<summary>The note box on the screen, never covered where the screen has room; empty for none.</summary>
		public System.Drawing.Rectangle RectangleNote { get; set; }

		public DictationWindowOptions(DictationJobFlow dictationJobFlow) {
			Flow=dictationJobFlow;
		}
	}

	///<summary>The Dictation window as its host sees it; a fake in the host's tests.</summary>
	public interface IDictationWindow {
		///<summary>The window closed, however it did.</summary>
		event Action? Ended;
		///<summary>The text was corrected here and is nowhere else: not in the note yet, nor copied.</summary>
		bool HasCorrectedText { get; }
		///<summary>The text as it is in the window.</summary>
		string CorrectedText { get; }
		///<summary>Asks what to do with the recording under way: Send, Throw Away, or keep on.</summary>
		void AskOnClose();
		void BringForward();
		///<summary>Closes without a question; what the flow holds is ended first.</summary>
		void CloseNow();
		///<summary>Who speaks was found after the window opened.</summary>
		void RefreshSpeaker();
		///<summary>Says something beside the state, until the state changes.</summary>
		void Notice(string text);
	}

	public partial class FrmDictation:FrmODBase,IDictationWindow {
		///<summary>Less than this said is thrown away without a question.</summary>
		public static readonly TimeSpan LengthThrownAwayUnasked=TimeSpan.FromSeconds(10);
		///<summary>A level this many decibels below full scale draws an empty bar, as Setup's test does: quiet speech then still shows.</summary>
		private const double _decibelsEmpty=60;
		private readonly DictationWindowOptions _options;
		private readonly DictationJobFlow _flow;
		private readonly DictationDrafts? _drafts;
		private readonly DispatcherTimer _dispatcherTimer=new DispatcherTimer(DispatcherPriority.Normal) { Interval=TimeSpan.FromMilliseconds(100) };
		///<summary>The buttons shown now: the first at the far right (Enter), then to its left; and the one at the left.</summary>
		private List<DictationWindowButton> _listButtons=new List<DictationWindowButton>();
		private DictationWindowButton? _buttonLeft;
		private DictationQuestion? _question;
		private DictationFlowState _stateDrawn=DictationFlowState.New;
		private string _textFlow="";
		private string _notice="";
		private bool _isPlaying;
		private bool _isClosing;
		private bool _isAnswered;
		private bool _isEnded;
		///<summary>The text last copied: closing then loses nothing.</summary>
		private string _textCopied="";
		///<summary>The user said to close without their corrections.</summary>
		private bool _areChangesDropped;
		///<summary>The dictation was closed on another computer while its text was corrected here: the text stays, to be copied.</summary>
		private bool _isTextKept;

		public FrmDictation(DictationWindowOptions dictationWindowOptions) {
			_options=dictationWindowOptions;
			_flow=dictationWindowOptions.Flow;
			_drafts=dictationWindowOptions.Drafts;
			InitializeComponent();
			InitializeDrafts();
			InitializePassages();
			InitializeListDraft();
			Load+=FrmDictation_Load;
			FormClosing+=FrmDictation_FormClosing;
			FormClosed+=FrmDictation_FormClosed;
			KeyDown+=FrmDictation_KeyDown;
			PreviewKeyDown+=FrmDictation_PreviewKeyDown;
			comboSpeaking.SelectionChangeCommitted+=comboSpeaking_SelectionChangeCommitted;
			_dispatcherTimer.Tick+=(sender,e) => TickNow();
			EscClosesWindow=false;//handled here: Esc also takes back a question
		}

		///<summary>A button of a state.</summary>
		private sealed class DictationWindowButton {
			public string Text="";
			public Action Action=() => { };
			public bool IsEnabled=true;
			public string ToolTip="";
			///<summary>Of the button at the left alone: wide enough for a sentence.</summary>
			public bool IsWide;
		}

		///<summary>A question asked in the window, over the state.</summary>
		private sealed class DictationQuestion {
			public string Text="";
			public List<DictationWindowButton> ListButtons=new List<DictationWindowButton>();
			public DictationWindowButton? ButtonLeft;
			///<summary>The question is dropped when the state is another one by then.</summary>
			public DictationFlowState State;
		}

		public bool HasCorrectedText {
			get {
				return (_flow.State==DictationFlowState.Ready || _isTextKept) && !_areChangesDropped && (_drafts!=null ? _drafts.HasCorrections(_textCopied)
					: textTranscript.Text!=_textFlow && textTranscript.Text!=_textCopied);
			}
		}

		public string CorrectedText {
			get {
				return textTranscript.Text;
			}
		}

		public DictationJobFlow Flow {
			get {
				return _flow;
			}
		}

		#region Opening
		private void FrmDictation_Load(object? sender,EventArgs e) {
			Lang.F(this);
			SetTexts();
			if(_formFrame!=null) {//null when a test raises Load without a frame
				_formFrame.Owner=_options.FormOwner;
				_formFrame.StartPosition=System.Windows.Forms.FormStartPosition.Manual;
				_formFrame.MinimumSize=_formFrame.Size;
				_formFrame.FormClosing+=FormFrame_FormClosing;
				_formFrame.Disposed+=(sender2,e2) => End();//the owner was closed by force: no closing event comes
				if(_options.FormOwner!=null) {
					System.Drawing.Rectangle rectangleArea=System.Windows.Forms.Screen.FromControl(_options.FormOwner).WorkingArea;
					_formFrame.Bounds=DictationWindowPlace.Get(_formFrame.Size,_options.FormOwner.Bounds,_options.RectangleNote,rectangleArea,ScaleFormValue(4));
				}
				_rectangleOpened=_formFrame.Bounds;
			}
			_flow.Changed+=Draw;
			if(_drafts!=null) {
				_drafts.Changed+=Draw;
			}
			if(_listDraft!=null) {
				_listDraft.Changed+=Draw;
			}
			_dispatcherTimer.Start();
			Draw();
		}

		///<summary>The patient, the place, the speakers, the colours and fonts.</summary>
		private void SetTexts() {
			Text=_options.PatientName=="" ? "Dictation" : "Dictation - "+_options.PatientName;
			labelPatient.Text=_options.PatientName;
			labelPatient.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			labelWhere.Text=_options.Where;
			labelTime.FontSize=UiTheme.FONT_SIZE_WPF_DISPLAY;
			labelStatus.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;//read from the chair, not from the desk
			borderLevel.BorderBrush=UiTheme.GetBrushWpf(EnumUiColor.Stroke);
			borderLevel.Background=UiTheme.GetBrushWpf(EnumUiColor.SurfaceSubtle);
			borderLevelFill.Background=UiTheme.GetBrushWpf(EnumUiColor.Accent);
			foreach(KeyValuePair<long,string> keyValuePair in _options.ListSpeakers) {
				comboSpeaking.Items.Add(keyValuePair.Value,keyValuePair.Key);
			}
			System.Windows.Controls.ToolTipService.SetShowOnDisabled(butThird,true);
		}

		public void RefreshSpeaker() {
			Draw();
		}
		#endregion Opening

		#region Drawing
		private void Draw() {
			if(_isClosing) {
				return;
			}
			if(_flow.State==DictationFlowState.Closed) {
				CloseNow();
				return;
			}
			bool isNewState=_flow.State!=_stateDrawn;
			if(isNewState) {
				_notice="";
				_stateDrawn=_flow.State;
				if(_flow.State!=DictationFlowState.Ready) {
					StopPlaying();
				}
			}
			if(_question!=null && _question.State!=_flow.State) {
				_question=null;//the recording ended meanwhile
			}
			DrawText();
			FollowPassages();
			SetButtons();
			bool isQuestion=_question!=null;
			bool isRecording=_flow.State==DictationFlowState.Recording;
			bool isReady=(_flow.State==DictationFlowState.Ready || _isTextKept) && !isQuestion;
			ellipseRecording.Visibility=isRecording ? Visibility.Visible : Visibility.Collapsed;
			ellipseRecording.Fill=UiTheme.GetBrushWpf(_flow.IsPaused ? EnumUiColor.TextDisabled : EnumUiColor.Danger);
			labelTime.Visible=isRecording;
			borderLevel.Visibility=isRecording ? Visibility.Visible : Visibility.Collapsed;
			DrawTimeAndLevel();
			gridPanes.Visibility=isReady ? Visibility.Visible : Visibility.Collapsed;
			textTranscript.Visible=isReady;
			labelStatus.Visible=!isReady;
			labelStatus.Margin=new Thickness(8,isRecording ? 144 : 92,8,48);
			labelStatus.Text=GetStatus();
			bool isWarning=!isQuestion && isRecording && (_flow.StatusText==DictationTexts.NoSound || _flow.StatusText==DictationTexts.LimitNear);
			labelStatus.ColorText=UiTheme.GetColorWpf(isWarning ? EnumUiColor.Danger : EnumUiColor.Text);
			string problem=_notice!="" ? _notice : _isTextKept ? _flow.StatusText+" "+DictationTexts.ChangesHere : _flow.Problem;
			labelProblem.Text=problem;
			bool isCopied=problem==DictationTexts.Copied || problem==DictationTexts.CopiedOnly;
			labelProblem.ColorText=UiTheme.GetColorWpf(isCopied ? EnumUiColor.Text : EnumUiColor.Danger);
			labelProblem.Visible=problem!="" && !isQuestion;
			gridPanes.Margin=new Thickness(8,_listDraft!=null ? DrawListDraft(isReady) : DrawDrafts(isReady),8,problem=="" ? 48 : 88);
			DrawPassage();
			DrawSpeaker();
			labelLength.Visible=!isRecording && _flow.Length>TimeSpan.Zero;
			labelLength.Text=GetLength();
		}

		///<summary>The dictation's text, once; then the user's corrections of it. When it was closed on another computer while they corrected it, theirs
		///stay.</summary>
		private void DrawText() {
			if(_drafts!=null) {
				DrawTextOfDrafts(_drafts);
				return;
			}
			if(_flow.Text==_textFlow || _isTextKept) {
				return;
			}
			if(_flow.State==DictationFlowState.Failed && textTranscript.Text!=_textFlow) {
				_isTextKept=true;
				return;
			}
			_textFlow=_flow.Text;
			textTranscript.Text=_textFlow;
			string textCorrection=_textFlow=="" ? "" : _options.FuncTakeCorrection();
			if(textCorrection!="") {
				textTranscript.Text=textCorrection;
			}
		}

		private void DrawTimeAndLevel() {
			string time=DictationTexts.FormatLength(_flow.Length);
			if(labelTime.Text!=time) {
				labelTime.Text=time;
			}
			double decibels=_flow.Level<=0 ? -_decibelsEmpty : 20*Math.Log10(_flow.Level);
			double part=Math.Max(0,Math.Min(1,1+decibels/_decibelsEmpty));
			borderLevelFill.Width=part*Math.Max(0,borderLevel.ActualWidth-2);
		}

		///<summary>Who speaks: a list until the recording is sent, then their name; nothing where the API takes no speaking provider.</summary>
		private void DrawSpeaker() {
			long provNum=_flow.Job?.ProvNum??_flow.ProvNum;
			int index=_options.ListSpeakers.FindIndex(x => x.Key==provNum);
			//A dictation that is gone, or a button that was refused, has nothing left to send for anyone.
			bool canSend=_flow.State!=DictationFlowState.Failed || (_flow.Actions & (DictationActions.Retry | DictationActions.DictateAgain))!=0;
			bool canChoose=_options.ListSpeakers.Count>0 && _flow.Job==null && canSend && (_flow.State==DictationFlowState.New || _flow.State==DictationFlowState.Opening
				|| _flow.State==DictationFlowState.Recording || _flow.State==DictationFlowState.Interrupted || _flow.State==DictationFlowState.Failed);
			index=canSend ? index : -1;
			labelSpeaking.Visible=canChoose || index>=0;
			comboSpeaking.Visible=canChoose;
			labelLength.Width=canChoose ? 100 : 220;//beside the list only the length is said
			labelSpeaker.Visible=!canChoose && index>=0;
			labelSpeaker.Text=index<0 ? "" : _options.ListSpeakers[index].Value;
			if(comboSpeaking.SelectedIndex!=index) {
				comboSpeaking.SelectedIndex=index;
			}
		}

		private string GetLength() {
			string length=DictationTexts.FormatLength(_flow.Length)+" long";
			if(_flow.Job==null) {
				return length;
			}
			DateTime dateTimeRecorded=_flow.Job.DateTimeCreated.LocalDateTime;
			return "Recorded "+dateTimeRecorded.ToString(dateTimeRecorded.Date==DateTime.Today ? "t" : "g",System.Globalization.CultureInfo.CurrentCulture)+", "+length;
		}

		private string GetStatus() {
			if(_question!=null) {
				return _question.Text;
			}
			switch(_flow.State) {
				case DictationFlowState.New:
					return DictationTexts.Starting;
				case DictationFlowState.Recording:
					return _flow.IsPaused && _flow.StatusText=="" ? "Paused" : _flow.StatusText;
				case DictationFlowState.Waiting:
					return (_flow.IsStoppedAtLimit ? DictationTexts.StoppedAtLimit+" " : "")+_flow.StatusText+"\r\n\r\n"+DictationTexts.YouCanClose;
			}
			return _flow.StatusText;
		}

		private void TickNow() {
			if(_isClosing) {
				return;
			}
			_flow.Tick();
			if(_isClosing) {
				return;
			}
			if(_flow.State==DictationFlowState.Recording) {
				DrawTimeAndLevel();
			}
			if(_isPlaying) {
				DrawPassage();
			}
			KeepEnabled();
		}
		#endregion Drawing

		#region Buttons
		private void SetButtons() {
			_buttonLeft=null;
			_listButtons=new List<DictationWindowButton>();
			if(_question!=null) {
				_buttonLeft=_question.ButtonLeft;
				_listButtons=_question.ListButtons;
			}
			else {
				FillButtons();
			}
			SetButton(butFirst,_listButtons.ElementAtOrDefault(0));
			SetButton(butSecond,_listButtons.ElementAtOrDefault(1));
			SetButton(butThird,_listButtons.ElementAtOrDefault(2));
			SetButton(butLeft,_buttonLeft);
			butLeft.Width=_buttonLeft!=null && _buttonLeft.IsWide ? 176 : 104;
		}

		private static void SetButton(Button button,DictationWindowButton? dictationWindowButton) {
			button.Visible=dictationWindowButton!=null;
			if(dictationWindowButton==null) {
				return;
			}
			button.Text=dictationWindowButton.Text;
			button.IsEnabled=dictationWindowButton.IsEnabled;
			button.ToolTip=null;
			if(dictationWindowButton.ToolTip!="") {
				button.ToolTipText=dictationWindowButton.ToolTip;
			}
		}

		///<summary>The state's buttons (section 2), the default one first.</summary>
		private void FillButtons() {
			DictationActions actions=_flow.Actions;
			if(_flow.State==DictationFlowState.Ready) {//always the same four; while one of them works the others are off
				bool isOn=!_flow.IsBusy;
				_listButtons.Add(_listDraft!=null ? GetListButton(isOn) : _options.CanAddToNote ? new DictationWindowButton { Text=_options.IsForExam ? "Add to List" : IsDictatedInstead ? "Add as Dictated"
						: "Add to Note",Action=AddToNote,
						IsEnabled=isOn }
					: new DictationWindowButton { Text="Copy Text",Action=CopyText,IsEnabled=isOn });
				_listButtons.Add(new DictationWindowButton { Text="Dictate Again",Action=DictateAgain,IsEnabled=isOn });
				_listButtons.Add(new DictationWindowButton { Text=_isPlaying ? "Stop" : "Play",Action=PlayOrStop,
					IsEnabled=isOn && (actions & DictationActions.Play)!=0,ToolTip=_flow.PlayRefusal=="" && IsPlayedFromPassages && !_isPlaying ? DictationTexts.PlayFromPassage : _flow.PlayRefusal });
				_buttonLeft=new DictationWindowButton { Text="Throw Away",Action=AskThrowAway,IsEnabled=isOn };
				return;
			}
			if(_isTextKept) {
				_listButtons.Add(new DictationWindowButton { Text="Copy Text",Action=CopyText });
				_listButtons.Add(new DictationWindowButton { Text="Close",Action=Close });
				return;
			}
			Add(actions,DictationActions.StopAndSend,"Stop and Send",_flow.StopAndSend);
			Add(actions,DictationActions.Send,"Send",_flow.StopAndSend);
			Add(actions,DictationActions.Retry,"Retry",_flow.Retry);
			Add(actions,DictationActions.Pause,"Pause",_flow.Pause);
			Add(actions,DictationActions.Resume,"Resume",_flow.Resume);
			Add(actions,DictationActions.DictateAgain,"Dictate Again",DictateAgain);
			Add(actions,DictationActions.Close,"Close",Close);
			if((actions & DictationActions.Cancel)!=0) {
				_buttonLeft=new DictationWindowButton { Text="Cancel",Action=CancelRecording };
			}
			if((actions & DictationActions.ThrowAway)!=0) {
				_buttonLeft=new DictationWindowButton { Text="Throw Away",Action=AskThrowAway };
			}
		}

		private void Add(DictationActions actions,DictationActions action,string text,Action actionPressed) {
			if((actions & action)!=0) {
				_listButtons.Add(new DictationWindowButton { Text=text,Action=actionPressed });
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

		private static void Press(DictationWindowButton? dictationWindowButton) {
			if(dictationWindowButton!=null && dictationWindowButton.IsEnabled) {
				dictationWindowButton.Action();
			}
		}

		///<summary>Presses the button of this text, as a click does; false when it is not there or off (the host's own buttons, the tests).</summary>
		public bool Press(string text) {
			DictationWindowButton? dictationWindowButton=_listButtons.Append(_buttonLeft).FirstOrDefault(x => x!=null && x.Text==text && x.IsEnabled);
			Press(dictationWindowButton);
			return dictationWindowButton!=null;
		}

		private void AddToNote() {
			string text=textTranscript.Text;
			if(DictationInsertion.Clean(text).Trim()=="") {
				Notice("There is no text to add. Dictate it again, or throw it away.");
				return;
			}
			string askMarks=_drafts?.TakeAskOnAdd()??"";
			if(askMarks!="") {
				Ask(askMarks,null,new DictationWindowButton { Text="Go Back",Action=EndQuestion },new DictationWindowButton { Text="Add to Note",Action=() => {
					EndQuestion();
					AddToNote();
				} });
				return;
			}
			string problem=_options.FuncAddToNote(text);
			if(problem!="") {
				Notice(problem);
			}
		}

		private void CopyText() {
			try {
				System.Windows.Clipboard.SetText(DictationInsertion.Clean(textTranscript.Text));
				_textCopied=textTranscript.Text;
				Notice(_isTextKept ? DictationTexts.CopiedOnly : DictationTexts.Copied);
			}
			catch(ExternalException) {//another program holds the clipboard
				Notice("The text could not be copied. Try again.");
			}
		}

		public void Notice(string text) {
			_notice=text;
			Draw();
		}

		private void DictateAgain() {
			if(HasCorrectedText) {
				Ask(DictationTexts.AskDictateAgain,new DictationWindowButton { Text="Dictate Again",Action=() => {
					_question=null;
					DictateAgainNow();
				} },new DictationWindowButton { Text="Go Back",Action=EndQuestion });
				return;
			}
			DictateAgainNow();
		}

		private void DictateAgainNow() {
			StopPlaying();
			_notice="";
			_options.ActionDictateAgain();
			Draw();
		}

		private void CancelRecording() {
			if(_flow.Length<LengthThrownAwayUnasked) {
				_flow.Cancel();
				return;
			}
			Ask("Throw this recording away? Nothing is sent or kept.",new DictationWindowButton { Text="Throw Away",Action=_flow.Cancel },
				new DictationWindowButton { Text="Keep Recording",Action=EndQuestion });
		}

		private void AskThrowAway() {
			StopPlaying();
			Ask(_flow.Job==null ? DictationTexts.AskThrowAwayUnsent : DictationTexts.AskThrowAway,
				new DictationWindowButton { Text="Throw Away",Action=() => {
					_question=null;
					_flow.ThrowAway();
				} },new DictationWindowButton { Text="Keep It",Action=EndQuestion });
		}

		public void AskOnClose() {
			string keep=_flow.State==DictationFlowState.Recording ? "Keep Recording" : "Keep It";
			Ask(_flow.State==DictationFlowState.Recording ? DictationTexts.AskOnClose : _flow.StatusText,
				new DictationWindowButton { Text="Throw Away",Action=_flow.Cancel },new DictationWindowButton { Text="Send",Action=_flow.SendAndClose },
				new DictationWindowButton { Text=keep,Action=EndQuestion });
		}

		///<summary>Closing with a corrected text that is nowhere else: the note, the clipboard, or without the changes.</summary>
		private void AskAboutChanges() {
			if(_drafts!=null) {
				_drafts.ShowCorrected(_textCopied);//the question is about the text on the screen
				SetText(_drafts.Text);
			}
			bool canAdd=_options.CanAddToNote && !_isTextKept;//of a dictation that becomes lines: the text, into the visit's note
			DictationWindowButton buttonKeep=canAdd ? new DictationWindowButton { Text=_options.IsForExam ? "Add to List" : "Add to Note",Action=() => {
				_question=null;
				AddToNote();
			} } : new DictationWindowButton { Text="Copy Text",Action=() => {
				_question=null;
				CopyText();
			} };
			Ask(_options.IsForExam ? DictationTexts.AskChangesExam : DictationTexts.AskChanges,new DictationWindowButton { Text="Close Without the Changes",IsWide=true,Action=() => {
				_areChangesDropped=true;
				Close();
			} },buttonKeep,new DictationWindowButton { Text="Go Back",Action=EndQuestion });
		}

		private void Ask(string text,DictationWindowButton? buttonLeft,params DictationWindowButton[] arrayButtons) {
			_question=new DictationQuestion { Text=text,ButtonLeft=buttonLeft,ListButtons=arrayButtons.ToList(),State=_flow.State };
			Draw();
		}

		private void EndQuestion() {
			_question=null;
			Draw();
		}

		private void comboSpeaking_SelectionChangeCommitted(object? sender,EventArgs e) {
			int index=comboSpeaking.SelectedIndex;
			if(index>=0 && index<_options.ListSpeakers.Count) {
				_flow.ProvNum=_options.ListSpeakers[index].Key;
			}
		}
		#endregion Buttons

		#region Keys
		private void FrmDictation_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Escape) {
				e.Handled=true;
				if(_question!=null) {
					EndQuestion();
					return;
				}
				Close();
				return;
			}
			if(_options.KeyDictate!=System.Windows.Forms.Keys.None && GetKeys(e)==_options.KeyDictate && !e.IsRepeat
				&& _flow.State==DictationFlowState.Recording)
			{
				e.Handled=true;
				_flow.StopAndSend();
				return;
			}
			if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && textTranscript.IsKeyboardFocusWithin) {
				e.Handled=true;
				Press(_listButtons.ElementAtOrDefault(0));//Enter alone makes a new line in the text
			}
		}

		///<summary>The key and what is held with it, as a WinForms key message carries them.</summary>
		private static System.Windows.Forms.Keys GetKeys(KeyEventArgs e) {
			System.Windows.Forms.Keys keys=(System.Windows.Forms.Keys)KeyInterop.VirtualKeyFromKey(e.Key==Key.System ? e.SystemKey : e.Key);
			ModifierKeys modifierKeys=Keyboard.Modifiers;
			return keys | ((modifierKeys & ModifierKeys.Control)!=0 ? System.Windows.Forms.Keys.Control : 0)
				| ((modifierKeys & ModifierKeys.Shift)!=0 ? System.Windows.Forms.Keys.Shift : 0)
				| ((modifierKeys & ModifierKeys.Alt)!=0 ? System.Windows.Forms.Keys.Alt : 0);
		}

		///<summary>Enter is the default button's, but in the text, where it makes a new line, and on a button that has the keyboard itself.</summary>
		private void FrmDictation_KeyDown(object sender,KeyEventArgs e) {
			if(e.Key!=Key.Enter || e.Handled || e.IsRepeat || textTranscript.IsKeyboardFocusWithin || comboSpeaking.IsKeyboardFocusWithin
				|| new[] { butLeft,butThird,butSecond,butTemplate,butTryAgain }.Any(x => x.IsKeyboardFocusWithin) || comboShow.IsKeyboardFocusWithin
				|| gridChecks.IsKeyboardFocusWithin || textDictated.IsKeyboardFocusWithin)
			{
				return;
			}
			e.Handled=true;
			Press(_listButtons.ElementAtOrDefault(0));
		}
		#endregion Keys

		#region Closing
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
			//Out of the event or the button's click that ended the dictation, so the note the text went into takes the keyboard after this window is gone.
			System.Windows.Forms.Form? formOwner=_options.FormOwner;
			Close();
			if(formOwner!=null && !formOwner.IsDisposed && formOwner.Visible) {
				formOwner.Activate();
			}
		}

		///<summary>Windows shuts down, or the owner is closed with the program: nothing asks, and the recording is kept on this computer.</summary>
		private void FormFrame_FormClosing(object? sender,System.Windows.Forms.FormClosingEventArgs e) {
			if(e.CloseReason==System.Windows.Forms.CloseReason.WindowsShutDown || e.CloseReason==System.Windows.Forms.CloseReason.TaskManagerClosing) {
				_isClosing=true;
				e.Cancel=false;
				_flow.Dispose();
			}
		}

		private void FrmDictation_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			if(_isAnswered || _flow.State==DictationFlowState.Closed) {
				return;
			}
			if(_flow.MustAskOnClose) {
				e.Cancel=true;
				AskOnClose();
				return;
			}
			if(HasCorrectedText && !_flow.IsBusy) {//busy: it is being thrown away, which was asked
				e.Cancel=true;
				StopPlaying();
				AskAboutChanges();
				return;
			}
			_isClosing=true;
			_flow.Close();
		}

		private void FrmDictation_FormClosed(object? sender,EventArgs e) {
			End();
		}

		///<summary>The window is gone: its timer, its events and its sound end.</summary>
		private void End() {
			if(_isEnded) {
				return;
			}
			_isEnded=true;
			_isClosing=true;
			_dispatcherTimer.Stop();
			_flow.Changed-=Draw;
			if(_drafts!=null) {
				_drafts.Changed-=Draw;
			}
			if(_listDraft!=null) {
				_listDraft.Changed-=Draw;
			}
			StopPlaying();
			Ended?.Invoke();
		}

		public event Action? Ended;
		#endregion Closing

		#region Windows
		///<summary>A blocking window that opens while this one is there turns it off with every other window of the program. The recording goes on, so its
		///buttons must too: it is turned on again.</summary>
		private void KeepEnabled() {
			if(_formFrame!=null && _formFrame.IsHandleCreated && !NativeMethods.IsWindowEnabled(_formFrame.Handle)) {
				NativeMethods.EnableWindow(_formFrame.Handle,true);
			}
		}

		private static class NativeMethods {
			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindowEnabled(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool EnableWindow(IntPtr hWnd,[MarshalAs(UnmanagedType.Bool)] bool bEnable);
		}
		#endregion Windows
	}
}

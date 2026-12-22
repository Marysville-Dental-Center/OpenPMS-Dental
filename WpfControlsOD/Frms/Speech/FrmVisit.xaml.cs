// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): the Record Visit window. It draws what VisitRecordingFlow
// says (the state, its text, its buttons) and passes the presses on; what happens is the flow's and the host's (DictationHost.Visits.cs). An ordinary
// window, not modal. It can be closed while a visit is recorded: the red bar stays in every window, and opens it again. While "Did everyone agree?" is
// open it stays, since the answer decides whether anything is kept. No key answers a question about consent: Enter and Esc could be meant for the window
// before. The titles and texts name the patient; nothing here is logged.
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
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What a Record Visit window is opened with. The host fills it.</summary>
	public sealed class VisitWindowOptions {
		public VisitRecordingFlow Flow { get; }
		public string PatientName { get; set; }="";
		///<summary>"Consultation, 12/21/2026 9:00 AM".</summary>
		public string Where { get; set; }="";
		///<summary>The patient's last answer in words, who asked and when; "" for none.</summary>
		public Func<VisitConsent,string> FuncConsentLine { get; set; }=x => "";
		///<summary>What is to be finished before Review Note, "" for nothing: a blocking window is in front, which this one answers behind.</summary>
		public Func<string> FuncReviewProblem { get; set; }=() => "";
		///<summary>Opens the review of the job just sent.</summary>
		public Action<long> ActionReviewNote { get; set; }=x => { };
		///<summary>The window it was started from, which owns this one; null for none.</summary>
		public System.Windows.Forms.Form? FormOwner { get; set; }
		///<summary>The main window, which owns this one from when Review Note had to wait: FormOwner is then the window to finish, and closes.</summary>
		public System.Windows.Forms.Form? FormMain { get; set; }

		public VisitWindowOptions(VisitRecordingFlow visitRecordingFlow) {
			Flow=visitRecordingFlow;
		}
	}

	///<summary>The Record Visit window as its host sees it; a fake in the host's tests.</summary>
	public interface IVisitWindow {
		///<summary>The window closed, however it did.</summary>
		event Action? Ended;
		void BringForward();
		///<summary>Closes without a question; what the flow holds is the host's.</summary>
		void CloseNow();
	}

	public partial class FrmVisit:FrmODBase,IVisitWindow {
		///<summary>A level this many decibels below full scale draws an empty bar, as in the Dictation window.</summary>
		private const double _decibelsEmpty=60;
		private readonly VisitWindowOptions _options;
		private readonly VisitRecordingFlow _flow;
		private readonly DispatcherTimer _dispatcherTimer=new DispatcherTimer(DispatcherPriority.Normal) { Interval=TimeSpan.FromMilliseconds(100) };
		private WindowButton? _buttonFirst;
		private WindowButton? _buttonSecond;
		private WindowButton? _buttonLeft;
		///<summary>"Stop and delete this recording?" is asked, in this window: the recording goes on meanwhile.</summary>
		private bool _isDeleteAsked;
		private VisitFlowState _stateDrawn;
		private string _notice="";
		private bool _isClosing;
		private bool _isEnded;

		private sealed class WindowButton {
			public string Text="";
			public Action Action=() => { };
		}

		public FrmVisit(VisitWindowOptions visitWindowOptions) {
			_options=visitWindowOptions;
			_flow=visitWindowOptions.Flow;
			InitializeComponent();
			Load+=FrmVisit_Load;
			FormClosing+=FrmVisit_FormClosing;
			FormClosed+=(sender,e) => End();
			PreviewKeyDown+=FrmVisit_PreviewKeyDown;
			_dispatcherTimer.Tick+=(sender,e) => {
				KeepEnabled();
				DrawTimes();
			};
			EscClosesWindow=false;//handled here
		}

		public VisitRecordingFlow Flow {
			get {
				return _flow;
			}
		}

		public event Action? Ended;

		private void FrmVisit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text=_options.PatientName=="" ? "Record Visit" : "Record Visit - "+_options.PatientName;
			labelPatient.Text=_options.PatientName;
			labelPatient.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			labelWhere.Text=_options.Where;
			labelTime.FontSize=UiTheme.FONT_SIZE_WPF_DISPLAY;
			//Read from the chair, not from the desk.
			labelAsk.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			labelStatus.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			butYes.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			butNo.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			borderLevel.BorderBrush=UiTheme.GetBrushWpf(EnumUiColor.Stroke);
			borderLevel.Background=UiTheme.GetBrushWpf(EnumUiColor.SurfaceSubtle);
			borderLevelFill.Background=UiTheme.GetBrushWpf(EnumUiColor.Accent);
			if(_formFrame!=null) {//null when a test raises Load without a frame
				_formFrame.Owner=_options.FormOwner;
				_formFrame.MinimumSize=_formFrame.Size;
				_formFrame.FormClosing+=FormFrame_FormClosing;
				_formFrame.Disposed+=(sender2,e2) => End();//the owner was closed by force: no closing event comes
			}
			_flow.Changed+=Draw;
			_dispatcherTimer.Start();
			Draw();
		}

		#region Drawing
		private void Draw() {
			if(_isClosing) {
				return;
			}
			VisitFlowState state=_flow.State;
			if(state!=_stateDrawn) {
				_stateDrawn=state;
				_notice="";
				_isDeleteAsked=false;
			}
			if(state==VisitFlowState.Closed && GetEnd()=="") {
				CloseNow();
				return;
			}
			bool isConsent=state==VisitFlowState.Consent;
			bool isAnnouncing=state==VisitFlowState.Announcing;
			bool isRecording=state==VisitFlowState.Recording;
			bool isAsked=isConsent || isAnnouncing;
			ellipseRecording.Visibility=isAnnouncing || isRecording ? Visibility.Visible : Visibility.Collapsed;
			ellipseRecording.Fill=UiTheme.GetBrushWpf(_flow.IsPaused ? EnumUiColor.TextDisabled : EnumUiColor.Danger);
			labelTime.Visible=isAnnouncing || isRecording;
			borderLevel.Visibility=isRecording ? Visibility.Visible : Visibility.Collapsed;
			labelAsk.Visible=isAsked;
			labelAsk.Margin=new Thickness(isAnnouncing ? 168 : 8,isAnnouncing ? 67 : 58,8,0);
			labelAsk.Height=isAnnouncing ? 22 : 40;
			labelAsk.Text=isAnnouncing ? VisitTexts.ReadAloud : _flow.StatusText;
			labelAsk.ColorText=UiTheme.GetColorWpf(isConsent && _flow.Problem!="" ? EnumUiColor.Danger : EnumUiColor.Text);
			textRead.Visible=isAsked;
			textRead.FontSize=UiTheme.FONT_SIZE_WPF_READ_ALOUD;
			string textToRead=isConsent ? _flow.ConsentText : _flow.Announcement;
			if(textRead.Text!=textToRead) {
				textRead.Text=textToRead;
			}
			labelEveryone.Visible=isAsked;
			butYes.Visible=isAsked;
			butNo.Visible=isAsked;
			butYes.Text=isConsent ? "Agreed" : VisitTexts.Yes;
			butNo.Text=isConsent ? "Declined" : VisitTexts.No;
			butYes.IsEnabled=(_flow.Actions & (VisitActions.AnswerConsent | VisitActions.AnswerEveryone))!=0;
			butNo.IsEnabled=butYes.IsEnabled;
			labelStatus.Visible=!isAsked;
			SetButtons();
			DrawTimes();
		}

		///<summary>What goes on between two states: the times, the level and the lines that count.</summary>
		private void DrawTimes() {
			if(_isClosing) {
				return;
			}
			VisitFlowState state=_flow.State;
			SetText(labelTime,DictationTexts.FormatLength(_flow.Length));
			double decibels=_flow.Level<=0 ? -_decibelsEmpty : 20*Math.Log10(_flow.Level);
			borderLevelFill.Width=Math.Max(0,Math.Min(1,1+decibels/_decibelsEmpty))*Math.Max(0,borderLevel.ActualWidth-2);
			if(state==VisitFlowState.Announcing) {
				bool isOther=_flow.IsOtherPatientAsked;
				labelEveryone.FontSize=UiTheme.FONT_SIZE_WPF_READ_ALOUD;
				SetText(labelEveryone,isOther ? VisitTexts.OtherPatientAnnouncing+" "+VisitTexts.AskEveryone : VisitTexts.AskEveryone);
				labelEveryone.ColorText=UiTheme.GetColorWpf(isOther ? EnumUiColor.Danger : EnumUiColor.Text);
			}
			else if(state==VisitFlowState.Consent) {
				labelEveryone.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
				SetText(labelEveryone,_flow.Consent==null || _flow.Consent.Answer==null ? "" : _options.FuncConsentLine(_flow.Consent));
				labelEveryone.ColorText=UiTheme.GetColorWpf(EnumUiColor.Text);
			}
			SetText(labelStatus,GetStatus(out bool isWarning));
			labelStatus.ColorText=UiTheme.GetColorWpf(isWarning ? EnumUiColor.Danger : EnumUiColor.Text);
			labelStatus.Margin=new Thickness(8,state==VisitFlowState.Recording ? 112 : 64,8,76);
			SetText(labelHint,_isDeleteAsked ? "" : state==VisitFlowState.Recording ? VisitTexts.CanCloseRecording
				: state==VisitFlowState.Sending && _flow.Actions!=VisitActions.None ? VisitTexts.CanCloseSending : "");
			labelHint.Visible=labelHint.Text!="";
			SetText(labelFoot,GetFoot());
			labelFoot.Visible=labelFoot.Text!="";
			labelFoot.ColorText=UiTheme.GetColorWpf(_notice!="" || (state==VisitFlowState.Announcing && _flow.AnswerLeft<TimeSpan.FromSeconds(30)) ? EnumUiColor.Danger
				: EnumUiColor.Text);
			labelFoot.Margin=new Thickness(state==VisitFlowState.Announcing ? 8 : 120,0,8,14);
		}

		private static void SetText(Label label,string text) {
			if(label.Text!=text) {
				label.Text=text;
			}
		}

		private string GetStatus(out bool isWarning) {
			isWarning=false;
			if(_isDeleteAsked) {
				return _flow.State==VisitFlowState.NotSent ? DictationTexts.AskThrowAwayUnsent : VisitTexts.AskStopAndDelete;
			}
			switch(_flow.State) {
				case VisitFlowState.New:
					return VisitTexts.Checking;
				case VisitFlowState.Closed:
					isWarning=_notice!="";
					return _notice!="" ? _notice+VisitTexts.ReviewAgain : GetEnd();//Review Note had to wait
				case VisitFlowState.Recording:
					isWarning=_flow.StatusText!="" && _flow.LineToSay=="" && _flow.StatusText!=VisitTexts.Paused && _flow.StatusText!=VisitTexts.PausedOther;
					string left=_flow.OtherPatientLeft>TimeSpan.Zero ? " "+VisitTexts.GetOtherPatientLeft(_flow.OtherPatientLeft) : "";
					return (_flow.StatusText+left).Trim();
			}
			return _flow.StatusText;
		}

		///<summary>What to tell once it is over, "" when there is nothing: the window then closes.</summary>
		private string GetEnd() {
			if(_flow.End==VisitFlowEnd.NotStarted || _flow.End==VisitFlowEnd.ThrownAway || _flow.End==VisitFlowEnd.KeptHere && _flow.StatusText=="") {
				return "";
			}
			return _flow.End==VisitFlowEnd.Sent ? (_flow.StatusText+"\r\n\r\n"+VisitTexts.SentNext).Trim() : _flow.StatusText;
		}

		private string GetFoot() {
			if(_notice!="" && _flow.State!=VisitFlowState.Closed) {
				return _notice;
			}
			switch(_flow.State) {
				case VisitFlowState.Announcing:
					return VisitTexts.AskEveryoneNo+" "+VisitTexts.GetAnswerLeft(_flow.AnswerLeft);
				case VisitFlowState.Consent:
					return _flow.IsBusy ? "Saving the answer" : VisitTexts.ConsentFoot;
			}
			return "";
		}
		#endregion Drawing

		#region Buttons
		private void SetButtons() {
			_buttonFirst=null;
			_buttonSecond=null;
			_buttonLeft=null;
			VisitActions actions=_flow.Actions;
			if(_isDeleteAsked) {
				bool isRecording=_flow.State==VisitFlowState.Recording;
				_buttonLeft=new WindowButton { Text=isRecording || _flow.State==VisitFlowState.Sending ? "Stop and Delete" : "Throw Away",Action=() => {
					_isDeleteAsked=false;
					_flow.ThrowAway();
				} };
				_buttonFirst=new WindowButton { Text=isRecording ? "Keep Recording" : "Keep It",Action=() => {
					_isDeleteAsked=false;
					Draw();
				} };
			}
			else {
				FillButtons(actions);
			}
			SetButton(butFirst,_buttonFirst);
			SetButton(butSecond,_buttonSecond);
			SetButton(butLeft,_buttonLeft);
		}

		private void FillButtons(VisitActions actions) {
			switch(_flow.State) {
				case VisitFlowState.Consent:
					_buttonLeft=(actions & VisitActions.AnswerConsent)==0 ? null
						: new WindowButton { Text="Not Now",Action=() => _flow.AnswerConsent(VisitConsentAnswer.NotNow) };
					return;
				case VisitFlowState.Announcing:
					return;
				case VisitFlowState.Closed:
					_buttonFirst=new WindowButton { Text="Close",Action=CloseNow };
					if(_flow.End==VisitFlowEnd.Sent) {
						_buttonSecond=_buttonFirst;
						_buttonFirst=new WindowButton { Text="Review Note",Action=ReviewNote };
					}
					return;
			}
			if((actions & VisitActions.AnswerOtherPatient)!=0) {
				_buttonFirst=new WindowButton { Text="Stop",Action=() => _flow.AnswerOtherPatient(true) };
				_buttonSecond=new WindowButton { Text="Keep Recording",Action=() => _flow.AnswerOtherPatient(false) };
			}
			else if((actions & VisitActions.Stop)!=0) {
				_buttonFirst=new WindowButton { Text="Stop",Action=_flow.Stop };
				_buttonSecond=(actions & VisitActions.Pause)!=0 ? new WindowButton { Text="Pause",Action=_flow.Pause }
					: (actions & VisitActions.Resume)!=0 ? new WindowButton { Text="Resume",Action=_flow.Resume } : null;
			}
			else if((actions & VisitActions.Retry)!=0) {
				_buttonFirst=new WindowButton { Text=_flow.State==VisitFlowState.Refused ? "Try Again" : "Retry",Action=_flow.Retry };
				_buttonSecond=new WindowButton { Text="Close",Action=Close };
			}
			else {
				_buttonFirst=new WindowButton { Text="Close",Action=Close };
			}
			if((actions & VisitActions.ThrowAway)!=0) {
				_buttonLeft=new WindowButton { Text=_flow.State==VisitFlowState.NotSent ? "Throw Away" : "Stop and Delete",Action=() => {
					_isDeleteAsked=true;
					Draw();
				} };
			}
		}

		///<summary>Behind a blocking window it says which to finish, and stays, to be pressed again.</summary>
		private void ReviewNote() {
			_notice=_options.FuncReviewProblem();
			if(_notice!="") {
				if(_formFrame!=null && _options.FormMain!=null) {
					_formFrame.Owner=_options.FormMain;
				}
				DrawTimes();
				return;
			}
			long jobNum=_flow.JobNum;
			CloseNow();
			_options.ActionReviewNote(jobNum);
		}

		private static void SetButton(Button button,WindowButton? windowButton) {
			button.Visible=windowButton!=null;
			if(windowButton!=null) {
				button.Text=windowButton.Text;
			}
		}

		private void butFirst_Click(object? sender,EventArgs e) {
			_buttonFirst?.Action();
		}

		private void butSecond_Click(object? sender,EventArgs e) {
			_buttonSecond?.Action();
		}

		private void butLeft_Click(object? sender,EventArgs e) {
			_buttonLeft?.Action();
		}

		private void butYes_Click(object? sender,EventArgs e) {
			Answer(true);
		}

		private void butNo_Click(object? sender,EventArgs e) {
			Answer(false);
		}

		private void Answer(bool isYes) {
			_notice="";
			if(_flow.State==VisitFlowState.Consent) {
				_flow.AnswerConsent(isYes ? VisitConsentAnswer.Agreed : VisitConsentAnswer.Declined);
			}
			else {
				_flow.AnswerEveryoneAgreed(isYes);
			}
		}

		///<summary>Presses the button of this text, as a click does; false when it is not there or off (the tests).</summary>
		public bool Press(string text) {
			Button? button=new[] { butFirst,butSecond,butLeft,butYes,butNo }.FirstOrDefault(x => x.Visible && x.IsEnabled && x.Text==text);
			if(button==null) {
				return false;
			}
			if(button==butYes || button==butNo) {
				Answer(button==butYes);
			}
			else {
				(button==butFirst ? _buttonFirst : button==butSecond ? _buttonSecond : _buttonLeft)!.Action();
			}
			return true;
		}

		///<summary>Esc closes, but where an answer is asked.</summary>
		private void FrmVisit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key!=Key.Escape) {
				return;
			}
			e.Handled=true;
			if(_isDeleteAsked) {
				_isDeleteAsked=false;
				Draw();
				return;
			}
			if(_flow.State!=VisitFlowState.Consent && _flow.State!=VisitFlowState.Announcing) {
				Close();
			}
		}
		#endregion Buttons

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
			Close();
		}

		///<summary>Windows shuts down: nothing asks; the host ends the recording.</summary>
		private void FormFrame_FormClosing(object? sender,System.Windows.Forms.FormClosingEventArgs e) {
			if(e.CloseReason==System.Windows.Forms.CloseReason.WindowsShutDown || e.CloseReason==System.Windows.Forms.CloseReason.TaskManagerClosing) {
				_isClosing=true;
				e.Cancel=false;
			}
		}

		private void FrmVisit_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			if(_isClosing) {
				return;
			}
			if(_flow.State==VisitFlowState.Announcing) {
				e.Cancel=true;
				_notice=VisitTexts.AnswerHere;
				DrawTimes();
				return;
			}
			_isClosing=true;
			_flow.Close();//Not Now before it records; while it records or sends it goes on, and the bar stays
		}

		private void End() {
			if(_isEnded) {
				return;
			}
			_isEnded=true;
			_isClosing=true;
			_dispatcherTimer.Stop();
			_flow.Changed-=Draw;
			Ended?.Invoke();
		}
		#endregion Closing

		///<summary>A blocking window that opens while this one is there turns it off with every other window of the program. The recording goes on, so its
		///buttons must too.</summary>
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
	}
}

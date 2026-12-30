// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3; docs/port-notes/SCRIBE-5b.md): Start Voice Charting in the Perio Chart, through the practice's
// transcription computer. The session (PerioVoiceSession) reads and enters, the main window's host (DictationHost) finds the microphone, plays the tones and
// takes the worn buttons; this file joins them to the window: the button in place of Listen, the panel at the lower left (PerioVoiceView, PerioVoicePanel),
// the marks in the grid, and what the operator does with the mouse, the keys and the exam list while it listens. Without dictation for the practice the
// window is as it was, with this computer's own speech recognition (FormPerioVoice.cs), which is also offered when the transcription computer cannot be used.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDental {
	public partial class FormPerio:IPerioVoicePlace {
		///<summary>The main window's dictation; null without a main window (the tests and galleries of this window give their own).</summary>
		public Func<DictationHost?> FuncDictationHost=DictationHost.Find;
		public Func<DateTime> FuncToday=() => DateTime.Today;
		private DictationHost? _dictationHost;
		private PerioVoiceSession? _perioVoiceSession;
		private ContrPerio.VoiceChart? _voiceChart;
		private PerioVoicePanel? _perioVoicePanel;
		private Timer? _timerVoice;
		///<summary>Bola AI's button is there in place of the program's own.</summary>
		private bool _isListenReplaced;
		///<summary>This computer's own speech recognition was chosen, because the transcription computer could not be used.</summary>
		private bool _isVoiceOfThisComputer;
		private long _perioExamNumShown;
		///<summary>Made just now, and not shown yet.</summary>
		private long _perioExamNumNew;
		///<summary>An exam of another day that the operator said to chart in.</summary>
		private long _perioExamNumAccepted;
		private string _voiceNotice="";
		private string _voiceQuestion="";
		///<summary>What was done about today's exam for the worn Perio button (PerioVoiceTexts.ExamAdded and its like).</summary>
		private string _voiceExamText="";
		private bool _isExamToAdd;
		private bool _isAddingExam;
		private bool _isCloseWhenRead;
		private int _countMarksAtClose;
		private bool _isCloseForced;
		private string _textLastWordsLost="";

		#region Start and end of the window
		private void LoadVoiceCharting() {
			_dictationHost=FuncDictationHost();
			if(_dictationHost==null) {
				return;
			}
			_voiceChart=new ContrPerio.VoiceChart(contrPerio) {
				FuncIsCovered=() => IsHandleCreated && !NativeMethods.IsWindowEnabled(Handle),
				ActionSetTriplets=x => checkThree.Checked=x,
				ActionCreateExam=CreateExamByVoice,
				ActionSaveSkipped=contrPerio.ActionSaveSkipped,
			};
			_perioVoiceSession=_dictationHost.CreatePerioSession(_voiceChart,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
			_perioVoicePanel=new PerioVoicePanel(panelVoice,new[] { butVoiceUndo,butVoiceBack,butVoiceRepeat,butVoiceNextTooth,butVoicePause },butVoiceFirst,butVoiceSecond,
				() => LayoutManager);
			_perioExamNumShown=_voiceChart.ExamNum;
			_timerVoice=new Timer { Interval=100 };
			_timerVoice.Tick+=(sender,e) => {
				_perioVoiceSession.Tick();
				_perioVoicePanel.ShowLevel(_perioVoiceSession.Level);
			};
			contrPerio.OperatorMoved+=(sender,e) => TellVoice(x => x.PositionSet());
			contrPerio.OperatorTyped+=isOnAnotherSide => TellVoice(x => x.ValueTyped(isOnAnotherSide));
			contrPerio.OptionChosen+=(sender,e) => VoiceOptionChosen();
			_dictationHost.AddPerio(this);
			_perioVoiceSession.Changed+=ShowVoice;
			_perioVoiceSession.Ended+=VoiceEnded;
			_dictationHost.Changed+=ShowVoice;
			FormClosed+=(sender,e) => EndVoiceCharting();
			Disposed+=(sender,e) => EndVoiceCharting();//a window the program closes by force
			ShowVoice();
		}

		private void EndVoiceCharting() {
			if(_perioVoiceSession==null) {
				return;
			}
			PerioVoiceSession perioVoiceSession=_perioVoiceSession;
			_perioVoiceSession=null;
			perioVoiceSession.Changed-=ShowVoice;
			perioVoiceSession.Ended-=VoiceEnded;
			_dictationHost!.Changed-=ShowVoice;
			perioVoiceSession.Dispose();
			_timerVoice!.Dispose();
			_dictationHost.PerioClosed(this,_textLastWordsLost);
		}

		///<summary>First in the window's closing. With words on their way it stays until they are in, then closes by itself; asked again, or by the program (another
		///patient is selected), it closes at once and the words are dropped, which is said.</summary>
		private bool VoiceCanClose(CancelEventArgs e) {
			if(_perioVoiceSession==null || !_dictationHost!.IsPerioOn(this)) {
				return true;
			}
			bool isUserClosing=!(e is FormClosingEventArgs formClosingEventArgs) || formClosingEventArgs.CloseReason==CloseReason.UserClosing
				|| formClosingEventArgs.CloseReason==CloseReason.None;
			if(isUserClosing && !_isCloseForced && !_isCloseWhenRead && _perioVoiceSession.HasUnanswered()) {
				_isCloseWhenRead=true;
				_countMarksAtClose=_perioVoiceSession.Marks.Count;
				_dictationHost.StopPerio(this);
				return false;
			}
			_isCloseWhenRead=false;
			if(_perioVoiceSession.StopNow()) {
				_textLastWordsLost="The last words said for the Perio Chart of "+_patient.GetNameFL()+" were not entered.";
			}
			return true;
		}

		///<summary>The program closes the window (another patient is selected, a log off): nothing is waited for.</summary>
		public void CloseByProgram() {
			_isCloseForced=true;
			try {
				Close();
			}
			finally {
				_isCloseForced=false;
			}
		}
		#endregion Start and end of the window

		#region IPerioVoicePlace
		Form IPerioVoicePlace.Window {
			get {
				return this;
			}
		}

		public long PatNum {
			get {
				return _patient.PatNum;
			}
		}

		PerioVoiceSession IPerioVoicePlace.Session {
			get {
				return _perioVoiceSession??throw new ObjectDisposedException(nameof(FormPerio));
			}
		}

		bool IPerioVoicePlace.IsOpening => _windowReads!=null && !_windowReads.IsFilled;

		string IPerioVoicePlace.GetQuestion(bool canAddExam) {
			_voiceNotice="";
			_voiceExamText="";
			_isExamToAdd=canAddExam && CanAddTodaysExam();
			_voiceQuestion=_isExamToAdd ? "" : GetExamQuestion();
			ShowVoice();
			return _voiceQuestion;
		}

		bool IPerioVoicePlace.IsExamToAdd {
			get {
				return _isExamToAdd;
			}
		}

		string IPerioVoicePlace.AddTodaysExam(out bool isAdded) {
			_isExamToAdd=false;
			isAdded=AddTodaysExam();
			_voiceQuestion=GetExamQuestion();
			ShowVoice();
			return _voiceQuestion;
		}

		///<summary>For the worn Perio button: no exam of today is in the list, and the user may add one, asked without a message. Not in place of an exam the
		///operator said to chart in, and not under a message or window over the chart, which can be about the exam selected.</summary>
		private bool CanAddTodaysExam() {
			if(_isAddingExam || _voiceChart==null || _voiceChart.IsCovered || contrPerio.ListPerioExams.Any(IsOfToday)) {
				return false;
			}
			if(_voiceChart.ExamNum!=0 && _voiceChart.ExamNum==_perioExamNumAccepted) {
				return false;
			}
			return Security.IsAuthorized(EnumPermType.PerioEdit,MiscData.GetNowDateTime(),suppressMessage:true);
		}

		private bool IsOfToday(PerioExam perioExam) {
			return perioExam.ExamDate.Date==FuncToday().Date;
		}

		///<summary>As Add, unless the database has an exam of today by now (made on another computer since this list was read): that one is shown, as the window
		///would open on it. True when one was added.</summary>
		private bool AddTodaysExam() {
			if(_isAddingExam) {
				return false;//under a message of the first one
			}
			PerioExam? perioExamBefore=_perioExam;
			try {
				if(!CanAddTodaysExam()) {
					return false;//asked again: Add can have been pressed since
				}
				_isAddingExam=true;
				if(IsNoteTyped() && !TrySaveNote(out _)) {//no box was left: they spoke
					_voiceExamText=PerioVoiceTexts.ExamNotAdded;
					return false;
				}
				if(!HasExamOfToday()) {
					AddExam();
					_voiceExamText=PerioVoiceTexts.ExamAdded;
					return true;
				}
				if(gridODExam.GetSelectedIndex()!=-1) {
					SaveExamShown();
				}
				RefreshListExams();
				gridODExam.SetSelected(contrPerio.ListPerioExams.FindLastIndex(IsOfToday),true);
				FillGrid();
				_voiceExamText=PerioVoiceTexts.ExamAlreadyThere;
				return false;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Voice charting: today's exam was not added: "+ex.GetType().Name);//a database message can quote values
				int idxExam=gridODExam.GetSelectedIndex();
				//What is typed next is saved in the exam that is shown, never in the one that failed.
				_perioExam=idxExam>=0 && idxExam<contrPerio.ListPerioExams.Count ? contrPerio.ListPerioExams[idxExam] : perioExamBefore;
				_voiceExamText=PerioVoiceTexts.ExamNotAdded;
				return false;
			}
			finally {
				_isAddingExam=false;
			}
		}

		///<summary>The window opens on the last exam, which can be last year's: readings said without looking must not go over its values.</summary>
		private string GetExamQuestion() {
			if(_voiceChart==null || _voiceChart.ExamProblem!="" || _voiceChart.ExamNum==_perioExamNumAccepted) {
				return "";
			}
			DateTime dateExam=contrPerio.ListPerioExams[contrPerio.IdxExamSelected].ExamDate.Date;
			return dateExam==FuncToday().Date ? "" : "The exam selected is from "+dateExam.ToShortDateString()+", not from today.";
		}

		void IPerioVoicePlace.Notice(string text) {
			if(text!=_voiceQuestion) {
				_voiceNotice=text;
			}
			ShowVoice();
		}
		#endregion IPerioVoicePlace

		#region What the operator does
		private void butVoice_Click(object? sender,EventArgs e) {
			if(_dictationHost!.IsPerioOn(this)) {
				_dictationHost.StopPerio(this);
				return;
			}
			StartVoice(isAgain:false);
		}

		///<summary>isAgain: after the question which exam, with the microphone that was asked for then.</summary>
		private void StartVoice(bool isAgain) {
			_voiceNotice="";
			_voiceExamText="";
			_voiceQuestion="";
			string problem=isAgain ? _dictationHost!.StartPerioAgain(this) : _dictationHost!.StartPerio(this,0);
			if(problem!="") {
				((IPerioVoicePlace)this).Notice(problem);
			}
		}

		private void butVoiceUndo_Click(object? sender,EventArgs e) {
			PressVoice(PerioVoiceButton.Undo);
		}

		private void butVoiceBack_Click(object? sender,EventArgs e) {
			PressVoice(PerioVoiceButton.Back);
		}

		private void butVoiceRepeat_Click(object? sender,EventArgs e) {
			PressVoice(PerioVoiceButton.Repeat);
		}

		private void butVoiceNextTooth_Click(object? sender,EventArgs e) {
			PressVoice(PerioVoiceButton.NextTooth);
		}

		private void PressVoice(PerioVoiceButton perioVoiceButton) {
			_voiceNotice="";
			_perioVoiceSession?.Press(perioVoiceButton,isOnScreen:true);
		}

		private void butVoicePause_Click(object? sender,EventArgs e) {
			_voiceNotice="";
			if(_perioVoiceSession?.State==PerioVoiceState.Paused) {
				_perioVoiceSession.Resume();
			}
			else {
				_perioVoiceSession?.Pause();
			}
		}

		private void butVoiceFirst_Click(object? sender,EventArgs e) {
			AnswerVoice(_perioVoicePanel!.AnswerFirst);
		}

		private void butVoiceSecond_Click(object? sender,EventArgs e) {
			AnswerVoice(_perioVoicePanel!.AnswerSecond);
		}

		private void AnswerVoice(PerioVoiceAnswer perioVoiceAnswer) {
			if(_perioVoiceSession==null) {
				return;
			}
			switch(perioVoiceAnswer) {
				case PerioVoiceAnswer.MarksChecked:
					_perioVoiceSession.MarksChecked();
					break;
				case PerioVoiceAnswer.SkippedTeethRight:
					_perioVoiceSession.SkippedTeethConfirmed();
					break;
				case PerioVoiceAnswer.AddTodaysExam:
					butAdd_Click(this,EventArgs.Empty);
					if(GetExamQuestion()=="") {
						StartVoice(isAgain:true);
					}
					break;
				case PerioVoiceAnswer.ChartThisExam:
					_perioExamNumAccepted=_voiceChart!.ExamNum;
					StartVoice(isAgain:true);
					break;
				case PerioVoiceAnswer.UseThisComputer:
					UseVoiceOfThisComputer();
					break;
				case PerioVoiceAnswer.ClosePanel:
					_voiceNotice="";
					_voiceExamText="";
					_perioVoiceSession.Dismiss();
					break;
			}
		}

		///<summary>An option of the chart, its direction or its advance order: the tooth and side are to be said again, since nobody chose a cell.</summary>
		private void VoiceOptionChosen() {
			TellVoice(x => x.OptionChanged());
		}

		private void TellVoice(Action<PerioVoiceSession> action) {
			if(_perioVoiceSession==null) {
				return;
			}
			_voiceNotice="";
			action(_perioVoiceSession);
		}

		///<summary>Before the chart is loaded: the site the cell is at, when it is the same exam once more and voice charting is on. The loading goes to the first tooth.</summary>
		private PerioSite? GetVoiceSiteToKeep() {
			int idxExam=gridODExam.GetSelectedIndex();
			return _perioVoiceSession?.IsOn==true && _voiceChart!=null && idxExam>=0 && idxExam<contrPerio.ListPerioExams.Count
				&& contrPerio.ListPerioExams[idxExam].PerioExamNum==_perioExamNumShown ? _voiceChart.Current : (PerioSite?)null;
		}

		///<summary>After the chart was loaded, with the same exam or another. An exam of another day that was only selected to be looked at takes no readings.
		///perioSiteToKeep: GetVoiceSiteToKeep's.</summary>
		private void VoiceExamShown(PerioSite? perioSiteToKeep) {
			long perioExamNumNew=_perioExamNumNew;
			_perioExamNumNew=0;
			if(_perioVoiceSession==null || _voiceChart==null) {
				return;
			}
			long perioExamNum=_voiceChart.ExamNum;
			if(perioExamNum==_perioExamNumShown) {
				if(perioSiteToKeep!=null) {
					_voiceChart.Select(perioSiteToKeep.Value);
				}
				TellVoice(x => x.OptionChanged());//the cell is not one anybody chose, and the exam may hold what another computer entered
				ShowVoice();
				return;
			}
			_perioExamNumShown=perioExamNum;
			_voiceExamText="";
			_voiceQuestion="";
			bool isNew=perioExamNum!=0 && perioExamNum==perioExamNumNew;
			if(!isNew && _dictationHost!.IsPerioOn(this) && GetExamQuestion()!="") {
				_perioVoiceSession.StopNow();
				_voiceQuestion=GetExamQuestion();
			}
			_perioVoiceSession.ExamChanged(isNew);
		}

		///<summary>"New perio exam" and "copy previous exam": as the buttons, with their questions.</summary>
		private void CreateExamByVoice(bool isCopy) {
			if(isCopy) {
				butCopyPrevious_Click(this,EventArgs.Empty);
				return;
			}
			butAdd_Click(this,EventArgs.Empty);
		}
		#endregion What the operator does

		#region This computer's own speech recognition
		private void UseVoiceOfThisComputer() {
			_voiceNotice="";
			_isVoiceOfThisComputer=true;
			_perioVoiceSession!.Dismiss();
			butListen_Click(this,EventArgs.Empty);
			if(_voiceController?.IsListening!=true) {
				VoiceOfThisComputerStopped();//it said why
			}
		}

		///<summary>Listen was pressed to stop it: Start Voice Charting is back.</summary>
		private void VoiceOfThisComputerStopped() {
			_isVoiceOfThisComputer=false;
			if(_perioVoiceSession!=null) {
				ShowVoice();
			}
		}
		#endregion This computer's own speech recognition

		#region What the operator sees
		private void ShowVoice() {
			if(_perioVoiceSession==null || _isVoiceShowing) {
				return;
			}
			_isVoiceShowing=true;
			try {
				bool isOn=_dictationHost!.IsPerioOn(this);
				if(isOn && _voiceController?.IsListening==true) {
					_voiceController.StopListening();//never both at once
					labelListening.Visible=false;
					_isVoiceOfThisComputer=false;
				}
				if(!isOn && _voiceController?.IsListening==true) {
					_isVoiceOfThisComputer=true;//it was started before dictation was there
				}
				bool isThere=_dictationHost.IsPerioShown && !_isListenReplaced;
				butVoice.Visible=isThere && !_isVoiceOfThisComputer;
				butListen.Visible=!_isListenReplaced && (!isThere || _isVoiceOfThisComputer);
				string text=isOn ? PerioVoiceTexts.Stop : PerioVoiceTexts.Start;
				if(butVoice.Text!=text) {
					butVoice.Text=text;
				}
				butVoice.Enabled=_perioVoiceSession.State!=PerioVoiceState.Finishing;
				PerioVoiceState state=_perioVoiceSession.State;
				bool canPress=state==PerioVoiceState.Listening || (state==PerioVoiceState.Paused && !_perioVoiceSession.IsPausedByVoice);
				foreach(UI.Button button in new[] { butVoiceUndo,butVoiceBack,butVoiceRepeat,butVoiceNextTooth }) {
					button.Enabled=canPress;
				}
				butVoicePause.Enabled=state==PerioVoiceState.Listening || state==PerioVoiceState.Paused;
				butVoicePause.Text=state==PerioVoiceState.Paused ? "Resume" : "Pause";
				PerioVoiceView perioVoiceView=PerioVoiceView.Create(_perioVoiceSession,contrPerio.GetGingMarginTerm(),isOn && !_perioVoiceSession.IsOn,_voiceQuestion,
					_voiceNotice,_voiceExamText);
				bool isPanelShown=perioVoiceView.IsShown;
				if(isPanelShown) {
					_perioVoicePanel!.Show(perioVoiceView);
				}
				panelVoice.Visible=isPanelShown;

				contrPerio.SetVoiceMarks(_perioVoiceSession.SitesLast,_perioVoiceSession.Marks.SelectMany(x => x.Readings).Select(x => x.Site));
				_timerVoice!.Enabled=_perioVoiceSession.IsOn;
				SetLabelFwdReverse();
			}
			finally {
				_isVoiceShowing=false;
			}
		}

		private bool _isVoiceShowing;

		private void VoiceEnded() {
			if(!_isCloseWhenRead || _perioVoiceSession==null) {
				ShowVoice();
				return;
			}
			_isCloseWhenRead=false;
			if(_perioVoiceSession.EndText=="" && _perioVoiceSession.NoticeText=="" && _perioVoiceSession.Marks.Count<=_countMarksAtClose) {
				BeginInvoke(new Action(Close));//after the session is done with its end
				return;
			}
			if(_perioVoiceSession.EndText=="") {
				_voiceNotice=(_perioVoiceSession.NoticeText+" The window stayed open for you to look.").Trim();
			}
			ShowVoice();
		}
		#endregion What the operator sees

		private static class NativeMethods {
			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindowEnabled(IntPtr hWnd);
		}
	}
}

// SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 4; docs/specs/scribing.md, 7.1 and 8.5; docs/port-notes/SCRIBE-2b.md): the Chart's Dictation tab, where an exam
// the dentist calls out becomes lines that an assistant checks and adds to the chart. This file joins the parts to the module: the tab (ChartDictationControl), the exam and
// its lines (DictatedExam, IChartLineSource), the microphone and the worn buttons (DictationHost.Observations.cs), and the tooth chart, which shows what waits at half
// strength (ToothChartWrapper.SetPending).
// The rules it keeps: nothing is written before Add to Chart; the lines belong to the patient they were dictated for, and leaving that patient asks; what waits is never in
// a picture of the tooth chart that is printed, saved or given to another window, since it is not in the chart's own data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using SparksToothChart;

namespace OpenPmsDental {
	///<summary>What becomes of dictated lines when their patient is left.</summary>
	public enum ChartLeaveAnswer {
		Add,
		ThrowAway,
		Stay,
	}

	public partial class ControlChart:IObservationPlace {
		///<summary>The tab is so much higher than the other tabs, at 96 dpi, as long as Progress Notes keep the height below.</summary>
		private const int HeightDictationMore96=150;
		private const int HeightProgNotesLeast96=220;
		private UI.TabPage? _tabDictation;
		private ChartDictationControl? _chartDictationControl;
		private ObservationSession? _observationSession;
		private Timer? _timerObservations;
		///<summary>The lines that wait, all of one patient. An exam's are here; dictated treatment (SCRIBE-4) adds its own source.</summary>
		private readonly List<IChartLineSource> _listChartLineSources=new List<IChartLineSource>();
		///<summary>Who dictated them, 0 while it is not known. Of patient _patNumProvDictated alone.</summary>
		private long _provNumDictated;
		private long _patNumProvDictated;
		///<summary>Someone chose the provider in the tab for this patient: what the program would guess from the appointment does not replace it.</summary>
		private bool _isProvNumPicked;
		private string _observationNotice="";
		private string _linesDrawn="";
		private string _keyShown="";
		///<summary>The tooth selected on the chart because its line is.</summary>
		private string _toothOfLine="";
		private bool _isSelectingTooth;
		///<summary>Paints the chart with what waits into data of its own; never shown.</summary>
		private ToothChartWrapper? _toothChartWrapperPending;
		private ToothChartRelay? _toothChartRelayPending;
		///<summary>Asks what becomes of the lines (question, the button for Stay, whether any line is ticked); the tests answer for it.</summary>
		public Func<string,string,bool,ChartLeaveAnswer>? FuncAskLeave;
		///<summary>Shows a message; the tests keep it.</summary>
		public Action<string>? ActionShowDictationMessage;

		#region The tab
		///<summary>The main window gives its host (StartDictation).</summary>
		private void Observations_Start() {
			_dictationHost!.Changed+=Observations_HostChanged;
			Disposed+=(sender,e) => {
				_timerObservations?.Dispose();
				_observationSession?.Dispose();
				_toothChartWrapperPending?.Dispose();
			};
			Observations_HostChanged();
		}

		///<summary>The tab is there once dictation is, as read after the sign-in, and stays for it; without dictation the module is as it was.</summary>
		private void Observations_HostChanged() {
			if(IsDisposed || Disposing) {
				return;//the program closes: the host ends after its windows
			}
			bool isShown=_dictationHost!.IsShown && !Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum);
			if(isShown && _tabDictation==null) {
				Observations_MakeTab();
			}
			if(_tabDictation==null) {
				return;
			}
			bool isThere=tabControlProc.TabPages.Contains(_tabDictation);
			if(isShown && !isThere) {
				UI.TabPage tabPageSelected=tabControlProc.SelectedTab;
				int index=tabControlProc.Controls.IndexOf(tabMissing);
				LayoutManager.Add(_tabDictation,tabControlProc);
				if(index>=0) {
					tabControlProc.Controls.SetChildIndex(_tabDictation,index+1);//the tabs stand in the order of the controls
					tabControlProc.LayoutTabs();
				}
				tabControlProc.SelectedTab=tabPageSelected;
			}
			if(!isShown && isThere) {
				bool wasSelected=tabControlProc.SelectedTab==_tabDictation;
				tabControlProc.TabPages.Remove(_tabDictation);
				if(wasSelected && tabControlProc.TabPages.Count>0) {
					tabControlProc.SelectedIndex=0;
					if(_dictLayoutControls!=null) {
						LayoutControls();
					}
				}
			}
			if(isShown) {
				Observations_FindExam()?.RefreshCodes();//Setup > Dictation, Words can have been saved
				Observations_Show();
			}
		}

		private void Observations_MakeTab() {
			_observationSession=_dictationHost!.CreateObservationSession((ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
			_observationSession.Changed+=Observations_Show;
			_dictationHost.SetObservationPlace(this);
			_chartDictationControl=new ChartDictationControl(() => LayoutManager);
			_chartDictationControl.VoiceClick+=Observations_Voice;
			_chartDictationControl.DictateClick+=Observations_Dictate;
			_chartDictationControl.StopRecordedClick+=_dictationHost.StopRecorded;
			_chartDictationControl.FuncProcedureSelected=Observations_GetPlannedSelectedText;
			_chartDictationControl.UndoClick+=Observations_Undo;
			_chartDictationControl.PauseClick+=Observations_Pause;
			_chartDictationControl.CloseBandClick+=Observations_CloseBand;
			_chartDictationControl.ThrowAwayClick+=Observations_AskThrowAway;
			_chartDictationControl.AddClick+=Observations_AddClicked;
			_chartDictationControl.ProviderPicked+=x => {
				_observationNotice="";
				if(_listChartLineSources.Exists(y => y.HasPending && y.PatNum!=PatNumShown)) {
					_observationNotice=ObservationTexts.OtherPatient;//the lines that wait are not of the patient this was chosen for
				}
				else {
					_provNumDictated=x;
					_patNumProvDictated=PatNumShown;
					_isProvNumPicked=x!=0;
				}
				Observations_Show();
			};
			_chartDictationControl.TickClick+=x => Observations_Change(() => x.SetTicked(!x.IsTicked));
			_chartDictationControl.ChoiceClick+=x => Observations_Change(x.Action);
			_chartDictationControl.EditClick+=Observations_Edit;
			_chartDictationControl.SelectedLineChanged+=Observations_SelectToothOfLine;
			_tabDictation=new UI.TabPage(Lan.g(this,"Dictation")) { Name="tabDictation",Size=tabEnterTx.Size,BackColor=tabEnterTx.BackColor };
			_chartDictationControl.Bounds=new Rectangle(Point.Empty,tabEnterTx.Size);
			_chartDictationControl.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
			_tabDictation.Controls.Add(_chartDictationControl);
			SizeChanged+=(sender,e) => Observations_LayoutWidth();
			_timerObservations=new Timer { Interval=100 };
			_timerObservations.Tick+=(sender,e) => {
				_observationSession.Tick();
				_chartDictationControl.ShowLevel(_observationSession.Level);
			};
		}

		///<summary>The tab, opened as a click on it does.</summary>
		private void Observations_SelectTab() {
			if(_tabDictation==null || !tabControlProc.TabPages.Contains(_tabDictation)) {
				return;
			}
			if(tabControlProc.SelectedTab!=_tabDictation || tabControlProc.Height<=tabEnterTx.Top) {
				tabControlProc.SelectedTab=_tabDictation;
				LayoutControls();//higher than the others, and open when it was closed
			}
		}

		///<summary>Called in LayoutControls once the sheet placed the parts: the height of the tabs while Dictation is the one shown, 0 for the sheet's own. It is read from the
		///chair and its list is the work at hand, so it takes some of the height of Progress Notes under it.</summary>
		private int Observations_GetTabHeight() {
			if(_tabDictation==null || tabControlProc.SelectedTab!=_tabDictation || panelGridProg.Parent!=this || panelGridProg.Top<tabControlProc.Top+tabControlProc.Height/2) {
				return 0;
			}
			int more=Math.Min(LayoutManager.Scale(HeightDictationMore96),panelGridProg.Height-LayoutManager.Scale(HeightProgNotesLeast96));
			return more<=0 ? 0 : tabControlProc.Height+more;
		}

		///<summary>In a small window the tabs reach past the Chart's right edge: the Dictation tab keeps to what is seen.</summary>
		private void Observations_LayoutWidth() {
			if(_chartDictationControl==null) {
				return;
			}
			int left=0;
			for(Control control=_chartDictationControl;control!=null && control!=this;control=control.Parent) {
				left+=control.Left;
			}
			_chartDictationControl.SetWidthShown(ClientSize.Width-left);
		}
		#endregion The tab

		#region The lines and their patient
		private long PatNumShown {
			get {
				return IsPatientNull() ? 0 : Pd.PatNum;
			}
		}

		///<summary>Adds lines from another source (SCRIBE-4) for the patient shown.</summary>
		private void Observations_AddSource(IChartLineSource chartLineSource) {
			if(chartLineSource.PatNum!=PatNumShown || _listChartLineSources.Exists(x => x.PatNum!=chartLineSource.PatNum)) {
				throw new InvalidOperationException("Lines of another patient wait.");
			}
			_listChartLineSources.Add(chartLineSource);
		}

		private DictatedExam? Observations_FindExam() {
			return _listChartLineSources.OfType<DictatedExam>().FirstOrDefault();
		}

		private DictatedExam Observations_GetExam() {
			DictatedExam? dictatedExam=Observations_FindExam();
			if(dictatedExam==null) {
				Pd.FillIfNeeded(EnumPdTable.Procedure,EnumPdTable.ToothInitial);
				dictatedExam=DictatedExam.Create(Pd,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
				dictatedExam.ProcStatusChangeUi=new ChartProcStatusUi(this);
				dictatedExam.FuncTreatPlanNums=Observations_GetTreatPlanNums;
				Observations_AddSource(dictatedExam);
			}
			return dictatedExam;
		}

		///<summary>The lines of the patient shown; none while the Chart shows another one than theirs.</summary>
		private List<IChartLine> Observations_GetLines() {
			long patNum=PatNumShown;
			return _listChartLineSources.FindAll(x => patNum!=0 && x.PatNum==patNum).SelectMany(x => x.ListLines).ToList();
		}

		private bool Observations_HasPending {
			get {
				return _listChartLineSources.Exists(x => x.HasPending);
			}
		}

		///<summary>Lines wait that a provider gets when they are added. An order is nobody's entry.</summary>
		private bool Observations_HasPendingOfProvider {
			get {
				return Observations_FindExam()?.HasPending==true;
			}
		}

		///<summary>The patient whose lines wait, 0 for none.</summary>
		public long Observations_PatNumPending {
			get {
				return Observations_HasPending ? _listChartLineSources[0].PatNum : 0;
			}
		}

		///<summary>At the end of every refresh of the module: the same patient's lines stay, and are looked at again with the chart as it is now. Lines that wait stay with
		///their patient whoever is shown; a list with nothing in it goes.</summary>
		private void Observations_ModuleSelected() {
			if(_tabDictation==null) {
				return;
			}
			long patNum=PatNumShown;
			if(_listChartLineSources.Exists(x => x.PatNum!=patNum) && !Observations_HasPending) {
				Observations_ForgetPatient();
			}
			if(_patNumProvDictated!=patNum && !Observations_HasPending) {//who dictated, or was chosen, for one patient says nothing of the next
				Observations_ForgetProvider();
			}
			if(patNum!=0) {
				foreach(IChartLineSource chartLineSource in _listChartLineSources.Where(x => x.PatNum==patNum)) {
					Pd.FillIfNeeded(EnumPdTable.Procedure,EnumPdTable.ToothInitial);
					chartLineSource.Refresh(Pd);
				}
			}
			Observations_Show();
		}

		private void Observations_ForgetPatient() {
			_dictationHost?.StopObservationsNow();
			_listChartLineSources.Clear();
			Observations_ForgetProvider();
			_observationNotice="";
			_observationSession?.ForgetLast();
			_observationSession?.Dismiss();
		}

		private void Observations_ForgetProvider() {
			_provNumDictated=0;
			_patNumProvDictated=0;
			_isProvNumPicked=false;
		}

		///<summary>The module is left: the microphone closes, and what was said before is still read. The lines stay with their patient.</summary>
		private void Observations_ModuleUnselected() {
			if(_dictationHost?.IsObserving==true) {
				_dictationHost.StopObservations();
				_observationNotice=ObservationTexts.LeftChart;
			}
		}

		///<summary>Before another patient (patNumNew; 0 for a log off or an exit) takes the place of the one these lines are of: added, thrown away, or the user stays. After Add,
		///lines that were not ticked, or could not be added, are asked about again. False when the user stays: textStay is the button that says so.</summary>
		public bool Observations_TryLeave(long patNumNew,string textStay) {
			if(!Observations_HasPending && _dictationHost?.IsObserving!=true) {
				return true;
			}
			long patNum=_listChartLineSources.Count>0 ? _listChartLineSources[0].PatNum : PatNumShown;
			if(patNumNew!=0 && patNumNew==patNum) {
				return true;
			}
			bool isAnythingLost=_dictationHost?.StopObservationsNow()==true;//the next words are for somebody else
			string patientName=Patients.GetNameFL(patNum)??"";
			if(isAnythingLost && !Observations_HasPending) {
				Observations_ShowMessage(ObservationTexts.GetWordsLost(patientName));
			}
			bool isAnyAdded=false;
			while(Observations_HasPending) {
				List<IChartLine> listLines=_listChartLineSources.SelectMany(x => x.ListLines).ToList();
				if(listLines.Count==0) {
					break;//words that waited for more
				}
				int countTicked=listLines.Count(x => x.IsTicked);
				ChartLeaveAnswer answer=(FuncAskLeave??Observations_AskLeave)(ObservationTexts.GetLeaveQuestion(patientName,listLines.Count,countTicked,isAnythingLost,
					ObservationTexts.GetTreatment(listLines),_listChartLineSources.Exists(x => x.ListJobNums.Count>0)),textStay,
					countTicked>0);
				if(answer==ChartLeaveAnswer.Stay) {
					if(isAnyAdded && PatNumShown==patNum) {
						ModuleSelected(patNum);
					}
					Observations_Show();
					return false;
				}
				if(answer==ChartLeaveAnswer.ThrowAway) {
					break;
				}
				int countBefore=listLines.Count;
				Observations_Save(patNum);
				isAnyAdded|=_listChartLineSources.Sum(x => x.ListLines.Count)<countBefore;
			}
			Observations_ForgetPatient();
			Observations_Show();
			return true;
		}

		private ChartLeaveAnswer Observations_AskLeave(string question,string textStay,bool canAdd) {
			using FormDictationLeave formDictationLeave=new FormDictationLeave(question,textStay,canAdd);
			formDictationLeave.ShowDialog(FindForm());
			return formDictationLeave.Answer;
		}

		///<summary>At a log off that could not ask: what is lost, told to the same user when they are back; "" when nothing is. The lines are gone after it.</summary>
		string IObservationPlace.TakeNotAdded() {
			if(IsDisposed || Disposing) {
				return "";
			}
			List<IChartLine> listLines=_listChartLineSources.SelectMany(x => x.ListLines).ToList();
			string text=listLines.Count==0 ? "" : ObservationTexts.GetNotAdded(Patients.GetNameFL(_listChartLineSources[0].PatNum)??"",listLines);
			Observations_ForgetPatient();
			Observations_Show();
			return text;
		}
		#endregion The lines and their patient

		#region IObservationPlace
		long IObservationPlace.PatNum {
			get {
				return PatNumShown;
			}
		}

		ObservationSession IObservationPlace.Session {
			get {
				return _observationSession??throw new InvalidOperationException("The tab is not there yet.");
			}
		}

		string IObservationPlace.GetStartProblem(long provNum) {
			_observationNotice="";
			if(PatNumShown==0) {
				return ObservationTexts.NoPatient;
			}
			if(!Observations_HasPending) {
				return "";
			}
			if(_listChartLineSources.Exists(x => x.PatNum!=PatNumShown)) {
				return ObservationTexts.OtherPatient;
			}
			if(provNum==0 || provNum==_provNumDictated || !Observations_HasPendingOfProvider) {
				return "";
			}
			//Whose the lines are that wait is not known: they do not become this provider's without a person saying so.
			return _provNumDictated==0 ? ObservationTexts.ChooseSpeakerFirst : ObservationTexts.OtherProvider;
		}

		string IObservationPlace.PrepareStart(long patNum,long provNum,DictationSpeaker dictationSpeaker) {
			if(patNum==0 || PatNumShown!=patNum) {
				return DictationTexts.PressAgain;
			}
			//Only someone known to be another provider is refused beside lines that wait: the appointment's provider is a guess, and a choice in the tab is the user's word.
			bool isKnown=dictationSpeaker==DictationSpeaker.Pressed || (dictationSpeaker==DictationSpeaker.OfMicrophone && !_isProvNumPicked);
			string problem=((IObservationPlace)this).GetStartProblem(isKnown ? provNum : 0);
			if(problem!="") {
				return problem;
			}
			Observations_SetProvider(provNum,isKnown);
			_observationSession!.SetExam(Observations_GetExam());
			return "";
		}

		private void Observations_SetProvider(long provNum,bool isKnown) {
			if(provNum==0 || (_provNumDictated!=0 && (Observations_HasPendingOfProvider || (_isProvNumPicked && !isKnown)))) {
				return;
			}
			_isProvNumPicked=false;
			_provNumDictated=provNum;
			_patNumProvDictated=PatNumShown;
		}

		///<summary>Whose a recording's lines are, before they go into the list: provNum, 0 when it does not say. Every line of the list is of one provider (Dictated by), so another
		///provider's recording waits until those that are there are dealt with: why, "" when it is settled.</summary>
		private string Observations_TakeProvider(long provNum) {
			if(Observations_HasPendingOfProvider) {
				return provNum==0 && _provNumDictated!=0 ? ObservationTexts.SpeakerNotKnown : ((IObservationPlace)this).GetStartProblem(provNum);
			}
			if(provNum==0 && !_isProvNumPicked) {
				Observations_ForgetProvider();//not the one who dictated before: a person chooses
			}
			Observations_SetProvider(provNum,isKnown:true);//its recording says who dictated it
			return "";
		}

		void IObservationPlace.ReadTranscript(string text,long jobNum,long provNum,DateTime dateDictated) {
			Observations_TakeProvider(provNum);//the host asked GetStartProblem before
			DictatedExam dictatedExam=Observations_GetExam();
			int countBefore=dictatedExam.ListLines.Count;
			ExamAnswer examAnswer=dictatedExam.ReadTranscript(text,jobNum,dateDictated,_dictationHost?.IsOnChart(jobNum)==true);
			if(dictatedExam.ListLines.Count==countBefore) {
				_observationNotice=ObservationTexts.NothingRead;
			}
			_keyShown=examAnswer.ListItems.Count>0 ? "exam"+examAnswer.ListItems[0].Id : "";
			Observations_SelectTab();
			Observations_Show();
		}

		void IObservationPlace.Notice(string text) {
			_observationNotice=text;
			Observations_Show();
		}

		///<summary>For the main window: the tab opened, null when it is not there.</summary>
		public IObservationPlace? Observations_Open() {
			Observations_SelectTab();
			return _tabDictation!=null && tabControlProc.SelectedTab==_tabDictation ? this : null;
		}
		#endregion IObservationPlace

		#region Show
		///<summary>The tab as everything is now. The list and the tooth chart are drawn again only when a line changed.</summary>
		private void Observations_Show() {
			if(_chartDictationControl==null || _observationSession==null || IsDisposed) {
				return;
			}
			DictationHost dictationHost=_dictationHost!;
			bool isOn=dictationHost.IsObserving;
			DictationRecorded? dictationRecorded=dictationHost.GetRecorded(PatNumShown);
			_timerObservations!.Enabled=_observationSession.IsOn;
			List<IChartLine> listLines=Observations_GetLines();
			_chartDictationControl.ShowProviders(Providers.GetProvsForClinic(Clinics.ClinicNum).Where(x => !x.IsNotPerson).ToList(),_patNumProvDictated==PatNumShown ? _provNumDictated : 0);
			_chartDictationControl.ShowSession(ObservationView.Create(_observationSession,isOn && !_observationSession.IsOn,_observationNotice,dictationRecorded),_observationSession,isOn,
				dictationHost.HasLivePhrases,PatNumShown==0 ? ObservationTexts.NoPatient : dictationHost.UnavailableText,isOn || Observations_FindExam()?.CanUndo==true,dictationRecorded);
			string linesNow=string.Join("\n",listLines.Select(x => x.Key+"|"+x.IsTicked+"|"+x.KindText+"|"+x.PlaceText+"|"+x.SurfacesText+"|"+x.CodeText+"|"+x.DescriptionText+"|"
				+x.WordsText+"|"+x.EffectText+"|"+string.Join(";",x.ListMarks)+"|"+x.Edits+"|"+string.Join(";",x.ListChoices.Select(y => y.Text+y.IsChecked))));
			if(linesNow!=_linesDrawn || listLines.Count==0) {
				_linesDrawn=linesNow;
				string keyLast=_observationSession.ItemsLast.Count>0 ? "exam"+_observationSession.ItemsLast[_observationSession.ItemsLast.Count-1].Id : _keyShown;
				_chartDictationControl.ShowLines(listLines,keyLast);
				_keyShown="";
				Observations_PaintPending();
			}
		}
		#endregion Show

		#region The tooth chart
		///<summary>What waits, over the chart at half strength: the chart painted once more with it, into data of its own. Called at the end of FillToothChart and when a line
		///changed. Not on a day before today of the date slider, where the chart is as it was then.</summary>
		private void Observations_PaintPending() {
			if(_tabDictation==null) {
				return;
			}
			PendingChart pendingChart=new PendingChart();
			bool isToday=trackToothProcDates.Value==trackToothProcDates.Maximum;
			if(!IsPatientNull() && isToday && _listDataRowsProcsForGraphical!=null && _listToothInitialsCopy!=null) {
				Observations_GetLines().ForEach(x => x.AddTo(pendingChart));
			}
			if(pendingChart.IsEmpty) {
				toothChartWrapper.SetPending(null);
				return;
			}
			if(_toothChartRelayPending==null) {
				_toothChartWrapperPending=new ToothChartWrapper();
				_toothChartRelayPending=new ToothChartRelay();
				_toothChartRelayPending.SetToothChartWrapper(_toothChartWrapperPending);
			}
			ToothChartRelay toothChartRelay=_toothChartRelayPending;
			toothChartRelay.ResetTeeth();
			ToothChartPainter.PaintPrimaryTeeth(toothChartRelay,Pd.ListToothInitials);
			List<ToothInitial> listToothInitials=_listToothInitialsCopy!.Concat(pendingChart.ListTeethMissing.Distinct()
				.Select(x => new ToothInitial { PatNum=Pd.PatNum,ToothNum=x,InitialType=ToothInitialType.Missing })).ToList();
			ToothChartPainter.PaintToothInitials(toothChartRelay,listToothInitials);
			List<ToothChartPaintProc> listPaintProcs=ToothChartPaintProc.FromDataRows(_listDataRowsProcsForGraphical);
			listPaintProcs.AddRange(ToothChartPaintProc.FromProcedures(pendingChart.ListProcedures));
			ToothChartPainter.PaintProcedures(toothChartRelay,listPaintProcs,listToothInitials,ToothChartPaintOptions.ForChartModule(Pd.Patient,Pd.ListAppointments,isPrinting:false));
			if(checkOrthoGraphics.Checked) {//as DrawOrthoHardware, so that the hardware is in both pictures and keeps its strength
				ToothChartPainter.PaintOrthoHardware(toothChartRelay,ToothChartPainter.GetChartModuleOrthoHardwares(Pd.ListOrthoHardwares,comboOrthoDate.GetSelected<DateTime>(),
					checkShowHidden.Checked));
			}
			Color colorText=Defs.GetDefsForCategory(DefCat.ChartGraphicColors)[11].ItemColor;
			foreach(string toothNum in pendingChart.HashSetTeethMarked) {
				toothChartRelay.SetText(toothNum,colorText,"\u25CF");//a line with no picture of its own
			}
			toothChartWrapper.SetPending(_toothChartWrapperPending!.TcData);
		}

		///<summary>A line is selected: its tooth is, on the chart, and no other.</summary>
		private void Observations_SelectToothOfLine() {
			IChartLine? chartLine=_chartDictationControl?.LineSelectedNow;
			if(chartLine==null || _toothChartRelay==null) {
				return;
			}
			_isSelectingTooth=true;
			try {
				foreach(string toothNum in _toothChartRelay.SelectedTeeth.ToList()) {
					_toothChartRelay.SetSelected(toothNum,false);
				}
				_toothOfLine=chartLine.ToothNum;
				if(_toothOfLine!="") {
					_toothChartRelay.SetSelected(_toothOfLine,true);
				}
				toothChart_ToothSelectionsChanged(this);
			}
			finally {
				_isSelectingTooth=false;
			}
		}

		///<summary>A click on a tooth selects its line; on the tooth of the line selected, the next line of that tooth.</summary>
		private void Observations_ToothClicked() {
			if(_isSelectingTooth || _chartDictationControl==null || tabControlProc.SelectedTab!=_tabDictation) {
				return;
			}
			List<IChartLine> listLines=Observations_GetLines();
			List<string> listTeeth=_toothChartRelay.SelectedTeeth;
			string toothNum=listTeeth.LastOrDefault(x => listLines.Exists(y => y.ToothNum==x))??"";
			bool isUnselected=_toothOfLine!="" && !listTeeth.Contains(_toothOfLine) && listTeeth.Count==0;
			if(isUnselected) {
				toothNum=_toothOfLine;
			}
			if(toothNum=="") {
				return;
			}
			List<IChartLine> listOfTooth=listLines.FindAll(x => x.ToothNum==toothNum);
			if(listOfTooth.Count==0) {
				return;
			}
			int index=listOfTooth.FindIndex(x => x.Key==_chartDictationControl.LineSelectedNow?.Key);
			_toothOfLine=toothNum;
			string key=listOfTooth[(index+1)%listOfTooth.Count].Key;
			if(key==_chartDictationControl.LineSelectedNow?.Key) {
				return;//its only line: a second click lets go of the tooth alone
			}
			_chartDictationControl.SelectLine(key);
		}
		#endregion The tooth chart

		#region Buttons
		private void Observations_Voice() {
			_observationNotice="";
			if(_dictationHost!.IsObserving) {
				_dictationHost.StopObservations();
				return;
			}
			string problem=_dictationHost.StartObservations(0);
			if(problem!="") {
				((IObservationPlace)this).Notice(problem);
			}
		}

		private void Observations_Undo() {
			_observationNotice="";
			if(!_dictationHost!.IsObserving) {
				DictatedExam? dictatedExam=Observations_FindExam();
				dictatedExam?.Undo();
				if(dictatedExam!=null && dictatedExam.Items.ListChangedAfterSaving.Count>0) {
					_observationNotice=ObservationTexts.ChangedAfterSaving;
					dictatedExam.Items.ClearChangedAfterSaving();
				}
				Observations_Show();
				return;
			}
			_observationSession!.Undo();
		}

		private void Observations_Pause() {
			_observationNotice="";
			if(_dictationHost!.GetRecorded(PatNumShown)?.State==DictationFlowState.Recording) {
				_dictationHost.PauseRecorded();
				Observations_Show();
				return;
			}
			if(_observationSession!.State==PerioVoiceState.Paused) {
				_observationSession.Resume();
				return;
			}
			_observationSession.Pause();
		}

		private void Observations_CloseBand() {
			_observationNotice="";
			_observationSession!.Dismiss();
			Observations_Show();
		}

		private void Observations_AskThrowAway() {
			int count=Observations_GetLines().Count;
			if(count==0 || !MsgBox.Show(this,MsgBoxButtons.YesNo,ObservationTexts.GetAskThrowAway(count,_listChartLineSources.Exists(x => x.ListJobNums.Count>0)))) {
				return;
			}
			_listChartLineSources.FindAll(x => x.PatNum==PatNumShown).ForEach(x => x.Clear());
			_observationSession!.ForgetLast();
			Observations_Show();
		}

		///<summary>One change of a line, by hand. The line can be gone by now: "undo" was said while its window was open.</summary>
		private void Observations_Change(Action action) {
			try {
				action();
			}
			catch(ApplicationException ex) {
				Observations_ShowMessage(ex.Message);//no permission, or a code that cannot be kept
			}
			catch(ArgumentException) {
				Observations_ShowMessage(ObservationTexts.LineGone);
			}
			Observations_Show();
		}

		private void Observations_Edit(ChartDictationEdit chartDictationEdit) {
			IChartLine? chartLine=_chartDictationControl!.LineSelectedNow;
			if(chartLine==null) {
				return;
			}
			ToothNumberingNomenclature numbering=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			switch(chartDictationEdit) {
				case ChartDictationEdit.Tooth:
					if((chartLine.Edits&ChartLineEdits.Teeth)!=0) {
						using(FormToothPicker formToothPicker=new FormToothPicker(string.Join(",",chartLine.ListTeeth),null,numbering)) {
							formToothPicker.PointAnchor=Cursor.Position;
							if(formToothPicker.ShowDialog()==DialogResult.OK && formToothPicker.ToothNumbers!="") {
								Observations_Change(() => chartLine.SetTeeth(formToothPicker.ToothNumbers.Split(',')));
							}
						}
						return;
					}
					if((chartLine.Edits&ChartLineEdits.Tooth)==0) {
						return;
					}
					using(FormToothPicker formToothPicker=new FormToothPicker(chartLine.ToothNum,null,numbering,isOneTooth:true)) {
						formToothPicker.PointAnchor=Cursor.Position;
						if(formToothPicker.ShowDialog()==DialogResult.OK && formToothPicker.ToothNumbers!=chartLine.ToothNum) {
							Observations_Change(() => chartLine.SetTooth(formToothPicker.ToothNumbers));
							Observations_SelectToothOfLine();
						}
					}
					break;
				case ChartDictationEdit.Surfaces:
					if((chartLine.Edits&ChartLineEdits.Surfaces)==0) {
						return;
					}
					using(FormSurfacePicker formSurfacePicker=new FormSurfacePicker(chartLine.SurfacesText,chartLine.ToothNum,numbering)) {
						formSurfacePicker.PointAnchor=Cursor.Position;
						if(formSurfacePicker.ShowDialog()==DialogResult.OK) {
							Observations_Change(() => chartLine.SetSurfaces(formSurfacePicker.Surfaces));
						}
					}
					break;
				case ChartDictationEdit.Main:
					ChartLineChoice? chartLineChoice=chartLine.ListChoices.FirstOrDefault(x => x.IsMain);
					if(chartLineChoice==null) {
						Observations_Edit(ChartDictationEdit.Code);
						return;
					}
					Observations_Change(chartLineChoice.Action);
					break;
				case ChartDictationEdit.Code:
					if((chartLine.Edits&ChartLineEdits.Code)==0) {
						return;
					}
					using(FormProcCodes formProcCodes=new FormProcCodes()) {
						formProcCodes.IsSelectionMode=true;
						if(formProcCodes.ShowDialog()==DialogResult.OK) {
							Observations_Change(() => chartLine.SetCode(formProcCodes.CodeNumSelected));
						}
					}
					break;
				case ChartDictationEdit.DoneHere:
					Observations_Change(() => chartLine.SetDoneHere(!chartLine.IsDoneHere));
					break;
				case ChartDictationEdit.Remove:
					Observations_Change(chartLine.Remove);
					Observations_CloseJobs();
					break;
			}
		}

		private void Observations_ShowMessage(string text) {
			if(ActionShowDictationMessage!=null) {
				ActionShowDictationMessage(text);
				return;
			}
			MsgBox.Show(this,text);
		}
		#endregion Buttons

		#region Add to Chart
		private void Observations_AddClicked() {
			using ApiSaveScope? apiSaveScope=SavesOfChart();//READS-CHART
			long patNum=PatNumShown;
			if(patNum==0 || _listChartLineSources.Exists(x => x.PatNum!=patNum)) {
				return;
			}
			_observationNotice="";
			Observations_Save(patNum);
			if(PatNumShown==patNum) {
				ModuleSelected(patNum);//as after every entry of the Chart's own buttons
			}
			Observations_Show();
		}

		///<summary>Adds the ticked lines to the chart of patient patNum, and the findings' lines to the visit's group note. What failed stays, and is said.</summary>
		private void Observations_Save(long patNum) {
			if(_provNumDictated==0) {
				Observations_ShowMessage(ObservationTexts.NoProvider);
				return;
			}
			//Today, whatever is typed as the date of new entries in Enter Treatment: that tab is not seen from this one. What was dictated on another day has that one.
			DateTime date=DateTime.Today;
			_dictationHost?.NoteOnChart(_listChartLineSources.Where(x => x.PatNum==patNum).SelectMany(x => x.ListJobNumsTicked).Distinct().ToList());
			DictatedExam? dictatedExam=_listChartLineSources.OfType<DictatedExam>().FirstOrDefault(x => x.PatNum==patNum);
			List<ObservationNoteLine> listVisitLines=new List<ObservationNoteLine>();
			List<long> listProcNumsPlanned=new List<long>();
			List<string> listMessages=new List<string>();
			Cursor cursorBefore=Cursor;
			Cursor=Cursors.WaitCursor;
			try {
				foreach(IChartLineSource chartLineSource in _listChartLineSources.Where(x => x.PatNum==patNum).ToList()) {//a prompt can change the sources
					ChartLinesSaved chartLinesSaved;
					try {
						chartLinesSaved=chartLineSource.Save(_provNumDictated,date);
					}
					catch(Exception ex) when(!(ex is OutOfMemoryException)) {
						//The chart could not be read, so nothing of this source was saved. What another one saved is still told, and its lines go into the note.
						ApiLog.Write("Dictation: lines were not added to the chart: "+ex.GetType().Name);//a database message can quote what was said
						listMessages.Add(ObservationTexts.NotSaved);
						continue;
					}
					if(chartLinesSaved.Error!="") {
						listMessages.Add(chartLinesSaved.Error);
					}
					listVisitLines.AddRange(chartLinesSaved.ListVisitLines);
					listProcNumsPlanned.AddRange(chartLinesSaved.ListProcNumsPlanned);
					listMessages.AddRange(chartLinesSaved.ListWarnings);
				}
			}
			finally {
				Cursor=cursorBefore;
			}
			if(dictatedExam!=null && dictatedExam.Items.ListChangedAfterSaving.Count>0) {
				listMessages.Add(ObservationTexts.ChangedAfterSaving);
				dictatedExam.Items.ClearChangedAfterSaving();
			}
			//The note first: a recording is closed, and its sound deleted, only when all that was wanted of it is saved.
			Observations_AddToVisitNotes(patNum,listVisitLines,dictatedExam);
			Observations_CloseJobs();
			if(listMessages.Count>0) {
				Observations_ShowMessage(string.Join("\r\n",listMessages));
			}
			Observations_RemindOfPreAuth(patNum,listProcNumsPlanned);
		}

		///<summary>What was found, and what was said of treatment, goes into the group note of its visit. The note typed in its row is saved first, with its questions, as before every other way to a note
		///(PrepareNoteWindow); a signed or locked note, or none, is not written to: the lines are shown, to be copied, and this gives false. isInList: they go back into the list
		///then.</summary>
		private bool Observations_AddToVisitNote(long patNum,DateTime dateVisit,List<string> listNoteLines,bool isInList) {
			DictationVisitNoteWriter dictationVisitNoteWriter=new DictationVisitNoteWriter(new DictationRecords());
			string problem=dictationVisitNoteWriter.Append(patNum,listNoteLines,PrepareNoteWindow,dateVisit);
			if(problem=="") {
				return true;
			}
			string text=problem+"\r\n\r\n"+string.Join("\r\n",listNoteLines)+(isInList ? "\r\n\r\n"+ObservationTexts.StaysInList : "");
			if(ActionShowDictationMessage!=null) {
				ActionShowDictationMessage(text);
				return false;
			}
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(text);
			msgBoxCopyPaste.ShowDialog(FindForm());
			return false;
		}

		///<summary>Recordings whose every line was added, or passed over, are closed; the others stay in Dictations.</summary>
		private void Observations_CloseJobs() {
			List<long> listJobNums=_listChartLineSources.SelectMany(x => x.TakeJobsDone()).ToList();
			if(listJobNums.Count>0) {
				_dictationHost?.ExamsDone(listJobNums);
			}
		}
		#endregion Add to Chart
	}
}

// READS-CHART (docs/port-notes/READS-CHART.md, section 4): the Perio Chart filled from one answer of the OpenPMS API, getPerioChart. Afterwards the window keeps its exams itself: what it saves it knows, so
// nothing is read when another exam is clicked. What somebody else changed is shown when nothing is typed that is not saved yet, else at the next save or click.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using PerioExam=OpenPmsDentalBusiness.PerioExam;

namespace OpenPmsDental {
	public partial class FormPerio {
		///<summary>Null: read from the database.</summary>
		private CoveredWindowReads<PerioChartQuestion,PerioChartData>? _windowReads;
		///<summary>A later answer that the window does not show yet.</summary>
		private PerioChartData? _perioChartDataWaiting;

		#region Opening
		///<summary>Empty until the exams come, when the window is open.</summary>
		private void Reads_Load() {
			contrPerio.ListPerioExams=new List<PerioExam>();
			contrPerio.ListPerioMeasures=new List<PerioMeasure>();
			contrPerio.TeethWithImplant=Array.Empty<int>();
			_listMissingTeeth=new List<string>();
			FillListExams();
		}

		///<summary>False: not read this way. Else the exams come later, and the rest of Load is done then.</summary>
		private bool Reads_Open() {
			if(!ApiRouting.IsReadInThisBuild(ApiArea.Clinical)) {
				return false;
			}
			_windowReads=new CoveredWindowReads<PerioChartQuestion,PerioChartData>(this,PanelClient,LayoutManager,"Perio Chart",new CoveredWindowTexts(Lan.g(this,"Loading..."),
				Lan.g(this,"The perio exams cannot be shown now."),Lan.g(this,"Open PMS keeps trying. The exams show here as soon as there is an answer."),Lan.g(this,"The patient has been deleted.")),
				(x,y) => new PerioChartData(x,y),Reads_Fill,Reads_Take);
			contrPerio.FuncSaveScope=Reads_Saves;
			contrPerio.ActionSaved=Reads_Saved;
			contrPerio.FuncSaveSkipped=Reads_SaveSkipped;
			FormClosed+=(sender,e) => EndPerioOpening();
			Disposed+=(sender,e) => EndPerioOpening();//a window the program closes by force
			_windowReads.Ask(new PerioChartQuestion(_patient.PatNum));
			return true;
		}

		///<summary>A press of the worn Perio button does not wait for exams that no window shows any more.</summary>
		private void EndPerioOpening() {
			if(_windowReads?.IsFilled==false) {
				FuncDictationHost()?.PerioOpeningClosed(this);
			}
		}

		private void Reads_Fill(PerioChartData perioChartData) {
			_perioChartDataWaiting=perioChartData;
			RefreshListExams();
			gridODExam.SetSelected(contrPerio.ListPerioExams.Count-1,true);//this works even if no items.
			FillGrid();
			LoadCharting();
			textInputBox.Focus();
		}
		#endregion Opening

		#region Later answers
		private void Reads_Take(PerioChartData perioChartData) {
			_perioChartDataWaiting=null;
			if(perioChartData.IsSame(contrPerio.ListPerioExams,contrPerio.ListPerioMeasures)) {
				TakeTeeth(perioChartData);
				return;//as after each save of this window
			}
			_perioChartDataWaiting=perioChartData;
			if(contrPerio.HasUnsavedReadings || _isAddingExam || IsNoteTyped() || FuncIsUserBusy?.Invoke()==true) {
				return;//the next save or click takes it
			}
			RefreshExams();
			FillGrid();
		}

		///<summary>The exams and readings again, for a click or a command: through the API what has come meanwhile, and no question. The exam selected stays so while it exists.</summary>
		private void RefreshExams() {
			if(_windowReads==null) {
				contrPerio.ListPerioExams=PerioExams.Refresh(_patient.PatNum);
				contrPerio.ListPerioMeasures=PerioMeasures.GetForPatient(_patient.PatNum);
				return;
			}
			if(_perioChartDataWaiting==null) {
				return;
			}
			int idxSelected=gridODExam.GetSelectedIndex();
			long perioExamNum=idxSelected>=0 && idxSelected<contrPerio.ListPerioExams.Count ? contrPerio.ListPerioExams[idxSelected].PerioExamNum : 0;
			RefreshListExams();
			gridODExam.SetSelected(GetIdxExamOrLast(perioExamNum),true);
		}

		private void TakeWaiting() {
			if(_perioChartDataWaiting==null) {
				return;
			}
			contrPerio.ListPerioExams=_perioChartDataWaiting.MakePerioExams();
			contrPerio.ListPerioMeasures=_perioChartDataWaiting.MakePerioMeasures();
			TakeTeeth(_perioChartDataWaiting);
			_perioChartDataWaiting=null;
		}

		private void TakeTeeth(PerioChartData perioChartData) {
			_listMissingTeeth=perioChartData.ListMissingTeeth;
			contrPerio.TeethWithImplant=perioChartData.TeethDrawn.TeethWithImplant;
		}

		///<summary>Whether another computer made an exam of today.</summary>
		private bool HasExamOfToday() {
			if(_windowReads==null) {
				return PerioExams.Refresh(_patient.PatNum).Any(IsOfToday);
			}
			return _perioChartDataWaiting?.HasExamOf(FuncToday())??contrPerio.ListPerioExams.Any(IsOfToday);
		}
		#endregion Later answers

		#region What the window saves
		///<summary>Around a save: its answer brings the exams along.</summary>
		private IDisposable? Reads_Saves() {
			return ApiSaveScope.For(_windowReads?.Saved);
		}

		///<summary>What came before the save is older than the window's own exams.</summary>
		private void Reads_Saved() {
			_perioChartDataWaiting=null;
		}

		private void Reads_ExamAdded(PerioExam perioExam,List<PerioMeasure> listPerioMeasures,List<int> listSkippedTeeth) {
			if(_windowReads==null) {
				return;
			}
			Reads_Saved();
			contrPerio.ListPerioExams=contrPerio.ListPerioExams.Append(perioExam).ToList();
			contrPerio.ListPerioMeasures=contrPerio.ListPerioMeasures.Concat(listPerioMeasures).Concat(PerioChartData.ToSkipped(perioExam.PerioExamNum,listSkippedTeeth)).ToList();
		}

		private void Reads_ExamDeleted(long perioExamNum) {
			if(_windowReads==null) {
				return;
			}
			Reads_Saved();
			contrPerio.ListPerioExams=contrPerio.ListPerioExams.FindAll(x => x.PerioExamNum!=perioExamNum);
			contrPerio.ListPerioMeasures=contrPerio.ListPerioMeasures.FindAll(x => x.PerioExamNum!=perioExamNum);
		}

		private List<int> Reads_SaveSkipped(long perioExamNum,List<int> listSkippedTeeth,List<int> listSkippedTeethShown) {
			using IDisposable? scope=Reads_Saves();
			List<int> listSkippedTeethNow=PerioMeasures.ChangeSkipped(perioExamNum,_patient.PatNum,listSkippedTeeth,listSkippedTeethShown);
			Reads_Saved();
			contrPerio.ListPerioMeasures=contrPerio.ListPerioMeasures.Where(x => x.PerioExamNum!=perioExamNum || x.SequenceType!=PerioSequenceType.SkipTooth)
				.Concat(PerioChartData.ToSkipped(perioExamNum,listSkippedTeethNow)).ToList();
			return listSkippedTeethNow;
		}

		private List<int> GetSkippedOfLastExam() {
			long perioExamNum=contrPerio.ListPerioExams[contrPerio.ListPerioExams.Count-1].PerioExamNum;
			if(_windowReads==null) {
				return PerioMeasures.GetSkipped(perioExamNum);
			}
			return contrPerio.ListPerioMeasures.Where(x => x.PerioExamNum==perioExamNum && x.SequenceType==PerioSequenceType.SkipTooth && x.ToothValue==1).Select(x => x.IntTooth).ToList();
		}

		///<summary>The window for an exam's date, provider and note.</summary>
		private void ShowExamEdit() {
			using FormPerioEdit formPerioEdit=new FormPerioEdit();
			formPerioEdit.PerioExamCur=_windowReads==null ? _perioExam : contrPerio.ListPerioExams[gridODExam.GetSelectedIndex()];
			PerioChartData? perioChartDataBefore=_perioChartDataWaiting;
			using IDisposable? scope=Reads_Saves();
			formPerioEdit.ShowDialog();
			if(_perioChartDataWaiting==perioChartDataBefore) {//else it came since, and is shown now
				Reads_Saved();
			}
		}

		private void ShowGraphical() {
			FormPerioGraphical formPerioGraphical=new FormPerioGraphical(contrPerio.ListPerioExams[gridODExam.GetSelectedIndex()],_patient);
			if(_windowReads?.Shown!=null) {//all that it draws is here
				long perioExamNum=contrPerio.ListPerioExams[gridODExam.GetSelectedIndex()].PerioExamNum;
				formPerioGraphical.ListPerioMeasures=contrPerio.ListPerioMeasures.FindAll(x => x.PerioExamNum==perioExamNum);
				formPerioGraphical.TeethDrawn=_windowReads.Shown.TeethDrawn;
			}
			formPerioGraphical.Show(this);
		}
		#endregion What the window saves
	}
}

// SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md): the Chart's Dictation tab beside the exam (ControlChart.Observations.cs): Dictate and its kinds, the lines of a
// draft into the list, what the Chart does after treatment was entered or completed, the lines for the notes of the visits they belong to, and the windows that dictated orders
// open. An order writes nothing by itself: it fills a window the program already has, whose own Save, checks and permissions are as they always are. Its line is done when
// that window was saved and what it saved is there; a cancelled window leaves the line.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using ApiSaveScope=OpenPmsDentalBusiness.Api.ApiSaveScope;

namespace OpenPmsDental {
	public partial class ControlChart {
		///<summary>The task list a dictated task went to last: it is offered first for the next one.</summary>
		private long _taskListNumDictated;
		///<summary>Shows a window that an order filled in, and gives what it was closed with; the tests answer for the user. Null: ShowDialog.</summary>
		public Func<Form,DialogResult>? FuncShowOrderWindow;
		///<summary>The same for the patient's referrals, a WPF window.</summary>
		public Action<FrmReferralsPatient>? ActionShowReferrals;

		#region Dictate
		private void Observations_Dictate(DictationPlaceKind dictationPlaceKind,bool isOfProcedure) {
			//Treatment belongs to who speaks, so another provider's lines that wait come first; an order is nobody's entry.
			string problem=((IObservationPlace)this).GetStartProblem(0);
			if(problem!="") {
				((IObservationPlace)this).Notice(problem);
				return;
			}
			_dictationHost!.DictateList(dictationPlaceKind,PatNumShown,isOfProcedure ? Observations_FindPlannedSelected()?.ProcNum??0 : 0,FindForm());
		}

		///<summary>The one planned procedure selected in Progress Notes, null for none or for several rows.</summary>
		private Procedure? Observations_FindPlannedSelected() {
			if(IsPatientNull() || gridProg.SelectedIndices.Length!=1) {
				return null;
			}
			int index=gridProg.SelectedIndices[0];
			long procNum=index<gridProg.ListGridRows.Count && gridProg.ListGridRows[index].Tag is DataRow dataRow && dataRow.Table.Columns.Contains("ProcNum")
				? PIn.Long(dataRow["ProcNum"].ToString()) : 0;
			return procNum==0 ? null : GetPdForMenu(isCheckDb:false,isSilent:true).ListProcedures?.Find(x => x.ProcNum==procNum && x.ProcStatus==ProcStat.TP);
		}

		private string Observations_GetPlannedSelectedText() {
			Procedure? procedure=Observations_FindPlannedSelected();
			return procedure==null ? "" : DictatedExam.GetProcedureText(procedure,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
		}
		#endregion Dictate

		#region Lines of a draft
		bool IObservationPlace.IsShown {
			get {
				return _isModuleSelected && _tabDictation!=null && tabControlProc.SelectedTab==_tabDictation;
			}
		}

		string IObservationPlace.AddDraft(DictationListResult dictationListResult,long provNum) {
			if(PatNumShown==0 || dictationListResult.Target.PatNum!=PatNumShown) {
				return ObservationTexts.NoPatient;
			}
			bool isAdded;
			bool isOnChart=_dictationHost?.IsOnChart(dictationListResult.JobNum)==true;
			HashSet<string> hashSetKeysBefore=Observations_GetLines().Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
			if(dictationListResult.Treatment!=null) {
				DictatedExam dictatedExam=Observations_GetExam();
				(long provNumBefore,bool isPickedBefore)=(_provNumDictated,_isProvNumPicked);
				string problem=Observations_TakeProvider(provNum);//before its lines are there: whose they are is settled then
				if(problem!="") {
					return problem;
				}
				Procedure? procedure=dictationListResult.Target.ProcNum==0 ? null : GetPdForMenu(isCheckDb:false,isSilent:true).ListProcedures.Find(x => x.ProcNum==dictationListResult.Target.ProcNum);
				isAdded=dictatedExam.AddTreatment(dictationListResult,procedure?.ToothNum??"",isOnChart);
				if(!isAdded) {
					(_provNumDictated,_isProvNumPicked)=(provNumBefore,isPickedBefore);
				}
			}
			else {
				isAdded=Observations_GetOrders().AddDraft(dictationListResult,CultureInfo.CurrentCulture,isOnChart);
			}
			if(!isAdded) {
				return DictationListKinds.InListAlready;
			}
			_observationNotice="";
			_keyShown=Observations_GetLines().Find(x => !hashSetKeysBefore.Contains(x.Key))?.Key??"";
			Observations_SelectTab();
			Observations_Show();
			if(dictationListResult.Notice!="") {
				Observations_ShowMessage(dictationListResult.Notice);
			}
			return "";
		}

		private DictatedOrders Observations_GetOrders() {
			DictatedOrders? dictatedOrders=_listChartLineSources.OfType<DictatedOrders>().FirstOrDefault();
			if(dictatedOrders==null) {
				dictatedOrders=new DictatedOrders(PatNumShown,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers),Observations_OpenOrder);
				Pd.FillIfNeeded(EnumPdTable.Procedure);
				dictatedOrders.Refresh(Pd);
				Observations_AddSource(dictatedOrders);
			}
			return dictatedOrders;
		}

		///<summary>The treatment plans that treatment entered now goes into, as with the Chart's own buttons (AddProcHelper).</summary>
		private IReadOnlyList<long> Observations_GetTreatPlanNums() {
			return gridTreatPlans.GetSelectedIndex()<0 ? new List<long>() : gridTreatPlans.SelectedIndices.Select(x => _listTreatPlans[x].TreatPlanNum).ToList();
		}
		#endregion Lines of a draft

		#region After Add to Chart
		///<summary>As after the Chart's own buttons. Its question about a planned appointment comes when the Chart is left, for treatment planned today however it was entered; the
		///attachments and materials of a completed procedure were asked for while it was completed.</summary>
		private void Observations_RemindOfPreAuth(long patNum,List<long> listProcNumsPlanned) {
			if(listProcNumsPlanned.Count==0 || PatNumShown!=patNum) {
				return;
			}
			foreach(Procedure procedure in Procedures.GetManyProc(listProcNumsPlanned,false)) {
				PreAuthReminder_Queue(procedure);
			}
		}

		///<summary>Each visit's lines into its own group note: what was dictated on another day, or is on an appointment of another day, has that day's date. The lines a note did not
		///take are in the list again, which keeps their recordings.</summary>
		private void Observations_AddToVisitNotes(long patNum,List<ObservationNoteLine> listVisitLines,DictatedExam? dictatedExam) {
			foreach(IGrouping<DateTime,ObservationNoteLine> grouping in listVisitLines.GroupBy(x => x.DateVisit.Date).OrderBy(x => x.Key)) {
				bool isInList=dictatedExam!=null && _listChartLineSources.Contains(dictatedExam);//else it is gone, and its recordings stay as they are
				if(!Observations_AddToVisitNote(patNum,grouping.Key,grouping.Select(x => x.Text).ToList(),isInList)) {
					dictatedExam?.ReturnNotes(grouping,ObservationTexts.GetNoteRefused(grouping.Key));
				}
			}
		}
		#endregion After Add to Chart

		#region The windows of orders
		///<summary>The orders whose window is open now, each with it once it is there: a second Open brings it forward.</summary>
		private readonly Dictionary<OrderItem,Form?> _dictOrdersOpen=new Dictionary<OrderItem,Form?>();
		private OrderItem? _orderItemOpening;

		///<summary>Open, on the line of an order. An ApplicationException is shown.</summary>
		private void Observations_OpenOrder(OrderItem orderItem) {
			DictatedOrders? dictatedOrders=_listChartLineSources.OfType<DictatedOrders>().FirstOrDefault(x => x.Has(orderItem));
			if(IsPatientNull() || dictatedOrders==null || dictatedOrders.PatNum!=Pd.PatNum) {
				throw new ApplicationException(ObservationTexts.LineGone);
			}
			if(_dictOrdersOpen.TryGetValue(orderItem,out Form? formOpen)) {
				if(formOpen==null || formOpen.IsDisposed) {
					throw new ApplicationException(ObservationTexts.OpenAlready);
				}
				if(formOpen.WindowState==FormWindowState.Minimized) {
					formOpen.WindowState=FormWindowState.Normal;
				}
				formOpen.Activate();
				return;
			}
			_dictOrdersOpen[orderItem]=null;
			_orderItemOpening=orderItem;
			try {
				Observations_OpenOrderWindow(orderItem,dictatedOrders);
			}
			finally {
				_orderItemOpening=null;
				if(!_dictOrdersOpen.TryGetValue(orderItem,out Form? form) || form==null || form.IsDisposed || !form.Visible) {
					_dictOrdersOpen.Remove(orderItem);//its window is closed again, or did not open; one beside the program takes itself out
				}
			}
		}

		private void Observations_OpenOrderWindow(OrderItem orderItem,DictatedOrders dictatedOrders) {
			long patNum=Pd.PatNum;
			void SetDone() {
				_dictationHost?.NoteOnChart(new[] { orderItem.JobNum });
				if(!dictatedOrders.Has(orderItem)) {
					return;//thrown away while its window was open beside the program: the window saved it all the same, and the recording stays in Dictations
				}
				dictatedOrders.SetDone(orderItem);
				Observations_CloseJobs();
				Observations_Show();
			}
			switch(orderItem.Draft.Kind) {
				case OrderKind.Appointment:
					Observations_OpenPlannedAppt(orderItem,dictatedOrders.GetProceduresFor(orderItem).ConvertAll(x => x.ProcNum),SetDone);
					break;
				case OrderKind.Task:
					Observations_OpenTask(orderItem,patNum,SetDone);
					break;
				case OrderKind.Referral:
					Observations_OpenReferral(orderItem,patNum,SetDone);
					break;
				case OrderKind.LabCase:
					Observations_OpenLabCase(orderItem,patNum,SetDone);
					break;
				case OrderKind.Allergy:
				case OrderKind.Medication:
				case OrderKind.Problem:
					Observations_OpenMedical(orderItem,patNum,SetDone);
					break;
				default:
					throw new ApplicationException(ObservationTexts.LineGone);
			}
		}

		private DialogResult ShowOrderWindow(Form form) {
			using ApiSaveScope? apiSaveScope=SavesOfChart();//READS-CHART
			if(_orderItemOpening!=null) {
				_dictOrdersOpen[_orderItemOpening]=form;
			}
			return FuncShowOrderWindow!=null ? FuncShowOrderWindow(form) : form.ShowDialog(FindForm());
		}

		///<summary>A new planned appointment, the Chart's own way: its permission, restrictions and questions; its length as the program calculates it. The note and the provider are in
		///its window only until that is saved.</summary>
		private void Observations_OpenPlannedAppt(OrderItem orderItem,List<long> listProcNums,Action actionDone) {
			long aptNum=0;
			PlannedApptStatus plannedApptStatus=AppointmentL.CreatePlannedAppt(GetPatientWhole(),(IsReadThroughApi ? Pd.TablePlannedAppts : ChartModules.GetPlannedApt(Pd.PatNum)).Rows.Count+1,listProcNums.Count==0 ? null : listProcNums,
				actionPrepare:(formApptEdit,appointment) => {
					aptNum=appointment.AptNum;
					formApptEdit.NoteDictated=orderItem.GetNote();
					formApptEdit.ProvNumDictated=orderItem.Draft.ProvNum;
				},funcShow:ShowOrderWindow);
			if(plannedApptStatus==PlannedApptStatus.Success && aptNum!=0 && Appointments.GetOneApt(aptNum)!=null) {
				actionDone();
			}
			if(!IsPatientNull()) {
				ModuleSelected(Pd.PatNum);
			}
		}

		///<summary>The lists as the main menu's New Task asks for them, the one used last first; then the task, with the patient attached.</summary>
		private void Observations_OpenTask(OrderItem orderItem,long patNum,Action actionDone) {
			using ApiSaveScope? apiSaveScope=SavesOfChart();//READS-CHART
			using FormTaskListSelect formTaskListSelect=new FormTaskListSelect(TaskObjectType.Patient,IsTaskNew:true) { TaskListNumOffered=_taskListNumDictated };
			formTaskListSelect.Text=Lan.g(formTaskListSelect,"Add Task")+" - "+formTaskListSelect.Text;
			if(ShowOrderWindow(formTaskListSelect)!=DialogResult.OK || formTaskListSelect.ListSelectedLists.Count==0) {
				return;
			}
			_taskListNumDictated=formTaskListSelect.ListSelectedLists[0];
			Task task=new Task { TaskListNum=-1 };//don't show it in any list yet.
			Tasks.InsertForEdit(task);//as everywhere: Edit Task needs its number, and deletes it again when it is cancelled
			Task taskOld=task.Copy();
			task.KeyNum=patNum;
			task.ObjectType=TaskObjectType.Patient;
			task.TaskListNum=_taskListNumDictated;
			task.UserNum=Security.CurUser.UserNum;
			task.Descript=orderItem.GetNote();
			using FormTaskEdit formTaskEdit=new FormTaskEdit(task,taskOld) { IsNew=true,ListTaskListNumsCopyTo=formTaskListSelect.ListSelectedLists.Skip(1).ToList() };
			if(ShowOrderWindow(formTaskEdit)!=DialogResult.OK) {
				return;
			}
			formTaskEdit.SaveCopy(formTaskListSelect.ListSelectedLists.Skip(1).ToList());//Skip one because tasks was saved to first task list
			if(!formTaskEdit.IsDeletedHere) {//its Delete closes it as Save does
				actionDone();
			}
			if(!IsPatientNull()) {
				ModuleSelected(Pd.PatNum);
			}
		}

		///<summary>The patient's referrals with a new "referred to": to the one source whose name was said, else the user chooses it first.</summary>
		private void Observations_OpenReferral(OrderItem orderItem,long patNum,Action actionDone) {
			using ApiSaveScope? apiSaveScope=SavesOfChart();//READS-CHART
			FrmReferralsPatient frmReferralsPatient=new FrmReferralsPatient { PatNum=patNum,NoteNew=orderItem.GetNote(),
				ReferralNumNew=SpokenReferral.Find(orderItem.Draft.Text+" "+orderItem.Draft.WordsQuoted,Referrals.GetDeepCopy(isShort:true)),ProvNumNew=orderItem.Draft.ProvNum };
			if(ActionShowReferrals!=null) {
				ActionShowReferrals(frmReferralsPatient);
			}
			else {
				frmReferralsPatient.ShowDialog();
			}
			if(frmReferralsPatient.RefAttachNumNew!=0) {
				actionDone();
			}
			if(!IsPatientNull()) {
				ModuleSelected(Pd.PatNum);
			}
		}

		///<summary>Edit Lab Case, new, as the Chart's Lab Case button opens it, for the visit's appointment.</summary>
		private void Observations_OpenLabCase(OrderItem orderItem,long patNum,Action actionDone) {
			using ApiSaveScope? apiSaveScope=SavesOfChart();//READS-CHART
			LabCase labCase=new LabCase();
			labCase.PatNum=patNum;
			labCase.ProvNum=Patients.GetProvNum(Pd.Patient);
			labCase.DateTimeCreated=MiscData.GetNowDateTime();
			if(!OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentCalls.IsOn()) {//else its window's Save stores it
				LabCases.Insert(labCase);//as everywhere: Edit Lab Case needs its number, and deletes it again when it is cancelled
			}
			void Fill(FormLabCaseEdit formLabCaseEdit) {
				formLabCaseEdit.FillDictated(orderItem,Observations_GetAptNumOfVisit(patNum));
				_dictOrdersOpen[orderItem]=formLabCaseEdit;
				formLabCaseEdit.FormClosed+=(sender,e) => {
					_dictOrdersOpen.Remove(orderItem);
					if(formLabCaseEdit.DialogResult==DialogResult.OK && !formLabCaseEdit.IsDeleted) {//its Delete closes it as Save does
						actionDone();
					}
				};
			}
			if(PatientWindowsOpen!=null && FuncShowOrderWindow==null) {//FB-2d-1: beside the program
				BesideProgramWindows.ShowLabCase(PatientWindowsOpen,FindForm(),labCase,true,() => RefreshIfShowing(patNum),actionPrepare:Fill,patient:Pd.Patient);
				return;
			}
			using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit { LabCaseCur=labCase,PatientCur=Pd.Patient,IsNew=true };
			Fill(formLabCaseEdit);
			ShowOrderWindow(formLabCaseEdit);
			ModuleSelected(patNum);
		}

		///<summary>Today's appointment when there is one, 0 for none or for several: nothing is guessed.</summary>
		private long Observations_GetAptNumOfVisit(long patNum) {
			List<Appointment> listAppointments=GetAppointmentsToday(patNum).FindAll(x => x.AptStatus==ApptStatus.Scheduled || x.AptStatus==ApptStatus.Complete);
			return listAppointments.Count==1 ? listAppointments[0].AptNum : 0;
		}

		///<summary>Medical on the flag's tab, with its words beside the list: nothing is entered.</summary>
		private void Observations_OpenMedical(OrderItem orderItem,long patNum,Action actionDone) {
			using ApiSaveScope? apiSaveScope=SavesOfChart();//READS-CHART
			Pd.FillIfNeeded(EnumPdTable.PatientNote);
			using FormMedical formMedical=new FormMedical(Pd.PatientNote,Pd.Patient,FormMedical.GetTabName(orderItem.Draft.Kind)) { ListOrdersDictated=new List<OrderItem> { orderItem } };
			bool isSaved=ShowOrderWindow(formMedical)==DialogResult.OK;
			if(isSaved) {
				actionDone();
			}
			ModuleSelected(patNum);
		}
		#endregion The windows of orders
	}
}

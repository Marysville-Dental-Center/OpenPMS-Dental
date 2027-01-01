// MA-ROUTE-PROC (docs/specs/api-procedures.md, 4.3): the chart's entry with the procedures area saved through the OpenPMS API: the procedures of one click are
// collected and sent in one request (createProcedures) at its end; one that needs more is opened in Edit Procedure before it is stored. The API dates the first
// visit, attaches the plans, completes, estimates, and writes the log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public partial class ControlChart {
		///<summary>The procedures of the click being made that need no window, in their order, sent by ChartEntry_Send.</summary>
		private List<Procedure> _listProceduresToEnter=new List<Procedure>();

		///<summary>CODES-SEVERAL: while codes chosen in the list are entered; null for a procedure button and everything else.</summary>
		private CodesLeftOut _codesLeftOut;

		///<summary>AddQuick: worked out now, stored at the end of the click.</summary>
		private void ChartEntry_AddQuick(Procedure procedure,List<Fee> listFees) {
			if(ChartEntry_SetFields(procedure,listFees,_procStatNew,IsEntryLeftToApi)) {
				_listProceduresToEnter.Add(procedure);
			}
		}

		///<summary>AddProcedure: opens Edit Procedure on it, which stores it at its Save. Cancel stores nothing.</summary>
		private void ChartEntry_AddWithWindow(Procedure procedure,List<Fee> listFees) {
			ProcStat procStat=ChartModules.IsToothSelectionValidForTxArea(procedure) || !_procStatNew.In(ProcStat.TP,ProcStat.C) ? _procStatNew : ProcStat.D;
			if(!ChartEntry_SetFields(procedure,listFees,procStat)) {
				return;
			}
			if(!ChartEntry_Send()) {//what the click entered before it, first
				_codesLeftOut?.Add(procedure.CodeNum,procedure.ToothNum);
				return;
			}
			ChartEntry_OpenWindow(procedure);
		}

		private void ChartEntry_OpenWindow(Procedure procedure) {
			_listProceduresLingualClassV.Remove(procedure);
			procedure.ProcStatus=_procStatNew;
			ChartEntry.MakeUnsaved(procedure);
			using FormProcEdit formProcEdit=new FormProcEdit(procedure,(IsProcEditRead ? Pd.Patient : GetPatientWhole()).Copy(),IsProcEditRead ? Pd.Family : GetFamilyWhole(),listToothInitials:Pd.ListToothInitials);
			formProcEdit.IsNew=true;
			if(IsProcEditRead) {//READS-CHART
				formProcEdit.LoadDataOfCaller=GetLoadDataForNew();
				formProcEdit.FuncGetClaimProcHists=GetClaimProcHistsLater(0);
			}
			else {
				formProcEdit.ListClaimProcHistsLoop=new List<ClaimProcHist>();
				Pd.FillIfNeeded(EnumPdTable.ClaimProcHist);
				formProcEdit.ListClaimProcHists=Pd.ListClaimProcHists;
			}
			formProcEdit.ListTreatPlanNums=ChartEntry_GetTreatPlanNums();
			if(formProcEdit.ShowDialog()==DialogResult.OK) {
				ChartEntry_Entered(procedure);
			}
			else if(_codesLeftOut!=null && _codesLeftOut.IsUserGone) {//closed by the program, and not by Cancel
				_codesLeftOut.Add(procedure.CodeNum,procedure.ToothNum);
			}
		}

		private List<long> ChartEntry_GetTreatPlanNums() {
			return gridTreatPlans.GetSelectedIndex()<0 ? new List<long>() : gridTreatPlans.SelectedIndices.Select(x => _listTreatPlans[x].TreatPlanNum).ToList();
		}

		///<summary>READS-CLINICAL: a click sends what was typed, and the API fills in the rest with the fee; so neither coverage nor fees are read for it.</summary>
		private static bool IsEntryLeftToApi => ProcedureSaves.IsLeftToApi(ApiArea.Clinical);

		///<summary>For the procedures of one click. Null when the API works them out.</summary>
		private List<Fee> GetFeesForEntry(List<ProcedureCode> listProcedureCodes) {
			if(IsEntryLeftToApi) {
				return null;
			}
			_listSubstitutionLinks??=SubstitutionLinks.GetAllForPlans(Pd.ListInsPlans);
			return Fees.GetListFromObjects(listProcedureCodes,null,//no proc, so medical code won't have changed
				null,//listProvNumsTreat: providers will instead be set from other places
				Pd.Patient.PriProv,Pd.Patient.SecProv,Pd.Patient.FeeSched,Pd.ListInsPlans,new List<long>(){Pd.Patient.ClinicNum},Pd.ListAppointments,_listSubstitutionLinks,
				DiscountPlanSubs.GetDiscountPlanNumForPat(Pd.PatNum));
		}

		///<summary>What AddProcHelper works out before it stores the procedure; isLeftToApi: only what was typed. False when it may not be entered (the user has been told).</summary>
		private bool ChartEntry_SetFields(Procedure procedure,List<Fee> listFees,ProcStat procStat,bool isLeftToApi=false) {
			Pd.FillIfNeeded(EnumPdTable.Procedure);
			if(ProcedureCodes.AreAnyProcCodesHidden(procedure.CodeNum)) {
				MessageBox.Show(this,Lan.g(this,"Cannot add procedure because it is in a hidden category")+$": {ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode}");
				return false;
			}
			procedure.DateTP=textDate.Text=="" || !textDate.IsValid() ? DateTime.Today : PIn.Date(textDate.Text);
			if(_procStatNew==ProcStat.C && procedure.DateTP.Date>DateTime.Today && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
				MsgBox.Show(this,"Completed procedures cannot be set for future dates.");
				return false;
			}
			long diagnosisNum=listDx.SelectedIndex==-1 ? 0 : listDx.GetSelected<Def>().DefNum;
			long prognosisNum=comboPrognosis.SelectedIndex==0 ? 0 : comboPrognosis.GetSelectedDefNum();
			if(isLeftToApi) {
				ChartEntry.SetFieldsTyped(procedure,Pd.PatNum,procStat,GetPriorityNumForNew(),diagnosisNum,prognosisNum);
				//By date and code; the API, which knows the fee, checks by the fee too.
				return procStat!=ProcStat.C || Security.IsAuthorized(EnumPermType.ProcComplCreate,procedure.ProcDate,procedure.CodeNum,0);
			}
			try {
				return ChartModules.SetFieldsForEntry(procedure,listFees,Pd,procStat,GetPriorityNumForNew(),diagnosisNum,prognosisNum,
					funcGetFee:IsEntryLeftToApi ? ProcedureFees.Lookup : (Func<Procedure,double>)null);
			}
			catch(ApiException ex) {//no fee, no window that would show 0
				ProceduresQuestionL.ShowRefusal(this,ex);
				_codesLeftOut?.Add(procedure.CodeNum,procedure.ToothNum);
				return false;
			}
		}

		///<summary>Stores what the click collected, in one request. procButton: a button whose procedures make multi-visit groups when it is set so, with whether it has
		///auto codes. One that is refused does not keep the others out: the user is told which, and why. False when nothing could be sent.</summary>
		private bool ChartEntry_Send(ProcButton procButton=null,bool hasAutoCodes=false) {
			List<Procedure> listProcedures=_listProceduresToEnter.FindAll(x => x.PatNum==Pd.PatNum);//none of another patient, should a click have failed on the way
			_listProceduresToEnter=new List<Procedure>();
			ProceduresEntered proceduresEntered;
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				//The groups go with the request when nothing of the click was stored by a window; else they are made afterwards, as the program does.
				proceduresEntered=ProcedureSaves.EnterClick(Pd.PatNum,listProcedures,ChartEntry_GetTreatPlanNums(),
					x => procButton!=null && procButton.IsMultiVisit && _listProceduresCharted.IsNullOrEmpty() ? ChartEntry.GetMultiVisitGroups(x,hasAutoCodes,_toothChartRelay.SelectedTeeth) : null,
					(apiQuestion,procedure) => ProceduresQuestionL.For(Pd.Patient,x => procedure)(apiQuestion),_toothChartRelay.SelectedTeeth.ToList(),
					_listProceduresLingualClassV.ToList(),//LINGUAL-V: charted as L5
					arrayColumnsTyped:IsEntryLeftToApi ? ProcedureSaves.GetColumnsTyped(nameof(Procedure.Dx),nameof(Procedure.Prognosis)) : null);
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				_listProceduresLingualClassV.Clear();
				return false;
			}
			foreach(Procedure procedure in proceduresEntered.Entered) {
				_listProceduresLingualClassV.Remove(procedure);
				ChartEntry_Entered(procedure);
			}
			proceduresEntered.Refused.ForEach(x => _listProceduresLingualClassV.Remove(x.procedure));
			string textRefused=ProcedureSaves.GetTextRefused(proceduresEntered.Refused);
			if(textRefused!="") {
				MessageBox.Show(this,textRefused);
			}
			//Of a code the practice requires, which the user did not take: as today, Edit Procedure opens on it.
			foreach(Procedure procedure in proceduresEntered.Declined) {
				if(IsEntryLeftToApi) {//the window shows its provider and its fee too
					long priorityNum=procedure.Priority;//which can be that of its visit on the button
					if(!ChartEntry_SetFields(procedure,listFees:null,_procStatNew)) {
						continue;
					}
					procedure.Priority=priorityNum;
				}
				ChartEntry_OpenWindow(procedure);
			}
			if(procButton!=null && procButton.IsMultiVisit && !proceduresEntered.IsGrouped && !_listProceduresCharted.IsNullOrEmpty()) {
				List<Procedure> listCharted=_listProceduresCharted.FindAll(x => x.ProcStatus!=ProcStat.D);
				foreach(List<int> listGroup in ChartEntry.GetMultiVisitGroups(listCharted,hasAutoCodes,_toothChartRelay.SelectedTeeth)) {
					try {
						ProcMultiVisits.CreateGroup(listGroup.Select(x => listCharted[x]).ToList());
					}
					catch(ApiException ex) {
						ProceduresQuestionL.ShowRefusal(this,ex);
						break;
					}
				}
			}
			return true;
		}

		///<summary>A procedure of the click is stored.</summary>
		private void ChartEntry_Entered(Procedure procedure) {
			Pd.FillIfNeeded(EnumPdTable.Procedure);
			if(!Pd.ListProcedures.Exists(x => x.ProcNum==procedure.ProcNum)) {
				Pd.ListProcedures.Add(procedure);
			}
			_listProceduresCharted?.Add(procedure);
			PreAuthReminder_Queue(procedure);//26.1 carrier preauth reminder, in ControlChart.PreAuth.cs.
		}

		///<summary>Set Complete on an appointment (5.3): as the Appointments module completes one (owner, 2026-12-22), the question about completed procedures with another
		///provider asked before anything is written. appointmentShown: as the Chart showed it when the user clicked; null when that is not known. Has it other procedures since, it is not completed, and the user is told.</summary>
		private void CompleteAppointmentRouted(Appointment appointment,Appointment appointmentShown) {
			if(appointmentShown!=null) {
				try {
					AppointmentCompletion.ThrowIfProceduresChanged(appointmentShown.ProcDescript,appointment.ProcDescript);
				}
				catch(ApiException ex) {
					ProceduresQuestionL.ShowRefusal(this,ex);
					RefreshChartAnew();//nothing was sent, so nothing else would bring what is stored now, and the next Set Complete would be refused again
					return;
				}
			}
			List<Procedure> listProcedures=Procedures.GetProcsForSingle(appointment.AptNum,false);
			bool removeCompletedProcs=ProcedureL.DoRemoveCompletedProcs(appointment,listProcedures.FindAll(x => x.ProcStatus==ProcStat.C),out bool isProviderTold);
			try {
				List<string> listWarnings=AppointmentAnswer.GetWarningsUntold(Appointments.CompleteRouted(appointment,removeCompletedProcs),isProviderTold);
				if(listWarnings.Count>0) {
					MessageBox.Show(this,string.Join("\r\n",listWarnings));
				}
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;
			}
			AutomationL.Trigger(EnumAutomationTrigger.ApptComplete,null,appointment.PatNum);
			AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,listProcedures.Select(x => ProcedureCodes.GetStringProcCode(x.CodeNum)).ToList(),appointment.PatNum);
			ODEvent.Fire(ODEventType.AppointmentEdited,appointment);//as the answer has it
		}

		///<summary>MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.7): Done on the planned appointments: all of them are deleted, then the patient is marked; unticked, only
		///the mark goes.</summary>
		private void SetPlannedDoneRouted(bool isDone) {
			if(AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentSaves.SetPlannedDone(Pd.PatNum,isDone);
			})) {
				Pd.Patient.PlannedIsDone=isDone;
			}
			ModuleSelected(Pd.PatNum);
		}

		///<summary>Attach Lab Fee (Canada): the API leaves a lab procedure that is on a claim and says so, and computes the estimates again.</summary>
		private void AttachLabsRouted(long procNum,List<long> listProcNumsLab) {
			List<string> listWarnings=new List<string>();
			if(!ProceduresQuestionL.TrySave(this,() => listWarnings=ProcedureSaves.AttachLabs(procNum,listProcNumsLab))) {
				return;
			}
			if(listWarnings.Count>0) {
				MessageBox.Show(this,string.Join("\r\n",listWarnings));
			}
			ModuleSelected(Pd.PatNum);
		}

		///<summary>Detach Lab Fee (Canada).</summary>
		private void DetachLabRouted(long procNumLab) {
			if(ProceduresQuestionL.TrySave(this,() => ProcedureSaves.DetachLab(procNumLab))) {
				ModuleSelected(Pd.PatNum);
			}
		}

		///<summary>DeleteRows' procedures in one call. The API checks them again, all together, and skips those that may not go; the counts of the window grow by
		///them.</summary>
		private bool TryDeleteProceduresRouted(List<Procedure> listProcedures,ref int countSkippedSecurity,ref int countSkippedC,ref int countSkippedAttached,
			ref int countSkippedLinkedToOrthoCase,ref int countSkippedAttachedToPreauth)
		{
			if(listProcedures.Count==0) {
				return true;
			}
			ProceduresDeleted proceduresDeleted;
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				proceduresDeleted=ProcedureSaves.DeleteMany(listProcedures,"Chart",_chartModuleData?.GetProcedureETags());
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return false;
			}
			List<string> listRefusals=new List<string>();
			foreach(ProceduresDeletedSkippedItem proceduresDeletedSkippedItem in proceduresDeleted.Skipped) {
				switch(proceduresDeletedSkippedItem.Reason) {
					case "NotAllowed":
						countSkippedSecurity++;
						break;
					case "Completed":
						countSkippedC++;
						break;
					case "Payments":
						countSkippedAttached++;
						break;
					case "OrthoCase":
						countSkippedLinkedToOrthoCase++;
						break;
					case "Preauth":
						countSkippedAttachedToPreauth++;
						break;
					default:
						listRefusals.Add(proceduresDeletedSkippedItem.Detail);
						break;
				}
			}
			if(listRefusals.Count>0) {
				MessageBox.Show(this,string.Join("\r\n",listRefusals.Distinct()));
			}
			return true;
		}

		///<summary>The API signals the billing list with each save of the area.</summary>
		private static void SignalBillingList() {
			if(!ProceduresArea.IsOn()) {
				Signalods.SetInvalid(InvalidType.BillingList);
			}
		}
	}
}

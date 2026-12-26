// Changing the status of a patient's procedures, as the Chart module's right-click menu does (Set Complete, Set EO, Set EC): SCRIBE-4 sets a dictated treatment complete
// the same way (docs/port-notes/SCRIBE-4.md). CanChange, Change and IsProcCompleteAttachedToClaim are Open Dental's code, moved here from ControlChart.cs and ProcedureL.cs,
// and keep its license, the GNU General Public License, version 2 or later (NOTICE); the rest is licensed under the GNU Affero General Public License, version 3 or later.
// See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDentalBusiness {
	///<summary>What a change of status needs of the window it is asked for in. The attachment prompt and Materials used need nothing here: they follow every completed procedure
	///(InventoryTracking.ProcCompleted).</summary>
	public interface IProcStatusChangeUi {
		///<summary>Why it is not done, already translated.</summary>
		void Show(string text);
		///<summary>Already translated.</summary>
		bool AskYesNo(string text);
		///<summary>Right before procedureNew is saved in the place of procedureOld: the plugins' hook of the Chart.</summary>
		void Changing(Procedure procedureNew,Procedure procedureOld);
		///<summary>Procedures were set complete: automation (EnumAutomationTrigger.ProcedureComplete).</summary>
		void Completed(List<string> listProcCodes,long patNum);
		///<summary>MA-ROUTE-PROC: a question the OpenPMS API asks back, in the program's words: "Yes" or "No".</summary>
		string Answer(ApiQuestion apiQuestion) {
			return AskYesNo(apiQuestion.Text) ? ProcedureCalls.Yes : ProcedureCalls.No;
		}
	}

	public static class ProcStatusChange {
		private static void Show(IProcStatusChangeUi iProcStatusChangeUi,string text) {
			iProcStatusChangeUi.Show(Lans.g("ControlChart",text));
		}

		///<summary>Whether the procedure can be given the status. Says why not, unless isSilent. dateEntered is the date typed in the Chart, DateTime.MinValue for none.
		///isCheckDb: reads the patient's procedures and what depends on them again.</summary>
		public static bool CanChange(PatientData patientData,ProcStat procStatNew,long procNum,string procCode,long codeNum,DateTime dateEntered,bool isCheckDb,bool isSilent,
			IProcStatusChangeUi iProcStatusChangeUi)
		{
			Meth.NoCheckMiddleTierRole();
			Action<string> actionNotAuthorized=(msg) => {
				if(!isSilent) {
					iProcStatusChangeUi.Show(msg);
				}
			};
			if(procStatNew==ProcStat.C && !PrefC.GetBool(PrefName.AllowSettingProcsComplete)) {
				if(!isSilent) {
					Show(iProcStatusChangeUi,"Only single appointments and tasks may be set complete. If you want to be able to set procedures complete, you must turn "
						+"on that option in Setup | Preferences | Chart - General | Procedures.");
				}
				return false;
			}
			//check to make sure we don't have non-procedures
			if(procNum==0 || procCode=="~GRP~") {
				if(!isSilent) {
					Show(iProcStatusChangeUi,"Only procedures, single appointments, or single tasks may be set complete.");
				}
				return false;
			}
			//Check for procedures in hidden categories.
			List<string> listProcCodesHidden=ProcedureCodes.GetProcCodesInHiddenCats(codeNum);
			if(procStatNew==ProcStat.C && listProcCodesHidden.Count > 0) {
				if(!isSilent) {
					iProcStatusChangeUi.Show(Lans.g("ControlChart","Procedure is in a hidden category:")+" "+listProcCodesHidden[0]);
				}
				return false;
			}
			if(isCheckDb){
				patientData.Clear(EnumPdTable.Adjustment,EnumPdTable.Appointment,EnumPdTable.ClaimProc,EnumPdTable.OrthoCase,EnumPdTable.PaySplit,EnumPdTable.Procedure);
			}
			patientData.FillIfNeeded(EnumPdTable.Procedure);
			Procedure procedureOld=patientData.ListProcedures.FirstOrDefault(x => x.ProcNum==procNum);
			if(procedureOld==null) {
				if(!isSilent) {
					Show(iProcStatusChangeUi,"Procedure has been deleted.");
				}
				return false;
			}
			if(procedureOld.IsLocked) {
				if(!isSilent) {
					Show(iProcStatusChangeUi,"Locked procedures cannot be edited.");
				}
				return false;
			}
			#region Validation
			if(procedureOld.ProcStatus==procStatNew) {
				if(!isSilent) {
					Show(iProcStatusChangeUi,"Procedure's status already is "+procStatNew);
				}
				return false;
			}
			if(ProcedureCodes.GetWhere(x => x.CodeNum==procedureOld.CodeNum).Count==0) {
				if(!isSilent) {
					Show(iProcStatusChangeUi,$"Missing codenum. Please run database maintenance method {nameof(DatabaseMaintenances.ProcedurelogCodeNumInvalid)}.");
				}
				return false;
			}
			Procedure procedure=procedureOld.Copy();
			procedure.ProcStatus=procStatNew;
			DateTime dateProc=dateEntered;//Mimics how procCur.ProcDate would be changed after validation below.
			//Appt is either set to a claim from the DB, claim from cached list in LoadData.ArrAppts or new Appointment() object.
			//The query that fills LoadData.ArrAppts excludes appts with AptDateTime==MinVal.
			//When set to a new Appointment object this means the user clicked an appt with AptDateTime==MinVal (i.e. unscheduled).
			//Currently all 'appt' and 'procdate' references below are OK with using a new Appointment() obj.
			Appointment appointment=null;
			if(procedure.AptNum!=0) {//if attached to an appointment
				patientData.FillIfNeeded(EnumPdTable.Appointment);
				appointment=patientData.ListAppointments.Find(x => x.AptNum==procedure.AptNum);
				if(appointment is null){
					appointment=new Appointment();
				}
				DateTime dateNow=DateTime.Now;
				if(isCheckDb) {
					dateNow=MiscData.GetNowDateTime();
				}
				if(appointment.AptDateTime.Date > dateNow.Date) {
					if(!isSilent) {
						iProcStatusChangeUi.Show(Lans.g("ControlChart","Not allowed because a procedure is attached to a future appointment with a date of ")
							+appointment.AptDateTime.ToShortDateString());
					}
					return false;
				}
				dateProc=appointment.AptDateTime;
			}
			if(dateProc.Date.Year<1880) {//If not textDate entered or if appt.AptDateTime is invalid.
				dateProc=DateTime.Now;
				if(isCheckDb) {
					dateProc=MiscData.GetNowDateTime();
				}
				//dateProc=isCheckDb ? MiscData.GetNowDateTime() : DateTime.Now;
			}
			if(procedureOld.ProcStatus.In(ProcStat.C,ProcStat.EO,ProcStat.EC)) {
				if(!Procedures.CheckPermissionsAndGlobalLockDate(procedureOld,procedure,dateProc,Security.CurUser,actionNotAuthorized:actionNotAuthorized)) {
					return false;
				}
			}
			//At this point we do not need to check if a procedure status is changing. FormProcEdit.EntriesAreValid() does however.
			if(procedureOld.ProcStatus==ProcStat.C) {
				#region Changing from completed to something else.
				patientData.FillIfNeeded(EnumPdTable.Adjustment);
				List<Adjustment> listAdjustments=patientData.ListAdjustments.FindAll(x=>x.ProcNum==procedure.ProcNum);
				if(listAdjustments.Count>0 && !isSilent
					&& !iProcStatusChangeUi.AskYesNo(Lans.g("ControlChart","This procedure has adjustments attached to it. Changing the status from completed will delete any "
						+"adjustments for the procedure. Continue?"))) 
				{
					return false;
				}
				patientData.FillIfNeeded(EnumPdTable.PaySplit);
				List<PaySplit> listPaySplits=patientData.ListPaySplits.FindAll(x=>x.ProcNum==procedure.ProcNum);
				double sumPaySplits=listPaySplits.Sum(x => x.SplitAmt);
				if(sumPaySplits!=0) {
					if(!isSilent) {
						Show(iProcStatusChangeUi,"Not allowed to modify the status of a procedure that has payments attached to it. Detach payments from the procedure first.");
					}
					return false;
				}
				//Cannot set EC or EO on completed procs on a claim.
				patientData.FillIfNeeded(EnumPdTable.ClaimProc);
				if(IsProcCompleteAttachedToClaim(procedureOld,patientData.ListClaimProcs,actionNotAuthorized)) {
					return false;
				}
				patientData.FillIfNeeded(EnumPdTable.OrthoCase);
				if(patientData.ListOrthoProcLinks.Any(x => x.ProcNum==procNum)) {
					if(!isSilent) {
						Show(iProcStatusChangeUi,"Cannot change the status of completed procedures that are linked to an ortho cases. Detach the procedure from the ortho case first.");
					}
					return false;
				}
				#endregion
			}
			if(procedure.ProcStatus==ProcStat.C) {//User is trying to change status to complete.
				#region Setting proc to complete
				patientData.FillIfNeeded(EnumPdTable.ClaimProc);
				if(IsProcCompleteAttachedToClaim(procedure,patientData.ListClaimProcs,actionNotAuthorized)) {
					return false;
				}
				DateTime date=dateProc;
				if(appointment!=null) {
					date=appointment.AptDateTime;
				}
				if(!Security.IsAuthorized(EnumPermType.ProcComplCreate,date,procedure.CodeNum,procedure.ProcFee,actionNotAuthorized)) {
					return false;
				}
				if(dateProc.Date > DateTime.Today.Date && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
					if(!isSilent) {
						Show(iProcStatusChangeUi,"Completed procedures cannot be set for future dates.");
					}
					return false;
				}
				#endregion
			}
			#endregion
			return true;
		}

		///<summary>Checks if proc is Complete and has ClaimProcs attached to a Claim, and if so, says that this is invalid (translated).</summary>
		public static bool IsProcCompleteAttachedToClaim(Procedure procedure,List<ClaimProc> listClaimProcs,Action<string> actionNotAllowed) {
			Meth.NoCheckMiddleTierRole();
			List<ClaimProc> listClaimProcsFiltered=listClaimProcs.FindAll(x => x.ProcNum==procedure.ProcNum);
			if(procedure.ProcStatus==ProcStat.C && Procedures.IsAttachedToClaim(procedure,listClaimProcsFiltered,isPreauthIncluded:false)) {
				//status cannot be changed for completed procedures attached to a claim, except we allow changing status for preauths.
				actionNotAllowed(Lans.g("Procedures","This is a completed procedure that is attached to a claim.  You must remove the procedure from the claim"+
					" or delete the claim before editing the status."));
				return true;
			}
			return false;
		}

		///<summary>MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.5.3): Change through the OpenPMS API, in one call that does all of it. Throws ODException with the refusal in
		///words for the user ("" when the user stopped it): none is changed then.</summary>
		private static void ChangeRouted(PatientData patientData,List<long> listProcNums,ProcStat procStatNew,DateTime dateEntered,IProcStatusChangeUi iProcStatusChangeUi,
			long provNum,bool isDictated)
		{
			List<Procedure> listProcedures=listProcNums.Select(x => patientData.ListProcedures.Find(y => y.ProcNum==x)).Where(x => x!=null && x.ProcStatus!=procStatNew)
				.ToList();
			if(listProcedures.Count==0) {
				return;
			}
			foreach(Procedure procedureOld in listProcedures) {
				Procedure procedureNew=procedureOld.Copy();
				procedureNew.ProcStatus=procStatNew;
				iProcStatusChangeUi.Changing(procedureNew,procedureOld);
			}
			//CanChange has asked about the adjustments of the completed ones.
			bool isAdjustmentsAsked=listProcedures.Any(x => x.ProcStatus==ProcStat.C);
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				ProcedureSaves.ChangeStatuses(listProcedures,procStatNew,dateEntered,provNum,
					x => x.Code=="adjustments_deleted" && isAdjustmentsAsked ? ProcedureCalls.Yes : iProcStatusChangeUi.Answer(x),
					isDictated ? ProcedureSources.Dictation : null);
			}
			catch(ApiException ex) {
				throw new ODException(ProcedureCalls.GetPlainText(ex),ex);
			}
			if(procStatNew==ProcStat.C) {
				iProcStatusChangeUi.Completed(listProcedures.Select(x => ProcedureCodes.GetStringProcCode(x.CodeNum)).ToList(),patientData.PatNum);
			}
		}

		///<summary>Gives the procedures the status and all that goes with it: dates, clinic, diagnostic codes, estimates, the ortho case, recalls, and for completed ones the visit's
		///group note and automation. Ask CanChange of each before. provNum, when not 0, becomes their provider: a dictated treatment's is the one speaking (SCRIBE-4).
		///isDictated: the OpenPMS API writes dictation's log line with it; the direct path's caller writes its own.</summary>
		public static void Change(PatientData patientData,List<long> listProcNums,ProcStat procStatNew,DateTime dateEntered,IProcStatusChangeUi iProcStatusChangeUi,long provNum=0,
			bool isDictated=false)
		{
			Meth.NoCheckMiddleTierRole();
			if(ProceduresArea.IsOn()) {
				ChangeRouted(patientData,listProcNums,procStatNew,dateEntered,iProcStatusChangeUi,provNum,isDictated);
				return;
			}
			List<string> listProcCodes=new List<string>();//for automation
			List<Procedure> listProceduresSetComplete=new List<Procedure>();
			List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(patientData.PatNum) ;
			OrthoCaseProcedureLinker orthoCaseProcedureLinker=OrthoCaseProcedureLinker.CreateOneForPatient(patientData.PatNum);
			List<Procedure> listProceduresSelected=Procedures.GetManyProc(listProcNums,true);
			for(int i=0;i<listProceduresSelected.Count();i++) {
				if(listProceduresSelected[i].ProcStatus==procStatNew) {
					continue;
				}
				Procedure procedureNew=listProceduresSelected[i].Copy();
				procedureNew.ProcStatus=procStatNew;
				if(procedureNew.ProcStatus==ProcStat.C) {//Proc set complete.
					#region Setting proc complete
					//FB-3g: the code's default notes go into the visit's group note after the loop, not into the procedure.
					procedureNew.DateEntryC=DateTime.Now;//Should this be server date?
					ProcedureCode procedureCodeNew=ProcedureCodes.GetProcCode(procedureNew.CodeNum);
					if(procedureNew.DiagnosticCode=="") {
						Procedures.SetDiagnosticCodesToDefault(procedureNew,procedureCodeNew);
						procedureNew.IcdVersion=PrefC.GetByte(PrefName.DxIcdVersion);
					}

					listProcCodes.Add(ProcedureCodes.GetStringProcCode(procedureNew.CodeNum));
					listProceduresSetComplete.Add(procedureNew);
					#endregion
				}
				Appointment appointment=null;
				if(procedureNew.AptNum!=0) {//if attached to an appointment
					appointment=Appointments.GetOneApt(procedureNew.AptNum);
					if(appointment==null) {//deleted by another user
						procedureNew.AptNum=0;
					}
				}
				if(appointment!=null) {
					procedureNew.ClinicNum=appointment.ClinicNum;
					procedureNew.ProcDate=appointment.AptDateTime.Date;//a day: with the time the Audit Trail names a date changed to itself
					procedureNew.PlaceService=Clinics.GetPlaceService(appointment.ClinicNum);
				}
				else {
					procedureNew.ProcDate=dateEntered;
					procedureNew.PlaceService=Clinics.GetPlaceService(patientData.Patient.ClinicNum);
				}
				if(procedureNew.ProcDate.Year<1880) {
					procedureNew.ProcDate=MiscData.GetNowDateTime().Date;
				}
				//broken appointment procedure codes shouldn't trigger DateFirstVisit update.
				if(procedureNew.ProcStatus==ProcStat.C && !ProcedureCodes.GetStringProcCode(procedureNew.CodeNum).In("D9986","D9987")) {
					Procedures.SetDateFirstVisit(procedureNew.ProcDate,2,patientData.Patient);//by the date it is completed on, set just above
				}
				procedureNew.SiteNum=patientData.Patient.SiteNum;
				if(procedureNew.ProcStatus.In(ProcStat.EC,ProcStat.EO)) {
					procedureNew.DiagnosticCode="";
				}
				if(Userods.IsUserCpoe(Security.CurUser)) {
					//Only change the status of IsCpoe to true.  Never set it back to false for any reason.  Once true, always true.
					procedureNew.IsCpoe=true;
				}
				if(provNum!=0) {
					procedureNew.ProvNum=provNum;//SCRIBE-4. The estimates follow it (Procedures.ComputeEstimates).
				}
				iProcStatusChangeUi.Changing(procedureNew,listProceduresSelected[i]);
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedureNew.CodeNum);
				OrthoProcLink orthoProcLink=orthoCaseProcedureLinker.LinkProcedureToActiveOrthoCaseIfNeeded(procedureNew);
				bool isProcLinkedToOrthoCase=orthoProcLink!=null;
				Procedures.FormProcEditUpdate(procedureNew,listProceduresSelected[i],procedureCode,isProcLinkedToOrthoCase);
				if(isProcLinkedToOrthoCase) {//If proc was linked to an ortho case, pass ortho case data to ComputeEstimates.
					Procedures.ComputeEstimates(procedureNew,procedureNew.PatNum,listClaimProcs,false,patientData.ListInsPlans,patientData.ListPatPlans,patientData.ListBenefits,patientData.Patient.Age,patientData.ListInsSubs,
						orthoProcLink,orthoCaseProcedureLinker.ActiveOrthoCase,orthoCaseProcedureLinker.OrthoSchedule,orthoCaseProcedureLinker.ListOrthoProcLinks);
				}
				else {
					List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
					List<ClaimProc> listClaimProcs2=ClaimProcs.RefreshForTP(patientData.PatNum);
					List<Procedure> listProcedures=Procedures.GetTpForPats(new List<long>(){patientData.PatNum});
					for(int j=0;j<listProcedures.Count;j++) {
						if(listProcedures[j].ProcNum==procedureNew.ProcNum) {
							break;
						}
						listClaimProcHistsLoop.AddRange(ClaimProcs.GetHistForProc(listClaimProcs2,listProcedures[j],listProcedures[j].CodeNum));
					}
					Procedures.ComputeEstimates(procedureNew,procedureNew.PatNum,ref listClaimProcs2,false,patientData.ListInsPlans,patientData.ListPatPlans,patientData.ListBenefits,
						patientData.ListClaimProcHists,listClaimProcHistsLoop,true,patientData.Patient.Age,patientData.ListInsSubs);
				}
			}
			//Mimics FormProcEdit.SaveAndClose()
			Recalls.Synch(patientData.PatNum);
			if(listProcCodes.Count>0) {//Only do if we are completing the procedures. 
				GroupNoteDefaultNotes.AddForCompleted(listProceduresSetComplete,Security.CurUser.UserNum);
				iProcStatusChangeUi.Completed(listProcCodes,patientData.PatNum);
				Procedures.AfterProcsSetComplete(listProceduresSetComplete);
			}
		}
	}
}

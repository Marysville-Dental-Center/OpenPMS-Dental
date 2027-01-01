// Treatment Plan module: the Add Procs toolbar button (Open Dental 25.3, "easier adding of procedures to the active treatment plan", backlog
// package B-TP). Kept in its own partial file so ControlTreat.cs only gets the toolbar button, its click case and its enabled state.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	public partial class ControlTreat {
		///<summary>Add Procs: pick codes (code search, typed code or the Chart's quick buttons), enter teeth and areas, and create them as treatment
		///planned procedures on the Active plan in one step. Only the Active plan can be targeted; a patient with no Active plan gets one.</summary>
		private void ToolBarMainAddProcs_Click() {
			if(PatientCur==null) {
				MsgBox.Show(this,"Please select a patient.");
				return;
			}
			TreatPlan treatPlanTarget=GetAddProcsTarget();
			//With no Active plan at all (no plans, or only Saved ones), the Active plan is created; otherwise it has to be the selected plan.
			if(treatPlanTarget==null && _listTreatPlans!=null && _listTreatPlans.Any(x => TreatPlans.CanAddProcsTo(x))) {
				MsgBox.Show(this,"Select the Active treatment plan first. Procedures can only be added to the Active plan.");
				return;
			}
			//Adding procedures is Chart entry made reachable from here, so it needs the Chart module permission (INFERRED, see docs/port-notes/B-TP.md).
			if(!Security.IsAuthorized(EnumPermType.ChartModule)) {
				return;
			}
			UpdateTPNoteIfNeeded();
			using FormTreatPlanAddProcs formTreatPlanAddProcs=new FormTreatPlanAddProcs(PatientCur,treatPlanTarget);//it needs the name and the number
			long treatPlanNumTarget=treatPlanTarget?.TreatPlanNum??0;
			if(!IsReadThroughApi) {
				formTreatPlanAddProcs.FuncGetTreatPlanNow=() => TreatPlans.GetOne(treatPlanNumTarget);
			}
			else {//the module is told of what others change while the window is open, and the API looks once more when the procedures are added
				formTreatPlanAddProcs.FuncGetTreatPlanNow=() => _treatPlanModuleData?.ModuleData.ListTreatPlans.Find(x => x.TreatPlanNum==treatPlanNumTarget);
			}
			//Added while the window is open: refused, or without an answer, everything that was picked stays in it.
			Patient patient=PatientCur;
			ProcAddResult procAddResult=null;
			bool isTried=false;
			List<Procedure> listProcedures=new List<Procedure>();
			formTreatPlanAddProcs.FuncAdd=(listProcAddEntries,priorityNum) => {
				isTried=true;
				procAddResult=TryAddProcs(formTreatPlanAddProcs,patient,treatPlanNumTarget,listProcAddEntries,priorityNum,listProcedures);
				return procAddResult!=null;
			};
			formTreatPlanAddProcs.ShowDialog();
			if(PatientCur?.PatNum!=patient.PatNum) {
				return;//deleted meanwhile: the module has said so
			}
			if(procAddResult==null) {
				if(isTried) {
					ModuleSelected(patient.PatNum);//shows whether they were added, when only the answer was lost
				}
				return;
			}
			if(!ProceduresArea.IsOn()) {//MA-ROUTE-PROC: the API asked before it added them
				ApplyAutoCodesToAddedProcs(procAddResult);
			}
			RefreshAfterAddProcs(procAddResult);
		}

		///<summary>Null when nothing was added, and the user has been told. listProcedures: the window's own for all its tries (ProcAddHelper.AddToActivePlan).</summary>
		private ProcAddResult TryAddProcs(Form formOwner,Patient patient,long treatPlanNum,List<ProcAddEntry> listProcAddEntries,long priorityNum,List<Procedure> listProcedures) {
			string text;
			using OpenPmsDentalBusiness.Api.ApiSaveScope apiSaveScope=SavesOfTreat();
			formOwner.Cursor=Cursors.WaitCursor;
			try {
				return ProcAddHelper.AddToActivePlan(patient.PatNum,treatPlanNum,listProcAddEntries,priorityNum,DateTime.Today,
					ProceduresQuestionL.For(patient,x => GetProcedureAsked(listProcAddEntries,x)),listProcedures);
			}
			catch(ODException ex) {
				text=ProcedureCalls.GetTextShown(ex);
				OpenPmsDentalBusiness.Api.ApiQuestion apiQuestion=(ex.InnerException?.InnerException as OpenPmsDentalBusiness.Api.ApiException)?.Question;//of a save that the user stopped
				if(text=="" && apiQuestion?.Code==ProcedureCalls.CodeAutoCode) {
					text=Lan.g(this,"Nothing was added. The practice requires the recommended code in place of")+" "
						+ProcedureCodes.GetStringProcCode(GetProcedureAsked(listProcAddEntries,Math.Max(apiQuestion.Entry,0)).CodeNum,doThrowIfMissing:false)+". "
						+Lan.g(this,"Take it, or remove that row and add the others.");
				}
			}
			finally {
				formOwner.Cursor=Cursors.Default;
			}
			if(text!="") {
				MessageBox.Show(formOwner,text);
			}
			return null;
		}

		///<summary>For an auto code's question: the entry it is about, only for its code. An entry can make several procedures, all of its code.</summary>
		private static Procedure GetProcedureAsked(List<ProcAddEntry> listProcAddEntries,int index) {
			int count=0;
			foreach(ProcAddEntry procAddEntry in listProcAddEntries) {
				count+=ProcAddHelper.GetPlacements(ProcedureCodes.GetProcCode(procAddEntry.CodeNum),procAddEntry.ToothEntry,procAddEntry.SurfEntry,
					(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers),out string _).Count;
				if(index<count) {
					return new Procedure { CodeNum=procAddEntry.CodeNum };
				}
			}
			return new Procedure { CodeNum=listProcAddEntries[0].CodeNum };
		}

		///<summary>The plan selected in the plans grid when it can take new procedures (the Active plan). Null when nothing or another plan is
		///selected.</summary>
		private TreatPlan GetAddProcsTarget() {
			if(_listTreatPlans==null || gridPlans.SelectedIndices.Length==0 || gridPlans.SelectedIndices[0]>=_listTreatPlans.Count) {
				return null;
			}
			TreatPlan treatPlan=_listTreatPlans[gridPlans.SelectedIndices[0]];
			if(!TreatPlans.CanAddProcsTo(treatPlan)) {
				return null;
			}
			return treatPlan;
		}

		///<summary>As Chart entry does right after creating a procedure: when the auto codes recommend another code, offer it. If the office requires
		///auto codes and the user declines, the procedure opens for editing, and cancelling that removes it.</summary>
		private void ApplyAutoCodesToAddedProcs(ProcAddResult procAddResult) {
			PatientData patientData=procAddResult.PatientData;
			for(int i=0;i<procAddResult.ListProcedures.Count;i++) {
				Procedure procedure=procAddResult.ListProcedures[i];
				List<ClaimProc> listClaimProcs=procAddResult.GetClaimProcs(procedure.ProcNum);
				long codeNumRecommended=ProcAddHelper.GetRecommendedCodeNum(procedure,patientData.Patient,listClaimProcs);
				if(codeNumRecommended==procedure.CodeNum) {
					continue;
				}
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
				FrmAutoCodeLessIntrusive frmAutoCodeLessIntrusive=new FrmAutoCodeLessIntrusive(patientData.Patient,procedure,procedureCode,codeNumRecommended,
					patientData.ListPatPlans,patientData.ListInsSubs,patientData.ListInsPlans,patientData.ListBenefits,listClaimProcs);
				if(frmAutoCodeLessIntrusive.ShowDialog() || !PrefC.GetBool(PrefName.ProcEditRequireAutoCodes)) {
					continue;
				}
				using FormProcEdit formProcEdit=new FormProcEdit(procedure,patientData.Patient,patientData.Family,listToothInitials:_listToothInitials);
				formProcEdit.ListClaimProcHists=patientData.ListClaimProcHists;
				formProcEdit.ShowDialog();
				if(formProcEdit.DialogResult==DialogResult.OK) {
					continue;
				}
				try {
					Procedures.Delete(procedure.ProcNum,true);//also deletes the claimprocs
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
				}
			}
		}

		///<summary>Refreshes the module (which audits the plans and recomputes the estimates shown), selects the Active plan and the new rows.</summary>
		private void RefreshAfterAddProcs(ProcAddResult procAddResult) {
			ModuleSelectedThen(() => {
				int idxPlan=_listTreatPlans.FindIndex(x => procAddResult.TreatPlanActive.TreatPlanNum==0 ? x.TPStatus==TreatPlanStatus.Active : x.TreatPlanNum==procAddResult.TreatPlanActive.TreatPlanNum);
				if(idxPlan<0) {
					return;
				}
				gridPlans.SetAll(false);
				gridPlans.SetSelected(idxPlan,true);
				FillMain();
				List<long> listProcNums=procAddResult.ListProcedures.Select(x => x.ProcNum).ToList();
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					if(gridMain.ListGridRows[i].Tag is ProcTP procTP && listProcNums.Contains(procTP.ProcNumOrig)) {
						gridMain.SetSelected(i,true);
					}
				}
			});
		}
	}
}

// MA-ROUTE-PROC (docs/specs/api-procedures.md, 4.1): Edit Procedure with the procedures area saved through the OpenPMS API: nothing is written before Save,
// a new procedure is not stored while its window is open, the estimates shown are a preview, and Save is one call (saveProcedure, or createProcedures for a
// new one) that also does what the window's close did. A refused save leaves the window open as it was.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	public partial class FormProcEdit {
		///<summary>The plans selected in the Chart, which a new planned procedure goes on; none for the active plan.</summary>
		public List<long> ListTreatPlanNums=new List<long>();
		///<summary>Who enters the new procedure (ProcedureSources), null for the chart; with the account's sales tax the procedures taxed, and what was asked before the
		///window opened.</summary>
		public string SourceEntry;
		public List<long> ListProcNumsTaxed;
		public bool IsSecondSalesTaxConfirmed;
		///<summary>Who signs instead of the signed-in user, after Change User.</summary>
		private readonly ApiSigners _apiSigners;
		///<summary>The user's choice in the last merge window, sent with the save.</summary>
		private ProcNoteMergeSent _procNoteMergeSent;
		///<summary>My text, which Keep Theirs left: the API logs the choice by it.</summary>
		private string _noteMineLeft;
		///<summary>The newest note row when the window opened, 0 for none.</summary>
		private long _procNoteNumAtLoad;
		///<summary>The answers given to the window's own questions, in this click of Save.</summary>
		private ProcedurePrompts _procedurePrompts=new ProcedurePrompts(nameof(FormProcEdit));
		///<summary>Do Not Bill to Ins was clicked; how the box was before the first click.</summary>
		private bool _isNoBillInsClicked;
		private bool? _isNoBillInsAtLoad;
		private string _canadaLabFeesAtLoad="";

		///<summary>A new procedure of which nothing is stored yet.</summary>
		private bool IsUnsaved => _procedure.ProcNum==ProcedureSaves.PROCNUM_UNSAVED;

		///<summary>At the end of the load. The estimates of an unsaved procedure are the preview's; what needs its number waits until it is saved.</summary>
		private void Routed_Load() {
			_canadaLabFeesAtLoad=GetCanadaLabFees();
			if(!IsUnsaved) {
				return;
			}
			ComputeEstimatesPreview(isInitialEntry:true);
			if(SourceEntry!=null) {//the account's own entry shows this window only when its save was refused: it is stored by its Save, under its own rules
				butReferral.Enabled=false;
				butAddEstimate.Enabled=false;
				butAddAdjust.Enabled=false;
				butAddExistAdj.Enabled=false;
			}
		}

		///<summary>The procedure as the first of these buttons stored it, before the window's Save; null when none was used.</summary>
		private Procedure _procedureStoredFirst;

		///<summary>Referral, Add Estimate, Add Adjustment, Add Existing Adj and an estimate's own window need the number of the procedure, which the program's new procedure has from
		///the start. Here it is stored when the first of them is used: as planned until Save, and Cancel deletes it with what was added. False when it was refused, which the user
		///has been told.</summary>
		private bool Routed_TryStoreFirst() {
			if(!ProceduresArea.IsOn() || !IsUnsaved) {
				return true;
			}
			Procedure procedureStored=null;
			if(!ProceduresQuestionL.TrySave(this,() => {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				procedureStored=ProcedureSaves.StoreNew(_procedure,ListTreatPlanNums);
			})) {
				return false;
			}
			_procedureStoredFirst=procedureStored.Copy();
			_procedureOld=procedureStored;//what the Save compares with
			List<OpenPmsDentalBusiness.ClaimProc> listClaimProcsPreview=_listClaimProcs;
			_listClaimProcs=ClaimProcs.RefreshForProc(_procedure.ProcNum);
			foreach(OpenPmsDentalBusiness.ClaimProc claimProc in _listClaimProcs) {//Do Not Bill to Ins, as it was clicked, goes with the Save
				claimProc.NoBillIns=listClaimProcsPreview.Find(x => x.InsSubNum==claimProc.InsSubNum && x.PlanNum==claimProc.PlanNum)?.NoBillIns??claimProc.NoBillIns;
			}
			ComputeEstimatesPreview(isInitialEntry:false);
			return true;
		}

		///<summary>Cancel after Routed_TryStoreFirst: as the program's Cancel of a new procedure, the adjustments on it go, then the procedure with its estimates and referrals.</summary>
		private void CancelStoredFirst() {
			if(!ProceduresQuestionL.TrySave(this,() => {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				foreach(Adjustment adjustment in Adjustments.GetForProcs(new List<long> { _procedureStoredFirst.ProcNum })) {
					Adjustments.Delete(adjustment);
				}
				ProcedureSaves.CancelStored(_procedureStoredFirst);
			})) {
				MsgBox.Show(this,"The new procedure could not be taken back. Delete it in the Chart.");
			}
		}

		private string GetCanadaLabFees() {
			return textCanadaLabFee1.Text+"|"+textCanadaLabFee2.Text;
		}

		///<summary>The estimates of the procedure as the window has it, in the window's list only.</summary>
		private void ComputeEstimatesPreview(bool isInitialEntry) {
			Procedures.ComputeEstimates(_procedure,_patient.PatNum,ref _listClaimProcs,isInitialEntry,_listInsPlans,_listPatPlans,_listBenefits,
				null,null,false,
				_patient.Age,_listInsSubs,
				null,false,false,_listSubstitutionLinks,false,
				null,_lookupFees);
			FillIns(false);
		}

		///<summary>Do Not Bill to Ins: kept in the window until Save, with the preview of what it does to the estimates.</summary>
		private void NoBillInsClickedRouted() {
			if(!_isNoBillInsClicked) {
				_isNoBillInsClicked=true;
				_isNoBillInsAtLoad=Procedures.GetNoBillInsState(_listClaimProcs);
			}
			_procedure.NoBillIns=checkNoBillIns.CheckState==CheckState.Checked;
			foreach(OpenPmsDentalBusiness.ClaimProc claimProc in _listClaimProcs) {
				if(claimProc.Status.In(ClaimProcStatus.Estimate,ClaimProcStatus.CapClaim,ClaimProcStatus.CapEstimate)) {
					claimProc.NoBillIns=_procedure.NoBillIns;
				}
			}
			ComputeEstimatesPreview(isInitialEntry:false);
		}

		///<summary>SaveAndClose from the last of the window's own checks on, once _procedure holds everything the window shows: one call, then what the program does
		///on this computer. isRetried: the API found a newer note than the window did, and the merge window has been shown for it.</summary>
		private void SaveRouted(bool isRetried=false) {
			bool isSigned=_signatureChanged && !signatureBoxWrapper.SigIsBlank;
			bool isTextChanged=ProcNoteMerges.IsNoteTextChanged(_procedureOld.Note,textNotes.Text);
			if((isSigned || isTextChanged) && !ProcedureNotesApi.IsSigner(_Userod.UserNum,_apiSigners.Get())) {
				MessageBox.Show(this,ProcedureNotesApi.GetTextOtherSigner());
				return;
			}
			bool isSignatureRemoved=_signatureChanged && !isSigned && !isTextChanged && !_procedureOld.Signature.IsNullOrEmpty();
			bool isLabFeesChanged=CultureInfo.CurrentCulture.Name.EndsWith("CA") && !_procedureCode.IsCanadianLab && GetCanadaLabFees()!=_canadaLabFeesAtLoad;
			List<Procedure> listProceduresLab=!isLabFeesChanged || IsUnsaved ? new List<Procedure>() : Procedures.GetCanadianLabFees(_procedure.ProcNum);
			double labFee1=PIn.Double(textCanadaLabFee1.Text);
			double labFee2=PIn.Double(textCanadaLabFee2.Text);
			if(isLabFeesChanged && LabFeesApi.IsAdding(listProceduresLab,labFee1,labFee2) && Procedures.IsAttachedToClaim(_procedure,_listClaimProcs)) {
				MsgBox.Show(this,"Cannot attach a lab fee to a procedure already on a claim.");
				return;
			}
			_procedure.Note=textNotes.Text;
			ProcedureSave procedureSave=new ProcedureSave(_procedure,_procedureOld) {
				IsFeeTyped=_isTpFeeTyped,
				IsQuickAdd=_isQuickAdd,
				IsSignatureClearedConfirmed=_hasUserChanged,//butSave_Click asked
				Signature=isSigned ? ProcedureNotesApi.ToSignature(signatureBoxWrapper) : isSignatureRemoved ? ProcedureNotesApi.MakeEmptied() : null,
				TreatPlanNums=ListTreatPlanNums,
				NoBillIns=_isNoBillInsClicked ? _procedure.NoBillIns : (bool?)null,
				Signer=_apiSigners.Get(),
				Source=IsUnsaved ? SourceEntry : null,
				SalesTaxProcNums=IsUnsaved ? ListProcNumsTaxed : null,
			};
			if(IsUnsaved && IsSecondSalesTaxConfirmed) {
				procedureSave.Answers["sales_tax_exists"]=ProcedureCalls.Yes;
			}
			foreach(KeyValuePair<string,string> keyValuePair in _procedurePrompts.Answers) {
				procedureSave.Answers[keyValuePair.Key]=keyValuePair.Value;
			}
			//A Topaz pad's or a digital signature is encrypted on this computer, with the key of the note once it is stored.
			bool isSignedAfter=isSigned && procedureSave.Signature==null;
			//A locked note is not signed any more: then the lock comes last.
			bool isLockedAfter=isSignedAfter && _procedure.IsLocked && !_procedureOld.IsLocked;
			if(isLockedAfter) {
				_procedure.IsLocked=false;
			}
			if(isTextChanged || procedureSave.Signature!=null) {//an emptied box is sent with the text as it is
				procedureSave.Note=textNotes.Text;
				procedureSave.ProcNoteNumSeen=_procNoteMergeSent?.ProcNoteNumSeen??_procNoteNumAtLoad;
			}
			if(_procNoteMergeSent!=null) {
				if(_procNoteMergeSent.MergeChoice==ProcNoteMergeChoice.KeepTheirs) {
					if(procedureSave.Note==null) {
						procedureSave.Note=_noteMineLeft;//not saved: the API logs that it was left
						procedureSave.ProcNoteNumSeen=_procNoteMergeSent.ProcNoteNumSeen;
						procedureSave.MergeChoice=_procNoteMergeSent.MergeChoice.ToString();
						procedureSave.ProcNoteNumMerged=_procNoteMergeSent.ProcNoteNumMerged;
					}
					else {
						procedureSave.ProcNoteNumSeen=_procNoteMergeSent.ProcNoteNumMerged;//written on top of theirs
					}
				}
				else if(procedureSave.Note!=null) {
					procedureSave.MergeChoice=_procNoteMergeSent.MergeChoice.ToString();
					procedureSave.ProcNoteNumMerged=_procNoteMergeSent.ProcNoteNumMerged;
					procedureSave.NoteMerged=_procNoteMergeSent.MergeChoice==ProcNoteMergeChoice.SaveMerged ? textNotes.Text : null;
				}
			}
			if(!IsUnsaved) {
				procedureSave.ClaimNumsSeen=_listClaimProcs.Select(x => x.ClaimNum).Where(x => x>0).Distinct().ToList();
			}
			ProcStat procStatOld=_procedureOld.ProcStatus;
			Cursor=Cursors.WaitCursor;
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				Func<ApiQuestion,string> funcAsk=ProceduresQuestionL.For(_patient,x => _procedure);
				if(IsUnsaved) {
					ProcedureSaves.Create(procedureSave,funcAsk);
				}
				else {
					ProcedureSaves.Save(procedureSave,funcAsk);
				}
			}
			catch(ApiException ex) when((ex.Question?.Code??(ex.InnerException as ApiException)?.Question?.Code)==ProcedureCalls.CodeNoteMerge && !isRetried) {
				if(NoteMerge_TryResolve()) {
					_procedure.IsLocked|=isLockedAfter;
					SaveRouted(isRetried:true);
				}
				return;
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;//the window stays open with everything typed
			}
			finally {
				Cursor=Cursors.Default;
			}
			_apiSigners.LogWaiting(_procedure.ProcNum);
			if((!isSignedAfter || SignAfterSave()) && isLockedAfter) {
				LockAfterSave();
			}
			if(isLabFeesChanged) {
				SaveLabFees(listProceduresLab,labFee1,labFee2);
			}
			if(_procedureCode.TreatArea==TreatmentArea.Surf) {
				//LINGUAL-V: the API does not keep this table yet, so the program writes it after the save.
				ProcLingualClassVs.SetFromDisplay(_procedure.ProcNum,_procedure.Surf,textSurfaces.Text);
			}
			if(_isNoBillInsClicked && AutomationDoNotBillIns.DoesFire(_isNoBillInsAtLoad,_procedure.NoBillIns)) {
				AutomationL.Trigger(EnumAutomationTrigger.DoNotBillInsuranceCheck,null,_procedure.PatNum,triggerObj:_procedure);
			}
			if(procStatOld!=ProcStat.C && _procedure.ProcStatus==ProcStat.C && !_isQuickAdd) {
				AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,new List<string> { ProcedureCodes.GetStringProcCode(_procedure.CodeNum) },_procedure.PatNum);
			}
			_dictationNoteBox?.Saved(_procedure.Note);
			DialogResult=DialogResult.OK;
		}

		///<summary>The lab fees typed on the Canada tab. The procedure is saved whatever happens here; the user is told what was not.</summary>
		private void SaveLabFees(List<Procedure> listProceduresLab,double labFee1,double labFee2) {
			try {
				LabFeesApi.Save(_procedure,listProceduresLab,labFee1,labFee2,fee => Procedures.MakeCanadaLab(_procedure,fee));
			}
			catch(ApiException ex) {
				MessageBox.Show(this,Lan.g(this,"The procedure was saved, but not all of its lab fees.")+"\r\n"+ProcedureCalls.GetUserText(ex));
			}
		}

		///<summary>Lock, once the signature this computer encrypts is on the note.</summary>
		private void LockAfterSave() {
			Procedure procedureOld=_procedure.Copy();
			_procedure.IsLocked=true;
			try {
				ProcedureSaves.Save(new ProcedureSave(_procedure,procedureOld),null);
			}
			catch(ApiException ex) {
				_procedure.IsLocked=false;
				MessageBox.Show(this,Lan.g(this,"The procedure was saved and signed, but not locked.")+"\r\n"+ProcedureCalls.GetUserText(ex));
			}
		}

		///<summary>Signs the note just saved with the signature this computer encrypts. The procedure is saved whatever happens here; the user is told when the note is
		///not signed, and it is false then.</summary>
		private bool SignAfterSave() {
			string reason;
			try {
				bool isTopaz=signatureBoxWrapper.GetSigIsTopaz();
				List<ProcNoteSignResult> listResults=ProcedureNotesApi.SignAsStored(new List<long> { _procedure.ProcNum },
					keyText => (signatureBoxWrapper.GetSignature(keyText),isTopaz),apiSigner:_apiSigners.Get());
				if(listResults[0].IsSigned) {
					return true;
				}
				reason=listResults[0].Reason;
			}
			catch(ApiException ex) {
				reason=ProcedureCalls.GetUserText(ex);
			}
			catch(Helper32Exception ex) {
				reason=ex.Message;
			}
			MessageBox.Show(this,Lan.g(this,"The procedure was saved, but its note was not signed.")+"\r\n"+reason);
			return false;
		}

		///<summary>The window closes without a save: nothing is written, but the mark that a provider saw the procedure.</summary>
		private void ClosedRouted() {
			if(DialogResult!=DialogResult.OK && _procedureStoredFirst!=null) {
				CancelStoredFirst();
				return;
			}
			if(DialogResult!=DialogResult.OK && !IsUnsaved && Userods.IsUserCpoe(_Userod) && !_procedureOld.IsCpoe) {
				try {
					ProcedureSaves.MarkCpoeInBackground(_procedure.ProcNum,_apiSigners.HandOver());//of the provider the window was changed to
				}
				catch(ApiException ex) {//no session: never stops the window
					ApiLog.Write("MA-ROUTE-PROC: a procedure was not marked as CPOE: "+ex.ToLogLine());
				}
			}
		}
	}
}

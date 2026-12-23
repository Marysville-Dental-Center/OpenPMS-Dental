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

		///<summary>A procedure is locked with the Lock button (ProcLockingIsAllowed). Not yet through the API, which locks by dates only (the Procedure Lock Tool).
		///</summary>
		private static bool IsLockOffered() {
			return PrefC.GetBool(PrefName.ProcLockingIsAllowed) && !ProceduresArea.IsOn();
		}

		///<summary>At the end of the load. The estimates of an unsaved procedure are the preview's; what needs its number waits until it is saved.</summary>
		private void Routed_Load() {
			_canadaLabFeesAtLoad=GetCanadaLabFees();
			if(!IsUnsaved) {
				return;
			}
			ComputeEstimatesPreview(isInitialEntry:true);
			butReferral.Enabled=false;
			butAddEstimate.Enabled=false;
			butAddAdjust.Enabled=false;
			butAddExistAdj.Enabled=false;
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
			if((isSigned || isTextChanged) && !ProcedureNotesApi.IsSigner(_Userod.UserNum)) {
				MessageBox.Show(this,ProcedureNotesApi.GetTextOtherSigner());
				return;
			}
			if(_signatureChanged && !isSigned && !isTextChanged && !_procedureOld.Signature.IsNullOrEmpty()) {
				MsgBox.Show(this,"A signature is removed only with a change of the note. Change the note's text, or close the window and open it again to keep the signature.");
				return;
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA") && GetCanadaLabFees()!=_canadaLabFeesAtLoad) {
				MsgBox.Show(this,"Lab fees cannot be saved through the OpenPMS API yet. Put them back to save the procedure.");
				return;
			}
			_procedure.Note=textNotes.Text;
			ProcedureSave procedureSave=new ProcedureSave(_procedure,_procedureOld) {
				IsFeeTyped=_isTpFeeTyped,
				IsQuickAdd=_isQuickAdd,
				IsSignatureClearedConfirmed=_hasUserChanged,//butSave_Click asked
				Signature=isSigned ? ProcedureNotesApi.ToSignature(signatureBoxWrapper) : null,
				TreatPlanNums=ListTreatPlanNums,
			};
			foreach(KeyValuePair<string,string> keyValuePair in _procedurePrompts.Answers) {
				procedureSave.Answers[keyValuePair.Key]=keyValuePair.Value;
			}
			//A Topaz pad's or a digital signature is encrypted on this computer, with the key of the note once it is stored.
			bool isSignedAfter=isSigned && procedureSave.Signature==null;
			if(isTextChanged || procedureSave.Signature!=null) {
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
			if(isSignedAfter) {
				SignAfterSave();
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

		///<summary>Signs the note just saved with the signature this computer encrypts. The procedure is saved whatever happens here; the user is told when the note is
		///not signed.</summary>
		private void SignAfterSave() {
			string reason;
			try {
				bool isTopaz=signatureBoxWrapper.GetSigIsTopaz();
				List<ProcNoteSignResult> listResults=ProcedureNotesApi.SignAsStored(new List<long> { _procedure.ProcNum },
					keyText => (signatureBoxWrapper.GetSignature(keyText),isTopaz));
				if(listResults[0].IsSigned) {
					return;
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
		}

		///<summary>The window closes without a save: nothing is written, but the mark that a provider saw the procedure.</summary>
		private void ClosedRouted() {
			if(DialogResult!=DialogResult.OK && !IsUnsaved && Userods.IsUserCpoe(_Userod) && !_procedureOld.IsCpoe) {
				try {
					ProcedureSaves.MarkCpoeInBackground(_procedure.ProcNum);
				}
				catch(ApiException ex) {//no session: never stops the window
					ApiLog.Write("MA-ROUTE-PROC: a procedure was not marked as CPOE: "+ex.ToLogLine());
				}
			}
		}
	}
}

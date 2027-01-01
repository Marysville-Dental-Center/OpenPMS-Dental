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
		///<summary>The account's quick charge of several codes: instead of saving, Save gives what it would send, and what is left to do on this computer once that is stored. A
		///window that a signature of this computer or another signer goes with saves by itself.</summary>
		public Action<ProcedureSave,Action> ActionCollect;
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
		///the start. Here it is stored when the first of them is used: as a planned draft until Save, and Cancel takes it back with what was added. False when it was refused, which
		///the user has been told.</summary>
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
			_eTagShown="";
			List<OpenPmsDentalBusiness.ClaimProc> listClaimProcsPreview=_listClaimProcs;
			_listClaimProcs=ReadClaimProcs();
			foreach(OpenPmsDentalBusiness.ClaimProc claimProc in _listClaimProcs) {//Do Not Bill to Ins, as it was clicked, goes with the Save
				claimProc.NoBillIns=listClaimProcsPreview.Find(x => x.InsSubNum==claimProc.InsSubNum && x.PlanNum==claimProc.PlanNum)?.NoBillIns??claimProc.NoBillIns;
			}
			ComputeEstimatesPreview(isInitialEntry:false);
			Reads_Stored();
			return true;
		}

		///<summary>Cancel after Routed_TryStoreFirst: as the program's Cancel of a new procedure, it goes with its estimates and the adjustments made on it, without a permission or a
		///line in the Audit Trail, and one that was there before is of no procedure again. One with a referral, a prescription or the like stays, as in the program.</summary>
		private void CancelStoredFirst() {
			if(!ProceduresQuestionL.TrySave(this,() => {
				ProceduresArea.IsRouted();//throws when the API cannot be used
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
				null,IsClaimsAreaServedNow() ? null : _lookupFees);//served, the API has the fees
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

		#region What nobody changed
		///<summary>What the window would save if nobody touched it: it tidies some values of old or converted data by itself (a surface of a code that takes none). Null for a new procedure.</summary>
		private Procedure _procedureUntouched;
		private string _toothUntouched="";

		///<summary>At the end of the filling. What cannot be worked out for old data must not keep the window shut: then nothing counts as untouched, and all is saved as the window has it.</summary>
		private void NoteUntouched() {
			_procedureUntouched=null;
			if(IsNew || IsUnsaved || _isQuickAdd) {
				return;
			}
			try {
				_procedureUntouched=MakeUntouched();
				_toothUntouched=GetToothText();
			}
			catch(Exception ex) {
				_procedureUntouched=null;
				ApiLog.Write("Edit Procedure: what procedure "+_procedure.ProcNum+" is without a change could not be worked out: "+ex.GetType().Name);
			}
		}

		private Procedure MakeUntouched() {
			Procedure procedure=_procedure.Copy();
			SyncFieldsFirst(procedure);
			SyncDatesAndFee(procedure);
			SyncFieldsLast(procedure);
			if(_procedureCode.TreatArea.In(TreatmentArea.Tooth,TreatmentArea.Surf) && !Tooth.IsValidEntry(textTooth.Text)) {
				return procedure;//a tooth that is none is no number to translate (Tooth.Parse): it stays as it is stored, and so do the surfaces
			}
			if(!Procedures.SetAndValidateToothData(_procedureCode,procedure,textTooth.Text,textSurfaces.Text,listBoxTeeth.SelectedIndices.Cast<int>().ToList(),
				listBoxTeeth2.SelectedIndices.Cast<int>().ToList(),_listPriTeeths,nameof(FormProcEdit),toothRangeKept:Tooth.IsToothList(_procedureOld.ToothRange) ? null : _procedureOld.ToothRange))
			{
				procedure.ToothRange="";//no tooth is chosen
			}
			return procedure;
		}

		private string GetToothText() {
			return string.Join("|",textTooth.Text,textSurfaces.Text,GetToothSelection(),_procedure.Surf);
		}

		///<summary>What the API locks, or takes only with a permission for it: a procedure on a claim or a preauthorization, and completed and existing work. What nobody changed there stays as it is stored.</summary>
		private bool IsStoredKept() {
			return ProceduresArea.IsOn() && _procedureUntouched!=null && (_procedureOld.ProcStatus.In(ProcStat.C,ProcStat.EC,ProcStat.EO) || Procedures.IsAttachedToClaim(_procedure,_listClaimProcs));
		}

		private static bool CanUse(Control control) {
			return control.Enabled && !(control is TextBoxBase textBoxBase && textBoxBase.ReadOnly);
		}

		///<summary>Whether the user can enter what the code needs. On a claim or a preauthorization these boxes are off (SetControlsAttachedToClaim), and stay so after Edit Anyway; on completed work they are for
		///a user without the permission. The tooth's box speaks for the quadrant, sextant, arch and range as well, also where it isn't shown: they are turned off with it, but the lists of the teeth don't look
		///so (SetControlsDisabled).</summary>
		private bool IsToothBoxOn() {
			return CanUse(textTooth) && (_procedureCode.TreatArea!=TreatmentArea.Surf || CanUse(textSurfaces));
		}

		///<summary>Nobody changed the tooth, the surfaces or the code, and nobody can here: they need not be right, as nobody could answer the question for a missing tooth or quadrant. So too for a planned
		///procedure on a preauthorization that is set complete. Where the boxes are on, the window asks as ever.</summary>
		private bool IsToothKept() {
			return IsStoredKept() && _procedure.CodeNum==_procedureOld.CodeNum && GetToothText()==_toothUntouched && !IsToothBoxOn();
		}

		///<summary>The fee as it is stored while nobody changed it: the box shows two decimals of it, and that is no change.</summary>
		private double GetFeeForCheck() {
			double procFee=PIn.Double(textProcFee.Text);
			return IsStoredKept() && procFee==_procedureUntouched.ProcFee ? _procedureOld.ProcFee : procFee;
		}
		#endregion What nobody changed

		///<summary>SaveAndClose from the last of the window's own checks on, once _procedure holds everything the window shows: one call, then what the program does
		///on this computer. isRetried: the API found a newer note than the window did, and the merge window has been shown for it.</summary>
		private void SaveRouted(bool isRetried=false) {
			bool isSigned=_signatureChanged && !signatureBoxWrapper.SigIsBlank;
			bool isTextChanged=ProcNoteMerges.IsNoteTextChanged(_procedureOld.Note,textNotes.Text);
			if((isSigned || isTextChanged) && !ProcedureNotesApi.IsSigner(_Userod.UserNum,_apiSigners.Get())) {
				MessageBox.Show(this,ProcedureNotesApi.GetTextOtherSigner());
				return;
			}
			bool isSignatureRemoved=_signatureChanged && !isSigned && !isTextChanged && IsNoteSignedAtLoad();
			bool isLabFeesChanged=CultureInfo.CurrentCulture.Name.EndsWith("CA") && !_procedureCode.IsCanadianLab && GetCanadaLabFees()!=_canadaLabFeesAtLoad;
			List<Procedure> listProceduresLab=!isLabFeesChanged || IsUnsaved ? new List<Procedure>() : ReadLabFees();
			double labFee1=PIn.Double(textCanadaLabFee1.Text);
			double labFee2=PIn.Double(textCanadaLabFee2.Text);
			if(isLabFeesChanged && LabFeesApi.IsAdding(listProceduresLab,labFee1,labFee2) && Procedures.IsAttachedToClaim(_procedure,_listClaimProcs)) {
				MsgBox.Show(this,"Cannot attach a lab fee to a procedure already on a claim.");
				return;
			}
			_procedure.Note=textNotes.Text;
			if(IsStoredKept()) {
				ProcedureSaves.KeepStored(_procedure,_procedureOld,_procedureUntouched);
			}
			ProcedureSave procedureSave=new ProcedureSave(_procedure,_procedureOld) {
				ETagShown=_eTagShown,
				IsFeeTyped=_isTpFeeTyped,
				IsQuickAdd=_isQuickAdd,
				IsSignatureClearedConfirmed=_hasUserChanged,//butSave_Click asked
				Signature=isSigned ? ProcedureNotesApi.ToSignature(signatureBoxWrapper) : isSignatureRemoved ? ProcedureNotesApi.MakeEmptied() : null,
				TreatPlanNums=ListTreatPlanNums,
				NoBillIns=_isNoBillInsClicked ? _procedure.NoBillIns : (bool?)null,
				Signer=_apiSigners.Get(),
				Source=IsUnsaved ? SourceEntry : null,
				SalesTaxProcNums=IsUnsaved ? ListProcNumsTaxed : null,
				LabFees=isLabFeesChanged ? new List<decimal> { (decimal)labFee1,(decimal)labFee2 } : null,
			};
			if(IsUnsaved && IsSecondSalesTaxConfirmed) {
				procedureSave.Answers["sales_tax_exists"]=ProcedureCalls.Yes;
			}
			foreach(KeyValuePair<string,string> keyValuePair in _procedurePrompts.Answers) {
				procedureSave.Answers[keyValuePair.Key]=keyValuePair.Value;
			}
			//A Topaz pad's or a digital signature is encrypted on this computer: a new procedure's with the key its note will have, and it goes with the save.
			bool isDeviceSigned=isSigned && procedureSave.Signature==null;
			if(isDeviceSigned && IsUnsaved) {
				procedureSave.SignatureMade=TryMakeSignature();
				if(procedureSave.SignatureMade==null) {
					return;//the window stays open
				}
			}
			//Any other note is signed once it is stored.
			bool isSignedAfter=isDeviceSigned && !IsUnsaved;
			//A locked note is not signed any more: then the lock goes with the signature.
			bool isLockedAfter=isSignedAfter && _procedure.IsLocked && !_procedureOld.IsLocked;
			if(isLockedAfter) {
				_procedure.IsLocked=false;
			}
			if(isTextChanged || procedureSave.Signature!=null || procedureSave.SignatureMade!=null) {//an emptied box is sent with the text as it is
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
			bool isSurf=_procedureCode.TreatArea==TreatmentArea.Surf;
			Procedure procedure=_procedure;
			if(isSurf) {//LINGUAL-V: the API keeps the mark; it is sent when it changes
				bool isLingualClassV=(procedure.Surf??"").Contains("L") && Tooth.HasLingualClassV(textSurfaces.Text);
				bool isMarked=IsMarkedLingualClassV();
				procedureSave.IsLingualClassV=isLingualClassV==isMarked || (IsStoredKept() && GetToothText()==_toothUntouched) ? (bool?)null : isLingualClassV;
			}
			void AfterStored() {
				if(_isNoBillInsClicked && AutomationDoNotBillIns.DoesFire(_isNoBillInsAtLoad,procedure.NoBillIns)) {
					AutomationL.Trigger(EnumAutomationTrigger.DoNotBillInsuranceCheck,null,procedure.PatNum,triggerObj:procedure);
				}
			}
			if(ActionCollect!=null && IsUnsaved) {
				ApiSigners apiSigners=_apiSigners.HandOver();//this window closes before the procedure is stored
				procedureSave.Signers=apiSigners;
				Action actionDictationSaved=_dictationNoteBox?.SavedLater(_procedure.Note);
				ActionCollect(procedureSave,() => {
					apiSigners.LogWaiting(procedure.ProcNum);
					AfterStored();
					actionDictationSaved?.Invoke();
				});
				DialogResult=DialogResult.OK;
				return;
			}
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
				_isNoteMergeRefused=true;
				bool isResolved;
				try {
					isResolved=NoteMerge_TryResolve();
				}
				finally {
					_isNoteMergeRefused=false;
				}
				if(isResolved) {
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
			if(isSignedAfter && SignAfterSave(isSameSave:isTextChanged,isLocked:isLockedAfter)) {
				_procedure.IsLocked|=isLockedAfter;
			}
			AfterStored();
			if(procStatOld!=ProcStat.C && _procedure.ProcStatus==ProcStat.C && !_isQuickAdd) {
				AutomationL.Trigger(EnumAutomationTrigger.ProcedureComplete,new List<string> { ProcedureCodes.GetStringProcCode(_procedure.CodeNum) },_procedure.PatNum);
			}
			_dictationNoteBox?.Saved(_procedure.Note);
			DialogResult=DialogResult.OK;
		}

		///<summary>The pad's or digital signature of a procedure that is stored once this window is closed, made with the key its note will have. Null, after a message, when the
		///pad's software is gone.</summary>
		private ProcNoteSignatureMade TryMakeSignature() {
			string keyText=ProcedureNotesApi.GetKeyTextToStore(textNotes.Text,_Userod.UserNum);
			try {
				string signature=_signatureRead!=null && _keyDataSignatureRead==keyText ? _signatureRead : signatureBoxWrapper.GetSignature(keyText);
				return new ProcNoteSignatureMade(keyText,signature,signatureBoxWrapper.GetSigIsTopaz());
			}
			catch(Helper32Exception ex) {
				MessageBox.Show(this,ex.Message);
				return null;
			}
		}

		///<summary>Signs the note with the signature this computer encrypts, and locks the procedure with it. isSameSave: the note was saved a moment ago, and its row takes the
		///signature. The procedure is saved whatever happens here; the user is told when the note is not signed, and it is false then: it is not locked either.</summary>
		private bool SignAfterSave(bool isSameSave,bool isLocked) {
			string reason;
			try {
				bool isTopaz=signatureBoxWrapper.GetSigIsTopaz();
				List<ProcNoteSignResult> listResults=ProcedureNotesApi.SignAsStored(new List<long> { _procedure.ProcNum },
					keyText => (signatureBoxWrapper.GetSignature(keyText),isTopaz),apiSigner:_apiSigners.Get(),isSameSave:isSameSave,isLocked:isLocked);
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
			MessageBox.Show(this,Lan.g(this,isLocked ? "The procedure was saved, but its note was not signed, and it was not locked." : "The procedure was saved, but its note was not signed.")
				+"\r\n"+reason);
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

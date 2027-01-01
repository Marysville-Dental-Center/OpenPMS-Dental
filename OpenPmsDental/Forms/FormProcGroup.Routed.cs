// MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.10 and 4.4): the Group Note window with the procedures area saved through the OpenPMS API: a new group note is
// stored by its Save, not before its window opens; Save and Lock are one call that writes the links, seals the signature drawn, alerts and logs; Delete and
// Invalidate are one call. A refused save leaves the window open as it was.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	public partial class FormProcGroup {
		///<summary>The user's choice in the last merge window, sent with the save, and my text, which Keep Theirs left.</summary>
		private ProcNoteMergeSent _procNoteMergeSent;
		private string _noteMineLeft;
		///<summary>The newest note row when the window opened, 0 for none.</summary>
		private long _procNoteNumAtLoad;

		///<summary>Who signs in each box instead of the signed-in user, after its Change User.</summary>
		private readonly ApiSigners _apiSigners;

		///<summary>The group note was stored, and the window stayed open for its second signature: closed now, it was saved all the same.</summary>
		private bool _isStoredStillOpen;

		private bool IsUnsaved => ProcedureGroup.ProcNum==ProcedureSaves.PROCNUM_UNSAVED;

		private void SetMergeSent(ProcNote procNoteNow,ProcNoteMergeChoice procNoteMergeChoice,string noteMine) {
			_procNoteMergeSent=new ProcNoteMergeSent(_procNoteNumAtLoad,procNoteNow.ProcNoteNum,procNoteMergeChoice);
			_noteMineLeft=noteMine;
		}

		///<summary>SaveAndClose, once ProcedureGroup has the window's text, date and provider. isRetried: the API found a newer note than the window did, and the merge
		///window has been shown for it.</summary>
		private void SaveRouted(bool isRetried=false) {
			bool isSigned=_hasSigChanged && !signatureBoxWrapper.SigIsBlank;
			bool isSigned2=_hasSig2Changed && !signatureBoxWrapper2.SigIsBlank;
			bool isTextChanged=ProcNoteMerges.IsNoteTextChanged(_procedureGroupOld.Note,textNotes.Text);
			if(((isSigned || isTextChanged) && !ProcedureNotesApi.IsSigner(_userod.UserNum,_apiSigners.Get()))
				|| (isSigned2 && !ProcedureNotesApi.IsSigner(_userod2.UserNum,_apiSigners.Get(2))))
			{
				MessageBox.Show(this,ProcedureNotesApi.GetTextOtherSigner());
				return;
			}
			ProcNoteSignature procNoteSignature=isSigned ? ProcedureNotesApi.ToSignature(signatureBoxWrapper) : null;
			ProcNoteSignature procNoteSignature2=isSigned2 ? ProcedureNotesApi.ToSignature(signatureBoxWrapper2) : null;
			//A Topaz pad's or a digital signature is encrypted on this computer, with the key of the note and its links once they are stored.
			bool isSignedAfter=isSigned && procNoteSignature==null;
			bool isSignedAfter2=isSigned2 && procNoteSignature2==null;
			//Signed again as it is: the API signs no note that is signed, so the save takes the old signature away, and tells who made it.
			if(isSignedAfter && !isTextChanged && !_procedureGroupOld.Signature.IsNullOrEmpty()) {
				procNoteSignature=ProcedureNotesApi.MakeEmptied();
			}
			if(isSignedAfter2 && !isTextChanged && !_procedureGroupOld.Signature2.IsNullOrEmpty()) {
				procNoteSignature2=ProcedureNotesApi.MakeEmptied();
			}
			//A locked note is not signed any more: then the lock comes last.
			bool isLockedAfter=(isSignedAfter || isSignedAfter2) && ProcedureGroup.IsLocked && !_procedureGroupOld.IsLocked;
			if(isLockedAfter) {
				ProcedureGroup.IsLocked=false;
			}
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				if(IsUnsaved) {
					GroupNotesApi.Create(ProcedureGroup,ListProcedures.Select(x => x.ProcNum).Distinct().ToList(),
						ListProceduresOld.Where(x => !string.IsNullOrWhiteSpace(x.Note)).Select(x => x.ProcNum).Distinct().ToList(),//their notes are in it (GroupNoteL.Insert)
						ProcedureGroup.IsLocked,procNoteSignature,procNoteSignature2,_apiSigners.Get(),_apiSigners.Get(2),ListProceduresOld.Select(x => x.ProcNum).Distinct().ToList(),
						ClaimsApiQuestionL.Ask);
				}
				else {
					GroupNotesApi.Save(ProcedureGroup,GetGroupNoteSave(isTextChanged,isSigned,isSigned2,procNoteSignature,procNoteSignature2),
						ProceduresQuestionL.For(Patients.GetPat(ProcedureGroup.PatNum),x => ProcedureGroup));
				}
			}
			catch(ApiException ex) when((ex.Question?.Code??(ex.InnerException as ApiException)?.Question?.Code)==ProcedureCalls.CodeNoteMerge && !isRetried) {
				if(TryResolveNoteMerge()) {
					ProcedureGroup.Note=textNotes.Text;
					ProcedureGroup.IsLocked|=isLockedAfter;
					SaveRouted(isRetried:true);
				}
				return;
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;//the window stays open with everything typed
			}
			_apiSigners.LogWaiting(ProcedureGroup.ProcNum);
			//The row of the note saved a moment ago takes the signatures; else, and for the second signature after the first, a new one, as the program writes it.
			bool isNoteStored=isTextChanged || procNoteSignature!=null || procNoteSignature2!=null;
			string reasonNotSigned=isSignedAfter ? SignAfterSave(signatureBoxWrapper,1,isNoteStored) : "";
			bool isSignedNow=reasonNotSigned=="";
			if(!isSignedNow) {
				MessageBox.Show(this,Lan.g(this,"The group note was saved, but not signed.")+"\r\n"+reasonNotSigned);
			}
			if(isSignedAfter2) {
				string reasonNotSigned2=SignAfterSave(signatureBoxWrapper2,2,isNoteStored || isSignedAfter);
				if(reasonNotSigned2!="") {
					StayForSecondSignature(reasonNotSigned2,isLockedAfter);
					return;
				}
			}
			if(isLockedAfter && isSignedNow) {
				LockAfterSave();
			}
			DictationNote?.Saved(ProcedureGroup.Note);
			DialogResult=DialogResult.OK;
			IsOpen=false;
		}

		///<summary>Only what the user changed: a changed text, date or set of procedures clears the signatures.</summary>
		private GroupNoteSave GetGroupNoteSave(bool isTextChanged,bool isSigned,bool isSigned2,ProcNoteSignature procNoteSignature,ProcNoteSignature procNoteSignature2) {
			GroupNoteSave groupNoteSave=new GroupNoteSave {
				IsLocked=ProcedureGroup.IsLocked && !_procedureGroupOld.IsLocked,
				IsSignatureClearedConfirmed=true,//butSave_Click asked about each
				Signature=_hasSigChanged && !isSigned ? new ProcNoteSignature() : procNoteSignature,
				Signature2=_hasSig2Changed && !isSigned2 ? new ProcNoteSignature() : procNoteSignature2,
				ProcNoteNumSeen=_procNoteNumAtLoad,
				ProcedureGroupOld=_procedureGroupOld,
				Signer=_apiSigners.Get(),
				Signer2=_apiSigners.Get(2),
			};
			//The text goes with a signature, so that a newer note is seen; not from who may only sign as the second one, whose request with a text is refused.
			if(!textNotes.ReadOnly && (isTextChanged || procNoteSignature!=null || procNoteSignature2!=null)) {
				groupNoteSave.Note=textNotes.Text;
			}
			if(_canEditStructure) {
				if(GetProceduresAdded().Count>0 || GetProceduresRemoved().Count>0) {
					groupNoteSave.ProcNums=ListProcedures.Select(x => x.ProcNum).Where(x => x!=0 && x!=ProcedureGroup.ProcNum).Distinct().ToList();
				}
				if(ProcedureGroup.ProcDate.Date!=_procedureGroupOld.ProcDate.Date) {
					groupNoteSave.ProcDate=ProcedureGroup.ProcDate;
				}
				if(ProcedureGroup.ProvNum!=_procedureGroupOld.ProvNum) {
					groupNoteSave.ProvNum=ProcedureGroup.ProvNum;
				}
			}
			if(_procNoteMergeSent==null) {
				return groupNoteSave;
			}
			if(_procNoteMergeSent.MergeChoice!=ProcNoteMergeChoice.KeepTheirs) {
				groupNoteSave.ProcNoteMergeSent=groupNoteSave.Note==null ? null : _procNoteMergeSent;
			}
			else if(groupNoteSave.Note==null) {
				groupNoteSave.Note=_noteMineLeft;//not saved: the API logs that it was left
				groupNoteSave.ProcNoteMergeSent=_procNoteMergeSent;
			}
			else {
				groupNoteSave.ProcNoteNumSeen=_procNoteMergeSent.ProcNoteNumMerged;//written on top of theirs
			}
			return groupNoteSave;
		}

		///<summary>Lock, once the signatures this computer encrypts are on the note.</summary>
		private void LockAfterSave() {
			try {
				GroupNotesApi.Save(ProcedureGroup,new GroupNoteSave { IsLocked=true },null);
			}
			catch(ApiException ex) {
				MessageBox.Show(this,Lan.g(this,"The group note was saved and signed, but not locked.")+"\r\n"+ProcedureCalls.GetUserText(ex));
			}
		}

		///<summary>The group note is stored, and its second signature is not (when both are made again in one save, the first by somebody else, the API takes the first alone):
		///the window stays open on the note as it is stored, with the second box free to sign.</summary>
		private void StayForSecondSignature(string reason,bool isLockLeft) {
			_isStartingUp=true;
			signatureBoxWrapper.ClearSignature();//an emptied box puts its own user on the note, so before the stored one is taken over
			signatureBoxWrapper2.ClearSignature();
			GroupNoteData groupNoteData=ProcedureReads.IsOn() ? GroupNoteData.ReadNow(ProcedureGroup.ProcNum,ProcedureGroup.PatNum) : null;
			Procedure procedureStored=groupNoteData?.ProcedureGroup??Procedures.GetOneProc(ProcedureGroup.ProcNum,true);
			_procNoteNewestAtLoad=groupNoteData==null ? ProcNotes.GetNewestForProc(ProcedureGroup.ProcNum) : groupNoteData.NoteNewest;
			_procNoteNumAtLoad=_procNoteNewestAtLoad?.ProcNoteNum??0;
			ProcNotes.CopySecondSignatureTo(_procNoteNewestAtLoad,procedureStored);
			ProcNotes.CopySecondSignatureTo(_procNoteNewestAtLoad,ProcedureGroup);
			ProcedureGroup.Note=procedureStored.Note;
			ProcedureGroup.UserNum=procedureStored.UserNum;
			ProcedureGroup.Signature=procedureStored.Signature;
			ProcedureGroup.SigIsTopaz=procedureStored.SigIsTopaz;
			ProcedureGroup.DateEntryC=procedureStored.DateEntryC;
			_procedureGroupOld=procedureStored;
			ListProceduresOld=ListProcedures.Select(x => x.Copy()).ToList();
			_procNoteMergeSent=null;
			_noteMineLeft=null;
			_isStoredStillOpen=true;
			textNotes.Text=ProcedureGroup.Note;
			_textNotesLast=textNotes.Text;
			FillStoredSignatures();
			textUser.Text=Userods.GetName(ProcedureGroup.UserNum);
			textUser2.Text=ProcedureGroup.UserNum2==0 ? "" : Userods.GetName(ProcedureGroup.UserNum2);
			_hasSigChanged=false;
			_hasSig2Changed=false;
			_hasUserChanged=false;
			_hasUser2Changed=false;
			_isStartingUp=false;
			LockForSignedNote();
			DictationNote?.Saved(ProcedureGroup.Note);
			string text=signatureBoxWrapper.SigIsBlank ? Lan.g(this,"The group note is saved. The second signature is not.")
				: Lan.g(this,"The group note and its first signature are saved. The second signature is not.");
			if(isLockLeft) {
				text+=" "+Lan.g(this,"The group note is not locked.");
			}
			MessageBox.Show(this,text+"\r\n"+Lan.g(this,"Sign the second box again, then save.")+"\r\n\r\n"+reason);
		}

		///<summary>Signs the group note just saved with the signature this computer encrypts. The note is saved whatever happens here. Returns "" when it is signed, else why
		///not.</summary>
		private string SignAfterSave(OpenPmsDental.UI.SignatureBoxWrapper signatureBox,int box,bool isSameSave) {
			try {
				bool isTopaz=signatureBox.GetSigIsTopaz();
				List<ProcNoteSignResult> listResults=ProcedureNotesApi.SignAsStored(new List<long> { ProcedureGroup.ProcNum },
					keyText => (signatureBox.GetSignature(keyText),isTopaz),box,_apiSigners.Get(box),isSameSave);
				return listResults[0].IsSigned ? "" : listResults[0].Reason;
			}
			catch(ApiException ex) {
				return ProcedureCalls.GetUserText(ex);
			}
			catch(Helper32Exception ex) {
				return ex.Message;
			}
		}

		///<summary>Delete, or Invalidate of a locked one. False when it was refused.</summary>
		private bool DeleteRouted(bool isInvalidating) {
			if(IsUnsaved) {
				return true;//nothing is stored
			}
			try {
				ProceduresArea.IsRouted();
				GroupNotesApi.Delete(ProcedureGroup.ProcNum,isInvalidating);
				return true;
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return false;
			}
		}
	}
}

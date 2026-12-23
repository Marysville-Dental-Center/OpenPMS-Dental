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
			if(((isSigned || isTextChanged) && !ProcedureNotesApi.IsSigner(_userod.UserNum)) || (isSigned2 && !ProcedureNotesApi.IsSigner(_userod2.UserNum))) {
				MessageBox.Show(this,ProcedureNotesApi.GetTextOtherSigner());
				return;
			}
			ProcNoteSignature procNoteSignature=isSigned ? ProcedureNotesApi.ToSignature(signatureBoxWrapper) : null;
			ProcNoteSignature procNoteSignature2=isSigned2 ? ProcedureNotesApi.ToSignature(signatureBoxWrapper2) : null;
			//A Topaz pad's or a digital signature is encrypted on this computer, with the key of the note and its links once they are stored. So is a new note's second one.
			bool isSignedAfter=isSigned && procNoteSignature==null;
			bool isSignedAfter2=isSigned2 && (procNoteSignature2==null || IsUnsaved);
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				if(IsUnsaved) {
					GroupNotesApi.Create(ProcedureGroup,ListProcedures.Select(x => x.ProcNum).Distinct().ToList(),ProcedureGroup.IsLocked && !isSignedAfter && !isSignedAfter2,
						procNoteSignature);
				}
				else {
					GroupNotesApi.Save(ProcedureGroup,GetGroupNoteSave(isTextChanged,isSigned,isSigned2,procNoteSignature,procNoteSignature2),
						ProceduresQuestionL.For(_patient,x => ProcedureGroup));
				}
			}
			catch(ApiException ex) when((ex.Question?.Code??(ex.InnerException as ApiException)?.Question?.Code)==ProcedureCalls.CodeNoteMerge && !isRetried) {
				if(TryResolveNoteMerge()) {
					ProcedureGroup.Note=textNotes.Text;
					SaveRouted(isRetried:true);
				}
				return;
			}
			catch(ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;//the window stays open with everything typed
			}
			if(isSignedAfter) {
				SignAfterSave(signatureBoxWrapper,1);
			}
			if(isSignedAfter2) {
				SignAfterSave(signatureBoxWrapper2,2);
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
			};
			if(isTextChanged || procNoteSignature!=null || procNoteSignature2!=null) {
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

		///<summary>Signs the group note just saved with the signature this computer encrypts. The note is saved whatever happens here; the user is told when it is not
		///signed.</summary>
		private void SignAfterSave(OpenPmsDental.UI.SignatureBoxWrapper signatureBox,int box) {
			string reason;
			try {
				bool isTopaz=signatureBox.GetSigIsTopaz();
				List<ProcNoteSignResult> listResults=ProcedureNotesApi.SignAsStored(new List<long> { ProcedureGroup.ProcNum },
					keyText => (signatureBox.GetSignature(keyText),isTopaz),box);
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
			MessageBox.Show(this,Lan.g(this,"The group note was saved, but not signed.")+"\r\n"+reason);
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

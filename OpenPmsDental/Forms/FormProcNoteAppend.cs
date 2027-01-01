using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Speech;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormProcNoteAppend:FormODBase {
		///<summary>READS-CLINICAL: the links of a group note, by the procedures' numbers, when the caller has them. Null: they are read for the signature.</summary>
		public List<ProcGroupItem> ListProcGroupItems;
		public Procedure ProcedureCur;
		///<summary>SCRIBE-1c: the appended note with its Dictate button; null before the load.</summary>
		public DictationNoteBox DictationNote { get; private set; }
		///<summary>The main window's dictation; a test gives its own.</summary>
		public Func<DictationHost> FuncDictationHost=DictationHost.Find;

		public FormProcNoteAppend() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormProcNoteAppend_Load(object sender,EventArgs e) {
			signatureBoxWrapper.SetAllowDigitalSig(true);
			textUser.Text=Security.CurUser.UserName;
			textNotes.Text=ProcedureCur.Note;
			textAppended.FuncGetAutoNoteProcedures=() => AutoNoteProcedures.GetProceduresForNote(ProcedureCur.ProcNum);//AUTONOTE-PROCS
			if(!Userods.CanUserSignNote()) {
				signatureBoxWrapper.Enabled=false;
				labelPermAlert.Visible=true;
			}
			//there is no signature to display when this form is opened.
			//signatureBoxWrapper.FillSignature(false,"","");
			signatureBoxWrapper.BringToFront();
			//signatureBoxWrapper.ClearSignature();
			DictationNote=new DictationNoteBox(this,textAppended,butDictate,
				() => new DictationTarget(DictationPlaceKind.AppendNote,ProcedureCur.PatNum,ProcedureCur.ProcNum,ProcedureCur.AptNum),FuncDictationHost());
		}

		private void buttonUseAutoNote_Click(object sender,EventArgs e) {
			FrmAutoNoteCompose frmAutoNoteCompose=new FrmAutoNoteCompose();
			frmAutoNoteCompose.ListProceduresNote=AutoNoteProcedures.GetProceduresForNote(ProcedureCur.ProcNum);//AUTONOTE-PROCS
			frmAutoNoteCompose.ShowDialog();
			if(frmAutoNoteCompose.IsDialogOK) {
				textAppended.AppendText(frmAutoNoteCompose.StrCompletedNote);
			}
		}

		private string GetSignatureKey() {
			//ProcCur.Note was already assembled as it will appear in proc edit window.  We want to key on that.
			//Procs and proc groups are keyed differently
			string keyData;
			if(ProcedureCodes.GetStringProcCode(ProcedureCur.CodeNum)==ProcedureCodes.GroupProcCode) {
				keyData=ProcedureCur.ProcDate.ToShortDateString();
				keyData+=ProcedureCur.DateEntryC.ToShortDateString();
				keyData+=ProcedureCur.UserNum.ToString();//Security.CurUser.UserName;
				keyData+=ProcedureCur.Note;
				List<ProcGroupItem> listProcGroupItems=ListProcGroupItems??ProcGroupItems.GetForGroup(ProcedureCur.ProcNum);//Orders the list to ensure same key in all cases.
				for(int i=0;i<listProcGroupItems.Count;i++) {
					keyData+=listProcGroupItems[i].ProcGroupItemNum.ToString();
				}
			}
			else {//regular proc
				keyData=ProcedureCur.Note+ProcedureCur.UserNum.ToString();
			}
			//using MsgBoxCopyPaste msgb=new MsgBoxCopyPaste(keyData);
			//msgb.ShowDialog();
			keyData=keyData.Replace("\r\n","\n");//We need all newlines to be the same, a mix of \r\n and \n can invalidate the procedure signature.
			return keyData;
		}

		private void SaveSignature() {
			//This is not a good pattern to copy, because it's simpler than usual.  Try FormCommItem.
			string keyData=GetSignatureKey();
			ProcedureCur.Signature=signatureBoxWrapper.GetSignature(keyData);
			ProcedureCur.SigIsTopaz=signatureBoxWrapper.GetSigIsTopaz();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(DictationNote?.CanSave()==false) {
				return;//SCRIBE-1c: its dictation is still recorded, or its text is not in the note yet; the Dictation window says so
			}
			//A signature signs the note's text, so adding to it takes the signature away: another user's only after the same question as for a note typed in its row.
			if(ProcNoteEditing.GetOtherSignersCleared(ProcedureCur,Security.CurUser.UserNum).Count>0 && !MsgBox.Show(this,MsgBoxButtons.OKCancel,
				"Saving this note removes another user's signature from it. Continue?"))
			{
				return;
			}
			//Before anything of the note is changed or written: a Topaz signature the 32-bit helper lost would stop the save at GetSignature below,
			//after the alert was written (S3a-14f). The window stays open, so the user can clear the box and sign again.
			if(signatureBoxWrapper.GetSigChanged() && signatureBoxWrapper.GetSigIsTopaz()) {
				try {
					signatureBoxWrapper.CheckTopazSignatureReachable();
				}
				catch(Helper32Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
			}
			if(ProceduresArea.IsOn()) {
				SaveRouted();
				return;
			}
			Procedure procedure=ProcedureCur.Copy();
			ProcedureCur.UserNum=Security.CurUser.UserNum;
			string noteBefore=textNotes.Text+"\r\n"
				+DateTime.Now.ToShortDateString()+" "+DateTime.Now.ToShortTimeString()+" "+Security.CurUser.UserName+":  ";
			ProcedureCur.Note=SignedTexts.Note(noteBefore+textAppended.Text);
			try {
				SaveSignature();
			}
			catch(Helper32Exception ex) {
				//S3a-14f: the Topaz signature the patient signed was lost with the 32-bit helper (it ended after the check above). The note is not
				//saved without it: the window stays open as it was, so the user can clear the box and sign again. Since S3a-14g the signature is
				//read before the alert below is written, so nothing is written.
				ProcedureCur.Note=procedure.Note;
				ProcedureCur.UserNum=procedure.UserNum;
				MessageBox.Show(ex.Message);
				return;
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error saving signature.")+"\r\n"+ex.Message);
				//and continue with the rest of this method
			}
			if((procedure.UserNum!=ProcedureCur.UserNum) && !procedure.Signature.IsNullOrEmpty()) {
				//Check if user is subcribed to the alertType.SignatureCleared and create an alert.
				if(AlertSubs.GetAllAlertTypesForUser(procedure.UserNum).Contains(AlertType.SignatureCleared)) {
					string procCode=ProcedureCodes.GetStringProcCode(procedure.CodeNum);
					string procedureType=Lans.g(this,"Procedure");
					if(ProcedureCodes.GetStringProcCode(ProcedureCur.CodeNum)==ProcedureCodes.GroupProcCode) {
						procedureType=Lans.g(this,"Group");
					}
					string alertDescription=Lans.g(this,"Locked")+" "+procedureType+" "+Lans.g(this,"Note Changed for PatNum:")+" "+procedure.PatNum+" "
					+Lans.g(this,"Date:")+" "+procedure.ProcDate.ToShortDateString()+" "
					+Lans.g(this,"Procedure Code:")+" "+procCode;
					AlertItems.Insert(new AlertItem {
						//Allow to alert to be deleted or marked as read.
						Actions=ActionType.MarkAsRead | ActionType.Delete,
						Description=alertDescription,
						Severity=SeverityType.Low,
						Type=AlertType.SignatureCleared,
						UserNum=procedure.UserNum,
						ClinicNum=procedure.ClinicNum,
					});
				}
			}
			Procedures.Update(ProcedureCur,procedure);
			DictationNote?.Saved(ProcedureCur.Note,noteBefore);//SCRIBE-1c: what was written; the words of the note before are not the dictation's
			DialogResult=DialogResult.OK;
		}

		///<summary>MA-ROUTE-PROC: the text added through the OpenPMS API, which writes the line with the time and the user above it, seals the signature and alerts
		///the signer whose signature went. The window stays open when it is refused.</summary>
		private void SaveRouted() {
			ProcNoteSignature procNoteSignature=ProcedureNotesApi.ToSignature(signatureBoxWrapper);
			//A Topaz pad's or a digital signature is encrypted on this computer, with the key of the note as it will be.
			bool isEncryptedHere=procNoteSignature==null && signatureBoxWrapper.GetSigChanged() && !signatureBoxWrapper.SigIsBlank;
			bool isTopaz=isEncryptedHere && signatureBoxWrapper.GetSigIsTopaz();
			string noteOld=ProcedureCur.Note;
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				Procedure procedureSaved=isEncryptedHere
					? ProcedureNotesApi.AppendSigned(this,ProcedureCur.ProcNum,textAppended.Text,keyText => (signatureBoxWrapper.GetSignature(keyText),isTopaz))
					: ProcedureNotesApi.Append(this,ProcedureCur.ProcNum,textAppended.Text,procNoteSignature);
				ProcedureCur.Note=procedureSaved.Note;
				ProcedureCur.UserNum=procedureSaved.UserNum;
				ProcedureCur.Signature=procedureSaved.Signature;
				ProcedureCur.SigIsTopaz=procedureSaved.SigIsTopaz;
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ProcedureCalls.GetUserText(ex));
				return;
			}
			catch(Helper32Exception ex) {//a Topaz signature that was lost with its helper: nothing is written, and the user can clear the box and sign again
				MessageBox.Show(this,ex.Message);
				return;
			}
			DictationNote?.Saved(ProcedureCur.Note,noteOld);
			DialogResult=DialogResult.OK;
		}

		private void FormProcNoteAppend_FormClosing(object sender,FormClosingEventArgs e) {
			if(DictationNote?.CanClose()==false) {
				e.Cancel=true;
				return;
			}
			signatureBoxWrapper?.SetTabletState(0);
		}

	}
}
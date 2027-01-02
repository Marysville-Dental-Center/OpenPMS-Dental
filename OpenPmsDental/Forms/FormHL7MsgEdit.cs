using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Hl7;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FormHL7MsgEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public HL7Msg HL7MsgCur;

		///<summary></summary>
		public FormHL7MsgEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<HL7Msg>(textNote,nameof(HL7Msg.Note));
			Lan.F(this);
		}

		private void FormHL7DefSegmentEdit_Load(object sender,EventArgs e) {
			if(!TaskSideWindows.TryRead(this,FillWindow)) {//a box that was never filled is no choice: nothing is saved of it
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			textHL7MsgNum.Text=HL7MsgCur.HL7MsgNum.ToString();
			textDateTStamp.Text=HL7MsgCur.DateTStamp.ToString();
			if(HL7MsgCur.PatNum>0) {
				textPatient.Text=Patients.GetLim(HL7MsgCur.PatNum).GetNameLF();
			}
			if(HL7MsgCur.AptNum>0) {
				textAptNum.Text=HL7MsgCur.AptNum.ToString();
			}
			textHL7Status.Text=Hl7InterfaceL.GetTextOfStatus(HL7MsgCur.HL7Status);
			textMsgTxt.Text=MessageTextShown.GetShown(HL7MsgCur.MsgText);//PII-MASK
			textNote.Text=HL7MsgCur.Note;
			butRetry.Text=HL7MsgCur.HL7Status==HL7MessageStatus.InFailed ? Lan.g(this,"Process Again") : Lan.g(this,"Send Again");
			butRetry.Visible=Hl7Calls.IsRetryOffered(HL7MsgCur.HL7Status);
		}

		///<summary>Has the OpenPMS API read a message that came in once more, or send one to the other program. The window then shows the message as it is now, with the reason when it failed again.</summary>
		private void butRetry_Click(object sender,EventArgs e) {
			string question=Hl7Calls.GetQuestionBeforeRetry(HL7MsgCur);
			if(question!="" && MessageBox.Show(this,question,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
				return;
			}
			if(textNote.Text!=(HL7MsgCur.Note??"") && !TrySaveNote()) {//what was typed goes first: the answer has a note of its own
				return;
			}
			bool isIncoming=HL7MsgCur.HL7Status==HL7MessageStatus.InFailed;
			bool isNewMessage=HL7MsgCur.HL7Status==HL7MessageStatus.OutSent;
			List<string> listLeftOut=new List<string>();
			HL7Msg hL7Msg=null;
			Cursor=Cursors.WaitCursor;
			try {
				hL7Msg=Hl7Calls.Retry(HL7MsgCur,out listLeftOut);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));//the reason is in its detail
				return;
			}
			finally {
				Cursor=Cursors.Default;
			}
			HL7MsgCur=hL7Msg;
			FillWindow();
			string text;
			if(isNewMessage) {
				text=Lan.g(this,"A new message waits and goes out with the next ones. It is the one shown now.");
			}
			else if(!isIncoming) {
				text=Lan.g(this,"The message waits and goes out with the next ones.");
			}
			else if(HL7MsgCur.HL7Status!=HL7MessageStatus.InProcessed) {
				text=Lan.g(this,"The message could not be taken. The reason is in its note.");
			}
			else if(listLeftOut.Count>0) {
				text=Lan.g(this,"The message was taken, but parts of it were left out. They are in its note.");
			}
			else {
				text=Lan.g(this,"The message was taken.");
			}
			MessageBox.Show(this,text);
		}

		private bool TrySaveNote() {
			if(_textLimits.IsTooLong()) {
				return false;
			}
			if(!SetupSaveL.TrySave(() => ChangedElsewhereL.Save(this,() => HL7Msgs.UpdateNote(HL7MsgCur,textNote.Text),entered:textNote.Text))) {
				return false;
			}
			HL7MsgCur.Note=textNote.Text;
			return true;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(TrySaveNote()) {
				DialogResult=DialogResult.OK;
			}
		}

	}
}
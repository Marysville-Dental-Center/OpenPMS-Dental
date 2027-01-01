using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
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
			textHL7Status.Text=HL7MsgCur.HL7Status.ToString();
			textMsgTxt.Text=MessageTextShown.GetShown(HL7MsgCur.MsgText);//PII-MASK
			textNote.Text=HL7MsgCur.Note;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!SetupSaveL.TrySave(() => ChangedElsewhereL.Save(this,() => HL7Msgs.UpdateNote(HL7MsgCur,textNote.Text),entered:textNote.Text))) {
				return;
			}
			HL7MsgCur.Note=textNote.Text;
			DialogResult=DialogResult.OK;
		}

	}
}
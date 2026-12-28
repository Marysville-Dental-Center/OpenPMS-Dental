using CodeBase;
using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental{
	/// <summary>/// </summary>
	public partial class FormProgramProperty : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>If true, the program property value will be decrypted when displayed to the user and encrypted when saved to the database.///</summary>
		private bool _isPassword;
		public ProgramProperty ProgramPopertyCur;

		///<summary></summary>
		public FormProgramProperty(bool isPassword=false)
		{
			//
			// Required for Windows Form Designer support
			//
			_isPassword=isPassword;
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ProgramProperty>(textValue,nameof(ProgramProperty.PropertyValue));
			Lan.F(this);
		}

		private void FormProgramProperty_Load(object sender, System.EventArgs e) {
			textValue.Select();
			textProperty.Text=ProgramPopertyCur.PropertyDesc;
			if(!ProgramPopertyCur.IsValueTold()) {//the OpenPMS API did not tell it: what is typed in place of the asterisks replaces it
				textValue.Text=new string('*',8);
				textValue.SelectAll();
				checkIsHighSecurity.Visible=_isPassword;
			}
			else if(_isPassword) {
				if(ProgramPopertyCur.PropertyValue!="") {
					string decryptedText;
					Secrets.Decrypt(ProgramPopertyCur.PropertyValue,out decryptedText);
					textValue.Text=decryptedText;
				}
				checkIsHighSecurity.Visible=true;
			}
			else {
				textValue.Text=ProgramPopertyCur.PropertyValue;
			}
			//Also when the box is not shown: Save writes it, and an unticked hidden box took the high security off the property.
			checkIsHighSecurity.Checked=ProgramPopertyCur.IsHighSecurity;
			ProgramPopertyCur.TagOD=textValue.Text;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!ProgramPopertyCur.IsValueTold() && ProgramPopertyCur.TagOD.ToString()==textValue.Text) {
				if(ProgramPopertyCur.IsHighSecurity!=checkIsHighSecurity.Checked) {
					MsgBox.Show(this,"Type the value again to change its security level.");
					return;
				}
				DialogResult=DialogResult.Cancel;//nothing was changed
				return;
			}
			if(!ProgramPopertyCur.IsValueTold() && textValue.Text.Contains(ProgramPopertyCur.TagOD.ToString())) {//typed beside the asterisks
				MsgBox.Show(this,"Delete the asterisks and type the whole value.");
				return;
			}
			string progName=Programs.GetProgram(ProgramPopertyCur.ProgramNum).ProgName;
			ProgramProperty programPropertyOld=ProgramPopertyCur.Copy();
			if(_isPassword) {
				string encryptedText;
				if(!Secrets.Encrypt(textValue.Text,out encryptedText)) {
					MsgBox.Show(this,"The value could not be encrypted, so nothing was saved. Try again.");
					return;
				}
				ProgramPopertyCur.SetValueTyped(encryptedText);
			}
			else {
				ProgramPopertyCur.SetValueTyped(textValue.Text);
			}
			if(ProgramPopertyCur.IsHighSecurity!=checkIsHighSecurity.Checked && !SetupListsApi.IsOn()) {//else the OpenPMS API writes both lines
				SecurityLogs.MakeLogEntry(EnumPermType.ManageHighSecurityProgProperties,0,$"Security level for {progName}'s {ProgramPopertyCur.PropertyDesc} was altered.",ProgramPopertyCur.ProgramNum,DateTime.Now);
			}
			if(!SetupListsApi.IsOn() && checkIsHighSecurity.Checked && ProgramPopertyCur.TagOD.ToString()!=textValue.Text) {
				SecurityLogs.MakeLogEntry(EnumPermType.ManageHighSecurityProgProperties,0,$"Value for {progName}'s {ProgramPopertyCur.PropertyDesc} was altered.",ProgramPopertyCur.ProgramNum,DateTime.Now);
			}
			ProgramPopertyCur.IsHighSecurity=checkIsHighSecurity.Checked;
			if(!SetupListsL.TrySave(() => ProgramProperties.Update(ProgramPopertyCur),ProgramPopertyCur,programPropertyOld)) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}
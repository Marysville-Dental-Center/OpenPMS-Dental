using System;
using System.Diagnostics;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Xml;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental{
	/// <summary> </summary>
	public partial class FormMountainside:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		/// <summary>This Program link is new.</summary>
		public bool IsNew;
		public Program ProgramCur;
		private List<ProgramProperty> _listProgramProperties;
		//private static Thread thread;

		///<summary></summary>
		public FormMountainside() {
			components=new System.ComponentModel.Container();
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Program>(textProgDesc,nameof(Program.ProgDesc));
			Lan.F(this);
		}

		private void FormEClinicalWorks_Load(object sender, System.EventArgs e) {
			FillForm();
		}

		private void FillForm(){
			ProgramProperties.RefreshCache();
			_listProgramProperties=ProgramProperties.GetForProgram(ProgramCur.ProgramNum);
			textProgName.Text=ProgramCur.ProgName;
			textProgDesc.Text=ProgramCur.ProgDesc;
			checkEnabled.Checked=ProgramCur.Enabled;
			textHL7FolderOut.Text=PrefC.GetString(PrefName.HL7FolderOut);
		}

		private void checkEnabled_Click(object sender,EventArgs e) {
			MsgBox.Show(this,"You will need to restart Open PMS - Dental to see the effects.");
		}

		private bool SaveToDb(){
			if(_textLimits.IsTooLong()) {
				return false;
			}
			if(textProgDesc.Text==""){
				MsgBox.Show(this,"Description may not be blank.");
				return false;
			}
			if(textHL7FolderOut.Text=="") {
				MsgBox.Show(this,"HL7 out folder may not be blank.");
				return false;
			}
			bool isPrefSaved=false;
			bool isSaved=SetupListsL.TrySaveProgramLink(ProgramCur,() => {
				ProgramCur.ProgDesc=textProgDesc.Text;
				ProgramCur.Enabled=checkEnabled.Checked;
				Programs.Update(ProgramCur);
				isPrefSaved=ProgramLinkSave.SavePreferences(new ProgramLinkPreferences { HL7FolderOut=textHL7FolderOut.Text });
			});
			if(!isSaved) {
				return false;
			}
			if(isPrefSaved) {
				SetupListsL.SetInvalid(InvalidType.Prefs);
			}
			else {
				Prefs.UpdateString(PrefName.HL7FolderOut,textHL7FolderOut.Text);
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			SetupListsL.SetInvalid(InvalidType.Programs);
			return true;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!SaveToDb()){
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}
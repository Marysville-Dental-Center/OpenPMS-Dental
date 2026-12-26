using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormDefEditImages:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private Def _def;
		///<summary>As loaded.</summary>
		private readonly Def _defOld;
		
		///<summary></summary>
		public FormDefEditImages(Def defCur) {
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			_textLimits.Set<Def>(textName,nameof(Def.ItemName));
			Lan.F(this);
			_def=defCur.Copy();
			_defOld=defCur.Copy();
		}

		private void FormDefEdit_Load(object sender,System.EventArgs e) {
			//Also see Defs.GetImageCat and ImageCategorySpecial when reworking this form.
			textName.Text=_def.ItemName;
			//textValue.Text=DefCur.ItemValue;
			if(_def.ItemValue.Contains("X")) {
				checkChartModule.Checked=true;
			}
			if(_def.ItemValue.Contains("M")) {
				checkThumbnails.Checked=true;
			}
			if(_def.ItemValue.Contains("F")) {
				checkPatientForms.Checked=true;
			}
			if(_def.ItemValue.Contains("L")) {
				checkPatientPortal.Checked=true;
			}
			if(_def.ItemValue.Contains("P")) {
				checkPatientPictures.Checked=true;
			}
			if(_def.ItemValue.Contains("S")) {
				checkStatements.Checked=true;
			}
			if(_def.ItemValue.Contains("T")) {
				checkToothCharts.Checked=true;
			}
			if(_def.ItemValue.Contains("R")) {
				checkTreatmentPlans.Checked=true;
			}
			if(_def.ItemValue.Contains("A")) {
				checkPaymentPlans.Checked=true;
			}
			if(_def.ItemValue.Contains("C")) {
				checkClaimAttachments.Checked=true;
			}
			if(_def.ItemValue.Contains("B")) {
				checkLabCases.Checked=true;
			}
			if(_def.ItemValue.Contains("U")) {
				checkAutoSaveForm.Checked=true;
			}
			if(_def.ItemValue.Contains("Y")) {
				checkTaskAttachments.Checked=true;
			}
			if(_def.ItemValue.Contains("N")) {
				checkClaimResponses.Checked=true;
			}
			checkHidden.Checked=_def.IsHidden;
			//FB-4c: the program's own setting (ClaimAttachImageCats), not a letter of Open Dental's; none checked anywhere shows every folder.
			checkClaimAttachShow.Checked=!IsNew && ClaimAttachImageCats.GetDefNums().Contains(_def.DefNum);
		}

		private void checkPatientPictures_CheckedChanged(object sender,EventArgs e) {
			if(checkPatientPictures.Checked) {
				checkStatements.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkToothCharts.Checked=false;
				checkPaymentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkLabCases.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkTaskAttachments.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkStatements_CheckedChanged(object sender,EventArgs e) {
			if(checkStatements.Checked) {
				checkPatientPictures.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkToothCharts.Checked=false;
				checkPaymentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkLabCases.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkTaskAttachments.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkToothCharts_CheckedChanged(object sender,EventArgs e) {
			if(checkToothCharts.Checked) {
				checkStatements.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkPatientPictures.Checked=false;
				checkPaymentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkLabCases.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkTaskAttachments.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkTreatmentPlans_CheckedChanged(object sender,EventArgs e) {
			if(checkTreatmentPlans.Checked) {
				checkStatements.Checked=false;
				checkPatientPictures.Checked=false;
				checkToothCharts.Checked=false;
				checkPaymentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkLabCases.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkTaskAttachments.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkPaymentPlans_CheckedChanged(object sender,EventArgs e) {
			if(checkPaymentPlans.Checked) {
				checkStatements.Checked=false;
				checkPatientPictures.Checked=false;
				checkToothCharts.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkLabCases.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkTaskAttachments.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkClaimAttachments_CheckedChanged(object sender,EventArgs e) {
			if(checkClaimAttachments.Checked) {
				checkStatements.Checked=false;
				checkPatientPictures.Checked=false;
				checkToothCharts.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkPaymentPlans.Checked=false;
				checkLabCases.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkTaskAttachments.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkLabCases_CheckedChanged(object sender,EventArgs e) {
			if(checkLabCases.Checked) {
				checkStatements.Checked=false;
				checkPatientPictures.Checked=false;
				checkToothCharts.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkPaymentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkTaskAttachments.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkAutoSaveForm_CheckedChanged(object sender,EventArgs e) {
			if(checkAutoSaveForm.Checked) {
				checkPatientPictures.Checked=false;
				checkStatements.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkToothCharts.Checked=false;
				checkPaymentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkLabCases.Checked=false;
				checkTaskAttachments.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkTaskAttachments_CheckedChanged(object sender,EventArgs e) {
			if(checkTaskAttachments.Checked) {
				checkPatientPictures.Checked=false;
				checkStatements.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkToothCharts.Checked=false;
				checkPaymentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkLabCases.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkClaimResponses.Checked=false;
			}
		}

		private void checkClaimResponses_CheckedChanged(object sender,EventArgs e) {
			if(checkClaimResponses.Checked) {
				checkPatientPictures.Checked=false;
				checkStatements.Checked=false;
				checkTreatmentPlans.Checked=false;
				checkToothCharts.Checked=false;
				checkPaymentPlans.Checked=false;
				checkClaimAttachments.Checked=false;
				checkLabCases.Checked=false;
				checkAutoSaveForm.Checked=false;
				checkTaskAttachments.Checked=false;
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textName.Text==""){
				MsgBox.Show(this,"Name required.");
				return;
			}
			long taskAttachmentCategoryDefNum=PrefC.GetLong(PrefName.TaskAttachmentCategory);
			bool isTaskAttachmentCategoryCleared=false;
			List<string> listReasonsAsked=new List<string>();
			if(taskAttachmentCategoryDefNum!=0 && _def.DefNum==taskAttachmentCategoryDefNum) {
				if(!checkTaskAttachments.Checked) {
					if(!MsgBox.Show(this,MsgBoxButtons.YesNo,DefL.TEXT_TASK_ATTACHMENTS)) {
						return;
					}
					isTaskAttachmentCategoryCleared=true;
					listReasonsAsked.Add(OpenPmsDentalBusiness.Api.SetupLists.ApiDefinitions.ReasonTaskAttachmentCategory);
				}
			}
			if(checkHidden.Checked && !IsNew
				&& !DefL.CanHideDef(_def,DefL.GetOptionsForDefCats(new List<DefCat> { DefCat.ImageCats }).First(),listReasonsAsked))
			{
				return;//CanHideDef() showed why it cannot be hidden, as the Hide button does.
			}
			if(isTaskAttachmentCategoryCleared && OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.IsDirect()) {//only once nothing above can stop the save; the OpenPMS API clears it itself
				Prefs.UpdateLong(PrefName.TaskAttachmentCategory,0);
			}
			_def.ItemName=textName.Text;
			string itemVal="";
			if(checkChartModule.Checked) {
				itemVal+="X";
			}
			if(checkThumbnails.Checked) {
				itemVal+="M";
			}
			if(checkPatientForms.Checked) {
				itemVal+="F";
			}
			if(checkPatientPortal.Checked) {
				itemVal+="L";
			}
			if(checkPatientPictures.Checked) {
				itemVal+="P";
			}
			if(checkStatements.Checked) {
				itemVal+="S";
			}
			if(checkToothCharts.Checked) {
				itemVal+="T";
			}
			if(checkTreatmentPlans.Checked) {
				itemVal+="R";
			}
			if(checkPaymentPlans.Checked) {
				itemVal+="A";
			}
			if(checkClaimAttachments.Checked) {
				itemVal+="C";
			}
			if(checkLabCases.Checked) {
				itemVal+="B";
			}
			if(checkAutoSaveForm.Checked) {
				itemVal+="U";
			}
			if(checkTaskAttachments.Checked) {
				itemVal+="Y";
			}
			if(checkClaimResponses.Checked) {
				itemVal+="N";
			}
			_def.ItemValue=itemVal;
			_def.IsHidden=checkHidden.Checked;
			bool isSaved=SetupSaveL.TrySave(() => {
				if(IsNew){
					DefL.Insert(_def);
				}
				else{
					DefL.Update(_def,_defOld,listReasonsAsked);
				}
			},_def,_defOld);
			if(!isSaved) {
				return;
			}
			DefL.RefreshPrefsAfterHide(_def);
			try {
				ClaimAttachImageCats.SaveShown(_def.DefNum,checkClaimAttachShow.Checked);//FB-4c
			}
			catch(ApplicationException ex) {
				MessageBox.Show(this,Lan.g(this,"The folder was saved, but whether it shows when attaching images to a claim was not:")+"\r\n"+ex.Message);
			}
			DialogResult=DialogResult.OK;
		}

	}
}

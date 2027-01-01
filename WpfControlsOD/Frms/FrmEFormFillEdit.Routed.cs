// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 4.5 and 7): Fill eForm: whether somebody else saved the form meanwhile, and its save through the OpenPMS API, in one
// request. A refusal is shown and the window stays open with everything filled in and signed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class FrmEFormFillEdit {
		///<summary>Null while the area is off.</summary>
		private EFormWindowSave? _eFormWindowSave;
		///<summary>It was stored and signed when the window opened, so only Unlock lets its answers be changed.</summary>
		private bool _isSignedAtOpen;
		///<summary>Somebody pressed Unlock in this window.</summary>
		private bool _isUnlockPressed;

		///<summary>Asks before a save writes over what somebody else saved since the form was opened: another computer, or the patient on the website or the tablet.</summary>
		private bool OkToSaveBecauseNoOtherEdits() {
			bool isChangedElsewhere=false;
			if(_eFormWindowSave==null) {
				isChangedElsewhere=EForms.IsChangedSinceRead(EFormCur);
			}
			else if(!SetupListsL.TrySave(() => isChangedElsewhere=_eFormWindowSave.IsChangedElsewhere(EFormCur))) {
				return false;
			}
			if(!isChangedElsewhere) {
				return true;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"There have been changes to this form since it was loaded.  If you continue those changes will be overwritten.  Continue anyway?")) {
				return false;
			}
			_eFormWindowSave?.Overwrite();
			return true;
		}

		private void SaveRouted(DateTime dateTimeShown,DateTime dateTimeSubmitted,long saveImageCategory) {
			EForm eFormBefore=SetupListsL.Copy(EFormCur);
			EFormCur.Description=textDescription.Text;
			EFormCur.SaveImageCategory=saveImageCategory;
			EFormCur.DateTimeSubmitted=FormSubmittedDates.GetToSave(dateTimeSubmitted,EFormCur.IsNew,FormSubmittedDates.IsEFormSigned(EFormCur.ListEFormFields),DateTime.Now);
			EFormCur.DateTimeShown=EFormCur.IsNew ? DateTime.Now : dateTimeShown;
			List<FormBoxSave> listFormBoxSaves=ctrlEFormFill.GetSignatureBoxes()
				.Select(x => new FormBoxSave(x.eFormField,keyText => FormSignatures.ToSent(x.signatureBoxWrapper,keyText))).ToList();
			EFormSaveOptions eFormSaveOptions=new EFormSaveOptions { IsUnlocked=!ctrlEFormFill.IsReadOnly && (!_isSignedAtOpen || _isUnlockPressed),IsLocked=ctrlEFormFill.IsReadOnly,IsMedicationNone=ctrlEFormFill.GetMedListIsNoneChecked() };
			bool isAutoImportDue=false;
			bool isSaved=false;
			try {
				isSaved=SetupListsL.TrySave(() => isAutoImportDue=_eFormWindowSave!.Save(EFormCur,listFormBoxSaves,eFormSaveOptions));
			}
			catch(CodeBase.Helper32Exception ex) {
				MsgBox.Show(ex.Message);//a Topaz signature was lost with its helper: nothing was sent
			}
			if(!isSaved) {
				//As it was, so that Save pressed again finds the changes.
				EFormCur.Description=eFormBefore.Description;
				EFormCur.SaveImageCategory=eFormBefore.SaveImageCategory;
				EFormCur.DateTimeSubmitted=eFormBefore.DateTimeSubmitted;
				EFormCur.DateTimeShown=eFormBefore.DateTimeShown;
				_wasError=true;
				return;
			}
			_wasSaved=true;
			_patNumOld=EFormCur.PatNum;
			textDateSubmitted.Text=FormSubmittedDates.ToDisplay(EFormCur.DateTimeSubmitted);
			_listEFormFieldsOld=EFormFields.GetDeepCopy(EFormCur.ListEFormFields);
			ctrlEFormFill.RefreshLayout();//the answers and signatures as they are stored, also for the copy in Images
			if(!isAutoImportDue) {
				return;
			}
			EFormImportLater eFormImportLater=new EFormImportLater(EFormCur,Security.CurUser.UserNum);
			if(!eFormImportLater.TryNow()) {
				eFormImportLater.Start();//goes on when this window has closed
			}
		}
	}
}

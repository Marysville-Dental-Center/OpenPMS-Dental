// READS-FORMS (docs/port-notes/READS-FORMS.md, section 9): the import window's records of the patient, from the database at once, or in the background from the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class FormSheetImport {
		private FormImportRecords _formImportRecords=null!;

		private void ReadRecords() {
			long patNum=EFormCur?.PatNum??SheetCur.PatNum;
			if(!FormImportRecords.IsOn) {
				ShowRecords(FormImportRecords.FromDatabase(patNum,LoadCard));
				return;
			}
			long sheetNum=EFormCur==null ? SheetCur.SheetNum : 0;
			long eFormNum=EFormCur?.EFormNum??0;
			bool isHealth=EFormCur==null ? SheetCur.SheetType==SheetTypeEnum.MedicalHistory
				: EFormCur.ListEFormFields.Exists(x => x.FieldType==EnumEFormFieldType.MedicationList || x.DbLink.StartsWith("allerg",StringComparison.Ordinal) || x.DbLink.StartsWith("problem",StringComparison.Ordinal));
			ApiWindowRead.Open(this,LayoutManager,() => FormImportRecords.Read(patNum,sheetNum,eFormNum,isHealth),formImportRecords => {
				try {
					ShowRecords(formImportRecords);
				}
				catch(ApiException ex) {//the names of an insurance that the form points to are asked for by themselves
					Reads_Refused(ex);
				}
			},Reads_Refused);
		}

		private void Reads_Refused(ApiException apiException) {
			SetupListsL.ShowRefusal(apiException);
			DialogResult=DialogResult.Cancel;
		}

		private void ShowRecords(FormImportRecords formImportRecords) {
			_formImportRecords=formImportRecords;
			_patient=formImportRecords.Patient;
			_patientOld=_patient.Copy();
			_patientNote=formImportRecords.PatientNote;
			_patientNoteOld=_patientNote.Copy();
			_family=formImportRecords.Family;
			_isAddressSameForFam=formImportRecords.IsAddressSameForFamily;
			_ocrResponsePrimaryFront=ShowCard(EnumOcrCaptureType.PrimaryInsFront,pictureBoxPrimaryInsuranceFront);
			_ocrResponsePrimaryBack=ShowCard(EnumOcrCaptureType.PrimaryInsBack,pictureBoxPrimaryInsuranceBack);
			_ocrResponseSecondaryFront=ShowCard(EnumOcrCaptureType.SecondaryInsFront,pictureBoxSecondaryInsuranceFront);
			_ocrResponseSecondaryBack=ShowCard(EnumOcrCaptureType.SecondaryInsBack,pictureBoxSecondaryInsuranceBack);
			_listPatPlans=formImportRecords.ListPatPlans;
			_listInsSubs=formImportRecords.ListInsSubs;
			_listInsPlans=formImportRecords.ListInsPlans;
			SetCoverage(0,out _patPlan1,out _insSub1,out _insPlan1,out _relatIns1,out _carrier1);
			SetCoverage(1,out _patPlan2,out _insSub2,out _insPlan2,out _relatIns2,out _carrier2);
			FillRows();
			SetRowsWithoutStored();
			SetRowsUnderOther();
			SetRowsUnwanted();
			FillGrid();
			//All the fields have been loaded on the sheet at this point.  Set the required insurance boolean if this is a patient form.
			if(EFormCur!=null || SheetCur.SheetType==SheetTypeEnum.PatientForm) {
				SetHasRequiredInsFields();
			}
		}

		private void SetCoverage(int index,out PatPlan? patPlan,out InsSub? insSub,out InsPlan? insPlan,out Relat? relat,out Carrier? carrier) {
			patPlan=_listPatPlans.Count>index ? _listPatPlans[index] : null;
			insSub=patPlan==null ? null : InsSubs.GetSub(patPlan.InsSubNum,_listInsSubs);
			insPlan=insSub==null ? null : InsPlans.GetPlan(insSub.PlanNum,_listInsPlans);
			relat=patPlan?.Relationship;
			carrier=insPlan==null ? null : _formImportRecords.GetCarrier(insPlan);
		}

		///<summary>A card whose scan cannot be shown, or of which nothing was read, is as good as none.</summary>
		private OcrInsScanResponse ShowCard(EnumOcrCaptureType enumOcrCaptureType,ODPictureBox pictureBox) {
			FormImportCard? formImportCard=_formImportRecords.ListCards.Find(x => x.ImageCaptureType==enumOcrCaptureType);
			if(formImportCard?.Picture==null || formImportCard.Read==null) {
				formImportCard?.Picture?.Dispose();
				return FormImportRecords.MakeBlankOcr();
			}
			pictureBox.Image=formImportCard.Picture;
			return formImportCard.Read;
		}

		///<summary>The birth date or the number that the user may not see, for which the form has nothing: importing that takes the stored one away.</summary>
		private List<string> GetHiddenCleared() {
			return _listImportRows.Where(x => x.DoImport && !x.IsImpValStored && string.IsNullOrEmpty(x.ImpValDisplay)
				&& ((x.FieldName=="Birthdate" && !_patientOld.IsBirthdateTold) || (x.FieldName=="SSN" && _patientOld.IsSsnMasked))).Select(x => x.FieldName).ToList();
		}
	}
}

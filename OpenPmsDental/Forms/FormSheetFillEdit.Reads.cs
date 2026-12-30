// READS-FORMS (docs/port-notes/READS-FORMS.md): what Fill Sheet reads besides the sheet that it is given: the sheet once more after a save (from the database only), the patient, and to whom an e-mail goes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	public partial class FormSheetFillEdit {
		///<summary>Of the sheet, as it was read when it was first needed.</summary>
		private Patient? _patientRead;

		///<summary>After a save, before the sheet goes out: as it is stored, since a signature prints from that. False, having said why: there is no answer, and the window stays open; or the sheet is gone, and the
		///window closes.</summary>
		private bool TryReadSavedSheet(bool isWithImages=false) {
			if(PatientFormsReads.IsOn && _sheetWindowSave!=null) {
				//The window has it from the save's own answer. Reading it needs a right that whoever made the sheet may not have: they may save it for some hours, but not open it again.
				return true;
			}
			if(!FormOpenL.TryGetSheet(SheetCur.SheetNum,out Sheet? sheet,out bool isGone)) {
				if(isGone) {
					DialogResult=DialogResult.Cancel;
					Close();
				}
				return false;
			}
			if(isWithImages) {
				DisposeOfImages();
			}
			SheetCur=sheet;
			if(isWithImages) {
				LoadImages();
			}
			return true;
		}

		///<summary>Null when the sheet has none. Through the API, without a right to the patient's own fields or without an answer: only the number, with no name and no address.</summary>
		private Patient? GetPatientOfSheet() {
			if(!PatientFormsReads.IsOn) {
				return Patients.GetPat(SheetCur.PatNum);
			}
			if(SheetCur.PatNum==0) {
				return null;
			}
			if(_patientRead?.PatNum!=SheetCur.PatNum) {
				_patientRead=null;
				try {
					_patientRead=ApiRows.GetMany<Patient>(new[] { SheetCur.PatNum }).FirstOrDefault();
				}
				catch(ApiException ex) {
					ApiLog.Write("Fill Sheet: the patient was not read: "+ex.Code+" "+ex.Status);
				}
			}
			return _patientRead??new Patient { PatNum=SheetCur.PatNum,Email="",ClinicNum=Clinics.ClinicNum };
		}

		///<summary>Of the laboratory whose slip this is; "" when the lab case is gone or cannot be read.</summary>
		private string GetLabEmail() {
			long labCaseNum=PIn.Long(SheetParameter.GetParamByName(SheetCur.Parameters,"LabCaseNum")?.ParamValue?.ToString()??"");
			if(!PatientFormsReads.IsOn) {
				return GetEmail(LabCases.GetOne(labCaseNum));
			}
			if(SheetCur.LaboratoryEmail!=null) {
				return SheetCur.LaboratoryEmail;
			}
			try {//a new slip, which was filled here
				return GetEmail(ApiRows.Get<LabCase>(labCaseNum));
			}
			catch(ApiException ex) {
				ApiLog.Write("Fill Sheet: the lab case was not read: "+ex.Code+" "+ex.Status);
				return "";
			}
		}

		private static string GetEmail(LabCase? labCase) {
			return labCase==null ? "" : Laboratories.GetOne(labCase.LaboratoryNum)?.Email??"";
		}
	}
}

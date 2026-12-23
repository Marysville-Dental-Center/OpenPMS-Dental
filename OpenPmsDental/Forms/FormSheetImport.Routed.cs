// MA-ROUTE-ROWS (docs/specs/api-patients.md, 7.1): the import window's part of the patient with the patients area saved through the OpenPMS API: the patient, the patient
// fields, the referral source, the family's address and the emergency contact are one save (importPatientForm), which also writes their line in the Audit Trail.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class FormSheetImport {
		///<summary>The insurance of this form was imported by an Import whose patient's part was then refused: the next one leaves it out.</summary>
		private bool _isInsuranceImported;

		///<summary>False when it was refused, which the user has been told: nothing of it is saved.</summary>
		private bool ImportPatientRouted(long referralNum) {
			_patientNote=_patientNoteOld.Copy();//Import can be pressed again with another choice of rows
			foreach(ImportRow importRow in _listImportRows.Where(x => x.DoImport)) {
				if(importRow.FieldName=="ICEName") {
					_patientNote.ICEName=importRow.ImpValDisplay;
				}
				if(importRow.FieldName=="ICEPhone") {
					_patientNote.ICEPhone=importRow.ImpValDisplay;
				}
			}
			bool isPatientForm=EFormCur!=null || SheetCur.SheetType==SheetTypeEnum.PatientForm;
			List<EFormPatFieldImport> listEFormPatFieldImports=GetPatFieldImports(out List<string> listErrors);
			PatientFormSave patientFormSave=new PatientFormSave(this,EFormCur!=null ? PatientFormSource.EForm : PatientFormSource.Sheet,EFormCur?.EFormNum??SheetCur.SheetNum,
				_patient,_patientOld)
			{
				PatientNote=_patientNote,
				PatientNoteOld=_patientNoteOld,
				IsAddressSameForFamily=isPatientForm && _isAddressSameForFam,
				PatFields=listEFormPatFieldImports.Where(x => x.IsChange()).Select(x => (x.PatFieldDef.FieldName,x.ValueNew??"")).ToList(),
				ReferralNum=referralNum,
			};
			if(!SetupListsL.TrySave(() => PatientImports.ImportForm(patientFormSave))) {
				return false;
			}
			ShowPatFieldErrors(listErrors);
			return true;
		}

		///<summary>The names, as the grid shows them, of the rows whose change is in the line importPatientForm writes.</summary>
		private List<string> GetFieldsLoggedByApi() {
			return _listImportRows.Where(x => !x.IsSectionHeader && x.FieldName!=null && (PatientImports.IsField(x.FieldName) || _dictPatFieldImports.ContainsKey(x.FieldName)))
				.Select(x => x.FieldDisplay??x.FieldName).ToList();
		}
	}
}

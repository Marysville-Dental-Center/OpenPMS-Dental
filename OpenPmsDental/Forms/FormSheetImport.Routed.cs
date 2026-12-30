// MA-ROUTE-ROWS (docs/specs/api-patients.md, 7.1): the import window's part of the patient with the patients area saved through the OpenPMS API: the patient, the patient
// fields, the referral source, the family's address and the emergency contact are one save (importPatientForm), which also writes their line in the Audit Trail, with the
// insurance rows the window saved before it. The medical history and the vital signs go with it once the chart's clinical records are saved through the API too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class FormSheetImport {
		///<summary>The insurance of this form was imported by an Import whose patient's part was then refused: the next one leaves it out.</summary>
		private bool _isInsuranceImported;
		///<summary>The rows that are in the line importPatientForm wrote, beside its own fields.</summary>
		private List<ImportRow> _listImportRowsLogged=new List<ImportRow>();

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
				HiddenCleared=GetHiddenCleared(),
			};
			bool isHealthWithForm=ClinicalCalls.IsOn();
			List<EFormVitalImport> listEFormVitalImports=new List<EFormVitalImport>();
			if(isHealthWithForm) {
				patientFormSave.Health=MakeHealthRequest();
				listEFormVitalImports=GetVitalImports();
				List<EFormVitalImport> listEFormVitalImportsOk=listEFormVitalImports.FindAll(x => x.Error=="");
				if(listEFormVitalImportsOk.Count>0) {//the measures alone go; the API finds the codes and the percentile itself
					patientFormSave.Health.Vitals=HealthImports.MakeVitals(EFormVitalSigns.CreateVitalsign(new Patient { PatNum=_patient.PatNum },_dateVitalsTaken,listEFormVitalImportsOk,null,null));
				}
			}
			//Without the chart area, the medical history and the vital signs are saved after this, and the program writes their line then.
			List<ImportRow> listImportRowsOther=_listImportRows.FindAll(x => x.DoImport && !x.IsSectionHeader && !IsHealthRow(x) && !IsRowOfForm(x)
				&& (isHealthWithForm || !IsVitalRow(x)) && (x.ImpValDisplay??"")!=(x.OldValDisplay??""));
			List<(string,string,string)> listOtherChanges=listImportRowsOther.Select(x => (x.FieldDisplay??x.FieldName??"",x.OldValDisplay??"",x.ImpValDisplay??"")).ToList();
			bool isOtherLogged=PatientImports.CanLogOther(listOtherChanges);//else the program writes a line for them, as before
			if(isOtherLogged) {
				patientFormSave.OtherChanges=listOtherChanges;
			}
			PatientFormImported patientFormImported=null;
			if(!SetupListsL.TrySave(() => patientFormImported=PatientImports.ImportForm(patientFormSave))) {
				return false;
			}
			_listImportRowsLogged=isOtherLogged ? listImportRowsOther : new List<ImportRow>();
			ShowPatFieldErrors(listErrors);
			PatientFormImportedHealth patientFormImportedHealth=patientFormImported?.Health;
			ShowVitalResult(patientFormSave.Health?.Vitals==null || patientFormImportedHealth==null ? new EFormVitalImportResult()
				: HealthImports.ToVitalResult(_dateVitalsTaken,patientFormImportedHealth.VitalsignNum,patientFormImportedHealth.VitalsAlreadyThere,patientFormImportedHealth.Changes),
				listEFormVitalImports);
			return true;
		}

		///<summary>The names, as the grid shows them, of the rows whose change is in the line importPatientForm writes.</summary>
		private List<string> GetFieldsLoggedByApi() {
			return _listImportRows.Where(x => !x.IsSectionHeader && IsRowOfForm(x)).Select(x => x.FieldDisplay??x.FieldName).ToList();
		}

		///<summary>Whether importPatientForm saves the row as a field of the patient, of the emergency contact or of a patient field, or as the referral source.</summary>
		private bool IsRowOfForm(ImportRow importRow) {
			return importRow.FieldName!=null && (PatientImports.IsField(importRow.FieldName) || _dictPatFieldImports.ContainsKey(importRow.FieldName));
		}

		private bool IsVitalRow(ImportRow importRow) {
			return importRow.FieldName!=null && _dictVitalImports.ContainsKey(importRow.FieldName);
		}
	}
}

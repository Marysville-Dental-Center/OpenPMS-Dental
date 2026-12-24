// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 4.16): the import window's part of the patient's allergies, medications and problems with the chart's clinical
// records saved through the OpenPMS API: one save (importHealthHistory), which also writes its line in the Audit Trail. With the patients area through the API too, the
// same rows go with the form's one save (FormSheetImport.Routed.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormSheetImport {
		///<summary>False when it was refused, which the user has been told: nothing of it is saved.</summary>
		private bool ImportHealthRouted() {
			ImportHealthHistoryRequest request=MakeHealthRequest();
			return ClinicalL.TrySave(() => HealthImports.Import(this,_patient.PatNum,request));
		}

		private ImportHealthHistoryRequest MakeHealthRequest() {
			ImportHealthHistoryRequest request;
			if(EFormCur!=null) {
				request=HealthImports.MakeRequest("EForm",eFormNum:EFormCur.EFormNum);
				foreach(ImportRow importRow in _listImportRows.Where(x => x.DoImport)) {
					AddEFormRow(request,importRow);
				}
			}
			else {
				request=HealthImports.MakeRequest("Sheet",sheetNum:SheetCur.SheetNum);
				if(SheetCur.SheetType==SheetTypeEnum.MedicalHistory) {
					foreach(ImportRow importRow in _listImportRows.Where(x => x.DoImport && (x.ImpValDisplay=="Y" || x.ImpValDisplay=="N"))) {
						AddSheetRow(request,importRow,importRow.ImpValDisplay=="Y");
					}
				}
			}
			return request;
		}

		///<summary>A Yes or No of a medical history: the patient's row set active or inactive; a Yes without one adds the definition of that name, also a hidden one, which is made
		///when the list has none.</summary>
		private static void AddSheetRow(ImportHealthHistoryRequest request,ImportRow importRow,bool isYes) {
			string doRow=isYes ? HealthImports.DoReactivate : HealthImports.DoStop;
			if(importRow.TypeObj==typeof(Allergy)) {
				if(importRow.OldValObj is Allergy allergy) {
					request.Allergies.Add(new HealthImportAllergy { Do=doRow,AllergyNum=allergy.AllergyNum });
					return;
				}
				if(isYes) {
					string name=((SheetField)importRow.NewValObj).FieldName.Remove(0,8);
					AllergyDef allergyDef=AllergyDefs.GetForName(name);
					request.Allergies.Add(allergyDef==null ? new HealthImportAllergy { Do=HealthImports.DoAdd,Name=name,Unlisted=HealthImports.UnlistedDefinition }
						: new HealthImportAllergy { Do=HealthImports.DoAdd,AllergyDefNum=allergyDef.AllergyDefNum });
				}
			}
			else if(importRow.TypeObj==typeof(MedicationPat)) {
				if(importRow.OldValObj is MedicationPat medicationPat) {
					request.Medications.Add(new HealthImportMedication { Do=doRow,MedicationPatNum=medicationPat.MedicationPatNum });
					return;
				}
				Medication medication=isYes ? Medications.GetList("").Find(x => Medications.GetDescription(x.MedicationNum)==((SheetField)importRow.NewValObj).FieldValue) : null;
				if(medication!=null) {
					request.Medications.Add(new HealthImportMedication { Do=HealthImports.DoAdd,MedicationNum=medication.MedicationNum });
				}
			}
			else if(importRow.TypeObj==typeof(Disease)) {
				if(importRow.OldValObj is Disease disease) {
					request.Problems.Add(new HealthImportProblem { Do=doRow,DiseaseNum=disease.DiseaseNum,KeepDateStop=isYes ? (bool?)null : true });
					return;
				}
				if(isYes) {
					string name=((SheetField)importRow.NewValObj).FieldName.Remove(0,8);
					DiseaseDef diseaseDef=DiseaseDefs.GetForName(name);
					request.Problems.Add(diseaseDef==null ? new HealthImportProblem { Do=HealthImports.DoAdd,Name=name,Unlisted=HealthImports.UnlistedDefinition }
						: new HealthImportProblem { Do=HealthImports.DoAdd,DiseaseDefNum=diseaseDef.DiseaseDefNum });
				}
			}
		}

		///<summary>A row of an eForm: the patient's row stopped, a medication's strength and frequency as its note, or a name added.</summary>
		private void AddEFormRow(ImportHealthHistoryRequest request,ImportRow importRow) {
			string unlisted=importRow.IsDefToAdd ? HealthImports.UnlistedDefinition : HealthImports.UnlistedOther;
			if(importRow.TypeObj==typeof(Allergy) && _hasSectionAllergies) {
				if(importRow.DoRemove) {
					request.Allergies.Add(new HealthImportAllergy { Do=HealthImports.DoStop,AllergyNum=((Allergy)importRow.OldValObj).AllergyNum });
				}
				else if(importRow.DoAdd) {
					request.Allergies.Add(new HealthImportAllergy { Do=HealthImports.DoAdd,Name=importRow.NewValDisplay,Unlisted=unlisted });
				}
			}
			else if(importRow.TypeObj==typeof(MedicationPat) && _hasSectionMeds) {
				if(importRow.MedDoImportCol2 && !importRow.DoAdd) {
					request.Medications.Add(new HealthImportMedication { Do=HealthImports.DoSetNote,MedicationPatNum=((MedicationPat)importRow.OldValObj).MedicationPatNum,
						Text=importRow.MedStrengthFreq??"" });
				}
				else if(importRow.DoRemove) {
					request.Medications.Add(new HealthImportMedication { Do=HealthImports.DoStop,MedicationPatNum=((MedicationPat)importRow.OldValObj).MedicationPatNum });
				}
				else if(importRow.DoAdd) {
					request.Medications.Add(new HealthImportMedication { Do=HealthImports.DoAdd,Name=importRow.MedName,Text=importRow.MedDoImportCol2 ? importRow.MedStrengthFreq??"" : "" });
				}
			}
			else if(importRow.TypeObj==typeof(Disease) && _hasSectionProblems) {
				if(importRow.DoRemove) {
					request.Problems.Add(new HealthImportProblem { Do=HealthImports.DoStop,DiseaseNum=((Disease)importRow.OldValObj).DiseaseNum });
				}
				else if(importRow.DoAdd) {
					request.Problems.Add(new HealthImportProblem { Do=HealthImports.DoAdd,Name=importRow.NewValDisplay,Unlisted=unlisted });
				}
			}
		}

		private static bool IsHealthRow(ImportRow importRow) {
			return importRow.TypeObj==typeof(Allergy) || importRow.TypeObj==typeof(MedicationPat) || importRow.TypeObj==typeof(Disease);
		}

		///<summary>The names, as the grid shows them, of the rows whose change is in the line the API writes of the medical history.</summary>
		private List<string> GetHealthFieldsLoggedByApi() {
			return _listImportRows.Where(x => !x.IsSectionHeader && IsHealthRow(x))
				.Select(x => x.FieldDisplay??x.FieldName).ToList();
		}
	}
}

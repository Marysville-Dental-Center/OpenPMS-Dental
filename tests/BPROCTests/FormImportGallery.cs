// The pictures of the import of a form and of Reconcile Problems (docs/specs/api-chart-clinical.md, 4.18): names that look almost alike, an allergy that was erased, medications of a list that began empty, the text of a
// problem entered as Other, and a form that says both None and an entry, at 100% and at 150% by the program's own zoom. The pictures from before are made with the windows' earlier sources.
// Opt-in: OPMS_FORM_IMPORT_GALLERY names the folder of the pictures. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class FormImportGallery {
		public const string VARIABLE_FOLDER="OPMS_FORM_IMPORT_GALLERY";

		[TestMethod]
		public void ImportAndReconcileProblems() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ProcDb.Begin();
			Patient patient=Patients.GetPat(PatientT.CreatePatient(suffix:"Gallery",lName:"Sample",fName:"Jane").PatNum);
			foreach(string name in new[] { "Lisinopril","Hydroxyzine","Metformin" }) {
				MedicationT.CreateMedication(name);
			}
			Medications.RefreshCache();
			foreach((string name,string note) in new[] { ("Ibuprofen","400 mg, twice a day"),("Hydralazine","25 mg"),("Metformin","500 mg") }) {
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedDescript=name,PatNote=note });
			}
			AllergyDef allergyDef=new AllergyDef { Description="Penicillin",UniiCode="" };
			AllergyDefs.Insert(allergyDef);
			AllergyDef allergyDefErased=new AllergyDef { Description="Codeine",UniiCode="" };
			AllergyDefs.Insert(allergyDefErased);
			Allergies.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=allergyDefErased.AllergyDefNum,Reaction="",StatusIsActive=true });
			long diseaseDefNumOther=0;
			foreach(string name in new[] { "Asthma","Other" }) {
				DiseaseDef diseaseDef=DiseaseDefs.GetForName(name);
				if(diseaseDef==null) {
					diseaseDef=new DiseaseDef { DiseaseName=name,ICD9Code="",Icd10Code="",SnomedCode="" };
					DiseaseDefs.Insert(diseaseDef);
					DiseaseDefs.RefreshCache();
				}
				if(name=="Other") {
					diseaseDefNumOther=diseaseDef.DiseaseDefNum;
				}
				Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote=name=="Other" ? "Vertigo" : "",ProbStatus=ProblemStatus.Active,
					DateStart=new DateTime(2026,3,2) });
			}
			Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDefNumOther,PatNote="Restless legs, mostly at night and after long flights",ProbStatus=ProblemStatus.Active,
				DateStart=new DateTime(2025,11,17) });
			EForm eForm=new EForm { PatNum=patient.PatNum,Description="Medical history",DateTimeShown=DateTime.Now,ListEFormFields=new List<EFormField> {
				new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink="allergiesOther",ValueLabel="",ValueString="Penicilin" },
				new EFormField { FieldType=EnumEFormFieldType.MedicationList,DbLink="",ValueLabel=JsonConvert.SerializeObject(new EFormMedListLayout { PrefillCol1=false }),
					ValueString=JsonConvert.SerializeObject(new[] { "Ibuprofin","Hydroxyzine","Metformin" }.Select(x => new EFormMed { MedName=x }).ToList()) },
				new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink="problemsOther",ValueLabel="",ValueString="Athsma, Vertigo" } } };
			EForm eFormBoth=new EForm { PatNum=patient.PatNum,Description="Medical history",DateTimeShown=DateTime.Now,ListEFormFields=new List<EFormField> {
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="allergiesNone",ValueLabel="None",ValueString="X" },
				new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink="allergiesOther",ValueLabel="",ValueString="Codeine, Latex" },
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="problemsNone",ValueLabel="None",ValueString="X" },
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="problem:Asthma",ValueLabel="Asthma",ValueString="X" } } };
			Directory.CreateDirectory(folder);
			foreach(int percent in new[] { 100,150 }) {
				WindowRig.Run(() => {
					using FormReconcileProblem formReconcileProblem=new FormReconcileProblem(patient) {
						ListDiseaseDefsNew=new[] { "Hypertension","Asthma" }.Select(x => new DiseaseDef { DiseaseName=x,SnomedCode="",IsNew=true }).ToList(),
						ListDiseasesNew=new[] { 1,2 }.Select(x => new Disease { PatNote="",ProbStatus=ProblemStatus.Active,DateStart=new DateTime(2026,1,x),IsNew=true }).ToList() };
					ReconcileGallery.Draw(formReconcileProblem,Path.Combine(folder,"1-reconcile-problems-"+percent+".png"),percent);
					using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm };
					ReconcileGallery.Draw(formSheetImport,Path.Combine(folder,"2-import-form-"+percent+".png"),percent);
					using FormSheetImport formSheetImportBoth=new FormSheetImport { EFormCur=eFormBoth };
					ReconcileGallery.Draw(formSheetImportBoth,Path.Combine(folder,"3-import-none-and-entry-"+percent+".png"),percent);
				});
			}
			Assert.AreEqual(6,Directory.GetFiles(folder,"*.png").Length);
		}
	}
}

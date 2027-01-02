// The gallery of what a form's import leaves to a person: a name that the practice's list lacks, which goes in as Other (the column Add to List), and a new street beside the chart's old city. Opt-in: OPMS_EFORM_WAITS_GALLERY
// names the folder. It uses nothing that is new, so the same file draws the window of an earlier version. Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class EFormWaitsGallery {
		private const string VARIABLE_FOLDER="OPMS_EFORM_WAITS_GALLERY";

		[TestMethod]
		public void Gallery_ImportWindow() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			ProcDb.Begin();
			Patient patient=Patients.GetPat(PatientT.CreatePatient(suffix:"Waits",lName:"Sample",fName:"Jane").PatNum);
			Patient patientOld=patient.Copy();
			(patient.Address,patient.City,patient.State,patient.Zip,patient.HmPhone)=("1 Example Street","Sampletown","OR","97301","(555) 555-0101");
			Patients.Update(patient,patientOld);
			if(AllergyDefs.GetForName("Other")==null) {
				AllergyDefT.CreateAllergyDef("Other");
			}
			if(DiseaseDefs.GetForName("Other")==null) {
				DiseaseDefs.Insert(new DiseaseDef { DiseaseName="Other",ICD9Code="",Icd10Code="",SnomedCode="" });
				DiseaseDefs.RefreshCache();
			}
			EFormField Make(EnumEFormFieldType fieldType,string dbLink,string value) => new EFormField { FieldType=fieldType,DbLink=dbLink,ValueLabel="",ValueString=value };
			WindowRig.Run(() => {
				foreach(int percent in new[] { 100,150 }) {
					EForm eForm=new EForm { PatNum=patient.PatNum,Description="Medical history",DateTimeShown=DateTime.Now,ListEFormFields=new List<EFormField> {
						Make(EnumEFormFieldType.TextField,"Address","22 Sample Avenue"),Make(EnumEFormFieldType.TextField,"HmPhone","(555) 555-0102"),
						Make(EnumEFormFieldType.TextField,"allergiesOther","Sample pollen"),Make(EnumEFormFieldType.CheckBox,"problem:Example vertigo","X") } };
					using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm };
					ReconcileGallery.Draw(formSheetImport,Path.Combine(folder,"import-other-and-street-"+percent+".png"),percent);
				}
			});
		}
	}
}

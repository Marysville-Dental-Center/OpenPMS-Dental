// PARITY-WEB (docs/specs/parity-web.md, section 5): a rule of decision support loses one condition, and the rules that hold now are read in Medical. On a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Crud=OpenPmsDentalBusiness.Crud;

namespace BPROCTests {
	[TestClass]
	public class DecisionRulesTests {
		private static EhrTrigger MakeRule(string description) {
			return new EhrTrigger { Description=description,ProblemSnomedList="",ProblemIcd9List="",ProblemIcd10List="",ProblemDefNumList="",MedicationNumList="",RxCuiList="",CvxList="",AllergyDefNumList="",DemographicsList="",
				LabLoincList="",VitalLoincList="",Instructions="Synthetic instructions",Bibliography="",Cardinality=MatchCardinality.One };
		}

		[TestMethod]
		public void RemoveCondition_TakesOutThatOneAlone() {
			EhrTrigger ehrTrigger=MakeRule("Synthetic");
			ehrTrigger.ProblemIcd10List=" E11  E119  I10 ";
			ehrTrigger.DemographicsList=" age,>55  gender,Male,Female ";
			EhrTriggers.RemoveCondition(ehrTrigger,nameof(EhrTrigger.ProblemIcd10List),"E11");
			Assert.AreEqual(" E119  I10 ",ehrTrigger.ProblemIcd10List);
			EhrTriggers.RemoveCondition(ehrTrigger,nameof(EhrTrigger.DemographicsList),"age,>55");
			EhrTriggers.RemoveCondition(ehrTrigger,nameof(EhrTrigger.DemographicsList),"gender,Male,Female");
			Assert.AreEqual("",ehrTrigger.DemographicsList);
		}

		[TestMethod]
		public void RuleWindow_RemovesTheConditionSelected_AndSaveStoresIt() {
			ProcDb.Begin();
			DiseaseDef diseaseDef=MakeProblem();
			EhrTrigger ehrTrigger=MakeRule("Synthetic rule");
			ehrTrigger.ProblemDefNumList=" "+diseaseDef.DiseaseDefNum+" ";
			ehrTrigger.DemographicsList=" age,>55 ";
			ehrTrigger.EhrTriggerNum=EhrTriggers.Insert(ehrTrigger);
			List<string> listMessages=WindowRig.Run(() => {
				using FormCdsTriggerEdit formCdsTriggerEdit=new FormCdsTriggerEdit { EhrTriggerCur=ehrTrigger.Copy() };
				Assert.AreNotEqual(IntPtr.Zero,formCdsTriggerEdit.Handle);
				WindowRig.Call(formCdsTriggerEdit,"FormEhrTriggerEdit_Load");
				GridOD grid=WindowRig.Get<GridOD>(formCdsTriggerEdit,"gridMain");
				Assert.AreEqual(2,grid.ListGridRows.Count);
				WindowRig.Call(formCdsTriggerEdit,"butRemoveCondition_Click");//nothing is selected
				Assert.AreEqual(2,grid.ListGridRows.Count);
				grid.SetSelected(0,true);
				WindowRig.Call(formCdsTriggerEdit,"butRemoveCondition_Click");
				Assert.AreEqual("Age>55",grid.ListGridRows.Single().Cells[3].Text);
				WindowRig.Call(formCdsTriggerEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formCdsTriggerEdit.DialogResult);
			});
			StringAssert.Contains(listMessages.Single(),"Please select a condition first.");
			EhrTrigger ehrTriggerStored=EhrTriggers.GetAll().Find(x => x.EhrTriggerNum==ehrTrigger.EhrTriggerNum);
			Assert.AreEqual("| age,>55 |",ehrTriggerStored.ProblemDefNumList+"|"+ehrTriggerStored.DemographicsList+"|");
		}

		private static DiseaseDef MakeProblem() {
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName="Synthetic problem "+Guid.NewGuid().ToString("N").Substring(0,6),ICD9Code="",Icd10Code="",SnomedCode="" };
			diseaseDef.DiseaseDefNum=Crud.DiseaseDefCrud.Insert(diseaseDef);
			Cache.Refresh(InvalidType.Diseases);
			return diseaseDef;
		}

		///<summary>The patient has two active problems that one rule names, and one that is resolved. The rule shows once for each text, and not for the resolved one.</summary>
		[TestMethod]
		public void Medical_ShowsTheRulesThatHoldNow_OrSaysThereIsNone() {
			ProcDb.Begin();
			bool isEhrShown=PrefC.GetBool(PrefName.ShowFeatureEhr);
			DataCore.NonQ("DELETE FROM ehrtrigger");
			DiseaseDef diseaseDef=MakeProblem();
			DiseaseDef diseaseDefResolved=MakeProblem();
			Patient patient=PatientT.CreatePatient(suffix:"Rules",lName:"Sample",fName:"Jane");
			Crud.DiseaseCrud.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,ProbStatus=ProblemStatus.Active,PatNote="" });
			Crud.DiseaseCrud.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDefResolved.DiseaseDefNum,ProbStatus=ProblemStatus.Resolved,PatNote="" });
			long userNum=Security.CurUser.UserNum;
			DataCore.NonQ("DELETE FROM cdspermission WHERE UserNum="+userNum);
			try {
				Prefs.UpdateBool(PrefName.ShowFeatureEhr,true);
				StringAssert.Contains(Press(patient,out _),"You don't have the permission to see decision support.");
				Crud.CDSPermissionCrud.Insert(new CDSPermission { UserNum=userNum,ShowCDS=true,ProblemCDS=true });
				EhrTrigger ehrTrigger=MakeRule("Rule of the resolved one");
				ehrTrigger.ProblemDefNumList=" "+diseaseDefResolved.DiseaseDefNum+" ";
				EhrTriggers.Insert(ehrTrigger);
				StringAssert.Contains(Press(patient,out int countRules),"No rule of the practice holds");
				Assert.AreEqual(0,countRules);
				ehrTrigger=MakeRule("Rule of the active one");
				ehrTrigger.ProblemDefNumList=" "+diseaseDef.DiseaseDefNum+"  "+diseaseDefResolved.DiseaseDefNum+" ";
				EhrTriggers.Insert(ehrTrigger);
				Press(patient,out countRules);
				Assert.AreEqual(1,countRules);
			}
			finally {
				Prefs.UpdateBool(PrefName.ShowFeatureEhr,isEhrShown);
				DataCore.NonQ("DELETE FROM ehrtrigger");
				DataCore.NonQ("DELETE FROM cdspermission WHERE UserNum="+userNum);
			}
		}

		///<summary>Presses the button; the messages, and how many rules its window shows.</summary>
		private static string Press(Patient patient,out int countRules) {
			int count=0;
			bool isShown=false;
			List<string> listMessages=WindowRig.Run(() => {
				using FormMedical formMedical=new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient);
				Assert.AreNotEqual(IntPtr.Zero,formMedical.Handle);
				WindowRig.Call(formMedical,"FormMedical_Load");
				WindowRig.Call(formMedical,"butRulesNow_Click");
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
				while(!WindowRig.Get<Control>(formMedical,"butRulesNow").Enabled || (!isShown && DateTime.Now<dateTimeEnd)) {//what it found shows once it is there
					Application.DoEvents();
					System.Threading.Thread.Sleep(5);
				}
			},form => {
				isShown=true;
				if(form is FormCDSIntervention) {
					count=WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count;
				}
				return false;
			});
			countRules=count;
			return string.Join("|",listMessages);
		}
	}
}

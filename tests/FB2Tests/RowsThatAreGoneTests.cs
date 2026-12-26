// Windows whose row names a patient, a vaccine or a manufacturer that the database no longer has: ordinary in old data. They open and say so. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;
using UnitTestsCore;
using Task=OpenPmsDentalBusiness.Task;

namespace FB2Tests {
	[TestClass]
	public class RowsThatAreGoneTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>A key that no row has.</summary>
		private const long GONE=987654321;

		private static void Run(Action<Userod> action) {
			StaRunner.Run(() => {
				Fb2Db.Begin();
				Userod userod=Fb2Db.LogInWith(EnumPermType.TaskEdit,EnumPermType.EhrMeasureEventEdit,EnumPermType.PatMedicationListEdit,EnumPermType.MedicationDefEdit);
				if(Defs.GetDefsForCategory(DefCat.TaskPriorities,true).Count==0) {
					DefT.CreateDefinition(DefCat.TaskPriorities,"Normal",itemValue:"D");
				}
				action(userod);
			});
		}

		private static T Find<T>(Form form,string name) where T:Control {
			return (T)form.Controls.Find(name,searchAllChildren:true).Single();
		}

		///<summary>Runs a window's Load handler without showing it.</summary>
		private static void Call(Form form,string method) {
			form.GetType().GetMethod(method,FLAGS)!.Invoke(form,new object?[] { form,EventArgs.Empty });
		}

		private static VaccinePat NewVaccine(long patNum,long vaccineDefNum) {
			VaccinePat vaccinePat=new VaccinePat { PatNum=patNum,VaccineDefNum=vaccineDefNum,DateTimeStart=new DateTime(2025,3,4,9,0,0),DateTimeEnd=new DateTime(2025,3,4,9,0,0),LotNumber="",Note="",
				FilledCity="Salem",FilledST="OR",CompletionStatus=VaccineCompletionStatus.Complete };
			vaccinePat.VaccinePatNum=VaccinePats.Insert(vaccinePat);
			return vaccinePat;
		}

		[TestMethod]
		[Timeout(180000)]
		public void ATaskAboutAPatientWhoIsGone_Opens() {
			Run(userod => {
				Task task=new Task { TaskListNum=TaskLists.Insert(new TaskList { Descript="Lab",DateTimeEntry=DateTime.Now }),Descript="Synthetic: call the lab",UserNum=userod.UserNum,DateTimeEntry=DateTime.Today,
					ObjectType=TaskObjectType.Patient,KeyNum=GONE,PriorityDefNum=Defs.GetDefsForCategory(DefCat.TaskPriorities,true).Last().DefNum };
				Tasks.Insert(task);
				using FormTaskEdit formTaskEdit=new FormTaskEdit(Tasks.GetOne(task.TaskNum));
				Call(formTaskEdit,"FormTaskListEdit_Load");
				Assert.AreEqual("(patient deleted) - "+GONE,formTaskEdit.Controls.Find("textObjectDesc",searchAllChildren:true).Single().Text);
				Assert.AreEqual(GONE,formTaskEdit.TaskCur.KeyNum,"the task keeps what it is about");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AVaccineThatIsNotInTheListAnyMore_IsListed_Opens_AndGetsAnotherOne() {
			Run(userod => {
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Vaccine");
				long drugManufacturerNum=DrugManufacturers.Insert(new DrugManufacturer { ManufacturerCode="EXM",ManufacturerName="Example Labs" });
				long vaccineDefNum=VaccineDefs.Insert(new VaccineDef { CVXCode="998",VaccineName="Example vaccine",DrugManufacturerNum=drugManufacturerNum });
				VaccineDefs.Insert(new VaccineDef { CVXCode="998",VaccineName="Without a manufacturer",DrugManufacturerNum=GONE });
				DrugManufacturers.RefreshCache();
				VaccineDefs.RefreshCache();
				VaccinePat vaccinePat=NewVaccine(patient.PatNum,GONE);
				using FormEhrVaccines formEhrVaccines=new FormEhrVaccines { PatCur=patient };
				Call(formEhrVaccines,"FormVaccines_Load");
				Assert.AreEqual("(vaccine deleted)",Find<GridOD>(formEhrVaccines,"gridVaccine").ListGridRows.Single().Cells[1].Text);
				using FormEhrVaccinePatEdit formEhrVaccinePatEdit=new FormEhrVaccinePatEdit { VaccinePatCur=vaccinePat };
				Call(formEhrVaccinePatEdit,"FormVaccinePatEdit_Load");
				Assert.AreEqual("",Find<Control>(formEhrVaccinePatEdit,"textManufacturer").Text);
				System.Windows.Forms.ComboBox comboVaccine=Find<System.Windows.Forms.ComboBox>(formEhrVaccinePatEdit,"comboVaccine");
				Assert.AreEqual(-1,comboVaccine.SelectedIndex);
				List<VaccineDef> listVaccineDefs=VaccineDefs.GetDeepCopy();
				comboVaccine.SelectedIndex=listVaccineDefs.FindIndex(x => x.DrugManufacturerNum==GONE);
				Call(formEhrVaccinePatEdit,"comboVaccine_SelectedIndexChanged");
				Assert.AreEqual("",Find<Control>(formEhrVaccinePatEdit,"textManufacturer").Text);
				comboVaccine.SelectedIndex=listVaccineDefs.FindIndex(x => x.VaccineDefNum==vaccineDefNum);
				Call(formEhrVaccinePatEdit,"comboVaccine_SelectedIndexChanged");
				Assert.AreEqual("EXM - Example Labs",Find<Control>(formEhrVaccinePatEdit,"textManufacturer").Text);
				Call(formEhrVaccinePatEdit,"butSave_Click");
				Assert.AreEqual(vaccineDefNum.ToString(),Fb2Db.Scalar("SELECT VaccineDefNum FROM vaccinepat WHERE VaccinePatNum="+vaccinePat.VaccinePatNum));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AMedicationThatIsNotInTheListAnyMore_IsListed_AndOpens() {
			Run(userod => {
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Medication");
				long medicationNum=Medications.Insert(new Medication { MedName="Example brand",GenericNum=GONE,Notes="" });
				Medications.RefreshCache();
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedicationNum=GONE,PatNote="Of a medication that is gone",MedDescript="",ErxGuid="" });
				MedicationPats.Insert(new MedicationPat { PatNum=patient.PatNum,MedicationNum=medicationNum,PatNote="Of a generic that is gone",MedDescript="",ErxGuid="" });
				using FormMedical formMedical=new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient);
				Call(formMedical,"FormMedical_Load");
				CollectionAssert.AreEquivalent(new[] { "(medication deleted)","Example brand ((medication deleted))" },Find<GridOD>(formMedical,"gridMeds").ListGridRows.Select(x => x.Cells[0].Text).ToArray());
				foreach(MedicationPat medicationPat in MedicationPats.Refresh(patient.PatNum,includeDiscontinued:true)) {
					using FormMedPat formMedPat=new FormMedPat { MedicationPatCur=medicationPat };
					Call(formMedPat,"FormMedPat_Load");
					Assert.AreEqual("(medication deleted)",Find<Control>(formMedPat,"textGenericName").Text);
					Find<Control>(formMedPat,"textPatNote").Text="Two each morning";
					Call(formMedPat,"butSave_Click");
				}
				Assert.AreEqual("2",Fb2Db.Scalar("SELECT COUNT(*) FROM medicationpat WHERE PatNote='Two each morning' AND PatNum="+patient.PatNum));
				using FormMedicationEdit formMedicationEdit=new FormMedicationEdit { MedicationCur=Medications.GetMedication(medicationNum) };
				Call(formMedicationEdit,"MedicationEdit_Load");
				Assert.AreEqual("(medication deleted)",Find<Control>(formMedicationEdit,"textGenericName").Text);
			});
		}

		///<summary>A practice need not have imported the lists of codes that its problems name.</summary>
		private static DiseaseDef NewProblem(string name) {
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName=name,ICD9Code="999.1",Icd10Code="Z99.91",SnomedCode="999000111" };
			diseaseDef.DiseaseDefNum=DiseaseDefs.Insert(diseaseDef);
			DiseaseDefs.RefreshCache();
			return diseaseDef;
		}

		private static EhrTrigger NewTrigger(MatchCardinality matchCardinality) {
			return new EhrTrigger { Description="Example rule",ProblemSnomedList="",ProblemIcd9List="",ProblemIcd10List="",ProblemDefNumList="",MedicationNumList="",RxCuiList="",CvxList="",AllergyDefNumList="",
				DemographicsList="",LabLoincList="",VitalLoincList="",Instructions="",Bibliography="",Cardinality=matchCardinality };
		}

		[TestMethod]
		[Timeout(180000)]
		public void ARuleOfTheDecisionSupport_WithCodesThatAreNotInTheirLists_Opens() {
			Run(userod => {
				DiseaseDef diseaseDef=NewProblem("Example problem");
				EhrTrigger ehrTrigger=NewTrigger(MatchCardinality.One);
				ehrTrigger.ProblemDefNumList=" "+diseaseDef.DiseaseDefNum+"  "+GONE+" ";
				ehrTrigger.ProblemIcd9List=" "+diseaseDef.ICD9Code+" ";
				ehrTrigger.ProblemIcd10List=" "+diseaseDef.Icd10Code+" ";
				ehrTrigger.ProblemSnomedList=" "+diseaseDef.SnomedCode+" ";
				ehrTrigger.RxCuiList=" 99999999 ";
				ehrTrigger.CvxList=" 997 ";
				ehrTrigger.AllergyDefNumList=" "+GONE+" ";
				using FormCdsTriggerEdit formCdsTriggerEdit=new FormCdsTriggerEdit { EhrTriggerCur=ehrTrigger };
				Call(formCdsTriggerEdit,"FormEhrTriggerEdit_Load");
				CollectionAssert.AreEqual(new[] { diseaseDef.DiseaseDefNum.ToString(),GONE.ToString(),"999.1","Z99.91","999000111","99999999","997",GONE.ToString() },
					Find<GridOD>(formCdsTriggerEdit,"gridMain").ListGridRows.Select(x => x.Cells[1].Text).ToArray());
			});
		}

		///<summary>The rule names the problem by its codes also, as the window stores it. Without the list of the codes the rule was never met, and a problem whose definition is gone ended the check.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ARuleOfTheDecisionSupport_IsMetByAProblem_WhoseCodesAreNotInTheirLists() {
			Run(userod => {
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Rule");
				DiseaseDef diseaseDef=NewProblem("Example problem of a rule");
				AllergyDef allergyDef=new AllergyDef { Description="Example allergy of a rule" };
				allergyDef.AllergyDefNum=AllergyDefs.Insert(allergyDef);
				Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote="" });
				Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=GONE,PatNote="" });
				Allergies.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=allergyDef.AllergyDefNum,Reaction="",StatusIsActive=true });
				EhrTrigger ehrTrigger=NewTrigger(MatchCardinality.All);
				ehrTrigger.ProblemDefNumList=" "+diseaseDef.DiseaseDefNum+" ";
				ehrTrigger.ProblemSnomedList=" "+diseaseDef.SnomedCode+" ";
				ehrTrigger.AllergyDefNumList=" "+allergyDef.AllergyDefNum+" ";
				EhrTriggers.Insert(ehrTrigger);
				CDSIntervention cdsIntervention=EhrTriggers.TriggerMatch(allergyDef,patient).Single();
				StringAssert.Contains(cdsIntervention.InterventionMessage,"(Snomed) Example problem of a rule");
				Assert.IsTrue(cdsIntervention.TriggerObjects.Any(x => x.Code==diseaseDef.SnomedCode && x.Description=="Example problem of a rule"));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ReminderRules_OfWhatIsGone_AreListed_AndOpen() {
			Run(userod => {
				Fb2Db.Execute("DELETE FROM reminderrule");
				foreach(EhrCriterion ehrCriterion in new[] { EhrCriterion.Problem,EhrCriterion.Medication,EhrCriterion.Allergy }) {
					ReminderRules.Insert(new ReminderRule { ReminderCriterion=ehrCriterion,CriterionFK=GONE,CriterionValue="",Message="Example" });
				}
				using FormReminderRules formReminderRules=new FormReminderRules();
				Call(formReminderRules,"FormReminderRules_Load");
				CollectionAssert.AreEquivalent(new[] { "Problem = (problem deleted)","Medication = (medication deleted)","Allergy = (allergy deleted)" },
					Find<GridOD>(formReminderRules,"gridMain").ListGridRows.Select(x => x.Cells[0].Text).ToArray());
				foreach(ReminderRule reminderRule in ReminderRules.SelectAll()) {
					using FormReminderRuleEdit formReminderRuleEdit=new FormReminderRuleEdit { ReminderRuleCur=reminderRule };
					Call(formReminderRuleEdit,"FormReminderRuleEdit_Load");
					StringAssert.EndsWith(Find<Control>(formReminderRuleEdit,"textCriterionFK").Text," deleted)");
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AVaccineMessage_SaysWhichVaccineIsMissing() {
			Run(userod => {
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Message");
				VaccinePat vaccinePat=NewVaccine(patient.PatNum,GONE);
				vaccinePat.AdministeredAmt=1;
				vaccinePat.DrugUnitNum=GONE;
				StringAssert.Contains(EhrVXU.Validate(patient,new List<VaccinePat> { vaccinePat }),"was deleted from the list of vaccines");
				long vaccineDefNum=VaccineDefs.Insert(new VaccineDef { CVXCode="998",VaccineName="Example vaccine",DrugManufacturerNum=GONE });
				vaccinePat.VaccineDefNum=vaccineDefNum;
				string errors=EhrVXU.Validate(patient,new List<VaccinePat> { vaccinePat });
				StringAssert.Contains(errors,"Missing manufacturer for vaccine 'Example vaccine'");
				StringAssert.Contains(errors,"Drug unit invalid UCUM code");
			});
		}
	}
}

// The chart and clinical windows against a scratch database (BUGS-CHART; docs/specs/api-chart-clinical.md, section 9): allergies, reconciled medications, problem
// definitions, screenings, evaluations, labs, amendments, imports and prescriptions. The windows are built in memory and never shown. The Perio Chart's are in
// tests/FB2Tests/PerioSaveTests.cs. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.Bridges;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ClinicalBugsDbTests {
		private static readonly DateTime _dateYesterday=DateTime.Today.AddDays(-1);

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static string Unique(string name) {
			return name+" "+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		private static long NewPatient() {
			return PatientT.CreatePatient(suffix:"Clin",lName:"Sample",fName:"Jane").PatNum;
		}

		private static void Load(Form form,string method) {
			Assert.AreNotEqual(IntPtr.Zero,form.Handle);
			WindowRig.Call(form,method);
		}

		private static string Scalar(string command) {
			return DataCore.GetScalar(command);
		}

		#region Allergies (bug 1)
		[TestMethod]
		public void Allergy_WithAHiddenDefinition_KeepsItWhenSaved() {
			long patNum=NewPatient();
			AllergyDefT.CreateAllergyDef("AAA first in the list");
			AllergyDef allergyDef=AllergyDefT.CreateAllergyDef(Unique("Latex"),isHidden:true);
			Allergy allergy=AllergyT.CreateAllergy(patNum,allergyDef.AllergyDefNum,"Rash");
			WindowRig.Run(() => {
				using FormAllergyEdit formAllergyEdit=new FormAllergyEdit { AllergyCur=allergy };
				Load(formAllergyEdit,"FormAllergyEdit_Load");
				WindowRig.Get<Control>(formAllergyEdit,"textReaction").Text="Hives";
				WindowRig.Call(formAllergyEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formAllergyEdit.DialogResult);
			});
			Allergy allergyDb=Allergies.GetAll(patNum,true).Single();
			Assert.AreEqual(allergyDef.AllergyDefNum,allergyDb.AllergyDefNum);
			Assert.AreEqual("Hives",allergyDb.Reaction);
		}

		///<summary>A definition that no longer exists is not replaced by the first one either: Save asks.</summary>
		[TestMethod]
		public void Allergy_WithoutItsDefinition_AsksForOne() {
			long patNum=NewPatient();
			AllergyDefT.CreateAllergyDef("AAA first in the list");
			Allergy allergy=AllergyT.CreateAllergy(patNum,987654321);
			List<string> listMessages=WindowRig.Run(() => {
				using FormAllergyEdit formAllergyEdit=new FormAllergyEdit { AllergyCur=allergy };
				Load(formAllergyEdit,"FormAllergyEdit_Load");
				WindowRig.Call(formAllergyEdit,"butSave_Click");
			});
			StringAssert.Contains(listMessages.Single(),"select an allergy");
			Assert.AreEqual(987654321,Allergies.GetAll(patNum,true).Single().AllergyDefNum);
		}
		#endregion Allergies (bug 1)

		#region Medications (bugs 2, 23, 29)
		private static MedicationPat NewMedicationPat(long patNum,Medication? medication,string descript="",long rxCui=0,DateTime dateStop=default) {
			MedicationPat medicationPat=new MedicationPat { PatNum=patNum,MedicationNum=medication==null ? 0 : medication.MedicationNum,MedDescript=descript,PatNote="",RxCui=rxCui,
				DateStop=dateStop };
			MedicationPats.Insert(medicationPat);
			return medicationPat;
		}

		///<summary>One from eRx that is not in the medication list: the window opens, shows its own description, and keeps it.</summary>
		[TestMethod]
		public void Reconcile_AMedicationNotInTheMedicationList_IsShownAndKept() {
			Patient patient=Patients.GetPat(NewPatient());
			NewMedicationPat(patient.PatNum,null,"From eRx",rxCui:777002);
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=new List<MedicationPat>() };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				Assert.AreEqual("From eRx",WindowRig.Get<GridOD>(formReconcileMedication,"gridMedExisting").ListGridRows[0].Cells[3].Text);
				WindowRig.Call(formReconcileMedication,"butSave_Click");
			});
			Assert.AreEqual(1,MedicationPats.Refresh(patient.PatNum,false).Count);
		}

		///<summary>With and without an RxNorm code, and one that ends later: Save without a change stops none.</summary>
		[TestMethod]
		public void Reconcile_MedicationsKeptInTheList_AreNotStopped() {
			Patient patient=Patients.GetPat(NewPatient());
			NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("Without code")));
			NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("With code"),"777001"),rxCui:777001);
			NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("Ends later")),dateStop:DateTime.Today.AddDays(5));
			Medications.RefreshCache();
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=new List<MedicationPat>() };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				WindowRig.Call(formReconcileMedication,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formReconcileMedication.DialogResult);
			});
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patient.PatNum,true);
			Assert.AreEqual(3,listMedicationPats.Count);
			CollectionAssert.AreEquivalent(new[] { 1,1,DateTime.Today.AddDays(5).Year },listMedicationPats.Select(x => x.DateStop.Year).ToList());
		}

		///<summary>Bug 23 too: stopped as of yesterday, so it is not active today.</summary>
		[TestMethod]
		public void Reconcile_AMedicationRemovedFromTheList_IsStoppedAtOnce() {
			Patient patient=Patients.GetPat(NewPatient());
			MedicationPat medicationPatKept=NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("Kept")));
			MedicationPat medicationPatRemoved=NewMedicationPat(patient.PatNum,MedicationT.CreateMedication(Unique("Removed")));
			Medications.RefreshCache();
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(patient) { ListMedicationPatsNew=new List<MedicationPat>() };
				Load(formReconcileMedication,"FormReconcileMedication_Load");
				WindowRig.Get<List<MedicationPat>>(formReconcileMedication,"_listMedicationPatsReconcile").RemoveAll(x => x.MedicationPatNum==medicationPatRemoved.MedicationPatNum);
				WindowRig.Call(formReconcileMedication,"butSave_Click");
			});
			Assert.AreEqual(_dateYesterday,MedicationPats.GetOne(medicationPatRemoved.MedicationPatNum).DateStop);
			Assert.IsFalse(MedicationPats.IsMedActive(MedicationPats.GetOne(medicationPatRemoved.MedicationPatNum)));
			Assert.AreEqual(medicationPatKept.MedicationPatNum,MedicationPats.Refresh(patient.PatNum,false).Single().MedicationPatNum);
		}

		[TestMethod]
		public void ReconciledList_KeepsByItsRow_ElseByCodeAndMedication() {
			MedicationPat medicationPat=new MedicationPat { MedicationPatNum=5,MedicationNum=7,RxCui=100 };
			MedicationPat medicationPatNoCode=new MedicationPat { MedicationPatNum=6,MedicationNum=8 };
			List<MedicationPat> listReconciled=new List<MedicationPat> { new MedicationPat { MedicationNum=7,RxCui=100 },new MedicationPat { MedicationNum=8 } };
			Assert.IsTrue(MedicationPats.IsInReconciledList(medicationPat,listReconciled));
			Assert.IsFalse(MedicationPats.IsInReconciledList(medicationPatNoCode,listReconciled),"No code is not a code they share.");
			Assert.IsTrue(MedicationPats.IsInReconciledList(medicationPatNoCode,new List<MedicationPat> { medicationPatNoCode.Clone() }));
			Assert.IsFalse(MedicationPats.IsInReconciledList(medicationPat,new List<MedicationPat> { new MedicationPat { MedicationNum=9,RxCui=100 } }));
		}

		[TestMethod]
		public void MedicationImport_IsADuplicateOnlyOfOneRow() {
			string nameA=Unique("Alpha");
			string nameB=Unique("Beta");
			Medication medicationA=MedicationT.CreateMedication(nameA,"777101",isGeneric:true);
			Medication medicationB=MedicationT.CreateMedication(nameB,"777102",isGeneric:true);
			List<Medication> listExisting=new List<Medication> { medicationA,medicationB };
			listExisting.ForEach(x => x.Notes="");
			List<Medication> listImport=new List<Medication> {
				new Medication { MedName=nameA,GenericName=nameB,RxCui=777102,Notes="" },//name, generic and code are each there, on two rows
				new Medication { MedName=nameA,GenericName=nameA,RxCui=777101,Notes="" },//A itself
				new Medication { MedName=nameB,GenericName="",RxCui=777102,Notes="" },//B itself, its generic not named
			};
			Assert.AreEqual(1,MedicationL.ImportMedications(listImport,listExisting));
			Assert.AreEqual("2",Scalar("SELECT COUNT(*) FROM medication WHERE MedName='"+nameA+"'"));
			Assert.AreEqual(medicationB.MedicationNum.ToString(),Scalar("SELECT GenericNum FROM medication WHERE MedName='"+nameA+"' AND RxCui=777102"));
			Assert.AreEqual(0,MedicationL.ImportMedications(new List<Medication> { new Medication { MedName=nameA,GenericName=nameB,RxCui=777102,Notes="" } },listExisting),
				"The one just added.");
		}
		#endregion Medications (bugs 2, 23, 29)

		#region Problem definitions (bugs 3, 4, 6, 18)
		[TestMethod]
		public void ProblemDefinition_WithoutThePermission_CannotBeDeleted() {
			DiseaseDef diseaseDef=DiseaseDefT.CreateDiseaseDef(Unique("Problem"));
			Userod userodWas=Security.CurUser;
			WindowRig.Run(() => {
				Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup(Unique("Clinical group")) });
				try {
					using FormDiseaseDefEdit formDiseaseDefEdit=new FormDiseaseDefEdit(diseaseDef);
					Load(formDiseaseDefEdit,"FormDiseaseDefEdit_Load");
					Assert.IsFalse(WindowRig.Get<OpenPmsDental.UI.Button>(formDiseaseDefEdit,"butDelete").Enabled);
				}
				finally {
					Security.CurUser=userodWas;
				}
				using FormDiseaseDefEdit formDiseaseDefEditAllowed=new FormDiseaseDefEdit(diseaseDef);
				Load(formDiseaseDefEditAllowed,"FormDiseaseDefEdit_Load");
				Assert.IsTrue(WindowRig.Get<OpenPmsDental.UI.Button>(formDiseaseDefEditAllowed,"butDelete").Enabled);
				using FormDiseaseDefEdit formDiseaseDefEditSheet=new FormDiseaseDefEdit(diseaseDef,isSheetField:true);
				Load(formDiseaseDefEditSheet,"FormDiseaseDefEdit_Load");
				Assert.IsFalse(WindowRig.Get<OpenPmsDental.UI.Button>(formDiseaseDefEditSheet,"butDelete").Enabled);
			});
		}

		[TestMethod]
		public void ProblemDefinition_APickedCode_GoesInWithSaveOnly() {
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName="Asthma",ICD9Code="1",Icd10Code="2",SnomedCode="3" };
			WindowRig.Run(() => {
				using FormDiseaseDefEdit formDiseaseDefEdit=new FormDiseaseDefEdit(diseaseDef);
				Load(formDiseaseDefEdit,"FormDiseaseDefEdit_Load");
				WindowRig.Set(formDiseaseDefEdit,"_icd9Code","11");
				WindowRig.Set(formDiseaseDefEdit,"_icd10Code","22");
				WindowRig.Set(formDiseaseDefEdit,"_snomedCode","33");
				Assert.AreEqual("1 2 3",diseaseDef.ICD9Code+" "+diseaseDef.Icd10Code+" "+diseaseDef.SnomedCode);
				WindowRig.Call(formDiseaseDefEdit,"butSave_Click");
				Assert.AreEqual("11 22 33",diseaseDef.ICD9Code+" "+diseaseDef.Icd10Code+" "+diseaseDef.SnomedCode);
			});
		}

		[TestMethod]
		public void Problems_PickedFromAFilteredList_TestsTheCodeOfTheOnePicked() {
			string nameFirst=Unique("AAA");
			string namePicked=Unique("ZZZ");
			DataCore.NonQ("UPDATE diseasedef SET ItemOrder=ItemOrder+1");
			DiseaseDefs.Insert(new DiseaseDef { DiseaseName=nameFirst,ICD9Code="",Icd10Code="",SnomedCode="notacode",ItemOrder=0 });
			DiseaseDefs.Insert(new DiseaseDef { DiseaseName=namePicked,ICD9Code="",Icd10Code="",SnomedCode="",ItemOrder=5000 });
			DiseaseDefs.RefreshCache();
			BoxStop Pick(string name) {
				return BoxlessWindow.Run(() => {
					using FormDiseaseDefs formDiseaseDefs=new FormDiseaseDefs { IsSelectionMode=true };
					Load(formDiseaseDefs,"FormDiseaseDefs_Load");
					Assert.AreEqual(nameFirst,WindowRig.Get<List<DiseaseDef>>(formDiseaseDefs,"_listDiseaseDefs")[0].DiseaseName);
					WindowRig.Get<Control>(formDiseaseDefs,"textDescript").Text=name;
					WindowRig.Call(formDiseaseDefs,"FillGrid");
					GridOD gridMain=WindowRig.Get<GridOD>(formDiseaseDefs,"gridMain");
					Assert.AreEqual(1,gridMain.ListGridRows.Count);
					gridMain.SetSelected(0,true);
					WindowRig.Call(formDiseaseDefs,"butOK_Click");
					Assert.AreEqual(DialogResult.OK,formDiseaseDefs.DialogResult);
				});
			}
			Assert.AreEqual(BoxStop.None,Pick(namePicked),"Its code is fine; the first one's is not asked about.");
			Assert.AreEqual(BoxStop.OtherBox,Pick(nameFirst),"Its own code is not valid.");
		}

		[TestMethod]
		public void PaperlessTechnology_AnUnknownProblem_GoesInTheNoteOnly() {
			long patNum=NewPatient();
			string name=Unique("Problem");
			DiseaseDefT.CreateDiseaseDef(name);
			Assert.AreEqual("Disease: Not in the list, mild\r\n",PaperlessTechnology.ImportProblem(patNum,"Not in the list","mild"));
			Assert.AreEqual(0,Diseases.Refresh(patNum).Count);
			Assert.AreEqual("",PaperlessTechnology.ImportProblem(patNum,name,"mild"));
			Assert.AreEqual("",PaperlessTechnology.ImportProblem(patNum,name,"worse"));
			Assert.AreEqual("mild  worse",Diseases.Refresh(patNum).Single().PatNote);
		}

		///<summary>Problems that came in with the list and one of the patient's own, more rows than the patient has problems.</summary>
		[TestMethod]
		public void ReconcileProblems_AddingBackAProblem_LooksAtTheReconciledList() {
			Patient patient=Patients.GetPat(NewPatient());
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName=Unique("Own"),ICD9Code="",Icd10Code="",SnomedCode=Unique("s") };
			DiseaseDefs.Insert(diseaseDef);
			DiseaseDefs.RefreshCache();
			Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote="" });
			WindowRig.Run(() => {
				using FormReconcileProblem formReconcileProblem=new FormReconcileProblem(patient);
				formReconcileProblem.ListDiseasesNew=new List<Disease> { new Disease { IsNew=true },new Disease { IsNew=true } };
				formReconcileProblem.ListDiseaseDefsNew=new List<DiseaseDef> { new DiseaseDef { DiseaseName="New 1",SnomedCode="n1",IsNew=true },
					new DiseaseDef { DiseaseName="New 2",SnomedCode="n2",IsNew=true } };
				Load(formReconcileProblem,"FormReconcileProblem_Load");
				List<Disease> listReconcile=WindowRig.Get<List<Disease>>(formReconcileProblem,"_listDiseasesReconcile");
				listReconcile.RemoveAll(x => !x.IsNew);
				Assert.AreEqual(2,listReconcile.Count);
				WindowRig.Get<GridOD>(formReconcileProblem,"gridProbExisting").SetSelected(0,true);
				WindowRig.Call(formReconcileProblem,"butAddExist_Click");
				Assert.AreEqual(3,listReconcile.Count);
			});
		}
		#endregion Problem definitions (bugs 3, 4, 6, 18)

		#region Screenings (bug 12)
		private static OpenPmsDentalBusiness.Screen NewScreen(long screenGroupNum) {
			OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroupNum,ScreenGroupOrder=4,Age=9,Birthdate=new DateTime(2017,3,1),
				Gender=PatientGender.Female,GradeLevel=PatientGrade.Fourth,Comments="First child" };
			Screens.Insert(screen);
			return screen;
		}

		[TestMethod]
		public void Screening_DeleteInANewOne_LeavesTheOneBefore() {
			ScreenGroup screenGroup=new ScreenGroup { Description=Unique("School") };
			ScreenGroups.Insert(screenGroup);
			NewScreen(screenGroup.ScreenGroupNum);
			WindowRig.Run(() => {
				using FormScreenEdit formScreenEdit=new FormScreenEdit { IsNew=true,ScreenGroupCur=screenGroup };
				formScreenEdit.ScreenCur=Screens.GetScreensForGroup(screenGroup.ScreenGroupNum)[0].Copy();//with its number: as the group's window gave it
				Load(formScreenEdit,"FormScreenEdit_Load");
				WindowRig.Call(formScreenEdit,"butDelete_Click");
				Assert.AreEqual(DialogResult.Cancel,formScreenEdit.DialogResult);
			});
			Assert.AreEqual(1,Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Count);
		}

		[TestMethod]
		public void Screening_TheNextOne_IsACopyOfItsOwn_WithThePatientsOwnData() {
			OpenPmsDentalBusiness.Screen screenBefore=NewScreen(1);
			OpenPmsDentalBusiness.Screen screen=Screens.CreateNext(new List<OpenPmsDentalBusiness.Screen> { screenBefore });
			Assert.AreEqual(0,screen.ScreenNum);
			Assert.AreEqual(5,screen.ScreenGroupOrder);
			Assert.AreEqual(4,screenBefore.ScreenGroupOrder);
			Assert.AreEqual("First child",screen.Comments,"It remembers the last one.");
			Screens.SetFromPatient(screen,new Patient { Gender=PatientGender.Male,GradeLevel=PatientGrade.First });
			Assert.AreEqual(0,screen.Age,"Not the last child's.");
			Assert.AreEqual(DateTime.MinValue,screen.Birthdate);
			Assert.AreEqual(PatientGrade.First,screen.GradeLevel);
			Screens.SetFromPatient(screen,new Patient { Birthdate=DateTime.Today.AddYears(-8) });
			Assert.AreEqual(8,screen.Age);
			Assert.AreEqual(PatientGrade.Unknown,screen.GradeLevel);
			Assert.AreEqual(1,Screens.CreateNext(new List<OpenPmsDentalBusiness.Screen>()).ScreenGroupOrder);
		}

		///<summary>The next child's sheet, or the sheet changed later: the age is the sheet's, not the one before.</summary>
		[TestMethod]
		public void ScreeningFromASheet_TheAgeIsTheSheets() {
			OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen { ScreenGroupNum=1 };
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.Screening,Parameters=new List<SheetParameter> { new SheetParameter(true,"ScreenGroupNum") { ParamValue=1L } } };
			SheetField sheetFieldAge=new SheetField { FieldName="Age",FieldValue="9" };
			SheetField sheetFieldBirthdate=new SheetField { FieldName="Birthdate",FieldValue="" };
			sheet.SheetFields=new List<SheetField> { sheetFieldBirthdate,sheetFieldAge };
			Screens.CreateScreenFromSheet(sheet,screen);
			Assert.AreEqual(9,screen.Age);
			sheetFieldAge.FieldValue="6";
			Screens.CreateScreenFromSheet(sheet,screen);
			Assert.AreEqual(6,Screens.GetOne(screen.ScreenNum).Age);
			sheetFieldAge.FieldValue="";
			sheetFieldBirthdate.FieldValue=DateTime.Today.AddYears(-7).ToShortDateString();
			Screens.CreateScreenFromSheet(sheet,screen);
			Assert.AreEqual(7,Screens.GetOne(screen.ScreenNum).Age);
		}
		#endregion Screenings (bug 12)

		#region Evaluations (bugs 14, 16)
		private static EvaluationDef NewEvaluationDef() {
			EvaluationDef evaluationDef=new EvaluationDef { EvalTitle=Unique("Prep") };
			evaluationDef.GradingScaleNum=GradingScales.Insert(new GradingScale { ScaleType=EnumScaleType.Percentage,Description=Unique("Percent") });
			evaluationDef.SchoolCourseNum=SchoolCourses.Insert(new SchoolCourse { CourseID=Unique("C"),Descript="Course" });
			SchoolCourses.RefreshCache();
			evaluationDef.EvaluationDefNum=EvaluationDefs.Insert(evaluationDef);
			EvaluationCriterionDefs.Insert(new EvaluationCriterionDef { EvaluationDefNum=evaluationDef.EvaluationDefNum,CriterionDescript="Margins",
				GradingScaleNum=evaluationDef.GradingScaleNum });
			return evaluationDef;
		}

		private static long NewProvider(string abbr) {
			long provNum=ProviderT.CreateProvider(abbr);
			Cache.Refresh(InvalidType.Providers);
			return provNum;
		}

		private static Evaluation NewEvaluation(EvaluationDef evaluationDef,long provNum,bool isNew) {
			return new Evaluation { IsNew=isNew,DateEval=DateTime.Today,EvalTitle=evaluationDef.EvalTitle,GradingScaleNum=evaluationDef.GradingScaleNum,InstructNum=provNum,
				SchoolCourseNum=evaluationDef.SchoolCourseNum,StudentNum=provNum,OverallGradeShowing=isNew ? "" : "0" };
		}

		private static string CountEvaluations(EvaluationDef evaluationDef) {
			return Scalar("SELECT COUNT(*) FROM evaluation WHERE EvalTitle='"+evaluationDef.EvalTitle+"'");
		}

		[TestMethod]
		public void Evaluation_CancelledWhenNew_IsNotStored_AndSavedOnceWithItsRows() {
			long provNum=NewProvider("ClinIns");
			EvaluationDef evaluationDef=NewEvaluationDef();
			string countCriterions=Scalar("SELECT COUNT(*) FROM evaluationcriterion");
			WindowRig.Run(() => {
				foreach(bool isSaved in new[] { false,true }) {
					List<EvaluationCriterion> listEvaluationCriterions=new List<EvaluationCriterion> { new EvaluationCriterion { CriterionDescript="Margins",
						GradingScaleNum=evaluationDef.GradingScaleNum,GradeShowing="80",GradeNumber=80,Notes="" } };
					using FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(NewEvaluation(evaluationDef,provNum,isNew:true),listEvaluationCriterions);
					Load(formEvaluationEdit,"FormEvaluationEdit_Load");
					if(!isSaved) {
						WindowRig.Call(formEvaluationEdit,"butDelete_Click");
						Assert.AreEqual(DialogResult.Cancel,formEvaluationEdit.DialogResult);
						Assert.AreEqual("0",CountEvaluations(evaluationDef));
						Assert.AreEqual(countCriterions,Scalar("SELECT COUNT(*) FROM evaluationcriterion"));
						continue;
					}
					WindowRig.Call(formEvaluationEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formEvaluationEdit.DialogResult);
				}
			});
			Assert.AreEqual("1",CountEvaluations(evaluationDef));
			Assert.AreEqual("80",Scalar("SELECT OverallGradeNumber FROM evaluation WHERE EvalTitle='"+evaluationDef.EvalTitle+"'"));
			Assert.AreEqual("80",Scalar("SELECT GradeNumber FROM evaluationcriterion INNER JOIN evaluation USING(EvaluationNum) WHERE EvalTitle='"+evaluationDef.EvalTitle+"'"));
		}

		///<summary>Bug 16 through the list the user picks from: its window is closed without a save.</summary>
		[TestMethod]
		public void Evaluation_PickedAndClosed_IsNotStored() {
			long provNum=NewProvider("ClinIn2");
			EvaluationDef evaluationDef=NewEvaluationDef();
			WindowRig.Run(() => {
				long provNumWas=Security.CurUser.ProvNum;
				Security.CurUser.ProvNum=provNum;
				try {
					using FormEvaluationDefs formEvaluationDefs=new FormEvaluationDefs { IsSelectionMode=true };
					Load(formEvaluationDefs,"FormEvaluationDefs_Load");
					GridOD gridMain=WindowRig.Get<GridOD>(formEvaluationDefs,"gridMain");
					gridMain.SetSelected(gridMain.ListGridRows.ToList().FindIndex(x => x.Cells[1].Text==evaluationDef.EvalTitle),true);
					WindowRig.Call(formEvaluationDefs,"CopyDefToEvaluation");
				}
				finally {
					Security.CurUser.ProvNum=provNumWas;
				}
			});
			Assert.AreEqual("0",CountEvaluations(evaluationDef));
		}

		[TestMethod]
		public void Evaluation_ATypedGradeNumber_IsSaved_AndShownAgain() {
			long provNum=NewProvider("ClinIn3");
			Evaluation evaluation=NewEvaluation(NewEvaluationDef(),provNum,isNew:false);
			Evaluations.Insert(evaluation);
			WindowRig.Run(() => {
				using(FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum))) {
					Load(formEvaluationEdit,"FormEvaluationEdit_Load");
					WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumberOverride").Text="95";
					WindowRig.Call(formEvaluationEdit,"butSave_Click");
				}
				Assert.AreEqual(95,Evaluations.GetOne(evaluation.EvaluationNum).OverallGradeNumber);
				using FormEvaluationEdit formEvaluationEditAgain=new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum));
				Load(formEvaluationEditAgain,"FormEvaluationEdit_Load");
				Assert.AreEqual("95",WindowRig.Get<Control>(formEvaluationEditAgain,"textGradeNumberOverride").Text);
			});
		}

		///<summary>The database rounds a grade like 83.33333: that is not a grade somebody typed, so it goes on following the criteria.</summary>
		[TestMethod]
		public void Evaluation_AGradeTheDatabaseRounded_IsNoTypedGrade() {
			long provNum=NewProvider("ClinIn4");
			Evaluation evaluation=NewEvaluation(NewEvaluationDef(),provNum,isNew:false);
			List<EvaluationCriterion> listEvaluationCriterions=new[] { 80f,85f,85f }.Select(x => new EvaluationCriterion { CriterionDescript="Row",
				GradingScaleNum=evaluation.GradingScaleNum,GradeNumber=x,GradeShowing=x.ToString(),Notes="" }).ToList();
			Evaluations.InsertWithCriterions(evaluation,listEvaluationCriterions);
			WindowRig.Run(() => {
				for(int i=0;i<2;i++) {
					using FormEvaluationEdit formEvaluationEdit=new FormEvaluationEdit(Evaluations.GetOne(evaluation.EvaluationNum));
					Load(formEvaluationEdit,"FormEvaluationEdit_Load");
					WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumberOverride").Text=i==0 ? "" : WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumberOverride").Text;
					Assert.AreEqual("",WindowRig.Get<Control>(formEvaluationEdit,"textGradeNumberOverride").Text);
					WindowRig.Call(formEvaluationEdit,"butSave_Click");
				}
			});
			Assert.AreEqual(83.33333f,Evaluations.GetOne(evaluation.EvaluationNum).OverallGradeNumber,0.001f);
			Assert.IsTrue(Evaluations.IsGradeNumberOverridden(83.33333f,83.4f));
			Assert.IsTrue(Evaluations.IsGradeNumberOverridden(0,1));
		}
		#endregion Evaluations (bugs 14, 16)

		#region Labs and amendments (bugs 19, 21)
		[TestMethod]
		public void Lab_OnlyAnOlderResultIsRefused() {
			Assert.IsTrue(EhrLabs.IsOlderResult("20260301100000-0800","20260302100000-0800"));
			Assert.IsFalse(EhrLabs.IsOlderResult("20260302100000-0800","20260301100000-0800"));
			Assert.IsFalse(EhrLabs.IsOlderResult("20260301100000-0800","20260301100000-0800"),"The same one again.");
			Assert.IsFalse(EhrLabs.IsOlderResult("20260301080000-0800","20260301100000-0500"),"An hour later, in another time zone.");
			Assert.IsTrue(EhrLabs.IsOlderResult("20260228","20260301100000.1234-0800"));
			Assert.IsFalse(EhrLabs.IsOlderResult("202604","20260301100000"));
			Assert.IsTrue(EhrLabs.IsOlderResult("","20260301"));
			Assert.IsFalse(EhrLabs.IsOlderResult("20260301",""));
			Assert.IsFalse(EhrLabs.IsOlderResult(null!,null!));
			Assert.IsFalse(EhrLabs.IsOlderResult("20269999","20260301"),"Not a date: as text.");
		}

		///<summary>The numbers come from the lab's message and are values, not SQL.</summary>
		[TestMethod]
		public void Lab_ItsNumberIsAValue() {
			string root=Unique("root");
			EhrLab ehrLab=new EhrLab { PatNum=1,PlacerOrderNum="O'Neil 1",PlacerOrderUniversalID=root };
			EhrLabs.Insert(ehrLab);
			Assert.AreEqual(ehrLab.EhrLabNum,EhrLabs.GetByGUID(root,"O'Neil 1").EhrLabNum);
			Assert.IsNull(EhrLabs.GetByGUID(root,"x' OR '1'='1"));
		}

		[TestMethod]
		public void Amendment_TheDatesFilledInByThemselves_AreKept() {
			DateTime dateTimeNow=new DateTime(2026,12,22,9,30,0);
			DateTime dateTimeTyped=new DateTime(2026,12,1);
			EhrAmendment ehrAmendment=new EhrAmendment { IsNew=true };
			EhrAmendments.SetStatusAndDates(ehrAmendment,YN.Unknown,DateTime.MinValue,DateTime.MinValue,dateTimeNow);
			Assert.AreEqual((dateTimeNow,DateTime.MinValue,YN.Unknown),(ehrAmendment.DateTRequest,ehrAmendment.DateTAcceptDeny,ehrAmendment.IsAccepted));
			ehrAmendment.IsNew=false;
			EhrAmendments.SetStatusAndDates(ehrAmendment,YN.Yes,dateTimeTyped,DateTime.MinValue,dateTimeNow);
			Assert.AreEqual((dateTimeTyped,dateTimeNow,YN.Yes),(ehrAmendment.DateTRequest,ehrAmendment.DateTAcceptDeny,ehrAmendment.IsAccepted));
			EhrAmendments.SetStatusAndDates(ehrAmendment,YN.No,dateTimeTyped,dateTimeTyped,dateTimeNow);
			Assert.AreEqual(dateTimeTyped,ehrAmendment.DateTAcceptDeny,"What was typed goes first.");
			EhrAmendments.SetStatusAndDates(ehrAmendment,YN.No,DateTime.MinValue,DateTime.MinValue,dateTimeNow);
			Assert.AreEqual((DateTime.MinValue,DateTime.MinValue),(ehrAmendment.DateTRequest,ehrAmendment.DateTAcceptDeny),"Cleared by the user, nothing new.");
		}

		[TestMethod]
		public void AmendmentWindow_ANewOne_GetsItsRequestDate() {
			EhrAmendment ehrAmendment=new EhrAmendment { PatNum=NewPatient(),IsNew=true };
			EhrAmendments.Insert(ehrAmendment);
			WindowRig.Run(() => {
				using FormEhrAmendmentEdit formEhrAmendmentEdit=new FormEhrAmendmentEdit(ehrAmendment);
				Load(formEhrAmendmentEdit,"FormEhrAmendmentEdit_Load");
				WindowRig.Get<System.Windows.Forms.ComboBox>(formEhrAmendmentEdit,"comboSource").SelectedIndex=0;
				WindowRig.Get<Control>(formEhrAmendmentEdit,"textSourceName").Text="Example";
				WindowRig.Get<Control>(formEhrAmendmentEdit,"textDescription").Text="Change";
				WindowRig.Call(formEhrAmendmentEdit,"butSave_Click");
			});
			Assert.AreEqual(DateTime.Today,EhrAmendments.GetOne(ehrAmendment.EhrAmendmentNum).DateTRequest.Date);
		}
		#endregion Labs and amendments (bugs 19, 21)

		#region Orthodontic chart (bugs 28, 54)
		///<summary>A trigger notes who holds the chart at the moment the cell is written.</summary>
		[TestMethod]
		public void OrthoChart_Save_WritesBeforeTheLockIsGivenBack() {
			long patNum=NewPatient();
			DataCore.NonQ("CREATE TABLE clinicallock (UserNum bigint NOT NULL) ENGINE=MyISAM");
			DataCore.NonQ("CREATE TRIGGER clinicallock_ins BEFORE INSERT ON orthochart FOR EACH ROW INSERT INTO clinicallock SELECT UserNumOrthoLocked FROM patientnote WHERE PatNum="
				+patNum);
			try {
				WindowRig.Run(() => {
					using FormOrthoChart formOrthoChart=new FormOrthoChart(Patients.GetPat(patNum));
					Load(formOrthoChart,"FormOrthoChart_Load");
					WindowRig.Set(formOrthoChart,"_listDisplayFieldsOrth",new List<DisplayField> { new DisplayField { Description="Bite" } });
					OrthoChartRow orthoChartRow=WindowRig.Get<List<OrthoChartRow>>(formOrthoChart,"_listOrthoChartRows").Single();
					orthoChartRow.ListOrthoCharts=new List<OrthoChart> { new OrthoChart { PatNum=patNum,OrthoChartRowNum=orthoChartRow.OrthoChartRowNum,FieldName="Bite",
						FieldValue="Closed",DateService=DateTime.Today } };
					WindowRig.Set(formOrthoChart,"_hasChanged",true);
					WindowRig.Call(formOrthoChart,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formOrthoChart.DialogResult);
				});
				Assert.AreEqual(Security.CurUser.UserNum.ToString(),Scalar("SELECT UserNum FROM clinicallock"));
				Assert.AreEqual(0,PatientNotes.GetUserNumOrthoLocked(patNum));
			}
			finally {
				DataCore.NonQ("DROP TRIGGER IF EXISTS clinicallock_ins");
				DataCore.NonQ("DROP TABLE clinicallock");
			}
		}

		///<summary>Two rows of one day, the first unsigned, the second signed, each entered by the signed-in user or by another person. The signed-in user has Ortho Chart Edit (same user,
		///signed) alone. actionBefore runs once the window shows them; then the second row's cell is changed. Returns the second row and what was shown.</summary>
		private static (OrthoChartRow orthoChartRow,List<string> listMessages) ChangeTheSecondRow(bool isFirstMine,bool isSecondMine,Action<FormOrthoChart,long> actionBefore) {
			long patNum=NewPatient();
			Userod? userodBefore=Security.CurUser;
			long userGroupNum=UserGroupT.CreateUserGroup(Unique("Ortho"));
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.OrthoChartEditUser,NewerDate=DateTime.MinValue });
			GroupPermissions.RefreshCache();
			Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			long userNumOther=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum }).UserNum;
			string column=Unique("Wire");
			List<long> listDisplayFieldNums=new List<long> {
				DisplayFields.Insert(new DisplayField { Category=DisplayFieldCategory.OrthoChart,Description=column,InternalName="",ColumnWidth=100 }),
				DisplayFields.Insert(new DisplayField { Category=DisplayFieldCategory.OrthoChart,Description=Unique("Sig"),InternalName="Signature",ColumnWidth=100,ItemOrder=1 }) };
			long orthoChartTabNum=OrthoChartTabs.GetDeepCopy(true)[0].OrthoChartTabNum;
			OrthoChartTabLinks.Sync(OrthoChartTabLinks.GetDeepCopy().Concat(listDisplayFieldNums.Select((x,i) =>
				new OrthoChartTabLink { OrthoChartTabNum=orthoChartTabNum,DisplayFieldNum=x,ItemOrder=i })).ToList(),OrthoChartTabLinks.GetDeepCopy());
			Cache.Refresh(InvalidType.DisplayFields,InvalidType.OrthoChartTabs);
			foreach((long userNum,string signature) in new[] { (isFirstMine ? userod.UserNum : userNumOther,""),(isSecondMine ? userod.UserNum : userNumOther,"0:synthetic") }) {
				OrthoChartRow orthoChartRowNew=new OrthoChartRow { PatNum=patNum,DateTimeService=_dateYesterday,UserNum=userNum,Signature=signature };
				orthoChartRowNew.OrthoChartRowNum=OrthoChartRows.Insert(orthoChartRowNew);
				OrthoCharts.Insert(new OrthoChart { PatNum=patNum,OrthoChartRowNum=orthoChartRowNew.OrthoChartRowNum,FieldName=column,FieldValue="14",DateService=_dateYesterday });
			}
			Security.CurUser=userod;
			try {
				OrthoChartRow orthoChartRow=new OrthoChartRow();
				List<string> listMessages=WindowRig.Run(() => {
					using FormOrthoChart formOrthoChart=new FormOrthoChart(Patients.GetPat(patNum));
					Load(formOrthoChart,"FormOrthoChart_Load");
					GridOD gridOD=WindowRig.Get<GridOD>(formOrthoChart,"gridMain");
					int idxRow=gridOD.ListGridRows.FindIndex(x => ((OrthoChartRow)x.Tag).Signature!="");
					orthoChartRow=(OrthoChartRow)gridOD.ListGridRows[idxRow].Tag;
					Assert.AreEqual(1,idxRow,"The signed row is the second of its day.");
					actionBefore(formOrthoChart,userNumOther);
					gridOD.ListGridRows[idxRow].Cells[1].Text="18";
					typeof(FormOrthoChart).GetMethod("gridMain_CellLeave",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
						.Invoke(formOrthoChart,new object?[] { null,new ODGridClickEventArgs(1,idxRow,MouseButtons.None) });
				});
				return (orthoChartRow,listMessages);
			}
			finally {
				Security.CurUser=userodBefore;
				DataCore.NonQ("DELETE FROM displayfield WHERE DisplayFieldNum IN ("+string.Join(",",listDisplayFieldNums)+")");
				DataCore.NonQ("DELETE FROM orthocharttablink WHERE DisplayFieldNum IN ("+string.Join(",",listDisplayFieldNums)+")");
				Cache.Refresh(InvalidType.DisplayFields,InvalidType.OrthoChartTabs);
			}
		}

		///<summary>Bug 54: the first row of a day answered for all of them.</summary>
		[TestMethod]
		public void OrthoChart_ARowAnotherPersonSigned_IsNotChanged_WhateverTheFirstRowOfTheDayIs() {
			foreach(bool isFirstMine in new[] { true,false }) {
				(OrthoChartRow orthoChartRow,List<string> listMessages)=ChangeTheSecondRow(isFirstMine,isSecondMine:false,(formOrthoChart,userNumOther) => { });
				Assert.AreEqual("14",orthoChartRow.ListOrthoCharts.Single().FieldValue);
				Assert.AreEqual("0:synthetic",orthoChartRow.Signature);
				StringAssert.Contains(listMessages.Single(),"You need either Ortho Chart Edit (full)");
			}
		}

		///<summary>Bug 54: the answer was kept for the life of the window, also after Change User.</summary>
		[TestMethod]
		public void OrthoChart_AfterChangeUser_ARowTheFirstUserSigned_IsNotChanged() {
			(OrthoChartRow orthoChartRow,List<string> listMessages)=ChangeTheSecondRow(isFirstMine:true,isSecondMine:true,(formOrthoChart,userNumOther) =>
				WindowRig.Set(formOrthoChart,"_userodCurUser",Userods.GetUser(userNumOther)));
			Assert.AreEqual("14",orthoChartRow.ListOrthoCharts.Single().FieldValue);
			Assert.AreEqual("0:synthetic",orthoChartRow.Signature);
			StringAssert.Contains(listMessages.Single(),"You need either Ortho Chart Edit (full)");
		}

		///<summary>What was right stays: the user's own signed row is changed, which takes its signature off.</summary>
		[TestMethod]
		public void OrthoChart_TheUsersOwnSignedRow_IsChanged() {
			(OrthoChartRow orthoChartRow,List<string> listMessages)=ChangeTheSecondRow(isFirstMine:false,isSecondMine:true,(formOrthoChart,userNumOther) => { });
			Assert.AreEqual("18",orthoChartRow.ListOrthoCharts.Single().FieldValue);
			Assert.AreEqual(0,listMessages.Count);
		}
		#endregion Orthodontic chart (bugs 28, 54)

		#region Imports and prescriptions (bugs 23, 24, 25)
		private static EForm NewEForm(long patNum,string allergy,string problem) {
			return new EForm { PatNum=patNum,ListEFormFields=new List<EFormField> {
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="allergy:"+allergy,ValueString="X",ValueLabel="" },
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="allergy:"+allergy+" not checked",ValueString="",ValueLabel="" },
				new EFormField { FieldType=EnumEFormFieldType.CheckBox,DbLink="problem:"+problem,ValueString="X",ValueLabel="" } } };
		}

		[TestMethod]
		public void EFormImport_AMissingDefinition_IsAddedWithTheImport_NotByLooking() {
			long patNum=NewPatient();
			string allergy=Unique("Allergy");
			string problem=Unique("Problem");
			string Counts() {
				return Scalar("SELECT COUNT(*) FROM allergydef WHERE Description LIKE '"+allergy+"%'")+" "+Scalar("SELECT COUNT(*) FROM diseasedef WHERE DiseaseName='"+problem+"'");
			}
			WindowRig.Run(() => {
				using(FormSheetImport formSheetImport=new FormSheetImport { EFormCur=NewEForm(patNum,allergy,problem) }) {
					Load(formSheetImport,"FormSheetImport_Load");
				}
				Assert.AreEqual("0 0",Counts());
				using(FormSheetImport formSheetImport=new FormSheetImport { EFormCur=NewEForm(patNum,allergy,problem) }) {
					Load(formSheetImport,"FormSheetImport_Load");
					WindowRig.Call(formSheetImport,"butImport_Click");
				}
				Assert.AreEqual("1 1",Counts());
			});
			Assert.AreEqual(allergy,AllergyDefs.GetDescription(Allergies.GetAll(patNum,false).Single().AllergyDefNum));
			DiseaseDefs.RefreshCache();
			Assert.AreEqual(problem,DiseaseDefs.GetName(Diseases.Refresh(patNum).Single().DiseaseDefNum));
		}

		[TestMethod]
		public void StoppedMedication_IsNotActiveToday_AndOnlyItsStopDateIsWritten() {
			long patNum=NewPatient();
			MedicationPat medicationPat=NewMedicationPat(patNum,MedicationT.CreateMedication(Unique("Med")));
			DataCore.NonQ("UPDATE medicationpat SET PatNote='Changed since' WHERE MedicationPatNum="+medicationPat.MedicationPatNum);
			MedicationPats.Discontinue(medicationPat);
			MedicationPat medicationPatDb=MedicationPats.GetOne(medicationPat.MedicationPatNum);
			Assert.IsFalse(MedicationPats.IsMedActive(medicationPatDb));
			Assert.AreEqual(_dateYesterday,medicationPatDb.DateStop);
			Assert.AreEqual("Changed since",medicationPatDb.PatNote);
			Assert.AreEqual(0,MedicationPats.Refresh(patNum,false).Count);
		}

		///<summary>Printing the patient instructions saves; Save after it finds nothing changed, or logs what changed since.</summary>
		[TestMethod]
		public void Prescription_SavedAgain_LogsFromWhatWasSavedLast() {
			long provNum=NewProvider("ClinRx");
			Patient patient=Patients.GetPat(NewPatient());
			RxPat rxPat=new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today,Drug="Drug A",Sig="",Disp="10",Refills="0",Notes="",ProvNum=provNum };
			string CountEdits() {
				return Scalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+(int)EnumPermType.RxEdit+" AND PatNum="+patient.PatNum);
			}
			WindowRig.Run(() => {
				using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { IsNew=true };
				Load(formRxEdit,"FormRxEdit_Load");
				WindowRig.Call(formRxEdit,"SaveRx");
				Assert.AreNotEqual(0,rxPat.RxNum);
				WindowRig.Call(formRxEdit,"SaveRx");
				Assert.AreEqual("0",CountEdits());
				WindowRig.Get<Control>(formRxEdit,"textDisp").Text="20";
				WindowRig.Call(formRxEdit,"SaveRx");
			});
			Assert.AreEqual("1",CountEdits());
			string logText=Scalar("SELECT LogText FROM securitylog WHERE PermType="+(int)EnumPermType.RxEdit+" AND PatNum="+patient.PatNum);
			StringAssert.StartsWith(logText,"FROM("+DateTime.Today.ToShortDateString()+",Drug A,");
			StringAssert.Contains(logText,",10,0)");
		}
		#endregion Imports and prescriptions (bugs 23, 24, 25)
	}
}

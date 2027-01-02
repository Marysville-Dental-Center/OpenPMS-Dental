// What a form's import points out: a name that looks almost like one the patient or the practice's list has (docs/specs/api-chart-clinical.md, 4.18), and what it leaves without a tick because the form did not show it to the patient. In the import window, and for an eForm that is
// imported by itself in the message to staff and the Audit Trail. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using DataConnectionBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	public partial class FormImportStopsDbTests {
		///<summary>The row that adds this name: "entered | import | ticked".</summary>
		private static string GetRowAdded(GridOD gridOD,string name,int column=2) {
			GridRow gridRow=gridOD.ListGridRows.Single(x => x.Cells[1].Text=="" && x.Cells[column].Text==name);
			return string.Join(" | ",gridRow.Cells.Skip(2).Take(3).Select(x => x.Text));//without Add to List
		}

		///<summary>A line of the sheet where the patient types a medication.</summary>
		private static SheetField MedTyped(int number,string name) {
			return new SheetField { FieldType=SheetFieldType.InputField,FieldName="inputMed"+number,FieldValue=name };
		}

		private static string HintPat(string name) {
			return "\r\nLooks almost like \""+name+"\", which the patient has.";
		}

		private static string HintList(string name) {
			return "\r\nLooks almost like \""+name+"\" in the list.";
		}

		///<summary>A misspelled medication is still stopped and added as the form says: the hint is only shown.</summary>
		[TestMethod]
		public void EForm_AMedicationAlmostLikeThePatients_HasAHint_AndNothingElseChanges() {
			MedicationPat medicationPat=NewMed("Zolvatine 200 mg");
			List<string> listRequest=Import(NewMedForm(null,("Zolvatin","")),action:(form,grid) => {
				Assert.AreEqual("Zolvatin | (add)"+HintPat("Zolvatine 200 mg")+" | X",GetRowAdded(grid,"Zolvatin"));
				Assert.AreEqual("Zolvatine 200 mg | (removed) | (mark inactive) | X",GetRow(grid,"Zolvatine 200 mg"));
				Click(form,grid,x => x.Cells[2].Text=="Zolvatin");
				Assert.AreEqual("Zolvatin | (tick to add)"+HintPat("Zolvatine 200 mg")+" | ",GetRowAdded(grid,"Zolvatin"));
				Click(form,grid,x => x.Cells[2].Text=="Zolvatin");
			});
			CollectionAssert.AreEqual(new[] { "Stop "+medicationPat.MedicationPatNum,"Add Zolvatin" },listRequest);
			Assert.IsFalse(IsTaken(medicationPat));
			Assert.AreEqual("Zolvatin",MedicationPats.Refresh(_patNum,includeDiscontinued:false).Single().MedDescript);
		}

		///<summary>Two real medicines that look alike, one in the chart and both on the form.</summary>
		[TestMethod]
		public void EForm_ADifferentMedicineThatLooksAlike_HasAHint_AndIsAdded() {
			MedicationPat medicationPat=NewMed("Hydralazine","25 mg");
			Import(NewMedForm(null,("Hydralazine","25 mg"),("Hydroxyzine","10 mg")),action:(form,grid) =>
				Assert.AreEqual("Hydroxyzine (10 mg) | (add)"+HintPat("Hydralazine")+" | X",GetRowAdded(grid,"Hydroxyzine (10 mg)")));
			Assert.IsTrue(IsTaken(medicationPat));
			CollectionAssert.AreEquivalent(new[] { "Hydralazine","Hydroxyzine" },NameLikeness.GetNames(MedicationPats.Refresh(_patNum,includeDiscontinued:false)));
		}

		///<summary>The practice's list has the name: found, and nothing to say. It has almost the name: the entry would come in beside it, as text.</summary>
		[TestMethod]
		public void EForm_NamesAlmostLikeOnesInTheList_HaveAHint() {
			MedicationT.CreateMedication("Quorimavene");
			MedicationT.CreateMedication("Quorimavane");
			Medications.RefreshCache();
			GetAllergyDefNum("Brellipollen");
			GetDiseaseDefNum("Morvathitis");
			AllergyDefs.Insert(new AllergyDef { Description="Hiddenbrelpollen",IsHidden=true });
			EForm eForm=NewMedForm(null,("quorimavene",""),("Quorimavenne",""));
			eForm.ListEFormFields.AddRange(new[] { Typed("allergiesOther","Brelipollen, Hiddenbrelpolen"),Typed("problemsOther","Morvatitis") });
			Import(eForm,action:(form,grid) => {
				Assert.AreEqual("quorimavene | (add) | X",GetRowAdded(grid,"quorimavene"));
				Assert.AreEqual("Quorimavenne | (add)\r\nLooks almost like \"Quorimavene\", \"Quorimavane\" in the list. | X",GetRowAdded(grid,"Quorimavenne"));
				Assert.AreEqual("Brelipollen | (add as Other)"+HintList("Brellipollen")+" | X",GetRowAdded(grid,"Brelipollen"));
				Assert.AreEqual("Hiddenbrelpolen | (add as Other) | X",GetRowAdded(grid,"Hiddenbrelpolen"));//a hidden name is not offered
				Assert.AreEqual("Morvatitis | (add as Other)"+HintList("Morvathitis")+" | X",GetRowAdded(grid,"Morvatitis"));
			},isImported:false);
		}

		///<summary>The patient's entries that were made as Other are compared by their text, and a check box's name too.</summary>
		[TestMethod]
		public void EForm_NamesAlmostLikeATextUnderOther_HaveAHint() {
			NewAllergy("Other","Kestrilene");
			NewProblem("Other","Vastigoria");
			Import(NewEForm(Field("allergy:Kestriline","X"),Typed("problemsOther","Vastigoria, Vastigora")),action:(form,grid) => {
				Assert.AreEqual("Kestriline | (add as Other)"+HintPat("Kestrilene")+" | X",GetRowAdded(grid,"Kestriline"));
				Assert.AreEqual("Vastigora | (add as Other)"+HintPat("Vastigoria")+" | X",GetRowAdded(grid,"Vastigora"));
				string logText=(string)typeof(OpenPmsDental.FormSheetImport).GetMethod("SecurityLogHelper",MEMBER)!.Invoke(form,null)!;
				StringAssert.EndsWith(logText,": \r\nAllergy changed from '' to 'Kestriline (add)'\r\nProblem changed from '' to 'Vastigora (add)'\r\n");//bug 123: the names were missing
			},isImported:false);
		}

		///<summary>A sheet: what is typed under medications, before and after staff pick one from the list, and a Yes box.</summary>
		[TestMethod]
		public void Sheet_NamesAlmostLikeThePatients_HaveAHint() {
			NewMed("Dorvexamine");
			NewAllergy("Other","Tamberlite");
			Import(null,NewSheet(MedTyped(1,"Dorvexamin"),Box("checkMed1","Y",isChecked:false),Box("allergy:Tamberlitte","Y"),Box("allergy:Tamberlita","N")),action:(form,grid) => {
				GridRow gridRow=grid.ListGridRows.Single(x => x.Cells[0].Text=="Dorvexamin");
				Assert.AreEqual("[double click to pick]"+HintPat("Dorvexamine"),gridRow.Cells[3].Text);
				Assert.AreEqual("Y (as Other)"+HintPat("Tamberlite"),grid.ListGridRows.Single(x => x.Cells[0].Text=="Tamberlitte").Cells[3].Text);
				Assert.IsFalse(grid.ListGridRows.Single(x => x.Cells[0].Text=="Tamberlita").Cells[3].Text.Contains("Looks"),"A No adds nothing.");
			},isImported:false);
		}

		///<summary>Bug 122: a medication typed on a sheet, that staff pick from the list and the patient has already, was added a second time.</summary>
		[TestMethod]
		public void Sheet_AMedicationPickedThatThePatientHas_IsNotAddedAgain() {
			Medication medication=MedicationT.CreateMedication(Unique("Picked"));
			Medications.RefreshCache();
			NewMed("",medication:medication);
			Import(null,NewSheet(MedTyped(1,"typed by hand"),Box("checkMed1","Y",isChecked:false)),action:(form,grid) => PickMedication(form,medication));
			Assert.AreEqual(1,MedicationPats.Refresh(_patNum,includeDiscontinued:false).Count);
		}

		///<summary>What the double-click does after the choice in the list of medications.</summary>
		private static void PickMedication(OpenPmsDental.FormSheetImport formSheetImport,Medication medication) {
			object importRow=((System.Collections.IList)typeof(OpenPmsDental.FormSheetImport).GetField("_listImportRows",MEMBER)!.GetValue(formSheetImport)!).Cast<object>()
				.Single(x => (string?)x.GetType().GetField("FieldName")!.GetValue(x)=="typed by hand");
			void Set(string name,object value) => importRow.GetType().GetField(name)!.SetValue(importRow,value);
			Set("ImpValDisplay","Y");
			Set("ImpValObj",medication.MedicationNum);
			Set("FieldDisplay",medication.MedName);
			((SheetField)importRow.GetType().GetField("NewValObj")!.GetValue(importRow)!).FieldValue=medication.MedName;
			Set("DoImport",true);
		}

		///<summary>An eForm that is imported by itself adds what was typed, as before; the user who saved it is told, and the Audit Trail has it.</summary>
		[TestMethod]
		public void EForm_ByItself_AddsTheNames_AndTellsStaffWhatToCheck() {
			NewAllergy("Fenwickine");
			GetDiseaseDefNum("Lorribundosis");
			EForm eForm=NewEForm(Typed("allergiesOther","Fenwikine, fenwickine"),Typed("problemsOther","Lorribundosys"));
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			List<string> listChanges=EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			CollectionAssert.AreEqual(new[] { "Allergy added: Other (Fenwikine)","Problem added: Other (Lorribundosys)" },listChanges);
			CollectionAssert.AreEqual(new[] { "Allergy added as Other, to be put under its right name: Fenwikine","Problem added as Other, to be put under its right name: Lorribundosys",
				"Check the name of allergy \"Fenwikine\". Looks almost like \"Fenwickine\", which the patient has.",
				"Check the name of problem \"Lorribundosys\". Looks almost like \"Lorribundosis\" in the list." },listNotImported);
			StringAssert.EndsWith(EFormImport.GetNotImportedMessage(listNotImported),"to put it under its right name.\r\n\r\nThese names may be misspelled, or be in the chart twice:\r\n"+string.Join("\r\n",listNotImported.Skip(2)));
			string logText=DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+_patNum+" AND PermType="+(int)EnumPermType.EFormImport).Rows[0][0].ToString()!;
			StringAssert.EndsWith(logText,": 2 change(s).\r\n"+string.Join("\r\n",listNotImported));
		}

		///<summary>Owner, 2026-12-27: what was stopped is compared too, and a name that contains the other one is pointed out.</summary>
		[TestMethod]
		public void EForm_NamesOfWhatWasStopped_AndNamesThatContainTheOther_HaveAHint() {
			NewAllergy("Quellimycin V Sodium");
			NewAllergy("Fenwickine",isActive:false);
			NewProblem("Lorribundosis",isActive:false);
			MedicationPat medicationPat=NewMed("Dorvexamine");
			DataCore.NonQ("UPDATE medicationpat SET DateStop='2020-01-02' WHERE MedicationPatNum="+medicationPat.MedicationPatNum);
			EForm eForm=NewMedForm(null,("Dorvexamin",""),("dorvexamine",""));
			eForm.ListEFormFields.AddRange(new[] { Typed("allergiesOther","Quellimycin, Fenwikine, Quellimycin V Sodium"),Typed("problemsOther","Lorribundosis") });
			const string INACTIVE=", which the patient has as inactive.";
			Import(eForm,action:(form,grid) => {
				Assert.AreEqual("Dorvexamin | (add)\r\nLooks almost like \"Dorvexamine\""+INACTIVE+" | X",GetRowAdded(grid,"Dorvexamin"));
				Assert.AreEqual("dorvexamine | (add)\r\nThe patient has it as inactive. | X",GetRowAdded(grid,"dorvexamine"));
				Assert.AreEqual("Quellimycin | (add as Other)"+HintPat("Quellimycin V Sodium")+" | X",GetRowAdded(grid,"Quellimycin"));
				Assert.AreEqual("Fenwikine | (add as Other)\r\nLooks almost like \"Fenwickine\""+INACTIVE+" | X",GetRowAdded(grid,"Fenwikine"));
				Assert.AreEqual("Lorribundosis | (add)\r\nThe patient has it as inactive. | X",GetRowAdded(grid,"Lorribundosis"));
			},isImported:false);
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			CollectionAssert.AreEqual(new[] { "Allergy added as Other, to be put under its right name: Quellimycin","Allergy added as Other, to be put under its right name: Fenwikine",
				"Check the name of allergy \"Quellimycin\"."+HintPat("Quellimycin V Sodium").Replace("\r\n"," "),
				"Check the name of allergy \"Fenwikine\". Looks almost like \"Fenwickine\""+INACTIVE,"Check the name of problem \"Lorribundosis\". The patient has it as inactive." },listNotImported);
		}

		///<summary>Owner, 2026-12-27: the Reconcile windows point out what looks almost like an incoming entry, in the list of what came in and in the one that is saved. Not for one that the patient has:
		///it is not added.</summary>
		[TestMethod]
		public void Reconcile_NamesAlmostLikeThePatients_HaveAHint() {
			NewMed("Dorvexamine");
			Medication medicationListed=MedicationT.CreateMedication("Ostravimab","777210");
			Medications.RefreshCache();
			NewAllergy("Fenwickine",isActive:false);
			NewAllergy("Kestrilene");
			NewProblem("Other","Vastigoria");
			void AssertNames(System.Windows.Forms.Form form,string gridImport,string gridReconcile,int column,params string[] arrayNames) {
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,form.GetType().Name+"_Load");
				CollectionAssert.AreEqual(arrayNames,WindowRig.Get<GridOD>(form,gridImport).ListGridRows.Select(x => x.Cells[column].Text).ToList());
				CollectionAssert.IsSubsetOf(arrayNames.Take(arrayNames.Length-1).ToList(),
					WindowRig.Get<GridOD>(form,gridReconcile).ListGridRows.SelectMany(x => x.Cells.Select(y => y.Text)).ToList());
			}
			WindowRig.Run(() => {
				Patient patient=Patients.GetPat(_patNum);
				using OpenPmsDental.FormReconcileMedication formReconcileMedication=new OpenPmsDental.FormReconcileMedication(patient) { ListMedicationPatsNew=new List<MedicationPat> {
					new MedicationPat { IsNew=true,MedDescript="Dorvexamine 10 MG Oral Tablet" },new MedicationPat { IsNew=true,MedDescript="Ostravimab Oral Tablet",RxCui=777210 },
					new MedicationPat { IsNew=true,MedDescript="DORVEXAMINE" } } };
				AssertNames(formReconcileMedication,"gridMedImport","gridMedReconcile",3,"Dorvexamine 10 MG Oral Tablet"+HintPat("Dorvexamine"),"Ostravimab Oral Tablet","DORVEXAMINE");
				using OpenPmsDental.FormReconcileAllergy formReconcileAllergy=new OpenPmsDental.FormReconcileAllergy(patient) {
					ListAllergiesNew=Enumerable.Range(0,3).Select(x => new Allergy { IsNew=true,StatusIsActive=true,Reaction="" }).ToList(),
					ListAllergyDefsNew=new[] { "Fenwickine","Kestriline","KESTRILENE" }.Select(x => new AllergyDef { IsNew=true,Description=x,UniiCode="" }).ToList() };
				AssertNames(formReconcileAllergy,"gridAllergyImport","gridAllergyReconcile",1,"Fenwickine\r\nThe patient has it as inactive.","Kestriline"+HintPat("Kestrilene"),"KESTRILENE");
				using OpenPmsDental.FormReconcileProblem formReconcileProblem=new OpenPmsDental.FormReconcileProblem(patient) {
					ListDiseasesNew=Enumerable.Range(0,2).Select(x => new Disease { IsNew=true,PatNote="" }).ToList(),
					ListDiseaseDefsNew=new[] { "Vastigora","Other" }.Select(x => new DiseaseDef { IsNew=true,DiseaseName=x,SnomedCode="" }).ToList() };
				AssertNames(formReconcileProblem,"gridProbImport","gridProbReconcile",2,"Vastigora"+HintPat("Vastigoria"),"Other");
			});
		}

		#region Not known to have been shown
		///<summary>The list began empty: what the patient did not type is offered, and stopped only when staff tick it. What was typed is added as before.</summary>
		[TestMethod]
		public void EForm_AListThatBeganEmpty_OffersToStop_WithoutATick() {
			MedicationPat medicationPatA=NewMed(Unique("Text A"));
			MedicationPat medicationPatB=NewMed(Unique("Text B"),"5 mg");
			string typed=Unique("Typed");
			EForm eForm=NewMedForm(new EFormMedListLayout { PrefillCol1=false },(medicationPatA.MedDescript,""),(typed,""));
			CollectionAssert.AreEqual(new[] { "Add "+typed },Import(eForm,action:(form,grid) => {
				Assert.AreEqual(medicationPatA.MedDescript+" | "+medicationPatA.MedDescript+" |  | ",GetRow(grid,medicationPatA.MedDescript));
				Assert.AreEqual(medicationPatB.MedDescript+" (5 mg) | (not on the form) | (tick to mark inactive) | ",GetRow(grid,medicationPatB.MedDescript+" (5 mg)"));
			}));
			Assert.IsTrue(IsTaken(medicationPatB));
			Import(eForm,action:(form,grid) => Click(form,grid,x => x.Cells[1].Text==medicationPatB.MedDescript+" (5 mg)"));
			Assert.IsFalse(IsTaken(medicationPatB),"Staff ticked it.");
			Assert.IsTrue(IsTaken(medicationPatA));
		}

		///<summary>Nothing typed, or None: the form stores the same for both, an empty list.</summary>
		[TestMethod]
		public void EForm_AListThatBeganEmpty_AndStayedEmpty_StopsNothing() {
			MedicationPat medicationPat=NewMed(Unique("Text"));
			Assert.AreEqual(0,Import(NewMedForm(new EFormMedListLayout { PrefillCol1=false })).Count);
			Assert.IsTrue(IsTaken(medicationPat));
		}

		///<summary>A list that was filled from the chart: what the patient took off it is ticked, but not what came into the chart after the form, nor what a form shows that was filled elsewhere.</summary>
		[TestMethod]
		[DataRow(false,false,true)]
		[DataRow(true,false,false)]
		[DataRow(false,true,false)]
		public void EForm_AListThatWasFilled_StopsWhatItHadShown(bool isLaterInTheChart,bool isFilledElsewhere,bool isStopped) {
			MedicationPat medicationPat=NewMed(Unique("Text"));
			EForm eForm=NewMedForm(new EFormMedListLayout());
			if(isLaterInTheChart) {
				eForm.DateTimeShown=DateTime.Now.AddHours(-2);
			}
			eForm.Status=isFilledElsewhere ? EnumEFormStatus.Filled : EnumEFormStatus.None;
			Import(eForm);
			Assert.AreEqual(!isStopped,IsTaken(medicationPat));
		}

		///<summary>Allergies and problems of a form that was filled elsewhere, or that came into the chart after it: an empty box and a typed list say nothing of them; a No and None do.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EForm_AllergiesAndProblemsNotKnownToBeShown_AreStoppedByAnAnswerOnly(bool isFilledElsewhere) {
			(string box,string radio)=(Unique("Latex"),Unique("Pollen"));
			(string box,string radio,string typed) problem=(Unique("Gout"),Unique("Asthma"),Unique("Vertigo"));
			Allergy allergyBox=NewAllergy(box);
			Allergy allergyRadio=NewAllergy(radio);
			Disease diseaseBox=NewProblem(problem.box);
			Disease diseaseRadio=NewProblem(problem.radio);
			Disease diseaseTyped=NewProblem(problem.typed);
			EForm eForm=NewEForm(Field("allergy:"+box,""),Field("allergy:"+radio,"N",EnumEFormFieldType.RadioButtons),Field("problem:"+problem.box,""),
				Field("problem:"+problem.radio,"N",EnumEFormFieldType.RadioButtons),Typed("problemsOther",""));
			if(isFilledElsewhere) {
				eForm.Status=EnumEFormStatus.Filled;
			}
			else {
				eForm.DateTimeShown=DateTime.Now.AddHours(-2);
			}
			Import(eForm,action:(form,grid) => {
				Assert.AreEqual(box+" | (unchecked) | (tick to mark inactive) | ",GetRow(grid,box));
				Assert.AreEqual(problem.box+" | (unchecked) | (tick to mark inactive) | ",GetRow(grid,problem.box));
				Assert.AreEqual(problem.typed+" | (not on the form) | (tick to mark inactive) | ",GetRow(grid,problem.typed));
			});
			CollectionAssert.AreEqual(new[] { true,false,true,false,true },
				new[] { IsActive(allergyBox),IsActive(allergyRadio),IsActive(diseaseBox),IsActive(diseaseRadio),IsActive(diseaseTyped) });
			EForm eFormNone=NewEForm(Field("allergiesNone","X"),Field("problemsNone","X"));
			eFormNone.Status=EnumEFormStatus.Filled;
			Import(eFormNone);
			Assert.IsFalse(IsActive(allergyBox) || IsActive(diseaseBox) || IsActive(diseaseTyped));
		}

		///<summary>An eForm that is imported by itself stops no medication; of a list that began empty, staff are told which ones the patient did not name, and of one that was filled from the chart,
		///which ones the patient took off it (owner, 2026-12-27).</summary>
		[TestMethod]
		public void EForm_ByItself_AListThatBeganEmpty_StopsNothing_AndTellsStaff() {
			MedicationPat medicationPatA=NewMed(Unique("Text A"));
			MedicationPat medicationPatB=NewMed(Unique("Text B"));
			MedicationPat medicationPatC=NewMed(Unique("Text C"));
			string typed=Unique("Pollen");
			GetAllergyDefNum(typed);//in the list: nothing waits of it
			EForm NewForm(EFormMedListLayout eFormMedListLayout,string valueString) {
				EForm eForm=NewMedForm(eFormMedListLayout,(medicationPatA.MedDescript,""));
				eForm.ListEFormFields[0].ValueString=valueString??eForm.ListEFormFields[0].ValueString;
				eForm.ListEFormFields.Add(Typed("allergiesOther",typed));
				eForm.ListEFormFields[1].AutoImport=true;
				return eForm;
			}
			EFormImport.ImportAutoFields(NewForm(new EFormMedListLayout { PrefillCol1=false },null!),out List<string> listNotImported);
			string line="Medications left in the chart (the form did not show them to the patient, and they are not on it): "+medicationPatB.MedDescript+"; "+medicationPatC.MedDescript;
			CollectionAssert.AreEqual(new[] { line },listNotImported);
			Assert.IsTrue(new[] { medicationPatA,medicationPatB,medicationPatC }.All(IsTaken));
			Assert.AreEqual(line+"\r\nAsk the patient, then use Import on the form to stop the ones that no longer apply.",EFormImport.GetNotImportedMessage(listNotImported));
			StringAssert.EndsWith(DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+_patNum+" AND PermType="+(int)EnumPermType.EFormImport).Rows[0][0].ToString(),"\r\n"+line);
			//Filled from the chart, but B came into it after the form.
			DataCore.NonQ("UPDATE medicationpat SET DateTStamp='"+DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm:ss")+"' WHERE MedicationPatNum="+medicationPatB.MedicationPatNum);
			EFormImport.ImportAutoFields(NewForm(new EFormMedListLayout(),null!),out listNotImported);
			string lineRemoved="Medications left in the chart (the patient removed them from the form): "+medicationPatC.MedDescript;
			CollectionAssert.AreEqual(new[] { lineRemoved,line.Replace("; "+medicationPatC.MedDescript,"") },listNotImported);
			Assert.IsTrue(new[] { medicationPatA,medicationPatB,medicationPatC }.All(IsTaken));
			Assert.AreEqual(string.Join("\r\n",listNotImported)+"\r\nAsk the patient, then use Import on the form to stop the ones that no longer apply.",EFormImport.GetNotImportedMessage(listNotImported));
			//Nothing to tell: the list says nothing, or is set not to be imported.
			foreach(EForm eForm in new[] { NewForm(new EFormMedListLayout { PrefillCol1=false },""),NewForm(new EFormMedListLayout { ImportCol1=false },null!),
				NewForm(new EFormMedListLayout { PrefillCol1=false,ImportCol1=false },null!) })
			{
				EFormImport.ImportAutoFields(eForm,out listNotImported);
				Assert.AreEqual(0,listNotImported.Count);
			}
		}
		#endregion Not known to have been shown

		#region Removed from the typed box
		///<summary>An allergy that the patient erased: listed as removed, without a tick, and stopped only when staff tick it. Not one the box can't hold, nor one that the form had not shown.</summary>
		[TestMethod]
		public void EForm_AnAllergyThatThePatientErased_IsOfferedToStop_WithoutATick() {
			string kept=Unique("Latex");
			string box=Unique("Pollen");
			Allergy allergyErased=NewAllergy(Unique("Penicillin"));
			Allergy allergyOther=NewAllergy("Other","Kiwi");
			Allergy allergyComma=NewAllergy("Other","Nuts, all kinds");
			NewAllergy(kept);
			NewAllergy(box);
			string erased=AllergyDefs.GetOne(allergyErased.AllergyDefNum).Description;
			EForm eForm=NewEForm(Field("allergy:"+box,""),Typed("allergiesOther",""));
			EFormFiller.FillFields(eForm);
			CollectionAssert.AreEquivalent(new[] { erased,"Kiwi",kept },HealthImportMatch.SplitTyped(eForm.ListEFormFields[1].ValueString),"What the patient was shown.");
			eForm.ListEFormFields[1].ValueString=kept.ToLower();
			Assert.AreEqual(0,Import(eForm,action:(form,grid) => {
				Assert.AreEqual(erased+" | (removed) | (tick to mark inactive) | ",GetRow(grid,erased));
				Assert.AreEqual("Other - Kiwi | (removed) | (tick to mark inactive) | ",GetRow(grid,"Other - Kiwi"));
				foreach(string current in new[] { kept,box,"Other - Nuts, all kinds" }) {
					Assert.AreEqual(current+" |  |  | ",GetRow(grid,current));
				}
			}).Count);
			Assert.IsTrue(IsActive(allergyErased) && IsActive(allergyOther));
			eForm.Status=EnumEFormStatus.Filled;
			Import(eForm,action:(form,grid) => Assert.AreEqual(erased+" |  |  | ",GetRow(grid,erased),"Filled elsewhere: not known to have been shown."),isImported:false);
			eForm.Status=EnumEFormStatus.None;
			Import(eForm,action:(form,grid) => Click(form,grid,x => x.Cells[1].Text==erased));
			Assert.IsFalse(IsActive(allergyErased),"Staff ticked it.");
			Assert.IsTrue(IsActive(allergyOther) && IsActive(allergyComma));
		}

		///<summary>None stops all, once, as before.</summary>
		[TestMethod]
		public void EForm_NoneAndAnEmptyBox_StopTheAllergies() {
			Allergy allergy=NewAllergy(Unique("Penicillin"));
			CollectionAssert.AreEqual(new[] { "Stop "+allergy.AllergyNum },Import(NewEForm(Field("allergiesNone","X"),Typed("allergiesOther",""))));
			Assert.IsFalse(IsActive(allergy));
		}

		///<summary>By itself nothing is stopped, for problems neither; staff are told, also when the emptied boxes are all there is to import. What None is about is named once.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EForm_ByItself_WhatThePatientErased_IsTold(bool isAllErased) {
			Allergy allergyErased=NewAllergy("Other","Fenwickine");
			Disease diseaseErased=NewProblem(Unique("Gout"));
			string problem=DiseaseDefs.GetName(diseaseErased.DiseaseDefNum);
			string kept=Unique("Asthma");
			NewProblem(kept);
			EForm eForm=NewEForm(Typed("allergiesOther",""),Typed("problemsOther",isAllErased ? "" : kept));
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			Assert.AreEqual(0,EFormImport.ImportAutoFields(eForm,out List<string> listNotImported).Count);
			List<string> listLines=new List<string> { "Allergies left in the chart (the patient removed them from the form): Fenwickine",
				"Problems left in the chart (the patient removed them from the form): "+problem+(isAllErased ? "; "+kept : "") };
			CollectionAssert.AreEqual(listLines,listNotImported);
			Assert.IsTrue(IsActive(allergyErased) && IsActive(diseaseErased));
			Assert.AreEqual(string.Join("\r\n",listLines)+"\r\nAsk the patient, then use Import on the form to stop the ones that no longer apply.",EFormImport.GetNotImportedMessage(listNotImported));
			StringAssert.EndsWith(DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+_patNum+" AND PermType="+(int)EnumPermType.EFormImport).Rows[0][0].ToString(),
				": 0 change(s).\r\n"+string.Join("\r\n",listLines));
			eForm.ListEFormFields.AddRange(new[] { Field("allergiesNone","X"),Field("problemsNone","X") });
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			eForm.ListEFormFields[1].ValueString="";
			Assert.AreEqual(0,EFormImport.ImportAutoFields(eForm,out listNotImported).Count);
			CollectionAssert.AreEqual(new[] { "Allergies left in the chart (the form says that the patient does not have them): Fenwickine",
				"Problems left in the chart (the form says that the patient does not have them): "+problem+"; "+kept },listNotImported);
			Assert.IsTrue(IsActive(allergyErased) && IsActive(diseaseErased));
		}

		///<summary>A box that is not imported by itself: the import window shows it to staff, and a form without one that is imports nothing.</summary>
		[TestMethod]
		public void EForm_ByItself_ABoxThatIsNotImported_SaysNothing() {
			NewAllergy(Unique("Latex"));
			EFormImport.ImportAutoFields(NewEForm(Typed("allergiesOther","")),out List<string> listNotImported);
			Assert.AreEqual(0,listNotImported.Count);
		}
		#endregion Removed from the typed box

		///<summary>A Social Security number or birth date shown as a mask is not answered (bug 50 of docs/specs/api-patients.md): no tick, nothing red, and a tick by hand changes nothing either.</summary>
		[TestMethod]
		[DataRow(true,false)]
		[DataRow(true,true)]
		[DataRow(false,false)]
		[DataRow(false,true)]
		public void AMaskedNumberAndBirthdate_AreNotAnswered(bool isEForm,bool isTicked) {
			DataCore.NonQ("UPDATE patient SET SSN='123456789',Birthdate='1980-02-10' WHERE PatNum="+_patNum);
			string birthdate=new DateTime(1980,2,10).ToShortDateString();
			SheetField Input(string fieldName,string value) => new SheetField { FieldType=SheetFieldType.InputField,FieldName=fieldName,FieldValue=value };
			Sheet sheet=NewSheet(Input("SSN","xxx-xx-6789"),Input("Birthdate","xx/xx/xxxx"),Input("City","Newtown"));
			sheet.SheetType=SheetTypeEnum.PatientForm;
			EForm eForm=NewEForm(Typed("SSN","xxx-xx-6789"),Typed("Birthdate","xx/xx/xxxx"),Typed("City","Newtown"));
			string ssnShown=Patients.GetSsnShown("123456789");//PII-MASK: the patient's own, as this user sees it on every screen
			string birthdateShown=Patients.GetBirthdateShown(new DateTime(1980,2,10));
			Import(isEForm ? eForm : null,isEForm ? null : sheet,(form,grid) => {
				Assert.AreEqual(ssnShown+" | xxx-xx-6789 | "+ssnShown+" | ",GetRow(grid,ssnShown));
				Assert.AreEqual(birthdateShown+" | xx/xx/xxxx | "+birthdateShown+" | ",GetRow(grid,birthdateShown));
				if(isTicked) {
					Click(form,grid,x => x.Cells[1].Text==ssnShown);
					Click(form,grid,x => x.Cells[1].Text==birthdateShown);
				}
			});
			Patient patient=Patients.GetPat(_patNum);
			Assert.AreEqual("123456789 "+birthdate+" Newtown",patient.SSN+" "+patient.Birthdate.ToShortDateString()+" "+patient.City);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+_patNum+" AND (LogText LIKE '%SSN%' OR LogText LIKE '%xx/xx%')"));
		}

		///<summary>What was not imported is still said first, and in its own words.</summary>
		[TestMethod]
		public void EForm_ByItself_TheMessageKeepsWhatWasNotImportedApart() {
			string skipped=EFormImport.GetAllergyNotImportedText("Synthetic pollen");
			string check="Check the name of allergy \"Synthetic pollen\". Looks almost like \"Synthetic polen\" in the list.";
			string message=EFormImport.GetNotImportedMessage(new List<string> { skipped,check });
			Assert.AreEqual(EFormImport.GetNotImportedMessage(new List<string> { skipped })+"\r\n\r\nThese names may be misspelled, or be in the chart twice:\r\n"+check,message);
			StringAssert.StartsWith(message,"Auto import did not add these entries to the chart:\r\n"+skipped+"\r\n\r\nUse Import on the form");
		}
	}
}

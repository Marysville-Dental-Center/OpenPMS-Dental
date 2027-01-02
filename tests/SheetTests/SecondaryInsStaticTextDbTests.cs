// The Open Dental 24.4 secondary-insurance static text fields, filled on a patient letter in the scratch database. Synthetic data only
// (backlog package A-SHEET).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace SheetTests {
	[TestClass]
	public class SecondaryInsStaticTextDbTests {
		private const string LETTER_TEXT="Primary: [insFeeSchedule]|[insPlanNote]|[insSubBirthDate]|[insSubNote]|[insType]|[subscriberID]\r\n"
			+"Secondary: [ins2FeeSchedule]|[ins2PlanNote]|[ins2SubBirthDate]|[ins2SubNote]|[ins2Type]|[subscriber2ID]";

		[TestInitialize]
		public void TestInitialize() {
			SheetDb.Begin();
		}

		[TestMethod]
		public void PatientLetter_FillsPrimaryAndSecondaryFields() {
			string suffix=Guid.NewGuid().ToString("N").Substring(0,6);
			Patient patient=PatientT.CreatePatient(suffix,lName:"Asheet",fName:"Synthetic",birthDate:new DateTime(1980,4,12));
			Patient spouse=PatientT.CreatePatient(suffix+"s",lName:"Asheet",fName:"Spouse",birthDate:new DateTime(1979,11,3),guarantor:patient.PatNum);
			long feeSched1=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"AsheetPrimary"+suffix);
			long feeSched2=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"AsheetSecondary"+suffix);
			Carrier carrier1=CarrierT.CreateCarrier("Primary Carrier (synthetic) "+suffix);
			Carrier carrier2=CarrierT.CreateCarrier("Secondary Carrier (synthetic) "+suffix);
			InsPlan plan1=InsPlanT.CreateInsPlan(carrier1.CarrierNum,feeSched:feeSched1,planNote:"Primary plan note",planType:"p");
			InsPlan plan2=InsPlanT.CreateInsPlan(carrier2.CarrierNum,feeSched:feeSched2,planNote:"Secondary plan note",planType:"c");
			InsSub sub1=InsSubT.CreateInsSub(patient.PatNum,plan1.PlanNum,"PRI-"+suffix);
			InsSub sub2=InsSubT.CreateInsSub(spouse.PatNum,plan2.PlanNum,"SEC-"+suffix);
			sub1.SubscNote="Primary subscriber note";
			InsSubs.Update(sub1);
			sub2.SubscNote="Secondary subscriber note";
			InsSubs.Update(sub2);
			PatPlanT.CreatePatPlan(1,patient.PatNum,sub1.InsSubNum);
			PatPlanT.CreatePatPlan(2,patient.PatNum,sub2.InsSubNum);
			string text=FillLetter(patient);
			string[] arrayLines=text.Split(new[] { "\r\n" },StringSplitOptions.None);
			Assert.AreEqual("Primary: FeeSchedAsheetPrimary"+suffix+"|Primary plan note|4/12/1980|Primary subscriber note|PPO Percentage|PRI-"+suffix,arrayLines[0]);
			Assert.AreEqual("Secondary: FeeSchedAsheetSecondary"+suffix+"|Secondary plan note|11/3/1979|Secondary subscriber note|Capitation|SEC-"+suffix,arrayLines[1]);
		}

		[TestMethod]
		public void PatientLetter_NoSecondaryPlan_SecondaryFieldsBlank() {
			string suffix=Guid.NewGuid().ToString("N").Substring(0,6);
			Patient patient=PatientT.CreatePatient(suffix,lName:"Asheet",fName:"Single",birthDate:new DateTime(1990,1,2));
			long feeSched1=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"AsheetOnly"+suffix);
			Carrier carrier1=CarrierT.CreateCarrier("Only Carrier (synthetic) "+suffix);
			InsPlan plan1=InsPlanT.CreateInsPlan(carrier1.CarrierNum,feeSched:feeSched1,planNote:"Only plan note",planType:"");
			InsSub sub1=InsSubT.CreateInsSub(patient.PatNum,plan1.PlanNum,"ONLY-"+suffix);
			PatPlanT.CreatePatPlan(1,patient.PatNum,sub1.InsSubNum);
			string text=FillLetter(patient);
			Assert.AreEqual("Secondary: |||||",text.Split(new[] { "\r\n" },StringSplitOptions.None)[1]);
			StringAssert.StartsWith(text,"Primary: FeeSchedAsheetOnly"+suffix+"|Only plan note|1/2/1990||Category Percentage|ONLY-"+suffix);
		}

		///<summary>SILENT-READS: an allergy whose name was deleted is on the sheet all the same.</summary>
		[TestMethod]
		public void PatientLetter_AnAllergyWithoutAName_IsNotLeftOut() {
			Patient patient=PatientT.CreatePatient(Guid.NewGuid().ToString("N").Substring(0,6),birthDate:new DateTime(1980,4,12));
			AllergyDef allergyDef=new AllergyDef { Description="Example allergy" };
			AllergyDefs.Insert(allergyDef);
			foreach(long allergyDefNum in new[] { allergyDef.AllergyDefNum,987654321L }) {
				Allergies.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=allergyDefNum,Reaction="",StatusIsActive=true });
			}
			string text=FillLetter(patient,"[activeAllergies]");
			CollectionAssert.AreEquivalent(new[] { "Example allergy","(an allergy without a name in the list)" },text.Split(new[] { ", " },StringSplitOptions.None),text);
		}

		///<summary>What the patient wrote: a typed problem of an eForm, a box of a sheet and a text of a sheet. An exam sheet is the staff's, and what stands on a form that waits for the patient nobody has written yet.</summary>
		private static void AddForms(long patNum) {
			foreach((EnumEFormStatus eFormStatus,string typed) in new[] { (EnumEFormStatus.Filled,"Something, sleepy KNEE"),(EnumEFormStatus.ShowInEClipboard,"Internal remark") }) {
				EForm eForm=new EForm { PatNum=patNum,Status=eFormStatus,Description="Synthetic",DateTimeShown=DateTime.Now,DateTEdited=DateTime.Now };
				eForm.EFormNum=EForms.Insert(eForm);
				EFormFields.Insert(new EFormField { EFormNum=eForm.EFormNum,PatNum=patNum,FieldType=EnumEFormFieldType.TextField,DbLink="problemsOther",ValueLabel="",ValueString=typed });
			}
			foreach((SheetTypeEnum sheetType,string box,string text) in new[] { (SheetTypeEnum.MedicalHistory,"Stiff elbow","Sore toe"),(SheetTypeEnum.ExamSheet,"Numb chin","Internal remark") }) {
				long sheetNum=Sheets.Insert(new Sheet { PatNum=patNum,DateTimeSheet=DateTime.Now,SheetType=sheetType,Description="Synthetic",FontName="Arial",FontSize=9,Width=850,Height=1100,InternalNote="" });
				foreach((SheetFieldType fieldType,string name,string value,string answer) in new[] { (SheetFieldType.CheckBox,"problem:"+box,"X","Y"),(SheetFieldType.CheckBox,"problem:Numb chin","X","N"),(SheetFieldType.InputField,"misc",text,"") }) {
					SheetFields.Insert(new SheetField { SheetNum=sheetNum,FieldType=fieldType,FieldName=name,FieldValue=value,ReportableName="",FontName="Arial",FontSize=9,RadioButtonGroup="",RadioButtonValue=answer,
						UiLabelMobile="",UiLabelMobileRadioButton="" });
				}
			}
		}

		///<summary>A letter, lab slip or consent said "Other" and not which. What staff wrote at an allergy or problem of its own name, or itself at a problem under "Other", stays in the chart.</summary>
		[TestMethod]
		public void PatientLetter_AnOther_HasThePatientsWords_AndNoNoteOfTheStaff() {
			Patient patient=PatientT.CreatePatient(Guid.NewGuid().ToString("N").Substring(0,6),birthDate:new DateTime(1980,4,12));
			AllergyDef allergyDefOther=AllergyDefs.GetForName("Other")??AllergyDefT.CreateAllergyDef("Other");
			AllergyDef allergyDef=AllergyDefT.CreateAllergyDef("Example pollen");
			foreach((long allergyDefNum,string reaction,bool isActive) in new[] { (allergyDefOther.AllergyDefNum,"Walked\r\n kiwi ",true),(allergyDefOther.AllergyDefNum," ",true),
				(allergyDefOther.AllergyDefNum,"Stopped wool",false),(allergyDef.AllergyDefNum,"Internal remark",true) })
			{
				Allergies.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=allergyDefNum,Reaction=reaction,StatusIsActive=isActive });
			}
			CollectionAssert.AreEquivalent(new[] { "Other (Walked kiwi)","Other","Example pollen" },FillLetter(patient,"[activeAllergies]").Split(new[] { ", " },StringSplitOptions.None));
			foreach((string name,string note) in new[] { ("Other","Internal remark"),("Other","Sleepy knee"),("Other","stiff elbow "),("Other","Sore toe"),("Other","Numb chin"),("Example gout","Sleepy knee") }) {
				DiseaseDef diseaseDef=DiseaseDefs.GetForName(name);
				if(diseaseDef==null) {
					diseaseDef=new DiseaseDef { DiseaseName=name,ICD9Code="",Icd10Code="",SnomedCode="" };
					DiseaseDefs.Insert(diseaseDef);
					DiseaseDefs.RefreshCache();
				}
				Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote=note,ProbStatus=ProblemStatus.Active });
			}
			AddForms(patient.PatNum);
			CollectionAssert.AreEquivalent(new[] { "Other","Other (Sleepy knee)","Other (stiff elbow)","Other (Sore toe)","Other","Example gout" },FillLetter(patient,"[activeProblems]").Split(new[] { ", " },StringSplitOptions.None));
		}

		///<summary>A value that is the name of a field stays as it is: only the fields of the letter itself are filled in.</summary>
		[TestMethod]
		public void PatientLetter_ANameThatIsTheNameOfAField_StaysAsItIs() {
			Patient patient=PatientT.CreatePatient(Guid.NewGuid().ToString("N").Substring(0,6),birthDate:new DateTime(1980,4,12));
			Patient patientOld=patient.Copy();
			patient.FName="[Birthdate]";
			patient.LName="[nameF]";
			Patients.Update(patient,patientOld);
			Assert.AreEqual("[Birthdate] [nameF] 4/12/1980",FillLetter(patient,"[nameF] [nameL] [Birthdate]"));
		}

		///<summary>A letter that quotes a combo box of an exam sheet nobody selected anything in stopped with an error: such a box holds only its options.</summary>
		[TestMethod]
		public void PatientLetter_AComboBoxOfAnExamSheet_WithNothingSelected_IsBlank() {
			Patient patient=PatientT.CreatePatient(Guid.NewGuid().ToString("N").Substring(0,6),birthDate:new DateTime(1980,4,12));
			long sheetNum=Sheets.Insert(new Sheet { PatNum=patient.PatNum,DateTimeSheet=DateTime.Now,SheetType=SheetTypeEnum.ExamSheet,Description="Example exam",FontName="Arial",FontSize=9,
				Width=850,Height=1100,InternalNote="" });
			foreach((string name,string value) in new[] { ("Selected","Left;Left|Right"),("Cleared",";Left|Right"),("OnlyOptions","Left|Right"),("Empty","") }) {
				SheetFields.Insert(new SheetField { SheetNum=sheetNum,FieldType=SheetFieldType.ComboBox,FieldName="misc",FieldValue=value,ReportableName=name,FontName="Arial",FontSize=9,
					RadioButtonGroup="",RadioButtonValue="",UiLabelMobile="",UiLabelMobileRadioButton="" });
			}
			Assert.AreEqual("Side: Left, , , .",FillLetter(patient,"Side: [ExamSheet:Example exam;Selected], [ExamSheet:Example exam;Cleared], [ExamSheet:Example exam;OnlyOptions], [ExamSheet:Example exam;Empty]."));
		}

		///<summary>A combo box that a letter names by its field name put all its options into the letter; and of two exam sheets with the same time the later added counts.</summary>
		[TestMethod]
		public void PatientLetter_AComboBoxByItsFieldName_IsWhatIsSelected_AndOfTwoSheetsTheLaterAdded() {
			Patient patient=PatientT.CreatePatient(Guid.NewGuid().ToString("N").Substring(0,6),birthDate:new DateTime(1980,4,12));
			foreach((string side,string reportable) in new[] { ("Left",""),("Right","OtherName") }) {
				long sheetNum=Sheets.Insert(new Sheet { PatNum=patient.PatNum,DateTimeSheet=new DateTime(2026,3,2,9,0,0),SheetType=SheetTypeEnum.ExamSheet,Description="Example exam",FontName="Arial",FontSize=9,
					Width=850,Height=1100,InternalNote="" });
				SheetFields.Insert(new SheetField { SheetNum=sheetNum,FieldType=SheetFieldType.ComboBox,FieldName="Side",FieldValue=side+";Left|Right",ReportableName=reportable,FontName="Arial",FontSize=9,
					RadioButtonGroup="",RadioButtonValue="",UiLabelMobile="",UiLabelMobileRadioButton="" });
				Assert.AreEqual("Side: "+side+".",FillLetter(patient,"Side: [ExamSheet:Example exam;Side]."));
			}
		}

		///<summary>The completed procedures of a referral letter looked for a provider with the number of the procedure: the column was empty, or named somebody else.</summary>
		[TestMethod]
		public void ReferralLetter_CompletedProcedures_NameTheirOwnProvider() {
			long provNum=ProviderT.CreateProvider("ExDone");
			long provNumOther=ProviderT.CreateProvider("ExOther");
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.ReferralLetter,SheetFields=new List<SheetField>(),Parameters=SheetParameter.GetForType(SheetTypeEnum.ReferralLetter) };
			SheetParameter.SetParameter(sheet,"PatNum",1L);
			SheetParameter.SetParameter(sheet,"CompletedProcs",new List<Procedure> { new Procedure { ProcNum=provNumOther,ProvNum=provNum,ProcDate=new DateTime(2026,3,2),ToothNum="",Surf="",Note="" } });
			Assert.AreEqual("ExDone",OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(sheet,null,"ReferralLetterProceduresCompleted",null,null).Rows[0]["Prov"].ToString());
		}

		///<summary>A consent form or a lab slip for the crown on tooth 3 named the crown on 14 too: the chosen procedures were looked up by their code. And the dates of the last visits were looked for among those codes only, so they were blank.</summary>
		[TestMethod]
		public void ChosenProcedures_OnlyThemselves_AndTheRestAsWithoutAChoice() {
			Patient patient=PatientT.CreatePatient(Guid.NewGuid().ToString("N").Substring(0,6),birthDate:new DateTime(1980,4,12));
			CodeGroupT.Upsert("Exam Codes","D0120",EnumCodeGroupFixed.Exam);
			ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,procDate:new DateTime(2026,3,2));
			Procedure procedure3=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"3",1000);
			ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"14",1100);
			const string TEXT="[treatmentPlanProcs]|[dateLastExam]";
			string textAll=FillLetter(patient,TEXT);
			StringAssert.Contains(textAll,"$1,000.00");
			StringAssert.Contains(textAll,"$1,100.00");
			string text=FillLetter(patient,TEXT,StaticTextData.GetForChosenProcs(new List<long> { procedure3.ProcNum }));
			StringAssert.Contains(text,"$1,000.00");
			Assert.IsFalse(text.Contains("$1,100.00"),text);
			StringAssert.EndsWith(text,"|3/2/2026");
			Assert.AreEqual(textAll,FillLetter(patient,TEXT,StaticTextData.GetForChosenProcs(new List<long>())),"Nothing chosen: every planned procedure.");
			Assert.AreEqual(textAll,FillLetter(patient,TEXT,StaticTextData.GetForChosenProcs(null)));
		}

		///<summary>Fills a patient letter holding the text the way the Patient Letter window does, and returns the filled text.</summary>
		private static string FillLetter(Patient patient,string letterText=LETTER_TEXT,StaticTextData staticTextData=null) {
			SheetDef sheetDef=new SheetDef(SheetTypeEnum.PatientLetter) {
				Description="Secondary insurance letter (synthetic)",
				FontName="Arial",
				FontSize=10,
				Width=850,
				Height=1100,
			};
			sheetDef.SheetFieldDefs.Add(SheetFieldDef.NewStaticText(letterText,10,"Arial",false,50,50,750,60));
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,patient.PatNum);
			SheetParameter.SetParameter(sheet,"PatNum",patient.PatNum);
			Assert.AreEqual("",SheetFiller.FillFields(sheet,staticTextData:staticTextData));
			return sheet.SheetFields.Single(x => x.FieldType==SheetFieldType.StaticText).FieldValue;
		}
	}
}

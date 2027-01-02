// Database tests for desktop eForms (package A-EF1) on a scratch MariaDB database upgraded to the Open Dental 25.3.48 schema by the fork
// migration runner. Synthetic patients and forms only. Skipped (inconclusive) when the local MariaDB does not answer, or when EFORM_TEST_DB=skip.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EFormTests {
	[TestClass]
	public class EFormDbTests {
		private static readonly string DB_NAME=TestDb.ScratchName("ef1");
		private static string _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=TestDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			TestDb.CreateFresh25_3(DB_NAME);
			Security.CurUser=Userods.GetFirstOrDefault(x => true)??new Userod() { UserNum=1,UserName="Admin" };
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null || Environment.GetEnvironmentVariable("EFORM_KEEP_DB")=="1") {
				return;
			}
			try {
				TestDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//Harmless; the name is unique to this run.
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			TestDb.Connect(DB_NAME);
		}

		private static Patient InsertPatient(string fName,string lName,long guarantor=0) {
			Patient patient=new Patient();
			patient.FName=fName;
			patient.LName=lName;
			patient.PatStatus=PatientStatus.Patient;
			patient.Address="";
			patient.City="";
			patient.State="";
			patient.Zip="";
			patient.WirelessPhone="";
			Patients.Insert(patient,false);
			Patient patientOld=patient.Copy();
			patient.Guarantor=guarantor==0 ? patient.PatNum : guarantor;
			Patients.Update(patient,patientOld);
			return patient;
		}

		private static EForm SaveForm(long patNum,EnumEFormStatus status,params EFormField[] arrayFields) {
			EForm eForm=new EForm();
			eForm.IsNew=true;
			eForm.PatNum=patNum;
			eForm.Description="Synthetic registration";
			eForm.DateTimeShown=DateTime.Now;
			eForm.Status=status;
			eForm.ListEFormFields=arrayFields.ToList();
			for(int i=0;i<arrayFields.Length;i++) {
				arrayFields[i].PatNum=patNum;
				arrayFields[i].ItemOrder=i;
			}
			EForms.SaveNewEForms(new List<EForm>() { eForm });
			return eForm;
		}

		[TestMethod]
		public void StoredRemovedStatuses_LoadAsFilled() {
			Patient patient=InsertPatient("Status","Sample");
			DataCore.NonQ("INSERT INTO eform (FormType,PatNum,DateTimeShown,Description,DateTEdited,MaxWidth,EFormDefNum,Status,RevID,ShowLabelsBold,"
				+"SpaceBelowEachField,SpaceToRightEachField,SaveImageCategory) VALUES "
				+"(0,"+patient.PatNum+",NOW(),'old imported',NOW(),450,0,3,0,0,-1,-1,0),"
				+"(0,"+patient.PatNum+",NOW(),'old unmatched',NOW(),450,0,4,0,0,-1,-1,0),"
				+"(0,"+patient.PatNum+",NOW(),'office form',NOW(),450,0,0,0,0,-1,-1,0)");
			List<EForm> listEForms=EForms.GetForPatient(patient.PatNum);
			Assert.AreEqual(3,listEForms.Count);
			Assert.AreEqual(2,listEForms.Count(x => x.Status==EnumEFormStatus.Filled));
			Assert.AreEqual(2,EForms.GetForPatient(patient.PatNum,EnumEFormStatus.Filled).Count);
			Assert.AreEqual(1,EForms.GetForPatient(patient.PatNum,EnumEFormStatus.None).Count);
			long eFormNumImported=listEForms.First(x => x.Description=="old imported").EFormNum;
			Assert.AreEqual(EnumEFormStatus.Filled,EForms.GetEForm(eFormNumImported).Status);
		}

		[TestMethod]
		public void EnglishCopies_SavedOnInsert() {
			Patient patient=InsertPatient("Lang","Sample");
			EFormFieldDef eFormFieldDef=new EFormFieldDef();
			eFormFieldDef.FieldType=EnumEFormFieldType.RadioButtons;
			eFormFieldDef.ValueLabel="Do you smoke?";
			eFormFieldDef.PickListVis="Yes|No";
			eFormFieldDef.PickListDb="|";
			eFormFieldDef.DbLink="";
			eFormFieldDef.ConditionalParent="";
			eFormFieldDef.ConditionalValue="";
			eFormFieldDef.ReportableName="";
			EFormField eFormFieldTranslated=EFormFields.FromDef(eFormFieldDef,patient.PatNum);
			//What EForms.TranslateFields does for a patient whose language has translations:
			eFormFieldTranslated.ValueLabel="¿Fuma usted?";
			eFormFieldTranslated.PickListVis="Sí|No";
			EFormField eFormFieldOld=EFormLogicTests.Field(EnumEFormFieldType.TextField,"","","Comments");//made without FromDef
			EForm eForm=SaveForm(patient.PatNum,EnumEFormStatus.None,eFormFieldTranslated,eFormFieldOld);
			DataTable table=DataCore.GetTable("SELECT ValueLabel,ValueLabelEnglish,PickListVis,PickListVisEnglish FROM eformfield WHERE EFormNum="
				+eForm.EFormNum+" ORDER BY ItemOrder");
			Assert.AreEqual("¿Fuma usted?",table.Rows[0]["ValueLabel"].ToString());
			Assert.AreEqual("Do you smoke?",table.Rows[0]["ValueLabelEnglish"].ToString());
			Assert.AreEqual("Yes|No",table.Rows[0]["PickListVisEnglish"].ToString());
			Assert.AreEqual("Comments",table.Rows[1]["ValueLabelEnglish"].ToString());
		}

		[TestMethod]
		public void AutoImport_WritesOnlyFlaggedFieldsAndLogsTheImport() {
			Patient patient=InsertPatient("Old","Keep");
			EFormField eFormFieldPreferred=EFormLogicTests.Field(EnumEFormFieldType.TextField,"Preferred","New");
			eFormFieldPreferred.AutoImport=true;
			EFormField eFormFieldLName=EFormLogicTests.Field(EnumEFormFieldType.TextField,"LName","Other");//reviewed by the office, not auto
			EFormField eFormFieldCity=EFormLogicTests.Field(EnumEFormFieldType.TextField,"City","");
			eFormFieldCity.AutoImport=true;//empty answer: nothing is wiped
			EForm eForm=SaveForm(patient.PatNum,EnumEFormStatus.Filled,eFormFieldPreferred,eFormFieldLName,eFormFieldCity);
			DataCore.NonQ("UPDATE patient SET City='Keepsville' WHERE PatNum="+patient.PatNum);
			List<string> listChanges=EFormImport.ImportAutoFields(eForm);
			Assert.AreEqual(1,listChanges.Count);
			Patient patientDb=Patients.GetPat(patient.PatNum);
			Assert.AreEqual("New",patientDb.Preferred);
			Assert.AreEqual("Keep",patientDb.LName);
			Assert.AreEqual("Keepsville",patientDb.City);
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+(int)EnumPermType.EFormImport+" AND PatNum="+patient.PatNum));
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+(int)EnumPermType.PatientEdit+" AND PatNum="+patient.PatNum
				+" AND LogText LIKE '%eForm #"+eForm.EFormNum+"%'"));
			//Importing never changes the status (Open Dental 25.2).
			Assert.AreEqual(((int)EnumEFormStatus.Filled).ToString(),DataCore.GetScalar("SELECT Status FROM eform WHERE EFormNum="+eForm.EFormNum));
		}

		[TestMethod]
		public void AutoImport_AllergyCheckboxes() {
			Patient patient=InsertPatient("Allergy","Sample");
			AllergyDef allergyDef=new AllergyDef();
			allergyDef.Description="Synthetic Latex";
			AllergyDefs.Insert(allergyDef);
			EFormField eFormFieldLatex=EFormLogicTests.Field(EnumEFormFieldType.CheckBox,"allergy:Synthetic Latex","X");
			eFormFieldLatex.AutoImport=true;
			EFormField eFormFieldNotAuto=EFormLogicTests.Field(EnumEFormFieldType.CheckBox,"allergy:Synthetic Pollen","X");
			EForm eForm=SaveForm(patient.PatNum,EnumEFormStatus.Filled,eFormFieldLatex,eFormFieldNotAuto);
			EFormImport.ImportAutoFields(eForm);
			List<Allergy> listAllergies=Allergies.GetAll(patient.PatNum,showInactive:false);
			Assert.AreEqual(1,listAllergies.Count);
			Assert.AreEqual(allergyDef.AllergyDefNum,listAllergies[0].AllergyDefNum);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM allergydef WHERE Description='Synthetic Pollen'"));
			//Unchecking it on a later form stops nothing by itself: staff are told, and choose.
			eFormFieldLatex.ValueString="";
			EForm eForm2=SaveForm(patient.PatNum,EnumEFormStatus.Filled,eFormFieldLatex);
			Assert.AreEqual(0,EFormImport.ImportAutoFields(eForm2,out List<string> listNotImported).Count);
			Assert.AreEqual(1,Allergies.GetAll(patient.PatNum,showInactive:false).Count);
			Assert.AreEqual("Allergies left in the chart (the form says that the patient does not have them): Synthetic Latex",listNotImported.Single());
		}

		private static EFormField AutoField(string dbLink,string value,EnumEFormFieldType enumEFormFieldType=EnumEFormFieldType.TextField) {
			EFormField eFormField=EFormLogicTests.Field(enumEFormFieldType,dbLink,value);
			eFormField.AutoImport=true;
			return eFormField;
		}

		///<summary>Owner, 2027-01-01: "Only fill gaps and add". What is empty in the chart is filled; what has something else stays, and is told by its field's name, without what stands in it.</summary>
		[TestMethod]
		public void AutoImport_FillsWhatIsEmpty_AndReplacesNothing() {
			Patient patient=InsertPatient("Old","Sample");
			DataCore.NonQ("UPDATE patient SET WirelessPhone='(555)555-0101',Gender="+(int)PatientGender.Unknown+",PreferContactMethod="+(int)ContactMethod.Email+",Birthdate='1980-02-10' WHERE PatNum="+patient.PatNum);
			EForm eForm=SaveForm(patient.PatNum,EnumEFormStatus.None,AutoField("FName","New"),AutoField("LName","Sample"),AutoField("WirelessPhone","(555)555-0102"),AutoField("WkPhone","(555)555-0103"),
				AutoField("Birthdate","1980-02-11",EnumEFormFieldType.DateField),AutoField("Gender","Female",EnumEFormFieldType.RadioButtons),
				AutoField("PreferContactMethod","TextMessage",EnumEFormFieldType.RadioButtons),AutoField("PreferRecallMethod","TextMessage",EnumEFormFieldType.RadioButtons));
			List<string> listChanges=EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			Patient patientDb=Patients.GetPat(patient.PatNum);
			Assert.AreEqual(("Old","(555)555-0101","(555)555-0103"),(patientDb.FName,patientDb.WirelessPhone,patientDb.WkPhone));
			Assert.AreEqual((new DateTime(1980,2,10),PatientGender.Female,ContactMethod.Email,ContactMethod.TextMessage),
				(patientDb.Birthdate.Date,patientDb.Gender,patientDb.PreferContactMethod,patientDb.PreferRecallMethod));
			Assert.AreEqual(3,listChanges.Count,string.Join(" | ",listChanges));
			Assert.AreEqual("Patient information not imported: to be compared with the chart: FName, WirelessPhone, Birthdate, PreferContactMethod",listNotImported.Single());
			StringAssert.EndsWith(EFormImport.GetNotImportedMessage(listNotImported),"Compare the two, then use Import on the form for what the chart is to have.");
			Assert.AreEqual(0,EFormImport.ImportAutoFields(eForm,out listNotImported).Count,"Nothing is left to fill.");
		}

		///<summary>An answer that differs from the chart only in capitals, blanks or a number's punctuation is the same one: it waits for nobody, and the chart's stays. An extension is no punctuation.</summary>
		[TestMethod]
		public void AutoImport_WrittenInAnotherWay_IsTheSame() {
			Patient patient=InsertPatient("Robin","Sample");
			DataCore.NonQ("UPDATE patient SET WirelessPhone='(555)555-0101',WkPhone='(555)555-0102',Address='1 Sample St',City='Testville',State='CA',Zip='90001' WHERE PatNum="+patient.PatNum);
			EForm eForm=SaveForm(patient.PatNum,EnumEFormStatus.None,AutoField("FName","ROBIN"),AutoField("WirelessPhone","555.555.0101"),AutoField("WkPhone","(555)555-0102 x"),
				AutoField("Address","1  sample st"),AutoField("City","Testville "),AutoField("State","ca"),AutoField("Zip","90001"));
			List<string> listChanges=EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			Patient patientDb=Patients.GetPat(patient.PatNum);
			Assert.AreEqual("Robin|(555)555-0101|(555)555-0102|1 Sample St|Testville|CA|90001",
				string.Join("|",patientDb.FName,patientDb.WirelessPhone,patientDb.WkPhone,patientDb.Address,patientDb.City,patientDb.State,patientDb.Zip));
			Assert.AreEqual(0,listChanges.Count,string.Join(" | ",listChanges));
			StringAssert.EndsWith(listNotImported.Single(),"to be compared with the chart: WkPhone");
		}

		///<summary>No address is put together of two: one that the chart has in part waits whole, and an empty one is filled whole. So it is with an emergency contact's name and phone.</summary>
		[TestMethod]
		public void AutoImport_AnAddressIsOneThing() {
			foreach(bool isEmpty in new[] { true,false }) {
				Patient patient=InsertPatient("Address","Sample");
				if(!isEmpty) {
					DataCore.NonQ("UPDATE patient SET Address='1 Sample St',City='Testville' WHERE PatNum="+patient.PatNum);
					PatientNotes.Refresh(patient.PatNum,patient.PatNum);
					DataCore.NonQ("UPDATE patientnote SET ICEName='Robin Sample' WHERE PatNum="+patient.PatNum);
				}
				EForm eForm=SaveForm(patient.PatNum,EnumEFormStatus.None,AutoField("Address","2 Other Rd"),AutoField("Address2","Apt 3"),AutoField("City","Testville"),AutoField("State","CA"),AutoField("Zip","90002"),
					AutoField("ICEName","Kim Sample"),AutoField("ICEPhone","(555)555-0104"));
				EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
				Patient patientDb=Patients.GetPat(patient.PatNum);
				PatientNote patientNote=PatientNotes.Refresh(patient.PatNum,patient.PatNum);
				Assert.AreEqual(isEmpty ? "2 Other Rd|Apt 3|Testville|CA|90002" : "1 Sample St||Testville||",string.Join("|",patientDb.Address,patientDb.Address2,patientDb.City,patientDb.State,patientDb.Zip));
				Assert.AreEqual(isEmpty ? "Kim Sample|(555)555-0104" : "Robin Sample|",patientNote.ICEName+"|"+patientNote.ICEPhone);
				if(isEmpty) {
					Assert.AreEqual(0,listNotImported.Count,string.Join(" | ",listNotImported));
					continue;
				}
				StringAssert.EndsWith(listNotImported.Single(),"to be compared with the chart: Address, Address2, State, Zip, ICEName, ICEPhone");
			}
		}

		///<summary>The practice set a part of the address, or of the emergency contact, not to import by itself: while the chart doesn't have that answer a person looks at it, so nothing of the rest is filled beside the old street.
		///It is filled when the chart has the same answer already.</summary>
		[TestMethod]
		[DataRow("1 Sample St","2 Other Rd",false)]
		[DataRow("","2 Other Rd",false)]
		[DataRow("2 Other Rd","2 other rd",true)]
		[DataRow("","",true)]
		public void AutoImport_APartThatIsNotSetToImport_HoldsTheRest(string streetChart,string streetForm,bool isFilled) {
			Patient patient=InsertPatient("ByHand","Sample");
			DataCore.NonQ("UPDATE patient SET Address='"+streetChart+"' WHERE PatNum="+patient.PatNum);
			PatientNotes.Refresh(patient.PatNum,patient.PatNum);
			EFormField eFormFieldStreet=AutoField("Address",streetForm);
			eFormFieldStreet.AutoImport=false;
			EFormField eFormFieldName=AutoField("ICEName","Kim Sample");
			eFormFieldName.AutoImport=false;
			EForm eForm=SaveForm(patient.PatNum,EnumEFormStatus.None,eFormFieldStreet,AutoField("City","Testville"),AutoField("Zip","90002"),eFormFieldName,AutoField("ICEPhone","(555)555-0104"));
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			Patient patientDb=Patients.GetPat(patient.PatNum);
			Assert.AreEqual(streetChart+(isFilled ? "|Testville|90002" : "||"),string.Join("|",patientDb.Address,patientDb.City,patientDb.Zip));
			Assert.AreEqual("|",string.Join("|",PatientNotes.Refresh(patient.PatNum,patient.PatNum).ICEName,PatientNotes.Refresh(patient.PatNum,patient.PatNum).ICEPhone),"The name waits, so the phone number does.");
			StringAssert.EndsWith(listNotImported.Single(),"to be compared with the chart: "+(isFilled ? "" : "Address, City, Zip, ")+"ICEName, ICEPhone");
		}

		///<summary>A city that the chart lacks is filled only beside the street that the form gives too. When the form leaves the street blank, nobody knows whether it is the city of the old one. So it is with a contact's name and number.
		///An empty address takes what the form gives.</summary>
		[TestMethod]
		[DataRow("1 Sample St","1  SAMPLE st",true)]
		[DataRow("1 Sample St","",false)]
		[DataRow("","2 Other Rd",true)]
		[DataRow("","",true)]
		public void AutoImport_ACityBesideAnOldStreet_WaitsUnlessTheFormHasThatStreet(string streetChart,string streetForm,bool isFilled) {
			Patient patient=InsertPatient("Street","Sample");
			string nameChart=streetChart=="" ? "" : "Robin Sample";
			string nameForm=streetForm=="" ? "" : streetChart=="" ? "Kim Sample" : "robin  sample";
			DataCore.NonQ("UPDATE patient SET Address='"+streetChart+"' WHERE PatNum="+patient.PatNum);
			PatientNotes.Refresh(patient.PatNum,patient.PatNum);
			DataCore.NonQ("UPDATE patientnote SET ICEName='"+nameChart+"' WHERE PatNum="+patient.PatNum);
			EForm eForm=SaveForm(patient.PatNum,EnumEFormStatus.None,AutoField("Address",streetForm),AutoField("City","Testville"),AutoField("Zip","90002"),AutoField("ICEName",nameForm),AutoField("ICEPhone","(555)555-0104"));
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			Patient patientDb=Patients.GetPat(patient.PatNum);
			PatientNote patientNote=PatientNotes.Refresh(patient.PatNum,patient.PatNum);
			Assert.AreEqual((streetChart=="" ? streetForm : streetChart)+(isFilled ? "|Testville|90002" : "||"),string.Join("|",patientDb.Address,patientDb.City,patientDb.Zip));
			Assert.AreEqual((nameChart=="" ? nameForm : nameChart)+(isFilled ? "|(555)555-0104" : "|"),patientNote.ICEName+"|"+patientNote.ICEPhone);
			Assert.AreEqual(isFilled ? "" : "Patient information not imported: to be compared with the chart: City, Zip, ICEPhone",string.Join("|",listNotImported));
		}

		///<summary>None and a No stop nothing by themselves; what the patient has without them being about it is not named; a Yes is added.</summary>
		[TestMethod]
		public void AutoImport_NoneAndNo_StopNothing_AndAYesIsAdded() {
			Patient patient=InsertPatient("Denied","Sample");
			AllergyDefs.Insert(new AllergyDef { Description="Synthetic Dust" });//a name that the lists lack is another matter (EFormGapCasesDbTests)
			AllergyDefs.Insert(new AllergyDef { Description="Synthetic Wool" });
			DiseaseDefs.Insert(new DiseaseDef { DiseaseName="Synthetic Gout" });
			DiseaseDefs.RefreshCache();
			EForm eFormYes=SaveForm(patient.PatNum,EnumEFormStatus.None,AutoField("allergy:Synthetic Dust","X",EnumEFormFieldType.CheckBox),AutoField("allergy:Synthetic Wool","X",EnumEFormFieldType.CheckBox),
				AutoField("problem:Synthetic Gout","X",EnumEFormFieldType.CheckBox));
			Assert.AreEqual(3,EFormImport.ImportAutoFields(eFormYes,out List<string> listNotImported).Count);
			Assert.AreEqual(0,listNotImported.Count);
			EForm eFormNo=SaveForm(patient.PatNum,EnumEFormStatus.None,AutoField("allergy:Synthetic Dust","N",EnumEFormFieldType.RadioButtons),AutoField("problemsNone","X",EnumEFormFieldType.CheckBox));
			Assert.AreEqual(0,EFormImport.ImportAutoFields(eFormNo,out listNotImported).Count);
			CollectionAssert.AreEqual(new[] { "Allergies left in the chart (the form says that the patient does not have them): Synthetic Dust",
				"Problems left in the chart (the form says that the patient does not have them): Synthetic Gout" },listNotImported);
			Assert.AreEqual((2,1),(Allergies.GetAll(patient.PatNum,showInactive:false).Count,Diseases.Refresh(patient.PatNum,showActiveOnly:true).Count));
		}

		[TestMethod]
		public void Prefill_FromGuarantorThroughTheFiller() {
			Patient patientGuarantor=InsertPatient("Parent","Prefill");
			Patient patientOld=patientGuarantor.Copy();
			patientGuarantor.Address="200 Synthetic Rd";
			patientGuarantor.City="Faketown";
			Patients.Update(patientGuarantor,patientOld);
			Patient patientChild=InsertPatient("Child","Prefill",patientGuarantor.PatNum);
			EFormFieldDef eFormFieldDefAddress=new EFormFieldDef();
			eFormFieldDefAddress.FieldType=EnumEFormFieldType.TextField;
			eFormFieldDefAddress.DbLink="Address";
			eFormFieldDefAddress.ValueLabel="Address";
			eFormFieldDefAddress.PickListVis="";
			eFormFieldDefAddress.PickListDb="";
			eFormFieldDefAddress.ConditionalParent="";
			eFormFieldDefAddress.ConditionalValue="";
			eFormFieldDefAddress.ReportableName="";
			eFormFieldDefAddress.PrefillFromGuar=true;
			EFormFieldDef eFormFieldDefCity=eFormFieldDefAddress.Copy();
			eFormFieldDefCity.DbLink="City";
			eFormFieldDefCity.ValueLabel="City";
			eFormFieldDefCity.PrefillFromGuar=false;
			EFormDef eFormDef=new EFormDef();
			eFormDef.Description="Synthetic child form";
			eFormDef.ListEFormFieldDefs=new List<EFormFieldDef>() { eFormFieldDefAddress,eFormFieldDefCity };
			EForm eFormChild=EForms.CreateEFormFromEFormDef(eFormDef,patientChild.PatNum,EnumEFormStatus.None);
			EFormFiller.FillFields(eFormChild);
			Assert.AreEqual("200 Synthetic Rd",eFormChild.ListEFormFields[0].ValueString);
			Assert.AreEqual("",eFormChild.ListEFormFields[1].ValueString,"City is not marked Prefill from Guarantor");
			//The guarantor's own form is filled from the guarantor only.
			EForm eFormGuarantor=EForms.CreateEFormFromEFormDef(eFormDef,patientGuarantor.PatNum,EnumEFormStatus.None);
			EFormFiller.FillFields(eFormGuarantor);
			Assert.AreEqual("200 Synthetic Rd",eFormGuarantor.ListEFormFields[0].ValueString);
		}

		///<summary>An eForm with a box for other allergies or problems could not be made for a patient who has one whose definition no longer exists.</summary>
		[TestMethod]
		public void Fill_AnAllergyAndAProblemWithoutADefinition_AreLeftOut() {
			Patient patient=InsertPatient("Nameless","Fill");
			AllergyDef allergyDef=new AllergyDef { Description="Example allergy" };
			AllergyDefs.Insert(allergyDef);
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName="Example problem",ICD9Code="",Icd10Code="",SnomedCode="" };
			DiseaseDefs.Insert(diseaseDef);
			DiseaseDefs.RefreshCache();
			foreach(long num in new[] { 987654321L,allergyDef.AllergyDefNum }) {
				Allergies.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=num,Reaction="",StatusIsActive=true });
			}
			foreach(long num in new[] { 987654321L,diseaseDef.DiseaseDefNum }) {
				Diseases.Insert(new Disease { PatNum=patient.PatNum,DiseaseDefNum=num,PatNote="",ProbStatus=ProblemStatus.Active });
			}
			EForm eForm=new EForm { PatNum=patient.PatNum,ListEFormFields=new[] { "allergiesOther","problemsOther" }
				.Select(x => new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink=x,ValueLabel="",ValueString="" }).ToList() };
			EFormFiller.FillFields(eForm);
			Assert.AreEqual("Example allergy",eForm.ListEFormFields[0].ValueString);
			Assert.AreEqual("Example problem",eForm.ListEFormFields[1].ValueString);
		}

		///<summary>A label in the patient's language kept its words in square brackets: the English one was filled in, then replaced by the translation.</summary>
		[TestMethod]
		public void Fill_InThePatientsLanguage_FillsTheTranslatedLabels() {
			Patient patient=InsertPatient("Maria","Example");
			long InsertTranslated(string label,string translation) {
				EFormFieldDef eFormFieldDef=new EFormFieldDef { EFormDefNum=78,ValueLabel=label };
				EFormFieldDefs.Insert(eFormFieldDef);
				LanguagePats.Insert(new LanguagePat { EFormFieldDefNum=eFormFieldDef.EFormFieldDefNum,Language="spa",Translation=translation,PrefName="" });
				return eFormFieldDef.EFormFieldDefNum;
			}
			long defNumLabel=InsertTranslated("Hello [nameF]","Hola [nameF]");
			long defNumInsPick=InsertTranslated("Insurance","Seguro|Ninguno|Nuevo|Actual");
			LanguagePats.RefreshCache();
			EForm GetNew() {
				return new EForm { PatNum=patient.PatNum,ListEFormFields=new List<EFormField> {
					new EFormField { FieldType=EnumEFormFieldType.Label,EFormFieldDefNum=defNumLabel,ValueLabel="Hello [nameF]",ValueLabelEnglish="Hello [nameF]",DbLink="",ValueString="" },
					new EFormField { FieldType=EnumEFormFieldType.InsPick,EFormFieldDefNum=defNumInsPick,ValueLabel="Insurance",ValueLabelEnglish="Insurance",PickListVis="None|New|Existing",
						PickListVisEnglish="None|New|Existing",DbLink="",ValueString="",ConditionalParent="" },
					new EFormField { FieldType=EnumEFormFieldType.TextField,ValueLabel="City",DbLink="City",ValueString="old",ConditionalParent="Insurance" },
				} };
			}
			EForm eForm=GetNew();
			EFormFiller.TranslateAndFill(eForm,"spa");
			Assert.AreEqual("Hola Maria",eForm.ListEFormFields[0].ValueLabel);
			Assert.AreEqual("Seguro",eForm.ListEFormFields[1].ValueLabel);
			Assert.AreEqual("",eForm.ListEFormFields[2].ValueString,"The fields under a translated question are still found.");
			eForm=GetNew();
			EFormFiller.TranslateAndFill(eForm,"");
			Assert.AreEqual("Hello Maria",eForm.ListEFormFields[0].ValueLabel);
		}

		[TestMethod]
		public void HiddenMedications_AreNotLinkedOnImport() {
			Medication medicationHidden=new Medication();
			medicationHidden.MedName="Hiddenolol";
			medicationHidden.IsHidden=true;
			Medications.Insert(medicationHidden);
			Medication medicationVisible=new Medication();
			medicationVisible.MedName="Visibolol";
			Medications.Insert(medicationVisible);
			Medications.RefreshCache();
			Assert.IsNull(EFormImport.FindMedicationForImport("hiddenolol"));
			Medication medicationFound=EFormImport.FindMedicationForImport(" Visibolol ");
			Assert.IsNotNull(medicationFound);
			Assert.AreEqual(medicationVisible.MedicationNum,medicationFound.MedicationNum);
		}
	}
}

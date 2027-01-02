// Unit tests for desktop eForms (package A-EF1) that need no database: prefill from the guarantor, Auto Import field selection and patient
// field mapping, the removed statuses, English copies of translated fields, conditional logic and required fields. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EFormTests {
	[TestClass]
	public class EFormLogicTests {
		internal static EFormField Field(EnumEFormFieldType fieldType,string dbLink,string value,string label="") {
			EFormField eFormField=new EFormField();
			eFormField.FieldType=fieldType;
			eFormField.DbLink=dbLink;
			eFormField.ValueString=value;
			eFormField.ValueLabel=label=="" ? dbLink : label;
			return eFormField;
		}

		internal static EForm Form(params EFormField[] arrayFields) {
			EForm eForm=new EForm();
			eForm.ListEFormFields=arrayFields.ToList();
			return eForm;
		}

		private static Patient Child() {
			Patient patient=new Patient();
			patient.PatNum=2;
			patient.Guarantor=1;
			patient.FName="Kid";
			patient.LName="Sample";
			patient.Address="";
			patient.City="";
			patient.Zip="";
			patient.WirelessPhone="";
			patient.HmPhone="";
			return patient;
		}

		private static Patient Guarantor() {
			Patient patient=new Patient();
			patient.PatNum=1;
			patient.Guarantor=1;
			patient.FName="Parent";
			patient.LName="Sample";
			patient.Address="100 Test Way";
			patient.City="Testville";
			patient.Zip="99999";
			patient.WirelessPhone="(555)555-0100";
			patient.HmPhone="(555)555-0199";
			return patient;
		}

		#region Prefill from guarantor
		[TestMethod]
		public void Prefill_FillsEmptyEligibleFieldsFromGuarantor() {
			EFormField eFormFieldAddress=Field(EnumEFormFieldType.TextField,"Address","");
			eFormFieldAddress.PrefillFromGuar=true;
			EFormField eFormFieldWireless=Field(EnumEFormFieldType.TextField,"WirelessPhone","");
			eFormFieldWireless.PrefillFromGuar=true;
			EForm eForm=Form(eFormFieldAddress,eFormFieldWireless);
			EFormFiller.ApplyPrefillFromGuarantor(eForm,Child(),Guarantor());
			Assert.AreEqual("100 Test Way",eFormFieldAddress.ValueString);
			Assert.AreEqual("(555)555-0100",eFormFieldWireless.ValueString);
		}

		[TestMethod]
		public void Prefill_OnlyWhenPatientValueIsEmpty() {
			Patient patient=Child();
			patient.City="Own Town";
			EFormField eFormFieldCity=Field(EnumEFormFieldType.TextField,"City","Own Town");
			eFormFieldCity.PrefillFromGuar=true;
			EFormFiller.ApplyPrefillFromGuarantor(Form(eFormFieldCity),patient,Guarantor());
			Assert.AreEqual("Own Town",eFormFieldCity.ValueString);
		}

		[TestMethod]
		public void Prefill_NotWithoutTheFlag() {
			EFormField eFormFieldAddress=Field(EnumEFormFieldType.TextField,"Address","");
			EFormFiller.ApplyPrefillFromGuarantor(Form(eFormFieldAddress),Child(),Guarantor());
			Assert.AreEqual("",eFormFieldAddress.ValueString);
		}

		[TestMethod]
		public void Prefill_NotForOwnGuarantor() {
			Patient patient=Child();
			patient.Guarantor=patient.PatNum;
			EFormField eFormFieldAddress=Field(EnumEFormFieldType.TextField,"Address","");
			eFormFieldAddress.PrefillFromGuar=true;
			EFormFiller.ApplyPrefillFromGuarantor(Form(eFormFieldAddress),patient,patient);
			Assert.AreEqual("",eFormFieldAddress.ValueString);
			EFormFiller.ApplyPrefillFromGuarantor(Form(eFormFieldAddress),Child(),null);
			Assert.AreEqual("",eFormFieldAddress.ValueString);
		}

		[TestMethod]
		public void Prefill_IgnoresIneligibleLinks() {
			//HmPhone and FName are not in Open Dental's published list for PrefillFromGuar, even if the flag is set.
			EFormField eFormFieldHmPhone=Field(EnumEFormFieldType.TextField,"HmPhone","");
			eFormFieldHmPhone.PrefillFromGuar=true;
			EFormField eFormFieldFName=Field(EnumEFormFieldType.TextField,"FName","");
			eFormFieldFName.PrefillFromGuar=true;
			EFormFiller.ApplyPrefillFromGuarantor(Form(eFormFieldHmPhone,eFormFieldFName),Child(),Guarantor());
			Assert.AreEqual("",eFormFieldHmPhone.ValueString);
			Assert.AreEqual("",eFormFieldFName.ValueString);
		}

		[TestMethod]
		public void Prefill_EligibleListMatchesPublishedDocs() {
			CollectionAssert.AreEquivalent(new[] { "Address","Address2","City","State","Zip","WirelessPhone" },EFormFieldsAvailable.GetList_PrefillFromGuar());
			Assert.IsFalse(EFormFieldsAvailable.IsPrefillFromGuarAllowed(""));
			Assert.IsFalse(EFormFieldsAvailable.IsPrefillFromGuarAllowed("FName"));
		}
		#endregion Prefill from guarantor

		#region Auto import
		///<summary>Bug 126 of docs/specs/api-chart-clinical.md: None answers a required entry of its kind, and an entry a required None. None beside an
		///entry is refused as before.</summary>
		[TestMethod]
		[DataRow("allergiesNone","allergiesOther","allergy:Latex")]
		[DataRow("problemsNone","problemsOther","problem:Asthma")]
		public void Required_NoneAndAnEntry_AnswerEachOther(string linkNone,string linkOther,string linkOne) {
			EFormField eFormFieldNone=Field(EnumEFormFieldType.CheckBox,linkNone,"","None");
			EFormField eFormFieldTyped=Field(EnumEFormFieldType.TextField,linkOther,"","Others");
			EFormField eFormFieldYesNo=Field(EnumEFormFieldType.RadioButtons,linkOne,"","One");
			EForm eForm=Form(eFormFieldNone,eFormFieldTyped,eFormFieldYesNo);
			eForm.ListEFormFields.ForEach(x => x.IsRequired=true);
			string GetError() {
				string error=EForms.ValidateRequired(eForm,isMedNoneChecked:false).ErrorMsg;
				return error!="" ? error : EForms.Validate(eForm,maskedSSNOld:null).ErrorMsg;
			}
			Assert.AreEqual("These fields are required:\r\n\r\nOthers\r\nOne",GetError());
			eFormFieldNone.ValueString="X";
			Assert.AreEqual("",GetError(),"None is the answer to all of them.");
			eFormFieldNone.ValueString="";
			eFormFieldTyped.IsRequired=false;
			eFormFieldYesNo.ValueString="Y";
			Assert.AreEqual("",GetError(),"An entry: None need not be checked.");
			eFormFieldYesNo.IsRequired=false;
			eFormFieldYesNo.ValueString="";
			eFormFieldTyped.ValueString="Something";
			Assert.AreEqual("",GetError(),"Typed: the same.");
			eFormFieldNone.ValueString="X";
			StringAssert.StartsWith(GetError(),"You cannot have 'None' checked and a");
			eFormFieldTyped.ValueString="";
			Assert.AreEqual("",GetError());
			eFormFieldNone.ValueString="";
			StringAssert.StartsWith(GetError(),"If you do not have any");
		}

		[TestMethod]
		public void AutoImport_OnlyFlaggedVisibleAnsweredLinkedFields() {
			EFormField eFormFieldFName=Field(EnumEFormFieldType.TextField,"FName","Ann");
			eFormFieldFName.AutoImport=true;
			EFormField eFormFieldLName=Field(EnumEFormFieldType.TextField,"LName","Zed");//not flagged
			EFormField eFormFieldAddressEmpty=Field(EnumEFormFieldType.TextField,"Address","  ");
			eFormFieldAddressEmpty.AutoImport=true;//empty answers never wipe data
			EFormField eFormFieldNoLink=Field(EnumEFormFieldType.TextField,"","free text","Comments");
			eFormFieldNoLink.AutoImport=true;
			EFormField eFormFieldWkPhoneOnUnsupported=Field(EnumEFormFieldType.TextField,"ins1GroupNum","123");
			eFormFieldWkPhoneOnUnsupported.AutoImport=true;//insurance text links are not in the published Auto Import list
			EFormField eFormFieldAllergyNone=Field(EnumEFormFieldType.CheckBox,"allergiesNone","");
			eFormFieldAllergyNone.AutoImport=true;//an unchecked box is still an answer
			List<EFormField> listEFormFields=EFormImport.GetAutoImportFields(Form(eFormFieldFName,eFormFieldLName,eFormFieldAddressEmpty,eFormFieldNoLink,
				eFormFieldWkPhoneOnUnsupported,eFormFieldAllergyNone));
			CollectionAssert.AreEqual(new[] { eFormFieldFName,eFormFieldAllergyNone },listEFormFields);
		}

		[TestMethod]
		public void AutoImport_SkipsFieldsHiddenByConditionalLogic() {
			EFormField eFormFieldParent=Field(EnumEFormFieldType.CheckBox,"","","Has a nickname");
			EFormField eFormFieldChild=Field(EnumEFormFieldType.TextField,"Preferred","Bo");
			eFormFieldChild.AutoImport=true;
			eFormFieldChild.ConditionalParent="Has a nickname";
			eFormFieldChild.ConditionalValue="X";
			EForm eForm=Form(eFormFieldParent,eFormFieldChild);
			Assert.AreEqual(0,EFormImport.GetAutoImportFields(eForm).Count);
			eFormFieldParent.ValueString="X";
			CollectionAssert.AreEqual(new[] { eFormFieldChild },EFormImport.GetAutoImportFields(eForm));
		}

		[TestMethod]
		public void AutoImport_WritesOnlyFlaggedFieldsOntoThePatient() {
			EFormField eFormFieldFName=Field(EnumEFormFieldType.TextField,"FName","Ann");
			eFormFieldFName.AutoImport=true;
			EFormField eFormFieldLName=Field(EnumEFormFieldType.TextField,"LName","Changed");
			EFormField eFormFieldGender=Field(EnumEFormFieldType.RadioButtons,"Gender","Female");
			eFormFieldGender.AutoImport=true;
			EFormField eFormFieldIce=Field(EnumEFormFieldType.TextField,"ICEName","Contact Person");
			eFormFieldIce.AutoImport=true;
			EForm eForm=Form(eFormFieldFName,eFormFieldLName,eFormFieldGender,eFormFieldIce);
			Patient patient=Child();
			patient.Gender=PatientGender.Unknown;
			PatientNote patientNote=new PatientNote();
			patientNote.ICEName="";
			List<string> listChanges=EFormImport.ApplyPatientFields(EFormImport.GetAutoImportFields(eForm),patient,patientNote);
			Assert.AreEqual("Ann",patient.FName);
			Assert.AreEqual("Sample",patient.LName);
			Assert.AreEqual(PatientGender.Female,patient.Gender);
			Assert.AreEqual("Contact Person",patientNote.ICEName);
			Assert.AreEqual(3,listChanges.Count);
		}

		[TestMethod]
		public void AutoImport_SkipsUnreadableValuesAndKeepsSsnOutOfTheLog() {
			Patient patient=Child();
			patient.Gender=PatientGender.Male;
			patient.SSN="";
			patient.Birthdate=new DateTime(2015,1,2);
			List<EFormField> listEFormFields=new List<EFormField>() {
				Field(EnumEFormFieldType.RadioButtons,"Gender","NotAGender"),
				Field(EnumEFormFieldType.DateField,"Birthdate","not a date"),
				Field(EnumEFormFieldType.TextField,"SSN","123-45-6789"),
				Field(EnumEFormFieldType.RadioButtons,"StudentStatus","Q"),
			};
			List<string> listChanges=EFormImport.ApplyPatientFields(listEFormFields,patient,new PatientNote());
			Assert.AreEqual(PatientGender.Male,patient.Gender);
			Assert.AreEqual(new DateTime(2015,1,2),patient.Birthdate);
			Assert.AreEqual(1,listChanges.Count);
			Assert.IsFalse(listChanges[0].Contains("6789"));
		}

		///<summary>Bug 45 (docs/specs/api-patients.md): a number or birth date shown as a mask says nothing about the patient's own.</summary>
		[TestMethod]
		[DataRow("xxx-xx-1234")]
		[DataRow("XXX-XX-1234")]
		[DataRow("***-**-1234")]
		[DataRow("xxxxx1234")]
		[DataRow("xxxxxxxxx")]
		public void AutoImport_AMaskedNumberOrBirthdate_ChangesNothing(string ssn) {
			foreach(string ssnStored in new[] { "123456789","" }) {
				Patient patient=Child();
				patient.SSN=ssnStored;
				patient.Birthdate=new DateTime(2015,1,2);
				List<EFormField> listEFormFields=new List<EFormField>() { Field(EnumEFormFieldType.TextField,"SSN",ssn),Field(EnumEFormFieldType.DateField,"Birthdate","xx/xx/xxxx") };
				Assert.AreEqual(0,EFormImport.ApplyPatientFields(listEFormFields,patient,new PatientNote()).Count);
				Assert.AreEqual(ssnStored,patient.SSN);
				Assert.AreEqual(new DateTime(2015,1,2),patient.Birthdate);
			}
		}

		///<summary>What the program shows as a mask is known as one, whatever number it hides; a real number, also a foreign one that begins with an X, is not.</summary>
		[TestMethod]
		public void AMask_IsKnown_AndARealNumberIsNone() {
			foreach(string ssn in new[] { "123456789","12345","1234567","X1234567L","AB123456C" }) {
				string mask=Patients.SSNFormatHelper(ssn,true);
				Assert.IsTrue(Patients.IsSSNMasked(mask,ssn),mask);
				Assert.IsFalse(Patients.IsSSNMasked(ssn,ssn),ssn);
				Assert.IsFalse(Patients.IsSSNMasked(ssn),ssn);
				Assert.AreEqual(mask,Patients.SSNFormatHelper(mask,true),"a mask stays as it is");
			}
			Assert.IsTrue(Patients.IsSSNMasked("\u2022\u2022\u2022 \u2022\u2022 1234"));
			foreach(string ssn in new[] { "","1234","123-45-6789","x2345","X" }) {
				Assert.IsFalse(Patients.IsSSNMasked(ssn,"987654321"),ssn);
			}
			Assert.IsFalse(Patients.IsSSNMasked(null));
			Assert.IsTrue(Patients.IsDOBMasked(Patients.DOBFormatHelper(new DateTime(1980,2,10),true)));
			foreach(string birthdate in new[] { "xx/xx/xxxx","XX-XX-XXXX","**/**/1980","xxxxxxxx" }) {
				Assert.IsTrue(Patients.IsDOBMasked(birthdate),birthdate);
			}
			foreach(string birthdate in new[] { null,"","02/10/1980","19800210","not a date","X" }) {
				Assert.IsFalse(Patients.IsDOBMasked(birthdate),birthdate);
			}
		}

		[TestMethod]
		public void AutoImport_AllowedLinksFollowPublishedDocs() {
			Assert.IsTrue(EFormFieldsAvailable.IsAutoImportAllowed("FName"));
			Assert.IsTrue(EFormFieldsAvailable.IsAutoImportAllowed("allergy:Penicillin"));
			Assert.IsTrue(EFormFieldsAvailable.IsAutoImportAllowed("problem:Asthma"));
			Assert.IsTrue(EFormFieldsAvailable.IsAutoImportAllowed("referredFrom"));
			Assert.IsFalse(EFormFieldsAvailable.IsAutoImportAllowed(""));
			Assert.IsFalse(EFormFieldsAvailable.IsAutoImportAllowed("None"));
			Assert.IsFalse(EFormFieldsAvailable.IsAutoImportAllowed("StateNoValidation"));
			Assert.IsFalse(EFormFieldsAvailable.IsAutoImportAllowed("ins1CarrierName"));
		}

		[TestMethod]
		public void AutoImport_RunsOnlyOnTheSaveThatFirstInsertsTheForm() {
			EForm eForm=new EForm();
			eForm.PatNum=5;
			eForm.IsNew=true;
			Assert.IsTrue(EFormImport.ShouldAutoImportOnSave(eForm));
			eForm.PatNum=0;
			Assert.IsFalse(EFormImport.ShouldAutoImportOnSave(eForm),"no patient to import into");
			//A form already in the database is never imported again, whatever its status. Open Dental leaves desktop-filled forms at None, so an
			//adopted None form with Auto Import fields must not be imported by re-saving it.
			eForm.PatNum=5;
			eForm.IsNew=false;
			foreach(EnumEFormStatus status in new[] { EnumEFormStatus.None,EnumEFormStatus.ShowInEClipboard,EnumEFormStatus.Filled }) {
				eForm.Status=status;
				Assert.IsFalse(EFormImport.ShouldAutoImportOnSave(eForm),status.ToString());
			}
		}

		[TestMethod]
		public void AutoImport_YesNoOfAllergyAndProblemFields() {
			Assert.AreEqual(true,EFormImport.GetYesNo(Field(EnumEFormFieldType.CheckBox,"allergy:Latex","X")));
			Assert.AreEqual(false,EFormImport.GetYesNo(Field(EnumEFormFieldType.CheckBox,"allergy:Latex","")));
			Assert.AreEqual(true,EFormImport.GetYesNo(Field(EnumEFormFieldType.RadioButtons,"problem:Asthma","Y")));
			Assert.AreEqual(false,EFormImport.GetYesNo(Field(EnumEFormFieldType.RadioButtons,"problem:Asthma","N")));
			Assert.IsNull(EFormImport.GetYesNo(Field(EnumEFormFieldType.RadioButtons,"problem:Asthma","")));
		}
		#endregion Auto import

		#region Status
		[TestMethod]
		public void Status_RemovedValuesLoadAsFilled() {
			foreach(int stored in new[] { 3,4,99 }) {
				EForm eForm=new EForm();
				eForm.Status=(EnumEFormStatus)stored;
				EForms.NormalizeStatus(eForm);
				Assert.AreEqual(EnumEFormStatus.Filled,eForm.Status,"stored "+stored);
			}
			EForm eFormNone=new EForm();
			eFormNone.Status=EnumEFormStatus.None;
			EForms.NormalizeStatus(eFormNone);
			Assert.AreEqual(EnumEFormStatus.None,eFormNone.Status);
		}

		[TestMethod]
		public void Status_FilledFilterAlsoMatchesRemovedValues() {
			CollectionAssert.AreEquivalent(new[] { 2,3,4 },EForms.GetStatusValuesForFilter(EnumEFormStatus.Filled));
			CollectionAssert.AreEquivalent(new[] { 0 },EForms.GetStatusValuesForFilter(EnumEFormStatus.None));
			Assert.AreEqual(3,Enum.GetValues(typeof(EnumEFormStatus)).Length,"25.2 keeps only None, ShowInEClipboard and Filled");
		}
		#endregion Status

		#region Defs, English copies and conditional logic
		[TestMethod]
		public void FromDef_CopiesFlagsAndKeepsEnglishText() {
			EFormFieldDef eFormFieldDef=new EFormFieldDef();
			eFormFieldDef.FieldType=EnumEFormFieldType.RadioButtons;
			eFormFieldDef.DbLink="";
			eFormFieldDef.ValueLabel="Do you smoke?";
			eFormFieldDef.PickListVis="Yes|No";
			eFormFieldDef.PickListDb="|";
			eFormFieldDef.AutoImport=true;
			eFormFieldDef.PrefillFromGuar=true;
			EFormField eFormField=EFormFields.FromDef(eFormFieldDef);
			Assert.IsTrue(eFormField.AutoImport);
			Assert.IsTrue(eFormField.PrefillFromGuar);
			Assert.AreEqual("Do you smoke?",eFormField.ValueLabelEnglish);
			Assert.AreEqual("Yes|No",eFormField.PickListVisEnglish);
			EFormFieldDef eFormFieldDefBack=EFormFields.ToDef(eFormField);
			Assert.IsTrue(eFormFieldDefBack.AutoImport);
			Assert.IsTrue(eFormFieldDefBack.PrefillFromGuar);
		}

		[TestMethod]
		public void EnsureEnglishCopies_FillsOnlyWhenEmpty() {
			EFormField eFormField=Field(EnumEFormFieldType.TextField,"","","Nombre");
			eFormField.PickListVis="";
			EFormFields.EnsureEnglishCopies(eFormField);
			Assert.AreEqual("Nombre",eFormField.ValueLabelEnglish);
			eFormField.ValueLabelEnglish="Name";
			EFormFields.EnsureEnglishCopies(eFormField);
			Assert.AreEqual("Name",eFormField.ValueLabelEnglish);
		}

		[TestMethod]
		public void ConditionalLogic_UsesEnglishOnTranslatedForms() {
			//Translated parent: the patient sees Spanish, the def (and the children's conditions) are English.
			EFormField eFormFieldParent=Field(EnumEFormFieldType.RadioButtons,"","Sí","¿Fuma usted?");
			eFormFieldParent.ValueLabelEnglish="Do you smoke?";
			eFormFieldParent.PickListVis="Sí|No";
			eFormFieldParent.PickListVisEnglish="Yes|No";
			eFormFieldParent.PickListDb="|";
			EFormField eFormFieldChildYes=Field(EnumEFormFieldType.TextField,"","","How much?");
			eFormFieldChildYes.ConditionalParent="Do you smoke?";
			eFormFieldChildYes.ConditionalValue="Yes";
			EFormField eFormFieldChildNo=Field(EnumEFormFieldType.TextField,"","","Never smoked?");
			eFormFieldChildNo.ConditionalParent="Do you smoke?";
			eFormFieldChildNo.ConditionalValue="No";
			List<EFormField> listEFormFields=new List<EFormField>() { eFormFieldParent,eFormFieldChildYes,eFormFieldChildNo };
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			Assert.IsFalse(eFormFieldChildYes.IsHiddenCondit);
			Assert.IsTrue(eFormFieldChildNo.IsHiddenCondit);
			Assert.AreEqual("Yes",EFormFields.GetValParent(eFormFieldParent));
		}

		[TestMethod]
		public void ConditionalLogic_LinkedRadioReturnsEnglishItem() {
			EFormField eFormFieldParent=Field(EnumEFormFieldType.RadioButtons,"Gender","Female","Sexo");
			eFormFieldParent.ValueLabelEnglish="Gender";
			eFormFieldParent.PickListVis="Masculino|Femenino";
			eFormFieldParent.PickListVisEnglish="Male|Female";
			eFormFieldParent.PickListDb="Male|Female";
			Assert.AreEqual("Female",EFormFields.GetValParent(eFormFieldParent));
		}

		///<summary>"&lt;18" counts on the form's day. It went by today: a year later the answers for a minor were hidden in the signed form, and not imported.</summary>
		[TestMethod]
		public void ConditionalLogic_TheAgeCountsOnTheFormsDay() {
			EFormField eFormFieldBirthdate=Field(EnumEFormFieldType.DateField,"Birthdate",new DateTime(2000,6,15).ToShortDateString(),"Birth date");
			EFormField eFormFieldGuardian=Field(EnumEFormFieldType.TextField,"","Ann Example","Guardian");
			eFormFieldGuardian.ConditionalParent="Birth date";
			eFormFieldGuardian.ConditionalValue="<18";
			List<EFormField> listEFormFields=new List<EFormField> { eFormFieldBirthdate,eFormFieldGuardian };
			foreach((DateTime dateShown,bool isHidden) in new[] { (new DateTime(2018,6,14),false),(new DateTime(2018,6,15),true),(default(DateTime),true) }) {
				EFormFields.SetIsHiddenConditFlags(listEFormFields,dateShown);
				Assert.AreEqual(isHidden,eFormFieldGuardian.IsHiddenCondit,dateShown.ToString());
			}
			EForm eForm=Form(eFormFieldBirthdate,eFormFieldGuardian);
			eForm.DateTimeShown=new DateTime(2018,3,1,9,0,0);
			eFormFieldGuardian.ValueString="";
			eFormFieldGuardian.IsRequired=true;
			Assert.AreNotEqual("",EForms.ValidateRequired(eForm,isMedNoneChecked:false).ErrorMsg,"It was required then.");
		}

		[TestMethod]
		public void ConditionalLogic_HiddenParentHidesGrandchildren() {
			EFormField eFormFieldTop=Field(EnumEFormFieldType.CheckBox,"","","Top");
			EFormField eFormFieldMiddle=Field(EnumEFormFieldType.CheckBox,"","X","Middle");
			eFormFieldMiddle.ConditionalParent="Top";
			eFormFieldMiddle.ConditionalValue="X";
			EFormField eFormFieldBottom=Field(EnumEFormFieldType.TextField,"","","Bottom");
			eFormFieldBottom.ConditionalParent="Middle";
			eFormFieldBottom.ConditionalValue="X";
			List<EFormField> listEFormFields=new List<EFormField>() { eFormFieldTop,eFormFieldMiddle,eFormFieldBottom };
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			Assert.IsTrue(eFormFieldMiddle.IsHiddenCondit);
			Assert.IsTrue(eFormFieldBottom.IsHiddenCondit);
		}
		#endregion Defs, English copies and conditional logic

		#region Required fields
		[TestMethod]
		public void Required_VisibleEmptyFieldFails() {
			EFormField eFormField=Field(EnumEFormFieldType.TextField,"FName","  ","First name");
			eFormField.IsRequired=true;
			EFormValidation eFormValidation=EForms.ValidateRequired(Form(eFormField),isMedNoneChecked:false);
			Assert.AreNotEqual("",eFormValidation.ErrorMsg);
			Assert.AreEqual(1,eFormValidation.PageNum);
		}

		[TestMethod]
		public void Required_HiddenFieldIsNotRequired() {
			EFormField eFormFieldParent=Field(EnumEFormFieldType.CheckBox,"","","Pregnant");
			EFormField eFormFieldChild=Field(EnumEFormFieldType.TextField,"","","Due date");
			eFormFieldChild.IsRequired=true;
			eFormFieldChild.ConditionalParent="Pregnant";
			eFormFieldChild.ConditionalValue="X";
			Assert.AreEqual("",EForms.ValidateRequired(Form(eFormFieldParent,eFormFieldChild),isMedNoneChecked:false).ErrorMsg);
			eFormFieldParent.ValueString="X";
			Assert.AreNotEqual("",EForms.ValidateRequired(Form(eFormFieldParent,eFormFieldChild),isMedNoneChecked:false).ErrorMsg);
		}

		[TestMethod]
		public void Required_OnlyAllergiesNoneAndProblemsNoneCheckboxes() {
			Assert.IsTrue(EFormFieldsAvailable.CanCheckBoxBeRequired("allergiesNone"));
			Assert.IsTrue(EFormFieldsAvailable.CanCheckBoxBeRequired("problemsNone"));
			Assert.IsFalse(EFormFieldsAvailable.CanCheckBoxBeRequired("allergy:Latex"));
			Assert.IsFalse(EFormFieldsAvailable.CanCheckBoxBeRequired(""));
			//A stored Required flag on any other checkbox is not enforced.
			EFormField eFormField=Field(EnumEFormFieldType.CheckBox,"","","I agree");
			eFormField.IsRequired=true;
			Assert.AreEqual("",EForms.ValidateRequired(Form(eFormField),isMedNoneChecked:false).ErrorMsg);
		}

		[TestMethod]
		public void Required_ReportsThePageOfTheField() {
			EFormField eFormFieldPage1=Field(EnumEFormFieldType.TextField,"FName","Ann");
			EFormField eFormFieldBreak=Field(EnumEFormFieldType.PageBreak,"","");
			EFormField eFormFieldPage2=Field(EnumEFormFieldType.DateField,"Birthdate","","Birthdate");
			eFormFieldPage2.IsRequired=true;
			EFormValidation eFormValidation=EForms.ValidateRequired(Form(eFormFieldPage1,eFormFieldBreak,eFormFieldPage2),isMedNoneChecked:false);
			Assert.AreEqual(2,eFormValidation.PageNum);
			Assert.AreEqual("Birthdate is a required field",eFormValidation.ErrorMsg);
		}

		///<summary>PARITY-WEB: they came one after another, each with another Save.</summary>
		[TestMethod]
		public void Required_AllThatIsMissing_AtOnce_WithItsPage_AndTheFirstPageIsTheOneToGoTo() {
			EFormField Required(EnumEFormFieldType enumEFormFieldType,string label) {
				EFormField eFormField=Field(enumEFormFieldType,"","",label);
				eFormField.IsRequired=true;
				return eFormField;
			}
			EFormField eFormFieldHidden=Required(EnumEFormFieldType.TextField,"Due date");
			eFormFieldHidden.ConditionalParent="Pregnant";
			eFormFieldHidden.ConditionalValue="X";
			EFormValidation eFormValidation=EForms.ValidateRequired(Form(Field(EnumEFormFieldType.CheckBox,"","","Pregnant"),eFormFieldHidden,Field(EnumEFormFieldType.PageBreak,"",""),
				Required(EnumEFormFieldType.TextField,"Employer"),Field(EnumEFormFieldType.PageBreak,"",""),Required(EnumEFormFieldType.RadioButtons,""),
				Required(EnumEFormFieldType.DateField,new string('x',150)),Required(EnumEFormFieldType.InsPick,"Insurance")),isMedNoneChecked:false);
			Assert.AreEqual("These fields are required:\r\n\r\nEmployer (page 2)\r\nA field without a label (page 3)\r\n"+new string('x',100)+"... (page 3)",eFormValidation.ErrorMsg);
			Assert.AreEqual(2,eFormValidation.PageNum);
			eFormValidation=EForms.ValidateRequired(Form(Enumerable.Range(1,25).Select(x => Required(EnumEFormFieldType.TextField,"Field "+x)).ToArray()),isMedNoneChecked:false);
			StringAssert.EndsWith(eFormValidation.ErrorMsg,"Field 20\r\nand 5 more");
		}
		#endregion Required fields
	}
}

// MA-ROUTE-ROWS (docs/specs/api-patients.md, 7.1): a filled form's part of the patient, Database Maintenance's checks that write patients, and the line of a masked number
// that staff looked at, through the OpenPMS API against the fake one. No database exists in this suite, so a routed path that wrote one would fail. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientImportsTests {
		private PatientsKit _kit=null!;
		private Patient _patient=null!;
		private Patient _patientOld=null!;
		private PatientNote _patientNote=null!;
		private PatientNote _patientNoteOld=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PatientsKit();
			_patient=PatientsKit.MakePatient();
			_patientOld=_patient.Copy();
			_kit.AddDocument(ApiRowTables.Get<Patient>(),ApiOperations.UpdatePatient,_patient);
			_patientNote=(PatientNote)ApiRowValues.FromJson(ApiRowTables.Get<PatientNote>(),ApiRowValues.ToJson(ApiRowTables.Get<PatientNote>(),new PatientNote { PatNum=10,ICEName="Bea" }),"test");
			_patientNote.ApptPhone="";
			_patientNoteOld=_patientNote.Copy();
			_kit.AddDocument(ApiRowTables.Get<PatientNote>(),ApiOperations.UpdatePatientNote,_patientNote);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static JsonObject Imported(bool isEmailLeftOut=false,bool isReferralAttached=false) {
			return new JsonObject { ["PatNum"]=10,["Changed"]=new JsonArray(),["IsEmailLeftOut"]=isEmailLeftOut,["IsReferralAttached"]=isReferralAttached,["MembersChanged"]=new JsonArray() };
		}

		private PatientFormSave MakeSave(PatientFormSource patientFormSource=PatientFormSource.EForm) {
			return new PatientFormSave(this,patientFormSource,31,_patient,_patientOld) { PatientNote=_patientNote,PatientNoteOld=_patientNoteOld };
		}

		#region A filled form
		[TestMethod]
		public void Form_IsOneSave_OfWhatIsNew() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			Assert.IsNull(PatientImports.ImportForm(MakeSave()));
			_kit.AssertRequests();//the form says nothing new
			_patient.City="Newtown";
			_patient.Gender=PatientGender.Female;
			_patientNote.ICEPhone="(555)555-0199";
			PatientFormSave patientFormSave=MakeSave();
			patientFormSave.IsAddressSameForFamily=true;
			patientFormSave.PatFields.Add(("Hobby","chess"));
			patientFormSave.PatFields.Add(("Nickname",""));
			patientFormSave.ReferralNum=8;
			Assert.AreEqual(10L,PatientImports.ImportForm(patientFormSave)!.PatNum);
			ProceduresApiKit.AssertJson("{'Source':'EForm','EFormNum':31,'Patient':{'Gender':'Female','City':'Newtown'},'Note':{'ICEPhone':'(555)555-0199'},'IsAddressSameForFamily':true,"
				+"'PatFields':[{'FieldName':'Hobby','FieldValue':'chess'},{'FieldName':'Nickname','FieldValue':''}],'ReferralNum':8}",listBodies.Single());
			_kit.AssertRequests("GET /patients/10","GET /patientnotes/10","POST /patients/10/ImportForm");
		}

		[TestMethod]
		public void Form_ASheet_SendsItsNumber_AndWhatIsStoredAlreadyIsNoChange() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			_patient.City="Newtown";
			_kit.Lists.Documents["/patients/10"]["City"]="Newtown";//someone else typed it from the same form
			Assert.IsNull(PatientImports.ImportForm(MakeSave(PatientFormSource.Sheet)));
			_patient.Zip="99999";
			PatientImports.ImportForm(MakeSave(PatientFormSource.Sheet));
			ProceduresApiKit.AssertJson("{'Source':'Sheet','SheetNum':31,'Patient':{'Zip':'99999'}}",listBodies.Single());
		}

		[TestMethod]
		public void Form_AFieldChangedElsewhere_IsRefusedWithItsName_AndNothingIsSent() {
			_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			_patient.City="Newtown";
			_kit.Lists.Documents["/patients/10"]["City"]="Othertown";
			ApiException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PatientImports.ImportForm(MakeSave()));
			StringAssert.Contains(ex.Message,"(city)");
			_kit.AssertRequests("GET /patients/10");
		}

		[TestMethod]
		public void Form_AfterALostAnswer_GoesAgainWithItsKey_AndASourceIsAttachedOnce() {
			int countImported=0;
			_kit.Lists.Serve(ApiOperations.ImportPatientForm,call => {
				countImported++;
				_kit.Lists.Documents["/patients/10"]["City"]=call.Body["Patient"]!["City"]!.DeepClone();
				return Imported(isReferralAttached:true);
			});
			_patient.City="Newtown";
			PatientFormSave patientFormSave=MakeSave();
			patientFormSave.ReferralNum=8;
			_kit.Lists.CountAnswersToLose=5;//the transport sends it again by itself
			Assert.ThrowsExactly<ApiUnavailableException>(() => PatientImports.ImportForm(patientFormSave));
			_kit.Lists.CountAnswersToLose=0;
			_kit.TakeRequests();
			Assert.IsTrue(PatientImports.ImportForm(patientFormSave)!.IsReferralAttached);
			_kit.AssertRequests("POST /patients/10/ImportForm");
			Assert.AreEqual(1,countImported);
		}

		[TestMethod]
		public void Form_WhatTheOperationDoesNotTake_IsNeverDroppedInSilence() {
			_patient.BillingType=41;
			Assert.ThrowsExactly<InvalidOperationException>(() => PatientImports.ImportForm(MakeSave()));
			_kit.AssertRequests();
			foreach(string fieldName in new[] { "LName","StateNoValidation","referredFrom","ICEName" }) {
				Assert.IsTrue(PatientImports.IsField(fieldName),fieldName);
			}
			Assert.IsFalse(PatientImports.IsField("ins1Relat"));
		}

		[TestMethod]
		public void AutoImport_LeavesATakenEmailOut_AndSaysWhatItDid() {
			Referral referral=new Referral { ReferralNum=8,LName="Sample",FName="Cleo",MName="",Title="" };
			_kit.Serve(ApiOperations.ImportPatientForm,Imported(isEmailLeftOut:true,isReferralAttached:true));
			_patient.City="Newtown";
			_patient.Email="new@example.com";
			List<string> listNotImported=new List<string>();
			List<string> listChanges=EFormImport.ImportPatientRouted(new EForm { EFormNum=31 },_patient,_patientOld,_patientNote,_patientNoteOld,
				new List<string> { "City changed from 'Sampletown' to 'Newtown'","Email changed from 'ann@example.com' to 'new@example.com'" },referral,listNotImported);
			CollectionAssert.AreEqual(new[] { "City changed from 'Sampletown' to 'Newtown'","Referred From "+referral.GetNameFL() },listChanges);
			CollectionAssert.AreEqual(new[] { EFormImport.GetEmailNotImportedText() },listNotImported);
			Assert.AreEqual("EFormAuto",(string?)_kit.GetBody()["Source"]);
		}

		[TestMethod]
		public void AutoImport_ARefusal_IsALineOfWhatWasNotImported() {
			_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"patient_deleted","The patient is deleted");
			_patient.City="Newtown";
			List<string> listNotImported=new List<string>();
			List<string> listChanges=EFormImport.ImportPatientRouted(new EForm { EFormNum=31 },_patient,_patientOld,_patientNote,_patientNoteOld,new List<string> { "City changed" },null,listNotImported);
			Assert.AreEqual(0,listChanges.Count);
			StringAssert.StartsWith(listNotImported.Single(),"Patient information not imported: ");
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("Newtown")));
		}
		#endregion A filled form

		#region A masked number shown
		[TestMethod]
		public void MaskedNumber_ItsLineIsTheApis_AndARefusalKeepsItMasked() {
			_kit.Serve(ApiOperations.LogPatientFieldView,null);
			Patients.LogSsnView(10,PatientImports.FieldViewPlace.PatientEdit);
			ProceduresApiKit.AssertJson("{'Field':'SSN','Place':'PatientEdit'}",_kit.GetBody());
			Patients.LogBirthdateView(10,PatientImports.FieldViewPlace.PatientSelect);
			ProceduresApiKit.AssertJson("{'Field':'Birthdate','Place':'PatientSelect'}",_kit.GetBody());
			_kit.AssertRequests("POST /patients/10/LogFieldView","POST /patients/10/LogFieldView");
			//In Canada too: the API knows the practice's country, and what the number is called there.
			System.Globalization.CultureInfo cultureInfo=System.Globalization.CultureInfo.CurrentCulture;
			try {
				System.Globalization.CultureInfo.CurrentCulture=new System.Globalization.CultureInfo("en-CA");
				Patients.LogSsnView(10,PatientImports.FieldViewPlace.FamilyModule);
			}
			finally {
				System.Globalization.CultureInfo.CurrentCulture=cultureInfo;
			}
			ProceduresApiKit.AssertJson("{'Field':'SSN','Place':'FamilyModule'}",_kit.GetBody());
			_kit.AssertRequests("POST /patients/10/LogFieldView");
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized");
			Assert.ThrowsExactly<ApiForbiddenException>(() => Patients.LogSsnView(10,PatientImports.FieldViewPlace.ChartModule));
		}
		#endregion A masked number shown

		#region Database maintenance
		[TestMethod]
		public void Maintenance_AFixIsTheApis_WithTheProgramsLogText() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.RunPatientsMaintenanceCheck,new JsonObject { ["Check"]="x",["Mode"]="Fix",["NumberFound"]=2,["Log"]="Fixed: 2\r\n" });
			Dictionary<string,Func<bool,DbmMode,string>> dictChecks=new Dictionary<string,Func<bool,DbmMode,string>> {
				["InsSubInvalidSubscriber"]=DatabaseMaintenances.InsSubInvalidSubscriber,["PatFieldsDeleteDuplicates"]=DatabaseMaintenances.PatFieldsDeleteDuplicates,
				["PatientBadGuarantor"]=DatabaseMaintenances.PatientBadGuarantor,["PatientBadGuarantorWithAnotherGuarantor"]=DatabaseMaintenances.PatientBadGuarantorWithAnotherGuarantor,
				["PatientDeletedWithClinicNumSet"]=DatabaseMaintenances.PatientDeletedWithClinicNumSet,["PatientInvalidGradeLevel"]=DatabaseMaintenances.PatientInvalidGradeLevel,
				["PatientInvalidSuperFamilyHead"]=DatabaseMaintenances.PatientInvalidSuperFamilyHead,["PatientPriProvMissing"]=DatabaseMaintenances.PatientPriProvMissing,
				["PatientUnDeleteWithBalance"]=DatabaseMaintenances.PatientUnDeleteWithBalance,["PhoneNumbersWithEmptyDigits"]=DatabaseMaintenances.PhoneNumbersWithEmptyDigits,
				["RefAttachDeleteWithInvalidReferral"]=DatabaseMaintenances.RefAttachDeleteWithInvalidReferral,["RefAttachesWithDuplicateOrder"]=DatabaseMaintenances.RefAttachesWithDuplicateOrder,
			};
			foreach(KeyValuePair<string,Func<bool,DbmMode,string>> keyValuePair in dictChecks) {
				Assert.AreEqual("Fixed: 2\r\n",keyValuePair.Value(true,DbmMode.Fix),keyValuePair.Key);
			}
			CollectionAssert.AreEqual(dictChecks.Keys.Select(x => x+" Fix true").ToArray(),listBodies.Select(x => x["Check"]+" "+x["Mode"]+" "+x["Verbose"]).ToArray());
			listBodies.Clear();
			DatabaseMaintenances.PatientMissing();
			DatabaseMaintenances.ClaimPaymentCheckAmt(false,DbmMode.Breakdown);
			ProceduresApiKit.AssertJson("{'Check':'PatientMissing','Mode':'Fix'}",listBodies[0]);
			ProceduresApiKit.AssertJson("{'Check':'ClaimPaymentCheckAmt','Mode':'Breakdown'}",listBodies[1]);
		}

		[TestMethod]
		public void Maintenance_ARefusalIsALineOfTheResult_AndACheckReadsAsBefore() {
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(422,"no_billing_type","The practice has no billing type");
			_kit.Serve(ApiOperations.RunPatientsMaintenanceCheck,null);
			Assert.AreEqual("PatientMissing: not fixed: The practice has no billing type\r\n",DatabaseMaintenances.PatientMissing());
			foreach(DbmMode dbmMode in new[] { DbmMode.Check,DbmMode.Breakdown }) {
				Assert.IsFalse(PatientImports.IsMaintenanceRouted(dbmMode),"It only reads.");
			}
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.IsFalse(PatientImports.IsMaintenanceRouted(DbmMode.Fix));
		}
		#endregion Database maintenance
	}
}

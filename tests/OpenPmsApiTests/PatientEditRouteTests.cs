// MA-ROUTE-PAT (docs/specs/api-patients.md, sections 4.1 and 4.3 to 4.8): Edit Patient's save as one request, and the Family module's commands, the tools for many
// patients, referrals, employers, popups and the plain rows, against the fake API (PatientsKit). No database exists in this suite. Fictional patients only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientEditRouteTests {
		private const string EDIT="/patients/10/Edit";
		private PatientsKit _kit=null!;
		private readonly List<JsonObject> _listSaves=new List<JsonObject>();
		private readonly List<string> _listAsked=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PatientsKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			PatientsManySaves.FuncIsWholeNumbersOnlyOverride=null;
			_kit.Dispose();
		}

		#region Edit Patient
		private JsonObject Stored => _kit.Lists.Documents[EDIT];

		///<summary>Edit Patient as it was opened, and what getPatientEdit answers.</summary>
		private PatientEditRequest Open() {
			Patient patient=PatientsKit.MakePatient();
			patient.EmployerNum=3;
			PatientNote patientNote=new PatientNote { PatNum=10,FamFinancial="",ApptPhone="",Medical="",Service="",MedicalComp="",Treatment="",ICEName="Example, Bob",ICEPhone="" };
			EhrPatient ehrPatient=new EhrPatient { PatNum=10,MotherMaidenFname="",MotherMaidenLname="",MedicaidState="WA",SexualOrientation="",GenderIdentity="",SexualOrientationNote="",
				GenderIdentityNote="" };
			JsonObject jsonObjectPatient=PatientsKit.ToJson(patient);
			foreach(string column in new[] { "BalTotal","EstBalance","HasIns","ApptModNote","FamFinUrgNote","DateTStamp" }) {
				jsonObjectPatient.Remove(column);
			}
			_kit.Lists.Documents[EDIT]=new JsonObject { ["Patient"]=jsonObjectPatient,["EmployerName"]="Example Works",["Note"]=ApiRowValues.ToJson(ApiRowTables.Get<PatientNote>(),patientNote),
				["EhrPatient"]=ApiRowValues.ToJson(ApiRowTables.Get<EhrPatient>(),ehrPatient),["Races"]=new JsonArray("2106-3"),
				["Guardians"]=new JsonArray(new JsonObject { ["GuardianNum"]=71,["PatNumChild"]=11,["PatNumGuardian"]=10,["Relationship"]="Mother",["IsGuardian"]=true }),
				["IsApptScheduleRestricted"]=false,["SpecialtyDefNum"]=null,["CommOptOuts"]=new JsonObject { ["Text"]=new JsonArray(),["Email"]=new JsonArray("eReminder") } };
			_kit.Lists.Serve(ApiOperations.SavePatientEdit,call => {
				_listSaves.Add(call.Body);
				JsonObject jsonObject=Stored.DeepClone().AsObject();
				if(call.Body.ContainsKey("EmployerName")) {
					jsonObject["Patient"]!["EmployerNum"]=33;
				}
				jsonObject["MembersChanged"]=new JsonArray(11);
				return jsonObject;
			},call => EDIT);
			List<Guardian> listGuardians=new List<Guardian> { new Guardian { GuardianNum=71,PatNumChild=11,PatNumGuardian=10,Relationship=GuardianRelationship.Mother,IsGuardian=true } };
			return new PatientEditRequest { Patient=patient,PatientOld=patient.Copy(),EmployerName="Example Works",EmployerNameOld="Example Works",PatientNote=patientNote,PatientNoteOld=patientNote.Copy(),
				EhrPatient=ehrPatient,EhrPatientOld=ehrPatient.Clone(),ListRaces=new List<string> { "2106-3" },ListRacesOld=new List<string> { "2106-3" },
				ListGuardians=listGuardians.Select(x => x.Clone()).ToList(),ListGuardiansOld=listGuardians };
		}

		///<summary>PARITY-WEB: who kept an address of their own when "Same for family" was ticked. A server that doesn't say it, as 1.0.0, leaves nobody.</summary>
		[TestMethod]
		[DataRow(null,"")]
		[DataRow("[]","")]
		[DataRow("[12,13]","12,13")]
		[DataRow("[{\"PatNum\":12,\"Why\":\"Own\"}]","12")]
		[DataRow("\"none\"","")]
		public void EditPatient_WhoKeptTheirAddress_IsToldByTheAnswer(string? membersNotChanged,string expected) {
			PatientEditRequest patientEditRequest=Open();
			patientEditRequest.SameForFamily.Address=true;
			_kit.Lists.Serve(ApiOperations.SavePatientEdit,call => {
				JsonObject jsonObject=Stored.DeepClone().AsObject();
				if(membersNotChanged!=null) {
					jsonObject["MembersNotChanged"]=JsonNode.Parse(membersNotChanged);
				}
				return jsonObject;
			},call => EDIT);
			Save(patientEditRequest);
			Assert.AreEqual(expected,string.Join(",",patientEditRequest.ListPatNumsNotChanged));
			if(expected=="") {
				Assert.AreEqual("",patientEditRequest.TextNotChanged);
			}
			else {
				StringAssert.Contains(patientEditRequest.TextNotChanged,"kept their own address");
			}
		}

		private List<long> Save(PatientEditRequest patientEditRequest,params string[] arrayYes) {
			return PatientEditRouted.Save(patientEditRequest,x => { _listAsked.Add(x.Code); return arrayYes.Contains(x.Code); });
		}

		[TestMethod]
		public void EditPatient_OneRequest_WithTheChangedPartsOnly() {
			PatientEditRequest request=Open();
			request.Patient.Address="2 Test St";
			request.Patient.PatStatus=PatientStatus.Inactive;
			request.EmployerName="Sample Works";
			request.PatientNote.ICEPhone="(555)555-0103";
			request.PatientNote.Medical="Not this window's.";
			request.EhrPatient.MedicaidState="OR";
			request.EhrPatient.VacShareOk=YN.Yes;//not this window's
			request.ListRaces.Add("2186-5");
			request.ListGuardians[0].Relationship=GuardianRelationship.Stepmother;
			request.ListGuardians.Add(new Guardian { PatNumChild=10,PatNumGuardian=11,Relationship=GuardianRelationship.Child });
			request.IsRestricted=true;
			request.SpecialtyDefNum=81;
			request.IsTextOptOutAll=true;
			request.SameForFamily.Address=true;
			request.SameForFamily.Notes=false;
			CollectionAssert.AreEqual(new[] { 11L },Save(request));
			Assert.AreEqual("{\"Patient\":{\"PatStatus\":\"Inactive\",\"Address\":\"2 Test St\"},\"Note\":{\"ICEPhone\":\"(555)555-0103\"},\"EhrPatient\":{\"MedicaidState\":\"OR\"},"
				+"\"EmployerName\":\"Sample Works\",\"Races\":[\"2106-3\",\"2186-5\"],"
				+"\"Guardians\":[{\"PatNumChild\":10,\"PatNumGuardian\":11,\"Relationship\":\"Child\",\"IsGuardian\":false},"
				+"{\"PatNumChild\":11,\"PatNumGuardian\":10,\"Relationship\":\"Stepmother\",\"IsGuardian\":true,\"GuardianNum\":71}],"
				+"\"IsApptScheduleRestricted\":true,\"SpecialtyDefNum\":81,\"CommOptOuts\":{\"Text\":[\"All\"]},\"SameForFamily\":{\"Address\":true}}",_listSaves.Single().ToJsonString());
			_kit.AssertRequests("GET "+EDIT,"POST /patients/10/Save");
			Assert.AreEqual(33,request.Patient.EmployerNum,"The employer the API found or added.");
			Assert.AreEqual(0,_listAsked.Count);
		}

		[TestMethod]
		public void EditPatient_ChangedElsewhere_RefusedOnlyForWhatThisWindowChanged() {
			PatientEditRequest request=Open();
			request.Patient.City="Newtown";
			_kit.Lists.ActionBeforeWrite=() => Stored["Patient"]!["Zip"]="98000";
			Save(request);
			Assert.AreEqual("{\"Patient\":{\"City\":\"Newtown\"}}",_listSaves.Single().ToJsonString(),"Read again and sent: the ZIP code is not this window's change.");
			_kit.AssertRequests("GET "+EDIT,"POST /patients/10/Save","GET "+EDIT,"POST /patients/10/Save");
			request.ListRaces.Clear();
			request.IsRestricted=true;
			Stored["Races"]=new JsonArray("2028-9");
			Stored["IsApptScheduleRestricted"]=true;
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Save(request));
			Assert.AreEqual("This patient was changed on another computer (races). Close it and open it again to see the change.",ex.Message,"Restricted already is no conflict.");
			Stored["Races"]=new JsonArray("2106-3");
			Stored["Patient"]!["City"]="Othertown";
			StringAssert.Contains(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Save(request)).Message,"(city)");
			Assert.AreEqual(1,_listSaves.Count,"Nothing was saved.");
		}

		[TestMethod]
		public void EditPatient_NewPatient_TheQuestionsOfTheApi_AreAskedAndAnswered() {
			PatientEditRequest request=Open();
			request.IsNew=true;
			request.IsSavedWithRequiredFieldsMissing=true;
			request.Patient.PatStatus=PatientStatus.Deceased;
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"duplicate_patient","This patient might already exist.");
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => Save(request));
			Assert.AreEqual(0,_listSaves.Count);
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"future_appointments","This patient has scheduled appointments in the future");
			request.IsDuplicateOk=true;
			Save(request,"future_appointments");
			Assert.AreEqual("duplicate_patient,future_appointments",string.Join(",",_listAsked));
			Assert.AreEqual("{\"Patient\":{\"PatStatus\":\"Deceased\"},\"IsNew\":true,\"DuplicateOk\":true,\"DeleteFutureAppointments\":true,\"SavedWithRequiredFieldsMissing\":true}",
				_listSaves.Single().ToJsonString());
			Assert.IsTrue(request.IsDeletingFutureAppts);
		}

		[TestMethod]
		public void EditPatient_AnswerLost_SavedAgain_IsTheSameSave() {
			PatientEditRequest request=Open();
			request.IsNew=true;
			request.Patient.City="Newtown";
			_kit.Lists.CountAnswersToLose=2;//the call and the transport's own second try
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(request));
			_kit.Lists.CountAnswersToLose=0;
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { 11L },Save(request));
			_kit.AssertRequests("POST /patients/10/Save");
			Assert.AreEqual(1,_listSaves.Count,"Done once.");
		}

		[TestMethod]
		public void EditPatient_EmailTaken_IsTheRulesException_AndNothingIsShownAsSaved() {
			PatientEditRequest request=Open();
			request.Patient.Email="other@example.com";
			request.EmployerName="Sample Works";
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"email_taken","Another chart already holds this email");
			StringAssert.StartsWith(Assert.ThrowsExactly<ODException>(() => Save(request)).Message,"This e-mail address is already on another patient's chart");
			Assert.AreEqual(3,request.Patient.EmployerNum);
		}

		[TestMethod]
		public void DefaultRelationships_AreMadeInMemory() {
			Patient patientMother=PatientsKit.MakePatient(10);
			patientMother.Gender=PatientGender.Female;
			Patient patientChild=PatientsKit.MakePatient(11);
			patientChild.Position=PatientPosition.Child;
			Family family=new Family { ListPats=new[] { patientMother,patientChild } };
			Assert.IsTrue(Patients.GetDefaultRelationships(patientMother,family,PatientPosition.Married,out List<Guardian> listGuardians).IsSuccess);
			CollectionAssert.AreEqual(new[] { "10,11,Child,False","11,10,Mother,True" },
				listGuardians.Select(x => x.PatNumChild+","+x.PatNumGuardian+","+x.Relationship+","+x.IsGuardian).ToList());
			Assert.AreEqual("No adults found.\r\nFamily relationships will not be changed.",Patients.GetDefaultRelationships(patientMother,family,PatientPosition.Child,out _).Msg);
			_kit.AssertRequests();
		}
		#endregion Edit Patient

		#region Families
		[TestMethod]
		public void FamilyCommands_EachIsOneCall() {
			JsonObject answer=PatientsKit.ToJson(PatientsKit.MakePatient());
			foreach(ApiOperation apiOperation in new[] { ApiOperations.SetPatientGuarantor,ApiOperations.MovePatient,ApiOperations.AddToSuperFamily,ApiOperations.RemoveFromSuperFamily,
				ApiOperations.DisbandSuperFamily })
			{
				_kit.Serve(apiOperation,answer);
			}
			_kit.Serve(ApiOperations.BreakPatientClones,null);
			Patient patient=PatientsKit.MakePatient();
			patient.Guarantor=9;
			Patient patientOther=PatientsKit.MakePatient(20);
			patientOther.SuperFamily=30;
			Family family=new Family { ListPats=new[] { patient } };
			Assert.IsTrue(Patients.MakeGuarantor(family,patient));
			_kit.AssertRequests("POST /patients/10/SetGuarantor");
			Assert.IsTrue(Patients.MoveToFamily(patient,patientOther,isCollectionsConfirmed:true));
			Assert.AreEqual("{\"ConfirmedCollections\":true,\"Guarantor\":20}",_kit.GetBody().ToJsonString());
			Assert.AreEqual((20L,30L),(patient.Guarantor,patient.SuperFamily));
			_kit.TakeRequests();
			Assert.IsFalse(Patients.MoveToFamily(patient,patientOther),"The same family.");
			_kit.AssertRequests();
			Assert.IsTrue(Patients.MoveToNewFamily(patient));
			Assert.AreEqual("{\"Guarantor\":null}",_kit.GetBody().ToJsonString());
			Assert.AreEqual((10L,30L),(patient.Guarantor,patient.SuperFamily));
			Assert.IsTrue(Patients.MoveGuarantorToFamily(patient,new List<Patient>(),patientOther));
			Assert.IsTrue(Patients.StartSuperFamily(patient));
			Assert.AreEqual("{}",_kit.GetBody().ToJsonString().Replace("{\"SuperFamily\":null}","{}"));
			Assert.IsTrue(Patients.AddToSuperFamily(patientOther,40,isPreviousDisbanded:true));
			Assert.AreEqual("{\"SuperFamily\":40,\"WhenHeadOfAnother\":\"Disband\"}",_kit.GetBody().ToJsonString());
			Assert.IsTrue(Patients.JoinSuperFamilies(30,40));
			Assert.AreEqual("{\"SuperFamily\":40,\"WhenHeadOfAnother\":\"MoveAll\"}",_kit.GetBody().ToJsonString());
			_kit.TakeRequests();
			Assert.IsTrue(Patients.RemoveFromSuperFamily(family,patient));
			Assert.IsTrue(Patients.DisbandSuperFamilyOf(patient));
			Assert.IsTrue(Patients.BreakClones(patient));
			_kit.AssertRequests("POST /patients/10/RemoveFromSuperFamily","POST /patients/10/DisbandSuperFamily","POST /patients/10/BreakClones");
			//The group as the module showed it, where the server compares: server 1.0.0 takes no body there.
			try {
				foreach(bool isCompared in new[] { false,true }) {
					OpenPmsDentalBusiness.Api.Rows.ChangedWhole.FuncIsAsReadComparedOverride=() => isCompared;
					using(OpenPmsDentalBusiness.Api.Rows.ShownRecords.OfNums(ApiOperations.BreakPatientClones,new long[] { 10,11,12 }).Begin()) {
						Assert.IsTrue(Patients.BreakClones(patient));
					}
					Assert.AreEqual(isCompared ? "{\"PatNumsOld\":[10,11,12]}" : "",_kit.Server.GetRequests().Last().Body);
					using(OpenPmsDentalBusiness.Api.Rows.ShownRecords.OfNums(ApiOperations.DisbandSuperFamily,new long[] { 30,10 }).Begin()) {
						Assert.IsTrue(Patients.DisbandSuperFamilyOf(patient));
					}
					Assert.AreEqual(isCompared ? "{\"PatNumsOld\":[30,10]}" : "",_kit.Server.GetRequests().Last().Body);
				}
			}
			finally {
				OpenPmsDentalBusiness.Api.Rows.ChangedWhole.FuncIsAsReadComparedOverride=null;
			}
		}

		[TestMethod]
		public void Move_Refused_LeavesThePatientAsTheyWere_AndWithoutThePermission_NothingIsSent() {
			_kit.Serve(ApiOperations.MovePatient,new JsonObject());
			Patient patient=PatientsKit.MakePatient();
			Patient patientOther=PatientsKit.MakePatient(20);
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"sent_to_collections","The guarantor of this family has been sent to TSI for a past due balance.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => Patients.MoveToFamily(patient,patientOther));
			Assert.AreEqual("The guarantor of this family has been sent to TSI for a past due balance.",ex.Message);
			Assert.AreEqual(10,patient.Guarantor);
			_kit.TakeRequests();
			Security.CurUser=new Userod { UserNum=78,UserName="NoRights" };
			Assert.IsFalse(Patients.MoveToFamily(patient,patientOther));
			Assert.IsFalse(Patients.DeleteFromFamily(patient));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void Delete_WithTheEtag_AndInUseIsRefused() {
			Patient patient=PatientsKit.MakePatient();
			patient.ChartNumber="A1";
			patient.Guarantor=9;
			_kit.Lists.Documents["/patients/10"]=PatientsKit.ToJson(patient);
			_kit.Lists.Serve(ApiOperations.DeletePatient,call => null,call => "/patients/10");
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"in_use","You cannot delete this patient without first deleting the following data:",x => x["count"]=2);
			Assert.ThrowsExactly<ApiInUseException>(() => Patients.DeleteFromFamily(patient));
			Assert.AreEqual(PatientStatus.Patient,patient.PatStatus);
			_kit.TakeRequests();
			Assert.IsTrue(Patients.DeleteFromFamily(patient));
			Assert.AreEqual((PatientStatus.Deleted,"",10L),(patient.PatStatus,patient.ChartNumber,patient.Guarantor));
			_kit.AssertRequests("GET /patients/10","DELETE /patients/10");
		}

		[TestMethod]
		public void Clone_IsMadeWithItsSpecialtyAndCoverage_AndASyncSaysWhatChanged_InOneCallEach() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.InsuranceSetup;//the coverage's own operation is there, and not called
			_kit.Serve(ApiOperations.CreatePatientClone,PatientsKit.ToJson(PatientsKit.MakePatient(60)));
			List<string> listWarnings=new List<string>();
			Assert.AreEqual(60,Patients.AddClone(PatientsKit.MakePatient(),null,null,null,null,4,0,81,listWarnings.Add)!.PatNum);
			Assert.AreEqual("{\"PriProv\":4,\"SpecialtyDefNum\":81}",_kit.GetBody().ToJsonString());
			_kit.AssertRequests("POST /patients/10/Clone");
			//Made, but its coverage could not be copied: no second clone is made for it, and staff are told what to do.
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(500,"clone_coverage","The coverage could not be copied",x => x["PatNumClone"]=61);
			Assert.AreEqual(61,Patients.AddClone(PatientsKit.MakePatient(),null,null,null,null,4,0,81,listWarnings.Add)!.PatNum);
			CollectionAssert.AreEqual(new List<string> { "The clone was made, but its insurance could not be copied. Click Synchronize to copy it." },listWarnings);
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized");
			Assert.ThrowsExactly<ApiForbiddenException>(() => Patients.AddClone(PatientsKit.MakePatient(),null,null,null,null,4,0,81,listWarnings.Add));
			_kit.TakeRequests();
			_kit.Serve(ApiOperations.SyncPatientClones,JsonNode.Parse("{\"Patients\":[{\"PatNum\":60,\"Changes\":[{\"Field\":\"City\",\"Was\":\"\",\"Now\":\"Sampletown\"}],"
				+"\"Coverage\":{\"Changed\":true,\"Lines\":[\"Coverage added\"],\"Kept\":[]}}]}"));
			PatientCloneSyncPatientsItem patientCloneSyncPatientsItem=FamilySaves.SyncClones(10).Single();
			Assert.AreEqual((60L,1,"Coverage added"),(patientCloneSyncPatientsItem.PatNum,patientCloneSyncPatientsItem.Changes.Count,patientCloneSyncPatientsItem.Coverage!.Lines.Single()));
			_kit.AssertRequests("POST /patients/10/SyncClones");
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"email_taken","Another chart already holds this email");
			Assert.ThrowsExactly<ODException>(() => FamilySaves.SyncClones(10));
		}

		[TestMethod]
		public void AddFamily_OneSave_TheMembersInTheWindowsPlaces() {
			Patient patientGuarantor=PatientsKit.MakePatient(0);
			patientGuarantor.Birthdate=new DateTime(1980,1,1);
			patientGuarantor.SecProv=0;
			Patient patientThird=PatientsKit.MakePatient(0);
			patientThird.FName="Cam";
			patientThird.Email="";
			//Guarantor first, then by age: the older of the two members was added last.
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.AddFamily,new JsonObject { ["Guarantor"]=90,["SuperFamily"]=null,
				["Members"]=new JsonArray(PatientsKit.ToJson(PatientsKit.MakePatient(90)),PatientsKit.ToJson(PatientsKit.MakePatient(92)),PatientsKit.ToJson(PatientsKit.MakePatient(91))) });
			Patient patientFifth=patientThird.Copy();
			Patient?[] arrayAdded=Patients.AddFamily(this,new[] { patientGuarantor,null,patientThird,null,patientFifth },5,0,true);
			CollectionAssert.AreEqual(new long?[] { 90,null,91,null,92 },arrayAdded.Select(x => x?.PatNum).ToList());
			JsonObject body=listBodies.Single();
			Assert.AreEqual("Sampletown",(string?)body["Shared"]!["City"]);
			Assert.IsFalse(body["Members"]![0]!.AsObject().ContainsKey("City"));
			Assert.IsFalse(body["Members"]![0]!.AsObject().ContainsKey("SecProv"),"None is left out.");
			Assert.AreEqual("Cam",(string?)body["Members"]![1]!["FName"]);
			Assert.AreEqual((5L,true),((long)body["ReferralNum"]!,(bool)body["SavedWithRequiredFieldsMissing"]!));
		}
		#endregion Families

		#region Many patients
		[TestMethod]
		public void ToolsForManyPatients_EachIsOneCall() {
			JsonNode answer=JsonNode.Parse("{\"PatNums\":[10,11]}")!;
			foreach(ApiOperation apiOperation in new[] { ApiOperations.MovePatientsToProvider,ApiOperations.MovePatientsToClinic,ApiOperations.SetFamilyBillingType }) {
				_kit.Serve(apiOperation,answer);
			}
			_kit.Serve(ApiOperations.ReassignPrimaryProviders,JsonNode.Parse("{\"Run\":true,\"Patients\":[{\"PatNum\":10,\"PriProv\":1,\"SeenMost\":2}]}"));
			_kit.Serve(ApiOperations.ReformatPhoneNumbers,JsonNode.Parse("{\"Patients\":1,\"EmergencyContacts\":0,\"Carriers\":2}"));
			_kit.Serve(ApiOperations.RebuildPatientPhoneIndex,null);
			Patients.ChangePrimaryProviders(1,2);
			Assert.AreEqual("{\"From\":[1],\"Kind\":\"Primary\",\"To\":2}",_kit.GetBody().ToJsonString());
			Patients.ChangeSecondaryProviders(1,0);
			Assert.AreEqual("{\"From\":[1],\"Kind\":\"Secondary\",\"To\":null}",_kit.GetBody().ToJsonString());
			Patients.ReassignPrimaryProviders(new List<(long,long,long)> { (10,1,2),(11,3,2) },CancellationToken.None);
			ProceduresApiKit.AssertJson("{'From':[3],'Patients':[{'PatNum':11,'PriProv':3,'SeenMost':2}],'Run':true}",_kit.GetBody());
			Patients.ChangeClinicsForAll(5,6);
			Assert.AreEqual("{\"From\":[5],\"To\":6}",_kit.GetBody().ToJsonString());
			Patients.SetFamilyExcluded(10,40,isExcluded:false);
			Assert.AreEqual("{\"BillingType\":40,\"Reason\":\"MarkedNotExcluded\"}",_kit.GetBody().ToJsonString());
			PatientsManySaves.FuncIsWholeNumbersOnlyOverride=() => true;
			Patients.ReformatAllPhoneNumbers();
			PhoneNumbers.SyncAllPats();
			_kit.AssertRequests("POST /patients/MoveToProvider","POST /patients/MoveToProvider","POST /patients/ReassignPrimaryProviders","POST /patients/ReassignPrimaryProviders",
				"POST /patients/MoveToClinic",
				"POST /patients/10/SetFamilyBillingType","POST /patients/ReformatPhoneNumbers","POST /patients/RebuildPhoneIndex");
		}

		///<summary>Server 1.0.0 also changes a number from abroad, and one with words after it: it is asked for nothing.</summary>
		[TestMethod]
		public void PhoneNumbers_OnlyByAServerThatLeavesTheOthersAlone() {
			SystemCapabilities systemCapabilities=new SystemCapabilities();
			SystemPart systemPart=new SystemPart { Name="patients",Enabled=true };
			systemCapabilities.Parts.Add(systemPart);
			SystemPartResourcesItem systemPartResourcesItem=new SystemPartResourcesItem { Path="/patients/ReformatPhoneNumbers",Operations=new List<string>(),Features=new List<string>() };
			systemPart.Resources.Add(systemPartResourcesItem);
			StringAssert.StartsWith(PatientsManySaves.GetProblemOfReformat(null),"This version of the OpenPMS API also changes numbers from abroad and numbers with a note.");
			Assert.AreNotEqual("",PatientsManySaves.GetProblemOfReformat(systemCapabilities));
			systemPartResourcesItem.Features.Add("WholeNumbersOnly");
			Assert.AreEqual("",PatientsManySaves.GetProblemOfReformat(systemCapabilities));
			_kit.Serve(ApiOperations.ReformatPhoneNumbers,JsonNode.Parse("{\"Patients\":1,\"EmergencyContacts\":0,\"Carriers\":2}"));
			PatientsManySaves.FuncIsWholeNumbersOnlyOverride=() => false;
			StringAssert.Contains(Assert.ThrowsExactly<ApiException>(() => Patients.ReformatAllPhoneNumbers()).Message,"Nothing was changed.");
			_kit.AssertRequests();
		}

		///<summary>Provider Setup's Reassign: the patients staff were shown, one after the other, and Cancel keeps what was done until then, as the program's own loop.</summary>
		[TestMethod]
		public void Reassign_GoesOneByOne_AndACancelStopsBetweenTwo() {
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			int countCalls=0;
			_kit.Lists.Serve(ApiOperations.ReassignPrimaryProviders,call => {
				if(++countCalls==2) {
					cancellationTokenSource.Cancel();
				}
				return new JsonObject { ["Run"]=true,["Patients"]=call.Body["Patients"]!.DeepClone() };
			});
			List<(long,long,long)> listChanges=Enumerable.Range(1,3).Select(x => ((long)x,1L,2L)).ToList();
			Assert.ThrowsExactly<OperationCanceledException>(() => Patients.ReassignPrimaryProviders(listChanges,cancellationTokenSource.Token));
			Assert.AreEqual(2,countCalls);
			Assert.AreEqual(listChanges.Count,PatientsManySaves.ReassignPrimaryProviders(listChanges,CancellationToken.None).Count);
			Assert.AreEqual(5,countCalls);
		}

		///<summary>The Trophy bridge asks no permission, and two computers that open the same patient use one folder.</summary>
		[TestMethod]
		public void TrophyFolder_IsItsOwnSave_AndTheFolderThePatientHasIsUsed() {
			Patient patient=PatientsKit.MakePatient();
			patient.TrophyFolder="";
			_kit.Serve(ApiOperations.SetPatientTrophyFolder,JsonNode.Parse("{\"PatNum\":10,\"TrophyFolder\":\"E.rvg\\\\E0000007\"}"));
			Assert.AreEqual(@"E.rvg\E0000007",Patients.SetTrophyFolder(patient,@"E.rvg\E0000008"));
			Assert.AreEqual(@"E.rvg\E0000007",patient.TrophyFolder);
			Assert.AreEqual(@"E.rvg\E0000008",(string?)_kit.GetBody()["TrophyFolder"]);
			_kit.AssertRequests("POST /patients/10/TrophyFolder");
			patient.TrophyFolder="";
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"patient_deleted","The patient is deleted");
			Assert.Throws<ApiException>(() => Patients.SetTrophyFolder(patient,@"E.rvg\E0000008"));
			Assert.AreEqual("",patient.TrophyFolder,"The next click tries again.");
		}
		#endregion Many patients

		#region Referrals and employers
		private static Referral MakeReferral(long referralNum) {
			Referral referral=(Referral)ApiRowValues.FromJson(ApiRowTables.Get<Referral>(),ApiRowValues.ToJson(ApiRowTables.Get<Referral>(),new Referral { ReferralNum=1,LName="Sample",FName="Dee",
				Telephone="5555550104" }),"test");
			referral.ReferralNum=referralNum;
			return referral;
		}

		[TestMethod]
		public void Referral_New_WithClinicsAndCommlogs_AndTheQuestionOfTheSameName() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.CreateReferral,new JsonObject { ["ReferralNum"]=44 });
			Referral referral=MakeReferral(0);
			List<Commlog> listCommlogs=new List<Commlog> { new Commlog { CommlogNum=6 } };
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"duplicate_referral","Referral of same name exists.");
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => Referrals.Save(referral,null,new List<long> { 1,0 },new List<long>(),listCommlogs,false,() => false));
			Assert.AreEqual(0,referral.ReferralNum);
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"duplicate_referral","Referral of same name exists.");
			Referrals.Save(referral,null,new List<long> { 1,0 },new List<long>(),listCommlogs,false,() => true);
			Assert.AreEqual((44L,44L),(referral.ReferralNum,listCommlogs[0].ReferralNum));
			JsonObject body=listBodies.Single();
			Assert.AreEqual("[1] [6] true",body["ClinicNums"]!.ToJsonString()+" "+body["CommlogNums"]!.ToJsonString()+" "+body["DuplicateOk"]!.ToJsonString());
		}

		[TestMethod]
		public void Referral_Changed_Merged_AndDeleted() {
			Referral referralOld=MakeReferral(44);
			_kit.AddDocument(ApiRowTables.Get<Referral>(),ApiOperations.UpdateReferral,referralOld,"ClinicNums");
			Referral referral=referralOld.Copy();
			void Save(List<long>? listClinicNums) => Referrals.Save(referral,referralOld,listClinicNums,new List<long> { 1,2 },new List<Commlog>(),false,() => false);
			Save(new List<long> { 2,1 });
			Save(null);
			_kit.AssertRequests();
			Save(new List<long>());
			Assert.AreEqual("{\"ClinicNums\":[]}",_kit.GetBody().ToJsonString());
			referral.City="Newtown";
			Save(null);
			Assert.AreEqual("{\"City\":\"Newtown\"}",_kit.GetBody().ToJsonString());
			_kit.Serve(ApiOperations.MergeReferrals,new JsonObject());
			Assert.IsFalse(Referrals.MergeReferrals(44,44));
			Assert.IsTrue(Referrals.MergeReferrals(45,44));
			Assert.AreEqual("{\"ReferralNumFrom\":44,\"ReferralNumInto\":45}",_kit.GetBody().ToJsonString());
			_kit.Lists.Serve(ApiOperations.DeleteReferral,call => null,call => "/referrals/44");
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"in_use","Cannot delete Referral because it is attached to claims",x => x["count"]=1);
			Assert.AreEqual("Cannot delete Referral because it is attached to claims",Assert.ThrowsExactly<ApiInUseException>(() => Referrals.DeleteWithCommlogs(referral)).Message);
			_kit.TakeRequests();
			Referrals.DeleteWithCommlogs(referral);
			_kit.AssertRequests("GET /referrals/44","DELETE /referrals/44");
		}

		///<summary>The first press moved it, though its answer was lost, and the list shows that. Up again moves it one further.</summary>
		[TestMethod]
		public void PatientsReferral_MovedUpAgainAfterALostAnswer_IsAnotherMove() {
			int countMoved=0;
			_kit.Lists.Serve(ApiOperations.MoveRefAttach,call => {
				countMoved++;
				return new JsonObject();
			});
			_kit.Lists.CountAnswersToLose=10;
			Assert.ThrowsExactly<ApiUnavailableException>(() => ReferralSaves.MoveAttach(5,isUp:true));
			_kit.Lists.CountAnswersToLose=0;
			ReferralSaves.MoveAttach(5,isUp:true);
			Assert.AreEqual(2,countMoved);
		}

		[TestMethod]
		public void PatientsReferral_Added_Changed_Moved_AndDetached() {
			RefAttach refAttach=new RefAttach { PatNum=10,ReferralNum=44,RefType=ReferralType.RefFrom,RefDate=new DateTime(2026,3,2),ItemOrder=2,Note="" };
			long refAttachNum=RefAttaches.Insert(refAttach);
			Assert.IsFalse(_kit.GetBody().ContainsKey("ItemOrder"),"The API puts it last.");
			RefAttach refAttachOld=refAttach.Copy();
			refAttach.Note="Called.";
			Assert.IsTrue(RefAttaches.UpdateAsUser(refAttach,refAttachOld));
			Assert.AreEqual("{\"Note\":\"Called.\"}",_kit.GetBody().ToJsonString());
			_kit.TakeRequests();
			_kit.Serve(ApiOperations.MoveRefAttach,new JsonObject());
			RefAttach refAttachOther=new RefAttach { RefAttachNum=5,PatNum=10,ItemOrder=1 };
			Assert.IsTrue(RefAttaches.SwapOrder(refAttach,refAttachOther));
			Assert.AreEqual("{\"Direction\":\"Up\"}",_kit.GetBody().ToJsonString());
			Assert.AreEqual((1,2),(refAttach.ItemOrder,refAttachOther.ItemOrder));
			_kit.AssertRequests("POST /refattaches/"+refAttachNum+"/Move");
			Assert.IsTrue(RefAttaches.SwapOrder(refAttach,refAttachOther,procNumShown:41));//the list of one procedure's referrals
			Assert.AreEqual("{\"Direction\":\"Down\",\"ProcNum\":41}",_kit.GetBody().ToJsonString());
			_kit.TakeRequests();
			RefAttaches.Delete(refAttach);
			_kit.AssertRequests("GET /refattaches/"+refAttachNum,"DELETE /refattaches/"+refAttachNum);
			RefAttaches.MakeAddLogEntry(10,"Referred From ");//the API's line
		}

		[TestMethod]
		public void Employer_FoundOrAdded_Renamed_AndDeleted() {
			_kit.Serve(ApiOperations.FindOrCreateEmployer,new JsonObject { ["EmployerNum"]=33 });
			Assert.AreEqual(33,Employers.GetEmployerNum("Example Works"));
			Assert.AreEqual(0,Employers.GetEmployerNum(""));
			_kit.AssertRequests("POST /employers/FindOrCreate");
			//The program's list has names alone: the address stored is no conflict.
			_kit.AddDocument(ApiRowTables.Get<Employer>(),ApiOperations.UpdateEmployer,new Employer { EmployerNum=33,EmpName="Example Works",Address="1 Test St" });
			Employer employer=new Employer { EmployerNum=33,EmpName="Sample Works",Address="" };
			Employers.Update(employer,new Employer { EmployerNum=33,EmpName="Example Works",Address="" });
			Assert.AreEqual("{\"EmpName\":\"Sample Works\"}",_kit.GetBody().ToJsonString());
			_kit.Lists.Serve(ApiOperations.DeleteEmployer,call => null,call => "/employers/33");
			_kit.TakeRequests();
			Employers.Delete(employer);
			_kit.AssertRequests("GET /employers/33","DELETE /employers/33");
			Employers.MakeLog(employer);//the API's line
			//An employer an 834 file names: the API's line has the import as its source.
			_kit.Serve(ApiOperations.CreateEmployer,new JsonObject { ["EmployerNum"]=34,["EmpName"]="Example Mills" });
			employer=new Employer { EmpName="Example Mills",Address="2 Test St",City="Exampleton",State="WA",Zip="97000",Phone="5555550123" };
			_kit.Server.ClearRequests();
			Employers.InsertFromImport834(employer);
			Assert.AreEqual(34,employer.EmployerNum);
			ProceduresApiKit.AssertJson("{'Address':'2 Test St','Address2':'','City':'Exampleton','EmpName':'Example Mills','Phone':'5555550123','Source':'Ins834','State':'WA',"
				+"'Zip':'97000'}",_kit.GetBody());
			_kit.AssertRequests("POST /employers");
		}
		#endregion Referrals and employers

		#region Popups and the plain rows
		[TestMethod]
		public void Popup_New_Changed_AndDeleted() {
			Popup popup=new Popup { PatNum=10,Description="Call first.",PopupLevel=EnumPopupLevel.Family,UserNum=77,DateTimeEntry=new DateTime(2026,3,2,9,0,0) };
			long popupNum=Popups.Insert(popup);
			Assert.AreEqual("{\"PatNum\":10,\"Description\":\"Call first.\",\"PopupLevel\":\"Family\",\"DateTimeDisabled\":null}",_kit.GetBody().ToJsonString());
			Popup popupOld=popup.Copy();
			popupOld.UserNum=5;
			popup.UserNum=5;
			popup.Description="Text first.";
			Popups.SaveChanges(popup,popupOld,isFromDisplay:true);
			Assert.AreEqual("{\"Description\":\"Text first.\"}",_kit.GetBody().ToJsonString());
			Assert.AreEqual(77,popup.UserNum,"The popup is this user's now.");
			popupOld=popup.Copy();
			popup.IsArchived=true;
			_kit.TakeRequests();
			Popups.SaveChanges(popup,popupOld);
			Assert.AreEqual("{\"IsArchived\":true}",_kit.GetBody().ToJsonString());
			_kit.AssertRequests("GET /popups/"+popupNum,"PUT /popups/"+popupNum);
			popupOld=popup.Copy();
			popup.Description="Write first.";
			popup.DateTimeDisabled=new DateTime(2026,4,1);
			Popups.SaveChanges(popup,popupOld);//one save: the archived copy gets the new end date from it
			CollectionAssert.AreEquivalent(new[] { "Description","DateTimeDisabled" },_kit.GetBody().Select(x => x.Key).ToList());
		}

		[TestMethod]
		public void PlainRows_EveryWriterThroughTheApi() {
			Walk("/patfields",new PatField { PatNum=10,FieldName="Shoe size",FieldValue="8" },PatFields.Insert,x => x.FieldValue="9",(x,xOld) => PatFields.Update(x,xOld),PatFields.Delete);
			PatFields.MakeDeleteLogEntry(new PatField());//the API's lines
			PatFields.MakeEditLogEntry(new PatField(),new PatField());
			Walk("/payortypes",new PayorType { PatNum=10,DateStart=new DateTime(2026,3,2),SopCode="1" },PayorTypes.Insert,x => x.Note="x",(x,xOld) => PayorTypes.Update(x,xOld),
				x => PayorTypes.Delete(x.PayorTypeNum));
			Walk("/reactivations",new Reactivation { PatNum=10,ReactivationNote="" },Reactivations.Insert,x => x.DoNotContact=true,(x,xOld) => Reactivations.Update(x),
				x => Reactivations.Delete(x.ReactivationNum));
			long questionNum=_kit.Rows.Add(ApiRowTables.Get<Question>(),new JsonObject { ["Answer"]="No" });
			Questions.Update(new Question { QuestionNum=questionNum,Answer="Yes" },new Question { QuestionNum=questionNum,Answer="No" });
			_kit.AssertRequests("GET /questions/"+questionNum,"PUT /questions/"+questionNum);
			long formPatNum=_kit.Rows.Add(ApiRowTables.Get<FormPat>(),new JsonObject());
			FormPats.Delete(formPatNum);
			_kit.AssertRequests("GET /formpats/"+formPatNum,"DELETE /formpats/"+formPatNum);
			_kit.Serve(ApiOperations.SetReactivationStatus,new JsonObject { ["Items"]=new JsonArray() });
			Reactivations.SetStatuses(new List<(long,long)> { (10,0),(11,5) },70);
			Assert.AreEqual("{\"PatNums\":[10,11],\"ReactivationStatus\":70}",_kit.GetBody().ToJsonString());
			_kit.AssertRequests("POST /reactivations/SetStatus");
			Reactivations.SetStatus(10,0,0);
			Assert.AreEqual("{\"PatNums\":[10],\"ReactivationStatus\":null}",_kit.GetBody().ToJsonString());
		}

		private void Walk<T>(string collection,T row,Func<T,long> funcInsert,Action<T> actionChange,Action<T,T> actionUpdate,Action<T> actionDelete) where T:TableBase {
			long key=funcInsert(row);
			Assert.IsTrue(key>0);
			T rowOld=OpenPmsDental.SetupListsL.Copy(row);
			actionChange(row);
			actionUpdate(row,rowOld);
			actionDelete(row);
			_kit.AssertRequests("POST "+collection,"GET "+collection+"/"+key,"PUT "+collection+"/"+key,"GET "+collection+"/"+key,"DELETE "+collection+"/"+key);
		}

		[TestMethod]
		public void PatientField_ChangedElsewhere_IsRefused() {
			PatField patField=new PatField { PatNum=10,FieldName="Shoe size",FieldValue="8" };
			PatFields.Insert(patField);
			PatField patFieldOld=patField.Copy();
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get<PatField>(),patField.PatFieldNum,"FieldValue","10");
			patField.FieldValue="9";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PatFields.Update(patField,patFieldOld));
		}
		#endregion Popups and the plain rows
	}
}

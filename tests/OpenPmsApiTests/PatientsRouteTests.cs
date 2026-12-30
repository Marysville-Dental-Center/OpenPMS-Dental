// MA-ROUTE-PAT (docs/specs/api-patients.md): patients and families once they are routed, against the fake API: one patient's saves. Each test looks at the request that
// goes out, what the program's objects hold afterwards, and a refusal. The bodies are read by the generated request types, so a field the specification does not have
// fails. No database exists in this suite, so a routed writer that touches one fails; with the area off the API is never asked. Fictional patients only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>The fake API with the patients area's tables, routed, and a made-up user who has every permission the area asks for.</summary>
	public sealed class PatientsKit:IDisposable {
		private readonly ApiTransport _transport;
		private readonly Userod? _userodWas=Security.CurUser;
		public FakeApiServer Server { get; }
		public FakeRowsApi Rows { get; }
		public FakeSetupListsApi Lists { get; }
		public List<string> ListLog { get; }=new List<string>();

		public PatientsKit() {
			Server=ApiTestKit.StartServer();
			Rows=new FakeRowsApi(PatientOperations.Tables.ToArray());
			Lists=new FakeSetupListsApi();
			Server.Rows=Rows;
			Server.SetupLists=Lists;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;
			UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<UserGroupAttach> {
				new UserGroupAttach { UserGroupAttachNum=1,UserNum=77,UserGroupNum=3 } },"UserGroupAttach"));
			GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new[] { EnumPermType.PatientEdit,EnumPermType.SuperFamilyDisband,EnumPermType.RefAttachAdd }
				.Select((x,i) => new GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));
			Security.CurUser=new Userod { UserNum=77,UserName="Synthetic" };
			Server.ClearRequests();
		}

		public void Dispose() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			Security.CurUser=_userodWas;
			_transport.Dispose();
			Server.Dispose();
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		public void AssertRequests(params string[] arrayRequests) {
			CollectionAssert.AreEqual(arrayRequests,TakeRequests());
		}

		///<summary>The body of the last request that had one.</summary>
		public JsonObject GetBody() {
			return JsonNode.Parse(Server.GetRequests().Last(x => x.Body!="").Body)!.AsObject();
		}

		///<summary>A stored row as a document that is read, and changed by its update, field by field.</summary>
		public JsonObject AddDocument(ApiRowTable apiRowTable,ApiOperation apiOperationUpdate,TableBase row,params string[] arrayBeside) {
			string path=apiRowTable.Collection+"/"+apiRowTable.FieldKey.GetValue(row);
			Lists.Documents[path]=ApiRowValues.ToJson(apiRowTable,row);
			Lists.Serve(apiOperationUpdate,call => {
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body.Where(x => !arrayBeside.Contains(x.Key))) {
					Lists.Documents[path][keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				return Lists.Documents[path].DeepClone();
			},call => path);
			return Lists.Documents[path];
		}

		///<summary>An operation that answers what it is given, with the bodies it got.</summary>
		public List<JsonObject> Serve(ApiOperation apiOperation,JsonNode? answer) {
			List<JsonObject> listBodies=new List<JsonObject>();
			Lists.Serve(apiOperation,call => {
				listBodies.Add(call.Body);
				return answer?.DeepClone();
			});
			return listBodies;
		}

		///<summary>A patient as the database gives one: no text is null.</summary>
		public static Patient MakePatient(long patNum=10) {
			Patient patient=(Patient)ApiRowValues.FromJson(ApiRowTables.Get<Patient>(),ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),new Patient { PatNum=Math.Max(patNum,1),LName="Example",FName="Ann",
				Birthdate=new DateTime(1990,2,3),SSN="000000000",Guarantor=patNum,PriProv=4,BillingType=40,HmPhone="(555)555-0101",Email="ann@example.com",Address="1 Test St",City="Sampletown",
				PatStatus=PatientStatus.Patient }),"test");
			patient.PatNum=patNum;
			patient.EmploymentNote="";
			patient.SecurityHash="";
			return patient;
		}

		public static JsonObject ToJson(Patient patient) {
			return ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),patient);
		}
	}

	[TestClass]
	public class PatientsRouteTests {
		private PatientsKit _kit=null!;
		private Patient _patient=null!;
		private Patient _patientOld=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PatientsKit();
			_patient=PatientsKit.MakePatient();
			_patientOld=_patient.Copy();
			_kit.AddDocument(ApiRowTables.Get<Patient>(),ApiOperations.UpdatePatient,_patient,"SameForFamily");
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private JsonObject Stored => _kit.Lists.Documents["/patients/10"];

		#region The area
		[TestMethod]
		public void TheArea_IsOff_WithItsFeatureAndOperations() {
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.Patients,"Switched on with insurance plans, in a later release.");
			Assert.AreEqual(("/patients","PatientsArea"),ApiRouting.GetFeature(ApiArea.Patients));
			List<string> listOperationIds=ApiRouting.GetOperationIds(ApiArea.Patients).ToList();
			CollectionAssert.AllItemsAreUnique(listOperationIds);
			CollectionAssert.IsSubsetOf(new[] { "savePatientEdit","updatePatient","updatePatientNote","movePatient","addFamily","createReferral","updatePopup","deleteFormPat" },
				listOperationIds);
		}

		[TestMethod]
		public void WithTheAreaOff_TheProgramWritesItself_AndNeverAsksTheApi() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			_patient.City="Elsewhere";
			AssertTouchesTheDatabase(() => Patients.Update(_patient,_patientOld));
			AssertTouchesTheDatabase(() => PatientNotes.Update(new PatientNote { PatNum=10,Medical="x" },new PatientNote { PatNum=10 },10));
			AssertTouchesTheDatabase(() => RefAttaches.Insert(new RefAttach { PatNum=10,ReferralNum=5 }));
			AssertTouchesTheDatabase(() => Employers.GetEmployerNum("Example Works"));
			_kit.AssertRequests();
		}

		///<summary>An import the specification has no operation for keeps writing itself, and only until it is over.</summary>
		[TestMethod]
		public void KeepDirect_WritesItself_UntilItIsOver() {
			_patient.City="Elsewhere";
			using(PatientCalls.KeepDirect()) {
				Assert.IsTrue(PatientCalls.IsDirect());
				using(PatientCalls.KeepDirect()) {
				}
				Assert.IsTrue(System.Threading.Tasks.Task.Run(() => PatientCalls.IsDirect()).Result,"What it starts, too.");
				AssertTouchesTheDatabase(() => Patients.Update(_patient,_patientOld));
			}
			_kit.AssertRequests();
			Assert.IsFalse(PatientCalls.IsDirect());
			Assert.IsTrue(Patients.Update(_patient,_patientOld));
			_kit.AssertRequests("GET /patients/10","PUT /patients/10");
		}

		private static void AssertTouchesTheDatabase(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is ApiException) && !(ex is AssertFailedException)) {
				return;//there is none
			}
			Assert.Fail("The direct code did not run.");
		}

		///<summary>What only an operation of its own may write is refused before anything is sent or written.</summary>
		[TestMethod]
		public void WritersWithAnOperationOfTheirOwn_AreRefused_AndNothingIsSent() {
			Action[] arrayActions=new Action[] { () => Patients.Insert(new Patient(),false),() => Patients.Delete(_patient),() => Patients.CreateNewPatient("a","b",DateTime.MinValue,1,0,""),
				() => Patients.UpdateFamilyBillingType(1,10),() => Patients.UpdateProv(10,1),() => Patients.MoveSuperFamily(1,2),() => Patients.AssignToSuperfamily(1,2),
				() => Patients.UpdateNotesForFam(_patient,true),() => Referrals.Insert(new Referral()),() => Guardians.Insert(new Guardian()),() => Guardians.DeleteForFamily(10),
				() => ReferralClinicLinks.InsertClinicLinksForReferral(5,new List<long> { 1 },true),() => Reactivations.UpdateStatus(1,2),
				() => PatientLinks.Insert(new PatientLink { LinkType=PatientLinkType.Clone,PatNumFrom=1,PatNumTo=2 }),() => FormPats.Insert(new FormPat()),
				() => PhoneNumbers.SyncPat(_patient) };
			for(int i=0;i<arrayActions.Length;i++) {
				Assert.ThrowsExactly<InvalidOperationException>(arrayActions[i],i.ToString());
			}
			_kit.AssertRequests();
		}
		#endregion The area

		#region The patient's row
		[TestMethod]
		public void Update_SendsOnlyWhatDiffers_AndCopiesNothingToTheFamily() {
			Stored["ApptModNote"]="Written elsewhere meanwhile.";
			_patient.City="Newtown";
			_patient.TxtMsgOk=YN.Yes;
			_patient.FeeSched=0;
			_patient.SiteNum=6;
			Assert.IsTrue(Patients.Update(_patient,_patientOld));
			Assert.AreEqual("{\"City\":\"Newtown\",\"SiteNum\":6,\"TxtMsgOk\":\"Yes\",\"SameForFamily\":[]}",_kit.GetBody().ToJsonString());
			_kit.AssertRequests("GET /patients/10","PUT /patients/10");
			Assert.AreEqual("Written elsewhere meanwhile.",(string?)Stored["ApptModNote"]);
			Assert.IsFalse(Patients.Update(_patient,_patient.Copy()),"Nothing differs.");
			_kit.AssertRequests();
			Assert.IsTrue(Patients.Update(_patient,_patientOld),"Saved already: its answer was lost.");
			_kit.AssertRequests("GET /patients/10");
		}

		[TestMethod]
		public void Update_ChangedElsewhere_InTheSameField_IsRefusedByName_InAnotherFieldItGoesThrough() {
			_patient.City="Newtown";
			_patient.HmPhone="(555)555-0102";
			Stored["City"]="Othertown";
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Patients.Update(_patient,_patientOld));
			Assert.AreEqual("This patient was changed on another computer (city). Close it and open it again to see the change.",ex.Message);
			_kit.AssertRequests("GET /patients/10");
			Stored["City"]="Sampletown";
			_kit.Lists.ActionBeforeWrite=() => Stored["BalTotal"]=12.5;//aging ran between the read and the save
			Assert.IsTrue(Patients.Update(_patient,_patientOld));
			_kit.AssertRequests("GET /patients/10","PUT /patients/10","GET /patients/10","PUT /patients/10");
			Assert.IsFalse(string.Join("\n",_kit.ListLog).Contains("Newtown"),"No value in the log.");
		}

		[TestMethod]
		public void Update_OfWhatOtherOperationsWrite_IsAMistakeOfTheProgram() {
			foreach(Action<Patient> action in new Action<Patient>[] { x => x.Guarantor=11,x => x.SuperFamily=11,x => x.HasIns="I",x => x.EstBalance=5,x => x.BalTotal=5,
				x => x.DiscountPlanNum=3 })
			{
				Patient patient=_patientOld.Copy();
				action(patient);
				Assert.ThrowsExactly<InvalidOperationException>(() => Patients.Update(patient,_patientOld));
			}
			//Named by the first use of the chart's images while the window was open: no change of the window's. Another name is one.
			_patient.ImageFolder="ExampleAnn10";
			Assert.IsFalse(Patients.Update(_patient,_patientOld));
			_patientOld.ImageFolder="ExampleAnn10";
			_patient.ImageFolder="Other10";
			Assert.ThrowsExactly<InvalidOperationException>(() => Patients.Update(_patient,_patientOld));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void ImageFolder_OfAChartWithoutOne_IsNamedByTheApi() {
			_kit.Serve(ApiOperations.EnsurePatientImageFolder,new JsonObject { ["PatNum"]=10,["ImageFolder"]="ExampleAnna10" });//named elsewhere, before the first name changed
			Assert.AreEqual("ExampleAnna10",ImageStore.GetNewImageFolderName(_patient));
			_kit.AssertRequests("POST /patients/10/ImageFolder");
			foreach(string name in new[] { "","..","Example/10","Example\\10" }) {//it becomes a part of a path
				_kit.Serve(ApiOperations.EnsurePatientImageFolder,new JsonObject { ["PatNum"]=10,["ImageFolder"]=name });
				Assert.ThrowsExactly<ApplicationException>(() => ImageStore.GetNewImageFolderName(_patient),name);
			}
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(404,"not_found","No such patient");
			Assert.IsInstanceOfType<ApiException>(Assert.ThrowsExactly<ApplicationException>(() => ImageStore.GetNewImageFolderName(_patient)).InnerException);
			_kit.TakeRequests();
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.AreEqual("ExampleAnn10",ImageStore.GetNewImageFolderName(_patient),"The program's own name.");
			_kit.AssertRequests();
		}

		///<summary>A user who may not see a birth date or a Social Security number gets neither; the API alone can tell whether it changed.</summary>
		[TestMethod]
		public void Update_WhatTheUserMayNotSee_IsSentUnseen() {
			Stored.Remove("Birthdate");
			Stored["SSN"]="xxxxx0000";
			_patient.Birthdate=new DateTime(1991,2,3);
			_patient.SSN="000000001";
			Patients.Update(_patient,_patientOld);
			Assert.AreEqual("{\"Birthdate\":\"1991-02-03\",\"SSN\":\"000000001\",\"SameForFamily\":[]}",_kit.GetBody().ToJsonString());
		}

		[TestMethod]
		public void Update_EmailTaken_IsTheRulesException() {
			_patient.Email="other@example.com";
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"email_taken","Another chart already holds this email");
			ODException ex=Assert.ThrowsExactly<ODException>(() => Patients.Update(_patient,_patientOld));
			StringAssert.StartsWith(ex.Message,"This e-mail address is already on another patient's chart");
		}

		///<summary>An import: a taken address is left out and the rest is saved, without a question before it; another refusal stays one.</summary>
		[TestMethod]
		public void UpdateOrLeaveEmailOut_TheRestIsSaved_AndNoDatabaseIsAsked() {
			string emailOld=_patientOld.Email;
			_patient.Email="other@example.com";
			_patient.City="Elsewhere";
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"email_taken","Another chart already holds this email");
			Assert.IsTrue(PatientEmailRule.UpdateOrLeaveEmailOut(_patient,_patientOld));
			Assert.AreEqual(emailOld,_patient.Email);
			Assert.AreEqual("{\"City\":\"Elsewhere\",\"SameForFamily\":[]}",_kit.GetBody().ToJsonString());
			_patient.Email="free@example.com";
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"something_else","Not now");
			Assert.IsFalse(Assert.Throws<Exception>(() => PatientEmailRule.UpdateOrLeaveEmailOut(_patient,_patientOld)) is ODException);
			Assert.AreEqual("free@example.com",_patient.Email);
			Assert.IsFalse(PatientEmailRule.UpdateOrLeaveEmailOut(_patient,_patientOld));
		}

		///<summary>READS-FORMS: a form is imported, and the insurance before the patient: who has the address is asked first. Not for a chart that may share one, nor for the patient's own.</summary>
		[TestMethod]
		public void TheEmailRule_AsksTheSearch_AndTheAddressIsInNoUrl() {
			using PrefsFilled prefsFilled=new PrefsFilled();
			JsonArray jsonArray=new JsonArray(new[] { (_patient.PatNum,"Own","Patient"),(8001,"Archived","Archived"),(8002,"Another","Patient"),(8003,"Nonpatient","NonPatient"),(8004,"Taken","Deceased") }
				.Select(x => (JsonNode?)new JsonObject { ["PatNum"]=x.Item1,["LName"]=x.Item2,["FName"]="Dora",["PatStatus"]=x.Item3,["Guarantor"]=x.Item1,
					["Email"]=x.Item1==8002 ? "someone_else@example.com.example" : "Some_One@example.com" }).ToArray());
			string emailAsked="";
			_kit.Lists.Serve(ApiOperations.SearchPatients,call => {
				emailAsked=(string)call.Body["Email"]!;
				return new JsonObject { ["Items"]=jsonArray.DeepClone(),["HasMore"]=false,["ServerDateTime"]="2026-03-04T10:00:00-08:00" };
			});
			_kit.TakeRequests();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			try {
				string problem=PatientEmailRule.GetSaveProblem("some_one@example.com ",_patient.PatNum,PatientStatus.Patient);
				StringAssert.StartsWith(problem,"This e-mail address is already on another patient's chart");
				StringAssert.Contains(problem,"Taken, Dora");
				Assert.AreEqual("some\\_one@example.com",emailAsked,"The sign stands for itself.");
				_kit.AssertRequests("POST /patients/Search");
				Assert.AreEqual("",PatientEmailRule.GetSaveProblem("some_one@example.com",_patient.PatNum,PatientStatus.NonPatient));
				Assert.AreEqual("",PatientEmailRule.GetSaveProblem("",_patient.PatNum,PatientStatus.Patient));
				_kit.AssertRequests();
				Assert.AreEqual("",PatientEmailRule.GetSaveProblem("free@example.com",_patient.PatNum,PatientStatus.Patient));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
		#endregion The patient's row

		#region Notes and the orthodontic chart's lock
		[TestMethod]
		public void Note_OnlyWhatDiffers_LineEndsAreNoChange_AndTheFamilysNoteByItsOwnCall() {
			PatientNote patientNoteOld=new PatientNote { PatNum=10,FamFinancial="Pays monthly.",Medical="One\r\ntwo",Service="",MedicalComp="",Treatment="",ICEName="",ICEPhone="",ApptPhone="" };
			_kit.AddDocument(ApiRowTables.Get<PatientNote>(),ApiOperations.UpdatePatientNote,patientNoteOld);
			JsonObject stored=_kit.Lists.Documents["/patientnotes/10"];
			PatientNote patientNote=patientNoteOld.Copy();
			patientNote.Medical="One\ntwo";
			PatientNotes.Update(patientNote,patientNoteOld,10);
			_kit.AssertRequests();
			patientNote.Treatment="Crown next.";
			patientNote.UserNumOrthoLocked=7;//read later than the note
			PatientNotes.Update(patientNote,patientNoteOld,10);
			Assert.AreEqual("{\"Treatment\":\"Crown next.\"}",_kit.GetBody().ToJsonString());
			_kit.AssertRequests("GET /patientnotes/10","PUT /patientnotes/10");
			//The family's note
			List<JsonObject> listBodies=new List<JsonObject>();
			_kit.Lists.Serve(ApiOperations.SetPatientNoteFamilyFinancial,call => {
				listBodies.Add(call.Body);
				return stored.DeepClone();
			},call => "/patientnotes/10");//with the note's ETag
			patientNoteOld=patientNote.Copy();
			TypedNotes.FuncGetNumbersOverride=(patNum,isFamily) => isFamily ? new List<string> { OpenPmsDentalTests.TypedNoteCases.MemberId } : new List<string>();
			try {//api-ledger.md, section 9, number 80
				PatientNote patientNoteCard=patientNote.Copy();
				patientNoteCard.FamFinancial=OpenPmsDentalTests.TypedNoteCases.Typed;
				PatientNotes.Update(patientNoteCard,patientNoteOld,9);
				Assert.AreEqual(OpenPmsDentalTests.TypedNoteCases.Stored,(string?)listBodies.Single()["FamFinancial"]);
			}
			finally {
				TypedNotes.FuncGetNumbersOverride=null;
			}
			listBodies.Clear();
			_kit.AssertRequests("GET /patientnotes/10","POST /patientnotes/10/FamilyFinancial");
			patientNote.FamFinancial="Pays weekly.";
			PatientNotes.Update(patientNote,patientNoteOld,9);
			Assert.AreEqual("{\"FamFinancial\":\"Pays weekly.\"}",listBodies.Single().ToJsonString());
			_kit.AssertRequests("GET /patientnotes/10","POST /patientnotes/10/FamilyFinancial");
			_kit.Lists.ActionBeforeWrite=() => stored["Medical"]="Written elsewhere.";//another part of it, between the read and the save
			PatientNotes.Update(patientNote,patientNoteOld,9);
			_kit.AssertRequests("GET /patientnotes/10","POST /patientnotes/10/FamilyFinancial","GET /patientnotes/10","POST /patientnotes/10/FamilyFinancial");
			stored["FamFinancial"]="Written elsewhere.";
			StringAssert.Contains(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PatientNotes.Update(patientNote,patientNoteOld,9)).Message,"(family financial note)");
			_kit.AssertRequests("GET /patientnotes/10");
		}

		[TestMethod]
		public void OrthoLock_IsReadAndSet_InTheProgramsNumbers() {
			string Answer(string holder,string userNum) => "{\"PatNum\":10,\"Holder\":\""+holder+"\",\"UserNum\":"+userNum+"}";
			foreach((string holder,string userNum,long expected) in new[] { ("Free","null",PatientNotes.ORTHO_LOCK_NONE),("User","8",8L),
				("SameUserTakeover","null",PatientNotes.ORTHO_LOCK_SAME_USER_TAKEOVER),("LocalSwitch","null",PatientNotes.ORTHO_LOCK_LOCAL_SWITCH) })
			{
				_kit.Lists.Documents["/patientnotes/10/OrthoLock"]=JsonNode.Parse(Answer(holder,userNum))!.AsObject();
				Assert.AreEqual(expected,PatientNotes.GetUserNumOrthoLocked(10));
			}
			_kit.TakeRequests();
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SetOrthoChartLock,JsonNode.Parse(Answer("User","77")));
			Assert.AreEqual(77,PatientNotes.SetUserNumOrthoLocked(10,78),"The signed-in user has it, whoever the window thinks.");
			PatientNotes.SetUserNumOrthoLocked(10,-1);
			PatientNotes.SetUserNumOrthoLocked(10,-5);
			PatientNotes.SetUserNumOrthoLocked(10,0);
			Assert.AreEqual("User,SameUserTakeover,LocalSwitch,Free",string.Join(",",listBodies.Select(x => (string?)x["Holder"])));
		}
		#endregion Notes and the orthodontic chart's lock

		#region Status
		[TestMethod]
		public void StatusOfAnAppointment_WithItsReason_AndKeptWhenRefused() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SetPatientStatus,Stored);
			Patients.SaveStatusOfAppointment(_patient,PatientStatus.Prospective,PatientStatusReason.AppointmentMoved);
			Assert.AreEqual(PatientStatus.Prospective,_patient.PatStatus);
			Assert.AreEqual("{\"PatStatus\":\"Prospective\",\"Reason\":\"AppointmentMoved\"}",listBodies.Single().ToJsonString());
			_kit.AssertRequests("POST /patients/10/SetStatus");
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"status_changed","The patient is no longer prospective");
			Assert.ThrowsExactly<ApiException>(() => Patients.SaveStatusOfAppointment(_patient,PatientStatus.Patient,PatientStatusReason.AppointmentMoved));
			Assert.AreEqual(PatientStatus.Prospective,_patient.PatStatus,"Nothing unsaved is shown as saved.");
		}

		[TestMethod]
		public void StatusTool_SaysWhoWasChanged_AndWhoWasNot() {
			List<Patient> listPatients=new List<Patient> { _patient,PatientsKit.MakePatient(11),PatientsKit.MakePatient(12),PatientsKit.MakePatient(13) };
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SetPatientStatuses,JsonNode.Parse("{\"PatNums\":[10],\"Refused\":[{\"PatNum\":11,\"Code\":\"patient_merged\"},"
				+"{\"PatNum\":12,\"Code\":\"status_changed\"}]}"));
			PatientStatusChangeResult result=Patients.ChangeStatuses(listPatients,PatientStatus.Inactive,"Patient Status Tool","");
			Assert.AreEqual("{\"PatNums\":[10,11,12,13],\"PatStatus\":\"Inactive\",\"StatusBefore\":\"Patient\"}",listBodies.Single().ToJsonString());
			Assert.AreEqual((10L,PatientStatus.Inactive),result.ListPatientsChanged.Select(x => (x.PatNum,x.PatStatus)).Single());
			CollectionAssert.AreEqual(new[] { "Not allowed to change the status of a merged patient.","The status was changed on another computer." },
				result.ListRefused.Select(x => x.reason).ToList());
			Assert.AreEqual(PatientStatus.Patient,_patient.PatStatus);
		}
		#endregion Status

		#region A new patient
		[TestMethod]
		public void NewPatient_IsStarted_AndGivenUp() {
			Patient patientNew=PatientsKit.MakePatient(50);
			patientNew.PatStatus=PatientStatus.Deleted;
			patientNew.SuperFamily=9;
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.StartPatient,PatientsKit.ToJson(patientNew));
			Patient patient=Patients.StartNewPatient("example","ann",new DateTime(1990,2,3),4,0,"");
			Assert.AreEqual("{\"Birthdate\":\"1990-02-03\",\"FName\":\"Ann\",\"From\":\"SelectPatient\",\"LName\":\"Example\",\"PriProv\":4}",Sorted(listBodies[0]));
			Assert.AreEqual((50L,PatientStatus.Deleted,new DateTime(1990,2,3)),(patient.PatNum,patient.PatStatus,patient.Birthdate));
			patient=Patients.StartFamilyMember(_patient);
			Assert.AreEqual("{\"From\":\"FamilyModule\",\"JoinPatNum\":10}",Sorted(listBodies[1]));
			_kit.TakeRequests();
			_kit.Serve(ApiOperations.CancelNewPatient,null);
			Patients.CancelNewPatient(patient,patient.Copy(),"");
			Assert.AreEqual(0,patient.SuperFamily);
			_kit.AssertRequests("POST /patients/50/CancelNew");
		}

		[TestMethod]
		public void PersonOfAnEForm_IsAddedWhole_InOneSave() {
			Patient patient=new Patient { LName="Example",FName="Bea",Birthdate=new DateTime(1960,1,2),PatStatus=PatientStatus.NonPatient,Gender=PatientGender.Unknown,PriProv=4,Guarantor=10,City="Sampletown" };
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.CreatePatient,PatientsKit.ToJson(PatientsKit.MakePatient(51)));
			Assert.AreEqual(51,PatientSaves.CreateFromEForm(patient).PatNum);
			Assert.AreEqual("{\"Birthdate\":\"1960-01-02\",\"City\":\"Sampletown\",\"DuplicateOk\":true,\"FName\":\"Bea\",\"Gender\":\"Unknown\",\"Guarantor\":10,\"LName\":\"Example\","
				+"\"PatStatus\":\"NonPatient\",\"PriProv\":4,\"Source\":\"EForm\"}",Sorted(listBodies.Single()));
			PatientSaves.CreateFromEForm(patient.Copy(),31);//a form that is saved: its log line names it
			Assert.AreEqual("31",listBodies[1]["EFormNum"]!.ToJsonString());
		}

		private static string Sorted(JsonObject jsonObject) {
			return new JsonObject(jsonObject.Where(x => x.Value!=null).OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => new KeyValuePair<string,JsonNode?>(x.Key,x.Value!.DeepClone()))).ToJsonString();
		}
		#endregion A new patient

		#region Beside the patient
		[TestMethod]
		public void Restrictions_Races_AndEhrDetails() {
			string LIST="/patrestrictions";
			_kit.Lists.Documents[LIST]=new JsonObject { ["Items"]=new JsonArray() };
			_kit.Serve(ApiRowTables.Get<PatRestriction>().Create!,new JsonObject { ["PatRestrictionNum"]=61,["PatNum"]=10,["PatRestrictType"]="ApptSchedule" });
			Assert.AreEqual(61,PatRestrictions.Upsert(10,PatRestrict.ApptSchedule));
			Assert.AreEqual("{\"PatNum\":10,\"PatRestrictType\":\"ApptSchedule\"}",_kit.GetBody().ToJsonString());
			_kit.AssertRequests("GET /patrestrictions?PatNum=10","POST /patrestrictions");
			JsonObject restriction=new JsonObject { ["PatRestrictionNum"]=61,["PatNum"]=10,["PatRestrictType"]="ApptSchedule" };
			_kit.Lists.Documents[LIST]=new JsonObject { ["Items"]=new JsonArray(restriction.DeepClone()) };
			_kit.Lists.Documents[LIST+"/61"]=restriction;
			Assert.AreEqual(61,PatRestrictions.Upsert(10,PatRestrict.ApptSchedule),"One is there.");
			_kit.Lists.Serve(ApiRowTables.Get<PatRestriction>().Delete!,call => null,call => LIST+"/61");
			_kit.TakeRequests();
			PatRestrictions.RemovePatRestriction(10,PatRestrict.ApptSchedule);
			_kit.AssertRequests("GET /patrestrictions?PatNum=10","GET /patrestrictions/61","DELETE /patrestrictions/61");
			PatRestrictions.InsertPatRestrictApptChangeSecurityLog(10,false,true);//the API's line
			_kit.Serve(ApiOperations.RestrictFamilySchedules,new JsonObject { ["PatNums"]=new JsonArray(10,11) });
			CollectionAssert.AreEqual(new[] { 10L,11L },PatRestrictions.InsertForFam(new Family { ListPats=new[] { _patient } },PatRestrict.ApptSchedule));
			Assert.AreEqual("{\"Guarantors\":[10]}",_kit.GetBody().ToJsonString());
			_kit.Serve(ApiOperations.ReplacePatientRaces,new JsonObject { ["Items"]=new JsonArray() });
			PatientRaces.Reconcile(10,new List<PatientRace> { new PatientRace(10,"2106-3"),new PatientRace(10,"2106-3") });
			Assert.AreEqual("{\"CdcrecCodes\":[\"2106-3\"],\"PatNum\":10}",_kit.GetBody().ToJsonString());
			EhrPatient ehrPatientOld=new EhrPatient { PatNum=10,MedicaidState="WA" };
			_kit.AddDocument(ApiRowTables.Get<EhrPatient>(),ApiOperations.UpdateEhrPatient,ehrPatientOld);
			EhrPatient ehrPatient=ehrPatientOld.Clone();
			ehrPatient.VacShareOk=YN.Yes;
			_kit.TakeRequests();
			EhrPatients.Update(ehrPatient,ehrPatientOld);
			Assert.AreEqual("{\"VacShareOk\":\"Yes\"}",_kit.GetBody().ToJsonString());
			_kit.AssertRequests("GET /ehrpatients/10","PUT /ehrpatients/10");
		}

		[TestMethod]
		public void PaySimpleCustomer_IsKeptAndForgotten() {
			_kit.Serve(ApiOperations.SetPaySimpleCustomer,new JsonObject());
			PatientLinks.Insert(new PatientLink { PatNumFrom=10,PatNumTo=900,LinkType=PatientLinkType.PaySimple });
			Assert.AreEqual("{\"CustomerId\":900,\"PatNum\":10}",_kit.GetBody().ToJsonString());
			_kit.Serve(ApiOperations.DeletePaySimpleCustomer,null);
			PatientLinks.DeletePatNumTos(900,PatientLinkType.PaySimple);
			_kit.AssertRequests("POST /patientlinks/SetPaySimpleCustomer","POST /patientlinks/DeletePaySimpleCustomer");
			PatientLinks.Insert(new PatientLink { PatNumFrom=0,PatNumTo=900,LinkType=PatientLinkType.PaySimple });
			_kit.AssertRequests();//a payment without a patient
		}

		[TestMethod]
		public void BackgroundSaves_InTheirOrder_AFailureIsToldAndLogged() {
			List<string> listDone=new List<string>();
			BackgroundSaves backgroundSaves=new BackgroundSaves();
			using System.Threading.ManualResetEventSlim manualResetEventSlim=new System.Threading.ManualResetEventSlim();
			backgroundSaves.Run(() => { manualResetEventSlim.Wait(TimeSpan.FromSeconds(30)); listDone.Add("first"); });
			backgroundSaves.Run(() => throw new ApiUnavailableException("updatePatientNote","away"),() => listDone.Add("told"));
			backgroundSaves.Run(() => listDone.Add("third"));
			Assert.IsTrue(backgroundSaves.IsBusy());
			manualResetEventSlim.Set();
			backgroundSaves.WaitForClosing(TimeSpan.FromSeconds(30));
			Assert.IsFalse(backgroundSaves.IsBusy());
			CollectionAssert.AreEqual(new[] { "first","told","third" },listDone);
		}
		#endregion Beside the patient
	}
}

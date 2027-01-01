// MA-ROUTE-APPT (docs/specs/api-appointments.md, 7.1): one appointment through the OpenPMS API: Edit Appointment's save, a move, a break, the unscheduled list, a
// delete, the confirmation and the small saves: the request, what the program's objects hold afterwards, the questions and the refusals. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using static OpenPmsApi.Tests.AppointmentsApiKit;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AppointmentsSaveTests {
		private AppointmentsApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AppointmentsApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static void AssertJson(string expected,JsonNode? jsonNode) {
			ProceduresApiKit.AssertJson(expected,WithoutZones(jsonNode));
		}

		private static AppointmentEditSave MakeEdit(B.Appointment appointment,B.Appointment? appointmentOld,params long[] arrayProcNums) {
			return new AppointmentEditSave(appointment,appointmentOld) { ProcNums=arrayProcNums.ToList() };
		}

		#region The area
		[TestMethod]
		public void Area_ItsOperationsAreServed_OnlyWithItsFeature_AndItIsOff() {
			SystemPart systemPart=new SystemPart { Name="core",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=AppointmentOperations.ResourcePath,Since="1.0",
				Operations=ApiRouting.GetOperationIds(ApiArea.Appointments).ToList() });
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0" };
			systemCapabilities.Parts.Add(systemPart);
			Assert.IsFalse(ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Appointments),"Without AppointmentsArea the API does not do every write.");
			systemPart.Resources[0].Features=new List<string> { AppointmentOperations.FeatureAppointmentsArea };
			Assert.IsTrue(ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Appointments));
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.Appointments);
		}

		[TestMethod]
		public void WithTheAreaOff_TheProgramWritesItself_AndNeverAsksTheApi() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			ApiRouting.FuncIsRoutedOverride=x => false;
			appointment.Note="Changed";
			AssertTouchesTheDatabase(() => B.Appointments.Update(appointment,appointmentOld));
			AssertTouchesTheDatabase(() => B.Appointments.SetConfirmed(appointment,20));
			AssertTouchesTheDatabase(() => B.Appointments.SetPattern(appointment,"//XX//"));
			AssertTouchesTheDatabase(() => B.Schedules.ClearBlockoutsForDay(new DateTime(2026,12,28)));
			AssertTouchesTheDatabase(() => B.LabCases.Delete(5));
			AssertTouchesTheDatabase(() => B.AppointmentRules.Update(new B.AppointmentRule { AppointmentRuleNum=5 }));
			AssertTouchesTheDatabase(() => B.ApptFields.Upsert(new B.ApptField { AptNum=61,FieldName="Ride",FieldValue="Bus" },new B.ApptField()));
			_kit.AssertRequests();
		}

		///<summary>A writer that no routed save calls stops instead of writing beside the API, and says which.</summary>
		[TestMethod]
		public void Writers_ThatWouldWriteBesideTheApi_Stop() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			Action[] arrayActions=new Action[] { () => B.Appointments.Update(appointment,appointmentOld),() => B.Appointments.Insert(appointment),
				() => B.Appointments.Delete(61,true),() => B.Schedules.Update(new B.Schedule()),() => B.LabCases.Update(new B.LabCase()),
				() => B.ApptViews.Update(new B.ApptView()),() => B.Operatories.Update(new B.Operatory()),() => B.ScheduleOps.Insert(new B.ScheduleOp()),
				() => B.HistAppointments.Insert(new B.HistAppointment()),() => B.ApptFields.Update(new B.ApptField()) };
			foreach(Action action in arrayActions) {
				StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(action).Message,"writes the database");
			}
			_kit.AssertRequests();
		}

		///<summary>What waits for the API's second round writes itself, and only until it is over.</summary>
		[TestMethod]
		public void KeepDirect_WritesItself_UntilItIsOver() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			appointment.Note="Changed";
			using(AppointmentCalls.KeepDirect()) {
				Assert.IsFalse(AppointmentCalls.IsOn());
				using(AppointmentCalls.KeepDirect()) {
				}
				Assert.IsFalse(System.Threading.Tasks.Task.Run(() => AppointmentCalls.IsOn()).Result,"What it starts, too.");
				AssertTouchesTheDatabase(() => B.Appointments.Update(appointment,appointmentOld));
			}
			Assert.IsTrue(AppointmentCalls.IsOn());
			_kit.AssertRequests();
		}
		#endregion The area

		#region Edit Appointment
		[TestMethod]
		public void Edit_SendsOnlyWhatChanged_AndTheRowHoldsWhatIsStored() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => stored["ProcDescript"]="Exam, BWX");
			appointment.Note="Needs the ramp";
			appointment.ProvHyg=4;
			appointment.InsPlan1=12;
			AppointmentPlacedResult appointmentPlacedResult=AppointmentEdits.Save(MakeEdit(appointment,appointmentOld,41,42),null);
			AssertJson("{'Appointment':{'Note':'Needs the ramp','ProvHyg':4},'ProcNums':[41,42],'AptNum':61,'IsNew':false,'InsPlan1':12}",_kit.GetBody());
			_kit.AssertRequests("GET /appointments/61","POST /appointments/SaveEdit");
			Assert.AreEqual("Exam, BWX",appointment.ProcDescript);
			Assert.AreEqual(AppointmentPlacedResult.PlacementKept,appointmentPlacedResult.Placement);
		}

		///<summary>api-ledger.md, section 9, number 80.</summary>
		[TestMethod]
		public void Edit_ACardNumberInTheNote_IsMaskedBeforeItIsSent() {
			B.TypedNotes.FuncGetNumbersOverride=(patNum,isFamily) => patNum==5 ? new List<string> { OpenPmsDentalTests.TypedNoteCases.MemberId } : new List<string>();
			try {
				(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
				_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
				appointment.Note=OpenPmsDentalTests.TypedNoteCases.Typed;
				AppointmentEdits.Save(MakeEdit(appointment,appointmentOld,41),null);
				Assert.AreEqual(OpenPmsDentalTests.TypedNoteCases.Stored,(string?)_kit.GetBody()["Appointment"]!["Note"]);
				B.Appointment appointmentNew=MakeAppointment(0);
				appointmentNew.Note=OpenPmsDentalTests.TypedNoteCases.Typed;
				AppointmentEdits.Save(MakeEdit(appointmentNew,null,41),null);
				Assert.AreEqual(OpenPmsDentalTests.TypedNoteCases.Stored,(string?)_kit.GetBody()["Appointment"]!["Note"]);
			}
			finally {
				B.TypedNotes.FuncGetNumbersOverride=null;
			}
		}

		[TestMethod]
		public void Edit_ANewOne_IsStoredOnce_AlsoWhenItsAnswerIsLost() {
			B.Appointment appointment=MakeAppointment(0);
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			AppointmentEditSave appointmentEditSave=MakeEdit(appointment,null,41);
			appointmentEditSave.IsDraft=true;
			_kit.Api.CountAnswersToLose=3;//and of the retries of the first try
			Assert.Throws<ApiException>(() => AppointmentEdits.Save(appointmentEditSave,null));
			Assert.AreEqual(0,appointment.AptNum);
			_kit.Api.CountAnswersToLose=0;
			AppointmentEdits.Save(appointmentEditSave,null);//the user presses Save again
			JsonObject body=_kit.GetBody();
			Assert.IsFalse(body.ContainsKey("AptNum"));
			Assert.IsTrue((bool)body["IsDraft"]!);
			Assert.AreEqual(5L,(long)body["Appointment"]!["PatNum"]!);
			Assert.AreNotEqual(0,appointment.AptNum);
			Assert.AreEqual(1,_kit.Api.Documents.Keys.Count(x => x.StartsWith("/appointments/",StringComparison.Ordinal)));
		}

		///<summary>The first Save broke the appointment, and its answer was lost. The next one has a longer note: the first request goes once more, and the second has only the note. The appointment is not broken a second
		///time, and stays on the Unscheduled List.</summary>
		[TestMethod]
		public void Edit_ChangedAfterALostAnswer_HasOnlyWhatIsNew_AndBreaksOnce() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			int countBroken=0;
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => {
				if(call.Body["Broken"]!=null) {
					countBroken++;
					stored["AptStatus"]="UnschedList";
					stored["Op"]=null;
				}
			});
			AppointmentEditSave Make() {
				AppointmentEditSave appointmentEditSave=MakeEdit(appointment,appointmentOld,41);
				appointmentEditSave.Broken=new AppointmentBroken { BreakType="Missed" };
				appointmentEditSave.Then="Unscheduled";
				return appointmentEditSave;
			}
			appointment.AptStatus=B.ApptStatus.Broken;
			appointment.Note="Called";
			_kit.Api.CountAnswersToLose=3;//and of the retries of the first try
			Assert.Throws<ApiException>(() => AppointmentEdits.Save(Make(),null));
			_kit.Api.CountAnswersToLose=0;
			appointment.Note="Called twice";
			AppointmentEditSave appointmentEditSaveNext=Make();
			AppointmentPlacedResult appointmentPlacedResult=AppointmentEdits.Save(appointmentEditSaveNext,null);
			AssertJson("{'Appointment':{'Note':'Called twice'},'ProcNums':[41],'AptNum':61,'IsNew':false}",_kit.GetBody());
			Assert.AreEqual(1,countBroken);
			Assert.AreEqual(B.ApptStatus.Broken,appointmentEditSaveNext.StatusOfStoredBreak);
			Assert.AreEqual(B.ApptStatus.UnschedList,appointment.AptStatus);
			Assert.AreEqual("Called twice",appointment.Note);
			Assert.AreEqual(0,appointmentPlacedResult.Warnings.Count);
		}

		///<summary>After the first Save, whose answer was lost, the other one of Broken and Unscheduled is chosen, or another place for the broken one. Each asks for the break again, and the API would chart, and charge,
		///the broken procedure a second time. The status goes; to Broken again it goes with the word that no procedure is charted.</summary>
		[TestMethod]
		public void Edit_AnotherStatusAfterALostBreak_IsNoSecondBreak() {
			foreach((B.ApptStatus statusFirst,string thenFirst,B.ApptStatus statusNext,string thenNext,string statusSent,string brokenSent) in new[] {
				(B.ApptStatus.Broken,"Stay",B.ApptStatus.UnschedList,"","UnschedList",""),
				(B.ApptStatus.UnschedList,"",B.ApptStatus.Broken,"Stay","Broken",",'Broken':{'BreakType':'Missed','IsProcedureCharted':false}"),
				(B.ApptStatus.Broken,"Stay",B.ApptStatus.Broken,"Unscheduled","UnschedList",""),
			}) {
				(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
				int countCharged=0;
				_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => countCharged+=call.Body["Broken"]==null || (bool?)call.Body["Broken"]!["IsProcedureCharted"]==false ? 0 : 1);
				AppointmentEditSave Make(B.ApptStatus apptStatus,string then) {
					appointment.AptStatus=apptStatus;
					AppointmentEditSave appointmentEditSave=MakeEdit(appointment,appointmentOld,41);
					appointmentEditSave.Broken=new AppointmentBroken { BreakType="Missed" };
					appointmentEditSave.Then=then;
					return appointmentEditSave;
				}
				string what=statusFirst+" "+thenFirst+", then "+statusNext+" "+thenNext;
				_kit.Api.CountAnswersToLose=3;//and of the retries of the first try
				Assert.Throws<ApiException>(() => AppointmentEdits.Save(Make(statusFirst,thenFirst),null));
				_kit.Api.CountAnswersToLose=0;
				AppointmentEditSave appointmentEditSaveNext=Make(statusNext,thenNext);
				AppointmentPlacedResult appointmentPlacedResult=AppointmentEdits.Save(appointmentEditSaveNext,null);
				AssertJson("{'Appointment':{'AptStatus':'"+statusSent+"'},'ProcNums':[41],'AptNum':61,'IsNew':false"+brokenSent+"}",_kit.GetBody());
				Assert.AreEqual(1,countCharged,what);
				Assert.AreEqual(statusFirst,appointmentEditSaveNext.StatusOfStoredBreak,what);
				Assert.AreEqual(0,appointmentPlacedResult.Warnings.Count,what);
			}
		}

		///<summary>After the first Save, whose answer was lost, the user takes the break back. The first request breaks the appointment all the same, and charts the broken procedure: nothing was said, and the patient kept
		///the charge. Where none was charted there is nothing to look at.</summary>
		[TestMethod]
		public void Edit_ALostBreakTakenBack_IsSaid() {
			foreach((B.ApptStatus statusNext,string? breakType,bool? isCharted,bool isTold) in new (B.ApptStatus,string?,bool?,bool)[] {
				(B.ApptStatus.Scheduled,"Missed",null,true),(B.ApptStatus.Complete,"Missed",true,true),(B.ApptStatus.UnschedList,"Missed",null,false),
				(B.ApptStatus.Scheduled,"Missed",false,false),(B.ApptStatus.Scheduled,null,null,false),
			}) {
				string what=statusNext+", "+breakType+", charted: "+isCharted;
				(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
				List<string> listBroken=new List<string>();
				_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => listBroken.Add(call.Body["Broken"]==null ? "" : "broken"));
				appointment.AptStatus=B.ApptStatus.Broken;
				AppointmentEditSave appointmentEditSave=MakeEdit(appointment,appointmentOld,41);
				appointmentEditSave.Broken=new AppointmentBroken { BreakType=breakType,IsProcedureCharted=isCharted };
				appointmentEditSave.Then="Stay";
				_kit.Api.CountAnswersToLose=3;//and of the retries of the first try
				Assert.Throws<ApiException>(() => AppointmentEdits.Save(appointmentEditSave,null));
				_kit.Api.CountAnswersToLose=0;
				appointment.AptStatus=statusNext;
				AppointmentPlacedResult appointmentPlacedResult=AppointmentEdits.Save(MakeEdit(appointment,appointmentOld,41),null);
				Assert.AreEqual("broken,",string.Join(",",listBroken),what);
				Assert.AreEqual(statusNext,appointment.AptStatus,what);
				Assert.AreEqual(isTold ? "Your first Save broke this appointment. Look at the broken procedure in the Chart." : "",string.Join("|",appointmentPlacedResult.Warnings),what);
			}
		}

		///<summary>Somebody put a procedure on the appointment between the window's reading and its save: the save would take it off again.</summary>
		[TestMethod]
		public void Edit_TheProceduresChangedSinceTheyWereRead_IsRefused() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			appointmentOld.ETagShown="\"before\"";
			_kit.ChangeElsewhere("/appointments/61","ProcDescript","Exam, BWX");
			appointment.Note="Called";
			AppointmentEditSave appointmentEditSave=MakeEdit(appointment,appointmentOld,41);
			appointmentEditSave.ProcDescriptRead="Exam";
			StringAssert.Contains(Assert.Throws<ApiPreconditionFailedException>(() => AppointmentEdits.Save(appointmentEditSave,null)).Message,"(procedures)");
			appointmentEditSave.ProcDescriptRead="Exam, BWX";//read again
			AppointmentEdits.Save(appointmentEditSave,null);
			Assert.AreEqual("Called",appointment.Note);
		}

		[TestMethod]
		public void Edit_ToComplete_TellsThisComputerOfItsProcedures() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => answer["ProcNumsCompleted"]=Nums(41,42));
			appointment.AptStatus=B.ApptStatus.Complete;
			AppointmentEdits.Save(MakeEdit(appointment,appointmentOld,41,42),null);
			AssertJson("{'Appointment':{'AptStatus':'Complete'},'ProcNums':[41,42],'AptNum':61,'IsNew':false}",_kit.GetBody());
			CollectionAssert.AreEqual(new List<long> { 41,42 },_kit.ListProcNumsCompleted);//Materials used, and the attachments prompt
		}

		[TestMethod]
		public void Edit_Broken_IsSentWithWhereItGoes_AndTheRowIsWhereItWent() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => {
				stored["AptStatus"]="UnschedList";
				answer["Placement"]="Unscheduled";
				answer["Warnings"]=new JsonArray("No message was written.");
			});
			appointment.AptStatus=B.ApptStatus.Broken;
			AppointmentEditSave appointmentEditSave=MakeEdit(appointment,appointmentOld);
			appointmentEditSave.Broken=new AppointmentBroken { BreakType="Missed" };
			appointmentEditSave.Then="Unscheduled";
			appointmentEditSave.IsPlaceFitted=true;
			AppointmentPlacedResult appointmentPlacedResult=AppointmentEdits.Save(appointmentEditSave,null);
			AssertJson("{'Appointment':{'AptStatus':'Broken'},'ProcNums':[],'AptNum':61,'IsNew':false,'Broken':{'BreakType':'Missed'},'Then':'Unscheduled','FitPlace':true}",_kit.GetBody());
			Assert.AreEqual(AppointmentPlacedResult.PlacementUnscheduled,appointmentPlacedResult.Placement);
			Assert.AreEqual(B.ApptStatus.UnschedList,appointment.AptStatus);
			CollectionAssert.AreEqual(new List<string> { "No message was written." },appointmentPlacedResult.Warnings);
		}

		[TestMethod]
		public void Edit_ItsQuestions_AreAskedInTheApisWords_AndAnsweredInTheSameRequest() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			appointment.ProvNum=8;
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => {
				if(call.Body["Answers"]?["frequency"]==null) {
					throw ProceduresApiKit.Question("frequency","This date will cause frequency conflicts.");
				}
				if(call.Body["Answers"]?["provider_fee"]==null) {
					throw ProceduresApiKit.Question("provider_fee","Procedure fees are different.");
				}
			});
			List<string> listAsked=new List<string>();
			AppointmentEditSave appointmentEditSave=MakeEdit(appointment,appointmentOld);
			appointmentEditSave.Answers[AppointmentAnswer.CompletedProvider]=AppointmentAnswer.Yes;//the window asked itself
			AppointmentEdits.Save(appointmentEditSave,apiQuestion => {
				listAsked.Add(apiQuestion.Text);
				return AppointmentAnswer.Of(apiQuestion.Code!=AppointmentAnswer.ProviderFee);
			});
			CollectionAssert.AreEqual(new[] { "This date will cause frequency conflicts.","Procedure fees are different." },listAsked);
			AssertJson("{'completed_provider':'Yes','frequency':'Yes','provider_fee':'No'}",_kit.GetBody()["Answers"]);//No to the fees is a choice, not a stop
		}

		[TestMethod]
		public void Edit_ANoThatStops_SavesNothing_AndTheWindowKeepsWhatItHas() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			appointment.Note="Typed";
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => throw ProceduresApiKit.Question("specialty","The specialty does not match."));
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => AppointmentEdits.Save(MakeEdit(appointment,appointmentOld),x => AppointmentAnswer.No));
			Assert.AreEqual("Typed",appointment.Note);
			Assert.AreEqual("",(string?)_kit.Api.Documents[PathOf(61)]["Note"]);
		}

		[TestMethod]
		public void Edit_MovedElsewhereMeanwhile_IsRefused_BeforeAnythingIsSent() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			_kit.ChangeElsewhere(PathOf(61),"AptDateTime","2026-12-29T10:00:00");
			appointment.Note="Typed";
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AppointmentEdits.Save(MakeEdit(appointment,appointmentOld),null));
			StringAssert.Contains(ex.Message,"date and time");
			_kit.AssertRequests("GET /appointments/61");
		}

		[TestMethod]
		public void Edit_AnotherColumnChangedElsewhere_IsNotInTheWay_AndIsNotOverwritten() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			_kit.ChangeElsewhere(PathOf(61),"Confirmed",21);
			appointment.Note="Typed";
			AppointmentEdits.Save(MakeEdit(appointment,appointmentOld),null);
			AssertJson("{'Note':'Typed'}",_kit.GetBody()["Appointment"]);
			Assert.AreEqual(21,appointment.Confirmed);
		}

		[TestMethod]
		public void Edit_AChangedTime_CannotBeSentWithThisSave_AndIsNotDroppedInSilence() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			appointment.AptDateTime=appointment.AptDateTime.AddHours(1);
			Assert.ThrowsExactly<InvalidOperationException>(() => AppointmentEdits.Save(MakeEdit(appointment,appointmentOld),null));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void CancelNew_TakesBackWhatADraftStored() {
			_kit.Api.Serve(ApiOperations.CancelNewAppointment,call => null);
			AppointmentEdits.CancelNew(61);
			_kit.AssertRequests("POST /appointments/61/CancelNew");
		}

		///<summary>The window's Remove: the appointment goes with the request, so that those it leaves empty are asked about.</summary>
		[TestMethod]
		public void DeleteProcedures_NamesTheAppointment() {
			_kit.Api.Serve(ApiOperations.DeleteProcedures,call => new JsonObject { ["Deleted"]=Nums(41),["Skipped"]=new JsonArray(),["AptNumsDeleted"]=new JsonArray() });
			B.Procedure procedure=ProceduresApiKit.MakeProcedure(41);
			_kit.Api.Documents[ProceduresApiKit.PathOf(41)]=ApiRowValues.ToJson(ApiRowTables.Get<B.Procedure>(),procedure);
			AppointmentProcedures.Delete(new List<B.Procedure> { procedure },61,
				new Dictionary<string,string> { [AppointmentAnswer.AppointmentsDeleted]=AppointmentAnswer.Yes },null);
			JsonObject body=_kit.GetBody();
			Assert.IsTrue(body.Remove("ETags"),"Someone else's change of it is seen.");
			AssertJson("{'ProcNums':[41],'Source':'Appointment','AptNum':61,'Answers':{'appointments_deleted':'Yes'}}",body);
		}

		///<summary>READS-APPT: the window's own answer has the ETags, so Remove is one call. When one is no longer as shown it is read and compared: a change that says nothing against deleting it does not stop it.</summary>
		[TestMethod]
		public void DeleteProcedures_WithTheETagsOfTheWindow_ReadsOnlyWhenOneIsNoLongerAsShown() {
			_kit.Api.Serve(ApiOperations.DeleteProcedures,call => (string?)call.Body["ETags"]!["41"]==FakeSetupListsApi.ETagOf(_kit.Api.Documents[ProceduresApiKit.PathOf(41)])
				? new JsonObject { ["Deleted"]=Nums(41),["Skipped"]=new JsonArray(),["AptNumsDeleted"]=new JsonArray() } : throw new FakeSetupListsApi.Refusal(412,"changed","Procedures changed since you read them"));
			B.Procedure procedure=ProceduresApiKit.MakeProcedure(41);
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.Procedure>(),procedure);
			_kit.Api.Documents[ProceduresApiKit.PathOf(41)]=jsonObject;
			Dictionary<long,string> dictETags=new Dictionary<long,string> { [41]=FakeSetupListsApi.ETagOf(jsonObject) };
			List<long> Delete() => AppointmentProcedures.Delete(new List<B.Procedure> { procedure },61,new Dictionary<string,string> { [AppointmentAnswer.AppointmentsDeleted]=AppointmentAnswer.Yes },null,dictETags).Deleted;
			CollectionAssert.AreEqual(new List<long> { 41 },Delete());
			_kit.AssertRequests("POST /procedurelogs/Remove");
			jsonObject["BillingNote"]="Sample";
			CollectionAssert.AreEqual(new List<long> { 41 },Delete());
			Assert.AreEqual("Yes",(string?)_kit.GetBody()["Answers"]!["appointments_deleted"]);
			_kit.AssertRequests("POST /procedurelogs/Remove","GET /procedurelogs/41","POST /procedurelogs/Remove");
			jsonObject["ProcStatus"]="C";
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=procedure.CodeNum,ProcCode="Z0001" } },"ProcedureCode"));
			try {
				StringAssert.Contains(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Delete()).UserDetail,"Z0001");
			}
			finally {
				B.ProcedureCodes.ClearCache();
			}
			_kit.AssertRequests("POST /procedurelogs/Remove","GET /procedurelogs/41");
		}
		#endregion Edit Appointment

		#region The schedule
		[TestMethod]
		public void Move_SendsThePlace_AndTheRowHoldsWhatIsStored() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open(action:x => x.ProvHyg=4);
			_kit.ServePlaced(ApiOperations.MoveAppointment,(call,stored,answer) => stored["ClinicNum"]=6);//the operatory's
			appointment.AptDateTime=new DateTime(2026,12,28,11,0,0);
			appointment.Op=7;
			appointment.ProvHyg=0;
			AppointmentSaves.Move(appointment,appointmentOld,isFromPinboard:false,null,null);
			AssertJson("{'AptDateTime':'2026-12-28T11:00:00','Op':7,'ProvHyg':0,'DateTimeAskedToArrive':null,'Source':'Schedule'}",_kit.GetBody());
			_kit.AssertRequests("GET /appointments/61","POST /appointments/61/Move");
			Assert.AreEqual(6,appointment.ClinicNum);
		}

		///<summary>Two people move the same appointment: the second is told, and nothing is overwritten.</summary>
		[TestMethod]
		public void Move_OfOneMovedElsewhere_IsRefused_WithTheSaveOrBeforeIt() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.MoveAppointment);
			appointment.AptDateTime=new DateTime(2026,12,28,11,0,0);
			_kit.Api.ActionBeforeWrite=() => _kit.ChangeElsewhere(PathOf(61),"Op",9);//between the program's read and its save
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AppointmentSaves.Move(appointment,appointmentOld,false,null,null));
			_kit.TakeRequests();
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AppointmentSaves.Move(appointment,appointmentOld,false,null,null));
			StringAssert.Contains(ex.Message,"operatory");
			_kit.AssertRequests("GET /appointments/61");
			Assert.AreEqual("2026-12-28T09:00:00",(string?)WithoutZones(_kit.Api.Documents[PathOf(61)]["AptDateTime"]));
		}

		[TestMethod]
		public void IsWhereShown_ComparesTheTimeTheOperatoryAndTheStatus() {
			B.Appointment appointment=MakeAppointment(61);
			System.Data.DataRow dataRow=MakeRowShown(appointment);
			Assert.IsTrue(AppointmentSaves.IsWhereShown(appointment,dataRow));
			Assert.IsTrue(AppointmentSaves.IsWhereShown(appointment,null));
			appointment.AptStatus=B.ApptStatus.Broken;
			Assert.IsFalse(AppointmentSaves.IsWhereShown(appointment,dataRow));
			Assert.IsTrue(AppointmentSaves.IsWhereShown(appointment,dataRow,isStatusCompared:false));
			Assert.IsFalse(AppointmentSaves.IsWhereShown(MakeAppointment(61,x => x.Op=9),dataRow));
		}

		[TestMethod]
		public void Move_ARefusal_SaysWhy_AndTheWordsAreNotLogged() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			appointment.Op=7;
			_kit.ServePlaced(ApiOperations.MoveAppointment,(call,stored,answer) => throw ProceduresApiKit.Refused(409,"slot_taken","The slot is marked for Example lunch."));
			ApiException ex=Assert.Throws<ApiException>(() => AppointmentSaves.Move(appointment,appointmentOld,false,null,null));
			StringAssert.Contains(ProcedureCalls.GetUserText(ex),"marked for Example lunch");
			_kit.AssertNotLogged("Example lunch");
		}

		[TestMethod]
		public void SchedulePlanned_BecomesTheNewOne_WithTheProceduresThatAreElsewhere() {
			(B.Appointment appointment,B.Appointment appointmentPlanned)=_kit.Open(action:x => x.AptStatus=B.ApptStatus.Planned);
			_kit.ServePlaced(ApiOperations.SchedulePlannedAppointment,(call,stored,answer) => {
				stored["AptNum"]=77L;
				stored["AptStatus"]="Scheduled";
				answer["ProcNumsElsewhere"]=Nums(43);
			},hasETag:false);
			appointment.AptDateTime=new DateTime(2026,12,28,11,0,0);
			AppointmentPlacedResult appointmentPlacedResult=AppointmentSaves.SchedulePlanned(appointment,appointmentPlanned,null,new object());
			_kit.AssertRequests("POST /appointments/61/SchedulePlanned");
			Assert.AreEqual(77,appointment.AptNum);
			Assert.AreEqual(B.ApptStatus.Scheduled,appointment.AptStatus);
			CollectionAssert.AreEqual(new List<long> { 43 },appointmentPlacedResult.ProcNumsElsewhere);
		}

		[TestMethod]
		public void CreateRecall_OnTheUnscheduledList_OrAtAPlace() {
			_kit.ServePlaced(ApiOperations.CreateRecallAppointment);
			AppointmentPlacedResult appointmentPlacedResult=AppointmentSaves.CreateRecall(5,0);
			AssertJson("{'PatNum':5}",_kit.GetBody());
			Assert.AreNotEqual(0,appointmentPlacedResult.Appointment!.AptNum);
			AppointmentSaves.CreateRecall(5,8,new DateTime(2026,12,28,11,0,0),2);
			AssertJson("{'PatNum':5,'RecallNum':8,'AptDateTime':'2026-12-28T11:00:00','Op':2,'FitPlace':true}",_kit.GetBody());
		}

		[TestMethod]
		public void BreakAndUnschedule_SendHowItIsBroken_AndTheRowHoldsWhatIsStored() {
			(B.Appointment appointment,B.Appointment _)=_kit.Open();
			_kit.ServePlaced(ApiOperations.BreakAppointment,(call,stored,answer) => stored["AptStatus"]="Broken");
			_kit.ServePlaced(ApiOperations.UnscheduleAppointment,(call,stored,answer) => stored["AptStatus"]="UnschedList");
			AppointmentSaves.Break(appointment,new AppointmentBroken { BreakType="Cancelled" },"Stay",null);
			AssertJson("{'Then':'Stay','Broken':{'BreakType':'Cancelled'}}",_kit.GetBody());
			Assert.AreEqual(B.ApptStatus.Broken,appointment.AptStatus);
			AppointmentSaves.Unschedule(appointment,null,null);
			Assert.AreEqual(B.ApptStatus.UnschedList,appointment.AptStatus);
			_kit.AssertRequests("GET /appointments/61","POST /appointments/61/Break","GET /appointments/61","POST /appointments/61/Unschedule");
		}

		///<summary>This computer still has the setting that nothing is charted for broken appointments, and it was changed elsewhere: without a word about it the API charted the missed appointment, with its fee.</summary>
		[TestMethod]
		public void ABreak_OfWhichNoProcedureWasShown_SaysSo() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.BreakAppointment,(call,stored,answer) => stored["AptStatus"]="Broken");
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			AppointmentSaves.Break(appointment,null,"Stay",null);
			AssertJson("{'Then':'Stay','Broken':{'IsProcedureCharted':false}}",_kit.GetBody());
			(appointment,appointmentOld)=_kit.Open();
			appointment.AptStatus=B.ApptStatus.Broken;
			AppointmentEditSave appointmentEditSave=MakeEdit(appointment,appointmentOld,41);
			appointmentEditSave.Then="Stay";
			AppointmentEdits.Save(appointmentEditSave,null);
			AssertJson("{'Appointment':{'AptStatus':'Broken'},'ProcNums':[41],'AptNum':61,'IsNew':false,'Broken':{'IsProcedureCharted':false},'Then':'Stay'}",_kit.GetBody());
			appointmentOld=appointment.Copy();
			appointment.Note="Called";
			AppointmentEdits.Save(MakeEdit(appointment,appointmentOld,41),null);
			Assert.IsFalse(_kit.GetBody().ContainsKey("Broken"),"It was broken before.");
		}

		///<summary>The same where both kinds are charted: the API does not know which one it was. Its words name a choice that nobody saw, so staff read what to do, and the settings are read again before that.</summary>
		[TestMethod]
		public void ABreak_WhoseKindNobodyWasAsked_IsRefusedWithWhatToDo_AndTheSettingsAreReadAgain() {
			int countRead=0;
			AppointmentSaves.ActionReadSettingsOverride=() => countRead++;
			try {
				foreach(ApiOperation apiOperation in new[] { ApiOperations.BreakAppointment,ApiOperations.SaveAppointmentEdit }) {
					_kit.ServePlaced(apiOperation,(call,stored,answer) => throw ProceduresApiKit.Refused(409,"broken_type_required","Please select a broken procedure type."));
				}
				(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
				string text=ProcedureCalls.GetUserText(Assert.Throws<ApiException>(() => AppointmentSaves.Break(appointment,null,"Stay",null)));
				Assert.AreEqual("The setting for broken appointments was changed on another computer, so nothing was saved. Break the appointment once more, and choose missed or cancelled.",text);
				Assert.AreEqual(1,countRead);
				appointment.AptStatus=B.ApptStatus.Broken;
				text=ProcedureCalls.GetUserText(Assert.Throws<ApiException>(() => AppointmentEdits.Save(MakeEdit(appointment,appointmentOld),null)));
				StringAssert.EndsWith(text,"so nothing was saved. Choose the status Broken once more, then missed or cancelled, and save again.");
				Assert.AreEqual(2,countRead);
				AppointmentSaves.ActionReadSettingsOverride=() => throw new ApiException("listPreferences",503,"unavailable","","Not now.");
				StringAssert.Contains(Assert.Throws<ApiException>(() => AppointmentSaves.Break(appointmentOld,null,"Stay",null)).Message,"Break the appointment once more");
			}
			finally {
				AppointmentSaves.ActionReadSettingsOverride=null;
			}
		}

		[TestMethod]
		public void Delete_NamesWhereItIsDone_AndReturnsThoseThatWent() {
			_kit.Api.Serve(ApiOperations.DeleteAppointments,call => new JsonObject { ["AptNums"]=Nums(61),["ProcNumsCompleted"]=Nums() });
			CollectionAssert.AreEqual(new List<long> { 61 },AppointmentSaves.Delete(new long[] { 61,62,61,0 },AppointmentDeletePlace.Schedule,isNoteKept:true).AptNums);
			AssertJson("{'AptNums':[61,62],'Source':'Schedule','SaveNotesInCommlog':true}",_kit.GetBody());
			_kit.AssertRequests("POST /appointments/Remove");
			Assert.AreEqual(0,AppointmentSaves.Delete(Array.Empty<long>(),AppointmentDeletePlace.Schedule).AptNums.Count);
			_kit.AssertRequests();
		}
		#endregion The schedule

		#region Small saves
		///<summary>Seating is what the claims of the visit go by (docs/specs/seat-date-claims.md): the appointment on the screen has the API's time at once.</summary>
		[TestMethod]
		public void SetConfirmed_PutsTheTimeIntoTheAppointment() {
			(B.Appointment appointment,B.Appointment _)=_kit.Open();
			_kit.ServeOne(ApiOperations.ConfirmAppointment,(call,stored) => {
				stored["Confirmed"]=call.Body["Confirmed"]!.DeepClone();
				stored["DateTimeSeated"]="2026-12-28T09:04:00";
			});
			B.Appointments.SetConfirmed(appointment,23);
			AssertJson("{'Confirmed':23,'Source':'Schedule'}",_kit.GetBody());
			_kit.AssertRequests("POST /appointments/61/Confirm");
			Assert.AreEqual(23,appointment.Confirmed);
			Assert.AreEqual(new DateTime(2026,12,28,9,4,0),appointment.DateTimeSeated);
		}

		[TestMethod]
		public void ConfirmMany_ReturnsThoseThatAreGone() {
			_kit.Api.Serve(ApiOperations.ConfirmAppointments,call => new JsonObject { ["AptNumsGone"]=Nums(62) });
			CollectionAssert.AreEqual(new List<long> { 62 },AppointmentSaves.ConfirmMany(new long[] { 61,62 },23,AppointmentConfirmPlace.ConfirmationListMessage));
			AssertJson("{'AptNums':[61,62],'Confirmed':23,'Source':'ConfirmationListMessage'}",_kit.GetBody());
		}

		[TestMethod]
		public void SetPattern_HasTheLengthThatWasSaved_AndRefusesOneMovedElsewhere() {
			(B.Appointment appointment,B.Appointment _)=_kit.Open();
			_kit.ServeOne(ApiOperations.ResizeAppointment,(call,stored) => stored["Pattern"]="//XX//",hasETag:true);//shortened before the next one
			B.Appointments.SetPattern(appointment,"//XXXXXXXX//");
			AssertJson("{'Pattern':'//XXXXXXXX//'}",_kit.GetBody());
			Assert.AreEqual("//XX//",appointment.Pattern);
			_kit.TakeRequests();
			_kit.ChangeElsewhere(PathOf(61),"Op",9);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.Appointments.SetPattern(appointment,"//XXX//"));
			_kit.AssertRequests("GET /appointments/61");
		}

		[TestMethod]
		public void ChangeProvider_SendsTheHygienistOfAHygieneVisit() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open(action:x => x.IsHygiene=true);
			_kit.ServeOne(ApiOperations.ChangeAppointmentProvider,(call,stored) => stored["ProvHyg"]=call.Body["ProvNum"]!.DeepClone(),hasETag:true);
			appointment.ProvHyg=4;
			AppointmentSaves.ChangeProvider(appointment,appointmentOld,null);
			AssertJson("{'ProvNum':4}",_kit.GetBody());
			_kit.AssertRequests("GET /appointments/61","POST /appointments/61/ChangeProvider");
		}

		[TestMethod]
		public void ManyRowSaves_EachIsOneRequest() {
			(B.Appointment appointment,B.Appointment _)=_kit.Open();
			foreach(ApiOperation apiOperation in new[] { ApiOperations.SetAppointmentsPriority,ApiOperations.LockAllAppointmentTimes,ApiOperations.SetPlannedAppointmentsDone,
				ApiOperations.SyncAppointmentInsPlans,ApiOperations.RefreshAppointmentDescriptions })
			{
				_kit.Api.Serve(apiOperation,call => new JsonObject());
			}
			_kit.Api.Serve(ApiOperations.ReorderPlannedAppointments,call => null);
			_kit.Api.Serve(ApiOperations.SetAppointmentField,call => null);
			B.Appointments.SetPriority(appointment,B.ApptPriority.ASAP);
			AssertJson("{'AptNums':[61],'Priority':'ASAP','Source':'Schedule'}",_kit.GetBody());
			B.Appointments.SetAptTimeLocked();
			AppointmentSaves.SetPlannedDone(5,true);
			AssertJson("{'PatNum':5,'IsDone':true}",_kit.GetBody());
			AppointmentSaves.ReorderPlanned(5,new long[] { 62,61 });
			AssertJson("{'PatNum':5,'AptNums':[62,61]}",_kit.GetBody());
			AppointmentSaves.SyncInsPlans(new long[] { 5,5 });
			AssertJson("{'PatNums':[5]}",_kit.GetBody());
			B.Appointments.UpdateProcDescriptForAppts(new List<B.Appointment> { appointment });
			AssertJson("{'AptNums':[61]}",_kit.GetBody());
			B.ApptField MakeField(string? fieldValue) => new B.ApptField { AptNum=61,FieldName="Ride",FieldValue=fieldValue };
			AppointmentSaves.SetField(MakeField("Bus"),MakeField(null),() => "");
			AssertJson("{'FieldName':'Ride','FieldValue':'Bus'}",_kit.GetBody());
			AppointmentSaves.SetField(MakeField(""),MakeField("Bus"),() => "Bus");
			AssertJson("{'FieldName':'Ride','FieldValue':''}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "SetPriority","LockTimes","Done","Reorder","SyncInsPlans","RefreshDescriptions","SetField","SetField" },
				_kit.TakeRequests().Select(x => x.Split('/').Last()).ToArray());
		}

		///<summary>The front desk and the rooms both write there: the text of the one was lost without a word.</summary>
		[TestMethod]
		public void AnAppointmentsField_FilledBySomebodyElseMeanwhile_IsAskedAbout() {
			_kit.Api.Serve(ApiOperations.SetAppointmentField,call => null);
			B.ApptField Make(string fieldValue) => new B.ApptField { AptNum=61,FieldName="Ride",FieldValue=fieldValue };
			B.ApptField apptFieldOld=Make("");
			void Save(string fieldValue) => AppointmentSaves.SetField(Make(fieldValue),apptFieldOld,() => "Taxi at 3");
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => Save("Bus"));
			Assert.AreEqual("Taxi at 3",(string?)ex.Stored.Single().Value);
			_kit.AssertRequests();
			Assert.ThrowsExactly<ApiFieldsChangedException>(() => Save("Bus"),"After No it is asked again.");
			ex.Accept();
			Save("Bus");
			AssertJson("{'FieldName':'Ride','FieldValue':'Bus'}",_kit.GetBody());
			_kit.TakeRequests();
			apptFieldOld=Make("");
			Save("Taxi at 3");
			_kit.AssertRequests();//both wrote the same
		}

		///<summary>The schedule's read needs the right to the schedule, and leaves out what a user limited to clinics doesn't see there: the field could not be saved, or was asked about for nothing.</summary>
		[TestMethod]
		public void AnAppointmentsField_IsReadAsItsWindowReadsIt_AndTheFirstOfTwoValuesCounts() {
			_kit.Api.Serve(ApiOperations.SetAppointmentField,call => null);
			_kit.Api.Serve(ApiOperations.GetAppointmentEdit,call => new JsonObject { ["ApptFields"]=new JsonArray(new JsonObject { ["ApptFieldNum"]=null,["FieldName"]="Other",["FieldValue"]="" },
				new JsonObject { ["ApptFieldNum"]=1,["FieldName"]="Ride",["FieldValue"]="Bus" },new JsonObject { ["ApptFieldNum"]=2,["FieldName"]="Ride",["FieldValue"]="Taxi" }) });
			B.ApptField Make(string fieldName,string fieldValue) => new B.ApptField { AptNum=61,FieldName=fieldName,FieldValue=fieldValue };
			B.ApptFields.Upsert(Make("Ride","Car"),Make("Ride","Bus"));
			CollectionAssert.AreEqual(new[] { "GET /appointments/61/Edit?Parts=Prepaid","POST /appointments/61/SetField" },_kit.TakeRequests());
			Assert.AreEqual("",AppointmentSaves.ReadField(61,"Other"));
			Assert.AreEqual("",AppointmentSaves.ReadField(61,"Gone"));
			Assert.ThrowsExactly<ApiFieldsChangedException>(() => B.ApptFields.Upsert(Make("Ride","Car"),Make("Ride","")));
		}
		#endregion Small saves
	}
}

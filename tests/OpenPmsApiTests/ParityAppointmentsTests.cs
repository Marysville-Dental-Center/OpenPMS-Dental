// PARITY (owner, 2026-12-23; docs/port-notes/MA-ROUTE-APPT.md and MA-ROUTE-PROC.md, "Parity"): what the program did differently from itself once appointments and
// procedures were saved through the OpenPMS API, each closed on the program's side: against the stand-in. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Procs;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ParityAppointmentsTests {
		private AppointmentsApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AppointmentsApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			AppointmentL.FuncShowBrokenOverride=null;
			_kit.Dispose();
		}

		private static void AssertJson(string expected,JsonNode? jsonNode) {
			ProceduresApiKit.AssertJson(expected,AppointmentsApiKit.WithoutZones(jsonNode));
		}

		#region 26: a new appointment holds its time
		[TestMethod]
		public void ANewAppointment_IsStoredAsADraft_WhenItsWindowOpens_AndEnteredByItsSave() {
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			B.Appointment appointment=AppointmentsApiKit.MakeAppointment(0);
			Assert.IsTrue(AppointmentEdits.StoreDraft(appointment,null));
			Assert.AreNotEqual(0,appointment.AptNum);
			JsonObject body=_kit.GetBody();
			Assert.IsTrue((bool)body["IsDraft"]!,"No entry in the Audit Trail before Save.");
			AssertJson("'2026-12-28T09:00:00'",body["Appointment"]!["AptDateTime"]);
			Assert.AreEqual(2L,(long)body["Appointment"]!["Op"]!);
			B.Appointment appointmentStored=appointment.Copy();
			appointment.Note="First visit";
			AppointmentEdits.Save(new AppointmentEditSave(appointment,appointmentStored) { ProcNums=new List<long> { 41 },IsNew=true },null);
			AssertJson("{'Appointment':{'Note':'First visit'},'ProcNums':[41],'AptNum':"+appointment.AptNum+"}",_kit.GetBody());
			Assert.AreEqual(1,_kit.Api.Documents.Keys.Count(x => x.StartsWith("/appointments/",StringComparison.Ordinal)));
		}

		///<summary>The window's Save checks these, as the program's does; the window opens without the time being held.</summary>
		[TestMethod]
		public void ADraftTheApiDoesNotTakeYet_LeavesTheAppointmentToTheWindowsSave() {
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => throw ProceduresApiKit.Refused(409,"no_procedures","At least one procedure must be attached to the appointment."));
			B.Appointment appointment=AppointmentsApiKit.MakeAppointment(0);
			Assert.IsFalse(AppointmentEdits.StoreDraft(appointment,null));
			Assert.AreEqual(0,appointment.AptNum);
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => throw ProceduresApiKit.Refused(403,"permission_denied","Not allowed"));
			Assert.Throws<ApiException>(() => AppointmentEdits.StoreDraft(appointment,null),"May not make appointments: no window.");
		}
		#endregion 26: a new appointment holds its time

		#region 27: a message once
		[TestMethod]
		public void AWarningTheUserWasGivenBeforeTheSave_IsNotShownAgain() {
			string textProvider="The appointment provider does not match the provider on at least one completed procedure.\r\nNot authorized for: Edit Completed Procedure";
			string[] arrayWarnings=new[] { textProvider,"LabCaseNum 5 was attached to another appointment meanwhile." };
			CollectionAssert.AreEqual(new List<string> { arrayWarnings[1] },AppointmentAnswer.GetWarningsUntold(arrayWarnings,isProviderTold:true));
			CollectionAssert.AreEqual(arrayWarnings,AppointmentAnswer.GetWarningsUntold(arrayWarnings,isProviderTold:false),"One the program did not find itself is shown.");
		}
		#endregion 27: a message once

		#region 28: a refused break
		private static AppointmentBreak MakeBreak(B.Procedure procedure) {
			return new AppointmentBreak(new AppointmentBroken { BreakType="Missed" },procedure);
		}

		[TestMethod]
		public void ABreakThatIsRefused_OpensTheBrokenProcedureAgain_WithWhatWasTyped() {
			(B.Appointment appointment,B.Appointment _)=_kit.Open();
			int count=0;
			_kit.ServePlaced(ApiOperations.BreakAppointment,(call,stored,answer) => {
				if(count++==0) {
					throw ProceduresApiKit.Refused(409,"future_date","Completed procedures cannot be set for future dates.");
				}
				stored["AptStatus"]="Broken";
			});
			AppointmentBreak appointmentBreak=MakeBreak(new B.Procedure { ProcDate=new DateTime(2026,12,30),ProcFee=50,ProvNum=3,Note="Called twice",BillingNote="Waive once" });
			List<string> listShown=new List<string>();
			AppointmentL.FuncShowBrokenOverride=procedure => {
				listShown.Add(procedure.Note+"|"+procedure.BillingNote);
				procedure.ProcDate=new DateTime(2026,12,23);//the user's correction
				return true;
			};
			List<string> listRefusals=new List<string>();
			Assert.IsTrue(AppointmentL.TrySaveBreak(null,appointmentBreak,() => AppointmentSaves.Break(appointment,appointmentBreak.Broken,"Stay",null),text => {
				listRefusals.Add(text);
				return true;
			}));
			CollectionAssert.AreEqual(new List<string> { "Called twice|Waive once" },listShown);
			CollectionAssert.AreEqual(new List<string> { "Completed procedures cannot be set for future dates." },listRefusals);
			AssertJson("{'BillingNote':'Waive once','BreakType':'Missed','ClinicNum':0,'IsProcedureCharted':true,'Note':'Called twice','ProcDate':'2026-12-23','ProcFee':50,'ProvNum':3}",_kit.GetBody()["Broken"]);
			Assert.AreEqual(B.ApptStatus.Broken,appointment.AptStatus);
		}

		[TestMethod]
		public void ABreakThatIsRefused_IsLeft_WhenTheUserSaysSo() {
			(B.Appointment appointment,B.Appointment _)=_kit.Open();
			_kit.ServePlaced(ApiOperations.BreakAppointment,(call,stored,answer) => throw ProceduresApiKit.Refused(409,"restricted","The patient may not be scheduled."));
			AppointmentBreak appointmentBreak=MakeBreak(new B.Procedure { ProcDate=new DateTime(2026,12,23),Note="Called twice",BillingNote="" });
			AppointmentL.FuncShowBrokenOverride=procedure => throw new AssertFailedException("The window opened again.");
			Assert.IsFalse(AppointmentL.TrySaveBreak(null,appointmentBreak,() => AppointmentSaves.Break(appointment,appointmentBreak.Broken,"Stay",null),text => false));
			Assert.AreEqual(B.ApptStatus.Scheduled,appointment.AptStatus);
		}
		#endregion 28: a refused break

		#region 29: the operatories' tools and Database Maintenance
		[TestMethod]
		public void CombineOperatories_IsOneRequest_AndAsksWhatTheUserWasNotAsked() {
			_kit.Api.Serve(ApiOperations.MergeOperatories,call => call.Body["Answers"]?["appointments_moved"]==null
				? throw ProceduresApiKit.Question("appointments_moved","Would you like to move 1 appointments from their current operatories to Op 1?") : new JsonObject { ["OperatoryNum"]=2,["AptNumsMoved"]=AppointmentsApiKit.Nums(61) });
			B.Operatories.MergeOperatoriesIntoMaster(2,new List<long> { 2,3,4 },new List<B.Appointment> { AppointmentsApiKit.MakeAppointment(61,x => x.Op=3) });
			AssertJson("{'OperatoryNumInto':2,'OperatoryNums':[3,4],'Answers':{'appointments_moved':'Yes'}}",_kit.GetBody());
			_kit.AssertRequests("POST /operatories/Merge");
			List<string> listAsked=new List<string>();
			B.Operatories.MergeOperatoriesIntoMaster(2,new List<long> { 2,3 },new List<B.Appointment>(),x => {
				listAsked.Add(x.Text);
				return AppointmentAnswer.Yes;
			});
			Assert.AreEqual(1,listAsked.Count,"Made there since the window counted them.");
		}

		///<summary>The refusal has the appointments that would overlap, and how many there are when it doesn't name all.</summary>
		[TestMethod]
		public void CombineOperatories_ThatWouldOverlap_SaysWhichAppointments() {
			ApiException refuse(Action<JsonObject> actionMembers) {
				_kit.Api.Serve(ApiOperations.MergeOperatories,call => throw new FakeSetupListsApi.Refusal(409,"appointment_conflicts","Appointments would overlap",x => actionMembers(x)));
				return Assert.Throws<ApiException>(() => B.Operatories.MergeOperatoriesIntoMaster(2,new List<long> { 2,3 },new List<B.Appointment>()));
			}
			ApiException apiException=refuse(x => {
				x["AptNums"]=AppointmentsApiKit.Nums(61,62,62,-1);
				x["count"]=250;
			});
			CollectionAssert.AreEqual(new List<long> { 61,62 },apiException.AptNums.ToList());
			Assert.AreEqual(250,apiException.CountAppointments);
			apiException=refuse(x => x["AptNums"]=AppointmentsApiKit.Nums(61));
			Assert.AreEqual(1,apiException.CountAppointments,"Never fewer than it names.");
			Assert.AreEqual(0,refuse(x => { }).AptNums.Count);
		}

		///<summary>A member of a refusal that is not what the specification says is left out; the code, the title and the other members stay, and the program does what the code says.</summary>
		[TestMethod]
		public void ARefusal_WithAMemberThatCannotBeRead_KeepsTheRest() {
			_kit.Api.Serve(ApiOperations.MergeOperatories,call => throw new FakeSetupListsApi.Refusal(409,"appointment_conflicts","Appointments would overlap",x => {
				x["AptNums"]=AppointmentsApiKit.Nums(61);
				x["Entry"]="the first";
				x["Kinds"]=new JsonArray(new JsonObject { ["Kind"]="Payment" });//without its number
				x["ProcNums"]=new JsonObject { ["no"]="list" };
				x["Until"]=true;
			}));
			ApiException apiException=Assert.Throws<ApiException>(() => B.Operatories.MergeOperatoriesIntoMaster(2,new List<long> { 2,3 },new List<B.Appointment>()));
			Assert.AreEqual("appointment_conflicts",apiException.Code);
			Assert.AreEqual("Appointments would overlap",apiException.Message);
			Assert.AreEqual(61,apiException.AptNums.Single());
			Assert.AreEqual(-1,apiException.Entry);
		}

		[TestMethod]
		public void UpdateProvs_AnswersTheWarningTheWindowGave_AndNamesWhatItSkipped() {
			_kit.Api.Serve(ApiOperations.UpdateOperatoryAppointmentProviders,call => new JsonObject { ["AptNumsChanged"]=AppointmentsApiKit.Nums(61),["AptNumsSkipped"]=AppointmentsApiKit.Nums(62,63) });
			CollectionAssert.AreEqual(new List<long> { 62,63 },AppointmentSetupSaves.UpdateProviders(4));
			AssertJson("{'Answers':{'update_providers':'Yes'}}",_kit.GetBody());
			_kit.AssertRequests("POST /operatories/4/UpdateProviders");
		}

		[TestMethod]
		public void DatabaseMaintenance_TheFixesOfTheArea_GoToTheApi_AndSayWhatItRefuses() {
			_kit.Api.Serve(ApiOperations.RunAppointmentsMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["NumberFound"]=2,["Log"]="Fixed: 2\r\n" });
			(string name,Func<bool,B.DbmMode,string> func)[] arrayChecks=new (string,Func<bool,B.DbmMode,string>)[] {
				(nameof(B.DatabaseMaintenances.AppointmentPlannedDuplicateItemOrderPlanned),B.DatabaseMaintenances.AppointmentPlannedDuplicateItemOrderPlanned),
				(nameof(B.DatabaseMaintenances.AppointmentsEndingOnDifferentDay),B.DatabaseMaintenances.AppointmentsEndingOnDifferentDay),
				(nameof(B.DatabaseMaintenances.AppointmentsNoDateOrProcs),B.DatabaseMaintenances.AppointmentsNoDateOrProcs),
				(nameof(B.DatabaseMaintenances.AppointmentsNoPattern),B.DatabaseMaintenances.AppointmentsNoPattern),
				(nameof(B.DatabaseMaintenances.LabCaseWithInvalidLaboratory),B.DatabaseMaintenances.LabCaseWithInvalidLaboratory),
				(nameof(B.DatabaseMaintenances.LaboratoryWithInvalidSlip),B.DatabaseMaintenances.LaboratoryWithInvalidSlip),
				(nameof(B.DatabaseMaintenances.OperatoryInvalidReference),B.DatabaseMaintenances.OperatoryInvalidReference),
				(nameof(B.DatabaseMaintenances.ProviderHiddenOnAppointmentView),B.DatabaseMaintenances.ProviderHiddenOnAppointmentView),
				(nameof(B.DatabaseMaintenances.ScheduleOpsInvalidScheduleNum),B.DatabaseMaintenances.ScheduleOpsInvalidScheduleNum),
				(nameof(B.DatabaseMaintenances.SchedulesBlockoutStopBeforeStart),B.DatabaseMaintenances.SchedulesBlockoutStopBeforeStart),
				(nameof(B.DatabaseMaintenances.SchedulesDeleteDuplicateBlockouts),B.DatabaseMaintenances.SchedulesDeleteDuplicateBlockouts),
				(nameof(B.DatabaseMaintenances.SchedulesDeleteHiddenProviders),B.DatabaseMaintenances.SchedulesDeleteHiddenProviders),
				(nameof(B.DatabaseMaintenances.SchedulesDeleteProvClosed),B.DatabaseMaintenances.SchedulesDeleteProvClosed),
				(nameof(B.DatabaseMaintenances.SchedulesDeleteShort),B.DatabaseMaintenances.SchedulesDeleteShort),
				(nameof(B.DatabaseMaintenances.UnscheduledApptsWithInvalidOpNum),B.DatabaseMaintenances.UnscheduledApptsWithInvalidOpNum),
			};
			foreach((string name,Func<bool,B.DbmMode,string> func) in arrayChecks) {
				Assert.AreEqual("Fixed: 2\r\n",func(true,B.DbmMode.Fix),name);
				AssertJson("{'Check':'"+name+"','Mode':'Fix','Verbose':true}",_kit.GetBody());
				_kit.AssertRequests("POST /appointments/MaintenanceCheck");
				AppointmentsApiKit.AssertTouchesTheDatabase(() => func(true,B.DbmMode.Check));//it only reads
			}
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(403,"permission_denied","Not allowed");
			StringAssert.StartsWith(B.DatabaseMaintenances.AppointmentsNoPattern(false,B.DbmMode.Fix),"AppointmentsNoPattern: not fixed:");
		}

		///<summary>The API names providers and views itself. A view whose name begins with a number was given another view's name, and one such name ended in an error after the fix was made.</summary>
		[TestMethod]
		public void DatabaseMaintenance_TheNamesInTheLog_AreTheApis() {
			const string LOG="Removed 'Sample, Pat' from Appointment Views: 1 Front, 5, Hygiene\r\nAppointment Views deleted for having no remaining items: 5, Hygiene\r\n";
			_kit.Api.Serve(ApiOperations.RunAppointmentsMaintenanceCheck,call => new JsonObject { ["Log"]=LOG,["NumberFound"]=2 });
			Assert.AreEqual(LOG,B.DatabaseMaintenances.ProviderHiddenOnAppointmentView(true,B.DbmMode.Fix));
		}
		#endregion 29: the operatories' tools and Database Maintenance
	}

	[TestClass]
	public class ParityProceduresTests {
		private ProceduresApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ProceduresApiKit();
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=31,ProcCode="Z0001" } },"ProcedureCode"));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ProcedureCodes.ClearCache();
			_kit.Dispose();
		}

		private static B.Procedure MakeNew(string toothNum,B.ProcStat procStat=B.ProcStat.TP) {
			return ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => {
				x.ToothNum=toothNum;
				x.ProcStatus=procStat;
			});
		}

		#region 30: the date of completion
		[TestMethod]
		public void CompletePicked_AndTheStoredDateTypedBack_SendsTheDate() {
			B.Procedure procedureOld=ProceduresApiKit.MakeProcedure(41);
			_kit.Store(procedureOld);
			_kit.ServeSave();
			B.Procedure procedure=procedureOld.Copy();
			procedure.ProcStatus=B.ProcStat.C;//ProcDate is what the box says: the stored one again
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null);
			ProceduresApiKit.AssertJson("{'ProcStatus':'C','ProcDate':'2026-12-01'}",_kit.GetBody()["Procedure"]);
			B.Procedure procedureNote=procedure.Copy();
			procedureNote.BillingNote="Paid at the visit";
			ProcedureSaves.Save(new ProcedureSave(procedureNote,procedure),null);
			ProceduresApiKit.AssertJson("{'BillingNote':'Paid at the visit'}",_kit.GetBody()["Procedure"]);
		}
		#endregion 30: the date of completion

		#region 31: what a new procedure's window needs the number for
		[TestMethod]
		public void ANewProcedure_IsStoredAsPlanned_WhenAReferralNeedsIt_AndCompletedByItsSave() {
			_kit.ServeCreate();
			_kit.ServeSave();
			B.Procedure procedure=MakeNew("3",B.ProcStat.C);
			procedure.Note="Typed so far";
			procedure.ProcFee=99;
			B.Procedure procedureStored=ProcedureSaves.StoreNew(procedure,new List<long> { 7 });
			JsonObject body=_kit.GetBody();
			JsonObject entry=body["Entries"]![0]!.AsObject();
			Assert.AreEqual("TP",(string?)entry["ProcStatus"]);
			Assert.IsFalse(entry.ContainsKey("ProcFee"));
			Assert.IsFalse(entry.ContainsKey("Note"),"It goes with the Save.");
			Assert.IsTrue((bool)body["IsDraft"]!,"The API knows it as one whose window is open.");
			ProceduresApiKit.AssertJson("[7]",body["TreatPlanNums"]);
			Assert.AreEqual(procedureStored.ProcNum,procedure.ProcNum);
			Assert.IsTrue(procedure.ProcNum>0);
			Assert.AreEqual(B.ProcStat.C,procedure.ProcStatus,"What the window has stays.");
			Assert.AreEqual("Typed so far",procedure.Note);
			Assert.AreEqual(99,procedure.ProcFee);
			Assert.AreEqual(12.5,procedure.DiscountPlanAmt,"The API's own column.");
			_kit.TakeRequests();
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureStored) { Note=procedure.Note,ProcNoteNumSeen=0 },null);
			ProceduresApiKit.AssertJson("{'ProcStatus':'C','ProcFee':99,'ProcDate':'2026-12-01'}",Sorted(_kit.GetBody()["Procedure"]!.AsObject()));
			CollectionAssert.AreEqual(new List<long> { procedure.ProcNum },_kit.ListProcNumsCompleted);
		}

		private static JsonObject Sorted(JsonObject jsonObject) {
			return new JsonObject(new[] { "ProcStatus","ProcFee","ProcDate" }.Concat(jsonObject.Select(x => x.Key)).Distinct().Where(jsonObject.ContainsKey)
				.Select(x => new KeyValuePair<string,JsonNode?>(x,jsonObject[x]?.DeepClone())));
		}

		[TestMethod]
		public void ANewProcedure_StoredFirst_IsTakenBackByCancel_AndNotAddedTwice() {
			_kit.ServeCreate();
			_kit.Api.Serve(ApiOperations.CancelNewProcedure,call => null);
			B.Procedure procedure=MakeNew("3");
			_kit.Api.CountAnswersToLose=3;//and of the retries
			Assert.Throws<ApiException>(() => ProcedureSaves.StoreNew(procedure,new List<long>()));
			_kit.Api.CountAnswersToLose=0;
			B.Procedure procedureStored=ProcedureSaves.StoreNew(procedure,new List<long>());
			Assert.AreEqual(1,_kit.Api.Documents.Keys.Count(x => x.StartsWith("/procedurelogs/",StringComparison.Ordinal)));
			_kit.TakeRequests();
			ProcedureSaves.CancelStored(procedureStored);
			_kit.AssertRequests("POST /procedurelogs/"+procedureStored.ProcNum+"/CancelNew");
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"referral_attached","Not allowed to delete a procedure with referrals attached.");
			Assert.Throws<ApiException>(() => ProcedureSaves.CancelStored(procedureStored),"As in the program: the user is told, and it stays.");
		}
		#endregion 31: what a new procedure's window needs the number for

		#region 32: one refused procedure of a click
		[TestMethod]
		public void AClick_OneProcedureIsRefused_TheOthersAreEntered_AndItIsNamed() {
			_kit.ServeCreate(call => {
				if(call.Body["Entries"]!.AsArray().Any(x => (string?)x!["ToothNum"]=="14")) {
					throw ProceduresApiKit.Refused(403,"permission_denied","Not authorized for: Create Completed Procedure");
				}
			});
			List<B.Procedure> listProcedures=new List<B.Procedure> { MakeNew("3"),MakeNew("14"),MakeNew("30") };
			ProceduresEntered proceduresEntered=ProcedureSaves.EnterClick(5,listProcedures,null,x => new List<List<int>> { new List<int> { 0,1 } },(x,procedure) => null);
			CollectionAssert.AreEqual(new[] { "3","30" },proceduresEntered.Entered.Select(x => x.ToothNum).ToArray());
			Assert.IsTrue(proceduresEntered.Entered.TrueForAll(x => x.ProcNum>0));
			Assert.IsFalse(proceduresEntered.IsGrouped,"The groups are made afterwards, of those entered.");
			Assert.AreEqual(1,proceduresEntered.Refused.Count);
			string text=ProcedureSaves.GetTextRefused(proceduresEntered.Refused);
			StringAssert.Contains(text,"Not entered: Z0001 #14");
			StringAssert.Contains(text,"Not authorized for: Create Completed Procedure");
			Assert.IsFalse(text.Contains("#30"));
			_kit.AssertNotLogged("Create Completed Procedure");
		}

		[TestMethod]
		public void AClick_ThatIsTaken_IsOneRequest_AndADeclinedCodeIsLeftForItsWindow() {
			_kit.ServeCreate(call => {
				JsonArray jsonArray=call.Body["Entries"]!.AsArray();
				for(int i=0;i<jsonArray.Count;i++) {
					if((string?)jsonArray[i]!["ToothNum"]=="14" && jsonArray[i]!["AutoCode"]==null) {
						throw ProceduresApiKit.Question("auto_code","Z0002 is the recommended procedure code.",("CodeNum",32),("Entry",i));
					}
				}
			});
			List<B.Procedure> listProcedures=new List<B.Procedure> { MakeNew("3"),MakeNew("14"),MakeNew("30") };
			ProceduresEntered proceduresEntered=ProcedureSaves.EnterClick(5,listProcedures,null,x => null,(x,procedure) => {
				Assert.AreEqual("14",procedure.ToothNum);
				return null;
			});
			CollectionAssert.AreEqual(new[] { "14" },proceduresEntered.Declined.Select(x => x.ToothNum).ToArray());
			CollectionAssert.AreEqual(new[] { "3","30" },proceduresEntered.Entered.Select(x => x.ToothNum).ToArray());
			_kit.AssertRequests("POST /procedurelogs/Batch","POST /procedurelogs/Batch");
		}

		[TestMethod]
		public void AClick_WithTheApiAway_EntersNothing_AndSaysSo() {
			_kit.ServeCreate(call => throw ProceduresApiKit.Refused(503,"unavailable","The server is starting."));
			Assert.Throws<ApiException>(() => ProcedureSaves.EnterClick(5,new List<B.Procedure> { MakeNew("3"),MakeNew("14") },null,x => null,(x,procedure) => null));
		}
		#endregion 32: one refused procedure of a click

		#region 33: a delete of several
		[TestMethod]
		public void DeleteOfSeveral_LeavesOutThoseSomebodyDeletedMeanwhile() {
			List<B.Procedure> listProcedures=new List<B.Procedure>();
			foreach(long procNum in new[] { 41L,42L,43L }) {
				listProcedures.Add(ProceduresApiKit.MakeProcedure(procNum));
				_kit.Store(listProcedures.Last());
			}
			_kit.ChangeElsewhere(42,"ProcStatus","D");
			_kit.Api.Documents.Remove(ProceduresApiKit.PathOf(43));
			_kit.Api.Serve(ApiOperations.DeleteProcedures,call => new JsonObject { ["Deleted"]=call.Body["ProcNums"]!.DeepClone(),["AptNumsDeleted"]=new JsonArray(),["Skipped"]=new JsonArray() });
			CollectionAssert.AreEqual(new List<long> { 41 },ProcedureSaves.DeleteMany(listProcedures,"Chart").Deleted);
			JsonObject body=_kit.GetBody();
			ProceduresApiKit.AssertJson("[41]",body["ProcNums"]);
			CollectionAssert.AreEqual(new[] { "41" },body["ETags"]!.AsObject().Select(x => x.Key).ToArray());
			_kit.TakeRequests();
			Assert.AreEqual(0,ProcedureSaves.DeleteMany(listProcedures.GetRange(1,2),"Chart").Deleted.Count,"Nothing is left to delete, and nothing is sent.");
			_kit.AssertRequests("GET /procedurelogs/42","GET /procedurelogs/43");
		}

		[TestMethod]
		public void DeleteOfSeveral_OneChangedMeanwhile_StillRefusesThemAll() {
			B.Procedure procedure=ProceduresApiKit.MakeProcedure(41);
			_kit.Store(procedure);
			_kit.ChangeElsewhere(41,"ProcStatus","C");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ProcedureSaves.DeleteMany(new List<B.Procedure> { procedure },"Chart"));
		}
		#endregion 33: a delete of several
	}
}

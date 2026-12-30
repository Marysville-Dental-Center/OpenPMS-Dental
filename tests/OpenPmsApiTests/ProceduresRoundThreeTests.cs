// MA-ROUTE-PROC and MA-ROUTE-APPT, round three (docs/port-notes, "Parity"): what the specification a71cb52 closes of the differences between procedures and appointments
// saved through the OpenPMS API and the program: against the stand-in. Synthetic data only.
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
	public class ProceduresRoundThreeTests {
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

		private static void AssertJson(string expected,JsonNode? jsonNode) {
			ProceduresApiKit.AssertJson(expected,jsonNode);
		}

		private static ProcedureSave MakeCharge(string billingNote) {
			B.Procedure procedure=ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => {
				x.ProcStatus=B.ProcStat.C;
				x.BillingNote=billingNote;
			});
			return new ProcedureSave(procedure,procedure.Copy()) { IsQuickAdd=true };
		}

		#region 16: a quick charge of several codes
		[TestMethod]
		public void QuickCharge_OfSeveralCodes_IsOneSave_AndAnAnswerGoesToItsProcedure() {
			_kit.ServeCreate(call => {
				if(call.Body["EditedEntries"]![1]!["Answers"]?["provider_fee"]==null) {
					throw ProceduresApiKit.Question("provider_fee","Change the fee?",("Entry",1));
				}
			});
			List<ProcedureSave> listProcedureSaves=new List<ProcedureSave> { MakeCharge("A"),MakeCharge("B") };
			ProceduresEntered proceduresEntered=ProcedureSaves.CreateQuickCharges(listProcedureSaves,(apiQuestion,procedure) => {
				Assert.AreEqual("B",procedure.BillingNote);
				return "No";//goes on, with the fee as it is
			});
			Assert.AreEqual(2,proceduresEntered.Entered.Count);
			Assert.IsTrue(listProcedureSaves.TrueForAll(x => x.Procedure.ProcNum>0));
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("QuickCharge",(string?)body["Source"]);
			CollectionAssert.AreEqual(new[] { "A","B" },body["Entries"]!.AsArray().Select(x => (string?)x!["BillingNote"]).ToArray());
			AssertJson("[{'IsQuickAdd':true},{'Answers':{'provider_fee':'No'},'IsQuickAdd':true}]",new JsonArray(body["EditedEntries"]!.AsArray()
				.Select(x => (JsonNode?)new JsonObject(new[] { "Answers","IsQuickAdd" }.Where(x!.AsObject().ContainsKey).Select(y => new KeyValuePair<string,JsonNode?>(y,x[y]!.DeepClone())))).ToArray()));
			Assert.IsFalse(body.ContainsKey("Edited"));
			CollectionAssert.AreEqual(proceduresEntered.Entered.Select(x => x.ProcNum).ToList(),_kit.ListProcNumsCompleted);
			_kit.AssertRequests("POST /procedurelogs/Batch","POST /procedurelogs/Batch");
		}

		[TestMethod]
		public void QuickCharge_OneIsRefused_TheOthersAreEnteredTogether_AndOneTheUserStopsIsLeftOut() {
			foreach(int status in new[] { 403,409 }) {//a permission's refusal is read by itself
				_kit.ServeCreate(call => {
					int entry=IndexOf(call.Body,"B");
					if(entry>=0) {
						throw ProceduresApiKit.Refused(status,"refused_here","Not authorized for: Edit Completed Procedure",entry);
					}
				});
				ProceduresEntered proceduresEnteredOthers=ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeCharge("A"),MakeCharge("B"),MakeCharge("C") },(x,procedure) => null);
				CollectionAssert.AreEqual(new[] { "A","C" },proceduresEnteredOthers.Entered.Select(x => x.BillingNote).ToArray());
				CollectionAssert.AreEqual(new[] { "B" },proceduresEnteredOthers.Refused.Select(x => x.procedure.BillingNote).ToArray());
				StringAssert.Contains(ProcedureSaves.GetTextRefused(proceduresEnteredOthers.Refused),"Not entered: Z0001 #3");
				Assert.AreEqual(2,_kit.GetBody()["Entries"]!.AsArray().Count,"In one request, so that the click has one line in the Audit Trail.");
				_kit.AssertRequests("POST /procedurelogs/Batch","POST /procedurelogs/Batch");
			}
			_kit.ServeCreate(call => {
				int entry=IndexOf(call.Body,"B");
				if(entry>=0) {
					throw ProceduresApiKit.Question("drug_quantity","Drug quantity and unit are not entered.  Continue anyway?",("Entry",entry));
				}
			});
			ProceduresEntered proceduresEntered=ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeCharge("A"),MakeCharge("B"),MakeCharge("C") },(x,procedure) => "No");
			CollectionAssert.AreEqual(new[] { "A","C" },proceduresEntered.Entered.Select(x => x.BillingNote).ToArray());
			CollectionAssert.AreEqual(new[] { "B" },proceduresEntered.Declined.Select(x => x.BillingNote).ToArray());
			_kit.AssertRequests("POST /procedurelogs/Batch","POST /procedurelogs/Batch");
			ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeCharge("A") },(x,procedure) => null);
			Assert.IsTrue(_kit.GetBody().ContainsKey("Edited"),"One alone is sent as before.");
		}

		///<summary>What is left out the API takes from the code, and the program's quick charge doesn't: so both are sent, the 0 and the empty text too, for one and for several.</summary>
		[TestMethod]
		public void QuickCharge_SendsBaseUnitsAndRevenueCode_AsTheWindowHasThem() {
			_kit.ServeCreate();
			ProcedureSave MakeWith(string billingNote,int baseUnits,string revCode) {
				ProcedureSave procedureSave=MakeCharge(billingNote);
				procedureSave.Procedure.BaseUnits=baseUnits;
				procedureSave.Procedure.RevCode=revCode;
				return procedureSave;
			}
			string GetSent() => string.Join(" | ",_kit.GetBody()["Entries"]!.AsArray().Select(x => x!["BaseUnits"]?.ToJsonString()+" "+x["RevCode"]?.ToJsonString()));
			ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeWith("A",0,""),MakeWith("B",2,"0512") },(x,procedure) => null);
			Assert.AreEqual("0 \"\" | 2 \"0512\"",GetSent());
			ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeWith("A",0,"") },(x,procedure) => null);
			Assert.AreEqual("0 \"\"",GetSent());
		}

		private static int IndexOf(JsonObject body,string billingNote) {
			return body["Entries"]!.AsArray().Select((x,i) => (string?)x!["BillingNote"]==billingNote ? i : -1).Max();
		}

		///<summary>What is refused of the whole request is not tried again for each: nothing is entered, and each is named once with the one reason.</summary>
		[TestMethod]
		public void QuickCharge_RefusedAsAWhole_OrAllButOne() {
			_kit.ServeCreate(call => throw ProceduresApiKit.Refused(403,"permission_denied","Not authorized for: Account Procs Quick Add"));
			ProceduresEntered proceduresEntered=ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeCharge("A"),MakeCharge("B") },(x,procedure) => null);
			Assert.AreEqual("0 2",proceduresEntered.Entered.Count+" "+proceduresEntered.Refused.Count);
			_kit.AssertRequests("POST /procedurelogs/Batch");
			_kit.ServeCreate(call => {
				if(IndexOf(call.Body,"A")>=0) {
					throw ProceduresApiKit.Refused(409,"future_date","Completed procedures cannot be set for future dates.",0);
				}
			});
			proceduresEntered=ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeCharge("A"),MakeCharge("B") },(x,procedure) => null);
			Assert.AreEqual("B A",proceduresEntered.Entered.Single().BillingNote+" "+proceduresEntered.Refused.Single().procedure.BillingNote);
			Assert.AreEqual("QuickCharge",(string?)_kit.GetBody()["Source"]);
		}
		#endregion 16: a quick charge of several codes

		#region 17: the teeth selected
		[TestMethod]
		public void ACompletedEntryOfTheChart_NamesTheTeethSelected() {
			_kit.ServeCreate();
			B.Procedure procedure=ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => x.ProcStatus=B.ProcStat.C);
			ProcedureSaves.EnterClick(5,new List<B.Procedure> { procedure },null,x => null,(x,y) => null,new List<string> { "3","4" });
			AssertJson("['3','4']",_kit.GetBody()["TeethSelected"]);
			ProcedureSaves.EnterClick(5,new List<B.Procedure> { ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED) },null,x => null,(x,y) => null,new List<string> { "3" });
			Assert.IsFalse(_kit.GetBody().ContainsKey("TeethSelected"),"Of a planned one nothing names them.");
		}
		#endregion 17: the teeth selected

		#region 20 and 21: notes
		[TestMethod]
		public void ASignatureOfThisComputer_IsPutOnTheRowOfTheSave_WithTheLock() {
			_kit.Api.Documents["/procedurelogs/41/SignatureKey"]=new JsonObject { ["ProcNoteNum"]=71,["KeyText"]="key" };
			_kit.Api.Serve(ApiOperations.SignProcedureNotes,call => new JsonObject { ["Signed"]=new JsonArray(),["Skipped"]=new JsonArray() });
			Assert.IsTrue(ProcedureNotesApi.SignAsStored(new List<long> { 41 },x => ("sealed "+x,true),isSameSave:true,isLocked:true)[0].IsSigned);
			AssertJson("{'IsLocked':true,'IsSameSave':true,'ProcNums':[41],'Signatures':[{'ProcNoteNum':71,'ProcNum':41,'SigIsTopaz':true,'Signature':'sealed key'}]}",_kit.GetBody());
			ProcedureNotesApi.SignAsStored(new List<long> { 41 },x => ("sealed",false));
			Assert.IsFalse(_kit.GetBody().ContainsKey("IsSameSave"),"Signed later, it is a new row.");
		}

		[TestMethod]
		public void ANewGroupNote_SaysWhichProceduresItsWindowOpenedWith() {
			_kit.Api.Serve(ApiOperations.CreateProcedureGroupNote,call => new JsonObject { ["ProcNum"]=51,["PatNum"]=5,["ProcNums"]=call.Body["ProcNums"]!.DeepClone(),["Note"]="Seen",
				["IsSigned"]=false });
			B.Procedure procedureGroup=ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => x.Note="Seen");
			GroupNotesApi.Create(procedureGroup,new List<long> { 41 },new List<long>(),false,null,listProcNumsAtOpen:new List<long> { 41,42 });
			AssertJson("[41]",_kit.GetBody()["ProcNums"]);
			AssertJson("[41,42]",_kit.GetBody()["ProcNumsAtOpen"]);
		}
		#endregion 20 and 21: notes

		#region 27: Insurance History
		private static B.InsHistAction MakeAction(B.InsHistActionType insHistActionType,B.InsHistCategory insHistCategory,DateTime dateNew,B.Procedure? procedure=null) {
			return new B.InsHistAction { ActionType=insHistActionType,InsHistCategory=insHistCategory,DateNew=dateNew,Procedure=procedure };
		}

		[TestMethod]
		public void InsuranceHistory_IsOneSave_AndSaysWhatItLeft() {
			_kit.Api.Serve(ApiOperations.SaveProcedureInsuranceHistory,call => new JsonObject { ["ProcNumsCreated"]=new JsonArray(61),["ProcNumsUpdated"]=new JsonArray(),
				["ProcNumsDeleted"]=new JsonArray(),["Warnings"]=new JsonArray("Exams: could not remove 1/5/2026.") });
			B.InsHistCategory categoryExam=new B.InsHistCategory { CodeGroupNum=7,Description="Exams" };
			B.InsHistCategory categoryPerio=new B.InsHistCategory { CodeGroupNum=8,Quadrant="UL",Description="Perio, UL" };
			B.Procedure MakeHistory(long procNum,B.ProcStat procStat) {
				return ProceduresApiKit.MakeProcedure(procNum,x => x.ProcStatus=procStat);
			}
			List<string> listMessages=B.InsHistDates.ApplyActions(new B.Patient { PatNum=5 },new B.InsSub { InsSubNum=6,PlanNum=9 },new List<B.InsHistAction> {
				MakeAction(B.InsHistActionType.Insert,categoryPerio,new DateTime(2026,3,2)),
				MakeAction(B.InsHistActionType.ChangeDate,categoryExam,new DateTime(2026,2,1),MakeHistory(42,B.ProcStat.EO)),
				MakeAction(B.InsHistActionType.Remove,categoryExam,DateTime.MinValue,MakeHistory(43,B.ProcStat.EO)),
				MakeAction(B.InsHistActionType.ChangeDate,categoryExam,new DateTime(2026,2,1),MakeHistory(44,B.ProcStat.C)),//never changed here
			},new List<B.ClaimProc>());
			AssertJson("{'PatNum':5,'InsSubNum':6,'Items':[{'CodeGroupNum':8,'Quadrant':'UL','ProcDate':'2026-03-02'},{'CodeGroupNum':7,'ProcNum':42,'ProcDate':'2026-02-01'},"
				+"{'CodeGroupNum':7,'ProcNum':43,'ProcDate':null}],'Answers':{'dates_removed':'Yes'}}",_kit.GetBody());
			CollectionAssert.AreEqual(new List<string> { "Exams: could not remove 1/5/2026." },listMessages);
			_kit.AssertRequests("POST /procedurelogs/InsuranceHistory/Save");
		}

		[TestMethod]
		public void AnEligibilityAnswersDate_IsSavedOrItsReasonIsReported() {
			_kit.Api.Serve(ApiOperations.SaveProcedureInsuranceHistory,call => new JsonObject { ["ProcNumsCreated"]=new JsonArray(),
				["ProcNumsUpdated"]=(call.Body["Items"]![0]!["ProcNum"]==null ? new JsonArray() : new JsonArray(42)),["ProcNumsDeleted"]=new JsonArray(),["Warnings"]=new JsonArray("Exams: not saved.") });
			B.InsHistCategory insHistCategory=new B.InsHistCategory { CodeGroupNum=7,HistProcCode="Z0001",ProcCodes="Z0001" };
			B.Procedure procedure=ProceduresApiKit.MakeProcedure(42,x => x.ProcStatus=B.ProcStat.EO);
			Assert.AreEqual(B.InsHistSaveResult.Updated,B.InsHistCategories.InsertOrUpdateProcedure(new B.Patient { PatNum=5 },insHistCategory,new DateTime(2026,2,1),9,6,procedure,
				new List<B.ClaimProc>()));
			Assert.AreEqual(new DateTime(2026,2,1),procedure.ProcDate);
			Assert.IsFalse(_kit.GetBody().ContainsKey("EtransNum"),"A date a person entered.");
			//With the stored answer's own number the API reads the date there, and moves the procedure whichever coverage it is history of.
			B.InsHistCategories.InsertOrUpdateProcedure(new B.Patient { PatNum=5 },insHistCategory,new DateTime(2026,3,1),9,6,procedure,new List<B.ClaimProc>(),etransNum271:77);
			AssertJson("{'PatNum':5,'InsSubNum':6,'Items':[{'CodeGroupNum':7,'ProcNum':42,'ProcDate':'2026-03-01'}],'EtransNum':77}",_kit.GetBody());
			foreach((string folder,string file) in new[] { ("OpenPmsDental/Forms","FormInsPlan.cs"),("OpenPmsDentalBusiness/Data Interface","InsVerifies.cs") }) {
				string source=ApiAreaTests.ReadSource(folder,file);
				int index=source.IndexOf("EB271.SetInsuranceHistoryDates(",StringComparison.Ordinal);
				StringAssert.Contains(source.Substring(index,source.IndexOf(';',index)-index),".AckEtransNum",file+": the answer's number, not the request's.");
			}
			Assert.AreEqual("Exams: not saved.",Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => InsuranceHistoryApi.SaveOne(5,6,insHistCategory,0,new DateTime(2026,2,1))).Message);
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(403,"permission_denied","Not authorized for: Insurance Plan Edit");
			Assert.ThrowsExactly<B.ClaimsAreaFailedException>(() => InsuranceHistoryApi.SaveOne(5,6,insHistCategory,0,new DateTime(2026,2,1)));
		}
		#endregion 27: Insurance History

		#region Procedure Code Tools
		[TestMethod]
		public void ARunOfSeveralTools_IsEnteredByItsFirstOne() {
			_kit.Api.Serve(ApiOperations.ResetCodeGroups,call => new JsonObject { ["CountBenefitsRepointed"]=0,["CountCreated"]=20,["CountDeleted"]=0,["CountKeptRetired"]=0,["CountProcCodesKept"]=0 });
			_kit.Api.Serve(ApiOperations.ClearTCodes,call => new JsonObject { ["CountDeleted"]=1,["CountMoved"]=2 });
			_kit.Api.Serve(ApiOperations.ApplyProcedureCodeImport,call => new JsonObject { ["CountAdded"]=0,["CountUpdated"]=0,["CountDescriptionsUpdated"]=0,["CountAbbrsFilled"]=0,
				["CountMovedToObsolete"]=0,["CountSkipped"]=0,["CategoriesCreated"]=new JsonArray() });
			B.CodeGroupResets.Reset(B.EnumDentalCodeSystem.CDT,doKeepUnmatched:true,isRunEntered:true);
			AssertJson("{'CodeSystem':'CDT','KeepUnmatched':true,'IsRunEntered':true}",_kit.GetBody());
			B.ProcCodeImports.Apply(new B.ProcCodeImportPlan(),isRunEntered:true);
			Assert.IsTrue((bool)_kit.GetBody()["IsRunEntered"]!);
			B.ProcedureCodes.TcodesClear(isRunEntered:true);
			AssertJson("{'IsRunEntered':true}",_kit.GetBody());
			B.ProcedureCodes.TcodesClear();
			AssertJson("{}",_kit.GetBody());
		}
		#endregion Procedure Code Tools

		[TestMethod]
		public void CanadasProsthesisQuestion_IsAnsweredWithTheSave() {
			ProcedurePrompts procedurePrompts=new ProcedurePrompts("FormProcEdit");
			Assert.IsTrue(procedurePrompts.Keep(x => true)("At least one type code should be checked for prosthesis.  Continue anyway?"));
			Assert.AreEqual("Yes",procedurePrompts.Answers["prosthesis_type"]);
		}
	}

	[TestClass]
	public class AppointmentsRoundThreeTests {
		private AppointmentsApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AppointmentsApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		[TestMethod]
		public void OneThatWasThere_WhoseStartIsTaken_KeepsItsPlace_AndTheUserIsTold() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => answer["PlacementReason"]="StartTaken");
			AppointmentPlacedResult appointmentPlacedResult=AppointmentEdits.Save(new AppointmentEditSave(appointment,appointmentOld) { IsPlaceFitted=true },null);
			Assert.AreEqual(AppointmentL.TEXT_START_TAKEN,AppointmentL.GetPlacementText(appointmentPlacedResult));
			appointment.AptStatus=B.ApptStatus.Complete;
			Assert.AreEqual("",AppointmentL.GetPlacementText(appointmentPlacedResult),"The schedule says it of a scheduled one.");
		}

		[TestMethod]
		public void AtADoubleClickedPlace_AnUnscheduledOneIsFitted_OrGoesBackToTheList() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open(61,x => {
				x.AptStatus=B.ApptStatus.UnschedList;
				x.Op=0;
			});
			_kit.ServePlaced(ApiOperations.MoveAppointment,(call,stored,answer) => {
				stored["AptStatus"]="UnschedList";
				answer["Placement"]="Unscheduled";
				answer["PlacementReason"]="Blockout";
			});
			appointment.AptDateTime=new DateTime(2026,12,28,11,0,0);
			appointment.Op=4;
			AppointmentPlacedResult appointmentPlacedResult=AppointmentSaves.Place(appointment,appointmentOld,null);
			ProceduresApiKit.AssertJson("{'AptDateTime':'2026-12-28T11:00:00','Op':4,'DateTimeAskedToArrive':null,'FitPlace':true}",AppointmentsApiKit.WithoutZones(_kit.GetBody()));
			_kit.AssertRequests("GET /appointments/61","POST /appointments/61/Move");
			StringAssert.StartsWith(AppointmentL.GetPlacementText(appointmentPlacedResult),"Appointment type cannot be scheduled on this blockout.");
			Assert.AreEqual(B.ApptStatus.UnschedList,appointment.AptStatus);
		}

		///<summary>With procedures on another appointment it is not entered as made until its window is saved, so the window's Cancel takes it back.</summary>
		[TestMethod]
		public void APlannedOneDropped_WithProceduresElsewhere_IsTakenBackByItsWindowsCancel() {
			(B.Appointment appointment,B.Appointment appointmentPlanned)=_kit.Open(61,x => x.AptStatus=B.ApptStatus.Planned);
			_kit.ServePlaced(ApiOperations.SchedulePlannedAppointment,(call,stored,answer) => {
				stored["AptNum"]=62L;
				stored["AptStatus"]="Scheduled";
				answer["ProcNumsElsewhere"]=AppointmentsApiKit.Nums(43);
			},hasETag:false);
			_kit.Api.Serve(ApiOperations.CancelNewAppointment,call => null);
			Assert.AreEqual(1,AppointmentSaves.SchedulePlanned(appointment,appointmentPlanned,null,new object()).ProcNumsElsewhere.Count);
			_kit.TakeRequests();
			AppointmentEdits.CancelNew(appointment.AptNum);
			_kit.AssertRequests("POST /appointments/62/CancelNew");
		}

		///<summary>The API asks no permission for what an automation does to the appointment its user just made: it is told which one it is.</summary>
		[TestMethod]
		public void AnAutomation_NamesItself_APersonDoesNot() {
			(B.Appointment appointment,B.Appointment _)=_kit.Open();
			_kit.Api.Serve(ApiOperations.SetAppointmentsPriority,call => new JsonObject { ["AptNums"]=call.Body["AptNums"]!.DeepClone() });
			B.Appointments.SetPriority(appointment,B.ApptPriority.ASAP,AppointmentPriorityPlace.Automation,automationNum:15);
			ProceduresApiKit.AssertJson("{'AptNums':["+appointment.AptNum+"],'Priority':'ASAP','Source':'Automation','AutomationNum':15}",_kit.GetBody());
			B.Appointments.SetPriority(appointment,B.ApptPriority.ASAP);
			Assert.IsFalse(_kit.GetBody().ContainsKey("AutomationNum"));
			_kit.Api.Serve(ApiOperations.SetAppointmentType,call => {
				JsonObject jsonObject=(JsonObject)_kit.Api.Documents["/appointments/"+appointment.AptNum].DeepClone();
				jsonObject["AppointmentTypeNum"]=call.Body["AppointmentTypeNum"]!.DeepClone();
				return jsonObject;
			});
			AppointmentSaves.SetType(appointment,9,16);
			ProceduresApiKit.AssertJson("{'AppointmentTypeNum':9,'AutomationNum':16}",_kit.GetBody());
			Assert.AreEqual(9,appointment.AppointmentTypeNum);
		}

		[TestMethod]
		public void AWebSchedAsapBlockout_IsDeletedAsAnyOther() {
			B.Schedule schedule=new B.Schedule { ScheduleNum=25,SchedType=B.ScheduleType.WebSchedASAP,SchedDate=new DateTime(2026,12,28),StartTime=new TimeSpan(9,0,0),StopTime=new TimeSpan(10,0,0),Note="",
				Ops=new List<long> { 2 } };
			_kit.Api.Documents["/schedules/25/Block"]=new JsonObject { ["ScheduleNum"]=25,["SchedType"]="WebSchedASAP",["SchedDate"]="2026-12-28",["StartTime"]="09:00:00",["StopTime"]="10:00:00",
				["BlockoutType"]=null,["Note"]="",["Status"]="Open",["ClinicNum"]=null,["ProvNum"]=null,["EmployeeNum"]=null,["DateTStamp"]="2026-12-20T08:00:00-08:00",
				["OperatoryNums"]=AppointmentsApiKit.Nums(2) };
			_kit.Api.Serve(ApiOperations.DeleteBlockout,call => null,call => "/schedules/25/Block");
			B.Schedules.DeleteBlockout(schedule,B.BlockoutAction.Delete);
			ProceduresApiKit.AssertJson("{'Source':'Delete'}",_kit.GetBody());
			_kit.AssertRequests("GET /schedules/25/Block","POST /schedules/25/DeleteBlockout");
		}
	}
}

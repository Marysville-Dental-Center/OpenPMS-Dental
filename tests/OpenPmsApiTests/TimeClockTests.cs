// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, sections 4 and 11): the time clock through the OpenPMS API, and punches while it does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TimeClock;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TimeClockTests {
		private AreaKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.TimeClock);
			B.TimeCardRules.FillCacheFromTable(B.Crud.TimeCardRuleCrud.ListToTable(new List<B.TimeCardRule> {
				new B.TimeCardRule { TimeCardRuleNum=1,EmployeeNum=0,MinClockInTime=new TimeSpan(7,45,0) } }));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.TimeCardRules.FillCacheFromTable(B.Crud.TimeCardRuleCrud.ListToTable(new List<B.TimeCardRule>()));
			_kit.Dispose();
		}

		#region Punches
		private void ServePunch(bool hasPayPeriod=true,bool isGivenUp=false) {
			_kit.Api.Serve(ApiOperations.PunchClockEvent,call => new JsonObject { ["ClockEvents"]=isGivenUp ? new JsonArray()
				: new JsonArray(new JsonObject { ["ClockEventNum"]=41 }),["ClockStatus"]="Working",["DateTime"]="2026-03-04T08:02:03-08:00",
				["HasPayPeriod"]=hasPayPeriod,["IsGivenUp"]=isGivenUp });
		}

		private PunchResult Make(PunchKind punchKind,long employeeNum=5) {
			return Punches.ForThisComputer().Make(employeeNum,punchKind,isWorkingHome:false,clinicNum:2);
		}

		private void Refuse(int status,string code) {
			_kit.Api.Serve(ApiOperations.PunchClockEvent,call => throw new FakeSetupListsApi.Refusal(status,code,"Refused: "+code));
		}

		[TestMethod]
		public void APunch_IsOneCall_AtTheServersTime_AndNothingWaits() {
			ServePunch(hasPayPeriod:false);
			PunchResult punchResult=Make(PunchKind.In);
			Assert.IsFalse(punchResult.IsWaiting || punchResult.HasPayPeriod);
			Assert.AreEqual(new DateTime(2026,3,4,8,2,3),punchResult.DateTimeMade);
			JsonObject body=_kit.GetBody();
			CollectionAssert.AreEquivalent(new[] { "PunchKey","EmployeeNum","Punch","IsWorkingHome","ClinicNum" },body.Select(x => x.Key).ToList(),"The server's clock counts.");
			StringAssert.Matches((string)body["PunchKey"]!,new System.Text.RegularExpressions.Regex("^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$"),"A UUID with its hyphens: the API refuses any other.");
			Make(PunchKind.Lunch);
			CollectionAssert.AreEquivalent(new[] { "PunchKey","EmployeeNum","Punch" },_kit.GetBody().Select(x => x.Key).ToList());
			Assert.AreEqual("Lunch",(string)_kit.GetBody()["Punch"]!);
			CollectionAssert.AreEqual(new[] { "POST /clockevents/Punch","POST /clockevents/Punch" },_kit.TakeRequests());
			Assert.AreEqual(0,Punches.ForThisComputer().GetWaiting().Count);
		}

		[TestMethod]
		public void ARefusedPunch_IsInTheProgramsWords_AndIsNotKept() {
			foreach((int status,string code,string text) in new[] { (422,"too_early","Error. Cannot clock in until: 7:45"),(409,"already_clocked_in","Error.  Already clocked in."),
				(409,"never_clocked_in","Error.  New employee never clocked in."),(409,"on_break","Error.  Already clocked out for break."),
				(409,"already_clocked_out","Error.  Already clocked out.") })
			{
				Refuse(status,code);
				Assert.AreEqual(text,Assert.ThrowsExactly<ODException>(() => Make(PunchKind.In)).Message);
			}
			Assert.AreEqual(0,Punches.ForThisComputer().GetWaiting().Count);
		}

		///<summary>4.2: never refused for the lack of a connection; recorded once, at its own time, each employee's oldest first.</summary>
		[TestMethod]
		public void WithoutAnAnswer_PunchesWait_AndAreSentWithTheirTimes_OldestFirst() {
			Refuse(503,"unavailable");
			Assert.IsTrue(Make(PunchKind.In).IsWaiting);
			_kit.DateTimeNow=new DateTime(2026,3,4,12,0,0);
			Assert.IsTrue(Make(PunchKind.Lunch).IsWaiting);
			List<Punch> listPunches=Punches.ForThisComputer().GetWaiting(5);
			CollectionAssert.AreEqual(new[] { PunchKind.In,PunchKind.Lunch },listPunches.Select(x => x.Kind).ToList());
			Assert.AreEqual(0,Punches.ForThisComputer().SendWaiting());
			ServePunch();
			_kit.Server.ClearRequests();
			Assert.AreEqual(2,Punches.ForThisComputer().SendWaiting());
			List<JsonObject> listBodies=_kit.Server.GetRequests().Select(x => JsonNode.Parse(x.Body)!.AsObject()).ToList();
			CollectionAssert.AreEqual(listPunches.Select(x => Guid.Parse(x.PunchKey)).ToList(),listBodies.Select(x => Guid.Parse((string)x["PunchKey"]!)).ToList());
			Assert.IsTrue(listBodies.All(x => (bool)x["IsLate"]! && (long)x["PressedByUserNum"]==AreaKit.UserNumMe));
			StringAssert.StartsWith((string)listBodies[0]["DateTime"]!,"2026-03-04T08:02:00");
			StringAssert.StartsWith((string)listBodies[1]["DateTime"]!,"2026-03-04T12:00:00");
			Assert.AreEqual(0,Punches.ForThisComputer().GetWaiting().Count);
			Assert.AreEqual(0,Punches.ForThisComputer().SendWaiting());
		}

		///<summary>In the morning, with the server still away: the first punch tries to open a session, and for a while the next ones only hear that it timed out.</summary>
		[TestMethod]
		public void WhileTheSessionHasTimedOut_PunchesWait_AndNoneIsTakenForRefused() {
			Func<ApiArea,bool>? funcIsRouted=ApiRouting.FuncIsRoutedOverride;
			ApiException MakeEnded(string message) => new ApiException("createAuthSession",401,"synthetic","",message);
			ApiRouting.FuncIsRoutedOverride=x => throw MakeEnded(ApiSession.MessageTimedOut);
			Assert.IsTrue(Make(PunchKind.In).IsWaiting);
			ApiRouting.FuncIsRoutedOverride=x => throw MakeEnded(ApiSession.MessageEnded);
			Assert.ThrowsExactly<ODException>(() => Make(PunchKind.In,employeeNum:6),"Only a new sign-in helps, so they are told.");
			foreach(string message in new[] { ApiSession.MessageTimedOut,ApiSession.MessageEnded }) {
				ApiRouting.FuncIsRoutedOverride=x => throw MakeEnded(message);
				Assert.AreEqual(0,Punches.ForThisComputer().SendWaiting());
				Assert.IsNull(Punches.ForThisComputer().GetWaiting().Single().DateTimeRefused,"The API said nothing of the punch.");
			}
			ApiRouting.FuncIsRoutedOverride=funcIsRouted;
			ServePunch();
			Assert.AreEqual(1,Punches.ForThisComputer().SendWaiting());
		}

		///<summary>What waits is only numbers and times; the file cannot be read without this Windows user.</summary>
		[TestMethod]
		public void AFileOfAnotherPractice_OrOneThatCannotBeRead_IsLeftAlone() {
			Refuse(503,"unavailable");
			Make(PunchKind.In);
			Punches punchesOther=new Punches(_kit.FolderPunches,"another/practice",TimeProvider.System,() => _kit.DateTimeNow);
			Assert.AreEqual(0,punchesOther.GetWaiting().Count);
			File.WriteAllText(Path.Combine(_kit.FolderPunches,"0123456789abcdef0123456789abcdef.punch"),"not a punch");
			Assert.AreEqual(1,Punches.ForThisComputer().GetWaiting().Count);
			Assert.AreEqual(2,Directory.GetFiles(_kit.FolderPunches).Length);
		}

		///<summary>In at one computer, out at the other: the out may arrive first. After 15 minutes the API tells those who can correct the time card.</summary>
		[TestMethod]
		public void AWaitingPunchThatIsRefused_StaysInOrder_AndIsGivenUpAfterAWhile() {
			ManualTimeProvider timeProvider=new ManualTimeProvider();
			Punches punches=new Punches(_kit.FolderPunches,"p",timeProvider,() => _kit.DateTimeNow);
			Refuse(503,"unavailable");
			punches.Make(5,PunchKind.Home,false,2);
			_kit.DateTimeNow=_kit.DateTimeNow.AddMinutes(1);
			punches.Make(5,PunchKind.In,false,2);
			Refuse(409,"already_clocked_out");
			_kit.Server.ClearRequests();
			Assert.AreEqual(0,punches.SendWaiting());
			Assert.AreEqual(1,_kit.TakeRequests().Count,"The later one stays behind it.");
			timeProvider.Advance(TimeSpan.FromMinutes(14));
			Assert.AreEqual(0,punches.SendWaiting());
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			timeProvider.Advance(TimeSpan.FromMinutes(2));
			_kit.Api.Serve(ApiOperations.PunchClockEvent,call => {
				if((string?)call.Body["Punch"]=="Home" && call.Body["GiveUp"]==null) {
					throw new FakeSetupListsApi.Refusal(409,"already_clocked_out","Refused");
				}
				bool isGivenUp=call.Body["GiveUp"]!=null;
				return new JsonObject { ["ClockEvents"]=isGivenUp ? new JsonArray() : new JsonArray(new JsonObject { ["ClockEventNum"]=41 }),["ClockStatus"]="Home",
					["DateTime"]="2026-03-04T08:02:00-08:00",["HasPayPeriod"]=true,["IsGivenUp"]=isGivenUp };
			});
			Assert.AreEqual(2,punches.SendWaiting());
			Assert.AreEqual(3,_kit.TakeRequests().Count,"Refused, given up, and the next one.");
			Assert.AreEqual(0,punches.GetWaiting().Count);
		}

		///<summary>Only its rows, or IsGivenUp, say that a punch is done with: at the button, late, and when it is given up (the alert could not be stored).</summary>
		[TestMethod]
		public void AnAnswerWithNeitherRowsNorTheAlert_KeepsThePunch() {
			ManualTimeProvider timeProvider=new ManualTimeProvider();
			Punches punches=new Punches(_kit.FolderPunches,"p",timeProvider,() => _kit.DateTimeNow);
			void ServeNothing() {
				_kit.Api.Serve(ApiOperations.PunchClockEvent,call => new JsonObject { ["ClockEvents"]=new JsonArray(),["ClockStatus"]="Home",["DateTime"]="2026-03-04T08:02:00-08:00",
					["HasPayPeriod"]=true,["IsGivenUp"]=false });
			}
			ServeNothing();
			Assert.IsTrue(punches.Make(5,PunchKind.In,false,2).IsWaiting);
			_kit.DateTimeNow=_kit.DateTimeNow.AddMinutes(1);
			punches.Make(5,PunchKind.Lunch,false,2);
			_kit.Server.ClearRequests();
			Assert.AreEqual(0,punches.SendWaiting());
			Assert.AreEqual(1,_kit.TakeRequests().Count,"The later one stays behind it.");
			Refuse(409,"already_clocked_in");
			punches.SendWaiting();
			timeProvider.Advance(TimeSpan.FromMinutes(16));
			ServeRefusedUntilGivenUp();
			Assert.AreEqual(0,punches.SendWaiting());
			Assert.AreEqual(2,punches.GetWaiting().Count);
			ServePunch();
			Assert.AreEqual(2,punches.SendWaiting());
			Assert.AreEqual(0,punches.GetWaiting().Count);
			void ServeRefusedUntilGivenUp() {
				_kit.Api.Serve(ApiOperations.PunchClockEvent,call => call.Body["GiveUp"]==null ? throw new FakeSetupListsApi.Refusal(409,"already_clocked_in","Refused")
					: new JsonObject { ["ClockEvents"]=new JsonArray(),["ClockStatus"]="Home",["DateTime"]="2026-03-04T08:02:00-08:00",["HasPayPeriod"]=true,["IsGivenUp"]=false });
			}
		}

		[TestMethod]
		public void TheButton_AsksOnlyForAPunchThatDoesNotFit() {
			Assert.IsTrue(PunchL.IsFitting(PunchKind.In,PunchKind.Lunch) && PunchL.IsFitting(PunchKind.Break,PunchKind.In));
			Assert.IsFalse(PunchL.IsFitting(PunchKind.In,PunchKind.In) || PunchL.IsFitting(PunchKind.Home,PunchKind.Lunch));
			Assert.AreEqual(PunchKind.Break,PunchL.ToKind(B.TimeClockStatus.Break));
			Assert.AreEqual("Working",PunchL.GetStatus(PunchKind.In));
		}
		#endregion Punches

		#region Corrections
		private static B.ClockEvent MakeClockEvent() {
			return new B.ClockEvent { ClockEventNum=41,EmployeeNum=5,ClinicNum=2,TimeEntered1=new DateTime(2026,3,4,8,0,0),TimeDisplayed1=new DateTime(2026,3,4,8,0,0),
				ClockStatus=B.TimeClockStatus.Home,Note="",OTimeHours=TimeSpan.FromHours(-1),Rate2Hours=TimeSpan.FromHours(-1),Rate3Hours=TimeSpan.FromHours(-1),OTimeAuto=TimeSpan.FromHours(1) };
		}

		private void ServeClockEvent() {
			_kit.Api.Serve(ApiRowTables.Get<B.ClockEvent>().Update!,call => _kit.Api.Documents["/clockevents/41"].DeepClone(),call => "/clockevents/41");
		}

		[TestMethod]
		public void ACorrection_SendsWhatChanged_AndTheAnswerToItsQuestion() {
			B.ClockEvent clockEventOld=MakeClockEvent();
			_kit.Store(clockEventOld);
			ServeClockEvent();
			B.ClockEvent clockEvent=clockEventOld.Copy();
			TimeClockSaves.UpdateClockEvent(clockEvent,clockEventOld,isFutureConfirmed:false);
			Assert.AreEqual(0,_kit.TakeRequests().Count,"Nothing changed.");
			clockEvent.TimeDisplayed2=new DateTime(2026,3,5,17,0,0);
			clockEvent.TimeEntered2=new DateTime(2026,3,4,9,0,0);
			clockEvent.OTimeHours=new TimeSpan(26,30,0);
			clockEvent.OTimeAuto=TimeSpan.Zero;
			TimeClockSaves.UpdateClockEvent(clockEvent,clockEventOld,isFutureConfirmed:true);
			JsonObject body=_kit.GetBody();
			CollectionAssert.AreEquivalent(new[] { "TimeDisplayed2","OTimeHours","Answers" },body.Select(x => x.Key).ToList(),"The entered time and the automatic hours are the API's.");
			Assert.AreEqual("26:30:00 Yes",body["OTimeHours"]+" "+body["Answers"]!["future_clock_out"]);
		}

		///<summary>The API answers the clinic of an old row, stored as -1, as none: nobody changed it, and it is not sent.</summary>
		[TestMethod]
		public void ACorrection_OfAnOldRowWithAClinicBelowZero_IsSaved() {
			B.ClockEvent clockEventOld=MakeClockEvent();
			_kit.Store(clockEventOld);
			_kit.Api.Documents["/clockevents/41"]["ClinicNum"]=null;
			clockEventOld.ClinicNum=-1;
			ServeClockEvent();
			B.ClockEvent clockEvent=clockEventOld.Copy();
			clockEvent.Note="Late bus";
			TimeClockSaves.UpdateClockEvent(clockEvent,clockEventOld,isFutureConfirmed:false);
			CollectionAssert.AreEquivalent(new[] { "Note" },_kit.GetBody().Select(x => x.Key).ToList());
		}

		///<summary>Bug 16: a clock-out made while the window was open was written over.</summary>
		[TestMethod]
		public void ACorrection_OfARowThatChangedMeanwhile_IsRefused() {
			B.ClockEvent clockEventOld=MakeClockEvent();
			B.ClockEvent clockEventStored=clockEventOld.Copy();
			clockEventStored.TimeDisplayed2=new DateTime(2026,3,4,12,0,0);
			_kit.Store(clockEventStored);
			ServeClockEvent();
			B.ClockEvent clockEvent=clockEventOld.Copy();
			clockEvent.Note="Late bus";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => TimeClockSaves.UpdateClockEvent(clockEvent,clockEventOld,isFutureConfirmed:false));
			CollectionAssert.AreEqual(new[] { "GET /clockevents/41" },_kit.TakeRequests());
		}

		[TestMethod]
		public void PlainRows_EveryWriterThroughTheApi_WithNoDatabase() {
			Walk(new B.TimeAdjust { EmployeeNum=5,TimeEntry=new DateTime(2026,3,4,0,1,0),RegHours=new TimeSpan(-2,30,0),SecuUserNumEntry=7 },x => B.TimeAdjusts.Insert(x),x => x.Note+="n",
				(x,y) => B.TimeAdjusts.Update(x,y),x => B.TimeAdjusts.Delete(x),"Note");
			Walk(new B.PayPeriod { DateStart=new DateTime(2026,3,1),DateStop=new DateTime(2026,3,14),DatePaycheck=new DateTime(2026,3,18) },x => B.PayPeriods.Insert(x),
				x => x.DatePaycheck=x.DatePaycheck.AddDays(1),(x,y) => TimeClockCalls.Area.SaveRow(x,y,isNew:false),x => B.PayPeriods.Delete(x),"DatePaycheck");
			Walk(new B.TimeCardRule { EmployeeNum=5,OverHoursPerDay=TimeSpan.FromHours(8) },x => B.TimeCardRules.Insert(x),x => x.IsOvertimeExempt=!x.IsOvertimeExempt,
				(x,y) => TimeClockCalls.Area.SaveRow(x,y,isNew:false),x => B.TimeCardRules.Delete(x.TimeCardRuleNum),"IsOvertimeExempt");
			Walk(new B.Employee { LName="Sample",FName="Alex",ClockStatus="Working" },x => B.Employees.Insert(x),x => x.MiddleI+="M",(x,y) => B.Employees.UpdateChanged(x,y),null,"MiddleI");
			Assert.ThrowsExactly<ApplicationException>(() => B.Employees.Insert(new B.Employee { LName="",FName="" }));
		}

		private void Walk<T>(T row,Func<T,long> funcInsert,Action<T> actionChange,Action<T,T> actionUpdate,Action<T>? actionDelete,string columnChanged) where T:B.TableBase,new() {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			long key=funcInsert(row);
			CollectionAssert.AreEqual(new[] { "POST "+apiRowTable.Collection },_kit.TakeRequests(),typeof(T).Name);
			T rowOld=SetupListsKit.Copy(row);
			actionChange(row);
			actionUpdate(row,rowOld);
			CollectionAssert.AreEqual(new[] { columnChanged },_kit.GetBody().Select(x => x.Key).ToList(),typeof(T).Name);
			string path=apiRowTable.Collection+"/"+key;
			CollectionAssert.AreEqual(new[] { "GET "+path,"PUT "+path },_kit.TakeRequests(),typeof(T).Name);
			if(actionDelete!=null) {
				actionDelete(row);
				CollectionAssert.AreEqual(new[] { "GET "+path,"DELETE "+path },_kit.TakeRequests(),typeof(T).Name);
			}
		}

		[TestMethod]
		public void ThePeriodsNote_IsOneCall_AndTakesItsRow() {
			B.PayPeriods.FillCacheFromTable(B.Crud.PayPeriodCrud.ListToTable(new List<B.PayPeriod> {
				new B.PayPeriod { PayPeriodNum=9,DateStart=new DateTime(2026,3,1),DateStop=new DateTime(2026,3,14),DatePaycheck=new DateTime(2026,3,18) } }));
			try {
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TimeClock;
				string? noteStored=null;
				_kit.Api.Serve(ApiOperations.GetClockEventTimecard,call => new JsonObject { ["PayPeriodNote"]=noteStored });
				_kit.Api.Serve(ApiOperations.SetPayPeriodNote,call => new JsonObject { ["EmployeeNum"]=5,["PayPeriodNum"]=9,["Note"]=(string)call.Body["Note"]!,["TimeAdjustNum"]=77 });
				B.TimeAdjust timeAdjust=new B.TimeAdjust { EmployeeNum=5,TimeEntry=new DateTime(2026,3,1),Note="" };
				B.TimeAdjusts.SavePayPeriodNote(timeAdjust,"Vacation");
				ClinicalKit.AssertJson("{\"EmployeeNum\":5,\"Note\":\"Vacation\"}",_kit.GetBody());
				List<string> listRequests=_kit.TakeRequests();
				StringAssert.StartsWith(listRequests[0],"GET /clockevents/");
				Assert.AreEqual("POST /payperiods/9/SetNote",listRequests[1]);
				Assert.AreEqual(2,listRequests.Count);
				Assert.AreEqual("Vacation 77",timeAdjust.Note+" "+timeAdjust.TimeAdjustNum);
				//somebody else wrote one meanwhile
				noteStored="Of somebody else";
				ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => B.TimeAdjusts.SavePayPeriodNote(timeAdjust,"Mine"));
				Assert.AreEqual("Note: Of somebody else",string.Join(", ",ex.Stored.Select(x => x.Key+": "+x.Value)));
				Assert.AreEqual(1,_kit.TakeRequests().Count,"Nothing is saved.");
				ex.Accept();
				B.TimeAdjusts.SavePayPeriodNote(timeAdjust,"Mine");
				Assert.AreEqual("Mine",timeAdjust.Note);
				_kit.TakeRequests();
				noteStored="Vacation";
				B.TimeAdjusts.SavePayPeriodNote(timeAdjust,"Vacation");
				Assert.AreEqual(1,_kit.TakeRequests().Count,"It is stored already.");
				timeAdjust.TimeEntry=new DateTime(2026,2,1);
				Assert.ThrowsExactly<ODException>(() => B.TimeAdjusts.SavePayPeriodNote(timeAdjust,"Changed"));
				Assert.AreEqual("Vacation",timeAdjust.Note);
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				B.PayPeriods.FillCacheFromTable(B.Crud.PayPeriodCrud.ListToTable(new List<B.PayPeriod>()));
			}
		}
		#endregion Corrections

		#region Calculations and setup
		[TestMethod]
		public void ACalculation_NamesWhatHasToBeCorrected_AndTheOthersAreDone() {
			_kit.Api.Serve(ApiOperations.CalculateClockEventOvertime,call => new JsonObject { ["Items"]=new JsonArray(),["Next"]=null,["ServerDateTime"]="2026-03-15T08:00:00-08:00",
				["Results"]=new JsonArray(new JsonObject { ["EmployeeNum"]=5,["Part"]="Daily",["Result"]="Errors",["Message"]="Alex Sample has the following errors:" },
				new JsonObject { ["EmployeeNum"]=6,["Part"]="Daily",["Result"]="Calculated",["Message"]=null }) });
			DateTime dateStart=new DateTime(2026,3,1);
			DateTime dateStop=new DateTime(2026,3,14);
			CollectionAssert.AreEqual(new[] { "Alex Sample has the following errors:" },TimeClockSaves.Calculate(new List<long> { 5,6 },dateStart,dateStop,isWeekly:false));
			ClinicalKit.AssertJson("{\"DateStart\":\"2026-03-01\",\"DateEnd\":\"2026-03-14\",\"EmployeeNums\":[5,6],\"Parts\":[\"Daily\"]}",_kit.GetBody());
			B.Employee employee=new B.Employee { EmployeeNum=5,FName="Alex",LName="Sample" };
			Assert.AreEqual("Alex Sample has the following errors:",Assert.ThrowsExactly<Exception>(() => B.TimeCardRules.CalculateDailyOvertime(employee,dateStart,dateStop)).Message);
			Assert.ThrowsExactly<Exception>(() => B.TimeCardRules.CalculateWeeklyOvertime(employee,dateStart,dateStop));
			Assert.AreEqual("Weekly",(string)_kit.GetBody()["Parts"]![0]!);
			_kit.Api.Serve(ApiOperations.ClearClockEventCalculations,call => new JsonObject { ["ClockEventNums"]=new JsonArray(),["TimeAdjustNums"]=new JsonArray() });
			B.TimeCardRules.ClearManual(5,dateStart,dateStop);
			Assert.AreEqual("Manual",(string)_kit.GetBody()["Which"]!);
			B.TimeCardRules.ClearAuto(5,dateStart,dateStop);
			ClinicalKit.AssertJson("{\"DateStart\":\"2026-03-01\",\"DateEnd\":\"2026-03-14\",\"EmployeeNums\":[5],\"Which\":\"Auto\"}",_kit.GetBody());
		}

		[TestMethod]
		public void Setup_ManyRowsAreOneCall() {
			_kit.Api.Serve(ApiOperations.CreateTimeCardRules,call => new JsonObject { ["Items"]=new JsonArray() });
			B.TimeCardRules.InsertMany(new List<B.TimeCardRule> { new B.TimeCardRule { EmployeeNum=5,AfterTimeOfDay=new TimeSpan(18,0,0) },
				new B.TimeCardRule { EmployeeNum=6,AfterTimeOfDay=new TimeSpan(18,0,0) } });
			Assert.AreEqual("[5,6] 18:00:00",_kit.GetBody()["EmployeeNums"]!.ToJsonString()+" "+_kit.GetBody()["Rule"]!["AfterTimeOfDay"]);
			Assert.IsFalse(_kit.GetBody()["Rule"]!.AsObject().ContainsKey("EmployeeNum"));
			B.TimeCardRules.InsertMany(new List<B.TimeCardRule> { new B.TimeCardRule { EmployeeNum=0,IsOvertimeExempt=true } });
			Assert.AreEqual("[]",_kit.GetBody()["EmployeeNums"]!.ToJsonString(),"Everyone.");
			_kit.Api.Serve(ApiOperations.DeleteTimeCardRules,call => null);
			B.TimeCardRules.DeleteMany(new List<long> { 1,2 });
			ClinicalKit.AssertJson("{\"TimeCardRuleNums\":[1,2]}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.CreatePayPeriods,call => new JsonObject { ["Items"]=new JsonArray() });
			TimeClockSaves.CreatePayPeriods(new List<B.PayPeriod> { new B.PayPeriod { DateStart=new DateTime(2026,3,1),DateStop=new DateTime(2026,3,14),DatePaycheck=new DateTime(2026,3,18) } },
				new PayPeriodSettings { PayPeriodIntervalSetting="BiWeekly",PayPeriodPayDay=4 });
			ClinicalKit.AssertJson("{\"Items\":[{\"DateStart\":\"2026-03-01\",\"DateStop\":\"2026-03-14\",\"DatePaycheck\":\"2026-03-18\"}],"
				+"\"Settings\":{\"PayPeriodIntervalSetting\":\"BiWeekly\",\"PayPeriodPayDay\":4}}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.DeletePayPeriods,call => null);
			TimeClockSaves.DeletePayPeriods(new List<long> { 9 });
			_kit.Api.Serve(ApiOperations.DeleteUnusedEmployees,call => new JsonObject { ["EmployeeNums"]=new JsonArray(5L),["Kept"]=new JsonArray() });
			TimeClockSaves.DeleteUnusedEmployees(new List<long> { 5,6 });
			CollectionAssert.AreEqual(new[] { "POST /timecardrules/CreateMany","POST /timecardrules/CreateMany","POST /timecardrules/DeleteMany","POST /payperiods/CreateMany",
				"POST /payperiods/DeleteMany","POST /employees/DeleteUnused" },_kit.TakeRequests());
		}

		[TestMethod]
		public void AnEmployee_IsDeletedAsStored_AndDirectWritersStop() {
			_kit.Api.Documents["/employees/5"]=new JsonObject { ["EmployeeNum"]=5 };
			_kit.Api.Serve(ApiRowTables.Get<B.Employee>().Delete!,call => null,call => "/employees/5");
			B.Employees.Delete(5);
			CollectionAssert.AreEqual(new[] { "DELETE /employees/5" },_kit.TakeRequests());
			Assert.ThrowsExactly<InvalidOperationException>(() => B.ClockEvents.Insert(new B.ClockEvent()));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.ClockEvents.Update(new B.ClockEvent()));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.TimeAdjusts.Update(new B.TimeAdjust()));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Employees.Update(new B.Employee { LName="Sample" }));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Employees.UpdateClockStatus(5));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void AMaintenanceFix_IsTheApis_ACheckTheProgramsOwn() {
			_kit.Api.Serve(ApiOperations.RunTimeCardMaintenanceCheck,call => new JsonObject { ["Check"]="ClockEventInFuture",["Mode"]="Fix",["NumberFound"]=2,["Log"]="2 fixed\r\n" });
			Assert.AreEqual("2 fixed\r\n",B.DatabaseMaintenances.ClockEventInFuture(false,B.DbmMode.Fix));
			ClinicalKit.AssertJson("{\"Check\":\"ClockEventInFuture\",\"Mode\":\"Fix\"}",_kit.GetBody());
			Assert.IsFalse(TimeClockMaintenance.IsRouted(B.DbmMode.Check));
		}
		#endregion Calculations and setup
	}
}

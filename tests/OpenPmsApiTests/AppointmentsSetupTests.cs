// MA-ROUTE-APPT (docs/specs/api-appointments.md, 7.1): hours and blockouts, appointment views, operatories, appointment types and rules, lab cases and laboratories
// through the OpenPMS API: the request, what the program's objects hold afterwards, and a refusal for each kind of save. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using static OpenPmsApi.Tests.AppointmentsApiKit;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AppointmentsSetupTests {
		private static readonly DateTime _date=new DateTime(2026,12,28);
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

		#region Hours
		private static B.Schedule MakeSchedule(long scheduleNum,Action<B.Schedule>? action=null) {
			B.Schedule schedule=new B.Schedule { ScheduleNum=scheduleNum,SchedDate=_date,StartTime=new TimeSpan(8,0,0),StopTime=new TimeSpan(12,0,0),
				SchedType=B.ScheduleType.Provider,ProvNum=3,Note="",Ops=new List<long> { 2 } };
			action?.Invoke(schedule);
			return schedule;
		}

		private static JsonObject ToStored(B.Schedule schedule) {
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.Schedule>(),schedule);
			jsonObject["OperatoryNums"]=Nums(schedule.Ops.ToArray());
			return jsonObject;
		}

		private void StoreDay(params B.Schedule[] arraySchedules) {
			_kit.Api.Documents["/schedules/Day"]=new JsonObject { ["Items"]=new JsonArray(arraySchedules.Select(x => (JsonNode?)ToStored(x)).ToArray()) };
		}

		private static ScheduleScope MakeScope() {
			return new ScheduleScope(new long[] { 3,4 },new long[] { 11 },0);
		}

		[TestMethod]
		public void SaveDay_SendsTheWholeDay_AndOfEachBlockOnlyWhatChanged() {
			List<B.Schedule> listOld=new List<B.Schedule> { MakeSchedule(21),MakeSchedule(22,x => x.StartTime=new TimeSpan(13,0,0)),MakeSchedule(23,x => x.ProvNum=4) };
			listOld[1].StopTime=new TimeSpan(17,0,0);
			StoreDay(listOld.ToArray());
			_kit.Api.Serve(ApiOperations.SaveScheduleDay,call => new JsonObject { ["Items"]=new JsonArray() },call => "/schedules/Day");
			List<B.Schedule> listNew=new List<B.Schedule> { listOld[0].Copy(),listOld[1].Copy() };//23 deleted
			listNew[1].StopTime=new TimeSpan(16,0,0);
			listNew.Add(MakeSchedule(0,x => { x.SchedType=B.ScheduleType.Practice; x.ProvNum=0; x.Note="Late start"; x.Ops=new List<long>(); }));
			Assert.IsTrue(ScheduleSaves.SaveDay(_date,MakeScope(),listNew,listOld,null));
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("2026-12-28",(string?)body["SchedDate"]);
			AssertJson("[3,4]",body["ProvNums"]);
			AssertJson("{'ScheduleNum':21}",body["Items"]![0]);
			AssertJson("{'ScheduleNum':22,'StopTime':'16:00:00'}",body["Items"]![1]);
			Assert.AreEqual("Late start",(string?)body["Items"]![2]!["Note"]);
			Assert.AreEqual(3,body["Items"]!.AsArray().Count);
			_kit.AssertRequests("GET /schedules/Day?SchedDate=2026-12-28&ClinicNum=0&ProvNums=3,4&EmployeeNums=11","POST /schedules/SaveDay");
		}

		[TestMethod]
		public void SaveDay_Unchanged_SendsNothing_AndChangedElsewhere_IsRefused() {
			List<B.Schedule> listOld=new List<B.Schedule> { MakeSchedule(21) };
			Assert.IsFalse(ScheduleSaves.SaveDay(_date,MakeScope(),new List<B.Schedule> { listOld[0].Copy() },listOld,null));
			_kit.AssertRequests();
			StoreDay(MakeSchedule(21,x => x.StopTime=new TimeSpan(11,0,0)));//someone else's
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ScheduleSaves.SaveDay(_date,MakeScope(),new List<B.Schedule>(),listOld,null));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void ClearAndCopy_SendWhoseHoursAndWhichDays() {
			_kit.Api.Serve(ApiOperations.ClearSchedules,call => new JsonObject());
			_kit.Api.Serve(ApiOperations.CopySchedules,call => call.Body["Answers"]?["ScheduleReplace"]==null ? throw ProceduresApiKit.Question("ScheduleReplace","Replace the hours?")
				: new JsonObject { ["CountHolidays"]=2 });
			ScheduleSaves.Clear(_date,_date.AddDays(4),MakeScope(),ScheduleWeekView.WorkWeek);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("WorkWeek",(string?)body["View"]);
			Assert.AreEqual("2027-01-01",(string?)body["DateEnd"]);
			ScheduleCopied scheduleCopied=ScheduleSaves.Copy(_date,_date.AddDays(6),_date.AddDays(7),3,ScheduleWeekView.FullWeek,MakeScope(),true,true,x => AppointmentAnswer.Yes);
			body=_kit.GetBody();
			Assert.AreEqual(3,(int)body["Repeat"]!);
			Assert.AreEqual("2027-01-04",(string?)body["DateTo"]);
			AssertJson("{'ScheduleReplace':'Yes'}",body["Answers"]);
			Assert.AreEqual(2,scheduleCopied.CountHolidays);
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => ScheduleSaves.Copy(_date,_date,_date.AddDays(1),null,ScheduleWeekView.FullWeek,MakeScope(),true,true,
				x => AppointmentAnswer.No));
		}
		#endregion Hours

		#region Blockouts
		private static B.Schedule MakeBlockout(long scheduleNum) {
			return MakeSchedule(scheduleNum,x => { x.SchedType=B.ScheduleType.Blockout; x.ProvNum=0; x.BlockoutType=31; x.Ops=new List<long> { 2,3 }; });
		}

		private B.Schedule StoreBlockout() {
			B.Schedule schedule=MakeBlockout(25);
			_kit.Api.Documents["/schedules/25/Block"]=ToStored(schedule);
			return schedule;
		}

		[TestMethod]
		public void SaveBlockout_ANewOne_GetsItsNumber_AndTakesThePlaceOfTheOthers() {
			_kit.Api.Serve(ApiOperations.CreateBlockout,call => new JsonObject { ["ScheduleNum"]=26 });
			B.Schedule schedule=MakeBlockout(0);
			B.Schedules.SaveBlockout(schedule,new List<B.Schedule> { MakeBlockout(24) },B.BlockoutAction.Paste);
			AssertJson("{'SchedDate':'2026-12-28','StartTime':'08:00:00','StopTime':'12:00:00','BlockoutType':31,'OperatoryNums':[2,3],'Note':'','Source':'Paste',"
				+"'Answers':{'BlockoutReplace':'Yes'}}",_kit.GetBody());
			_kit.AssertRequests("POST /schedules/Blockout");
			Assert.AreEqual(26,schedule.ScheduleNum);
		}

		[TestMethod]
		public void SaveBlockout_AChangedOne_SendsWhatChanged_AndIsRefusedWhenChangedElsewhere() {
			B.Schedule scheduleOld=StoreBlockout();
			_kit.Api.Serve(ApiOperations.UpdateBlockout,call => new JsonObject { ["ScheduleNum"]=25 },call => "/schedules/25/Block");
			B.Schedule schedule=scheduleOld.Copy();
			schedule.Ops=new List<long> { 3 };
			schedule.Note="Team meeting";
			B.Schedules.SaveBlockout(schedule,new List<B.Schedule>(),B.BlockoutAction.Edit,scheduleOld);
			AssertJson("{'OperatoryNums':[3],'Note':'Team meeting'}",_kit.GetBody());
			_kit.AssertRequests("GET /schedules/25/Block","POST /schedules/25/Blockout");
			_kit.ChangeElsewhere("/schedules/25/Block","StopTime","10:00:00");
			schedule.Note="Another";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.Schedules.SaveBlockout(schedule,new List<B.Schedule>(),B.BlockoutAction.Edit,scheduleOld));
			_kit.AssertRequests("GET /schedules/25/Block");
		}

		[TestMethod]
		public void MoveBlockout_MovesOrResizes_WithTheAnswersTheScheduleAsked() {
			B.Schedule scheduleOld=StoreBlockout();
			_kit.Api.Serve(ApiOperations.MoveBlockout,call => new JsonObject { ["ScheduleNum"]=25 },call => "/schedules/25/Block");
			B.Schedule schedule=scheduleOld.Copy();
			schedule.StartTime=new TimeSpan(9,0,0);
			schedule.StopTime=new TimeSpan(13,0,0);
			ScheduleSaves.MoveBlockout(schedule,scheduleOld,false,2,5,new Dictionary<string,string> { [ScheduleSaves.AnswerBlockoutReplace]=AppointmentAnswer.Yes },null);
			AssertJson("{'Kind':'Move','SchedDate':'2026-12-28','StartTime':'09:00:00','OperatoryNumFrom':2,'OperatoryNumTo':5,'Answers':{'BlockoutReplace':'Yes'}}",_kit.GetBody());
			ScheduleSaves.MoveBlockout(schedule,scheduleOld,true,2,2,new Dictionary<string,string>(),null);
			AssertJson("{'Kind':'Resize','StopTime':'13:00:00'}",_kit.GetBody());
		}

		[TestMethod]
		public void DeleteCutCopyAndClear_Blockouts() {
			B.Schedule schedule=StoreBlockout();
			_kit.Api.Serve(ApiOperations.DeleteBlockout,call => null,call => "/schedules/25/Block");
			_kit.Api.Serve(ApiOperations.LogBlockoutCopied,call => null);
			_kit.Api.Serve(ApiOperations.ClearBlockouts,call => new JsonObject { ["CountSkipped"]=1 });
			_kit.Api.Serve(ApiOperations.CopyBlockouts,call => new JsonObject());
			B.Schedules.DeleteBlockout(schedule,B.BlockoutAction.Cut);
			AssertJson("{'Source':'Cut'}",_kit.GetBody());
			ScheduleSaves.LogBlockoutCopied(25);
			_kit.AssertRequests("GET /schedules/25/Block","POST /schedules/25/DeleteBlockout","POST /schedules/25/LogBlockoutCopied");
			Assert.AreEqual(1,ScheduleSaves.ClearBlockouts(_date,opNum:2));
			AssertJson("{'SchedDate':'2026-12-28','OperatoryNum':2}",_kit.GetBody());
			ScheduleSaves.ClearBlockouts(_date,clinicNum:0);
			AssertJson("{'SchedDate':'2026-12-28','ClinicNum':0}",_kit.GetBody());
			ScheduleSaves.CopyBlockouts(8,0,_date,_date,_date.AddDays(1),2,false,true);
			AssertJson("{'ApptViewNum':8,'ClinicNum':0,'DateStart':'2026-12-28','DateEnd':'2026-12-28','DateTo':'2026-12-29','Repeat':2,'IncludeWeekends':false,"
				+"'ReplaceExisting':true}",_kit.GetBody());
		}
		#endregion Blockouts

		#region Views
		private static B.ApptView MakeView(long apptViewNum) {
			return new B.ApptView { ApptViewNum=apptViewNum,Description="Hygiene",ItemOrder=1,RowsPerIncr=1 };
		}

		private static JsonObject ToStored(B.ApptView apptView,params (long num,long opNum,long provNum,string element,int order)[] arrayItems) {
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get(typeof(B.ApptView)),apptView);
			jsonObject["Items"]=new JsonArray(arrayItems.Select(x => (JsonNode?)new JsonObject { ["ApptViewItemNum"]=x.num,["OpNum"]=x.opNum,["ProvNum"]=x.provNum,
				["ElementDesc"]=x.element,["ElementOrder"]=x.order,["ElementColor"]=0 }).ToArray());
			return jsonObject;
		}

		[TestMethod]
		public void SaveView_KeepsTheRowsThatStay_AndIsRefusedWhenChangedElsewhere() {
			B.ApptView apptViewOld=MakeView(8);
			_kit.Api.Documents["/apptviews/8/Whole"]=ToStored(apptViewOld,(81,2,0,"",0),(82,0,3,"",0),(83,0,0,"PatientName",0));
			List<B.ApptViewItem> listOld=new List<B.ApptViewItem> { new B.ApptViewItem { ApptViewItemNum=81,OpNum=2 },new B.ApptViewItem { ApptViewItemNum=82,ProvNum=3 },
				new B.ApptViewItem { ApptViewItemNum=83,ElementDesc="PatientName" },new B.ApptViewItem { ApptViewItemNum=84,OpNum=2,IsMobile=true } };
			_kit.Api.Serve(ApiOperations.SaveApptView,call => new JsonObject { ["ApptViewNum"]=8 },call => "/apptviews/8/Whole");
			B.ApptView apptView=apptViewOld.Copy();
			apptView.Description="Hygiene chairs";
			List<B.ApptViewItem> listNew=new List<B.ApptViewItem> { new B.ApptViewItem { OpNum=2 },new B.ApptViewItem { OpNum=5 },new B.ApptViewItem { ProvNum=3 },
				new B.ApptViewItem { ElementDesc="PatientName" } };
			AppointmentSetupSaves.SaveView(apptView,listNew,apptViewOld,listOld);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Hygiene chairs",(string?)body["Description"]);
			Assert.IsFalse(body.ContainsKey("ItemOrder"),"Its place is the list's.");
			CollectionAssert.AreEqual(new long?[] { 81,null,82,83 },body["Items"]!.AsArray().Select(x => (long?)x!["ApptViewItemNum"]).ToArray());
			_kit.AssertRequests("GET /apptviews/8/Whole","POST /apptviews/Save");
			_kit.ChangeElsewhere("/apptviews/8/Whole","Description","Another");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AppointmentSetupSaves.SaveView(MakeView(8),listNew,apptViewOld,listOld));
			_kit.AssertRequests("GET /apptviews/8/Whole");
		}

		[TestMethod]
		public void Views_New_Moved_AndDeleted() {
			_kit.Api.Serve(ApiOperations.SaveApptView,call => new JsonObject { ["ApptViewNum"]=9 });
			_kit.Api.Serve(ApiOperations.ReorderApptViews,call => null);
			_kit.Api.Serve(ApiOperations.DeleteApptView,call => null,call => "/apptviews/9/Whole");
			B.ApptView apptView=MakeView(0);
			AppointmentSetupSaves.SaveView(apptView,new List<B.ApptViewItem> { new B.ApptViewItem { OpNum=2 } },null,null);
			Assert.AreEqual(9,apptView.ApptViewNum);
			Assert.AreEqual(1,(int)_kit.GetBody()["ItemOrder"]!);
			Assert.IsTrue(AppointmentSetupSaves.ReorderViews(new List<B.ApptView> { apptView,MakeView(10) }));
			AssertJson("{'Items':[{'ApptViewNum':9,'ItemOrder':0}]}",_kit.GetBody());
			_kit.Api.Documents["/apptviews/9/Whole"]=ToStored(apptView);
			B.ApptViews.Delete(apptView);
			_kit.AssertRequests("POST /apptviews/Save","POST /apptviews/Reorder","GET /apptviews/9/Whole","DELETE /apptviews/9");
		}

		///<summary>Nobody waits for the view a user opened: it is sent behind the module, and a failure is only logged.</summary>
		[TestMethod]
		public void SetUserView_IsSentInTheBackground() {
			_kit.Api.Serve(ApiOperations.SetUserApptView,call => new JsonObject());
			B.UserodApptViews.InsertOrUpdate(7,0,9);
			AppointmentSetupSaves.WaitForUserView(TimeSpan.FromSeconds(30));
			AssertJson("{'ApptViewNum':9,'ClinicNum':null}",_kit.GetBody());
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(503,"unavailable","Away");
			B.UserodApptViews.InsertOrUpdate(7,0,0);
			AppointmentSetupSaves.WaitForUserView(TimeSpan.FromSeconds(30));
		}

		///<summary>READS-S2: the view a user opened last for a clinic. Without an answer the module opens as for a user who has none.</summary>
		[TestMethod]
		public void GetUserView_IsTheUsersOwnForTheClinic() {
			void Store(string items) {
				_kit.Api.Documents["/userodapptviews"]=new JsonObject { ["Items"]=JsonNode.Parse(items),["Next"]=null,["ServerDateTime"]="2026-12-28T09:00:00Z" };
			}
			Func<ApiArea,bool>? funcBefore=ApiRouting.FuncIsReadRoutedOverride;
			try {
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
				Store("[{\"UserodApptViewNum\":3,\"UserNum\":7,\"ClinicNum\":null,\"ApptViewNum\":9}]");
				B.UserodApptView userodApptView=B.UserodApptViews.GetOneForUserAndClinic(7,0);
				Assert.AreEqual((3L,7L,0L,9L),(userodApptView.UserodApptViewNum,userodApptView.UserNum,userodApptView.ClinicNum,userodApptView.ApptViewNum));
				Assert.AreEqual("/api/v1/userodapptviews?ClinicNum=0&UserNum=7",_kit.Server.GetRequests().Last().PathAndQuery);
				Store("[{\"UserodApptViewNum\":3,\"UserNum\":7,\"ClinicNum\":null,\"ApptViewNum\":null}]");
				Assert.AreEqual(0,B.UserodApptViews.GetOneForUserAndClinic(7,0).ApptViewNum,"The view \"none\" is a choice too.");
				Store("[]");
				Assert.IsNull(B.UserodApptViews.GetOneForUserAndClinic(7,0));
				_kit.Api.RefusalNextRead=ProceduresApiKit.Refused(503,"unavailable","Away");
				Assert.IsNull(B.UserodApptViews.GetOneForUserAndClinic(7,0));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=funcBefore;
			}
		}
		#endregion Views

		#region Lists
		[TestMethod]
		public void Operatories_AreSavedAsOneList_AndNewOnesGetTheirNumbers() {
			B.Operatory MakeOp(string name) {
				return new B.Operatory { OpName=name,Abbrev=name };
			}
			B.Operatory operatory=MakeOp("Op 1");
			operatory.OperatoryNum=_kit.Rows.Add(ApiRowTables.Get<B.Operatory>(),ApiRowValues.ToJson(ApiRowTables.Get<B.Operatory>(),operatory));
			List<B.Operatory> listOld=new List<B.Operatory> { operatory };
			List<B.Operatory> listNew=new List<B.Operatory> { MakeOp("Op 2"),operatory.Copy() };
			listNew[1].ItemOrder=1;
			AppointmentSetupSaves.SaveOperatories(listNew,listOld,x => null);
			Assert.AreNotEqual(0,listNew[0].OperatoryNum);
			CollectionAssert.AreEqual(new[] { "Op 2","Op 1" },_kit.Rows.GetAll(ApiRowTables.Get<B.Operatory>()).OrderBy(x => (int)x["ItemOrder"]!).Select(x => (string?)x["OpName"]).ToArray());
			_kit.AssertRequests("GET /operatories/All","PUT /operatories");
		}

		///<summary>MA-ROUTE-APPT, round two: the appointment types of Web Sched go with the list, one save, and are left out when they stay.</summary>
		[TestMethod]
		public void Operatories_TakeTheirWebSchedTypesInTheSameSave_WhenTheyChange() {
			List<B.DefLink> listNewPat=new List<B.DefLink> { new B.DefLink { FKey=4,DefNum=71 },new B.DefLink { FKey=5,DefNum=72 } };
			List<B.DefLink> listExistingPat=new List<B.DefLink> { new B.DefLink { FKey=4,DefNum=81 } };
			B.Operatory operatory=new B.Operatory { OperatoryNum=4 };
			Assert.IsNull(AppointmentSetupSaves.GetWebSchedDefNumsChanged(operatory,listNewPat,listExistingPat),"The window looked at neither.");
			operatory.ListWSNPAOperatoryDefNums=new List<long> { 71 };
			Assert.IsNull(AppointmentSetupSaves.GetWebSchedDefNumsChanged(operatory,listNewPat,listExistingPat));
			operatory.ListWSNPAOperatoryDefNums=new List<long> { 73,71 };
			CollectionAssert.AreEqual(new List<long> { 73,71,81 },AppointmentSetupSaves.GetWebSchedDefNumsChanged(operatory,listNewPat,listExistingPat),"The other kind stays.");
			operatory.ListWSNPAOperatoryDefNums=new List<long>();
			operatory.ListWSEPOperatoryDefNums=new List<long>();
			Assert.AreEqual(0,AppointmentSetupSaves.GetWebSchedDefNumsChanged(operatory,listNewPat,listExistingPat)!.Count,"All taken off.");
			B.Operatory operatoryStored=new B.Operatory { OpName="Op 1",Abbrev="Op 1" };
			operatoryStored.OperatoryNum=_kit.Rows.Add(ApiRowTables.Get<B.Operatory>(),ApiRowValues.ToJson(ApiRowTables.Get<B.Operatory>(),operatoryStored));
			List<B.Operatory> listOld=new List<B.Operatory> { operatoryStored };
			AppointmentSetupSaves.SaveOperatories(new List<B.Operatory> { operatoryStored.Copy() },listOld,x => null);
			_kit.AssertRequests("GET /operatories/All");
			AppointmentSetupSaves.SaveOperatories(new List<B.Operatory> { operatoryStored.Copy() },listOld,x => new List<long> { 73 });
			AssertJson("[73]",_kit.GetBody()["Items"]![0]!["WebSchedDefNums"]);
			_kit.AssertRequests("GET /operatories/All","PUT /operatories");
		}

		[TestMethod]
		public void AppointmentTypes_GoWithTheWindowsTwoChecks_AndTheColorOfTheAppointmentsAhead() {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(B.AppointmentType));
			B.AppointmentType appointmentType=new B.AppointmentType { AppointmentTypeName="Crown",AppointmentTypeColor=System.Drawing.Color.FromArgb(255,1,2,3),Pattern="",CodeStr="",
				CodeStrRequired="",BlockoutTypes="" };
			appointmentType.AppointmentTypeNum=_kit.Rows.Add(apiRowTable,ApiRowValues.ToJson(apiRowTable,appointmentType));
			B.AppointmentType appointmentTypeNew=appointmentType.Copy();
			appointmentTypeNew.AppointmentTypeColor=System.Drawing.Color.FromArgb(255,9,9,9);
			AppointmentSetupSaves.SaveAppointmentTypes(new List<B.AppointmentType> { appointmentTypeNew },new List<B.AppointmentType> { appointmentType },true,false,
				new[] { appointmentTypeNew });
			JsonObject body=_kit.GetBody();
			Assert.IsTrue((bool)body["AppointmentTypeShowPrompt"]!);
			Assert.IsFalse((bool)body["AppointmentTypeShowWarning"]!);
			Assert.IsTrue((bool)body["Items"]![0]!["UpdateFutureAppointmentColor"]!);
			_kit.AssertRequests("GET /appointmenttypes/All","PUT /appointmenttypes");
		}

		[TestMethod]
		public void Rules_AreAddedChangedAndDeleted_AndRefusedWhenChangedElsewhere() {
			B.AppointmentRule appointmentRule=new B.AppointmentRule { RuleDesc="Crowns",CodeStart="Z0001",CodeEnd="Z0009",IsEnabled=true };
			long appointmentRuleNum=B.AppointmentRules.Insert(appointmentRule);
			Assert.AreEqual(appointmentRuleNum,appointmentRule.AppointmentRuleNum);
			B.AppointmentRule appointmentRuleOld=appointmentRule.Clone();
			appointmentRule.IsEnabled=false;
			B.AppointmentRules.Update(appointmentRule,appointmentRuleOld);
			Assert.IsFalse((bool)_kit.Rows.Get(ApiRowTables.Get<B.AppointmentRule>(),appointmentRuleNum)!["IsEnabled"]!);
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get<B.AppointmentRule>(),appointmentRuleNum,"RuleDesc","Another");
			appointmentRuleOld=appointmentRule.Clone();
			appointmentRule.RuleDesc="Mine";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.AppointmentRules.Update(appointmentRule,appointmentRuleOld));
			B.AppointmentRules.Delete(appointmentRule);
			Assert.IsNull(_kit.Rows.Get(ApiRowTables.Get<B.AppointmentRule>(),appointmentRuleNum));
		}
		#endregion Lists

		#region The search for an opening
		///<summary>The service ends a long search after ten days: each question goes on from the day after, for the days that are still wanted.</summary>
		private List<string> ServeSearch(Func<DateTime,bool> funcHasOpening,Action<int>? actionAsked=null) {
			List<string> listAsked=new List<string>();
			_kit.Api.Serve(ApiOperations.SearchAppointmentOpenings,call => {
				DateTime dateFrom=DateTime.Parse((string)call.Body["DateFrom"]!);
				DateTime dateTo=DateTime.Parse((string)call.Body["DateTo"]!);
				listAsked.Add(dateFrom.ToString("MM-dd")+" "+(int)call.Body["MaxResults"]!);
				JsonArray jsonArray=new JsonArray();
				DateTime date=dateFrom;
				for(;date<=dateTo && date<dateFrom.AddDays(10) && jsonArray.Count<(int)call.Body["MaxResults"]!;date=date.AddDays(1)) {
					if(funcHasOpening(date)) {
						jsonArray.Add(new JsonObject { ["DateTimeAvail"]=new DateTimeOffset(date.AddHours(9)),["ProvNum"]=3,["OperatoryNum"]=2,["BlockoutType"]=null });
					}
				}
				actionAsked?.Invoke(listAsked.Count);
				return new JsonObject { ["Items"]=jsonArray,["DateSearchedTo"]=date.AddDays(-1).ToString("yyyy-MM-dd"),["HasMore"]=date<=dateTo };
			});
			return listAsked;
		}

		[TestMethod]
		public void SearchOpenings_GoesOnUntilThereAreEnoughDays_OrTheLastDay() {
			List<string> listAsked=ServeSearch(x => x.Day==3 || x.Day==24 || x.Day==25);
			AppointmentOpeningFinder Make(int daysWanted) => new AppointmentOpeningFinder(61,new DateTime(2031,3,1),new DateTime(2031,4,5)) { ListProvNums=new List<long> { 4,3 },IsByAppointmentType=true,DaysWanted=daysWanted,
				ListClinicNums=new List<long> { 7 },StartsAfter=new TimeSpan(8,30,0) };
			AppointmentOpeningFinder appointmentOpeningFinder=Make(2);
			appointmentOpeningFinder.Run(default);
			CollectionAssert.AreEqual(new[] { "03-01 2","03-11 1","03-21 1" },listAsked);
			CollectionAssert.AreEqual(new[] { "03-03 09:00 3 2","03-24 09:00 3 2" },appointmentOpeningFinder.GetFound().Select(x => x.DateTimeAvail.ToString("MM-dd HH:mm")+" "+x.ProvNum+" "+x.OpNum).ToArray());
			AssertJson("{'AptNum':61,'DateFrom':'2031-03-21','DateTo':'2031-04-05','MaxResults':1,'ProvNums':[4,3],'ByAppointmentType':true,'ClinicNums':[7],'StartsAfter':'08:30'}",_kit.GetBody());
			listAsked.Clear();
			appointmentOpeningFinder=Make(15);
			appointmentOpeningFinder.Run(default);
			CollectionAssert.AreEqual(new[] { "03-01 15","03-11 14","03-21 14","03-31 12" },listAsked,"until the last day");
			Assert.AreEqual(4,appointmentOpeningFinder.GetFound().Count);
		}

		///<summary>Cancel: no further question, and what was found stays.</summary>
		[TestMethod]
		public void SearchOpenings_Stopped_KeepsWhatWasFound() {
			using System.Threading.CancellationTokenSource cancellationTokenSource=new System.Threading.CancellationTokenSource();
			List<string> listAsked=ServeSearch(x => x.Day==3,count => {
				if(count==2) {
					cancellationTokenSource.Cancel();
				}
			});
			AppointmentOpeningFinder appointmentOpeningFinder=new AppointmentOpeningFinder(61,new DateTime(2031,3,1),new DateTime(2033,3,1));
			appointmentOpeningFinder.Run(cancellationTokenSource.Token);
			Assert.AreEqual(2,listAsked.Count);
			Assert.AreEqual(new DateTime(2031,3,3,9,0,0),appointmentOpeningFinder.GetFound().Single().DateTimeAvail);
		}
		#endregion The search for an opening

		#region Laboratories
		private static B.LabCase MakeLabCase(long labCaseNum) {
			return new B.LabCase { LabCaseNum=labCaseNum,PatNum=5,LaboratoryNum=6,ProvNum=3,DateTimeCreated=new DateTime(2026,12,22,9,0,0),Instructions="Shade A2",InvoiceNum="" };
		}

		private static JsonObject ToStored(B.LabCase labCase,params B.LabCaseProduct[] arrayLabCaseProducts) {
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.LabCase>(),labCase);
			jsonObject["Products"]=new JsonArray(arrayLabCaseProducts.Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<B.LabCaseProduct>(),x)).ToArray());
			return jsonObject;
		}

		[TestMethod]
		public void LabCase_ANewOne_GetsItsNumber_WithItsProducts() {
			B.LabCaseProduct labCaseProduct=new B.LabCaseProduct { Material="Zirconia",Shade="A2",ToothRange="3",Notes="" };
			_kit.Api.Serve(ApiOperations.SaveLabCase,call => ToStored(MakeLabCase(51),new B.LabCaseProduct { LabCaseProductNum=52,LabCaseNum=51,PatNum=5,Material="Zirconia",Shade="A2",
				ToothRange="3",Notes="" }));
			B.LabCase labCase=MakeLabCase(0);
			List<B.LabCaseProduct> listLabCaseProducts=LabSaves.SaveCase(labCase,null,new List<B.LabCaseProduct> { labCaseProduct },null);
			Assert.AreEqual(51,labCase.LabCaseNum);
			Assert.AreEqual(52,listLabCaseProducts[0].LabCaseProductNum);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(5L,(long)body["PatNum"]!);
			AssertJson("[{'LabCaseProductNum':null,'Material':'Zirconia','Shade':'A2','ToothRange':'3','Notes':''}]",body["Products"]);
			_kit.AssertRequests("POST /labcases/Save");
		}

		[TestMethod]
		public void LabCase_ProductsNotShown_StayAsTheyAre_AndOneChangedElsewhereIsRefused() {
			B.LabCase labCaseOld=MakeLabCase(51);
			_kit.Api.Documents["/labcases/51/Whole"]=ToStored(labCaseOld,new B.LabCaseProduct { LabCaseProductNum=52,Material="Zirconia",Shade="",ToothRange="",Notes="" });
			_kit.Api.Serve(ApiOperations.SaveLabCase,call => ToStored(MakeLabCase(51)),call => "/labcases/51/Whole");
			B.LabCase labCase=labCaseOld.Copy();
			labCase.DateTimeSent=new DateTime(2026,12,23,9,0,0);
			LabSaves.SaveCase(labCase,labCaseOld,null,null);
			JsonObject body=_kit.GetBody();
			AssertJson("[{'LabCaseProductNum':52}]",body["Products"]);
			Assert.IsFalse(body.ContainsKey("PatNum"));
			Assert.AreEqual("2026-12-23T09:00:00",(string?)WithoutZones(body["DateTimeSent"]));
			_kit.AssertRequests("GET /labcases/51/Whole","POST /labcases/Save");
			_kit.ChangeElsewhere("/labcases/51/Whole","Instructions","Shade B1");
			labCase.InvoiceNum="1";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => LabSaves.SaveCase(labCase,labCaseOld,null,null));
			_kit.AssertRequests("GET /labcases/51/Whole");
		}

		private static B.LabCaseProduct MakeProduct(long labCaseProductNum,string material,string shade="") {
			return new B.LabCaseProduct { LabCaseProductNum=labCaseProductNum,LabCaseNum=51,PatNum=5,Material=material,Shade=shade,ToothRange="",Notes="" };
		}

		///<summary>LOST-CHANGES: the products that somebody else changed since the window read them were replaced with the window's, after the refusal of its version and without a word.</summary>
		[TestMethod]
		public void LabCase_ProductsThatSomebodyElseChanged_AreNotLost() {
			B.LabCase labCaseOld=MakeLabCase(51);
			List<B.LabCaseProduct> listOld=new List<B.LabCaseProduct> { MakeProduct(52,"Zirconia"),MakeProduct(53,"Gold") };
			_kit.Api.Serve(ApiOperations.SaveLabCase,call => _kit.Api.Documents["/labcases/51/Whole"].DeepClone(),call => "/labcases/51/Whole");
			LabCaseStored MakeOpened() {//the version that the window has, before somebody else's save
				_kit.Api.Documents["/labcases/51/Whole"]=ToStored(labCaseOld,listOld.ToArray());
				LabCaseStored labCaseStored=new LabCaseStored();
				LabSaves.SaveCase(labCaseOld.Copy(),labCaseOld,null,null,labCaseStored);//a save before gives it, as the window's read does
				return labCaseStored;
			}
			void Store(params B.LabCaseProduct[] arrayLabCaseProducts) {
				_kit.Api.Documents["/labcases/51/Whole"]=ToStored(labCaseOld,arrayLabCaseProducts);
			}
			foreach(bool hasVersion in new[] { true,false }) {
				B.LabCase labCase=labCaseOld.Copy();
				labCase.InvoiceNum="1";
				//Only the other changed them: theirs stay, and the window gets them.
				LabCaseStored labCaseStored=MakeOpened();
				Store(MakeProduct(52,"Zirconia","A3"));
				List<B.LabCaseProduct> listSaved=LabSaves.SaveCase(labCase,labCaseOld,listOld.ConvertAll(x => x.Copy()),listOld,hasVersion ? labCaseStored : null);
				AssertJson("[{'LabCaseProductNum':52}]",_kit.GetBody()["Products"]);
				Assert.IsFalse(LabSaves.IsAsShown(listOld,listSaved));
				//Both changed them.
				List<B.LabCaseProduct> listMine=listOld.ConvertAll(x => x.Copy());
				listMine[0].Shade="B1";
				foreach(B.LabCaseProduct[] arrayTheirs in new[] { new[] { MakeProduct(52,"Zirconia","A3"),MakeProduct(53,"Gold") },new[] { MakeProduct(52,"Zirconia") },
					new[] { MakeProduct(52,"Zirconia"),MakeProduct(53,"Gold"),MakeProduct(54,"Porcelain") } })
				{
					labCaseStored=MakeOpened();
					Store(arrayTheirs);
					string stored=_kit.Api.Documents["/labcases/51/Whole"].ToJsonString();
					ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => LabSaves.SaveCase(labCase,labCaseOld,listMine,listOld,hasVersion ? labCaseStored : null));
					StringAssert.StartsWith(ex.Message,"This lab case was changed on another computer.");
					Assert.AreEqual(stored,_kit.Api.Documents["/labcases/51/Whole"].ToJsonString());
				}
				//Both to the same, and only this window.
				foreach(B.LabCaseProduct[] arrayTheirs in new[] { listMine.ToArray(),listOld.ToArray() }) {
					labCaseStored=MakeOpened();
					Store(arrayTheirs);
					LabSaves.SaveCase(labCase,labCaseOld,listMine,listOld,hasVersion ? labCaseStored : null);
					CollectionAssert.AreEqual(new[] { "B1","" },_kit.GetBody()["Products"]!.AsArray().Select(x => (string?)x!["Shade"]).ToArray());
				}
			}
		}

		///<summary>A product was added and saved, no answer came, and one thing more was changed: the first save is this window's own, no change of somebody else's, and the product is there once.</summary>
		[TestMethod]
		public void LabCase_AfterALostAnswer_AndOneMoreChange_IsNotTakenForSomebodyElses() {
			B.LabCase labCaseOld=MakeLabCase(51);
			List<B.LabCaseProduct> listOld=new List<B.LabCaseProduct> { MakeProduct(52,"Zirconia") };
			foreach(bool hasVersion in new[] { true,false }) {
				long labCaseProductNumLast=60;
				_kit.Api.Documents["/labcases/51/Whole"]=ToStored(labCaseOld,listOld.ToArray());
				_kit.Api.Serve(ApiOperations.SaveLabCase,call => {
					JsonObject jsonObject=_kit.Api.Documents["/labcases/51/Whole"].DeepClone().AsObject();
					jsonObject["InvoiceNum"]=call.Body["InvoiceNum"]?.DeepClone();
					jsonObject["Products"]=new JsonArray(call.Body["Products"]!.AsArray().Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<B.LabCaseProduct>(),
						MakeProduct((long?)x!["LabCaseProductNum"]??++labCaseProductNumLast,(string?)x["Material"]??"Zirconia",(string?)x["Shade"]??""))).ToArray());
					_kit.Api.Documents["/labcases/51/Whole"]=jsonObject;
					return jsonObject.DeepClone();
				},call => "/labcases/51/Whole");
				LabCaseStored? labCaseStored=hasVersion ? new LabCaseStored() : null;
				B.LabCase labCase=labCaseOld.Copy();
				LabSaves.SaveCase(labCase,labCaseOld,listOld.ConvertAll(x => x.Copy()),listOld,labCaseStored);
				List<B.LabCaseProduct> listMine=listOld.ConvertAll(x => x.Copy());
				listMine.Add(MakeProduct(0,"Gold"));
				labCase.InvoiceNum="1";
				_kit.Api.CountAnswersToLose=100;
				ApiException ex=Assert.Throws<ApiException>(() => LabSaves.SaveCase(labCase,labCaseOld,listMine,listOld,labCaseStored));
				Assert.IsFalse(ex is ApiPreconditionFailedException);
				_kit.Api.CountAnswersToLose=0;
				listMine[0].Shade="A3";
				labCase.InvoiceNum="2";
				LabSaves.SaveCase(labCase,labCaseOld,listMine,listOld,labCaseStored);
				JsonObject stored=_kit.Api.Documents["/labcases/51/Whole"];
				Assert.AreEqual("2 Zirconia A3, Gold ",stored["InvoiceNum"]+" "+string.Join(", ",stored["Products"]!.AsArray().Select(x => x!["Material"]+" "+x["Shade"])),hasVersion.ToString());
			}
		}

		///<summary>Before a lab case is sent to its laboratory: a product added in the window has its number by now, and nothing else may differ.</summary>
		[TestMethod]
		public void LabCase_ProductsAsShown_WithTheNumbersOfNewOnes() {
			List<B.LabCaseProduct> listShown=new List<B.LabCaseProduct> { MakeProduct(52,"Zirconia"),MakeProduct(0,"Gold") };
			Assert.IsTrue(LabSaves.IsAsShown(listShown,new List<B.LabCaseProduct> { MakeProduct(52,"Zirconia"),MakeProduct(53,"Gold") }));
			Assert.IsFalse(LabSaves.IsAsShown(listShown,new List<B.LabCaseProduct> { MakeProduct(52,"Zirconia"),MakeProduct(53,"Porcelain") }));
			Assert.IsFalse(LabSaves.IsAsShown(listShown,new List<B.LabCaseProduct> { MakeProduct(52,"Zirconia") }));
			Assert.IsTrue(LabSaves.IsAsShown(new List<B.LabCaseProduct>(),new List<B.LabCaseProduct>()));
		}

		[TestMethod]
		public void LabCases_AreAttachedInOneRequest_AndDeletedWithTheirProducts() {
			_kit.Api.Documents["/labcases/51/Whole"]=ToStored(MakeLabCase(51));
			_kit.Api.Serve(ApiOperations.AttachLabCases,call => null);
			_kit.Api.Serve(ApiOperations.DeleteLabCase,call => null,call => "/labcases/51/Whole");
			B.LabCases.AttachToAppt(new List<long> { 51,52 },61);
			AssertJson("{'LabCaseNums':[51,52],'AptNum':61}",_kit.GetBody());
			B.LabCases.AttachToPlannedAppt(new List<long> { 51 },62);
			AssertJson("{'LabCaseNums':[51],'PlannedAptNum':62}",_kit.GetBody());
			B.LabCases.Delete(51);
			_kit.AssertRequests("POST /labcases/Attach","POST /labcases/Attach","GET /labcases/51/Whole","DELETE /labcases/51");
		}

		[TestMethod]
		public void Laboratory_IsSavedWithItsTurnaroundTimes_AndNotDeletedWhileCasesUseIt() {
			B.Laboratory laboratoryOld=new B.Laboratory { LaboratoryNum=6,Description="Example Lab",Phone="",Notes="",Address="",City="",State="",Zip="",Email="",WirelessPhone="" };
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get(typeof(B.Laboratory)),laboratoryOld);
			jsonObject["Turnarounds"]=new JsonArray();
			_kit.Api.Documents["/laboratories/6/Whole"]=jsonObject;
			_kit.Api.Serve(ApiOperations.SaveLaboratory,call => new JsonObject { ["LaboratoryNum"]=6 },call => "/laboratories/6/Whole");
			_kit.Api.Serve(ApiOperations.DeleteLaboratory,call => throw new FakeSetupListsApi.Refusal(409,"in_use","In use",x => {
				x["count"]=1;
				x["references"]=new JsonArray(new JsonObject { ["kind"]="Patient",["num"]=5,["text"]="patient 5",["name"]="Sample, Pat" });
			}),call => "/laboratories/6/Whole");
			B.Laboratory laboratory=laboratoryOld.Copy();
			laboratory.Email="lab@example.com";
			LabSaves.SaveLaboratory(laboratory,laboratoryOld,new List<B.LabTurnaround> { new B.LabTurnaround { LabTurnaroundNum=71,Description="Crown",DaysActual=7,DaysPublished=5 },
				new B.LabTurnaround { Description="Denture",DaysActual=10 } },new List<B.LabTurnaround>());
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("lab@example.com",(string?)body["Email"]);
			CollectionAssert.AreEqual(new long?[] { 71,null },body["Turnarounds"]!.AsArray().Select(x => (long?)x!["LabTurnaroundNum"]).ToArray());
			_kit.AssertRequests("GET /laboratories/6/Whole","POST /laboratories/Save");
			Exception ex=Assert.ThrowsExactly<Exception>(() => B.Laboratories.Delete(6));
			StringAssert.Contains(ex.Message,"Sample, Pat");
			_kit.AssertNotLogged("Sample, Pat");
		}

		///<summary>LOST-CHANGES: only the laboratory's own row was compared, so the turnaround times that somebody else had entered meanwhile went with the next save.</summary>
		[TestMethod]
		public void Laboratory_TurnaroundTimesThatSomebodyElseChanged_AreNotLost() {
			B.Laboratory laboratoryOld=new B.Laboratory { LaboratoryNum=6,Description="Example Lab",Phone="",Notes="",Address="",City="",State="",Zip="",Email="",WirelessPhone="" };
			B.LabTurnaround MakeTime(long labTurnaroundNum,string description,int daysActual) {
				return new B.LabTurnaround { LabTurnaroundNum=labTurnaroundNum,LaboratoryNum=6,Description=description,DaysActual=daysActual };
			}
			void Store(params B.LabTurnaround[] arrayLabTurnarounds) {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get(typeof(B.Laboratory)),laboratoryOld);
				jsonObject["Turnarounds"]=new JsonArray(arrayLabTurnarounds.Select(x => (JsonNode?)ApiRowValues.ToJson(ApiRowTables.Get<B.LabTurnaround>(),x)).ToArray());
				_kit.Api.Documents["/laboratories/6/Whole"]=jsonObject;
			}
			string GetSent() {
				return string.Join(" ",_kit.GetBody()["Turnarounds"]!.AsArray().Select(x => x!["LabTurnaroundNum"]+":"+x["Description"]+":"+x["DaysActual"]));
			}
			_kit.Api.Serve(ApiOperations.SaveLaboratory,call => new JsonObject { ["LaboratoryNum"]=6 },call => "/laboratories/6/Whole");
			B.Laboratory laboratory=laboratoryOld.Copy();
			laboratory.Email="lab@example.com";
			List<B.LabTurnaround> listOld=new List<B.LabTurnaround> { MakeTime(71,"Crown",7) };
			List<B.LabTurnaround> listMine=new List<B.LabTurnaround> { MakeTime(71,"Crown",8) };
			Store(MakeTime(71,"Crown",7),MakeTime(72,"Denture",12));
			LabSaves.SaveLaboratory(laboratory,laboratoryOld,listOld.ConvertAll(x => x.Copy()),listOld);
			Assert.AreEqual("71:Crown:7 72:Denture:12",GetSent(),"Changed by somebody else alone: they stay.");
			Assert.AreEqual("lab@example.com",(string?)_kit.GetBody()["Email"]);
			_kit.AssertRequests("GET /laboratories/6/Whole","POST /laboratories/Save");
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => LabSaves.SaveLaboratory(laboratory,laboratoryOld,listMine,listOld));
			StringAssert.StartsWith(ex.Message,"This laboratory was changed on another computer.");
			_kit.AssertRequests("GET /laboratories/6/Whole");
			Store(MakeTime(71,"Crown",7));
			LabSaves.SaveLaboratory(laboratory,laboratoryOld,listMine,listOld);
			Assert.AreEqual("71:Crown:8",GetSent(),"Changed here alone.");
		}
		#endregion Laboratories
	}
}

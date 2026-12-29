// API-READS, RD-7 (docs/port-notes/READS-ACCT.md, sections 8 and 9): the time card, everybody's hours, the time clock and the suppliers' windows over the stand-in API: what each asks and shows, and no answer.
// No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TimeClock;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TimeClockReadsTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const string TIMECARD="/clockevents/Timecard";
		private TasksKit _kit=null!;
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private int _status=200;
		///<summary>Two weeks from a Wednesday; the practice's week begins on Sunday.</summary>
		private static readonly DateTime _dateStart=new DateTime(2026,2,4);
		private static readonly DateTime _dateStop=new DateTime(2026,2,17);

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=x => _status==200 ? _api.Answer(x) : new FakeRawAnswer { Status=_status,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes(new JsonObject {
				["type"]="about:blank",["title"]="No.",["status"]=_status,["code"]="unavailable" }.ToJsonString()) };
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TimeClock || x==ApiArea.Supplies;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.TimeClock || x==ApiArea.Supplies;
			B.UserGroups.FillCacheFromTable(B.Crud.UserGroupCrud.ListToTable(new List<B.UserGroup> { new B.UserGroup { UserGroupNum=3,Description="Everybody" } },"UserGroup"));
			B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new[] { B.EnumPermType.TimecardsEditAll,B.EnumPermType.SupplierEdit }
				.Select((x,i) => new B.GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));
			B.PayPeriods.FillCacheFromTable(B.Crud.PayPeriodCrud.ListToTable(new List<B.PayPeriod> { new B.PayPeriod { PayPeriodNum=1,DateStart=_dateStart,DateStop=_dateStop },
				new B.PayPeriod { PayPeriodNum=2,DateStart=_dateStop.AddDays(1),DateStop=_dateStop.AddDays(14) } }));
			B.Employees.FillCacheFromTable(B.Crud.EmployeeCrud.ListToTable(new List<B.Employee> { new B.Employee { EmployeeNum=5,FName="Ann",LName="Example" },
				new B.Employee { EmployeeNum=6,FName="Bea",LName="Example" } }));
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			B.PayPeriods.FillCacheFromTable(B.Crud.PayPeriodCrud.ListToTable(new List<B.PayPeriod>()));
			B.Employees.FillCacheFromTable(B.Crud.EmployeeCrud.ListToTable(new List<B.Employee>()));
			_kit.Dispose();
		}

		#region The stand-in
		private static JsonObject MakeEvent(long num,string start,string? stop,string status="Home") {
			return new JsonObject { ["ClockEventNum"]=num,["EmployeeNum"]=5,["TimeEntered1"]=start,["TimeDisplayed1"]=start,["ClockStatus"]=status,["Note"]="",["TimeEntered2"]=stop,["TimeDisplayed2"]=stop,
				["OTimeHours"]="-01:00:00",["OTimeAuto"]="00:00:00",["Adjust"]="00:00:00",["AdjustAuto"]="00:00:00",["AdjustIsOverridden"]=false,["Rate2Hours"]="-01:00:00",["Rate2Auto"]="00:00:00",["ClinicNum"]=null,
				["Rate3Hours"]="-01:00:00",["Rate3Auto"]="00:00:00",["IsWorkingHome"]=false,["ETag"]="\"1\"" };
		}

		private static JsonObject MakeAdjust(long num,string time,string hours) {
			return new JsonObject { ["TimeAdjustNum"]=num,["EmployeeNum"]=5,["TimeEntry"]=time,["RegHours"]=hours,["OTimeHours"]="00:00:00",["Note"]="Training",["IsAuto"]=false,["ClinicNum"]=null,["PtoDefNum"]=null,
				["PtoHours"]="00:00:00",["IsUnpaidProtectedLeave"]=false,["SecuUserNumEntry"]=null,["ETag"]="\"1\"" };
		}

		private static JsonArray ToArray(params JsonObject[] rows) => new JsonArray(rows.Select(x => (JsonNode?)x).ToArray());

		private void ServeCard(string? note="Sample note",string weekBefore="09:30:00",string first="2026-02-05") {
			_api.DictAnswers[TIMECARD]=new JsonObject { ["EmployeeNum"]=5,["DateStart"]="2026-02-04",["DateEnd"]="2026-02-17",["PayPeriodNote"]=note,["WeekBefore"]=weekBefore,["Days"]=new JsonArray(),["Totals"]=new JsonObject(),
				["ClockEvents"]=ToArray(MakeEvent(12,first+"T13:00:00-08:00",first+"T17:00:00-08:00"),MakeEvent(11,first+"T08:00:00-08:00",first+"T12:00:00-08:00","Lunch"),
					MakeEvent(13,first+"T10:00:00-08:00",first+"T10:15:00-08:00","Break")),
				["TimeAdjusts"]=ToArray(MakeAdjust(21,"2026-02-16T09:00:00-08:00","-01:30:00")) };
		}

		private string TakeAsked() {
			string asked=string.Join(" | ",_api.ListAsked.Select(x => x.request));
			_api.ListAsked.Clear();
			return asked;
		}

		private static void Run(Func<Form> funcMake,Action<Form> action) {
			ApiSendAsyncTests.RunInWindow(form => {
				using Form formShown=funcMake();
				formShown.ShowInTaskbar=false;
				formShown.Opacity=0;
				formShown.Show(form);
				Application.DoEvents();
				action(formShown);
				return Task.CompletedTask;
			});
		}

		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		private static void Click(Form form,string method) => form.GetType().GetMethod(method,FLAGS)!.Invoke(form,new object?[] { form,EventArgs.Empty });

		private static string GetText(Form form,string name) => Get<Control>(form,name).Text;

		private static string GetColumn(Form form,string heading,string name="gridMain") {
			GridOD grid=Get<GridOD>(form,name);
			int idxColumn=grid.Columns.ToList().FindIndex(x => x.Heading==heading);
			return string.Join("|",grid.ListGridRows.Select(x => x.Cells[idxColumn].Text));
		}

		private string TakeShown() {
			string shown=string.Join(" | ",_kit.ListShown);
			_kit.ListShown.Clear();
			return shown;
		}
		#endregion The stand-in

		#region Time Card
		[TestMethod]
		public void ATimeCard_IsOneQuestion_ForItsRowsItsNoteAndTheWeekBefore() {
			ServeCard();
			TimeCardToShow timeCardToShow=TimeClockReads.GetTimeCard(5,_dateStart,_dateStop);
			Assert.AreEqual("GET "+TIMECARD+"?EmployeeNum=5&DateStart=2026-02-04&DateEnd=2026-02-17",TakeAsked());
			Assert.AreEqual("11 12",string.Join(" ",timeCardToShow.ListClockEvents.Select(x => x.ClockEventNum)),"by the first time, without the break");
			Assert.AreEqual(new DateTime(2026,2,5,8,0,0),timeCardToShow.ListClockEvents[0].TimeDisplayed1);
			Assert.AreEqual("21 -01:30:00",string.Join(" ",timeCardToShow.ListTimeAdjusts.Select(x => x.TimeAdjustNum+" "+x.RegHours)));
			Assert.AreEqual("Sample note 5 2026-02-04",timeCardToShow.Note.Note+" "+timeCardToShow.Note.EmployeeNum+" "+timeCardToShow.Note.TimeEntry.ToString("yyyy-MM-dd"));
			Assert.AreEqual(new TimeSpan(9,30,0),timeCardToShow.WeekBefore);
			TimeCardToShow timeCardBreaks=TimeClockReads.GetTimeCard(5,_dateStart,_dateStop,isBreaks:true);
			Assert.AreEqual("13 0 00:00:00",string.Join(" ",timeCardBreaks.ListClockEvents.Select(x => x.ClockEventNum))+" "+timeCardBreaks.ListTimeAdjusts.Count+" "+timeCardBreaks.WeekBefore);
		}

		///<summary>The days before the period count for the first row only in the same week. The first day of the period is a Wednesday.</summary>
		[TestMethod]
		public void TheWeekBefore_CountsOnlyWhileTheFirstRowIsInTheWeekOfTheFirstDay() {
			foreach((string first,int hours) in new[] { ("2026-02-04",9),("2026-02-07",9),("2026-02-08",0),("2026-02-12",0) }) {
				ServeCard(note:null,weekBefore:"09:00:00",first:first);
				TimeCardToShow timeCardToShow=TimeClockReads.GetTimeCard(5,_dateStart,_dateStop);
				Assert.AreEqual(TimeSpan.FromHours(hours),timeCardToShow.WeekBefore,first);
				Assert.AreEqual("",timeCardToShow.Note.Note);
			}
		}

		[TestMethod]
		public void WhatCalcDailyChecks_AsksOnce_AndNothingForNoDay() {
			ServeCard();
			Assert.AreEqual("11 12 13",string.Join(" ",TimeClockReads.GetWorkAndBreaks(5,_dateStart,_dateStop).Select(x => x.ClockEventNum)));
			Assert.AreEqual("GET "+TIMECARD+"?EmployeeNum=5&DateStart=2026-02-04&DateEnd=2026-02-17",TakeAsked());
			Assert.AreEqual(0,TimeClockReads.GetWorkAndBreaks(5,_dateStart,_dateStart.AddDays(-1)).Count);
			Assert.AreEqual("",TakeAsked());
		}

		private static Form MakeTimeCard() {
			return new FormTimeCard(B.Employees.GetDeepCopy()) { EmployeeCur=B.Employees.GetEmp(5),IdxPayPeriodSelected=0 };
		}

		[TestMethod]
		public void TheTimeCardWindow_ShowsTheAnswer_AndKeepsItWithoutAnother() {
			ServeCard();
			Run(MakeTimeCard,x => {
				Assert.AreEqual("GET "+TIMECARD+"?EmployeeNum=5&DateStart=2026-02-04&DateEnd=2026-02-17",TakeAsked());
				Assert.AreEqual("Sample note",GetText(x,"textNote"));
				Assert.AreEqual(3,Get<GridOD>(x,"gridMain").ListGridRows.Count);
				string week=GetColumn(x,"Week");
				Get<Control>(x,"textNote").Text="Typed";
				_status=503;
				Click(x,"butRight_Click");
				Click(x,"radioBreaks_Click");
				Click(x,"butBrowseEmp_Click");
				Assert.AreEqual(_dateStart.ToShortDateString()+" Typed",GetText(x,"textDateStart")+" "+GetText(x,"textNote"));
				Assert.AreEqual(week,GetColumn(x,"Week"));
				Assert.IsTrue(_kit.ListShown.Count>=1);
			});
		}
		#endregion Time Card

		#region Manage Time Cards
		private static JsonObject MakeManaged(long employeeNum,double? hours,string note,params (string kind,string date)[] arrayErrors) {
			JsonObject jsonObject=new JsonObject { ["EmployeeNum"]=employeeNum,["PayrollID"]="P"+employeeNum,["FName"]="Ann",["LName"]="Example",["Note"]=note,
				["Errors"]=ToArray(arrayErrors.Select(x => new JsonObject { ["Date"]=x.date,["Kind"]=x.kind }).ToArray()) };
			foreach(string name in new[] { "Total","Rate1","Rate1Overtime","Rate2","Rate2Overtime","Rate3","Rate3Overtime","Pto","ProtectedLeave" }) {
				jsonObject[name]=hours;
			}
			return jsonObject;
		}

		[TestMethod]
		public void EverybodysHours_AreToTheThousandthOfASecond_AndTheErrorsAreInTheProgramsWords() {
			_api.DictAnswers["/clockevents/Manage"]=new JsonObject { ["Items"]=ToArray(MakeManaged(5,8.005277777777778,"Sample"),MakeManaged(6,null,"Hidden by the error",("NoClockOut","2026-02-05"),("SeveralDays","2026-02-06"))) };
			DataTable table=B.ClockEvents.GetTimeCardManage(_dateStart,_dateStop,0,isAll:false);
			Assert.AreEqual("GET /clockevents/Manage?DateStart=2026-02-04&DateEnd=2026-02-17&ClinicNum=0",TakeAsked(),"those of no clinic, not of all");
			Assert.AreEqual("P5 5 Ann Example 08:00:19 Sample",string.Join(" ",new[] { "PayrollID","EmployeeNum","firstName","lastName","rate1OTHours","Note" }.Select(x => table.Rows[0][x])));
			string expected=B.ClockEvents.ValidatePayPeriod(new List<B.ClockEvent> { new B.ClockEvent { TimeDisplayed1=new DateTime(2026,2,5) },
				new B.ClockEvent { TimeDisplayed1=new DateTime(2026,2,6),TimeDisplayed2=new DateTime(2026,2,7) } }).Trim();
			Assert.IsTrue(expected.Length>10);
			Assert.AreEqual(" "+expected,table.Rows[1]["totalHours"]+" "+table.Rows[1]["Note"]);
			B.ClockEvents.GetTimeCardManage(_dateStart,_dateStop,4,isAll:true);
			B.ClockEvents.GetTimeCardManage(_dateStart,_dateStop,4,isAll:false);
			Assert.AreEqual("GET /clockevents/Manage?DateStart=2026-02-04&DateEnd=2026-02-17 | GET /clockevents/Manage?DateStart=2026-02-04&DateEnd=2026-02-17&ClinicNum=4",TakeAsked());
			_api.DictAnswers["/clockevents/Manage"]=new JsonObject { ["Items"]=ToArray(MakeManaged(6,null,"",("Unknown","2026-02-05"))) };
			Assert.AreEqual("invalid_answer",Assert.Throws<ApiException>(() => B.ClockEvents.GetTimeCardManage(_dateStart,_dateStop,0,isAll:true)).Code);
		}

		[TestMethod]
		public void ManageTimeCards_KeepsItsPeriodWithoutAnAnswer_AndClosesWhenTheFirstOneIsMissing() {
			_api.DictAnswers["/clockevents/Manage"]=new JsonObject { ["Items"]=ToArray(MakeManaged(5,8,"Sample")) };
			Run(() => new FormTimeCardManage(B.Employees.GetDeepCopy()),x => {
				TakeAsked();
				x.GetType().GetField("_idxPayPeriodSelected",FLAGS)!.SetValue(x,0);
				Click(x,"butRight_Click");
				Assert.AreEqual("GET /clockevents/Manage?DateStart=2026-02-18&DateEnd=2026-03-03",TakeAsked());
				Assert.AreEqual(_dateStop.AddDays(1).ToShortDateString()+" 1",GetText(x,"textDateStart")+" "+Get<GridOD>(x,"gridMain").ListGridRows.Count);
				_status=503;
				Click(x,"butLeft_Click");
				Assert.AreEqual(_dateStop.AddDays(1).ToShortDateString()+" 1",GetText(x,"textDateStart")+" "+Get<GridOD>(x,"gridMain").ListGridRows.Count);
				Assert.AreEqual("This could not be read. Please try again.",TakeShown());
				Assert.AreEqual(false,x.GetType().GetMethod("TryReadTimeCards",FLAGS)!.Invoke(x,new object[] { Get<DataTable>(x,"_tableMain").Rows.Cast<DataRow>() }),"nothing is printed");
				Assert.AreEqual("This could not be read. Please try again.",TakeShown());
			});
		}

		[TestMethod]
		public void PrintingTheCards_AsksOnceForEachEmployee() {
			_api.DictAnswers["/clockevents/Manage"]=new JsonObject { ["Items"]=ToArray(MakeManaged(5,8,""),MakeManaged(6,8,"")) };
			ServeCard();
			Run(() => new FormTimeCardManage(B.Employees.GetDeepCopy()),x => {
				string period=TakeAsked().Replace("GET /clockevents/Manage?","");
				Assert.AreEqual(true,x.GetType().GetMethod("TryReadTimeCards",FLAGS)!.Invoke(x,new object[] { Get<DataTable>(x,"_tableMain").Rows.Cast<DataRow>() }));
				Assert.AreEqual("GET "+TIMECARD+"?EmployeeNum=5&"+period+" | GET "+TIMECARD+"?EmployeeNum=6&"+period,TakeAsked());
			});
		}
		#endregion Manage Time Cards

		#region Time clock
		private void ServeState(string? status,bool isOpen=false,string? clockedOut=null) {
			_api.DictAnswers["/clockevents/States"]=new JsonObject { ["Items"]=ToArray(new JsonObject { ["EmployeeNum"]=5,["LastClockStatus"]=status,["IsOpen"]=isOpen,["Until"]=null,["ClockedOut"]=clockedOut }) };
		}

		[TestMethod]
		public void WhereAnEmployeeStands_IsOneQuestion_AndTheComputersClockDecidesOnALaterClockOut() {
			ServeState(null);
			Assert.IsNull(TimeClockReads.GetStanding(5).Status);
			Assert.AreEqual("GET /clockevents/States?EmployeeNums=5",TakeAsked());
			Assert.IsNull(TimeClockReads.GetStanding(6).Status,"not in the answer: no clock event");
			foreach((string status,bool isOpen,string? clockedOut,bool isClockedIn,bool isOnBreak) in new[] { ("Home",true,(string?)null,true,false),("Lunch",true,null,true,false),("Break",true,null,false,true),
				("Lunch",false,"2020-02-05T12:00:00-08:00",false,false),("Home",false,"2999-02-05T12:00:00-08:00",true,false) })
			{
				ServeState(status,isOpen,clockedOut);
				ClockStanding clockStanding=TimeClockReads.GetStanding(5);
				Assert.AreEqual(status+" "+isClockedIn+" "+isOnBreak,clockStanding.Status+" "+clockStanding.IsClockedIn()+" "+clockStanding.IsOnBreak,status+" "+clockedOut);
			}
			ServeState("Elsewhere");
			Assert.AreEqual("invalid_answer",Assert.Throws<ApiException>(() => TimeClockReads.GetStanding(5)).Code);
		}

		#endregion Time clock

		#region Suppliers
		private static JsonObject MakeSupplier(bool hasPassword) {
			return new JsonObject { ["SupplierNum"]=6,["Name"]="Example Dental Supply",["Phone"]="(555)555-0142",["CustomerId"]="A-1",["Website"]="",["Note"]="",["UserName"]="example",["HasPassword"]=hasPassword,["ETag"]="\"1\"" };
		}

		[TestMethod]
		public void Suppliers_HaveTheirUserName_AndOnlyWhetherThereIsAPassword() {
			_api.DictAnswers["/suppliers/Shown"]=new JsonObject { ["Items"]=ToArray(MakeSupplier(hasPassword:true)) };
			Run(() => new FormSuppliers(),x => {
				Assert.AreEqual("GET /suppliers/Shown",TakeAsked());
				Assert.AreEqual("example",GetColumn(x,"UserName"));
				_status=503;
				x.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(x,null);
				Assert.AreEqual("example",GetColumn(x,"UserName"));
				Assert.AreEqual(1,_kit.ListShown.Count);
			});
			Run(() => new FormSuppliers(),x => Assert.AreEqual(DialogResult.Cancel,x.DialogResult));
			_status=200;
			Assert.IsNull(B.Suppliers.GetOneWithSignIn(6)!.Password);
			Assert.IsNull(B.Suppliers.GetOneWithSignIn(7));
			_api.DictAnswers["/suppliers/Shown"]=new JsonObject { ["Items"]=ToArray(MakeSupplier(hasPassword:false)) };
			Assert.AreEqual("",B.Suppliers.GetOneWithSignIn(6)!.Password);
		}

		///<summary>Dots stand for a password that is kept: untouched it is not sent, typed over it is, a part of them is refused, and Show asks for it.</summary>
		[TestMethod]
		public void EditSupplier_KeepsAPasswordItDoesNotKnow() {
			_api.DictAnswers["/suppliers/Shown"]=new JsonObject { ["Items"]=ToArray(MakeSupplier(hasPassword:true)) };
			_api.DictAnswers["/suppliers/6/ShowPassword"]=new JsonObject { ["Password"]="synthetic" };
			_api.DictAnswers["/suppliers/6"]=new JsonObject { ["SupplierNum"]=6,["Name"]="Example Dental Supply",["Phone"]="(555)555-0142",["CustomerId"]="A-1",["Website"]="",["Note"]="" };
			string dots="";
			string Save(Action<Form> action) {
				string body="";
				Run(() => new FormSupplierEdit { SupplierCur=B.Suppliers.GetOneWithSignIn(6) },x => {
					_api.ListAsked.Clear();
					dots=GetText(x,"textPassword");
					action(x);
					Click(x,"butSave_Click");
					body=x.DialogResult+" "+string.Join(" ",_api.ListAsked.Where(y => !y.request.StartsWith("GET ",StringComparison.Ordinal)).Select(y => y.request.Split(' ')[0]+y.body));
				});
				return body;
			}
			Assert.AreEqual("OK ",Save(x => { }));
			Assert.IsTrue(dots.Length>0 && !dots.Contains("synthetic"));
			StringAssert.Contains(Save(x => Get<Control>(x,"textNote").Text="Closed on Fridays"),"{\"Note\":\"Closed on Fridays\"}");
			StringAssert.Contains(Save(x => Get<Control>(x,"textPassword").Text="synthetic2"),"{\"Password\":\"synthetic2\"}");
			StringAssert.Contains(Save(x => Get<Control>(x,"textPassword").Text=""),"{\"Password\":\"\"}");
			string shown="";
			Assert.IsFalse(Save(x => {
				Click(x,"butShowPassword_Click");
				shown=GetText(x,"textPassword");
			}).Contains("Password\":"),"looked at, not changed");
			Assert.AreEqual("synthetic",shown);
		}
		#endregion Suppliers
	}
}

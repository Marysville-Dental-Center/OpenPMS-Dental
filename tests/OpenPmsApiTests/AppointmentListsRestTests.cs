// READS-APPT-LISTS (docs/port-notes/READS-APPT-LISTS.md): the appointments to come, the appointment of a planned one, recalls, and the monthly cards that a text names, read through the OpenPMS API.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AppointmentListsRestTests {
		private const string SERVER_TIME="2026-12-30T10:00:00-08:00";
		private readonly FakeTasksApi _api=new FakeTasksApi();
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			_kit.Server.FuncRaw=_api.Answer;
			ApiRecalls.FuncGetSessionOverride=ApiRows.FuncGetSessionOverride;//one patient's recalls are asked by the area's own reader
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments || x==ApiArea.Recalls || x==ApiArea.Ledger;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRecalls.FuncGetSessionOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private static JsonObject MakeCard(long creditCardNum,decimal chargeAmt,string? dateStop,string source="None") {
			return new JsonObject { ["CreditCardNum"]=creditCardNum,["PatNum"]=7,["CCNumberMasked"]="XXXXXXXXXXXX"+creditCardNum.ToString("0000",CultureInfo.InvariantCulture),["CCExpiration"]="2031-05-01",
				["ChargeAmt"]=chargeAmt,["DateStop"]=dateStop,["CCSource"]=source,["HasToken"]=true,["ItemOrder"]=(int)(100-creditCardNum) };
		}

		///<summary>As the program's query: charged every month, not stopped by today, and not entered in the patient portal of XWeb; in the order in which they were entered.</summary>
		[TestMethod]
		public void MonthlyCards_AreThoseStillCharged_InTheOrderTheyWereEntered() {
			string yesterday=DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			string nextYear=DateTime.Today.AddYears(1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			_api.DictAnswers["/creditcards"]=new JsonObject { ["Items"]=new JsonArray(MakeCard(12,20,null),MakeCard(11,10,nextYear),MakeCard(13,30,yesterday),MakeCard(14,0,null),MakeCard(15,40,null,"XWeb"),
				MakeCard(16,40,null,"XWebPortalLogin")) };
			string text=B.CreditCards.GetMonthlyCardsOnFile(7);
			string[] arrayCards=text.Split(", ");
			Assert.AreEqual(2,arrayCards.Length,text);
			StringAssert.EndsWith(arrayCards[0],"0011 exp:05/31");
			StringAssert.EndsWith(arrayCards[1],"0012 exp:05/31");
			Assert.AreEqual("GET /creditcards?PatNum=7",_api.ListAsked.Single().request);
		}

		///<summary>A refusal or no answer must not read as "no card".</summary>
		[TestMethod]
		public void MonthlyCards_WithoutAnAnswer_AreNoEmptyText() {
			Assert.Throws<ApiException>(() => B.CreditCards.GetMonthlyCardsOnFile(7));
		}

		private static JsonArray ToItems<T>(params T[] arrayRows) where T:B.TableBase {
			return new JsonArray(arrayRows.Select(x => (JsonNode)ApiRowValues.ToJson(ApiRowTables.Get<T>(),x)).ToArray());
		}

		///<summary>The service's date limit takes the whole of today or not, as it may: what is over by the practice's clock isn't to come. In the order of the time, as the program's query.</summary>
		[TestMethod]
		public void AppointmentsToCome_AreLaterThanNow_TheNextOneFirst() {
			DateTime dateTimeNow=PracticeClock.FromApi(DateTimeOffset.Now);
			B.Appointment Make(long aptNum,DateTime dateTime) => new B.Appointment { AptNum=aptNum,PatNum=7,AptStatus=B.ApptStatus.Scheduled,AptDateTime=dateTime,Pattern="/X/" };
			_api.DictAnswers["/appointments"]=new JsonObject { ["Items"]=ToItems(Make(1,dateTimeNow.AddDays(9)),Make(2,dateTimeNow.AddMinutes(-5)),Make(3,dateTimeNow.AddDays(2))),["Next"]=null };
			Assert.AreEqual("3,1",string.Join(",",B.Appointments.GetFutureSchedApts(7).Select(x => x.AptNum)));
			string request=_api.ListAsked.Single().request;
			StringAssert.StartsWith(request,"GET /appointments?");
			StringAssert.Contains(request,"PatNums=7");
			StringAssert.Contains(request,"AptStatus=Scheduled");
			StringAssert.Contains(request,"DateStart=");
		}

		[TestMethod]
		public void TheAppointmentOfAPlannedOne_AndRecalls_AreAskedByTheirNumbers() {
			_api.DictAnswers["/appointments"]=new JsonObject { ["Items"]=ToItems(new B.Appointment { AptNum=5,PatNum=7,NextAptNum=4,AptStatus=B.ApptStatus.Complete,Pattern="/X/" }),["Next"]=null };
			Assert.AreEqual(5,B.Appointments.GetScheduledPlannedApt(4).AptNum);
			StringAssert.Contains(_api.ListAsked.Single().request,"NextAptNum=4");
			_api.ListAsked.Clear();
			_api.DictAnswers["/recalls"]=new JsonObject { ["Items"]=ToItems(new B.Recall { RecallNum=9,PatNum=7,RecallInterval=new B.Interval(0,0,6,0) }),["Next"]=null,["ServerDateTime"]=SERVER_TIME };
			Assert.AreEqual(new B.Interval(0,0,6,0).ToInt(),B.Recalls.GetList(7).Single().RecallInterval.ToInt());
			StringAssert.Contains(_api.ListAsked.Single().request,"PatNum=7");
			Assert.AreEqual(9,B.Recalls.GetMultRecalls(new System.Collections.Generic.List<long> { 9 }).Single().RecallNum);
			StringAssert.Contains(_api.ListAsked[1].request,"RecallNums=9");
		}

		///<summary>The tag itself, or a date of the year 1, went to the patient.</summary>
		[TestMethod]
		public void DueDate_WithoutARecall_OrWithoutItsDate_WritesNothing() {
			string Fill(params DateTime[] arrayDates) {
				_api.DictAnswers["/recalls"]=new JsonObject { ["Items"]=ToItems(arrayDates.Select((x,i) => new B.Recall { RecallNum=i+1,PatNum=7,DateDue=x }).ToArray()),["Next"]=null,["ServerDateTime"]=SERVER_TIME };
				return B.Recalls.ReplaceRecall("Due: [DueDate].",new B.Patient { PatNum=7 });
			}
			DateTime date=new DateTime(2031,5,6);
			Assert.AreEqual("Due: .",Fill());
			Assert.AreEqual("Due: .",Fill(DateTime.MinValue));
			Assert.AreEqual("Due: "+date.ToShortDateString()+".",Fill(date.AddDays(-9),DateTime.MinValue,date));
		}

		[TestMethod]
		public void NothingToAskFor_AsksNothing() {
			Assert.IsNull(B.Appointments.GetScheduledPlannedApt(0));
			Assert.AreEqual(0,B.Appointments.GetFutureSchedApts(new System.Collections.Generic.List<long>()).Count);
			Assert.AreEqual(0,B.Recalls.GetList(new System.Collections.Generic.List<long>()).Count);
			Assert.AreEqual(0,B.Recalls.GetMultRecalls(new System.Collections.Generic.List<long>()).Count);
			Assert.AreEqual(0,_api.ListAsked.Count);
		}
	}
}

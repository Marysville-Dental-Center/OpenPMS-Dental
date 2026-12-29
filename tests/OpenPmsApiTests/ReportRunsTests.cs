// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): reports by runReport: the wait, Cancel, the pages, a run that is gone, too many at once, what fails and how it is said, the typed tables, and a page of a
// report that is made of them, with its export file. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReportRunsTests {
		private const string REPORT="Payments";
		private AreaKit _areaKit=null!;
		private CultureInfo _cultureInfoWas=null!;
		private readonly List<TimeSpan> _listWaits=new List<TimeSpan>();
		private readonly List<ReportProgress> _listProgress=new List<ReportProgress>();
		private readonly Queue<FakeRawAnswer> _queueAnswers=new Queue<FakeRawAnswer>();

		[TestInitialize]
		public void TestInitialize() {
			_cultureInfoWas=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
			_areaKit=new AreaKit(ApiArea.Reports);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time"),true);
			_areaKit.Server.FuncRaw=x => x.PathAndQuery.Contains("/reportruns/") && x.PathAndQuery.EndsWith("/Cancel",StringComparison.Ordinal) ? new FakeRawAnswer { Status=204 }
				: x.PathAndQuery.Contains("/report") ? _queueAnswers.Dequeue() : null;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_areaKit.Dispose();
			CultureInfo.CurrentCulture=_cultureInfoWas;
		}

		#region Answers
		private void Answers(JsonObject jsonObject) {
			_queueAnswers.Enqueue(new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) });
		}

		private void AnswersProblem(int status,string code,string title="",int retryAfter=0) {
			FakeRawAnswer fakeRawAnswer=new FakeRawAnswer { Status=status,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]=title,["status"]=status,["code"]=code }.ToJsonString()) };
			if(retryAfter>0) {
				fakeRawAnswer.DictHeaders["Retry-After"]=retryAfter.ToString(CultureInfo.InvariantCulture);
			}
			_queueAnswers.Enqueue(fakeRawAnswer);
		}

		private void AnswersState(string state,int? ahead=null,int? done=null,int? total=null) {
			JsonObject jsonObject=ReportStandIn.MakeRunState(REPORT,state);
			jsonObject["Ahead"]=ahead;
			jsonObject["Done"]=done;
			jsonObject["Total"]=total;
			Answers(jsonObject);
		}

		private static JsonObject MakePage(ReportStandInTable reportStandInTable,int skip,int take) {
			return new JsonObject { ["Table"]=reportStandInTable.Key,["Rows"]=reportStandInTable.GetRows(skip,take),["RowsNext"]=skip+take<reportStandInTable.Count ? skip+take : (int?)null };
		}

		///<summary>Payments of three types; the first has no type.</summary>
		private static ReportStandInTable MakePayments() {
			return new ReportStandInTable("PatientPayments","PayType","Date:Date","PatNum:Patient","Patient:Text","ProvNums:Provider:List","Amount:Money:Sum","PayType:Definition","IsFee:YesNo")
				.Add(new DateTime(2026,12,1),5001,"Sampleton, Alex",new long[] { 3 },120.05m,null,false)
				.Add(new DateTime(2026,12,1),5002,"Exampleson, Sam",new long[] { 3,4 },35.5m,71,false)
				.Add(new DateTime(2026,12,2),5001,"Sampleton, Alex",new long[0],-10m,71,true)
				.Add(null,5003,"Trial\tPat",new long[] { 4 },1000m,72,false);
		}

		private ReportAnswer Run(CancellationToken cancellationToken=default,ReportRunRequest? reportRunRequest=null,Action<TimeSpan>? actionWait=null) {
			ReportRuns reportRuns=new ReportRuns();
			reportRuns.ActionWait=(timeSpan,token) => {
				_listWaits.Add(timeSpan);
				actionWait?.Invoke(timeSpan);
			};
			return reportRuns.Run(REPORT,reportRunRequest??new ReportRunRequest(),cancellationToken,_listProgress.Add);
		}

		private static ReportAnswer MakeAnswer(params ReportStandInTable[] arrayTables) {
			return new ReportAnswer(ReportStandIn.ToRun(ReportStandIn.MakeRun(REPORT,arrayTables)));
		}
		#endregion Answers

		#region The run
		[TestMethod]
		public void Run_DoneAtOnce_IsOneRequest_WithWhatWasChosen() {
			Answers(ReportStandIn.MakeRun(REPORT,new[] { MakePayments() }));
			ReportAnswer reportAnswer=Run(reportRunRequest:new ReportRunRequest { DateFrom=new DateOnly(2026,12,1),DateTo=new DateOnly(2026,12,31),ProvNums=new List<long> { 0,3 },
				Options=JsonSerializer.SerializeToElement(new { ByPatient=true }) });
			Assert.AreEqual("{\"DateFrom\":\"2026-12-01\",\"DateTo\":\"2026-12-31\",\"Options\":{\"ByPatient\":true},\"ProvNums\":[0,3],\"Wait\":2}",_areaKit.GetBody().ToJsonString(),
				"What was not chosen, all clinics here, is left out.");
			CollectionAssert.AreEqual(new[] { "POST /reports/Payments/Run" },_areaKit.TakeRequests());
			Assert.AreEqual(4,reportAnswer.GetTable("PatientPayments").Rows.Count);
			Assert.AreEqual(new DateTime(2026,12,28,9,12,0),reportAnswer.DateTimeAsOf);
			Assert.AreEqual(0,_listWaits.Count);
		}

		[TestMethod]
		public void Run_ALongOne_IsAskedForAgain_AndSaysHowFarItIs() {
			AnswersState("Queued",ahead:3);
			AnswersState("Running",done:4,total:31);
			AnswersState("Running",done:30,total:31);
			Answers(ReportStandIn.MakeRun(REPORT,new[] { MakePayments() }));
			Run();
			CollectionAssert.AreEqual(new[] { "POST /reports/Payments/Run","GET /reportruns/run-7f3a?Wait=2","GET /reportruns/run-7f3a?Wait=2","GET /reportruns/run-7f3a?Wait=2" },_areaKit.TakeRequests());
			CollectionAssert.AreEqual(new[] { "Reading 0/0","Waiting 0/0","Reading 4/31","Reading 30/31" },_listProgress.Select(x => x.Step+" "+x.Done+"/"+x.Total).ToArray());
			StringAssert.EndsWith(_listProgress[1].GetText()," 3");
		}

		[TestMethod]
		public void Run_EveryPageOfEveryTableIsFetched_TheRowsStayInTheirOrder() {
			ReportStandInTable reportStandInTable=new ReportStandInTable("Rows","","PatNum:Patient","Amount:Money:Sum");
			for(int i=0;i<7;i++) {
				reportStandInTable.Add(5000+i,1.25m);
			}
			Answers(ReportStandIn.MakeRun(REPORT,new[] { MakePayments(),reportStandInTable },countFirst:4));
			Answers(MakePage(reportStandInTable,4,2));
			Answers(MakePage(reportStandInTable,6,2));
			ReportAnswer reportAnswer=Run();
			CollectionAssert.AreEqual(new[] { "POST /reports/Payments/Run","GET /reportruns/run-7f3a/Rows?Table=Rows&After=4","GET /reportruns/run-7f3a/Rows?Table=Rows&After=6" },_areaKit.TakeRequests());
			CollectionAssert.AreEqual(Enumerable.Range(5000,7).Select(x => (long)x).ToArray(),reportAnswer.GetTable("Rows").Rows.Select(x => x.GetNum("PatNum")).ToArray());
			Assert.AreEqual(8.75m,reportAnswer.GetTable("Rows").GetSum("Amount"));
			CollectionAssert.AreEqual(new[] { "8/11","10/11" },_listProgress.Where(x => x.Step==ReportProgressStep.FetchingRows).Select(x => x.Done+"/"+x.Total).ToArray());
		}

		[TestMethod]
		public void Run_GoneBetweenTwoPages_RunsAgain_WithAllRowsFromTheNewRun() {
			ReportStandInTable tableOld=new ReportStandInTable("Rows","","PatNum:Patient").Add(1).Add(2).Add(3);
			ReportStandInTable tableNew=new ReportStandInTable("Rows","","PatNum:Patient").Add(4).Add(5);
			Answers(ReportStandIn.MakeRun(REPORT,new[] { tableOld },countFirst:2));
			AnswersProblem(404,"run_gone","The run is gone.");
			Answers(ReportStandIn.MakeRun(REPORT,new[] { tableNew },runId:"run-2"));
			CollectionAssert.AreEqual(new long[] { 4,5 },Run().GetTable("Rows").Rows.Select(x => x.GetNum("PatNum")).ToArray());
			//Each time: said after the third, not tried without end. One that another window of the same user cancelled is the same.
			_areaKit.TakeRequests();
			AnswersState("Running");
			AnswersProblem(404,"run_gone","The run is gone.");
			AnswersState("Cancelled");
			AnswersState("Cancelled");
			Assert.AreEqual("run_gone",Assert.ThrowsExactly<ApiException>(() => Run()).Code);
			Assert.AreEqual(3,_areaKit.TakeRequests().Count(x => x.StartsWith("POST",StringComparison.Ordinal)));
		}

		[TestMethod]
		public void Run_TooManyAtOnce_WaitsAsLongAsItIsTold_ThenAsksAgain() {
			AnswersProblem(429,"too_many_runs","Too many reports.",retryAfter:7);
			AnswersProblem(429,"too_many_runs","Too many reports.",retryAfter:3600);
			Answers(ReportStandIn.MakeRun(REPORT,new[] { MakePayments() }));
			Run();
			CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(7),TimeSpan.FromSeconds(30) },_listWaits);
			Assert.AreEqual(2,_listProgress.Count(x => x.Step==ReportProgressStep.Waiting));
		}

		[TestMethod]
		public void Cancel_WhileItRuns_EndsItAtTheService_AndNothingMoreIsAsked() {
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			AnswersState("Running",done:1,total:9);
			Assert.Throws<OperationCanceledException>(() => Run(cancellationTokenSource.Token,actionWait:x => cancellationTokenSource.Cancel()));
			Assert.IsTrue(SpinWait.SpinUntil(() => _areaKit.Server.GetRequests().Count==2,TimeSpan.FromSeconds(20)));
			CollectionAssert.AreEqual(new[] { "POST /reports/Payments/Run","POST /reportruns/run-7f3a/Cancel" },_areaKit.TakeRequests());
		}

		[TestMethod]
		public void Run_ThatFailed_SaysWhatToDo() {
			string GetMessage(string code,int? rowCount) {
				JsonObject jsonObject=ReportStandIn.MakeRunState(REPORT,"Failed");
				jsonObject["Error"]=new JsonObject { ["Code"]=code,["RowCount"]=rowCount };
				Answers(jsonObject);
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => Run());
				Assert.AreEqual(code,apiException.Code);
				return apiException.Message;
			}
			StringAssert.Contains(GetMessage("timed_out",null),"Choose a shorter period");
			StringAssert.Contains(GetMessage("too_large",234567),"too many rows (234,567). Choose a shorter period");
			StringAssert.Contains(GetMessage("report_failed",null),"could not be made");
			StringAssert.Contains(GetMessage("something_newer",null),"could not be made");
			AnswersProblem(503,"audit_unavailable","The audit trail can't be recorded now.");
			Assert.AreEqual("audit_unavailable",Assert.Throws<ApiException>(() => Run()).Code,"Nothing was run, and nothing is shown.");
		}

		[TestMethod]
		public void Run_AnAnswerThatDoesNotHoldTogether_IsNotShown() {
			void AssertRefused(string what,Action<JsonObject> actionSpoil) {
				JsonObject jsonObject=ReportStandIn.MakeRun(REPORT,new[] { MakePayments() });
				actionSpoil(jsonObject);
				Answers(jsonObject);
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => Run(),what);
				Assert.AreEqual("invalid_answer",apiException.Code,what);
				Assert.IsFalse(apiException.Message.Contains("Sampleton"),"A reason quotes no value.");
			}
			JsonObject Table(JsonObject x) => x["Tables"]![0]!.AsObject();
			AssertRefused("a row less than counted",x => Table(x)["Rows"]!.AsArray().RemoveAt(3));
			AssertRefused("a row with a value less",x => Table(x)["Rows"]![0]!.AsArray().RemoveAt(6));
			AssertRefused("a text for money",x => Table(x)["Rows"]![0]![4]="Sampleton");
			AssertRefused("a date that is none",x => Table(x)["Rows"]![0]![0]="Sampleton");
			AssertRefused("a list that is none",x => Table(x)["Rows"]![0]![3]=3);
			AssertRefused("a group that is not that of its rows",x => Table(x)["Groups"]![0]!["Count"]=2);
			AssertRefused("a group without its sum",x => Table(x)["Groups"]![1]!["Sums"]=new JsonObject());
			AssertRefused("pages that do not go on",x => Table(x)["RowsNext"]=0);
			AssertRefused("a state that is not known",x => x["State"]="Newer");
		}

		[TestMethod]
		public void Values_AreTyped_AndWhatIsUnknownIsAText() {
			ReportStandInTable reportStandInTable=new ReportStandInTable("Rows","","Name:Text","Day:Date","At:DateTime","Clock:Time","Part:Percent","Many:Count","Newer:Something","Key:NewRecord","Birthdate:Date:Masked")
				.Add("Example",new DateTime(2026,2,28),new DateTime(2026,2,28,8,5,0),"14:30:00",12.5m,3,"free",44,null).Add(null,null,null,null,null,null,null,null,null);
			ReportAnswerTable reportAnswerTable=MakeAnswer(reportStandInTable).GetTable("Rows");
			ReportAnswerRow reportAnswerRow=reportAnswerTable.Rows[0];
			CollectionAssert.AreEqual(new object[] { "Example",new DateTime(2026,2,28),new DateTime(2026,2,28,8,5,0),new TimeSpan(14,30,0),12.5m,3L,"free",44L },
				new[] { "Name","Day","At","Clock","Part","Many","Newer","Key" }.Select(x => reportAnswerRow.GetValue(x)).ToArray());
			ReportAnswerRow reportAnswerRowNull=reportAnswerTable.Rows[1];
			Assert.AreEqual("",reportAnswerRowNull.GetText("Name"));
			Assert.AreEqual(DateTime.MinValue,reportAnswerRowNull.GetDate("Day"));
			Assert.AreEqual(0,reportAnswerRowNull.GetNum("Key"));
			Assert.IsTrue(reportAnswerRowNull.IsNull("Many"));
			Assert.AreEqual("xx/xx/xxxx",ReportAnswerRow.GetMask(reportAnswerTable.GetColumn("Birthdate")));
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => reportAnswerRow.GetText("Other")).Code);
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => MakeAnswer().GetTable("Rows")).Code);
		}
		#endregion The run

		#region A page
		///<summary>The same rows from a query's table, as every report was, and from an answer: the same lines in the file, the same page.</summary>
		[TestMethod]
		public void ReportComplex_FromAnAnswer_IsTheSameFileAndPage_AsFromAQuery() {
			Dictionary<long,string> dictNames=new Dictionary<long,string> { { 0,"Income Transfer" },{ 71,"Check" },{ 72,"Cash" } };
			DataTable dataTable=new DataTable();
			dataTable.Columns.Add("Date",typeof(DateTime));
			dataTable.Columns.Add("Patient");
			dataTable.Columns.Add("provs");
			dataTable.Columns.Add("amt",typeof(double));
			dataTable.Columns.Add("PayType",typeof(long));
			dataTable.Rows.Add(new DateTime(2026,12,1),"Sampleton, Alex","DR3",120.05,0);
			dataTable.Rows.Add(new DateTime(2026,12,1),"Exampleson, Sam","DR3,DR4",35.5,71);
			dataTable.Rows.Add(new DateTime(2026,12,2),"Sampleton, Alex","",-10,71);
			dataTable.Rows.Add(DBNull.Value,"Trial\tPat","DR4",1000,72);
			ReportComplex reportOld=MakeReport();
			QueryObject queryObject=reportOld.AddQuery(dataTable,"Patient Payments","PayType",SplitByKind.Definition,2,true,dictNames,new System.Drawing.Font("Tahoma",9));
			queryObject.AddColumn("Date",90,FieldValueType.Date);
			queryObject.AddColumn("Paying Patient",270);
			queryObject.AddColumn("Provider",90);
			queryObject.AddColumn("Amount",120,FieldValueType.Number);
			queryObject.AddGroupSummaryField("Total Patient Payments:","Amount","amt",SummaryOperation.Sum,new List<int> { 2 },System.Drawing.Color.Black,new System.Drawing.Font("Tahoma",9),0,20);
			ReportAnswerTable reportAnswerTable=MakeAnswer(MakePayments()).GetTable("PatientPayments");
			ReportComplex reportNew=MakeReport();
			queryObject=reportNew.AddQuery(reportAnswerTable,"Patient Payments",SplitByKind.Definition,2,true,dictNames,new System.Drawing.Font("Tahoma",9));
			queryObject.AddColumn("Date",90,"Date",FieldValueType.Date);
			queryObject.AddColumn("Paying Patient",270,"Patient");
			queryObject.AddColumn("Provider",90,x => string.Join(",",x.GetNums("ProvNums").Select(y => "DR"+y)));
			queryObject.AddColumn("Amount",120,"Amount",FieldValueType.Number);
			queryObject.AddGroupSummaryField("Total Patient Payments:","Amount",reportAnswerTable.GetSum("Amount"),System.Drawing.Color.Black,new System.Drawing.Font("Tahoma",9),0,20);
			(string file,string pages) printedOld=ReportPages.Print(reportOld);
			(string file,string pages) printedNew=ReportPages.Print(reportNew);
			StringAssert.Contains(printedOld.file,"Income Transfer\r\nDate\tPaying Patient\tProvider\tAmount\r\n12/1/2026\tSampleton, Alex\tDR3\t120.05\r\n \t \t \t120.05\t\r\nCheck\r\n");
			Assert.AreEqual(printedOld.file,printedNew.file);
			Assert.AreEqual(printedOld.pages,printedNew.pages);
			Assert.AreNotEqual("",printedNew.pages);
		}

		[TestMethod]
		public void ReportComplex_TheSumsAreThoseOfTheAnswer_AndWhatIsHiddenIsShownSo() {
			JsonObject jsonObject=ReportStandIn.MakeRun(REPORT,new[] { new ReportStandInTable("Rows","","Patient:Text","Birthdate:Date:Masked","Amount:Money:Sum").Add("Sampleton, Alex",null,10.01m) });
			jsonObject["Tables"]![0]!["Sums"]!["Amount"]=10.02m;//by the stored values; a cent from the sum of what is printed
			ReportAnswerTable reportAnswerTable=new ReportAnswer(ReportStandIn.ToRun(jsonObject)).GetTable("Rows");
			ReportComplex reportComplex=MakeReport();
			QueryObject queryObject=reportComplex.AddQuery(reportAnswerTable,"All");
			queryObject.AddColumn("Name",200,"Patient");
			queryObject.AddColumn("Birthdate",90,"Birthdate",FieldValueType.Date);
			queryObject.AddColumn("Amount",90,"Amount",FieldValueType.Number);
			Assert.AreEqual("All\r\nName\tBirthdate\tAmount\r\nSampleton, Alex\txx/xx/xxxx\t10.01\r\n \t \t10.02\t\r\n",ReportPages.Print(reportComplex).file);
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => queryObject.AddColumn("Other",90,"Patient",FieldValueType.Number)).Code,"A column of numbers without its sum.");
		}

		private static ReportComplex MakeReport() {
			ReportComplex reportComplex=new ReportComplex(true,false);
			reportComplex.AddTitle("Title","Payments");
			reportComplex.AddPageNum();
			return reportComplex;
		}
		#endregion A page

		[TestMethod]
		public void AsOf_SaysWhen_AndThatItIsFromACopy() {
			JsonObject jsonObject=ReportStandIn.MakeRun(REPORT,new[] { MakePayments() });
			Assert.AreEqual("12/28/2026 9:12 AM",new ReportAnswer(ReportStandIn.ToRun(jsonObject)).GetAsOfText().Replace('\u202f',' '));
			jsonObject["Used"]!["IsCopy"]=true;
			StringAssert.Contains(new ReportAnswer(ReportStandIn.ToRun(jsonObject)).GetAsOfText(),"from a copy of the database");
		}

		[TestMethod]
		public void IsByApi_OnlyWithTheAreaOn_AndOnlyTheReportsOfThisBuild() {
			Assert.IsFalse(ReportRuns.IsByApi("ODSomethingElse"));
			ApiRouting.FuncIsReadRoutedOverride=null;
			foreach(string report in ReportRuns.ReportsInThisBuild) {
				Assert.IsFalse(ReportRuns.IsByApi("OD"+report),"Switched off: read from the database, and the program writes its line in the Audit Trail.");
			}
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			foreach(string report in ReportRuns.ReportsInThisBuild) {
				Assert.IsTrue(ReportRuns.IsByApi("OD"+report) && ReportRuns.IsByApi(report));
			}
			foreach(string entry in new[] { "ODToday","ODYesterday","ODThisMonth","ODLastMonth","ODThisYear","ODMoreOptions","ODProviderPayrollSummary","ODProviderPayrollDetailed","ODNetProdDetailDaily" }) {
				Assert.IsTrue(ReportRuns.IsByApi(entry),"An entry of the menu that opens a report of another name: "+entry);
			}
		}
	}
}

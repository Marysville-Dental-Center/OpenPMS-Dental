// API-READS (docs/specs/api-reads.md, section 3.5): the lines of the Audit Trail and of the audit buttons, read with getAuditTrail and getRecordAuditTrail: the filters, the pages, the order,
// what each kind of record sends, and that nothing is written. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AuditTrailTests {
		private AreaKit _areaKit=null!;
		///<summary>The lines that the server has, newest first.</summary>
		private readonly List<JsonObject> _listLines=new List<JsonObject>();
		private FakeRawAnswer? _fakeRawAnswer;

		[TestInitialize]
		public void TestInitialize() {
			_areaKit=new AreaKit(ApiArea.Security);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Security;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time"),true);
			_areaKit.Server.FuncRaw=x => x.PathAndQuery.Contains("/audit/trail") ? _fakeRawAnswer??Answer(x.PathAndQuery) : null;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_areaKit.Dispose();
		}

		///<summary>A page as the service answers it: After is the number of the last line that the client has.</summary>
		private FakeRawAnswer Answer(string pathAndQuery) {
			Dictionary<string,string> dictQuery=pathAndQuery.Split('?')[1].Split('&').Select(x => x.Split('=')).ToDictionary(x => x[0],x => Uri.UnescapeDataString(x[1]));
			int start=dictQuery.TryGetValue("After",out string? after) ? _listLines.FindIndex(x => x["SecurityLogNum"]!.ToString()==after)+1 : 0;
			List<JsonObject> listPage=_listLines.Skip(start).Take(int.Parse(dictQuery["Limit"])).ToList();
			bool isMore=start+listPage.Count<_listLines.Count;
			JsonObject jsonObject=new JsonObject {
				["Items"]=new JsonArray(listPage.Select(x => JsonNode.Parse(x.ToJsonString())).ToArray()),
				["Next"]=isMore ? (JsonNode?)listPage.Last()["SecurityLogNum"]!.ToString() : null,
				["ServerDateTime"]="2026-12-27T09:00:00-08:00",
			};
			return new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
		}

		private JsonObject AddLine(long securityLogNum,string permType="Setup",string logSource="None",long? userNum=7,string? userName="Example",long? patNum=null,string? patientName=null,
			string? dateService=null)
		{
			JsonObject jsonObject=new JsonObject { ["SecurityLogNum"]=securityLogNum,["LogDateTime"]="2026-12-26T10:15:00-08:00",["PermType"]=permType,["LogText"]="Line "+securityLogNum,
				["UserNum"]=userNum,["UserName"]=userName,["PatNum"]=patNum,["PatientName"]=patientName,["CompName"]="WORKSTATION-1",["FKey"]=0,["LogSource"]=logSource,
				["DateTPrevious"]=null,["DateService"]=dateService };
			_listLines.Add(jsonObject);
			return jsonObject;
		}

		private static B.AuditTrailFilter MakeFilter(int rows=100) {
			return new B.AuditTrailFilter { DateFrom=new DateTime(2026,12,17),DateTo=new DateTime(2026,12,27),Rows=rows };
		}

		#region The Audit Trail
		[TestMethod]
		public void GetTrail_NoFilter_IsLeftOut_AndEachFilterIsSentByName() {
			B.AuditTrails.GetTrail(MakeFilter());
			CollectionAssert.AreEqual(new[] { "GET /audit/trail?DateFrom=2026-12-17&DateTo=2026-12-27&Limit=100" },_areaKit.TakeRequests(),"All users, permissions, sources and patients are no filter.");
			B.AuditTrailFilter filter=MakeFilter(rows:25);
			filter.UserNum=0;
			filter.LogSource=B.LogSources.None;
			B.AuditTrails.GetTrail(filter);
			CollectionAssert.AreEqual(new[] { "GET /audit/trail?DateFrom=2026-12-17&DateTo=2026-12-27&UserNum=0&LogSource=None&Limit=25" },_areaKit.TakeRequests(),
				"\"None\" is the lines without a user, and without a source.");
			filter=MakeFilter();
			filter.PatNum=5001;
			filter.PermType=B.EnumPermType.RxCreate;
			filter.UserNum=9;
			filter.LogSource=B.LogSources.eRx;
			filter.DatePreviousFrom=new DateTime(2026,12,1);
			filter.DatePreviousTo=new DateTime(2026,12,2);
			B.AuditTrails.GetTrail(filter);
			CollectionAssert.AreEqual(new[] { "GET /audit/trail?DateFrom=2026-12-17&DateTo=2026-12-27&DatePreviousFrom=2026-12-01&DatePreviousTo=2026-12-02&PatNum=5001&PermType=RxCreate"
				+"&UserNum=9&LogSource=eRx&Limit=100" },_areaKit.TakeRequests());
		}

		[TestMethod]
		public void GetTrail_AsManyLinesAsAskedFor_PageByPage_OldestFirst() {
			for(int i=2600;i>0;i--) {
				AddLine(i);
			}
			List<B.AuditLine> listAuditLines=B.AuditTrails.GetTrail(MakeFilter(rows:1200));
			Assert.AreEqual(1200,listAuditLines.Count);
			Assert.AreEqual("Line 1401",listAuditLines.First().LogText);
			Assert.AreEqual("Line 2600",listAuditLines.Last().LogText,"The window scrolls to the end: the newest.");
			CollectionAssert.AreEqual(new[] { "GET /audit/trail?DateFrom=2026-12-17&DateTo=2026-12-27&Limit=1000",
				"GET /audit/trail?DateFrom=2026-12-17&DateTo=2026-12-27&Limit=200&After=1601" },_areaKit.TakeRequests());
			Assert.AreEqual(2600,B.AuditTrails.GetTrail(MakeFilter(rows:0)).Select(x => x.LogText).Distinct().Count(),"An empty box is all of them.");
			Assert.AreEqual(3,_areaKit.TakeRequests().Count);
		}

		[TestMethod]
		public void GetTrail_ANameThatTheProgramDoesNotKnow_IsShown_AndSoIsAnUnknownUser() {
			AddLine(4,permType:"SomethingNewer",logSource:"SomewhereNewer",userNum:99,userName:null,patNum:5001,patientName:"Example, Pat");
			AddLine(3,permType:"ChartModule",userNum:null,userName:null,patNum:5002);
			List<B.AuditLine> listAuditLines=B.AuditTrails.GetTrail(MakeFilter());
			B.AuditLine auditLine=listAuditLines[1];
			Assert.AreEqual(new DateTime(2026,12,26,10,15,0),auditLine.LogDateTime);
			Assert.IsNull(auditLine.UserName);
			Assert.AreEqual(99L,auditLine.UserNum);
			GridRow gridRow=B.AuditTrailGrid.MakeRow(auditLine,"Unknown(99)");
			string[] arrayTexts=gridRow.Cells.Select(x => x.Text).ToArray();
			CollectionAssert.AreEqual(new[] { "5001-Example, Pat","Unknown(99)","SomethingNewer","WORKSTATION-1","Line 4","SomewhereNewer","" },arrayTexts.Skip(2).ToArray());
			Assert.AreEqual("5002-",listAuditLines[0].PatientText);
			Assert.AreEqual(0L,listAuditLines[0].UserNum);
			Assert.AreEqual("ChartModuleViewed",B.AuditTrailGrid.MakeRow(listAuditLines[0],"").Cells[4].Text);
		}

		[TestMethod]
		public void GetTrail_ThatCannotBeRecorded_ShowsNoLineAndSaysWhy_AndNoWayWritesALineOfItsOwn() {
			Assert.IsTrue(B.AuditTrails.IsOpeningRecordedByApi(),"Opening the window is recorded by the API.");
			_fakeRawAnswer=new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Service Unavailable\",\"status\":503,\"code\":\"audit_unavailable\",\"detail\":\"The audit trail can't be recorded now.\"}") };
			ApiException apiException=Assert.Throws<ApiException>(() => B.AuditTrails.GetTrail(MakeFilter()));
			Assert.AreEqual("audit_unavailable",apiException.Code);
			Assert.IsTrue(_areaKit.TakeRequests().All(x => x.StartsWith("GET /audit/trail?",StringComparison.Ordinal)));
			ApiRouting.FuncIsReadRoutedOverride=null;
			Assert.AreEqual(ApiRouting.AreasReadInThisBuild.Contains(ApiArea.Security),B.AuditTrails.IsOpeningRecordedByApi());
		}

		[TestMethod]
		public void APrint_IsEnteredByTheApi_WhenTheTrailGoesThroughIt() {
			List<ApiCall> listApiCalls=new List<ApiCall>();
			SecurityCalls.FuncAnswerOverride=x => {
				lock(listApiCalls) {
					listApiCalls.Add(x);
				}
				return null;
			};
			try {
				B.PrintLog.Write(B.PrintedItem.OfRecord(B.PrintedKind.Statement,12,34,new DateTime(2026,1,5)));
				B.PrintLog.Write(B.PrintedItem.OfRecord(B.PrintedKind.Statement,0,34));//a fault of the caller: nothing is sent, and nobody is stopped
				B.PrintLog.Write(B.PrintedItem.NotInApi("User Query printed"));
				B.PrintLog.Write(null);
				Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => ApiConnection.PrintLogs.CountQueued()==0,TimeSpan.FromSeconds(30)));
			}
			finally {
				SecurityCalls.FuncAnswerOverride=null;
			}
			ApiCall apiCall=listApiCalls.Single();
			Assert.AreEqual("POST /audit/trail/Printing",apiCall.Operation.Method+" "+apiCall.Operation.PathTemplate);
			Assert.AreEqual("{\"Kind\":\"Statement\",\"Action\":\"Printed\",\"StatementNum\":12}",((System.Text.Json.Nodes.JsonObject)apiCall.Body!).ToJsonString());
			Assert.AreNotEqual("",apiCall.IdempotencyKey??"");
		}
		#endregion The Audit Trail

		#region One record
		[TestMethod]
		public void GetRecord_EachKindSendsWhatItHas_AndNeverA0() {
			string[] Requests(B.AuditRecordKind auditRecordKind,long patNum,long key) {
				B.AuditTrails.GetRecord(auditRecordKind,patNum,key);
				return _areaKit.TakeRequests().ToArray();
			}
			CollectionAssert.AreEqual(new[] { "GET /audit/trail/Record?Kind=Appointment&PatNum=5001&Key=31&Limit=1000" },Requests(B.AuditRecordKind.Appointment,5001,31));
			CollectionAssert.AreEqual(new[] { "GET /audit/trail/Record?Kind=Prescription&PatNum=5001&Key=32&Limit=1000" },Requests(B.AuditRecordKind.Prescription,5001,32));
			CollectionAssert.AreEqual(new[] { "GET /audit/trail/Record?Kind=ChartLetter&PatNum=5001&Key=33&Limit=1000" },Requests(B.AuditRecordKind.ChartLetter,5001,33));
			CollectionAssert.AreEqual(new[] { "GET /audit/trail/Record?Kind=OrthoChart&PatNum=5001&Limit=1000" },Requests(B.AuditRecordKind.OrthoChart,5001,0));
			CollectionAssert.AreEqual(new[] { "GET /audit/trail/Record?Kind=Document&Key=34&Limit=1000" },Requests(B.AuditRecordKind.Document,0,34));
			CollectionAssert.AreEqual(new[] { "GET /audit/trail/Record?Kind=ProcedureCode&Key=35&Limit=1000" },Requests(B.AuditRecordKind.ProcedureCode,0,35));
			CollectionAssert.AreEqual(new[] { "GET /audit/trail/Record?Kind=EhrMeasureEvent&Limit=1000" },Requests(B.AuditRecordKind.EhrMeasureEvent,0,0));
			Assert.AreEqual(0,Requests(B.AuditRecordKind.ProcedureCode,0,0).Length,"A record that isn't saved yet has no lines.");
			foreach(B.AuditRecordKind auditRecordKind in Enum.GetValues(typeof(B.AuditRecordKind))) {
				Assert.IsTrue(B.AuditTrails.GetPermissions(auditRecordKind).Count>0,auditRecordKind.ToString());
			}
		}

		[TestMethod]
		public void GetRecord_OrthoChart_TheDateOfServiceComesFromTheService() {
			AddLine(9,permType:"PatientFieldEdit",patNum:5001);
			AddLine(8,permType:"OrthoChartEditFull",patNum:5001,dateService:"2026-11-02");
			AddLine(7,permType:"OrthoChartEditFull",patNum:5001);
			List<B.AuditLine> listAuditLines=B.AuditTrails.GetRecord(B.AuditRecordKind.OrthoChart,5001,0);
			CollectionAssert.AreEqual(new[] { DateTime.MinValue,new DateTime(2026,11,2),DateTime.MinValue },listAuditLines.Select(x => x.DateService).ToArray());
			CollectionAssert.AreEqual(new[] { "Line 7","Line 8","Line 9" },listAuditLines.Select(x => x.LogText).ToArray());
		}
		#endregion One record
	}
}

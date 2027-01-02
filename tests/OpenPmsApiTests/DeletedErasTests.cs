// ERA-AGAIN (docs/specs/deleted-era-again.md, sections 2 and 3): the list of the deleted ERAs from both of the server's sources, Import Again, and the question before an ERA is deleted whose claims are still open.
// Fictional payers and amounts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DeletedErasTests {
		private static readonly DateTimeOffset _now=new DateTimeOffset(2027,1,1,18,0,0,TimeSpan.Zero);
		private FakeApiServer _fakeApiServer=null!;
		private FakeClearinghouseApi _fake=null!;
		private ApiTransport _apiTransport=null!;
		private ClearinghouseApiClient _client=null!;

		[TestInitialize]
		public void Initialize() {
			_fake=new FakeClearinghouseApi();
			_fakeApiServer=ApiTestKit.StartServer();
			_fakeApiServer.Clearinghouse=_fake;
			_apiTransport=ApiTestKit.CreateTransport(_fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			_client=new ClearinghouseApiClient(() => apiSession);
		}

		[TestCleanup]
		public void Cleanup() {
			ClearinghouseApiClient.FuncIsImportAgainServedOverride=null;
			_apiTransport.Dispose();
			_fakeApiServer.Dispose();
		}

		///<summary>A server of 1.1, with both sources.</summary>
		private void Serve() {
			_fake.IsImportAgainServed=true;
			_fake.IsImportAgainOfConnectorsServed=true;
			ClearinghouseApiClient.FuncIsImportAgainServedOverride=() => true;
		}

		private List<RecordedRequest> GetRequests(string method,string pathStart) {
			return _fakeApiServer.GetRequests().Where(x => x.Method==method && x.PathAndQuery.StartsWith("/api/v1"+pathStart,StringComparison.Ordinal)).ToList();
		}

		private static ClearinghouseReport MakeReport(long reportNum,int daysAgo,int deletedEras,string state="Acknowledged") {
			return new ClearinghouseReport { ReportNum=reportNum,State=state,Type="Remittance835",DateTimeAvailable=_now.AddDays(-daysAgo),DeletedEras=deletedEras,PayerNum=3,TraceNumber="TRACE-"+reportNum,PaymentAmount=250.5m };
		}

		private static ClearinghouseConnectorReport MakeConnectorReport(long reportNum,int daysAgo,int deletedEras,params ClearinghouseConnectorPayment[] arrayPayments) {
			return new ClearinghouseConnectorReport { ReportNum=reportNum,ConnectorName="Example Connector",State="Imported",Type="Remittance835",DateTimeMade=_now.AddDays(-daysAgo),DeletedEras=deletedEras,
				Payments=arrayPayments.Length==0 ? null : arrayPayments.ToList() };
		}

		[TestMethod]
		public void List_BothSources_OnlyTheDeleted_NewestFirst() {
			Serve();
			_fake.ListPayers.Add(new ClearinghousePayer { PayerNum=3,Name="Sample Dental Plan",PayerIds=new List<string> { "77777" } });
			_fake.ListReports.AddRange(new[] { MakeReport(1,5,1),MakeReport(2,4,0),MakeReport(3,91,1),MakeReport(4,1,1,"Waiting") });
			_fake.ListConnectorReports.Add(MakeConnectorReport(1,2,1,new ClearinghouseConnectorPayment { PayerName="Example Mutual",TraceNumber="C-1",Amount=100,IsCredit=true },
				new ClearinghouseConnectorPayment { PayerName="Example Mutual",TraceNumber="C-2",Amount=30,IsCredit=false }));
			_fake.ListConnectorReports.Add(MakeConnectorReport(2,9,1));
			_fake.ListConnectorReports.Add(MakeConnectorReport(3,1,0));
			DeletedEraList deletedEraList=DeletedEras.Read(_client,_now,x => true);
			Assert.AreEqual("",deletedEraList.Problem);
			CollectionAssert.AreEqual(new[] { "True 1 Example Mutual C-1, C-2 70","False 1 Sample Dental Plan TRACE-1 250.5","True 2 Example Connector  " },
				deletedEraList.ListRows.Select(x => x.IsOfConnector+" "+x.ReportNum+" "+x.CarrierName+" "+x.TraceNumber+" "+x.Amount?.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray());
			StringAssert.Contains(GetRequests("GET","/clearinghouse/connectors").Single().PathAndQuery,"DecidedDays=90");
		}

		[TestMethod]
		public void List_MoreThanOnePage_IsReadToTheEnd() {
			Serve();
			for(int i=1;i<=ClearinghouseApiClient.ReportPageSize+1;i++) {
				_fake.ListReports.Add(MakeReport(i,1,i==ClearinghouseApiClient.ReportPageSize+1 ? 1 : 0));
			}
			Assert.AreEqual(ClearinghouseApiClient.ReportPageSize+1,DeletedEras.Read(_client,_now,x => true).ListRows.Single().ReportNum);
		}

		///<summary>A server of 1.0.0 would refuse the parameters, so it is asked for nothing.</summary>
		[TestMethod]
		public void List_AnOlderServer_IsSaid_AndAskedNothing() {
			ClearinghouseApiNotServedException ex=Assert.ThrowsExactly<ClearinghouseApiNotServedException>(() => DeletedEras.Read(_client,_now,x => true));
			Assert.AreEqual(DeletedEras.TextNotServed,ex.Message);
			Assert.AreEqual(0,GetRequests("GET","/clearinghouse/").Count);
		}

		///<summary>Each source by the permission that the specification names for its list, and the other is said.</summary>
		[TestMethod]
		public void List_WithoutThePermissionForOneSource_HasTheOther_AndSaysSo() {
			Serve();
			_fake.ListReports.Add(MakeReport(1,5,1));
			_fake.ListConnectorReports.Add(MakeConnectorReport(2,2,1));
			DeletedEraList deletedEraList=DeletedEras.Read(_client,_now,x => x==EnumPermType.ClaimSend);
			Assert.AreEqual(1,deletedEraList.ListRows.Single().ReportNum);
			StringAssert.StartsWith(deletedEraList.NotListed,"Not listed: ERAs of the clearinghouse connectors (needs Setup");
			Assert.AreEqual("",deletedEraList.Problem);
			Assert.AreEqual(0,GetRequests("GET","/clearinghouse/connectors").Count);
			Assert.AreEqual(2,DeletedEras.Read(_client,_now,x => x==EnumPermType.Setup).ListRows.Single().ReportNum);
			Assert.AreEqual("",DeletedEras.Read(_client,_now,x => true).NotListed);
		}

		///<summary>An empty list must not stand for one that could not be read.</summary>
		[TestMethod]
		public void List_OneSourceRefused_TheOtherIsShown_AndItIsSaid() {
			Serve();
			_fake.IsReportsForbidden=true;
			_fake.ListConnectorReports.Add(MakeConnectorReport(1,2,1));
			DeletedEraList deletedEraList=DeletedEras.Read(_client,_now,x => true);
			Assert.AreEqual(1,deletedEraList.ListRows.Count);
			Assert.AreNotEqual("",deletedEraList.Problem);
		}

		[TestMethod]
		public void ImportAgain_AsksTheSourceItCameFrom_AndOnceBackItIsSaid() {
			Serve();
			_fake.ListReports.Add(MakeReport(1,5,1));
			_fake.ListConnectorReports.Add(MakeConnectorReport(1,2,1));
			List<DeletedEraRow> listRows=DeletedEras.Read(_client,_now,x => true).ListRows;
			DeletedEraRow deletedEraRow=listRows.Single(x => !x.IsOfConnector);
			DeletedEraRow deletedEraRowConnector=listRows.Single(x => x.IsOfConnector);
			Assert.IsTrue(DeletedEras.ImportAgain(_client,deletedEraRow));
			RecordedRequest recordedRequest=GetRequests("POST","/clearinghouse/").Single();
			StringAssert.EndsWith(recordedRequest.PathAndQuery,"/clearinghouse/reports/1/Acknowledge");
			Assert.AreEqual("{\"ImportAgain\":true}",recordedRequest.Body);
			Assert.IsTrue(DeletedEras.ImportAgain(_client,deletedEraRowConnector));
			recordedRequest=GetRequests("POST","/clearinghouse/").Last();
			StringAssert.EndsWith(recordedRequest.PathAndQuery,"/clearinghouse/connectors/reports/1/Decide");
			Assert.AreEqual("{\"Decision\":\"Import\"}",recordedRequest.Body);
			_fake.ListReports[0].DeletedEras=0;//the server has imported it
			Assert.AreEqual(0,DeletedEras.Read(_client,_now,x => true).ListRows.Count);
			Assert.IsFalse(DeletedEras.ImportAgain(_client,new DeletedEraRow { ReportNum=1 }),"another brought it back meanwhile");
		}

		///<summary>The server keeps the first answer for its key, so a refusal would be answered for a day.</summary>
		[TestMethod]
		public void ImportAgain_RefusedAsBusy_TheNextClickIsANewRequest() {
			Serve();
			_fake.CountDecideBusy=1;
			_fake.ListConnectorReports.Add(MakeConnectorReport(1,2,1));
			DeletedEraRow deletedEraRow=DeletedEras.Read(_client,_now,x => true).ListRows.Single();
			Assert.AreEqual("record_busy",Assert.ThrowsExactly<ApiException>(() => DeletedEras.ImportAgain(_client,deletedEraRow)).Code);
			Assert.IsTrue(DeletedEras.ImportAgain(_client,deletedEraRow));
			Assert.AreEqual(2,GetRequests("POST","/clearinghouse/connectors").Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
		}

		#region Before one is deleted
		[TestMethod]
		public void OpenClaims_EachOnce_WithoutTheReceivedAndTheUnmatched() {
			X835 x835=EraRig.Read(EraRig.MESSAGE).X835;
			EraClaimState make(long claimNum,string status) {
				return new EraClaimState { Claim=new Claim { ClaimNum=claimNum,ClaimStatus=status,DateService=new DateTime(2026,11,claimNum==81 ? 1 : 2) },Patient=new Patient { LName="Exampleton",FName="Pat" } };
			}
			Assert.AreEqual(4,x835.ListClaimsPaid.Count);
			x835.ListClaimsPaid[0].StateOfApi=make(81,"S");
			x835.ListClaimsPaid[1].StateOfApi=make(81,"S");//the payer split it
			x835.ListClaimsPaid[2].StateOfApi=make(82,"R");
			x835.ListClaimsPaid[3].StateOfApi=new EraClaimState();
			CollectionAssert.AreEqual(new[] { "Exampleton, Pat, "+new DateTime(2026,11,1).ToShortDateString() },DeletedEras.GetOpenClaims(x835));
		}

		[TestMethod]
		public void Question_NamesTheClaims_AndSaysHowTheEraComesBack() {
			Assert.AreEqual("",DeletedEras.GetQuestionOpenClaims(new List<string>(),false,true),"no open claim, no second question");
			List<string> listClaims=Enumerable.Range(1,12).Select(x => "Claim "+x).ToList();
			string question=DeletedEras.GetQuestionOpenClaims(listClaims,false,true);
			StringAssert.Contains(question,"Claim 10\r\nand 2 more");
			Assert.IsFalse(question.Contains("Claim 11",StringComparison.Ordinal));
			StringAssert.Contains(question,"under Deleted ERAs");
			StringAssert.EndsWith(question,"Delete it all the same?");
			StringAssert.Contains(DeletedEras.GetQuestionOpenClaims(listClaims,true,true),"archive folder");
			question=DeletedEras.GetQuestionOpenClaims(listClaims,false,false);
			Assert.IsFalse(question.Contains("brought back",StringComparison.Ordinal) || question.Contains("archive",StringComparison.Ordinal),"an older server brings nothing back");
		}
		#endregion Before one is deleted
	}
}

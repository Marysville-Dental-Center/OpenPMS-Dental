// CH-API (docs/specs/clearinghouse-openpms-api.md; docs/port-notes/CH-API.md): the clearinghouse connection to the OpenPMS API against the fake
// API: X12 in and out of the transport, the client's operations, and the connection's steps that need no database (a batch and its
// acknowledgement, the reports' import-then-acknowledge order, eligibility with a slow payer and Cancel). The import itself is Open Dental's
// (Etranss.ProcessIncomingReport). Synthetic X12 only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClearinghouseApiTests {
		private const long UserNum=7;

		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig(bool isServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				if(isServed) {
					FakeApiServer.Clearinghouse=Fake;
				}
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
				Client=new ClearinghouseApiClient(() => ApiSession);
			}

			public List<RecordedRequest> GetRequests(string pathStart) {
				return FakeApiServer.GetRequests().Where(x => x.PathAndQuery.StartsWith("/api/v1"+pathStart,StringComparison.Ordinal)).ToList();
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		private static ClearinghouseReport AddReport(FakeClearinghouseApi fake,long reportNum,string type,string x12) {
			ClearinghouseReport clearinghouseReport=new ClearinghouseReport { ReportNum=reportNum,Type=type,State="Waiting",
				DateTimeAvailable=DateTimeOffset.UtcNow,Bytes=x12.Length };
			fake.ListReports.Add(clearinghouseReport);
			fake.DictReportX12[reportNum]=x12;
			return clearinghouseReport;
		}

		[TestMethod]
		public void SubmitBatch_SendsTheX12AsX12_AndReturnsTheAcknowledgement() {
			using Rig rig=new Rig();
			string x837=FakeClearinghouseApi.MakeInterchange("HC","837",7);
			string ack=rig.Client.SubmitBatch(x837,"opms-ch1-b7-0011223344556677");
			Assert.AreEqual(rig.Fake.Ack,ack);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/batches").Single();
			Assert.AreEqual(x837,recordedRequest.Body,"The 837 goes as it was built.");
			Assert.AreEqual(Encoding.UTF8.GetBytes(x837).Length,recordedRequest.BodyBytes.Length);
			StringAssert.StartsWith(recordedRequest.GetHeader("Content-Type"),"application/edi-x12");
			StringAssert.Contains(recordedRequest.GetHeader("Accept"),"application/edi-x12");
			Assert.AreEqual("opms-ch1-b7-0011223344556677",recordedRequest.GetHeader("Idempotency-Key"));
			StringAssert.StartsWith(recordedRequest.GetHeader("Authorization"),"Bearer ");
		}

		[TestMethod]
		public void SubmitBatch_TheSameBatchAgain_IsReplayed_NotSentTwice() {
			using Rig rig=new Rig();
			string x837=FakeClearinghouseApi.MakeInterchange("HC","837",8);
			string key=OpenPmsApiClearinghouse.MakeBatchIdempotencyKey(3,8,x837);
			Assert.AreEqual(key,OpenPmsApiClearinghouse.MakeBatchIdempotencyKey(3,8,x837),"One key per batch.");
			Assert.AreNotEqual(key,OpenPmsApiClearinghouse.MakeBatchIdempotencyKey(3,9,x837),"Another batch number, another key.");
			Assert.AreNotEqual(key,OpenPmsApiClearinghouse.MakeBatchIdempotencyKey(3,8,x837+"~"),"Another batch, another key.");
			StringAssert.StartsWith(key,"opms-ch3-b8-");
			rig.Client.SubmitBatch(x837,key);
			string ackAgain=rig.Client.SubmitBatch(x837,key);
			Assert.AreEqual(1,rig.Fake.ListBatches.Count,"The claims reach the API once.");
			Assert.AreEqual(rig.Fake.Ack,ackAgain,"The retry gets the first answer.");
		}

		[TestMethod]
		[DataRow("validation_failed")]
		[DataRow("may_be_with_payer")]//MAY-BE-WITH-PAYER: nothing of the batch was kept or sent
		[DataRow("already_sent")]
		public void SendBatch_Refused_ReturnsFalse_WithTheApisReason(string code) {
			using Rig rig=new Rig();
			rig.Fake.BatchProblemCode=code;
			Clearinghouse clearinghouse=new Clearinghouse { ClearinghouseNum=3,HqClearinghouseNum=3,CommBridge=EclaimsCommBridge.OpenPmsApi };
			bool isSent=OpenPmsApiClearinghouse.SendBatch(rig.Client,clearinghouse,11,FakeClearinghouseApi.MakeInterchange("HC","837",11),out string ack,
				out string error);
			Assert.IsFalse(isSent,"The claims stay unsent.");
			Assert.AreEqual("",ack);
			Assert.AreNotEqual("",error);
			Assert.IsFalse(error.Contains("Synthetic detail"),"The problem's detail is not shown.");
		}

		///<summary>Two computers can take the same batch number. While the API takes the other batch in, it is asked again, with the same key; then it says whether the number is free.
		///</summary>
		[TestMethod]
		public void SendBatch_NumbersBusy_AreAskedForAgain_AndInUse_LeavesTheClaimsUnsent() {
			using Rig rig=new Rig();
			Clearinghouse clearinghouse=new Clearinghouse { ClearinghouseNum=3,HqClearinghouseNum=3,CommBridge=EclaimsCommBridge.OpenPmsApi };
			string x837=FakeClearinghouseApi.MakeInterchange("HC","837",13);
			TimeForWaits timeForWaits=new TimeForWaits();
			List<TimeSpan> listWaits=timeForWaits.ListWaits;
			int countLost=0;
			bool Send(out string ack,out string error) => OpenPmsApiClearinghouse.SendBatch(rig.Client,clearinghouse,13,x837,out ack,out error,timeForWaits.Wait,
				actionLost:() => countLost++,timeProvider:timeForWaits);
			rig.Fake.CountBatchBusy=2;
			Assert.IsTrue(Send(out string ack,out string error));
			Assert.AreEqual((rig.Fake.Ack,"",2,1),(ack,error,listWaits.Count,rig.Fake.ListBatches.Count));
			Assert.AreEqual(1,rig.GetRequests("/clearinghouse/batches").Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
			listWaits.Clear();
			rig.Fake.CountBatchBusy=100;
			Assert.IsFalse(Send(out ack,out error),"Not for ever.");
			Assert.AreEqual(TimeSpan.FromSeconds(130),TimeSpan.FromSeconds(listWaits.Sum(x => x.TotalSeconds)),"Until the first try's key is free.");
			Assert.AreEqual((OpenPmsApiClearinghouse.MessageNoAnswer,1),(error,countLost),"A try of the same batch may still run: nobody knows.");
			Assert.IsFalse(error.Contains("Nothing was saved"),"Not said of a batch.");
			rig.Fake.CountBatchBusy=0;
			rig.Fake.IsBatchNumberInUse=true;
			Assert.IsFalse(Send(out ack,out error));
			Assert.AreEqual(("",OpenPmsApiClearinghouse.MessageNumberInUse,1),(ack,error,countLost));
			Assert.AreEqual(1,rig.Fake.ListBatches.Count);
		}

		[TestMethod]
		public void SendBatch_ApiWithoutTheClearinghouse_IsRefusedBeforeSending() {
			using Rig rig=new Rig(isServed:false);
			Clearinghouse clearinghouse=new Clearinghouse { ClearinghouseNum=3,HqClearinghouseNum=3,CommBridge=EclaimsCommBridge.OpenPmsApi };
			bool isSent=OpenPmsApiClearinghouse.SendBatch(rig.Client,clearinghouse,12,FakeClearinghouseApi.MakeInterchange("HC","837",12),out string _,
				out string error);
			Assert.IsFalse(isSent);
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServed,error);
			Assert.AreEqual(0,rig.GetRequests("/clearinghouse/").Count,"Nothing is sent to an API that does not serve the clearinghouse.");
		}

		[TestMethod]
		public void X12Answer_ThatIsNotX12_IsRefused() {
			using Rig rig=new Rig();
			rig.Fake.IsNextAnswerNotX12=true;
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.SubmitBatch(FakeClearinghouseApi.MakeInterchange("HC","837",13),
				"opms-ch1-b13-aa"));
			Assert.AreEqual("invalid_answer",apiException.Code);
		}

		[TestMethod]
		public void ListReports_ReadsEveryPage() {
			using Rig rig=new Rig();
			for(int i=1;i<=250;i++) {
				AddReport(rig.Fake,i,"Ack999",FakeClearinghouseApi.MakeInterchange("FA","999",i));
			}
			List<ClearinghouseReport> listReports=rig.Client.ListReports();
			Assert.AreEqual(250,listReports.Count);
			CollectionAssert.AreEqual(Enumerable.Range(1,250).Select(x => (long)x).ToList(),listReports.Select(x => x.ReportNum).ToList());
			List<string> listQueries=rig.GetRequests("/clearinghouse/reports").Select(x => x.PathAndQuery).ToList();
			CollectionAssert.AreEqual(new[] {
				"/api/v1/clearinghouse/reports?Offset=0&Limit=100",
				"/api/v1/clearinghouse/reports?Offset=100&Limit=100",
				"/api/v1/clearinghouse/reports?Offset=200&Limit=100" },listQueries);
		}

		[TestMethod]
		public void RetrieveReports_ImportsThenAcknowledges_AndLeavesAFailedImportWaiting() {
			using Rig rig=new Rig();
			AddReport(rig.Fake,1,"Ack999",FakeClearinghouseApi.MakeInterchange("FA","999",1));
			AddReport(rig.Fake,2,"ClaimAck277CA",FakeClearinghouseApi.MakeInterchange("HN","277",2));
			AddReport(rig.Fake,3,"Remittance835",FakeClearinghouseApi.MakeInterchange("HP","835",3));
			List<long> listImported=new List<long>();
			string result=OpenPmsApiClearinghouse.RetrieveReports(rig.Client,null,(clearinghouseReport,x12) => {
				Assert.AreEqual(rig.Fake.DictReportX12[clearinghouseReport.ReportNum],x12);
				Assert.IsFalse(rig.Fake.ListAcks.Any(x => x.reportNum==clearinghouseReport.ReportNum),"Imported before it is acknowledged.");
				if(clearinghouseReport.ReportNum==2) {
					throw new ApplicationException("The import failed.");
				}
				listImported.Add(clearinghouseReport.ReportNum);
			});
			CollectionAssert.AreEqual(new long[] { 1,3 },listImported);
			CollectionAssert.AreEqual(new long[] { 1,3 },rig.Fake.ListAcks.Select(x => x.reportNum).ToList());
			Assert.IsTrue(rig.Fake.ListAcks.All(x => x.etransNum==null),"No etrans number is sent (the import makes it).");
			Assert.AreEqual("Waiting",rig.Fake.ListReports.Single(x => x.ReportNum==2).State,"The failed report is tried again next time.");
			StringAssert.StartsWith(result,"1 of 3 ");
			//The next Get Reports picks up the one left.
			listImported.Clear();
			Assert.AreEqual("",OpenPmsApiClearinghouse.RetrieveReports(rig.Client,null,(clearinghouseReport,x12) => listImported.Add(clearinghouseReport.ReportNum)));
			CollectionAssert.AreEqual(new long[] { 2 },listImported);
		}

		[TestMethod]
		public void RetrieveReports_AcknowledgementFails_IsCounted() {
			using Rig rig=new Rig();
			AddReport(rig.Fake,5,"Ack999",FakeClearinghouseApi.MakeInterchange("FA","999",5));
			rig.Fake.HashSetAckFails.Add(5);
			int countImported=0;
			string result=OpenPmsApiClearinghouse.RetrieveReports(rig.Client,null,(clearinghouseReport,x12) => countImported++);
			Assert.AreEqual(1,countImported);
			StringAssert.StartsWith(result,"1 of 1 ");
		}

		[TestMethod]
		public void RetrieveReports_ApiWithoutTheClearinghouse_SaysSo() {
			using Rig rig=new Rig(isServed:false);
			string result=OpenPmsApiClearinghouse.RetrieveReports(rig.Client,null,(clearinghouseReport,x12) => Assert.Fail("Nothing to import."));
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServed,result);
		}

		[TestMethod]
		public void Eligibility_PayerAnswersAtOnce_Returns271_WithoutWaiting() {
			using Rig rig=new Rig();
			string x270=FakeClearinghouseApi.MakeInterchange("HS","270",21);
			int countPending=0;
			string? x271=OpenPmsApiClearinghouse.Benefits270(rig.Client,x270,CancellationToken.None,() => countPending++,out long? inquiryNum);
			Assert.IsNotNull(x271);
			StringAssert.Contains(x271,"ST*271*");
			Assert.AreEqual(0,countPending);
			Assert.AreEqual(1L,inquiryNum);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/eligibility").Single();
			Assert.AreEqual("wait=120",recordedRequest.GetHeader("Prefer"));
			Assert.AreEqual(x270,recordedRequest.Body);
			Assert.AreNotEqual("",recordedRequest.GetHeader("Idempotency-Key"));
		}

		[TestMethod]
		public void Eligibility_SlowPayer_AsksAgainAtRetryAfter_UntilThe271() {
			using Rig rig=new Rig();
			rig.Fake.CountPending=2;
			int countPending=0;
			string? x271=OpenPmsApiClearinghouse.Benefits270(rig.Client,FakeClearinghouseApi.MakeInterchange("HS","270",22),CancellationToken.None,
				() => countPending++,out long? inquiryNum);
			Assert.IsNotNull(x271);
			StringAssert.Contains(x271,"ST*271*");
			Assert.AreEqual(1,countPending,"The pending note is written once, before the first wait.");
			Assert.AreEqual(1L,inquiryNum);
			Assert.AreEqual(2,rig.GetRequests("/clearinghouse/eligibility/1/x12").Count,"Asked again twice: pending, then the 271.");
		}

		[TestMethod]
		public void Eligibility_InquiryNamedOnlyInLocation_IsFound() {
			using Rig rig=new Rig();
			rig.Fake.CountPending=1;
			rig.Fake.IsInquiryHeaderLeftOut=true;
			string? x271=OpenPmsApiClearinghouse.Benefits270(rig.Client,FakeClearinghouseApi.MakeInterchange("HS","270",23),CancellationToken.None,null,
				out long? inquiryNum);
			Assert.IsNotNull(x271);
			Assert.AreEqual(1L,inquiryNum);
		}

		[TestMethod]
		public void Eligibility_Cancel_StopsWaiting_AndReturnsNull() {
			using Rig rig=new Rig();
			rig.Fake.CountPending=int.MaxValue;
			rig.Fake.RetryAfterSeconds=30;
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
			int countPending=0;
			DateTime dateTimeStart=DateTime.UtcNow;
			string? x271=OpenPmsApiClearinghouse.Benefits270(rig.Client,FakeClearinghouseApi.MakeInterchange("HS","270",24),cancellationTokenSource.Token,
				() => countPending++,out long? _);
			Assert.IsNull(x271,"The answer comes with Get Reports.");
			Assert.AreEqual(1,countPending);
			Assert.IsTrue(DateTime.UtcNow-dateTimeStart<TimeSpan.FromSeconds(10),"Cancel does not wait out the Retry-After.");
		}

		[TestMethod]
		public void LateAnswer_The270AsSent_GivesItsBatchNumber() {
			using Rig rig=new Rig();
			string x270=FakeClearinghouseApi.MakeInterchange("HS","270",4711);
			rig.Fake.CountPending=int.MaxValue;
			OpenPmsApiClearinghouse.Benefits270(rig.Client,x270,new CancellationToken(canceled:true),null,out long? inquiryNum);
			ApiX12Answer apiX12Answer=rig.Client.GetEligibilityX12(inquiryNum!.Value,isRequest:true);
			Assert.AreEqual(x270,apiX12Answer.X12,"The 270 byte for byte.");
			Assert.AreEqual(4711,OpenPmsApiClearinghouse.GetGroupControlNumber(apiX12Answer.X12!));
			Assert.AreEqual("/api/v1/clearinghouse/eligibility/1/x12?Request=true",rig.GetRequests("/clearinghouse/eligibility/1/x12").Last().PathAndQuery);
		}

		[TestMethod]
		public void Helpers_PollSecondsFormatsAndConnectionText() {
			Assert.AreEqual(OpenPmsApiClearinghouse.PollSecondsDefault,OpenPmsApiClearinghouse.GetPollSeconds(null));
			Assert.AreEqual(OpenPmsApiClearinghouse.PollSecondsMin,OpenPmsApiClearinghouse.GetPollSeconds(0));
			Assert.AreEqual(OpenPmsApiClearinghouse.PollSecondsMax,OpenPmsApiClearinghouse.GetPollSeconds(3600));
			Assert.AreEqual(7,OpenPmsApiClearinghouse.GetPollSeconds(7));
			Assert.IsTrue(OpenPmsApiClearinghouse.IsFormatAllowed(ElectronicClaimFormat.x837D_5010_dental));
			Assert.IsTrue(OpenPmsApiClearinghouse.IsFormatAllowed(ElectronicClaimFormat.x837_5010_med_inst));
			Assert.IsFalse(OpenPmsApiClearinghouse.IsFormatAllowed(ElectronicClaimFormat.x837D_4010));
			Assert.IsFalse(OpenPmsApiClearinghouse.IsFormatAllowed(ElectronicClaimFormat.Canadian));
			StringAssert.Contains(OpenPmsApiClearinghouse.GetConnectionText("pms.example.com:8443"),"(pms.example.com:8443)");
			StringAssert.StartsWith(OpenPmsApiClearinghouse.GetConnectionText(""),"This computer has no OpenPMS API connection");
			Assert.IsNull(OpenPmsApiClearinghouse.GetGroupControlNumber("not x12"));
		}

		///<summary>Choosing OpenPMS API in Edit Clearinghouse (design section 6; owner, 2026-12-14): the receiver ZZ / OPENPMSAPI, ISA15 P and a
		///5010 format over whatever was there; ISA05 ZZ only when blank; the practice as the sender when no Sender TIN is set, a set sender kept.
		///OpenPMS API is first in the Comm Bridge list, and every connection is listed once.</summary>
		[TestMethod]
		public void ApplySetup_SetsWhatTheApiNeeds_OverOldValues_AndTheListStartsWithIt() {
			Clearinghouse clearinghouse=new Clearinghouse { ISA05="30",ISA07="30",ISA08="330989922",GS03="330989922",ISA15="T",
				Eformat=ElectronicClaimFormat.x837D_4010,SenderTIN="",SenderName="Left over",SenderTelephone="5550100000",Description="Kept" };
			OpenPmsApiClearinghouse.ApplySetup(clearinghouse);
			Assert.AreEqual("ZZ",clearinghouse.ISA07);
			Assert.AreEqual("OPENPMSAPI",clearinghouse.ISA08);
			Assert.AreEqual("OPENPMSAPI",clearinghouse.GS03);
			Assert.AreEqual("P",clearinghouse.ISA15);
			Assert.AreEqual(ElectronicClaimFormat.x837D_5010_dental,clearinghouse.Eformat);
			Assert.AreEqual("30",clearinghouse.ISA05,"A sender qualifier that is set stays.");
			Assert.AreEqual("",clearinghouse.SenderName,"No Sender TIN: the practice is the sender.");
			Assert.AreEqual("",clearinghouse.SenderTelephone);
			Assert.AreEqual("Kept",clearinghouse.Description);
			clearinghouse=new Clearinghouse { ISA05="",Eformat=ElectronicClaimFormat.x837_5010_med_inst,SenderTIN="123456789",SenderName="Example Billing",
				SenderTelephone="5550100001" };
			OpenPmsApiClearinghouse.ApplySetup(clearinghouse);
			Assert.AreEqual("ZZ",clearinghouse.ISA05,"A blank sender qualifier gets ZZ.");
			Assert.AreEqual(ElectronicClaimFormat.x837_5010_med_inst,clearinghouse.Eformat,"The medical 5010 stays.");
			Assert.AreEqual("123456789",clearinghouse.SenderTIN,"A sender that is set stays.");
			Assert.AreEqual("Example Billing",clearinghouse.SenderName);
			List<EclaimsCommBridge> listCommBridges=OpenPmsApiClearinghouse.GetCommBridgeOrder();
			Assert.AreEqual(EclaimsCommBridge.OpenPmsApi,listCommBridges[0]);
			CollectionAssert.AreEquivalent(Enum.GetValues(typeof(EclaimsCommBridge)).Cast<EclaimsCommBridge>().ToList(),listCommBridges);
			Assert.AreEqual(EclaimsCommBridge.None,listCommBridges[1],"The others keep their order.");
		}
	}
}

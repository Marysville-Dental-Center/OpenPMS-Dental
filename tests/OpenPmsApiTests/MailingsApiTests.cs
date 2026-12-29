// CH-MAIL (docs/specs/clearinghouse-followups.md, section 4; docs/port-notes/CH-MAIL.md): Claims to Send's To mail against the fake API. The list
// page by page and by clinic; Print with the mailings and the labels asked for, its PDF kept in memory and refused whole when it is not one; Mark
// Printed, Mark Mailed (date, tracking number, the claim recorded as printed) and Cancel Mailing with their keys, replays and 409s; an API that does
// not offer the mailings, refuses the user (403), does not know a mailing (404), refuses a print (422) or does not answer. Fictional numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MailingsApiTests {
		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig(bool isMailServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				Fake.IsMailServed=isMailServed;
				FakeApiServer.Clearinghouse=Fake;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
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

		private static MailingRow MakeRow(long mailingNum,string state="Waiting") {
			return new MailingRow { MailingNum=mailingNum,ClaimNum=1000+mailingNum,State=state };
		}

		[TestMethod]
		public void ListMailings_PageByPage_TheClinicOnlyWhenOneIsShown() {
			using Rig rig=new Rig();
			for(int i=1;i<=130;i++) {
				rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(i,i%2==0 ? "Printed" : "Waiting",clinicNum:4));
			}
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(200,clinicNum:5));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(201,"Mailed",clinicNum:4));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(202,"Cancelled",clinicNum:4));
			Assert.AreEqual(130,rig.Client.ListMailings(4).Count,"Waiting and printed, the clinic's only.");
			List<RecordedRequest> listRequests=rig.GetRequests("/clearinghouse/mailings");
			Assert.AreEqual(2,listRequests.Count,"Two pages of 100.");
			Assert.IsTrue(listRequests.All(x => x.PathAndQuery.Contains("ClinicNum=4")));
			Assert.IsTrue(listRequests[1].PathAndQuery.Contains("Offset=100"));
			Assert.IsFalse(listRequests.Any(x => x.PathAndQuery.Contains("State=")),"The list names no state: the API lists the ones to print or mail.");
			Assert.AreEqual(131,rig.Client.ListMailings(null).Count);
			Assert.AreEqual(131,rig.Client.ListMailings(0).Count,"Clinic 0 (none shown) lists them all.");
			Assert.IsFalse(rig.GetRequests("/clearinghouse/mailings").Skip(2).Any(x => x.PathAndQuery.Contains("ClinicNum")));
		}

		[TestMethod]
		public void GetMailingRows_NamesFromTheProgram_PacketInWords() {
			ClearinghouseMailing clearinghouseMailing=FakeClearinghouseApi.MakeMailing(3);
			clearinghouseMailing.Contents=new List<string> { "ClaimForm","Images","Images","Label","SomethingNewer" };
			clearinghouseMailing.Pages=4;
			List<MailingRow> listRows=OpenPmsApiClaimsToSend.GetMailingRows(new List<ClearinghouseMailing> { clearinghouseMailing },
				listPatNums => listPatNums.ToDictionary(x => x,x => "Sample, Jordan"),listClaimNums => listClaimNums.ToDictionary(x => x,x => "Example Plan"));
			MailingRow mailingRow=listRows.Single();
			Assert.AreEqual(3,mailingRow.MailingNum);
			Assert.AreEqual(1003,mailingRow.ClaimNum);
			Assert.AreEqual("Sample, Jordan",mailingRow.PatientName);
			Assert.AreEqual("Example Plan",mailingRow.CarrierName);
			Assert.AreEqual("EX3",mailingRow.ClaimIdentifier);
			Assert.AreEqual("Claim form, images, label; 4 pages",mailingRow.Packet,"Unknown contents left out, each word once.");
			Assert.AreEqual("1 page",OpenPmsApiClaimsToSend.GetPacketText(new List<string>(),1));
			Assert.AreEqual("Cover letter",OpenPmsApiClaimsToSend.GetPacketText(new List<string> { "CoverLetter" },null));
			Assert.AreEqual("Claim form, EOB; 2 pages",OpenPmsApiClaimsToSend.GetPacketText(new List<string> { "ClaimForm","Eob" },2),
				"A secondary claim's mailing carries the primary EOB (specification 90f10ed).");
			Assert.AreEqual("EOB",OpenPmsApiClaimsToSend.GetPacketText(new List<string> { "Eob" },null));
		}

		[TestMethod]
		public void GetMailingNumsToPrint_TheSelected_ElseTheWaiting_AtMost100() {
			List<MailingRow> listRows=Enumerable.Range(1,150).Select(x => MakeRow(x,x==1 ? "Printed" : "Waiting")).ToList();
			List<long> listAll=OpenPmsApiClaimsToSend.GetMailingNumsToPrint(listRows,new List<MailingRow>());
			Assert.AreEqual(ClearinghouseApiClient.MaxMailingsPerPrint,listAll.Count);
			Assert.AreEqual(2,listAll[0],"None selected: the waiting ones, a printed one left for View.");
			CollectionAssert.AreEqual(new List<long> { 1,7 },OpenPmsApiClaimsToSend.GetMailingNumsToPrint(listRows,new List<MailingRow> { listRows[0],listRows[6] }),
				"The selected ones, a printed one too (reprint).");
		}

		[TestMethod]
		public void Print_SendsTheMailingsAndLabels_ThePdfStaysInMemory_NothingMarked() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(5));
			Assert.IsTrue(OpenPmsApiClaimsToSend.FetchPrint(rig.Client,new List<long> { 3,5 },ClearinghouseApiClient.LabelsSheet,out byte[] pdf,
				out string message),message);
			CollectionAssert.AreEqual(FakeClearinghouseApi.PdfExample,pdf);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/mailings/Print").Single();
			Assert.AreEqual("GET",recordedRequest.Method);
			StringAssert.Contains(recordedRequest.PathAndQuery,"MailingNums=3,5");
			StringAssert.Contains(recordedRequest.PathAndQuery,"Labels=Sheet");
			CollectionAssert.AreEqual(new List<long> { 3,5 },rig.Fake.ListPrints.Single().listMailingNums);
			Assert.AreEqual(0,rig.Fake.ListMailActions.Count,"Fetching the print marks nothing printed.");
			Assert.IsTrue(rig.Fake.ListMailings.All(x => x.State=="Waiting"));
			Assert.IsTrue(OpenPmsApiClaimsToSend.FetchDocument(rig.Client,5,out byte[] pdfOne,out message),message);
			CollectionAssert.AreEqual(FakeClearinghouseApi.PdfExample,pdfOne);
			StringAssert.Contains(rig.GetRequests("/clearinghouse/mailings/5/document").Single().PathAndQuery,"Part=Packet");
		}

		[TestMethod]
		public void Print_AnswerNotAPdf_RefusedWhole() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			rig.Fake.IsNextPdfNotPdf=true;
			Assert.IsFalse(OpenPmsApiClaimsToSend.FetchPrint(rig.Client,new List<long> { 3 },ClearinghouseApiClient.LabelsPacket,out byte[] pdf,out string message));
			Assert.AreEqual(0,pdf.Length);
			StringAssert.Contains(message,"is not a PDF");
			rig.Fake.IsNextPdfNotPdf=true;
			Assert.IsFalse(OpenPmsApiClaimsToSend.FetchDocument(rig.Client,3,out _,out message));
			StringAssert.Contains(message,"is not a PDF");
			Assert.IsFalse(ClearinghouseApiClient.IsPdf(new byte[] { 0x25,0x50,0x44 }),"Too short.");
		}

		[TestMethod]
		public void Print_RefusesTooManyOrABadLabelsValue_BeforeAnyCall() {
			using Rig rig=new Rig();
			List<long> listTooMany=Enumerable.Range(1,ClearinghouseApiClient.MaxMailingsPerPrint+1).Select(x => (long)x).ToList();
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.PrintMailings(listTooMany,ClearinghouseApiClient.LabelsNone));
			Assert.ThrowsExactly<ArgumentException>(() => rig.Client.PrintMailings(new List<long> { 1 },"Envelope"));
			Assert.IsFalse(OpenPmsApiClaimsToSend.FetchPrint(rig.Client,new List<long>(),ClearinghouseApiClient.LabelsNone,out _,out string message));
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageNoneToPrint,message);
			Assert.AreEqual(0,rig.GetRequests("/clearinghouse/mailings/Print").Count);
		}

		[TestMethod]
		public void Print_UnknownMailing_422_InTheApisWords() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			Assert.IsFalse(OpenPmsApiClaimsToSend.FetchPrint(rig.Client,new List<long> { 3,99 },ClearinghouseApiClient.LabelsPacket,out _,out string message));
			StringAssert.Contains(message,"A mailing to print does not exist.");
		}

		[TestMethod]
		public void MarkPrinted_OneKeyPerMailing_NoBody_ARetryIsReplayed() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(5));
			Assert.AreEqual(2,OpenPmsApiClaimsToSend.MarkPrinted(rig.Client,new List<long> { 3,5 },out string message),message);
			Assert.AreEqual("",message);
			List<RecordedRequest> listRequests=rig.GetRequests("/clearinghouse/mailings/3/MarkPrinted");
			Assert.AreEqual("opms-mail3-Printed",listRequests.Single().GetHeader("Idempotency-Key"));
			Assert.AreEqual("",listRequests.Single().Body.Trim(),"Mark Printed has no body.");
			Assert.IsTrue(rig.Fake.ListMailings.All(x => x.State=="Printed"));
			Assert.AreEqual(2,OpenPmsApiClaimsToSend.MarkPrinted(rig.Client,new List<long> { 3,5 },out message),"Replayed: "+message);
			Assert.AreEqual(2,rig.Fake.ListMailActions.Count,"Carried out once each.");
		}

		[TestMethod]
		public void MarkMailed_DateAndTracking_ThenTheClaimIsRecordedPrinted() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3,"Printed"));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(5));
			List<long> listClaimNumsRecorded=new List<long>();
			int count=OpenPmsApiClaimsToSend.MarkMailed(rig.Client,new List<MailingRow> { MakeRow(3),MakeRow(5) },new DateTime(2026,12,9,15,30,0),
				"  EX-TRACK-1  ",listClaimNumsRecorded.Add,out string message);
			Assert.AreEqual(2,count,message);
			CollectionAssert.AreEqual(new List<long> { 1003,1005 },listClaimNumsRecorded,"Each mailed claim is recorded printed in its history.");
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/mailings/3/MarkMailed").Single();
			Assert.AreEqual("opms-mail3-Mailed",recordedRequest.GetHeader("Idempotency-Key"));
			using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
			Assert.AreEqual("2026-12-09",jsonDocument.RootElement.GetProperty("DateMailed").GetString(),"A date, no time.");
			Assert.AreEqual("EX-TRACK-1",jsonDocument.RootElement.GetProperty("TrackingNumber").GetString());
			Assert.IsTrue(rig.Fake.ListMailings.All(x => x.State=="Mailed"));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(7));
			OpenPmsApiClaimsToSend.MarkMailed(rig.Client,new List<MailingRow> { MakeRow(7) },new DateTime(2026,12,9),"",x => { },out message);
			using JsonDocument jsonDocumentNoTracking=JsonDocument.Parse(rig.GetRequests("/clearinghouse/mailings/7/MarkMailed").Single().Body);
			Assert.IsFalse(jsonDocumentNoTracking.RootElement.TryGetProperty("TrackingNumber",out _),"No tracking number: none sent.");
		}

		[TestMethod]
		public void MarkPrintedAndMailed_EveryPacketPrinted_PrintedThenMailedThatDay_NoTracking_ClaimsRecorded() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(5));
			List<long> listClaimNumsRecorded=new List<long>();
			List<MailingRow> listRows=OpenPmsApiClaimsToSend.GetMailingRows(new List<MailingRow> { MakeRow(5),MakeRow(3),MakeRow(9) },new List<long> { 3,5 });
			CollectionAssert.AreEqual(new List<long> { 3,5 },listRows.Select(x => x.MailingNum).ToList(),"The printed ones, in the print's order.");
			int count=OpenPmsApiClaimsToSend.MarkPrintedAndMailed(rig.Client,listRows,new DateTime(2026,12,16,17,5,0),listClaimNumsRecorded.Add,
				out string message);
			Assert.AreEqual(2,count,message);
			Assert.AreEqual("",message);
			Assert.AreEqual(1,rig.GetRequests("/clearinghouse/mailings/3/MarkPrinted").Count,"Recorded printed first.");
			using JsonDocument jsonDocument=JsonDocument.Parse(rig.GetRequests("/clearinghouse/mailings/3/MarkMailed").Single().Body);
			Assert.AreEqual("2026-12-16",jsonDocument.RootElement.GetProperty("DateMailed").GetString(),"Mailed the day the packets printed.");
			Assert.IsFalse(jsonDocument.RootElement.TryGetProperty("TrackingNumber",out _),"No tracking number.");
			CollectionAssert.AreEqual(new List<string> { "MarkPrinted","MarkPrinted","MarkMailed","MarkMailed" },
				rig.Fake.ListMailActions.Select(x => x.action).ToList());
			Assert.IsTrue(rig.Fake.ListMailings.All(x => x.State=="Mailed"));
			CollectionAssert.AreEqual(new List<long> { 1003,1005 },listClaimNumsRecorded,"Each mailed claim is recorded printed in its history.");
		}

		[TestMethod]
		public void MarkPrintedAndMailed_ACancelledOne_NotMailed_InTheApisWords_TheOthersMailed() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3,"Cancelled"));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(5));
			List<long> listClaimNumsRecorded=new List<long>();
			int count=OpenPmsApiClaimsToSend.MarkPrintedAndMailed(rig.Client,new List<MailingRow> { MakeRow(3),MakeRow(5) },DateTime.Today,
				listClaimNumsRecorded.Add,out string message);
			Assert.AreEqual(1,count);
			StringAssert.Contains(message,"This mailing was cancelled.");
			Assert.AreEqual(0,rig.GetRequests("/clearinghouse/mailings/3/MarkMailed").Count,"A refused print is not mailed.");
			CollectionAssert.AreEqual(new List<long> { 1005 },listClaimNumsRecorded);
		}

		[TestMethod]
		public void MarkMailed_ACancelledOne_409_InTheApisWords_TheOthersStillMailed() {
			using Rig rig=new Rig();
			MailingRow mailingRowCancelled=MakeRow(3);
			mailingRowCancelled.PatientName="Example, Ann";
			mailingRowCancelled.ClaimIdentifier="EXAMPLE-3";
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3,"Cancelled"));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(5));
			List<long> listClaimNumsRecorded=new List<long>();
			int count=OpenPmsApiClaimsToSend.MarkMailed(rig.Client,new List<MailingRow> { mailingRowCancelled,MakeRow(5) },DateTime.Today,"",listClaimNumsRecorded.Add,
				out string message);
			Assert.AreEqual(1,count);
			StringAssert.StartsWith(message,"Example, Ann, EXAMPLE-3: This mailing was cancelled.","Which one.");
			CollectionAssert.AreEqual(new List<long> { 1005 },listClaimNumsRecorded,"Not recorded for the cancelled one.");
			Assert.AreEqual("Mailed",rig.Fake.ListMailings[1].State);
		}

		[TestMethod]
		public void Cancel_SendsTheReason_ThenAMailedOneIs409() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(5,"Mailed"));
			Assert.IsTrue(OpenPmsApiClaimsToSend.Cancel(rig.Client,3,"  Sent another way ",out string message),message);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/mailings/3/Cancel").Single();
			Assert.AreEqual("opms-mail3-Cancel",recordedRequest.GetHeader("Idempotency-Key"));
			using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
			Assert.AreEqual("Sent another way",jsonDocument.RootElement.GetProperty("Reason").GetString());
			Assert.AreEqual("Cancelled",rig.Fake.ListMailings[0].State);
			Assert.IsFalse(OpenPmsApiClaimsToSend.Cancel(rig.Client,5,"Sent another way",out message));
			StringAssert.Contains(message,"This mailing was mailed.");
			Assert.IsFalse(OpenPmsApiClaimsToSend.Cancel(rig.Client,99,"Sent another way",out message),"404: no such mailing.");
			Assert.AreNotEqual("",message);
		}

		[TestMethod]
		public void TrackingAndReason_RefusedWholeWhenTooLongOrBlank() {
			Assert.IsTrue(OpenPmsApiClaimsToSend.IsTrackingValid(""));
			Assert.IsTrue(OpenPmsApiClaimsToSend.IsTrackingValid(new string('7',100)));
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsTrackingValid(new string('7',101)));
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsTrackingValid("EX\u0007"));
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsCancelReasonValid("   "),"A reason is required.");
			Assert.IsTrue(OpenPmsApiClaimsToSend.IsCancelReasonValid("Sent another way\r\nby the office"));
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsCancelReasonValid(new string('x',256)));
			Assert.AreEqual("opms-mail12-Mailed",OpenPmsApiClaimsToSend.MakeMailingKey(12,OpenPmsApiClaimsToSend.ActionMailed));
		}

		[TestMethod]
		public void NotServed_SaysSo_AndNothingIsCalled() {
			using Rig rig=new Rig(isMailServed:false);
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedMailings,
				Assert.ThrowsExactly<ClearinghouseApiNotServedException>(() => rig.Client.ListMailings(null)).Message);
			Assert.IsFalse(OpenPmsApiClaimsToSend.FetchPrint(rig.Client,new List<long> { 3 },ClearinghouseApiClient.LabelsPacket,out _,out string message));
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedMailings,message);
			Assert.AreEqual(0,OpenPmsApiClaimsToSend.MarkPrinted(rig.Client,new List<long> { 3 },out message));
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedMailings,message);
			Assert.AreEqual(0,rig.GetRequests("/clearinghouse/mailings").Count);
			Assert.IsNotNull(rig.Client.ListDeliveries(ClearinghouseApiClient.StateHeld),"Held still works.");
		}

		[TestMethod]
		public void Forbidden_403_NothingChanges() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			rig.Fake.IsMailForbidden=true;
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.ListMailings(null));
			Assert.IsFalse(OpenPmsApiClaimsToSend.FetchPrint(rig.Client,new List<long> { 3 },ClearinghouseApiClient.LabelsPacket,out _,out string message));
			Assert.AreNotEqual("",message);
			Assert.IsFalse(OpenPmsApiClaimsToSend.Cancel(rig.Client,3,"Sent another way",out message));
			Assert.AreNotEqual("",message);
			Assert.AreEqual("Waiting",rig.Fake.ListMailings[0].State);
		}

		[TestMethod]
		public void NotAnswering_SaysSo_NothingRecorded() {
			using Rig rig=new Rig();
			rig.Fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(3));
			rig.Client.ListMailings(null);//the capabilities are read while the API answers
			rig.Fake.IsMailDropped=true;
			Assert.ThrowsExactly<ApiUnavailableException>(() => rig.Client.ListMailings(null));
			List<long> listClaimNumsRecorded=new List<long>();
			Assert.AreEqual(0,OpenPmsApiClaimsToSend.MarkMailed(rig.Client,new List<MailingRow> { MakeRow(3) },DateTime.Today,"",listClaimNumsRecorded.Add,
				out string message));
			Assert.AreNotEqual("",message);
			Assert.AreEqual(0,listClaimNumsRecorded.Count,"A claim is recorded printed only when the API took the mailing.");
		}
	}
}

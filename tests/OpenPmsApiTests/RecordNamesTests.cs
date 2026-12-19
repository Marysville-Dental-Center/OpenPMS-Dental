// NAMES (docs/specs/record-names.md): records named the way staff know them, without a window or a database: a claim's names, the words in a
// text that name a record by its key and nothing else, the text with the names put in (every place, a sentence's capital, where each name is),
// the numbers line for support, and the Alerts window's rows and details with an alert's claim named. Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class RecordNamesTests {
		private CultureInfo _cultureBefore=CultureInfo.CurrentCulture;

		[TestInitialize]
		public void SetCulture() {
			_cultureBefore=CultureInfo.CurrentCulture;
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
		}

		[TestCleanup]
		public void RestoreCulture() {
			Thread.CurrentThread.CurrentCulture=_cultureBefore;
		}

		private static ClaimNameFacts Facts(long claimNum=1234,string claimType="P",string status="S") {
			return new ClaimNameFacts { ClaimNum=claimNum,PatNum=2,PatientName="Sampleton, Alex",DateService=new DateTime(2026,6,10),ClaimType=claimType,
				CarrierName="Example Dental Benefits",ClaimFee=412,ClaimStatus=status,DateSent=new DateTime(2026,6,12) };
		}

		private static RecordNameBook Book() {
			RecordNameBook recordNameBook=new RecordNameBook();
			recordNameBook.Add(RecordNames.GetClaimName(Facts()));
			recordNameBook.Add(RecordNames.GetPlainName(RecordKind.Patient,2,"Sampleton, Alex",2));
			return recordNameBook;
		}

		[TestMethod]
		public void Claim_ThePatientTheDateTheCarrierWhichInsuranceTheAmountTheStatus() {
			RecordName recordName=RecordNames.GetClaimName(Facts());
			Assert.AreEqual("the claim of Sampleton, Alex, 6/10/2026, Example Dental Benefits (primary), $412.00, Sent 6/12/2026",recordName.Full);
			Assert.AreEqual("the claim of Sampleton, Alex, 6/10/2026, Example Dental Benefits",recordName.Short);
			Assert.AreEqual("Sampleton, Alex, 6/10/2026, Example Dental Benefits",recordName.Subject);
			Assert.AreEqual(2,recordName.PatNum);
			StringAssert.StartsWith(RecordNames.GetClaimName(Facts(claimType:"PreAuth",status:"U")).Full,"the preauthorization of Sampleton, Alex");
			StringAssert.EndsWith(RecordNames.GetClaimName(Facts(claimType:"S",status:"U")).Full,"(secondary), $412.00, Unsent");
			Assert.AreEqual("a deleted claim",RecordNames.GetGone(RecordKind.Claim,5).Full);
		}

		[TestMethod]
		public void OtherKinds_NamedByWhatStaffSee() {
			Assert.AreEqual("the procedure D2391 #30 O, 6/30/2026, Sampleton, Alex",
				RecordNames.GetProcedureName(55,"D2391","30","O",new DateTime(2026,6,30),"Sampleton, Alex",2).Full);
			Assert.AreEqual("the appointment of Sampleton, Alex, 12/21/2026 10:00 AM",
				RecordNames.GetAppointmentName(301,"Sampleton, Alex",new DateTime(2026,12,21,10,0,0),2).Full);
			Assert.AreEqual("the task \"Call the payer about the crown\"",RecordNames.GetTaskName(88,"Call the payer about the crown\r\nsecond line",2).Full);
			Assert.AreEqual("the ERA from Example Dental Plan of 12/18/2026",RecordNames.GetEraName(9,"Example Dental Plan",new DateTime(2026,12,18)).Full);
			Assert.AreEqual("the payment of Sampleton, Alex, $120.00, 12/1/2026",RecordNames.GetPaymentName(40,"Sampleton, Alex",120,new DateTime(2026,12,1),2).Full);
			RecordName recordNameDelivery=RecordNames.GetSendingName(RecordKind.Delivery,31,RecordNames.GetClaimName(Facts()));
			StringAssert.StartsWith(recordNameDelivery.Full,"the delivery of the claim of Sampleton, Alex");
			Assert.AreEqual("the delivery",RecordNames.GetSendingName(RecordKind.Delivery,31,null).Full);
		}

		[TestMethod]
		public void FindByKeys_OnlyTheKeysOwnNumber() {
			Assert.AreEqual("claim 1234",RecordNameText.FindWords("Click Open to follow up claim 1234 in Edit Claim.",RecordKind.Claim,1234));
			Assert.AreEqual("Claim #1234",RecordNameText.FindWords("Claim #1234 was held.",RecordKind.Claim,1234));
			Assert.AreEqual("PatNum: 2",RecordNameText.FindWords("Procedure Note Changed for PatNum: 2.",RecordKind.Patient,2));
			Assert.AreEqual("",RecordNameText.FindWords("the payer's claim 99887 could not be matched",RecordKind.Claim,1234),
				"another number is never taken for the key's");
			Assert.AreEqual("",RecordNameText.FindWords("claim 1234",RecordKind.Claim,12),"a number is matched whole");
			Assert.AreEqual("",RecordNameText.FindWords("$1234.00 for claim_held.1234",RecordKind.Claim,1234),"not inside a code");
			List<RecordReference> listReferences=RecordNameText.FindByKeys("An unpaid claim needs a follow-up",new[] { (RecordKind.Claim,1234L),(RecordKind.Patient,2L) });
			Assert.AreEqual(2,listReferences.Count);
			Assert.IsTrue(listReferences.All(x => x.Text==""),"about them without naming them");
		}

		[TestMethod]
		public void Render_EveryPlace_ACapitalAtASentence_TheSpans() {
			List<RecordReference> listReferences=new List<RecordReference> { new RecordReference(RecordKind.Claim,1234,"claim 1234") };
			RecordNamedText recordNamedText=RecordNameText.Render("claim 1234 was held. Click Open to fix claim 1234 in Edit Claim.",listReferences,Book(),isShort:false);
			Assert.AreEqual("The claim of Sampleton, Alex, 6/10/2026, Example Dental Benefits (primary), $412.00, Sent 6/12/2026 was held. Click Open to fix "
				+"the claim of Sampleton, Alex, 6/10/2026, Example Dental Benefits (primary), $412.00, Sent 6/12/2026 in Edit Claim.",recordNamedText.Text);
			Assert.AreEqual(2,recordNamedText.ListSpans.Count);
			foreach(RecordNameSpan recordNameSpan in recordNamedText.ListSpans) {
				StringAssert.EndsWith(recordNamedText.Text.Substring(recordNameSpan.Start,recordNameSpan.Length),"Sent 6/12/2026");
				Assert.AreEqual(1234,recordNameSpan.RecordName.Num);
			}
			Assert.AreEqual(1234,recordNamedText.GetAt(recordNamedText.ListSpans[1].Start+3)?.Num);
			Assert.IsNull(recordNamedText.GetAt(0+recordNamedText.ListSpans[0].Length+2));
			RecordNamedText recordNamedTextUnread=RecordNameText.Render("claim 77 was held.",new[] { new RecordReference(RecordKind.Claim,77,"claim 77") },Book(),true);
			Assert.AreEqual("claim 77 was held.",recordNamedTextUnread.Text,"a record not read keeps its number");
			Assert.AreEqual("Numbers: claim 1234, patient 2.",RecordNameText.GetNumbersLine(new[] { new RecordReference(RecordKind.Claim,1234),
				new RecordReference(RecordKind.Patient,2),new RecordReference(RecordKind.Claim,77) },Book()));
		}

		[TestMethod]
		public void Alerts_TheRowNamesTheClaim_TheDetailsNameItInFull_ThenTheNumbers() {
			WorkflowAlert workflowAlert=new WorkflowAlert { AlertNum=301,Kind="NeedsPerson",Severity="Info",State="Open",Title="An unpaid claim needs a follow-up",
				Detail="Click Open to follow up claim 1234 in Edit Claim: it is unpaid.",Action=AlertList.ActionOpenClaim,
				ActionKeys=new WorkflowAlertActionKeys { ClaimNum=1234,PatNum=2 },Resource="/claims/1234",Occurrences=1,
				DateTimeRaised=new DateTimeOffset(2026,12,19,16,0,0,TimeSpan.Zero) };
			Assert.AreEqual("An unpaid claim needs a follow-up (Info)",AlertList.GetWorkflowDescription(workflowAlert),"without names, as before");
			Assert.AreEqual("An unpaid claim needs a follow-up: Sampleton, Alex, 6/10/2026, Example Dental Benefits (Info)",
				AlertList.GetWorkflowDescription(workflowAlert,Book()));
			List<AlertListRow> listRows=AlertList.GetRows(new List<AlertItem>(),new List<AlertRead>(),new[] { workflowAlert },x => "",null,Book());
			RecordNamedText recordNamedText=AlertList.GetNamedDetail(listRows[0],WorkflowTime.Utc,x => "",null,Book());
			StringAssert.Contains(recordNamedText.Text,"Click Open to follow up the claim of Sampleton, Alex, 6/10/2026, Example Dental Benefits (primary), "
				+"$412.00, Sent 6/12/2026 in Edit Claim: it is unpaid.");
			Assert.IsFalse(recordNamedText.Text.Contains("About:"),"the claim is named in the text, its patient within it");
			StringAssert.EndsWith(recordNamedText.Text,"Numbers: claim 1234, patient 2.");
			Assert.AreEqual(1,recordNamedText.ListSpans.Count);
			Assert.IsTrue(RecordNameOpen.CanOpen(recordNamedText.ListSpans[0].RecordName));
			Assert.AreEqual(AlertList.GetDetail(listRows[0],WorkflowTime.Utc,x => "").Contains("claim 1234"),true,"GetDetail without names, as before");
		}

		[TestMethod]
		public void Alerts_AboutARecordNotNamed_AnAboutLine_AndTheDeliveryByItsClaim() {
			WorkflowAlert workflowAlert=new WorkflowAlert { AlertNum=302,Kind="DeliveryFailed",Severity="Error",State="Open",Title="Claim delivery failed",
				Detail="Click Open to send it again from Claims to Send.",Action=AlertList.ActionOpenDelivery,
				ActionKeys=new WorkflowAlertActionKeys { DeliveryNum=31,ClaimNum=1234,PatNum=2 },Occurrences=1,
				DateTimeRaised=new DateTimeOffset(2026,12,19,16,0,0,TimeSpan.Zero) };
			List<(RecordKind kind,long num)> listAsked=new List<(RecordKind,long)>();
			RecordNameBook recordNameBook=AlertList.ReadNames(new[] { workflowAlert },x => {
				listAsked.AddRange(x);
				return Book();
			});
			CollectionAssert.AreEquivalent(new[] { (RecordKind.Claim,1234L),(RecordKind.Delivery,31L),(RecordKind.Patient,2L) },listAsked);
			StringAssert.StartsWith(recordNameBook.Get(RecordKind.Delivery,31)!.Full,"the delivery of the claim of Sampleton, Alex");
			List<AlertListRow> listRows=AlertList.GetRows(new List<AlertItem>(),new List<AlertRead>(),new[] { workflowAlert },x => "",null,recordNameBook);
			Assert.AreEqual("Claim delivery failed: Sampleton, Alex, 6/10/2026, Example Dental Benefits (Error)",listRows[0].Description);
			RecordNamedText recordNamedText=AlertList.GetNamedDetail(listRows[0],WorkflowTime.Utc,x => "",null,recordNameBook);
			StringAssert.Contains(recordNamedText.Text,"About: the claim of Sampleton, Alex, 6/10/2026, Example Dental Benefits (primary), $412.00, Sent 6/12/2026");
			RecordNameSpan recordNameSpan=recordNamedText.ListSpans.First(x => x.RecordName.Kind==RecordKind.Claim);
			StringAssert.StartsWith(recordNamedText.Text.Substring(recordNameSpan.Start,recordNameSpan.Length),"the claim of Sampleton");
			Assert.IsFalse(recordNamedText.Text.Contains("About: Sampleton"),"the patient is in the claim's name");
		}

		[TestMethod]
		public void ProgramAlert_PatNumNamed_InTheRowAndTheDetails() {
			Assert.AreEqual(2,RecordNameText.FindLabelled("Procedure Note Changed for PatNum: 2 Date: 6/30/2026 Procedure Code: D2391")[0].Num);
			Assert.AreEqual(0,RecordNameText.FindLabelled("PatNumber 2, xPatNum: 2, PatNum: 0").Count);
			AlertItem alertItem=new AlertItem { AlertItemNum=5,Description="Procedure Note Changed for PatNum: 2 Date: 6/30/2026 Procedure Code: D2391" };
			CollectionAssert.AreEqual(new[] { (RecordKind.Patient,2L) },AlertList.GetProgramRecords(new[] { alertItem }));
			List<AlertListRow> listRows=AlertList.GetRows(new List<AlertItem> { alertItem },new List<AlertRead>(),new WorkflowAlert[0],x => x.Description,null,Book());
			Assert.AreEqual("Procedure Note Changed for Sampleton, Alex Date: 6/30/2026 Procedure Code: D2391",listRows[0].Description);
			RecordNamedText recordNamedText=AlertList.GetNamedDetail(listRows[0],WorkflowTime.Utc,x => "",null,Book());
			StringAssert.StartsWith(recordNamedText.Text,"Procedure Note Changed for Sampleton, Alex Date:");
			StringAssert.EndsWith(recordNamedText.Text,"Numbers: patient 2.");
			Assert.AreEqual(RecordKind.Patient,recordNamedText.ListSpans[0].RecordName.Kind);
		}

		[TestMethod]
		public void WorkflowRunItem_AboutItsClaim_OpensIt() {
			WorkflowRunItem workflowRunItem=new WorkflowRunItem { ClaimNum=1234,PatNum=2,ReasonDetail="claim 1234 was sent." };
			List<RecordReference> listReferences=WorkflowView.GetItemReferences(workflowRunItem);
			Assert.AreEqual("claim 1234",listReferences.First(x => x.Kind==RecordKind.Claim).Text);
			RecordNameBook recordNameBook=WorkflowView.ReadItemNames(new[] { workflowRunItem },x => Book());
			Assert.AreEqual("Sampleton, Alex, 6/10/2026, Example Dental Benefits",WorkflowView.GetItemAbout(workflowRunItem,recordNameBook));
			Assert.AreEqual(RecordKind.Claim,WorkflowView.GetItemRecord(workflowRunItem,recordNameBook)?.Kind);
			Assert.AreEqual(RecordKind.Patient,WorkflowView.GetItemRecord(new WorkflowRunItem { PatNum=2 },recordNameBook)?.Kind);
			Assert.IsNull(WorkflowView.GetItemRecord(new WorkflowRunItem { ClaimNum=77 },recordNameBook),"a claim not read opens nothing");
			Assert.AreEqual("",WorkflowView.GetItemAbout(new WorkflowRunItem(),recordNameBook));
		}

		[TestMethod]
		public void SpansInABoxWithSingleNewLines() {
			RecordName recordName=RecordNames.GetPlainName(RecordKind.Patient,2,"Sampleton, Alex",2);
			RecordNamedText recordNamedText=new RecordNamedText("Line one\r\nLine two\r\nAbout: Sampleton, Alex",
				new List<RecordNameSpan> { new RecordNameSpan(27,15,recordName) });
			RecordNameSpan recordNameSpan=RecordNameOpen.ToSingleNewLines(recordNamedText)[0];
			string textBox=recordNamedText.Text.Replace("\r\n","\n");
			Assert.AreEqual("Sampleton, Alex",textBox.Substring(recordNameSpan.Start,recordNameSpan.Length));
			Assert.IsFalse(RecordNameOpen.CanOpen(RecordNames.GetGone(RecordKind.Claim,1)));
			Assert.IsFalse(RecordNameOpen.CanOpen(RecordNames.GetPlainName(RecordKind.Carrier,1,"Example Dental Benefits")));
		}
	}
}

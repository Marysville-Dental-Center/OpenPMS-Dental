// CLAIM-ENCLOSURES-2 (docs/specs/claim-enclosures.md): without a window or a database. Attachments set to By Mail for a payer that takes them
// electronically (which payer channel counts, the payers read once and only when needed, an API that fails gives no warning, the question at
// send); and the image type kept for an attached image (a DICOM file is a radiograph, which names can be kept, which attachments are
// radiographs, and radiographs in the report types the requirement check reads). Fictional payers only.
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
using Claim=OpenPmsDentalBusiness.Claim;//the specification's Claim (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.Claim
using ClaimAttach=OpenPmsDentalBusiness.ClaimAttach;//the specification's ClaimAttach is OpenPmsDentalBusiness.Api.ClaimAttach

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MailedAttachmentsTests {
		private static ClearinghousePayerChannel Electronic(string state="Ok",bool? isSupported=true,params string[] arrayTransactions) {
			List<string> listTransactions=arrayTransactions.Length>0 ? arrayTransactions.ToList()
				: new List<string> { OpenPmsApiMailedAttachments.TransactionClaims,OpenPmsApiMailedAttachments.TransactionAttachments };
			return new ClearinghousePayerChannel { Channel="Electronic",State=state,Transactions=listTransactions,
				AttachmentLimits=isSupported==null ? null : new ClearinghouseAttachmentLimits { Supported=isSupported } };
		}

		private static ClearinghousePayer Payer(long payerNum,string payerId,params ClearinghousePayerChannel[] arrayChannels) {
			return new ClearinghousePayer { PayerNum=payerNum,Name="Example Payer "+payerNum,PayerIds=new List<string> { payerId },
				CarrierNums=new List<long>(),Channels=arrayChannels.ToList() };
		}

		private static OpenPmsApiAttachmentRequirements.ClaimToCheck Claim(long claimNum,string electId,bool isByMail) {
			return new OpenPmsApiAttachmentRequirements.ClaimToCheck { ClaimNum=claimNum,ElectId=electId,IsAttachmentsByMail=isByMail };
		}

		[TestMethod]
		public void TakesAttachmentsElectronically_OnlyAnElectronicChannelCarryingClaimsAndAttachments() {
			Assert.IsTrue(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",Electronic())));
			Assert.IsTrue(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",Electronic("Degraded"))),
				"Degraded leaves out of Transactions what is paused, so Attachments listed still go.");
			Assert.IsTrue(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",Electronic(isSupported:null))),"No limits known.");
			Assert.IsFalse(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",Electronic("Down"))));
			Assert.IsFalse(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",Electronic("Disabled"))));
			Assert.IsFalse(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",Electronic(isSupported:false))));
			Assert.IsFalse(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",Electronic("Ok",true,"Claims837"))),
				"Claims only: the attachments go by fax or mail.");
			Assert.IsFalse(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",Electronic("Ok",true,"Attachments"))));
			ClearinghousePayerChannel channelMail=Electronic();
			channelMail.Channel="Mail";
			Assert.IsFalse(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(Payer(1,"EX1",channelMail)));
			Assert.IsFalse(OpenPmsApiMailedAttachments.TakesAttachmentsElectronically(null));
		}

		[TestMethod]
		public void ByMailToElectronic_OnlyTheClaimsByMail_ToAPayerThatTakesThem() {
			List<ClearinghousePayer> listPayers=new List<ClearinghousePayer> {
				Payer(1,"EX1",Electronic()),
				Payer(2,"EX2",Electronic(isSupported:false)),
			};
			int calls=0;
			HashSet<long> hashSet=OpenPmsApiMailedAttachments.GetClaimNumsByMailToElectronic(new[] {
				Claim(11,"EX1",isByMail:true),
				Claim(12,"EX1",isByMail:false),
				Claim(13,"EX2",isByMail:true),
				Claim(14,"UNKNOWN",isByMail:true),
				Claim(15,"ex1",isByMail:true),//the payer ID ignoring case, as the requirement check finds it
			},() => { calls++; return listPayers; });
			CollectionAssert.AreEquivalent(new long[] { 11,15 },hashSet.ToList());
			Assert.AreEqual(1,calls,"The payers are read once.");
		}

		[TestMethod]
		public void NoClaimByMail_ReadsNoPayers() {
			HashSet<long> hashSet=OpenPmsApiMailedAttachments.GetClaimNumsByMailToElectronic(new[] { Claim(11,"EX1",isByMail:false) },
				() => throw new AssertFailedException("The payers are not read."));
			Assert.AreEqual(0,hashSet.Count);
		}

		[TestMethod]
		public void ApiThatFails_GivesNoWarning() {
			HashSet<long> hashSet=OpenPmsApiMailedAttachments.GetClaimNumsByMailToElectronic(new[] { Claim(11,"EX1",isByMail:true) },
				() => throw new ApiException("listClearinghousePayers",0,"","","No connection could be made."));
			Assert.AreEqual(0,hashSet.Count);
		}

		[TestMethod]
		public void Question_NamesEachClaim_AtMostFifteenLines() {
			string question=OpenPmsApiMailedAttachments.GetQuestion(new List<string> { "Example, Pat, 12/01/2026, Example Dental" });
			StringAssert.Contains(question,"Example, Pat, 12/01/2026, Example Dental");
			StringAssert.Contains(question,"Electronically");
			StringAssert.EndsWith(question,"Send them by mail anyway?");
			List<string> listLines=Enumerable.Range(1,20).Select(x => "Claim line "+x.ToString("00")).ToList();
			question=OpenPmsApiMailedAttachments.GetQuestion(listLines);
			StringAssert.Contains(question,"Claim line 15");
			Assert.IsFalse(question.Contains("Claim line 16"));
			StringAssert.Contains(question,"and 5 more");
		}

		[TestMethod]
		public void KindOfDocument_DicomIsARadiograph_ElseTheDocumentsOwnType() {
			Assert.AreEqual(ImageType.Radiograph,ClaimAttachKinds.GetKindOfDocument(ImageType.Radiograph,"bitewing.png"));
			Assert.AreEqual(ImageType.Radiograph,ClaimAttachKinds.GetKindOfDocument(ImageType.Document,"pano.dcm"));
			Assert.AreEqual(ImageType.Photo,ClaimAttachKinds.GetKindOfDocument(ImageType.Photo,"smile.jpg"));
			Assert.AreEqual(ImageType.Attachment,ClaimAttachKinds.GetKindOfDocument(ImageType.Attachment,"pasted.png"),"A pasted or snipped image.");
			Assert.AreEqual(ImageType.Document,ClaimAttachKinds.GetKindOfDocument(ImageType.Document,null));
		}

		[TestMethod]
		public void Recordable_NotBlank_AtMost255() {
			Assert.IsTrue(ClaimAttachKinds.IsRecordable("20261216_1.jpg"));
			Assert.IsTrue(ClaimAttachKinds.IsRecordable(new string('a',255)));
			Assert.IsFalse(ClaimAttachKinds.IsRecordable(new string('a',256)));
			Assert.IsFalse(ClaimAttachKinds.IsRecordable(" "));
			Assert.IsFalse(ClaimAttachKinds.IsRecordable(null));
		}

		[TestMethod]
		public void HasRadiograph_ByTheAttachmentsFileNames() {
			HashSet<string> hashSetRadiographs=new HashSet<string>(StringComparer.Ordinal) { "1_bitewing.png" };
			List<ClaimAttach> listAttaches=new List<ClaimAttach> {
				new ClaimAttach { DisplayedFileName="smile.jpg",ActualFileName="2_smile.jpg" },
				new ClaimAttach { DisplayedFileName="bitewing.png",ActualFileName="1_bitewing.png" },
			};
			Assert.IsTrue(ClaimAttachKinds.HasRadiograph(listAttaches,hashSetRadiographs));
			Assert.IsFalse(ClaimAttachKinds.HasRadiograph(listAttaches.Take(1),hashSetRadiographs));
			Assert.IsFalse(ClaimAttachKinds.HasRadiograph(listAttaches,new HashSet<string> { "1_BITEWING.PNG" }),"File names compare ordinally.");
			Assert.IsFalse(ClaimAttachKinds.HasRadiograph(null,hashSetRadiographs));
		}

		[TestMethod]
		public void ReportTypes_AnAttachedRadiograph_ShowsRadiographs() {
			Claim claim=new Claim { AttachedFlags="Elect",AttachmentID="" };
			claim.Attachments=new List<ClaimAttach> { new ClaimAttach { ActualFileName="1_bitewing.png" } };
			CollectionAssert.AreEquivalent(new[] { "OZ" },OpenPmsApiAttachmentRequirements.GetReportTypesOnClaim(claim).ToList());
			CollectionAssert.AreEquivalent(new[] { "OZ","RB" },OpenPmsApiAttachmentRequirements.GetReportTypesOnClaim(claim,hasRadiographImage:true).ToList());
		}
	}
}

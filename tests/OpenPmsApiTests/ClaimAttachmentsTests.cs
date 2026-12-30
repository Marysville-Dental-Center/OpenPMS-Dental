// CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9; docs/port-notes/CH-ATTACH.md): the rules of claim attachments for the OpenPMS API
// connection, without a window or a database: which connection they hold for, the attachment ID the program makes, the files the API can print,
// the refusal and the Send Claims warning (no file names in it), and when a claim has something attached; CLAIM-FILES
// (docs/specs/claim-attach-files.md): a PDF's and TIFF's pages once the API prints them, a Word document refused. Fictional file names only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimAttachmentsTests {
		[TestCleanup]
		public void Cleanup() {
			OpenPmsApiClaimAttachments.FuncIsAttachmentPagesServedOverride=null;
		}

		///<summary>CLAIM-FILES: a PDF's and a TIFF's pages are printable once the API lists AttachmentPages on /clearinghouse/mailings; a Word
		///document never is.</summary>
		[TestMethod]
		public void IsPrintable_PdfAndTiff_OnlyWhenTheApiPrintsTheirPages() {
			OpenPmsApiClaimAttachments.FuncIsAttachmentPagesServedOverride=() => false;
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsPrintable("narrative.pdf"));
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsPrintable("perio.tiff"));
			OpenPmsApiClaimAttachments.FuncIsAttachmentPagesServedOverride=() => true;
			foreach(string fileName in new[] { "narrative.pdf","perio.TIF","perio.tiff" }) {
				Assert.IsTrue(OpenPmsApiClaimAttachments.IsPrintable(fileName),fileName);
				Assert.AreEqual("",OpenPmsApiClaimAttachments.GetRefusal(fileName),fileName);
			}
			foreach(string fileName in new[] { "letter.doc","letter.docx","notes.txt","chart.emf" }) {
				Assert.IsFalse(OpenPmsApiClaimAttachments.IsPrintable(fileName),fileName);
			}
		}

		///<summary>CLAIM-FILES: no session, so no capabilities: the API is not taken to print pages.</summary>
		[TestMethod]
		public void IsAttachmentPagesServed_FalseWithoutASession() {
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsAttachmentPagesServed());
			Assert.AreEqual("AttachmentPages",OpenPmsApiClaimAttachments.FeatureAttachmentPages);
			Assert.AreEqual("/clearinghouse/mailings",OpenPmsApiClaimAttachments.ResourcePathMailings);
		}

		///<summary>CLAIM-FILES: a Word document is refused with how to save it as a PDF, whether or not the API prints pages.</summary>
		[TestMethod]
		public void GetRefusal_Word_SaysSaveItAsAPdf() {
			foreach(bool isServed in new[] { false,true }) {
				OpenPmsApiClaimAttachments.FuncIsAttachmentPagesServedOverride=() => isServed;
				foreach(string fileName in new[] { "letter.doc","letter.DOCX" }) {
					string refusal=OpenPmsApiClaimAttachments.GetRefusal(fileName);
					StringAssert.Contains(refusal,"Word document",fileName);
					StringAssert.Contains(refusal,"save it as a PDF",fileName);
				}
			}
		}

		private static string NameAttachments(string? reason) {
			return OpenPmsApiClaimAttachments.NameAttachments(reason,new List<ClaimAttach> { new ClaimAttach { ClaimAttachNum=12,DisplayedFileName="narrative.pdf" },
				new ClaimAttach { ClaimAttachNum=5,DisplayedFileName="attachment 12.pdf" },new ClaimAttach { ClaimAttachNum=32,DisplayedFileName="chart $1.pdf" },new ClaimAttach { ClaimAttachNum=13,DisplayedFileName="" } });
		}

		///<summary>CLAIM-FILES: the API names one file that it cannot print by its number, mostly in the middle of the sentence; staff see which file it is.</summary>
		[TestMethod]
		public void NameAttachments_TheFileAfterItsNumber_Once() {
			const string NAMED="the claim's attachment 12 (narrative.pdf) is larger than the clearinghouse prints (32 MB)";
			Assert.AreEqual(NAMED,NameAttachments("the claim's attachment 12 is larger than the clearinghouse prints (32 MB)"));
			Assert.AreEqual(NAMED,NameAttachments(NAMED),"a second time");
			Assert.AreEqual("Attachment 32 (chart $1.pdf) and attachment 5 (attachment 12.pdf) cannot be read.",NameAttachments("Attachment 32 and attachment 5 cannot be read."));
			Assert.AreEqual("",NameAttachments(null));
			Assert.AreEqual("attachment 12",OpenPmsApiClaimAttachments.NameAttachments("attachment 12",null));
		}

		[TestMethod]
		public void NameAttachments_AComma_OrAPoint_AfterTheNumber() {
			Assert.AreEqual("the claim's primary EOB, attachment 12 (narrative.pdf), cannot be read",NameAttachments("the claim's primary EOB, attachment 12, cannot be read"));
			Assert.AreEqual("Take away attachment 12 (narrative.pdf).",NameAttachments("Take away attachment 12."));
		}

		///<summary>A text about all of them has no attachment's number, whatever other numbers are in it.</summary>
		[TestMethod]
		public void NameAttachments_AnotherNumber_IsNone() {
			foreach(string reason in new[] { "the claim has more attachments than the payer's site takes (5)","the attachments 12 and 5","attachment (12)","attachment number 12","attachment  12","attachment12","attachment, 12 pages",
				"reattachment 12","attachment 12b" }) {
				Assert.AreEqual(reason,NameAttachments(reason));
			}
		}

		///<summary>Of a file that is not on the claim any more, or has no name; and one at the end of a text as long as Edit Claim cuts it, which may have lost digits.</summary>
		[TestMethod]
		public void NameAttachments_ANumberThatIsNotTheClaims_TheTextUnchanged() {
			foreach(string reason in new[] { "the claim's attachment 14 cannot be read","the claim's attachment 120 cannot be read","the claim's attachment 1 cannot be read","the claim's attachment 13 cannot be read",
				"the claim's attachment 99999999999999999999 cannot be read",
				"attachment 12".PadLeft(OpenPmsApiClaimDelivery.MaxReasonLength) }) {
				Assert.AreEqual(reason,NameAttachments(reason));
			}
		}

		///<summary>CLAIM-FILES: what the API says of a file that it cannot print stands in the Delivery row in its own words.</summary>
		[TestMethod]
		public void ARefusedAttachment_IsSaidInTheDeliveryRow() {
			const string REASON="the claim's attachment 12 needs a password to open. Attach one without a password.";
			ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.GetState(new OpenPmsDentalBusiness.Api.ClearinghouseDelivery { State=OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient.StateFailed,
				Parts=new List<OpenPmsDentalBusiness.Api.ClearinghouseDeliveryPart> { new OpenPmsDentalBusiness.Api.ClearinghouseDeliveryPart { State=OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient.StateFailed,FailReason=REASON,
					MayBeWithPayer=false } } });
			StringAssert.Contains(OpenPmsApiClaimDelivery.GetText(claimDeliveryState,x => x),REASON);
			StringAssert.Contains(OpenPmsApiClaimsToSend.GetReasonText(null,null,REASON,x => x),REASON);
		}

		[TestMethod]
		public void IsApiConnection_OnlyTheOpenPmsApi() {
			Assert.IsTrue(OpenPmsApiClaimAttachments.IsApiConnection(new Clearinghouse { CommBridge=EclaimsCommBridge.OpenPmsApi }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsApiConnection(new Clearinghouse { CommBridge=EclaimsCommBridge.ClaimConnect }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsApiConnection(new Clearinghouse { CommBridge=EclaimsCommBridge.EDS }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsApiConnection(new Clearinghouse { CommBridge=EclaimsCommBridge.None }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsApiConnection(null));
		}

		///<summary>OPMS and the claim number, written invariantly whatever the culture (no group separators).</summary>
		[TestMethod]
		public void GetAttachmentId_OpmsAndTheClaimNumber_Invariant() {
			CultureInfo cultureInfoBefore=Thread.CurrentThread.CurrentCulture;
			try {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("ar-SA");
				Assert.AreEqual("OPMS1234",OpenPmsApiClaimAttachments.GetAttachmentId(1234));
				Thread.CurrentThread.CurrentCulture=new CultureInfo("de-DE");
				Assert.AreEqual("OPMS1234567",OpenPmsApiClaimAttachments.GetAttachmentId(1234567));
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfoBefore;
			}
		}

		[TestMethod]
		public void IsPrintable_ImagesOnly_ByExtension_AnyCase() {
			OpenPmsApiClaimAttachments.FuncIsAttachmentPagesServedOverride=() => false;//CLAIM-FILES: the API prints no PDF pages
			foreach(string fileName in new[] { "bitewing-right.jpg","pa-30.JPEG","pano.png","ceph.bmp","intraoral.Gif"," photo.jpg " }) {
				Assert.IsTrue(OpenPmsApiClaimAttachments.IsPrintable(fileName),fileName);
			}
			foreach(string? fileName in new[] { "narrative.pdf","xray.tif","xray.TIFF","scan.tga","chart.emf","noextension","","   ",null,"image.jpg.exe" }) {
				Assert.IsFalse(OpenPmsApiClaimAttachments.IsPrintable(fileName),fileName??"null");
			}
		}

		[TestMethod]
		public void GetRefusal_EmptyForAnImage_ReasonOtherwise() {
			OpenPmsApiClaimAttachments.FuncIsAttachmentPagesServedOverride=() => false;//CLAIM-FILES: the API prints no PDF pages
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetRefusal("bitewing-right.jpg"));
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("narrative.pdf"),"a PDF");
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("xray.tiff"),"a TIFF image");
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("chart.emf"),"(.emf)");
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("noextension"),"without an extension");
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("narrative.pdf"),"JPEG, PNG, BMP or GIF");
			Assert.IsFalse(OpenPmsApiClaimAttachments.GetRefusal("narrative.pdf").Contains("Open Dental"));
		}

		///<summary>The warning names the kinds of file, never the files (a file name may name the patient).</summary>
		[TestMethod]
		public void GetWarning_ExtensionsOnly_NoFileNames() {
			OpenPmsApiClaimAttachments.FuncIsAttachmentPagesServedOverride=() => false;//CLAIM-FILES: the API prints no PDF pages
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetWarning(null));
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetWarning(new List<ClaimAttach>()));
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetWarning(new List<ClaimAttach> {
				new ClaimAttach { DisplayedFileName="bitewing-right.jpg",ActualFileName="123_bitewing-right.jpg" } }));
			string warningOne=OpenPmsApiClaimAttachments.GetWarning(new List<ClaimAttach> {
				new ClaimAttach { DisplayedFileName="bitewing-right.jpg",ActualFileName="123_bitewing-right.jpg" },
				new ClaimAttach { DisplayedFileName="Goldtest narrative.pdf",ActualFileName="124_Goldtest narrative.pdf" } });
			Assert.AreEqual("Attached file the OpenPMS API cannot print (.pdf)",warningOne);
			string warningSeveral=OpenPmsApiClaimAttachments.GetWarning(new List<ClaimAttach> {
				new ClaimAttach { DisplayedFileName="Goldtest narrative.pdf",ActualFileName="124_Goldtest narrative.pdf" },
				new ClaimAttach { DisplayedFileName="xray.tif",ActualFileName="125_xray.tif" },
				new ClaimAttach { DisplayedFileName="second.pdf",ActualFileName="126_second.pdf" } });
			Assert.AreEqual("3 attached files the OpenPMS API cannot print (.pdf, .tif)",warningSeveral);
			Assert.IsFalse(warningSeveral.Contains("Goldtest"));
		}

		[TestMethod]
		public void HasAttachments_ImagesCountsAndBoxes_NotTheTransmissionAlone() {
			Assert.IsFalse(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags="" }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags="Mail" }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags="Elect" }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags=null!,AttachmentID="OPMS1234" }));
			Assert.IsTrue(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags="Elect",
				Attachments=new List<ClaimAttach> { new ClaimAttach { ActualFileName="1_bitewing.jpg" } } }));
			Assert.IsTrue(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags="Mail",Radiographs=2 }));
			Assert.IsTrue(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags="",AttachedImages=1 }));
			Assert.IsTrue(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags="",AttachedModels=1 }));
			foreach(string flag in new[] { "EoB","Note","Perio","Misc" }) {
				Assert.IsTrue(OpenPmsApiClaimAttachments.HasAttachments(new Claim { AttachedFlags="Elect,"+flag }),flag);
			}
		}
	}
}

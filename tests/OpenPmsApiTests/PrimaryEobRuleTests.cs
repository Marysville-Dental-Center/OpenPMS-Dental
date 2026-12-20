// PRIMARY-EOB (docs/specs/primary-eob-attach.md, sections 1 and 2; docs/port-notes/PRIMARY-EOB.md): the OpenPMS API's rule for a secondary claim's
// primary EOB among its attachments, with the API's own test cases; what an EOB may be; the Send Claims warning and Attach Images' refusal for a
// secondary and a primary, a TIFF, a WebP and a file that is not the EOB; and, without a database, the primary claims, their payments, the folder's
// words and the attachment's shown name. Fictional file names, payers and numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PrimaryEobRuleTests {
		private static ClaimAttach Attach(string displayedFileName) {
			return new ClaimAttach { DisplayedFileName=displayedFileName,ActualFileName="20261219_1234"+System.IO.Path.GetExtension(displayedFileName) };
		}

		///<summary>The API's test cases (is_eob_name): the prefixes as written, the word EOB in any case as a whole word.</summary>
		[TestMethod]
		public void IsEobName_TheApisCases() {
			foreach(string name in new[] { "PrimaryEOB_claim1.pdf","MedicalEOB_scan.jpg","EOB.pdf","primary eob 2026.png","scan_Eob-1.jpg" }) {
				Assert.IsTrue(OpenPmsApiClaimAttachments.IsEobName(name),name);
			}
			foreach(string? name in new[] { "Teobaldo.png","bmx.jpg","jeobs.pdf","","radiograph.png",null }) {
				Assert.IsFalse(OpenPmsApiClaimAttachments.IsEobName(name),name??"null");
			}
		}

		///<summary>The prefixes count as written; a letter of another script is a letter too; digits and the other boundaries are not.</summary>
		[TestMethod]
		public void IsEobName_PrefixCaseCounts_UnicodeLettersAreLetters() {
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsEobName("primaryeob_claim1.pdf"),"the prefix in another case, and no whole word");
			Assert.IsTrue(OpenPmsApiClaimAttachments.IsEobName("PrimaryEOB_x"),"the prefix alone");
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsEobName("éob.pdf"),"é is a letter");
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsEobName("eobé.pdf"),"é is a letter");
			Assert.IsTrue(OpenPmsApiClaimAttachments.IsEobName("2026eob1.pdf"),"digits are boundaries");
			Assert.IsTrue(OpenPmsApiClaimAttachments.IsEobName("jeob eob.pdf"),"the second occurrence is a whole word");
			Assert.IsTrue(OpenPmsApiClaimAttachments.IsEobName("eob"),"the word alone");
		}

		///<summary>The rule holds for a secondary only (eob_for_claim): a primary's, a tertiary's or a preauthorization's file of that name is not its
		///EOB.</summary>
		[TestMethod]
		public void IsEob_SecondaryOnly() {
			Assert.IsTrue(OpenPmsApiClaimAttachments.IsEob("S",Attach("PrimaryEOB_2026-12-10_2p.pdf")));
			foreach(string? claimType in new[] { "P","Other","PreAuth","Cap","",null }) {
				Assert.IsFalse(OpenPmsApiClaimAttachments.IsEob(claimType,Attach("PrimaryEOB_2026-12-10_2p.pdf")),claimType??"null");
			}
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsEob("S",Attach("bitewing-right.jpg")));
			Assert.IsFalse(OpenPmsApiClaimAttachments.IsEob("S",null));
		}

		[TestMethod]
		public void IsSendableEob_PdfAndPictures_NotTiff() {
			foreach(string name in new[] { "a.pdf","a.PDF","a.jpg","a.jpeg","a.png","a.bmp","a.gif","a.webp" }) {
				Assert.IsTrue(OpenPmsApiClaimAttachments.IsSendableEob(name),name);
			}
			foreach(string? name in new[] { "a.tif","a.tiff","a.doc","a","",null }) {
				Assert.IsFalse(OpenPmsApiClaimAttachments.IsSendableEob(name),name??"null");
			}
		}

		///<summary>Attach Images' refusal: a secondary's EOB the API may send is let through (a PDF and a WebP too); a TIFF EOB, an EOB-named PDF on a
		///primary and a PDF that is not the EOB are refused as before.</summary>
		[TestMethod]
		public void GetRefusal_SecondarysSendableEob_LetThrough_RestAsBefore() {
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetRefusal("S",Attach("PrimaryEOB_2026-12-10_2p.pdf")));
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetRefusal("S",Attach("PrimaryEOB_2026-12-10_1p.webp")));
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetRefusal("S",Attach("bitewing-right.jpg")),"a picture as always");
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("S",Attach("PrimaryEOB_2026-12-10_1p.tif")),"a TIFF image");
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("P",Attach("PrimaryEOB_2026-12-10_2p.pdf")),"a PDF");
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("S",Attach("narrative.pdf")),"a PDF");
			StringAssert.Contains(OpenPmsApiClaimAttachments.GetRefusal("S",Attach("photo.webp")),"(.webp)","a WebP that is not the EOB is no claim image");
		}

		///<summary>The Warnings column: nothing about a secondary's EOB the API may send; a TIFF EOB is named; every file on a primary and every file
		///that is not the EOB as before; no file names.</summary>
		[TestMethod]
		public void GetWarning_SecondarysEob_NotWarned_TiffEobNamed() {
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetWarning("S",null));
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetWarning("S",new List<ClaimAttach> { Attach("PrimaryEOB_2026-12-10_2p.pdf") }));
			Assert.AreEqual("",OpenPmsApiClaimAttachments.GetWarning("S",new List<ClaimAttach> { Attach("PrimaryEOB_2026-12-10_1p.webp") }));
			Assert.AreEqual("Attached EOB the OpenPMS API cannot send (.tif)",
				OpenPmsApiClaimAttachments.GetWarning("S",new List<ClaimAttach> { Attach("PrimaryEOB_2026-12-10_1p.tif") }));
			Assert.AreEqual("2 attached EOBs the OpenPMS API cannot send (.tif, .tiff)",OpenPmsApiClaimAttachments.GetWarning("S",
				new List<ClaimAttach> { Attach("PrimaryEOB_2026-12-10_1p.tif"),Attach("Goldtest EOB.tiff") }));
			Assert.AreEqual("Attached file the OpenPMS API cannot print (.pdf)",
				OpenPmsApiClaimAttachments.GetWarning("P",new List<ClaimAttach> { Attach("PrimaryEOB_2026-12-10_2p.pdf") }),"a primary as today");
			string warning=OpenPmsApiClaimAttachments.GetWarning("S",new List<ClaimAttach> {
				Attach("PrimaryEOB_2026-12-10_1p.tif"),Attach("Goldtest narrative.pdf"),Attach("PrimaryEOB_2026-12-11_2p.pdf"),Attach("photo.webp") });
			Assert.AreEqual("Attached EOB the OpenPMS API cannot send (.tif),2 attached files the OpenPMS API cannot print (.pdf, .webp)",warning);
			Assert.IsFalse(warning.Contains("Goldtest"));
		}

		[TestMethod]
		public void HasEobAttached_ASendableEobOnASecondary() {
			Assert.IsTrue(OpenPmsApiClaimAttachments.HasEobAttached("S",new List<ClaimAttach> { Attach("bitewing.jpg"),Attach("PrimaryEOB_2026-12-10_2p.pdf") }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.HasEobAttached("S",new List<ClaimAttach> { Attach("PrimaryEOB_2026-12-10_1p.tif") }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.HasEobAttached("P",new List<ClaimAttach> { Attach("PrimaryEOB_2026-12-10_2p.pdf") }));
			Assert.IsFalse(OpenPmsApiClaimAttachments.HasEobAttached("S",null));
		}

		///<summary>A secondary with two primaries (one with a payment by total, whose claim procedure has no procedure) and a primary of another
		///procedure: the primaries are the P claims on the secondary's procedures, whatever their status; their payments the distinct numbers.</summary>
		[TestMethod]
		public void PrimaryClaimsAndPayments_OnTheSecondarysProcedures() {
			const long patNum=7;
			Claim claimSecondary=new Claim { ClaimNum=30,PatNum=patNum,ClaimType="S" };
			List<Claim> listClaims=new List<Claim> {
				claimSecondary,
				new Claim { ClaimNum=10,PatNum=patNum,ClaimType="P",ClaimStatus="R" },
				new Claim { ClaimNum=11,PatNum=patNum,ClaimType="P",ClaimStatus="S" },
				new Claim { ClaimNum=12,PatNum=patNum,ClaimType="P",ClaimStatus="R" },//another procedure
				new Claim { ClaimNum=13,PatNum=patNum,ClaimType="PreAuth",ClaimStatus="R" },//a preauthorization of the same procedure
			};
			List<ClaimProc> listClaimProcs=new List<ClaimProc> {
				new ClaimProc { ClaimNum=30,ProcNum=100 },
				new ClaimProc { ClaimNum=30,ProcNum=101 },
				new ClaimProc { ClaimNum=10,ProcNum=100,ClaimPaymentNum=500 },
				new ClaimProc { ClaimNum=10,ProcNum=0,ClaimPaymentNum=502 },//by total
				new ClaimProc { ClaimNum=11,ProcNum=101,ClaimPaymentNum=501 },
				new ClaimProc { ClaimNum=11,ProcNum=101,ClaimPaymentNum=500 },//a supplemental on the same check
				new ClaimProc { ClaimNum=12,ProcNum=102,ClaimPaymentNum=503 },
				new ClaimProc { ClaimNum=13,ProcNum=100,ClaimPaymentNum=0 },
				new ClaimProc { ClaimNum=0,ProcNum=100 },//an estimate
			};
			List<long> listClaimNums=PrimaryEobs.GetPrimaryClaimNums(claimSecondary,listClaimProcs,listClaims);
			CollectionAssert.AreEqual(new long[] { 10,11 },listClaimNums);
			CollectionAssert.AreEqual(new long[] { 500,501,502 },PrimaryEobs.GetClaimPaymentNums(listClaimNums,listClaimProcs));
		}

		///<summary>Three payments, one a bulk check, one with no scans (left out): ordered by check date; the scans in the order scanned.</summary>
		[TestMethod]
		public void BuildPayments_ScansOnly_BulkCheckCounted_ByDate() {
			const long patNum=7;
			Dictionary<long,ClaimPayment> dictPayments=new Dictionary<long,ClaimPayment> {
				{ 500,new ClaimPayment { ClaimPaymentNum=500,CheckDate=new DateTime(2026,12,10),CheckNum="4417",CarrierName="Example Dental Plan",CheckAmt=1284 } },
				{ 501,new ClaimPayment { ClaimPaymentNum=501,CheckDate=new DateTime(2026,12,2),CheckNum="77",CarrierName="Example Dental Plan",CheckAmt=96 } },
				{ 502,new ClaimPayment { ClaimPaymentNum=502,CheckDate=new DateTime(2026,12,1),CheckNum="78",CarrierName="Example Dental Plan",CheckAmt=40 } },
			};
			Dictionary<long,List<EobAttach>> dictScans=new Dictionary<long,List<EobAttach>> {
				{ 500,new List<EobAttach> { new EobAttach { EobAttachNum=2,DateTCreated=new DateTime(2026,12,11,9,5,0),FileName="b.tif" },
					new EobAttach { EobAttachNum=1,DateTCreated=new DateTime(2026,12,11,9,0,0),FileName="a.pdf" } } },
				{ 501,new List<EobAttach> { new EobAttach { EobAttachNum=3,DateTCreated=new DateTime(2026,12,3),FileName="c.jpg" } } },
				{ 502,new List<EobAttach>() },
			};
			Dictionary<long,long[]> dictPatNums=new Dictionary<long,long[]> { { 500,new long[] { patNum,8,9,10,8 } },{ 501,new long[] { patNum } },{ 502,new long[] { patNum } } };
			List<PrimaryEobPayment> listPayments=PrimaryEobs.BuildPayments(patNum,new long[] { 500,501,502 },x => dictPayments[x],x => dictScans[x],
				x => dictPatNums[x]);
			CollectionAssert.AreEqual(new long[] { 501,500 },listPayments.Select(x => x.ClaimPayment.ClaimPaymentNum).ToArray(),"by check date; 502 has no scans");
			Assert.IsFalse(listPayments[0].IsBulkCheck);
			Assert.IsTrue(listPayments[1].IsBulkCheck);
			Assert.AreEqual(3,listPayments[1].CountOtherPatients);
			CollectionAssert.AreEqual(new long[] { 1,2 },listPayments[1].ListEobAttaches.Select(x => x.EobAttachNum).ToArray(),"in the order scanned");
		}

		[TestMethod]
		public void Words_TitleNoteAndShownName() {
			CultureInfo cultureInfoBefore=Thread.CurrentThread.CurrentCulture;
			try {
				CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
				cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
				Thread.CurrentThread.CurrentCulture=cultureInfo;
				PrimaryEobPayment payment=new PrimaryEobPayment { CountOtherPatients=3,ClaimPayment=new ClaimPayment {
					CarrierName="Example Dental Plan",CheckNum="4417",CheckDate=new DateTime(2026,12,10),CheckAmt=1284 } };
				Assert.AreEqual("Primary EOB: Example Dental Plan, check 4417, 12/10/2026, $1,284.00",PrimaryEobs.GetFolderTitle(payment));
				CollectionAssert.AreEqual(new[] { "(also pays 3 other patients: pick this patient's pages)" },PrimaryEobs.GetFolderNoteLines(payment,false));
				CollectionAssert.AreEqual(new[] { "(also pays 3 other patients: pick this patient's pages)","(the claim already has a primary EOB attached)" },
					PrimaryEobs.GetFolderNoteLines(payment,true));
				payment.CountOtherPatients=1;
				CollectionAssert.AreEqual(new[] { "(also pays 1 other patient: pick this patient's pages)" },PrimaryEobs.GetFolderNoteLines(payment,false));
				payment.CountOtherPatients=0;
				Assert.AreEqual(0,PrimaryEobs.GetFolderNoteLines(payment,false).Count,"not a bulk check: no note");
				Assert.AreEqual("Page 2 of 3",PrimaryEobs.GetPageLine(2,3));
				Assert.AreEqual("This file cannot be sent as the EOB (.tif)",PrimaryEobs.GetUnsendableText("scan.TIF"));
				Thread.CurrentThread.CurrentCulture=new CultureInfo("ar-SA");
				Assert.AreEqual("PrimaryEOB_2026-12-10_2p.pdf",PrimaryEobs.GetDisplayedFileName(new DateTime(2026,12,10),2,".PDF"),"invariant, whatever the culture");
				Assert.IsTrue(OpenPmsApiClaimAttachments.IsEob("S",new ClaimAttach { DisplayedFileName=PrimaryEobs.GetDisplayedFileName(new DateTime(2026,12,10),1,".jpg") }),
					"the API takes the shown name as the EOB");
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfoBefore;
			}
		}

		[TestMethod]
		public void ScanKind_PicturesPdfAndTheRest() {
			Assert.AreEqual(PrimaryEobScanKind.Pdf,PrimaryEobs.GetScanKind("eob.PDF"));
			foreach(string name in new[] { "a.jpg","a.jpeg","a.png","a.bmp","a.gif" }) {
				Assert.AreEqual(PrimaryEobScanKind.Picture,PrimaryEobs.GetScanKind(name),name);
			}
			foreach(string? name in new[] { "a.tif","a.tiff","a.webp","a.doc","a",null }) {
				Assert.AreEqual(PrimaryEobScanKind.Unsendable,PrimaryEobs.GetScanKind(name),name??"null");
			}
		}
	}
}

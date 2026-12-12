// SP-STMT (docs/specs/scheduled-processes-api.md, section 4): the print batch of an OpenPMS API statement run as the Billing window prints it
// (StatementMailingPdf): the API's document as it is, or, with the inserter barcode on, each statement's pages joined in the batch's order. No
// database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PdfLibraryTests {
	[TestClass]
	public class StatementMailingPdfTests {
		private static byte[] MakePdf(int pages) {
			using PdfDocument pdfDocument=new PdfDocument();
			for(int i=0;i<pages;i++) {
				pdfDocument.AddPage();
			}
			using MemoryStream memoryStream=new MemoryStream();
			pdfDocument.Save(memoryStream,closeStream:false);
			return memoryStream.ToArray();
		}

		private static int CountPages(byte[] pdf) {
			using MemoryStream memoryStream=new MemoryStream(pdf);
			using PdfDocument pdfDocument=PdfReader.Open(memoryStream,PdfDocumentOpenMode.Import);
			return pdfDocument.PageCount;
		}

		[TestMethod]
		public void GetPrintDocument_BarcodeOff_TheApisDocumentAsItIs() {
			byte[] whole=MakePdf(4);
			int countOne=0;
			WorkflowStatementMailing mailing=new WorkflowStatementMailing { MailingNum=9,StatementNums=new List<long> { 1,2 } };
			byte[] pdf=StatementMailingPdf.GetPrintDocument(mailing,false,x => whole,x => { countOne++; return MakePdf(1); },x => null);
			Assert.AreSame(whole,pdf);
			Assert.AreEqual(0,countOne,"Without the barcode the statements are not fetched one by one.");
		}

		[TestMethod]
		public void GetPrintDocument_BarcodeOn_JoinsEachStatementInOrderAndLeavesOutDeleted() {
			Dictionary<long,byte[]?> dictPdfs=new Dictionary<long,byte[]?> { { 1,MakePdf(1) },{ 2,null },{ 3,MakePdf(2) } };
			List<long> listFetched=new List<long>();
			WorkflowStatementMailing mailing=new WorkflowStatementMailing { MailingNum=9,StatementNums=new List<long> { 1,2,3 } };
			byte[] pdf=StatementMailingPdf.GetPrintDocument(mailing,true,x => throw new AssertFailedException("whole document fetched"),
				x => { listFetched.Add(x); return dictPdfs[x]; },x => null);
			CollectionAssert.AreEqual(new List<long> { 1,2,3 },listFetched,"In the batch's order.");
			Assert.AreEqual(3,CountPages(pdf),"Statement 2 left the batch: 1 + 2 pages.");
		}
	}
}

// SP-STMT (docs/specs/scheduled-processes-api.md, section 4): the print batch of a statement run (getStatementMailingDocument) as the Billing
// window prints it. With the inserter barcode on (25.3, BillingStatementInserterBarcode) each statement's pages are fetched on their own, so the
// program knows where each statement starts, joined in the batch's order and stamped as the Billing window stamped its own print document.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace OpenPmsDentalBusiness.Api {
	public static class StatementMailingPdf {
		///<summary>The batch's PDF to print. Without the barcode: the API's document as it is. With it: each statement's pages fetched on their own
		///(funcGetStatementPdf, null when the statement left the batch), joined and stamped with funcGetLayout's fields (null: the default spot).</summary>
		public static byte[] GetPrintDocument(WorkflowStatementMailing workflowStatementMailing,bool isBarcodeOn,Func<long,byte[]> funcGetWholePdf,
			Func<long,byte[]?> funcGetStatementPdf,Func<long,IEnumerable<SheetFieldDef>?> funcGetLayout)
		{
			if(!isBarcodeOn || workflowStatementMailing.StatementNums.Count==0) {
				return funcGetWholePdf(workflowStatementMailing.MailingNum);
			}
			List<byte[]> listPdfs=new List<byte[]>();
			List<IEnumerable<SheetFieldDef>?> listLayouts=new List<IEnumerable<SheetFieldDef>?>();
			foreach(long statementNum in workflowStatementMailing.StatementNums) {
				byte[]? pdf=funcGetStatementPdf(statementNum);
				if(pdf==null || pdf.Length==0) {
					continue;//Deleted since the run: left out, as the API leaves it out of the whole document.
				}
				listPdfs.Add(pdf);
				listLayouts.Add(funcGetLayout(statementNum));
			}
			return JoinAndStamp(listPdfs,listLayouts);
		}

		///<summary>Joins the statements' PDFs, each starting on a new sheet in the given order, and stamps the inserter barcode on every page (sequence
		///per statement, page n of m). A statement whose PDF cannot be read is refused as a whole: the batch is not printed half stamped.</summary>
		public static byte[] JoinAndStamp(IList<byte[]> listPdfs,IList<IEnumerable<SheetFieldDef>?> listLayouts) {
			using PdfDocument pdfDocumentOut=new PdfDocument();
			List<int> listPageCounts=new List<int>();
			foreach(byte[] pdf in listPdfs) {
				using MemoryStream memoryStream=new MemoryStream(pdf,writable:false);
				using PdfDocument pdfDocumentIn=PdfReader.Open(memoryStream,PdfDocumentOpenMode.Import);
				for(int i=0;i<pdfDocumentIn.PageCount;i++) {
					pdfDocumentOut.AddPage(pdfDocumentIn.Pages[i]);
				}
				listPageCounts.Add(pdfDocumentIn.PageCount);
			}
			StatementInserterBarcode.StampPrintDocument(pdfDocumentOut,listPageCounts,listLayouts.Select(x => x!).ToList());
			using MemoryStream memoryStreamOut=new MemoryStream();
			pdfDocumentOut.Save(memoryStreamOut,closeStream:false);
			return memoryStreamOut.ToArray();
		}
	}
}

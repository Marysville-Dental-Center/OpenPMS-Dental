// READS-BILLING (docs/port-notes/READS-BILLING.md): a statement as a CSV file and the text of its e-mail, from the OpenPMS API: getStatementCsv, whose file goes into the patient's images, and
// previewStatementEmail. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.StatementsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class StatementFilesTests {
		private static readonly byte[] _arrayCsv=Encoding.UTF8.GetBytes("Invoice/Statement Number,\r\n\"5\",\r\n");
		private static readonly B.Patient _patient=new B.Patient { PatNum=11,LName="Sampleton",FName="Anna" };
		private FormsKit _kit=null!;
		private string _contentType="text/csv; charset=utf-8";

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			ApiStatements.FuncGetSessionOverride=() => ApiRows.FuncGetSessionOverride!();
			TasksKit.FillDefs(new B.Def { DefNum=20,Category=B.DefCat.ImageCats,ItemName="First",ItemOrder=0,ItemValue="" },
				new B.Def { DefNum=21,Category=B.DefCat.ImageCats,ItemName="Statements",ItemOrder=1,ItemValue="S" });
			_kit.Api.Documents["/documents/Store"]=new JsonObject { ["Kind"]="Folder",["AcceptsFiles"]=true,["MaxFileBytes"]=10000 };
			_kit.Api.Serve(ApiOperations.UploadDocumentFile,call => new JsonObject { ["PatNum"]=11,["Folder"]="S/SampletonAnna11",["FileName"]="File_1.csv",["Path"]="S/SampletonAnna11/File_1.csv",
				["FileKey"]=call.Body["FileKey"]!.DeepClone(),["Size"]=20,["Sha256"]=call.Body["Sha256"]!.DeepClone() });
			_kit.Api.Serve(ApiOperations.CreateDocument,call => {
				JsonObject document=FormsKit.ToJson(new B.Document { DocNum=81 });
				FormsKit.Take(document,call.Body);
				return document;
			});
			_kit.Server.FuncRaw=x => x.PathAndQuery.StartsWith("/api/v1/workflow/statements/5/csv",StringComparison.Ordinal) ? new FakeRawAnswer { ContentType=_contentType,Body=_arrayCsv } : null;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiStatements.FuncGetSessionOverride=null;
			TasksKit.FillDefs();
			_kit.Dispose();
		}

		private static byte[] FileCsv(bool isExcludeTransfers) {
			return BillingReads.FileCsv(new B.Statement { StatementNum=5,PatNum=11,DocNum=77 },_patient,isExcludeTransfers);
		}

		///<summary>The bytes as the API made them, by the name that the program has always given, in the category of statements.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void ACsvFile_HasTheRowsOfTheDocument_AndGoesIntoThePatientsImages(bool isExcludeTransfers) {
			CollectionAssert.AreEqual(_arrayCsv,FileCsv(isExcludeTransfers));
			JsonObject record=_kit.GetBody();
			_kit.AssertRequests("GET /workflow/statements/5/csv?ExcludeTransfers="+(isExcludeTransfers ? "true" : "false"),"GET /documents/Store","POST /documents/Files","POST /documents");
			CollectionAssert.AreEqual(_arrayCsv,_kit.Api.ListFiles.Single().file);
			JsonObject file=_kit.Api.ListFiles.Single().body;
			Assert.AreEqual("11 .csv StatementCsv",file["PatNum"]+" "+file["Extension"]+" "+file["Origin"]);
			Assert.AreEqual("11 21 Document SampletonAnna77.csv StatementCsv",record["PatNum"]+" "+record["DocCategory"]+" "+record["ImgType"]+" "+record["Description"]+" "+record["Origin"]);
		}

		///<summary>As the Images module puts a file that names no category.</summary>
		[TestMethod]
		public void WithoutACategoryForStatements_ACsvFileGoesIntoTheFirst() {
			TasksKit.FillDefs(new B.Def { DefNum=20,Category=B.DefCat.ImageCats,ItemName="First",ItemOrder=0,ItemValue="" });
			FileCsv(false);
			Assert.AreEqual("20",_kit.GetBody()["DocCategory"]!.ToString());
		}

		[TestMethod]
		public void AnAnswerThatIsNoCsv_IsNotFiled() {
			_contentType="text/html";
			Assert.ThrowsExactly<ApiException>(() => FileCsv(false));
			Assert.AreEqual(0,_kit.Api.ListFiles.Count);
		}

		///<summary>Without the autograph, which the e-mail window adds, and with the amounts of the document.</summary>
		[TestMethod]
		[DataRow("Regular",B.EmailType.Regular,"")]
		[DataRow("RawHtml",B.EmailType.RawHtml,"<b>125.50</b> is due")]
		public void AnEmail_IsWhatTheProgramWouldHaveWritten(string htmlType,B.EmailType emailType,string htmlText) {
			_kit.Api.Documents["/statements/5/EmailPreview"]=new JsonObject { ["StatementNum"]=5,["PatNum"]=11,["AttachmentName"]="Statement_Sampleton.pdf",["BodyText"]="<b>125.50</b> is due",
				["EmailAddressNum"]=3,["FromAddress"]="frontdesk@example.com",["HtmlType"]=htmlType,["IsSenderReady"]=true,["Subject"]="Your statement",["ToAddress"]="anna@example.com" };
			B.EmailMessage emailMessage=BillingReads.GetEmail(5,isExcludeTransfers:true);
			_kit.AssertRequests("GET /statements/5/EmailPreview?ExcludeTransfers=true&IncludeAutograph=false");
			Assert.AreEqual("11 anna@example.com frontdesk@example.com Your statement <b>125.50</b> is due",string.Join(" ",emailMessage.PatNum,emailMessage.ToAddress,emailMessage.FromAddress,emailMessage.Subject,
				emailMessage.BodyText));
			Assert.AreEqual(B.EmailMessageSource.Statement,emailMessage.MsgType);
			Assert.AreEqual(emailType,emailMessage.HtmlType);
			Assert.AreEqual(htmlText,emailMessage.HtmlText??"");
			Assert.AreEqual(0,emailMessage.Attachments.Count);
		}
	}
}

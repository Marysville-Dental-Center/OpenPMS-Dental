// READS-PAYMENTS (docs/port-notes/READS-PAYMENTS.md): the EOB and amendment window through the fake API: its list, the files for the picture, the viewer and an export, the date that a delete
// asks for, a file that is gone and no answer. No database and no folder of images exists here. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using ClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using FileEntry=OpenPmsDentalBusiness.EobAmendmentFiles.FileEntry;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EobWindowTests {
		private const string ROOT="/api/v1";
		private static readonly DateTime _date=new DateTime(2026,3,4,9,0,0);
		private LedgerApiKit _kit=null!;
		///<summary>By path, without the root.</summary>
		private readonly Dictionary<string,byte[]> _dictFiles=new Dictionary<string,byte[]>();
		private readonly List<string> _listPaths=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.Server.Rows=new FakeRowsApi(ApiRowTables.Get<EobAttach>(),ApiRowTables.Get<ClaimPayment>());
			_kit.Server.FuncRaw=x => !x.PathAndQuery.EndsWith("/File",StringComparison.Ordinal) ? null
				: _dictFiles.TryGetValue(x.PathAndQuery.Substring(ROOT.Length),out byte[]? bytes) ? new FakeRawAnswer { ContentType="application/octet-stream",Body=bytes }
				: new FakeRawAnswer { Status=404,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes(
					"{\"type\":\"https://api.example.com/problems/file_missing\",\"title\":\"No file.\",\"status\":404,\"code\":\"file_missing\",\"instance\":\"req-1\"}") };
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			Add(new EobAttach { EobAttachNum=11,ClaimPaymentNum=5,DateTCreated=_date,FileName="late.png" });
			Add(new EobAttach { EobAttachNum=12,ClaimPaymentNum=5,DateTCreated=_date.AddDays(-1),FileName="early.pdf" });
			Add(new EobAttach { EobAttachNum=13,ClaimPaymentNum=6,DateTCreated=_date,FileName="other.pdf" });
			Add(new EobAttach { EobAttachNum=14,ClaimNumPreAuth=8,DateTCreated=_date,FileName="estimate.pdf" });
			_kit.Server.Rows.AddStored(ApiRowTables.Get<ClaimPayment>(),ApiRowValues.ToJson(ApiRowTables.Get<ClaimPayment>(),new ClaimPayment { ClaimPaymentNum=5,CheckDate=_date.Date }));
			_kit.Server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_listPaths.ForEach(File.Delete);
			_kit.Dispose();
		}

		private void Add(EobAttach eobAttach) {
			_kit.Server.Rows!.AddStored(ApiRowTables.Get<EobAttach>(),ApiRowValues.ToJson(ApiRowTables.Get<EobAttach>(),eobAttach));
		}

		private string[] TakeAsked() {
			string[] arrayAsked=_kit.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring(ROOT.Length)).ToArray();
			_kit.Server.ClearRequests();
			return arrayAsked;
		}

		private static FileEntry MakeEntry(long eobAttachNum,string fileName) {
			return EobAmendmentFiles.GetFileEntry(new EobAttach { EobAttachNum=eobAttachNum,FileName=fileName });
		}

		private static byte[] MakePicture() {
			using Bitmap bitmap=new Bitmap(6,4);
			bitmap.SetPixel(2,1,Color.Red);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		[TestMethod]
		public void TheList_IsOfThePaymentOrThePreauthorization_OldestFirst() {
			List<FileEntry> listFileEntries=EobAmendmentFiles.GetFileEntries(EobAmendmentFiles.GetMode(5,0,null),5,0,null);
			CollectionAssert.AreEqual(new[] { "12 early.pdf","11 late.png" },listFileEntries.Select(x => x.EobAttachNum+" "+x.FileName).ToArray());
			string[] arrayAsked=TakeAsked();
			Assert.AreEqual(1,arrayAsked.Length);
			StringAssert.StartsWith(arrayAsked[0],"GET /eobattaches?");
			StringAssert.Contains(arrayAsked[0],"ClaimPaymentNum=5");
			listFileEntries=EobAmendmentFiles.GetFileEntries(EobAmendmentFiles.GetMode(0,8,null),0,8,null);
			Assert.AreEqual("estimate.pdf",listFileEntries.Single().FileName);
			StringAssert.Contains(TakeAsked().Single(),"ClaimNumPreAuth=8");
			Assert.IsTrue(EobAttaches.Exists(5));
			Assert.IsFalse(EobAttaches.Exists(7));
			Assert.IsTrue(EobAttaches.ExistsForPreAuth(8));
			Assert.IsFalse(EobAttaches.ExistsForPreAuth(5));
			Assert.IsFalse(EobAttaches.Exists(0));
		}

		[TestMethod]
		public void APicture_IsShownFromTheFileOfTheApi() {
			_dictFiles["/eobattaches/11/File"]=MakePicture();
			using(Bitmap bitmap=EobAmendmentFiles.OpenImage(MakeEntry(11,"late.png"))) {
				Assert.AreEqual(new Size(6,4),bitmap.Size);
				Assert.AreEqual(Color.Red.ToArgb(),bitmap.GetPixel(2,1).ToArgb());
			}
			CollectionAssert.AreEqual(new[] { "GET /eobattaches/11/File" },TakeAsked());
			Assert.IsNull(EobAmendmentFiles.OpenImage(MakeEntry(12,"early.pdf")));
			Assert.AreEqual(0,TakeAsked().Length,"No file is fetched to see that it is no picture.");
			_dictFiles["/eobattaches/11/File"]=new byte[] { 1,2,3 };
			StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(() => EobAmendmentFiles.OpenImage(MakeEntry(11,"late.png"))).Message,"File could not be opened: late.png");
		}

		[TestMethod]
		public void TheViewerAndAnExport_GetTheSameBytes() {
			byte[] bytes={ 37,80,68,70,45,1,2,3 };
			_dictFiles["/eobattaches/12/File"]=bytes;
			string path=EobAmendmentFiles.GetLocalPath(MakeEntry(12,"early.PDF"),out bool isTempCopy);
			_listPaths.Add(path);
			Assert.IsTrue(isTempCopy);
			Assert.AreEqual(".pdf",Path.GetExtension(path));
			CollectionAssert.AreEqual(bytes,File.ReadAllBytes(path));
			string pathExport=Path.Combine(Path.GetTempPath(),"OpmsEob"+Guid.NewGuid().ToString("N")+".pdf");
			_listPaths.Add(pathExport);
			File.WriteAllBytes(pathExport,new byte[100]);//replaced, as the Save dialog has asked
			EobAmendmentFiles.Export(MakeEntry(12,"early.pdf"),pathExport);
			CollectionAssert.AreEqual(bytes,File.ReadAllBytes(pathExport));
			CollectionAssert.AreEqual(new[] { "GET /eobattaches/12/File","GET /eobattaches/12/File" },TakeAsked());
			//For a claim's attachments.
			string pathAttach=EobAttaches.GetPath(12);
			_listPaths.Add(pathAttach);
			CollectionAssert.AreEqual(bytes,File.ReadAllBytes(pathAttach));
			CollectionAssert.AreEqual(bytes,OpenPmsDentalBusiness.Eclaims.PrimaryEobs.ReadScanBytes(new EobAttach { EobAttachNum=12,FileName="early.pdf" },out string refusal));
			Assert.AreEqual("",refusal);
		}

		[TestMethod]
		public void TheScanOfAnAmendment_IsItsOwnFile() {
			_dictFiles["/ehramendments/61/File"]=MakePicture();
			FileEntry fileEntry=EobAmendmentFiles.GetFileEntries(EobAmendmentFiles.EnumMode.Amendment,0,0,new EhrAmendment { EhrAmendmentNum=61,FileName="scan.png" }).Single();
			Assert.AreEqual(0,TakeAsked().Length,"The amendment is already there.");
			using(Bitmap bitmap=EobAmendmentFiles.OpenImage(fileEntry)) {
				Assert.AreEqual(6,bitmap.Width);
			}
			CollectionAssert.AreEqual(new[] { "GET /ehramendments/61/File" },TakeAsked());
		}

		///<summary>And nothing is written in its place.</summary>
		[TestMethod]
		public void AFileThatIsGone_IsSaid() {
			string pathExport=Path.Combine(Path.GetTempPath(),"OpmsEob"+Guid.NewGuid().ToString("N")+".pdf");
			_listPaths.Add(pathExport);
			foreach(Action action in new Action[] { () => EobAmendmentFiles.OpenImage(MakeEntry(11,"late.png")),() => EobAmendmentFiles.GetLocalPath(MakeEntry(11,"late.png"),out _),
				() => EobAmendmentFiles.Export(MakeEntry(11,"late.png"),pathExport) })
			{
				StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(action).Message,"File not found: late.png");
			}
			Assert.IsFalse(File.Exists(pathExport));
			Assert.AreEqual("",EobAttaches.GetPath(11));
			Assert.IsNull(OpenPmsDentalBusiness.Eclaims.PrimaryEobs.ReadScanBytes(new EobAttach { EobAttachNum=11,FileName="late.png" },out string refusal));
			Assert.AreEqual("the file is empty or missing",refusal);
		}

		///<summary>Insurance Payment Edit is asked for the date of the payment; a preauthorization's EOB, and one that is gone, ask nothing.</summary>
		[TestMethod]
		public void ADelete_AsksForTheDateOfThePayment() {
			Assert.AreEqual(_date.Date,EobAmendmentFiles.GetDatePayment(MakeEntry(11,"late.png")));
			CollectionAssert.AreEqual(new[] { "GET /eobattaches/11","GET /claimpayments/5" },TakeAsked());
			Assert.IsNull(EobAmendmentFiles.GetDatePayment(MakeEntry(14,"estimate.pdf")));
			Assert.IsNull(EobAmendmentFiles.GetDatePayment(MakeEntry(99,"gone.pdf")));
			Assert.IsTrue(EobAmendmentFiles.IsAuthorizedToDeleteEob((DateTime?)null,suppressMessage:true));
		}

		[TestMethod]
		public void ARefusal_IsNoMissingFile() {
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=403,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes(
				"{\"type\":\"https://api.example.com/problems/forbidden\",\"title\":\"Not allowed.\",\"status\":403,\"code\":\"forbidden\",\"instance\":\"req-1\"}") };
			Assert.AreEqual(403,Assert.Throws<ApiException>(() => EobAmendmentFiles.GetLocalPath(MakeEntry(12,"early.pdf"),out _)).Status);
			Assert.AreEqual(403,Assert.Throws<ApiException>(() => EobAmendmentFiles.GetFileEntries(EobAmendmentFiles.GetMode(5,0,null),5,0,null)).Status);
		}
	}
}

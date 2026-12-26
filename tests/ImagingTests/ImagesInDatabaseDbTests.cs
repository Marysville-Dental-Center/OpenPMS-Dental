// Bug 75 of docs/specs/api-images-forms.md: with the images in the database, a file whose base64 doesn't fit into its column is refused before it is stored, and an
// EOB or a document that was cut when it was stored says so. A scratch database whose sessions have the blank sql_mode the program sets. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using EnumMode=OpenPmsDentalBusiness.EobAmendmentFiles.EnumMode;

namespace ImagingTests {
	[TestClass]
	public class ImagesInDatabaseDbTests {
		private const string CUT="was cut when it was stored";
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			ImagingDb.SetStorage(DataStorageType.InDatabase);
			Security.CurUser=new Userod { UserNum=1,UserName="aimg" };
			_folder=Path.Combine(Path.GetTempPath(),"aimg_size_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_folder!="") {
				Directory.Delete(_folder,true);
			}
			Security.CurUser=new Userod();
		}

		private static long Count(string table) {
			return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM "+table));
		}

		///<summary>A file of that many bytes.</summary>
		private string MakeFile(string name,int countBytes) {
			byte[] arrayBytes=new byte[countBytes];
			new Random(countBytes).NextBytes(arrayBytes);
			string path=Path.Combine(_folder,name);
			File.WriteAllBytes(path,arrayBytes);
			return path;
		}

		///<summary>The columns are those the limits are for, and MariaDB cuts without an error in the program's sessions.</summary>
		[TestMethod]
		public void Columns_HaveTheseLengths_AndTheSessionCutsWithoutAnError() {
			Assert.AreEqual("",DataCore.GetScalar("SELECT @@SESSION.sql_mode"));
			long GetLength(string table) {
				return PIn.Long(DataCore.GetScalar("SELECT CHARACTER_MAXIMUM_LENGTH FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+table+"' AND COLUMN_NAME='RawBase64'"));
			}
			Assert.AreEqual(ImagesInDatabase.MAX_LENGTH_EOB,GetLength("eobattach"));
			Assert.AreEqual(ImagesInDatabase.MAX_LENGTH_DOCUMENT,GetLength("document"));
			Assert.AreEqual(4294967295L,GetLength("ehramendment"));
			Assert.AreEqual(ImagesInDatabase.MAX_LENGTH_EOB,InsertEob("a.pdf",new string('A',70000)).RawBase64.Length);
		}

		private static EobAttach InsertEob(string fileName,string rawBase64) {
			long eobAttachNum=DataCore.NonQ("INSERT INTO eobattach (ClaimPaymentNum,DateTCreated,FileName,RawBase64,ClaimNumPreAuth) VALUES (750001,NOW(),'"+POut.String(fileName)+"','"+rawBase64+"',0)",getInsertID:true);
			return EobAttaches.GetOne(eobAttachNum);
		}

		[TestMethod]
		public void Eob_TheLargestThatFits_IsStoredWhole_OneByteMoreIsRefused_TheOthersGoOn() {
			Patient patient=ImagingDb.CreatePatient("aimgsize");
			long claimNumPreAuth=ImagingDb.CreatePreAuth(patient,DateTime.Today);
			string[] arrayPaths=new[] { MakeFile("first.pdf",49149),MakeFile("large scan.pdf",49150),MakeFile("last.pdf",100) };
			long countBefore=Count("eobattach");
			List<string> listTexts=new List<string>();
			List<long> listEobAttachNums=new List<long>();
			foreach(string path in arrayPaths) {//as the window's Import does
				try {
					listEobAttachNums.Add(EobAmendmentFiles.AddEob(path,EnumMode.PreAuth,0,claimNumPreAuth).EobAttachNum);
				}
				catch(Exception ex) {
					listTexts.Add(ImagesInDatabase.GetTextNotSaved(ex,path,"another reason"));
				}
			}
			CollectionAssert.AreEqual(new[] { "large scan.pdf: This EOB is too large to be stored: 48.0 KB. With the images in the database, it can have at most 47.9 KB. Nothing was stored. "
				+"Scan it smaller (a lower resolution or quality, black and white, fewer pages), or keep the images in a folder (Setup, Advanced Setup, Data Paths)." },listTexts);
			Assert.AreEqual(countBefore+2,Count("eobattach"));
			CollectionAssert.AreEqual(File.ReadAllBytes(arrayPaths[0]),Convert.FromBase64String(EobAttaches.GetOne(listEobAttachNums[0]).RawBase64));
			Assert.AreEqual(2,ImagingDb.GetLogs(EnumPermType.ImageCreate,patient.PatNum).Count,"No line for the refused one.");
			Assert.AreEqual("another reason",ImagesInDatabase.GetTextNotSaved(new IOException("x"),arrayPaths[0],"another reason"));
		}

		///<summary>A scanned or pasted page.</summary>
		[TestMethod]
		public void Eob_ABitmapThatIsTooLarge_IsRefused() {
			using Bitmap bitmap=new Bitmap(1200,1200);
			Random random=new Random(75);
			for(int x=0;x<bitmap.Width;x++) {
				for(int y=0;y<bitmap.Height;y+=2) {
					bitmap.SetPixel(x,y,Color.FromArgb(random.Next(256),random.Next(256),random.Next(256)));
				}
			}
			long countBefore=Count("eobattach");
			ImageInDatabaseException exception=Assert.Throws<ImageInDatabaseException>(() => EobAmendmentFiles.AddEob(bitmap,EnumMode.ClaimPayment,750002,0));
			StringAssert.StartsWith(exception.Message,"This EOB is too large to be stored: ");
			Assert.AreEqual(countBefore,Count("eobattach"));
		}

		[TestMethod]
		public void Eob_ThatWasCut_SaysSoWhenItIsOpened() {
			string rawBase64=Convert.ToBase64String(File.ReadAllBytes(MakeFile("a",60000)));
			foreach(string fileName in new[] { "cut.jpg","cut.pdf" }) {
				EobAttach eobAttach=InsertEob(fileName,rawBase64);
				EobAmendmentFiles.FileEntry fileEntry=EobAmendmentFiles.GetFileEntry(eobAttach);
				string pathExport=Path.Combine(_folder,"export");
				List<Action> listActions=new List<Action> { () => EobAmendmentFiles.GetLocalPath(fileEntry,out _),() => EobAmendmentFiles.Export(fileEntry,pathExport),() => EobAttaches.GetPath(eobAttach.EobAttachNum) };
				if(fileName=="cut.jpg") {
					listActions.Add(() => EobAmendmentFiles.OpenImage(fileEntry));
				}
				foreach(Action action in listActions) {
					StringAssert.Contains(Assert.Throws<ImageInDatabaseException>(action).Message,CUT);
				}
				Assert.IsFalse(File.Exists(pathExport));
				Assert.IsNull(PrimaryEobs.ReadScanBytes(eobAttach,out string refusal));
				Assert.AreEqual("it "+CUT,refusal);
				EobAmendmentFiles.DeleteEob(fileEntry);//it can be deleted
				Assert.IsNull(EobAttaches.GetOne(eobAttach.EobAttachNum));
			}
		}

		[TestMethod]
		public void Document_ThatIsTooLarge_IsRefused_NothingIsLeft() {
			Patient patient=ImagingDb.CreatePatient("aimgsized");
			Assert.AreEqual(16777212,ImagesInDatabase.ToRawBase64Document(new byte[12582909]).Length);
			byte[] arrayBytes=new byte[12582910];
			string path=Path.Combine(_folder,"large.pdf");
			File.WriteAllBytes(path,arrayBytes);
			long countBefore=Count("document");
			foreach(Action action in new Action[] {
				() => ImageStore.Import(arrayBytes,ImagingDb.GetImageCategory(),ImageType.Document,patient,fileExtension:".pdf"),
				() => ImageStore.Import(path,ImagingDb.GetImageCategory(),patient),
				() => ImageStore.ImportArchive(path,ImagingDb.GetImageCategory(),patient,docNum => "Archive"+docNum) })
			{
				StringAssert.StartsWith(Assert.Throws<ImageInDatabaseException>(action).Message,"This image or document is too large to be stored: 12.0 MB. With the images in the database, it can have at most 11.9 MB.");
			}
			Assert.AreEqual(countBefore,Count("document"));
			Assert.AreEqual(0,ImagingDb.GetLogs(EnumPermType.ImageCreate,patient.PatNum).Count);
		}

		[TestMethod]
		public void Document_ThatWasCut_SaysSoWhenItIsOpened() {
			Document document=new Document { FileName="cut.jpg",RawBase64=new string('A',ImagesInDatabase.MAX_LENGTH_DOCUMENT) };
			StringAssert.Contains(Assert.Throws<ImageInDatabaseException>(() => ImageStore.OpenImage(document,"")).Message,CUT);
			StringAssert.Contains(Assert.Throws<ImageInDatabaseException>(() => ImageStore.GetDocumentFileBytes(document,"")).Message,CUT);
			StringAssert.Contains(Assert.Throws<ImageInDatabaseException>(() => ImageStore.Export(Path.Combine(_folder,"a.jpg"),document,new Patient())).Message,CUT);
			document.FileName="cut.dcm";
			StringAssert.Contains(ImageStore.OpenBitmapDicomResult(document,"").Reason,CUT);
		}

		///<summary>An amendment's column holds any file.</summary>
		[TestMethod]
		public void Amendment_LargerThanAnEobMayBe_IsStoredWhole() {
			Patient patient=ImagingDb.CreatePatient("aimgamd");
			EhrAmendment ehrAmendment=new EhrAmendment { PatNum=patient.PatNum,Description="",SourceName="",FileName="",RawBase64="",DateTRequest=DateTime.Today };
			EhrAmendments.Insert(ehrAmendment);
			string path=MakeFile("amendment.pdf",200000);
			EhrAmendment ehrAmendmentNew=EobAmendmentFiles.ReplaceAmendmentFile(EhrAmendments.GetOne(ehrAmendment.EhrAmendmentNum),path);
			CollectionAssert.AreEqual(File.ReadAllBytes(path),Convert.FromBase64String(EhrAmendments.GetOne(ehrAmendmentNew.EhrAmendmentNum).RawBase64));
		}
	}
}

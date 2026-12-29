// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4): the files of images through the OpenPMS API: asked for once and then only whether they are still the same, apart for each access, copied for what opens
// a path, and told apart when they are missing or cannot be given. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ImageFilesTests {
		private PatientsKit _kit=null!;
		private ImagesPractice _practice=null!;
		private ImagesFacts _facts=null!;
		private Document _document=null!;

		[TestInitialize]
		public void TestInitialize() {
			Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(PrefName)).Select(x => new Pref { PrefName=x,ValueString="0" }).ToList()));
			_kit=new PatientsKit();
			_facts=ImagesPractice.MakeFacts(3);
			_practice=new ImagesPractice(_kit.Server,() => _facts);
			_document=_facts.Documents[0];
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
			Prefs.ClearCache();
			Defs.ClearCache();
		}

		private int CountFiles() {
			int count=_kit.Server.GetRequests().Count(x => x.PathAndQuery.Contains("/File",StringComparison.Ordinal));
			_kit.Server.ClearRequests();
			return count;
		}

		[TestMethod]
		public void AFile_IsReadOnce_AndThenOnlyAskedAbout() {
			byte[] bytes=ImageFiles.GetBytes(_document);
			CollectionAssert.AreEqual(_facts.FuncGetFile(_document),bytes);
			Assert.AreEqual((long)bytes.Length,ImageFiles.GetSizeRead(_document));
			Assert.AreSame(bytes,ImageFiles.GetBytes(_document),"The same gesture.");
			Assert.AreEqual(1,CountFiles());
			System.Threading.Thread.Sleep(3100);
			using(ImageFiles.UseAsRead()) {
				Assert.AreSame(bytes,ImageFiles.GetBytes(_document));
				Assert.AreEqual(0,CountFiles());
			}
			Assert.AreSame(bytes,ImageFiles.GetBytes(_document),"Unchanged: nothing is sent again.");
			RecordedRequest recordedRequest=_kit.Server.GetRequests().Single();
			Assert.AreNotEqual("",recordedRequest.GetHeader("If-None-Match"));
			Assert.AreEqual(304,recordedRequest.StatusAnswer);
			System.Threading.Thread.Sleep(3100);
			byte[] bytesNew=ImagesDb.MakePicture(20,20,Color.Navy);
			_facts.FuncGetFile=_ => bytesNew;
			CollectionAssert.AreEqual(bytesNew,ImageFiles.GetBytes(_document),"Another program changed the file.");
		}

		///<summary>What somebody may see for an e-mail says nothing about what they may see in the module.</summary>
		[TestMethod]
		public void EachAccess_IsAskedForItself() {
			ImageFiles.GetBytes(_document);
			using(ImageAccess.Use(new ImageAccess(ImageChosenFor.Email,10))) {
				Assert.IsNull(ImageFiles.GetSizeRead(_document));
				Assert.IsTrue(ImageFiles.GetBytes(_document).Length>0);
			}
			using(ImageAccess.Use(new ImageAccess(ImageChosenFor.Email,20))) {
				Assert.AreEqual(0,ImageFiles.GetBytes(_document).Length,"It is of another patient.");
			}
			List<string> listQueries=_kit.Server.GetRequests().Select(x => x.PathAndQuery.Contains('?') ? Uri.UnescapeDataString(x.PathAndQuery.Split('?')[1]) : "").ToList();
			CollectionAssert.AreEqual(new[] { "","For=Email&PatNum=10","For=Email&PatNum=20" },listQueries);
		}

		[TestMethod]
		public void AMissingFile_IsEmpty_AndOneThatCannotBeGiven_Throws() {
			_facts.FuncGetFile=_ => null;
			Assert.AreEqual(0,ImageFiles.GetBytes(_document).Length);
			Assert.IsFalse(ImageFiles.IsRead(_document));
			Assert.IsNull(ImageFiles.MakeCopy(_document));
			_practice.StatusFile=503;
			_practice.CodeFile="store_unavailable";
			Assert.AreEqual(503,Assert.ThrowsExactly<ApiException>(() => ImageFiles.GetBytes(_document)).Status);
			_practice.StatusFile=409;
			_practice.CodeFile="file_damaged";
			Assert.AreEqual("file_damaged",Assert.ThrowsExactly<ApiException>(() => ImageFiles.GetBytes(_document)).Code);
			_practice.StatusFile=0;
			_facts.FuncGetFile=_ => new byte[] { 1,2,3 };
			Assert.AreEqual(3,ImageFiles.GetBytes(_document).Length,"The next time it is asked for again.");
			Assert.AreEqual(0,ImageFiles.GetBytes(new Document()).Length);
		}

		///<summary>The copy for another program cannot be changed, is on this computer, and has nothing of the stored name but its ending.</summary>
		[TestMethod]
		public void ACopy_IsOnThisComputer() {
			string path=ImageFiles.MakeCopy(_document,isReadOnly:true)!;
			try {
				Assert.AreEqual(".png",Path.GetExtension(path));
				Assert.AreEqual(Path.GetFullPath(PrefC.GetTempFolderPath()).TrimEnd('\\'),Path.GetDirectoryName(path),ignoreCase:true);
				CollectionAssert.AreEqual(_facts.FuncGetFile(_document),File.ReadAllBytes(path));
				Assert.IsTrue(File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly));
			}
			finally {
				File.SetAttributes(path,FileAttributes.Normal);
				File.Delete(path);
			}
			_document.FileName="..\\..\\Sample.p/ng";
			path=ImageFiles.MakeNamedCopy(_document)!;
			try {
				Assert.AreEqual(".bin",Path.GetExtension(path));
				Assert.AreEqual(Path.GetFullPath(PrefC.GetTempFolderPath()).TrimEnd('\\'),Path.GetDirectoryName(path),ignoreCase:true);
			}
			finally {
				File.Delete(path);
			}
		}

		///<summary>One that the API has comes from there; one that is missing is made here once and given to it; a list that says there is none costs no question for it.</summary>
		[TestMethod]
		public void ASmallPicture_IsRead_OrMadeAndGiven() {
			Defs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.DefCrud.ListToTable(new System.Collections.Generic.List<Def> { new Def { DefNum=1,Category=DefCat.ImageCats,ItemName="X-rays" } },"Def"));
			_practice.DictSmall["D"+_document.DocNum]=ImagesDb.MakePicture(100,100,Color.Navy);
			DataTable table=new ImagesModuleData(new ImagesModuleQuestion(10),_facts.ToModule(10,x => _practice.GetSmallVersion(x))!).TableImages;
			DataRow RowOf(long docNum) => table.Rows.Cast<DataRow>().Single(x => PIn.Long(x["DocNum"].ToString())==docNum);
			Bitmap Get(Document document) {
				DataRow row=RowOf(document.DocNum);
				return ImageFiles.GetSmallPicture(document.DocNum,0,10,document.FileName,row[ImagesTable.COLUMN_HAS_SMALL].ToString()!,row[ImagesTable.COLUMN_SMALL_VERSION].ToString()!);
			}
			using(Bitmap bitmap=Get(_document)) {
				Assert.AreEqual(Color.Navy.ToArgb(),bitmap.GetPixel(60,10).ToArgb());
			}
			using(Bitmap bitmap=Get(_document)) {
				Assert.AreEqual(new Size(100,100),bitmap.Size);
			}
			CollectionAssert.AreEqual(new[] { "GET /documents/"+_document.DocNum+"/Thumbnail" },_kit.TakeRequests(),"The second time it is in memory.");
			Document documentOther=_facts.Documents[1];
			using(Bitmap bitmap=Get(documentOther)) {
				Assert.AreEqual(new Size(100,100),bitmap.Size);
			}
			string path="/documents/"+documentOther.DocNum;
			CollectionAssert.AreEqual(new[] { "GET "+path+"/View","GET "+path+"/File","PUT "+path+"/Thumbnail" },_kit.TakeRequests());
			Assert.IsTrue(_practice.DictSmall.ContainsKey("D"+documentOther.DocNum));
			_practice.IsDown=true;
			using(Bitmap bitmap=Get(_facts.Documents[2])) {
				Assert.IsNotNull(bitmap,"No word: the list is there without it.");
			}
		}
	}
}

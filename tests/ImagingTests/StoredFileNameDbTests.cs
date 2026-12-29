// IMG-NAMES (docs/port-notes/IMG-NAMES.md): the name an image's row holds is checked before the file is used, for documents, EOBs, amendments, thumbnails
// and the patient's folder: opening, exporting, copying, moving and deleting. A scratch database and scratch A to Z folders. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using CodeBase;
using DataConnectionBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingTests {
	[TestClass]
	public class StoredFileNameDbTests {
		private const string OTHER="other.png";
		private string _root="";
		private string _atoZ="";
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			_root=Path.Combine(Path.GetTempPath(),"aimg_names_"+Guid.NewGuid().ToString("N"));
			_atoZ=Path.Combine(_root,"A to Z");
			Directory.CreateDirectory(_atoZ);
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ);
			_patient=ImagingDb.CreatePatient("names");
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=new Userod();
			if(ImagingDb.SkipReason==null) {
				ImagingDb.SetStorage(DataStorageType.InDatabase);
				Directory.Delete(_root,true);
			}
		}

		#region Records
		private static byte[] Png() {
			using Bitmap bitmap=new Bitmap(40,30);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		private string Folder() {
			return ImageStore.GetPatientFolder(_patient,_atoZ);
		}

		private Document InsertDocument(string fileName) {
			Document document=new Document { PatNum=_patient.PatNum,FileName=fileName,DocCategory=ImagingDb.GetImageCategory(),DateCreated=DateTime.Today,Description="",Note="",
				Signature="",ToothNumbers="",RawBase64="",ImgType=ImageType.Photo };
			Documents.Insert(document);
			return Documents.GetByNum(document.DocNum);
		}

		private static bool IsDocumentThere(Document document) {
			return Documents.GetByNum(document.DocNum,doReturnNullIfNotFound:true)!=null;
		}

		///<summary>On Windows a name that differs only in capitals is the same file: it is not found as a new one when the patient is opened, or the image would be there twice and
		///the delete of one would take the other's file.</summary>
		[TestMethod]
		public void AFileWhoseNameDiffersOnlyInCapitals_IsNotANewImage() {
			ImagingDb.LogInWith(EnumPermType.ImagingModule);
			InsertDocument("Photo_1.PNG");
			File.WriteAllBytes(Path.Combine(Folder(),"photo_1.png"),Png());
			File.WriteAllBytes(Path.Combine(Folder(),"photo_2.png"),Png());
			ImageStore.AddMissingFilesToDatabase(_patient);
			Assert.AreEqual("Photo_1.PNG|photo_2.png",string.Join("|",Documents.GetAllWithPat(_patient.PatNum).Select(x => x.FileName).OrderBy(x => x,StringComparer.OrdinalIgnoreCase)));
		}

		///<summary>A file beside folder, and names of it that are not the name of a file in folder; and one of a file in a folder below it.</summary>
		private static List<string> GetNamesNotUsed(string folder,out List<string> listFiles) {
			string folderAbove=Path.GetDirectoryName(folder)!;
			string pathOther=Path.Combine(folderAbove,OTHER);
			File.WriteAllBytes(pathOther,Png());
			Directory.CreateDirectory(Path.Combine(folder,"sub"));
			string pathSub=Path.Combine(folder,"sub",OTHER);
			File.WriteAllBytes(pathSub,Png());
			listFiles=new List<string> { pathOther,pathSub };
			return new List<string> { "..\\"+OTHER,"../"+OTHER,"sub\\..\\..\\"+OTHER,"sub\\"+OTHER,"sub/"+OTHER };
		}

		private static void AssertUnchanged(List<string> listFiles,string message) {
			foreach(string path in listFiles) {
				Assert.IsTrue(File.Exists(path),message);
				CollectionAssert.AreEqual(Png(),File.ReadAllBytes(path),message);
			}
		}

		private static T Throws<T>(Action action,string fileName) where T:Exception {
			T exception=Assert.Throws<T>(action,fileName);
			Assert.IsFalse(exception.Message.Contains(OTHER),"The message says what is wrong, not the name: "+exception.Message);
			return exception;
		}
		#endregion Records

		#region Names that work
		///<summary>Windows' image library opens no path of 260 characters or more; whether the names below reach it depends on the computer's temp folder.</summary>
		[TestMethod]
		public void APathOf260CharactersAndMore_IsShown() {
			string folder=Folder();
			foreach(int length in new[] { 259,260,300 }) {
				string path=folder;
				while(path.Length<length-230) {
					path=Path.Combine(path,"sub");
				}
				Directory.CreateDirectory(path);
				path=Path.Combine(path,new string('n',length-path.Length-5)+".png");
				Assert.AreEqual(length,path.Length);
				File.WriteAllBytes(path,Png());
				using Bitmap bitmap=ImageHelper.OpenBitmap(path);
				Assert.IsTrue(bitmap.Width>0);
				ImageHelper.SaveBitmap(bitmap,path+".copy.png");
				using Bitmap bitmapSaved=ImageHelper.OpenBitmap(path+".copy.png");
				Assert.AreEqual(bitmap.Size,bitmapSaved.Size);
			}
		}

		///<summary>What the program, Open Dental and the files people put into the folder have made: all of them are opened, exported and deleted as before.</summary>
		[TestMethod]
		public void NamesOfFilesInTheFolder_OpenExportAndDelete() {
			string folder=Folder();
			List<string> listNames=new List<string> { "AimgSynthetic1234.png","x x1.png","M\u00FCller\u00D8\u5C71 12.png","Scan (2).png","a..b.png","..a.png",".a.png","_12_a.png","-a, b & c's #1 [x]=~!.png",
				"3_Header_20260302_2.png","20260302_101112_55.png",new string('n',200)+".png","NULL1.png","CONNOR7.png","COM10.png","LPTest.png","TV_a_b_c1D2.png","a_t.png" };
			foreach(string fileName in listNames) {
				string path=Path.Combine(folder,fileName);
				File.WriteAllBytes(path,Png());
				Document document=InsertDocument(fileName);
				Assert.AreEqual(path,ImageStore.GetFilePath(document,folder),fileName);
				CollectionAssert.AreEqual(Png(),ImageStore.GetBytes(document,folder),fileName);
				using(Bitmap? bitmap=ImageStore.OpenImage(document,folder)) {
					Assert.IsNotNull(bitmap,fileName);
				}
				Assert.IsTrue(Documents.DocExists(document.DocNum),fileName);
				Assert.AreEqual(path,Documents.GetPath(document.DocNum),fileName);
				Documents.GetThumbnail(document,folder).Dispose();
				Assert.IsTrue(File.Exists(Path.Combine(folder,"Thumbnails",fileName)),fileName);
				string pathExport=Path.Combine(_root,"export.png");
				ImageStore.Export(pathExport,document,_patient);
				CollectionAssert.AreEqual(Png(),File.ReadAllBytes(pathExport),fileName);
				ImageStore.DeleteDocuments(new List<Document> { document },folder);
				Assert.IsFalse(File.Exists(path),fileName);
				Assert.IsFalse(File.Exists(Path.Combine(folder,"Thumbnails",fileName)),fileName);
				Assert.IsFalse(IsDocumentThere(document),fileName);
			}
		}

		///<summary>GDI+ takes no path of more than 259 characters: a picture in such a folder was not shown, and a scan or a thumbnail was not stored there. Where Windows' long paths are on, the process that
		///runs the tests may take them; the pictures that lock no file are red there too without PictureFile.</summary>
		[TestMethod]
		public void AFolderWithALongPath_IsUsedLikeAnyOther() {
			_atoZ=Path.Combine(_root,new string('a',120),new string('b',120));
			Directory.CreateDirectory(_atoZ);
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ);
			string folder=Folder();
			string pathImport=Path.Combine(_root,"import.jpg");
			using(Bitmap bitmap=new Bitmap(40,30)) {
				bitmap.Save(pathImport,ImageFormat.Jpeg);
			}
			using Bitmap bitmapScan=new Bitmap(40,30);
			long category=ImagingDb.GetImageCategory();
			foreach(Document document in new[] { ImageStore.Import(pathImport,category,_patient),ImageStore.Import(bitmapScan,category,ImageType.Photo,_patient),
				ImageStore.Import(Png(),category,ImageType.Photo,_patient,"image/png",".png") }) {
				string path=ImageStore.GetFilePath(document,folder);
				Assert.IsTrue(path.Length>260 && File.Exists(path),path);
				byte[] arrayBytes=File.ReadAllBytes(path);
				using(Bitmap? bitmap=ImageStore.OpenImage(document,folder)) {
					Assert.AreEqual(new Size(40,30),bitmap?.Size);
					File.Delete(path);//not locked by the picture
					Assert.IsFalse(File.Exists(path));
				}
				File.WriteAllBytes(path,arrayBytes);
				using(Bitmap? bitmap=ImageHelper.GetImageCropped(document,folder)) {
					Assert.AreEqual(new Size(40,30),bitmap?.Size);
				}
				string pathThumbnail=Path.Combine(folder,"Thumbnails",document.FileName);
				Documents.GetThumbnail(document,folder).Dispose();
				Assert.IsTrue(File.Exists(pathThumbnail));
				using(Bitmap bitmap=PictureFile.Open(pathThumbnail)) {
					Assert.AreEqual(new Size(100,100),bitmap.Size);
				}
				using(Bitmap bitmap=OpenPmsDentalBusiness.FileIO.FileAtoZ.GetImage(path)) {
					Assert.AreEqual(new Size(40,30),bitmap.Size);
				}
				string pathExport=Path.Combine(Path.GetDirectoryName(folder)!,"export"+Path.GetExtension(path));
				ImageStore.Export(pathExport,document,_patient);
				CollectionAssert.AreEqual(arrayBytes,File.ReadAllBytes(pathExport));
				File.Delete(pathExport);
				ImageStore.DeleteDocuments(new List<Document> { document },folder);
				Assert.IsFalse(File.Exists(path) || File.Exists(pathThumbnail));
			}
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=1,CarrierName="",BankBranch="",CheckNum="",Note="" };
			ClaimPayments.Insert(claimPayment);
			EobAttach eobAttach=new EobAttach { ClaimPaymentNum=claimPayment.ClaimPaymentNum,DateTCreated=DateTime.Today,FileName="eob.jpg",RawBase64="" };
			string folderEobs=ImageStore.GetEobFolder();
			using EncoderParameters encoderParameters=new EncoderParameters(1);
			encoderParameters.Param[0]=new EncoderParameter(Encoder.Quality,90L);
			ImageStore.SaveEobAttach(eobAttach,bitmapScan,ImageCodecInfo.GetImageEncoders().First(x => x.MimeType=="image/jpeg"),encoderParameters,folderEobs);
			using(Bitmap bitmap=ImageStore.OpenImagesEob(eobAttach)[0]) {
				Assert.AreEqual(new Size(40,30),bitmap.Size);
				File.Delete(Path.Combine(folderEobs,"eob.jpg"));//not locked by the picture
			}
		}

		///<summary>The A to Z folder is spelled in many ways: with a separator at its end, as a share, with '/'.</summary>
		[TestMethod]
		public void TheFolderKeepsItsSpelling() {
			Document document=new Document { DocNum=1,FileName="a (1).png" };
			foreach(string folder in new[] { @"C:\Images\A\Aimg1",@"C:\Images\A\Aimg1\",@"\\server.example.com\Images\A\Aimg1",@"\\server.example.com\Images\A\Aimg1\","C:/Images/A/Aimg1/" }) {
				Assert.AreEqual(ODFileUtils.CombinePaths(folder,document.FileName),ImageStore.GetFilePath(document,folder),folder);
			}
			Assert.AreEqual("a (1).png",ImageStore.GetFilePath(document,""),"Images in the database have no folder.");
		}

		[TestMethod]
		public void AFolderWithASeparatorAtItsEnd_IsReadAndDeleted() {
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ+"\\");
			string folder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath())+"\\";
			File.WriteAllBytes(folder+"a.png",Png());
			Document document=InsertDocument("a.png");
			CollectionAssert.AreEqual(Png(),ImageStore.GetBytes(document,folder));
			ImageStore.DeleteDocuments(new List<Document> { document },folder);
			Assert.IsFalse(File.Exists(folder+"a.png"));
		}
		#endregion Names that work

		#region Documents
		[TestMethod]
		public void Delete_AnotherName_RemovesTheRecordAlone() {
			string folder=Folder();
			foreach(string fileName in GetNamesNotUsed(folder,out List<string> listFiles).Append(Path.Combine(Path.GetDirectoryName(folder)!,OTHER)).Append("NUL").Append("..").Append("a.png:b")) {
				Document document=InsertDocument(fileName);
				ImageStore.DeleteThumbnailImage(document,folder);
				ImageStore.DeleteDocuments(new List<Document> { document },folder);
				Assert.IsFalse(IsDocumentThere(document),fileName);
				AssertUnchanged(listFiles,fileName);
			}
		}

		[TestMethod]
		public void Read_AnotherName_IsNotOpened() {
			string folder=Folder();
			foreach(string fileName in GetNamesNotUsed(folder,out List<string> listFiles)) {
				Document document=InsertDocument(fileName);
				Assert.IsNull(ImageStore.OpenImage(document,folder),fileName);
				Assert.AreEqual(0,ImageStore.GetBytes(document,folder).Length,fileName);
				Assert.AreEqual(0,ImageStore.GetDocumentFileBytes(document,folder).Length,fileName);
				Assert.IsTrue(ImageStore.GetImageSize(document,folder).IsEmpty,fileName);
				Assert.IsFalse(Documents.DocExists(document.DocNum),fileName);
				Assert.AreEqual("",Documents.GetPath(document.DocNum),fileName);
				Assert.IsNull(Documents.GetPaths(new List<long> { document.DocNum },_atoZ).Single(),fileName);
				StringAssert.Contains(Documents.OpenDoc(document.DocNum),"cannot be opened",fileName);
				Throws<ODException>(() => ImageStore.GetFilePath(document,folder),fileName);
				Throws<ODException>(() => ImageHelper.GetImageCropped(document,folder),fileName);
				Documents.GetThumbnail(document,folder).Dispose();
				Assert.IsNull(VideoMedia.GetThumbnailPath(document,folder),fileName);
				AssertUnchanged(listFiles,fileName);
				document.FileName=Path.ChangeExtension(fileName,".dcm");
				DicomImageReadResult dicomImageReadResult=ImageStore.OpenBitmapDicomResult(document,folder);
				Assert.AreEqual(DicomImageReadStatus.FileError,dicomImageReadResult.Status,fileName);
			}
			Assert.AreEqual(0,Directory.GetFiles(folder,"*",SearchOption.AllDirectories).Count(x => Path.GetFileName(x)!=OTHER),"Nothing is written.");
		}

		[TestMethod]
		public void Export_AnotherName_WritesNothing() {
			string folder=Folder();
			string pathExport=Path.Combine(_root,"export.png");
			foreach(string fileName in GetNamesNotUsed(folder,out _)) {
				Document document=InsertDocument(fileName);
				Throws<ODException>(() => ImageStore.Export(pathExport,document,_patient),fileName);
				Assert.IsFalse(File.Exists(pathExport),fileName);
			}
		}

		[TestMethod]
		public void Save_AnotherName_WritesNothing() {
			string folder=Folder();
			string pathSource=Path.Combine(_root,"source.png");
			File.WriteAllBytes(pathSource,new byte[] { 1,2,3 });
			using Bitmap bitmap=new Bitmap(5,5);
			foreach(string fileName in GetNamesNotUsed(folder,out List<string> listFiles).Append("..\\new.png")) {
				Document document=InsertDocument(fileName);
				Throws<ODException>(() => ImageStore.SaveDocument(document,new byte[] { 1,2,3 },folder),fileName);
				Throws<ODException>(() => ImageStore.SaveDocument(document,pathSource,folder),fileName);
				Throws<ODException>(() => ImageStore.SaveDocument(document,bitmap,ImageFormat.Png,folder),fileName);
				Throws<ODException>(() => ImageStore.SaveChartLetterFile(document,new byte[] { 1,2,3 },folder),fileName);
				AssertUnchanged(listFiles,fileName);
			}
			Assert.IsFalse(File.Exists(Path.Combine(Path.GetDirectoryName(folder)!,"new.png")));
		}

		[TestMethod]
		public void MoveAndCopy_AnotherName_ChangeNothing() {
			string folder=Folder();
			Patient patientTo=ImagingDb.CreatePatient("namesto");
			foreach(string fileName in GetNamesNotUsed(folder,out List<string> listFiles)) {
				Document document=InsertDocument(fileName);
				ImageTransfer.MoveResult moveResult=ImageTransfer.Move(new List<Document> { document },null,_patient,patientTo);
				StringAssert.Contains(moveResult.Error,"nothing was moved",fileName);
				Assert.IsFalse(moveResult.Error.Contains(OTHER),moveResult.Error);
				Assert.AreEqual(_patient.PatNum,Documents.GetByNum(document.DocNum).PatNum,fileName);
				Assert.Throws<Exception>(() => ImageTransfer.CopyDocument(document,_patient,patientTo,ImagingDb.GetImageCategory(),null,doCopyDrawings:false),fileName);
				Assert.AreEqual(0,Documents.GetAllWithPat(patientTo.PatNum).Length,fileName);
				Assert.AreEqual(0,Directory.GetFiles(ImageStore.GetPatientFolder(patientTo,_atoZ)).Length,fileName);
				AssertUnchanged(listFiles,fileName);
			}
		}

		///<summary>With cloud storage nothing is asked of the storage for such a name: here there is none, and a call would fail.</summary>
		[TestMethod]
		public void CloudStorage_AnotherName_IsNotAskedFor() {
			foreach(string fileName in new[] { "..\\"+OTHER,"../"+OTHER,"sub/"+OTHER,"" }) {
				ImagingDb.SetStorage(DataStorageType.SftpAtoZ);
				Document document=InsertDocument(fileName);
				string folder="/Images/A/Aimg1";
				Assert.IsNull(ImageStore.OpenImage(document,folder),fileName);
				Assert.AreEqual(0,ImageStore.GetDocumentFileBytes(document,folder).Length,fileName);
				ImageStore.DeleteThumbnailImage(document,folder);
				ImageStore.DeleteDocuments(new List<Document> { document },folder);
				Assert.IsFalse(IsDocumentThere(document),fileName);
				if(fileName!="") {
					Throws<ODException>(() => ImageStore.SaveDocument(document,new byte[] { 1 },folder),fileName);
				}
			}
			Assert.AreEqual("/Images/A/Aimg1\\a.png",ImageStore.GetFilePath(new Document { FileName="a.png" },"/Images/A/Aimg1"),"As before: the storage call turns the separator.");
		}
		#endregion Documents

		#region EOBs and amendments
		[TestMethod]
		public void Eob_AnotherName_IsNotUsed() {
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=1,CarrierName="",BankBranch="",CheckNum="",Note="" };
			ClaimPayments.Insert(claimPayment);
			string folder=ImageStore.GetEobFolder();
			string pathExport=Path.Combine(_root,"export.png");
			foreach(string fileName in GetNamesNotUsed(folder,out List<string> listFiles)) {
				EobAttach eobAttach=new EobAttach { ClaimPaymentNum=claimPayment.ClaimPaymentNum,DateTCreated=DateTime.Today,FileName=fileName,RawBase64="" };
				EobAttaches.Insert(eobAttach);
				eobAttach=EobAttaches.GetOne(eobAttach.EobAttachNum);
				Assert.AreEqual(fileName,eobAttach.FileName);
				Throws<ApplicationException>(() => ImageStore.OpenImagesEob(eobAttach),fileName);
				Throws<ApplicationException>(() => ImageStore.ExportEobAttach(pathExport,eobAttach),fileName);
				Assert.AreEqual("",EobAttaches.GetPath(eobAttach.EobAttachNum),fileName);
				using Bitmap bitmap=new Bitmap(5,5);
				Throws<ApplicationException>(() => ImageStore.SaveEobAttach(eobAttach,Path.Combine(folder,"sub",OTHER),folder),fileName);
				Assert.IsNull(OpenPmsDentalBusiness.Eclaims.PrimaryEobs.ReadScanBytes(eobAttach,out string refusal),fileName);
				Assert.AreNotEqual("",refusal);
				ImageStore.DeleteEobAttach(eobAttach);
				Assert.IsNull(EobAttaches.GetOne(eobAttach.EobAttachNum),fileName);
				Assert.IsFalse(File.Exists(pathExport),fileName);
				AssertUnchanged(listFiles,fileName);
			}
		}

		[TestMethod]
		public void Amendment_AnotherName_IsNotUsed() {
			string folder=ImageStore.GetAmdFolder();
			string pathExport=Path.Combine(_root,"export.png");
			foreach(string fileName in GetNamesNotUsed(folder,out List<string> listFiles)) {
				EhrAmendment ehrAmendment=new EhrAmendment { PatNum=_patient.PatNum,Description="",SourceName="",FileName=fileName,RawBase64="",DateTRequest=DateTime.Today };
				EhrAmendments.Insert(ehrAmendment);
				Throws<ApplicationException>(() => ImageStore.OpenImagesAmd(ehrAmendment),fileName);
				Throws<ApplicationException>(() => ImageStore.ExportAmdAttach(pathExport,ehrAmendment),fileName);
				Throws<ApplicationException>(() => ImageStore.SaveAmdAttach(ehrAmendment,Path.Combine(folder,"sub",OTHER),folder),fileName);
				ImageStore.CleanAmdAttach(fileName);
				ImageStore.DeleteAmdAttach(ehrAmendment);
				Assert.AreEqual("",EhrAmendments.GetOne(ehrAmendment.EhrAmendmentNum).FileName,fileName);
				Assert.IsFalse(File.Exists(pathExport),fileName);
				AssertUnchanged(listFiles,fileName);
			}
		}
		#endregion EOBs and amendments

		///<summary>tools/check_stored_file_names.sql counts what the program does not use, one name at a time and by each of the three rules, and changes nothing.</summary>
		[TestMethod]
		public void TheCheckOfADatabase_CountsWhatTheProgramDoesNotUse() {
			string command=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("tools","check_stored_file_names.sql")));
			long GetNotUsed(string place) {
				return DataCore.GetTable(command).Select("Place='"+place+"'").Select(x => PIn.Long(x["NotUsed"].ToString())).SingleOrDefault();
			}
			List<string> listNames=PathInsideTests.ArrayNames.Concat(PathInsideTests.ArrayNotNames).Concat(PathInsideTests.ArrayNotNamesBelow).Concat(new[] { "In\\a.png","out/a.png","In\\","In\\sub\\a.png",
				"sub\\a.png","sub/b/c d.png","A.rvg\\A0000012\\" }).Where(x => x.Trim()!="" && x.Length<250).Distinct().ToList();
			void Compare(string place,string insert,Func<string,bool> funcIsUsed) {
				long countBefore=GetNotUsed(place);
				DataCore.NonQ(insert);
				string table=place.Split('.')[0];
				string column=place.Split('.')[1].Split(' ')[0];
				string where=" WHERE "+column+"=";
				string nameLast="for the check";
				foreach(string name in listNames) {
					DataCore.NonQ("UPDATE "+table+" SET "+column+"='"+POut.String(name)+"' WHERE BINARY "+column+"='"+POut.String(nameLast)+"'");
					nameLast=name;
					Assert.AreEqual(funcIsUsed(name) ? countBefore : countBefore+1,GetNotUsed(place),place+": "+name);
				}
				DataCore.NonQ("DELETE FROM "+table+" WHERE BINARY "+column+"='"+POut.String(nameLast)+"'");
			}
			Compare("eobattach.FileName","INSERT INTO eobattach (ClaimPaymentNum,DateTCreated,FileName,RawBase64,ClaimNumPreAuth) VALUES (1,NOW(),'for the check','',0)",PathInside.IsFileName);
			Compare("emailattach.ActualFileName","INSERT INTO emailattach (EmailMessageNum,DisplayedFileName,ActualFileName,EmailTemplateNum) VALUES (1,'a','for the check',0)",StoredFiles.IsAttachName);
			Compare("claimattach.ActualFileName","INSERT INTO claimattach (ClaimNum,DisplayedFileName,ActualFileName,ImageReferenceId) VALUES (1,'a','for the check',0)",StoredFiles.IsAttachName);
			Compare("lettermerge.TemplateName","INSERT INTO lettermerge (Description,TemplateName,DataFileName,Category,ImageFolder) VALUES ('a','for the check','a.txt',0,0)",
				x => PathInside.GetPathBelow("C:\\Letters",x)!=null);
			//What the program itself puts into a new database; the other tests of this class leave such names in document and patient.
			foreach(string place in new[] { "claimformitem.ImageFileName","sheetfielddef.FieldName (images)","medlab.FileName","program.PluginDllName" }) {
				Assert.AreEqual(0,GetNotUsed(place),place);
			}
		}

		///<summary>The images a wiki page or an e-mail template names in its text.</summary>
		[TestMethod]
		public void TheCheckOfADatabase_CountsTextsWithSuchAnImage() {
			string command=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("tools","check_stored_file_names.sql")));
			const string PLACE="emailtemplate.BodyText (images)";
			long GetNotUsed() {
				return DataCore.GetTable(command).Select("Place='"+PLACE+"'").Select(x => PIn.Long(x["NotUsed"].ToString())).SingleOrDefault();
			}
			long countBefore=GetNotUsed();
			long emailTemplateNum=DataCore.NonQ("INSERT INTO emailtemplate (Subject,BodyText,Description,TemplateType) VALUES ('a','a','a',0)",getInsertID:true);
			try {
				foreach((string text,bool isUsed) in new[] { ("a [[img:logo (2).png]] b.. [[img:sub/a..b.png]]: c",true),("[[img:https://www.example.com/a.png]] ..\\x: ",true),("no image ..\\a:b",true),
					("a [[img:..\\a.png]]",false),("[[img:logo.png]] [[img:sub/../../a.png]]",false),("[[img:C:\\a.png]]",false),("[[img:/a.png]]",false),("[[img:sub\\NUL]]",false) })
				{
					DataCore.NonQ("UPDATE emailtemplate SET BodyText='"+POut.String(text)+"' WHERE EmailTemplateNum="+POut.Long(emailTemplateNum));
					Assert.AreEqual(isUsed ? countBefore : countBefore+1,GetNotUsed(),text);
				}
			}
			finally {
				DataCore.NonQ("DELETE FROM emailtemplate WHERE EmailTemplateNum="+POut.Long(emailTemplateNum));
			}
		}

		///<summary>The pictures of e-mails whose src names a place (EmailPictures).</summary>
		[TestMethod]
		public void TheCheckOfADatabase_CountsEmailTextsWithAPictureFromElsewhere() {
			string command=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("tools","check_stored_file_names.sql")));
			foreach((string table,string column,string insert,string where) in new[] {
				("emailtemplate","BodyText","INSERT INTO emailtemplate (Subject,BodyText,Description,TemplateType) VALUES ('a','a','for the check',2)","Description='for the check'"),
				("emailautograph","AutographText","INSERT INTO emailautograph (Description,EmailAddress,AutographText) VALUES ('for the check','','a')","Description='for the check'"),
				("preference","ValueString","INSERT INTO preference (PrefName,ValueString) VALUES ('EmailForTheCheck','a')","PrefName='EmailForTheCheck'") })
			{
				long GetNotUsed() {
					return DataCore.GetTable(command).Select("Place='"+table+"."+column+" (src)'").Select(x => PIn.Long(x["NotUsed"].ToString())).SingleOrDefault();
				}
				long countBefore=GetNotUsed();
				DataCore.NonQ(insert);
				try {
					foreach((string text,bool isSent) in new[] { ("a:\\b <img src=\"logo (2).png\"> <a href=\"C:\\a\">",true),("<IMG alt='a/b' src='https://www.example.com/a.png'>",true),("<img src=\" data:image/png;base64,iV//B\">",true),
						("<img src=cid:a//b.png />",true),("no picture C:\\a",true),("<img src=\"\">",true),("<img src=\"sub/a..b.png\">",true),("<img src=sub\\a.png>",true),("<img src=\"C:\\a.png\">",false),
						("<img src=\"logo.png\"><p><img width=\"5\" src = '//files.example.com/a.png'>",false),("<IMG SRC=..\\a.png>",false),("<img\nsrc=\"file:///C:/a.png\">",false),("<img src=\"sub/../a.png\">",false),
						("<img src=\"\\\\files.example.com\\a.png\">",false),("<img src=\"/a.png\">",false),("<img src=\"C:a.png\">",false),("<img src='..'>",false),("<img src=sub//a.png>",false) })
					{
						DataCore.NonQ("UPDATE "+table+" SET "+column+"='"+POut.String(text)+"' WHERE "+where);
						Assert.AreEqual(isSent ? countBefore : countBefore+1,GetNotUsed(),table+": "+text);
						EmailMessage emailMessage=new EmailMessage { HtmlType=EmailType.RawHtml,BodyText=text };
						if(isSent) {
							EmailPictures.Check(emailMessage);
						}
						else {
							Assert.Throws<ODException>(() => EmailPictures.Check(emailMessage),text);
						}
					}
				}
				finally {
					DataCore.NonQ("DELETE FROM "+table+" WHERE "+where);
				}
			}
		}

		#region The patient's folder
		[TestMethod]
		public void PatientFolder_AnotherName_IsNotMadeOrUsed() {
			foreach(string name in new[] { "..\\..\\Elsewhere","..","A/../../../Elsewhere","\\Elsewhere","A\\B","C:Elsewhere","NUL" }) {
				Patient patientOld=_patient.Copy();
				_patient.ImageFolder=name;
				Patients.Update(_patient,patientOld);
				ApplicationException applicationException=Assert.Throws<ApplicationException>(() => Folder(),name);
				Assert.IsFalse(applicationException.Message.Contains("Elsewhere"),applicationException.Message);
				Assert.AreEqual(0,Directory.GetDirectories(_atoZ).Length,name);
				Assert.AreEqual(1,Directory.GetDirectories(_root).Length,name);
				Assert.IsNull(Documents.GetPaths(new List<long> { InsertDocument("a.png").DocNum },_atoZ).Single(),name);
			}
			foreach(string name in new[] { "AimgSynthetic1","M\u00FCller12","\u5C71 2","a.b (3)" }) {
				_patient.ImageFolder=name;
				Assert.AreEqual(Path.Combine(_atoZ,name.Substring(0,1).ToUpper(),name),Folder());
				Assert.IsTrue(Directory.Exists(Folder()));
			}
		}
		#endregion The patient's folder
	}
}

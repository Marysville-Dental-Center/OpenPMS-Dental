// IMG-NAMES (docs/port-notes/IMG-NAMES.md): the other files a record names, whose stored name is checked before the file is used too: attachments of
// e-mails and claims, sheets' and claim forms' images, pictures of the wiki and of e-mails, maintenance records. A scratch database and a scratch A to Z
// folder. Synthetic data only.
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
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.Email;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;

namespace ImagingTests {
	[TestClass]
	public class StoredFileNameOtherDbTests {
		private const string OTHER="other.png";
		private string _atoZ="";
		private Func<ApiArea,bool>? _funcIsRoutedWas;

		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			_funcIsRoutedWas=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => false;//e-mail writes this database itself, as the OpenPMS API would
			_atoZ=Path.Combine(Path.GetTempPath(),"aimg_others_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ);
			File.WriteAllBytes(Path.Combine(_atoZ,OTHER),Png());
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ImagingDb.SkipReason==null) {
				ApiRouting.FuncIsRoutedOverride=_funcIsRoutedWas;
				ImagingDb.SetStorage(DataStorageType.InDatabase);
				Directory.Delete(_atoZ,true);
			}
		}

		#region Records
		private static byte[] Png() {
			using Bitmap bitmap=new Bitmap(40,30);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		///<summary>A file at relative under folder, with its folders.</summary>
		private static string WriteFile(string folder,string relative,byte[]? arrayBytes=null) {
			string path=Path.Combine(folder,relative.Replace('/','\\'));
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllBytes(path,arrayBytes??Png());
			return path;
		}

		private void AssertOtherUnchanged(string message) {
			CollectionAssert.AreEqual(Png(),File.ReadAllBytes(Path.Combine(_atoZ,OTHER)),message);
		}

		private static EmailAttach InsertAttach(string actualFileName,long emailMessageNum=0) {
			EmailAttach emailAttach=new EmailAttach { EmailMessageNum=emailMessageNum,DisplayedFileName="shown.png",ActualFileName=actualFileName };
			emailAttach.EmailAttachNum=DataCore.NonQ("INSERT INTO emailattach (EmailMessageNum,DisplayedFileName,ActualFileName,EmailTemplateNum) VALUES ("
				+POut.Long(emailMessageNum)+",'shown.png','"+POut.String(actualFileName)+"',0)",getInsertID:true);
			return emailAttach;
		}
		#endregion Records

		#region Attachments
		///<summary>Names the program gives: in the folder itself, or in its In or Out folder.</summary>
		[TestMethod]
		public void Attachments_InTheirFolderOrInAndOut_AreRead() {
			string folder=EmailAttaches.GetAttachPath();
			foreach(string name in new[] { "20260302_1234.png","In\\20260302_1_AbCd_M\u00FCller (2).png","Out\\20260302_1_AbCd_a..b.png","In/20260302_2.png","in\\old.png" }) {
				string path=WriteFile(folder,name);
				BasicEmailAttachment basicEmailAttachment=EmailMessages.GetListAttachmentsAndDownload(new EmailAttach { ActualFileName=name,DisplayedFileName="shown.png" }).Single();
				Assert.AreEqual(path.ToLower(),Path.GetFullPath(basicEmailAttachment.FullPath).ToLower(),name);
				Assert.AreEqual(1,CanadianOutput.GetInfoForAttachments(new List<ClaimAttach> { new ClaimAttach { ActualFileName=name,DisplayedFileName="shown.png" } }).Count,name);
			}
			EmailAttach emailAttach=EmailAttaches.CreateAttach("Letter: a/b.png",Png());
			Assert.IsTrue(File.Exists(ODFileUtils.CombinePaths(folder,emailAttach.ActualFileName)),emailAttach.ActualFileName);
			Assert.AreEqual(1,EmailMessages.GetListAttachmentsAndDownload(emailAttach).Count);
		}

		///<summary>The share is gone: the path was "EmailAttachments" alone, a folder made where the program runs, and a patient's file stayed on that computer.</summary>
		[TestMethod]
		public void Attachments_WithoutTheImageFolder_AreRefused_AndNoFolderIsMadeWhereTheProgramRuns() {
			string docPathWas=PrefC.GetString(PrefName.DocPath);
			string folderHere=Path.Combine(Directory.GetCurrentDirectory(),"EmailAttachments");
			Assert.IsFalse(Directory.Exists(folderHere),"Left by something else.");
			try {
				Prefs.UpdateString(PrefName.DocPath,Path.Combine(_atoZ,"gone"));
				ImagingDb.SetStorage(DataStorageType.LocalAtoZ,"");
				Assert.IsNull(ImageStore.GetPreferredAtoZpath());
				StringAssert.Contains(Assert.ThrowsExactly<AttachStoreException>(() => EmailAttaches.GetAttachPath()).Message,"image folder");
				Assert.ThrowsExactly<AttachStoreException>(() => EmailAttaches.CreateAttach("Letter.png",Png()));
				Assert.ThrowsExactly<AttachStoreException>(EmailAttaches.CheckFolder);
				ImagingDb.SetStorage(DataStorageType.LocalAtoZ,Path.Combine(_atoZ,OTHER));//a path is set, and no folder can be made there
				Assert.IsTrue(Assert.ThrowsExactly<AttachStoreException>(EmailAttaches.CheckFolder).IsFolderMissing);
				ImagingDb.SetStorage(DataStorageType.LocalAtoZ,"");
				string? path=StoredFiles.TryGetAttachPath(new EmailAttach { ActualFileName="20260302_1234.png" });
				Assert.IsTrue(Path.IsPathFullyQualified(path!) && !File.Exists(path),"Opening one says that it is not there.");
				Assert.IsFalse(Directory.Exists(folderHere));
			}
			finally {
				Prefs.UpdateString(PrefName.DocPath,docPathWas);
				ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ);
				if(Directory.Exists(folderHere)) {
					Directory.Delete(folderHere,true);
				}
			}
		}

		///<summary>TEXT-LENGTHS: the record had the first 255 characters of the name, or another sign for an emoji, and led to no file; a longer name could not be written.</summary>
		[TestMethod]
		public void Attachments_LongNamesAndCharactersTheColumnCannotHold_AreFoundAgain() {
			string folder=EmailAttaches.GetAttachPath();
			foreach(string name in new[] { new string('a',226)+".png",new string('\u00FC',240)+".png","smile \U0001F600.png","half \uD83D.png" }) {
				EmailAttach emailAttach=EmailAttaches.CreateAttach(name,Png());
				DataCore.NonQ("DELETE FROM emailattach");
				InsertAttach(emailAttach.ActualFileName);
				string actualFileName=DataCore.GetScalar("SELECT ActualFileName FROM emailattach");
				Assert.AreEqual(emailAttach.ActualFileName,actualFileName);
				Assert.IsTrue(File.Exists(ODFileUtils.CombinePaths(folder,actualFileName)),actualFileName);
				StringAssert.EndsWith(actualFileName,".png");
				Assert.AreEqual(name,emailAttach.DisplayedFileName,"It is shown by the name it came with.");
			}
		}

		///<summary>TEXT-LENGTHS: a file put into the patient's folder by hand whose name the column stores otherwise was added again each time.</summary>
		[TestMethod]
		public void AFileWhoseNameCannotBeStored_IsRenamed_AndAddedOnce() {
			Patient patient=ImagingDb.CreatePatient("TextLen");
			string folder=ImageStore.GetPatientFolder(patient,_atoZ);
			WriteFile(folder,"smile \U0001F600.png");
			WriteFile(folder,"plain.png");
			for(int i=0;i<2;i++) {
				Documents.InsertMissing(patient,Directory.GetFiles(folder).ToList());
				CollectionAssert.AreEquivalent(new[] { "plain.png","smile _.png" },Documents.GetAllWithPat(patient.PatNum).Select(x => x.FileName).ToArray(),"time "+(i+1));
			}
			Assert.IsTrue(File.Exists(Path.Combine(folder,"smile _.png")));
		}

		[TestMethod]
		public void Attachments_AnotherName_AreNotRead() {
			string folder=EmailAttaches.GetAttachPath();
			WriteFile(folder,"sub\\"+OTHER);
			WriteFile(folder,"In\\sub\\"+OTHER);
			byte[] arrayCcd=System.Text.Encoding.UTF8.GetBytes("<ClinicalDocument/>");
			WriteFile(_atoZ,"other.xml",arrayCcd);
			foreach(string name in new[] { "..\\"+OTHER,"../"+OTHER,"In\\..\\..\\"+OTHER,"sub\\"+OTHER,"In\\sub\\"+OTHER,Path.Combine(_atoZ,OTHER) }) {
				EmailAttach emailAttach=new EmailAttach { ActualFileName=name,DisplayedFileName="shown.png" };
				Assert.Throws<ODException>(() => EmailMessages.GetListAttachmentsAndDownload(emailAttach),name);
				ODException odException=Assert.Throws<ODException>(() => CanadianOutput.GetInfoForAttachments(new List<ClaimAttach> { new ClaimAttach { ActualFileName=name,
					DisplayedFileName="shown.png" } }),name);
				Assert.IsFalse(odException.Message.Contains(OTHER),odException.Message);
				Assert.IsFalse(EhrCCD.IsCcdEmailAttachment(new EmailAttach { ActualFileName=Path.ChangeExtension(name,".xml"),DisplayedFileName="shown.xml" }),name);
			}
		}

		///<summary>Database Maintenance's Unattached Email Attachments: the record of a name that is not used goes, no file is touched.</summary>
		[TestMethod]
		public void Attachments_UnattachedOnesAreDeleted_AnotherNameIsLeft() {
			string folder=EmailAttaches.GetAttachPath();
			string pathIn=WriteFile(folder,"In\\left.png");
			string pathSub=WriteFile(folder,"sub\\"+OTHER);
			InsertAttach("In\\left.png",long.MaxValue);
			InsertAttach("..\\"+OTHER,long.MaxValue);
			InsertAttach("sub\\"+OTHER,long.MaxValue);
			InsertAttach("",long.MaxValue);
			DatabaseMaintenances.CleanUpUnattachedAttachments();
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM emailattach WHERE EmailMessageNum="+POut.Long(long.MaxValue)));
			Assert.IsFalse(File.Exists(pathIn));
			Assert.IsTrue(File.Exists(pathSub));
			AssertOtherUnchanged("");
		}
		#endregion Attachments

		#region Sheets, wiki, e-mail pictures, maintenance
		private static Sheet MakeSheet(string fieldName) {
			return new Sheet { Width=800,Height=1000,SheetFields=new List<SheetField> { new SheetField { FieldType=SheetFieldType.Image,FieldName=fieldName,FieldValue="",XPos=0,YPos=100,Width=50,
				Height=60,FontName="Arial",FontSize=10,GrowthBehavior=GrowthBehaviorEnum.None } } };
		}

		///<summary>An image field whose image is there keeps its height; one without an image gets none.</summary>
		[TestMethod]
		public void SheetImage_AnotherName_IsNoImage() {
			string folder=SheetUtil.GetImagePath();
			foreach(string name in new[] { "logo.png","Logo (2) \u00FC.png","sub\\logo.png","sub/logo.png" }) {
				WriteFile(folder,name);
				Sheet sheet=MakeSheet(name);
				SheetUtil.CalculateHeights(sheet);
				Assert.AreEqual(60,sheet.SheetFields[0].Height,name);
			}
			foreach(string name in new[] { "..\\"+OTHER,"sub/../../"+OTHER,Path.Combine(_atoZ,OTHER) }) {
				Sheet sheet=MakeSheet(name);
				SheetUtil.CalculateHeights(sheet);
				Assert.AreEqual(0,sheet.SheetFields[0].Height,name);
			}
		}

		[TestMethod]
		public void WikiImage_AnotherName_IsNotShown() {
			string folder=WikiPages.GetWikiPath();
			foreach(string name in new[] { "plan.png","sub\\plan.png","The front's plan (2).png" }) {
				WriteFile(folder,name);
				StringAssert.Contains(MarkupEdit.TranslateToXhtml("[[img:"+name+"]]",isPreviewOnly:true,canAggregate:false),
					"file:///"+ODFileUtils.CombinePaths(folder,name).Replace("\\","/"),name);
			}
			foreach(string name in new[] { "..\\"+OTHER,"sub/../../"+OTHER }) {
				Assert.Throws<ODException>(() => MarkupEdit.TranslateToXhtml("[[img:"+name+"]]",isPreviewOnly:true,canAggregate:false),name);
			}
		}

		[TestMethod]
		public void EmailPicture_AnotherName_IsNotShownOrSent() {
			string folder=ImageStore.GetEmailImagePath();
			foreach(string name in new[] { "logo.png","The office's logo.png" }) {
				string path=WriteFile(folder,name);
				string html=MarkupEdit.TranslateToXhtml("[[img:"+name+"]]",isPreviewOnly:false,isEmail:true,canAggregate:false);
				StringAssert.Contains(html,path,name);
				StringAssert.Contains(EmailMessages.EmbedImages(html),Convert.ToBase64String(Png()),name);
			}
			foreach(string name in new[] { "..\\"+OTHER,"../"+OTHER }) {
				string html=MarkupEdit.TranslateToXhtml("[[img:"+name+"]]",isPreviewOnly:false,isEmail:true,canAggregate:false);
				Assert.IsFalse(html.Contains(OTHER),html);
				Assert.IsFalse(EmailMessages.EmbedImages(html).Contains("base64"),name);
			}
			Assert.AreEqual(0,Directory.GetFiles(folder).Count(x => Path.GetFileName(x)==OTHER));
		}

		[TestMethod]
		public void MaintenanceAttachment_AnotherName_HasNoPath() {
			string folder=OpenPmsDentalBusiness.MaintAttachments.GetFolder(5);
			Assert.AreEqual(ODFileUtils.CombinePaths(folder,"20260302-101112_a (1).pdf"),OpenPmsDentalBusiness.MaintAttachments.GetFilePath(5,"20260302-101112_a (1).pdf"));
			foreach(string name in new[] { "..\\..\\"+OTHER,"../6/a.pdf","sub\\a.pdf",Path.Combine(_atoZ,OTHER),"" }) {
				Assert.IsNull(OpenPmsDentalBusiness.MaintAttachments.GetFilePath(5,name),name);
			}
		}

		///<summary>An image sent with a claim is found by its name, also one with an apostrophe.</summary>
		[TestMethod]
		public void ImageOfAClaim_IsFoundByItsName() {
			Patient patient=ImagingDb.CreatePatient("dxc");
			Document document=new Document { PatNum=patient.PatNum,FileName="Tooth's x-ray "+Guid.NewGuid().ToString("N")+".png",DocCategory=ImagingDb.GetImageCategory(),DateCreated=DateTime.Today,
				Description="",Note="",Signature="",ToothNumbers="",RawBase64="" };
			Documents.Insert(document);
			Assert.AreEqual(document.DocNum,Documents.GetDocumentForDXC(new ClaimAttach { ActualFileName=document.FileName }).DocNum);
		}
		#endregion Sheets, wiki, e-mail pictures, maintenance
	}
}

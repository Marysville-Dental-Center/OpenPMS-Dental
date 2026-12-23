// BUGS-IMAGES (docs/specs/api-images-forms.md, section 9): Mount Info's save, a later date, the brightness slider, who may draw, the program's own
// documents, and the PDF of a lab result with no patient, on a scratch database and scratch A to Z folders. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingTests {
	[TestClass]
	public class ImageBugsDbTests {
		private string _atoZ="";

		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			ImagingDb.SetStorage(DataStorageType.InDatabase);
			_atoZ=Path.Combine(Path.GetTempPath(),"aimg_bugs_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=new Userod();
			if(ImagingDb.SkipReason==null) {
				ImagingDb.SetStorage(DataStorageType.InDatabase);
			}
			Directory.Delete(_atoZ,true);
		}

		private static Mount MakeMount(Patient patient,DateTime dateCreated) {
			Mount mount=new Mount { PatNum=patient.PatNum,DocCategory=ImagingDb.GetImageCategory(),DateCreated=dateCreated,Description="FMX",Note="",Width=100,Height=100,
				ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=1,Width=100,Height=100,ToothNumbers="",TextShowing="" });
			return Mounts.GetByNum(mount.MountNum);
		}

		private static Document PutInMount(Document document,Mount mount) {
			Document documentOld=document.Copy();
			document.MountItemNum=MountItems.GetItemsForMount(mount.MountNum)[0].MountItemNum;
			Documents.Update(document,documentOld);
			return Documents.GetByNum(document.DocNum);
		}

		///<summary>Bugs 10 and 12, and the owner's rule for drawings of 2026-12-22.</summary>
		[TestMethod]
		public void AMount_NeedsImageEditForItsDate_AndSignedImageEditWithASignedImage() {
			Patient patient=ImagingDb.CreatePatient("mountedit");
			Mount mount=MakeMount(patient,DateTime.Now.AddDays(-30));
			Document[] arrayUnsigned={ ImagingDb.CreateDocument(patient,"",DateTime.Now),null! };
			Document[] arraySigned={ ImagingDb.CreateDocument(patient,"synthetic-signature",DateTime.Now) };
			ImagingDb.LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageCreate);
			Assert.IsFalse(ImageSignaturePermissions.IsAuthorizedToEditMount(mount,arrayUnsigned,suppressMessage:true));
			ImagingDb.LogInWith(EnumPermType.ImageEdit);
			Assert.IsTrue(ImageSignaturePermissions.IsAuthorizedToEditMount(mount,arrayUnsigned,suppressMessage:true));
			Assert.IsFalse(ImageSignaturePermissions.IsAuthorizedToEditMount(mount,arraySigned,suppressMessage:true));
			ImagingDb.LogInWith(EnumPermType.ImageEdit,EnumPermType.SignedImageEdit);
			Assert.IsTrue(ImageSignaturePermissions.IsAuthorizedToEditMount(mount,arraySigned,suppressMessage:true));
			ImagingDb.LogInWithDays((EnumPermType.ImageEdit,7));
			Assert.IsFalse(ImageSignaturePermissions.IsAuthorizedToEditMount(mount,arrayUnsigned,suppressMessage:true),"Older than its lock.");
		}

		///<summary>A mount of two slots, 40 x 30 each, both filled, with an AI drawing and a drawing of its own on the first image.</summary>
		private static (Mount mount,List<MountItem> listSlots,Document document1,Document document2) MakeFilledMount(Patient patient,DateTime dateCreated,string signature1) {
			Mount mount=new Mount { PatNum=patient.PatNum,DocCategory=ImagingDb.GetImageCategory(),DateCreated=dateCreated,Description="BW",Note="",Width=80,Height=30,
				ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			for(int i=0;i<2;i++) {
				MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=i+1,Xpos=i*40,Width=40,Height=30,ToothNumbers="",TextShowing="" });
			}
			List<MountItem> listSlots=MountItems.GetItemsForMount(mount.MountNum);
			Document[] arrayDocuments={ ImagingDb.CreateDocument(patient,signature1,DateTime.Now),ImagingDb.CreateDocument(patient,"",DateTime.Now) };
			for(int i=0;i<2;i++) {
				Document documentOld=arrayDocuments[i].Copy();
				arrayDocuments[i].MountItemNum=listSlots[i].MountItemNum;
				Documents.Update(arrayDocuments[i],documentOld);
				arrayDocuments[i]=Documents.GetByNum(arrayDocuments[i].DocNum);
			}
			foreach(EnumImageAnnotVendor enumImageAnnotVendor in new[] { EnumImageAnnotVendor.Pearl,EnumImageAnnotVendor.OpenDental }) {
				ImageDraw imageDraw=new ImageDraw { DocNum=arrayDocuments[0].DocNum,MountNum=enumImageAnnotVendor==EnumImageAnnotVendor.Pearl ? mount.MountNum : 0,
					DrawType=ImageDrawType.Line,ColorDraw=Color.Red,DrawText="",ImageAnnotVendor=enumImageAnnotVendor };
				imageDraw.SetDrawingSegment(new List<PointF> { new PointF(5,5),new PointF(9,9) });
				ImageDraws.Insert(imageDraw);
			}
			return (mount,listSlots,arrayDocuments[0],arrayDocuments[1]);
		}

		///<summary>Where each image is, the items, and the drawings, as stored.</summary>
		private static string Stored(Mount mount,params Document[] arrayDocuments) {
			return string.Join("|",MountItems.GetItemsForMount(mount.MountNum).OrderBy(x => x.MountItemNum).Select(x => x.MountItemNum+" "+x.ItemOrder))+" // "
				+string.Join("|",arrayDocuments.Select(x => Documents.GetByNum(x.DocNum).MountItemNum))+" // "
				+string.Join("|",arrayDocuments.SelectMany(x => ImageDraws.RefreshForDoc(x.DocNum)).Select(x => x.DrawingSegment));
		}

		///<summary>Owner, 2026-12-22: Unmount and Remount need Image Edit for the mount's date, and Signed Image Edit for a signed image; without, nothing
		///changes.</summary>
		[TestMethod]
		public void UnmountAndRemount_NeedImageEdit_AndSignedImageEditForASignedImage() {
			Patient patient=ImagingDb.CreatePatient("unmount");
			(Mount mount,List<MountItem> listSlots,Document document1,Document document2)=MakeFilledMount(patient,DateTime.Now.AddDays(-30),"synthetic-signature");
			string stored=Stored(mount,document1,document2);
			void AssertUnmountRefused(Document document,MountItem mountItem,string why) {
				Assert.IsFalse(MountRegroup.Unmount(mount,mountItem,document,suppressMessage:true),why);
				Assert.AreEqual(stored,Stored(mount,document1,document2),why);
			}
			ImagingDb.LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageCreate);
			AssertUnmountRefused(document2,listSlots[1],"Without Image Edit.");
			ImagingDb.LogInWithDays((EnumPermType.ImageEdit,7),(EnumPermType.SignedImageEdit,0));
			AssertUnmountRefused(document2,listSlots[1],"The mount is older than the lock.");
			ImagingDb.LogInWith(EnumPermType.ImageEdit);
			AssertUnmountRefused(document1,listSlots[0],"A signed image.");
			//With them: out of the first slot.
			ImagingDb.LogInWith(EnumPermType.ImageEdit,EnumPermType.SignedImageEdit);
			DataCore.NonQ("UPDATE document SET Description='from another computer' WHERE DocNum="+document1.DocNum);
			Assert.IsTrue(MountRegroup.Unmount(mount,listSlots[0],document1,suppressMessage:true));
			Assert.AreEqual("from another computer",Documents.GetByNum(document1.DocNum).Description,"Only its place is written.");
			MountItem mountItemUnmounted=MountItems.GetItemsForMount(mount.MountNum).Single(x => x.ItemOrder==-1);
			Assert.AreEqual(mountItemUnmounted.MountItemNum,Documents.GetByNum(document1.DocNum).MountItemNum);
			Assert.AreEqual("synthetic-signature",Documents.GetByNum(document1.DocNum).Signature);
			//Back, into the second slot, whose image comes out.
			stored=Stored(mount,document1,document2);
			bool Remount() {
				return MountRegroup.Remount(mount,mountItemUnmounted,document1,new Size(40,30),listSlots[1],document2,suppressMessage:true);
			}
			ImagingDb.LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageCreate);
			Assert.IsFalse(Remount());
			ImagingDb.LogInWith(EnumPermType.ImageEdit);
			Assert.IsFalse(Remount(),"One of the two is signed.");
			Assert.AreEqual(stored,Stored(mount,document1,document2));
			ImagingDb.LogInWith(EnumPermType.ImageEdit,EnumPermType.SignedImageEdit);
			Assert.IsTrue(Remount());
			Assert.AreEqual(listSlots[1].MountItemNum,Documents.GetByNum(document1.DocNum).MountItemNum);
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			Assert.AreEqual(3,listMountItems.Count,"The two slots and the one the other image is in.");
			Assert.AreEqual(listMountItems.Single(x => x.ItemOrder==-1).MountItemNum,Documents.GetByNum(document2.DocNum).MountItemNum);
			List<ImageDraw> listImageDraws=ImageDraws.RefreshForDoc(document1.DocNum);
			Assert.AreEqual("45,5;49,9",listImageDraws.Single(x => x.ImageAnnotVendor==EnumImageAnnotVendor.Pearl).DrawingSegment,"The AI drawing goes with it.");
			Assert.AreEqual("5,5;9,9",listImageDraws.Single(x => x.ImageAnnotVendor==EnumImageAnnotVendor.OpenDental).DrawingSegment,
				"Bug 38: a drawing on the image itself is in the image's pixels and stays.");
		}

		[TestMethod]
		public void ALaterDate_NeedsImageDeleteForThePresentOne() {
			DateTime dateOld=DateTime.Now.AddDays(-30);
			ImagingDb.LogInWithDays((EnumPermType.ImageEdit,0),(EnumPermType.ImageDelete,7));
			Assert.IsFalse(ImageSignaturePermissions.IsDateChangeAllowed(dateOld,DateTime.Now));
			Assert.IsTrue(ImageSignaturePermissions.IsDateChangeAllowed(dateOld,dateOld.AddDays(-1)));
			Assert.IsTrue(ImageSignaturePermissions.IsDateChangeAllowed(DateTime.Now.AddDays(-2),DateTime.Now));
		}

		[TestMethod]
		public void MountInfo_WritesWhatChanged_TheImagesCategory_AndTheLog() {
			Patient patient=ImagingDb.CreatePatient("mountinfo");
			Mount mount=MakeMount(patient,new DateTime(2026,3,2,9,15,33));
			Document document=PutInMount(ImagingDb.CreateDocument(patient,"synthetic-signature",DateTime.Now),mount);
			Assert.IsFalse(Mounts.IsInfoChanged(mount.Copy(),mount));
			Assert.IsFalse(Mounts.SaveInfo(mount.Copy(),mount));
			Assert.AreEqual(0,ImagingDb.GetLogs(EnumPermType.ImageEdit,patient.PatNum).Count,"Nothing changed, nothing logged.");
			long defNumOther=Defs.GetDefsForCategory(DefCat.ImageCats,true).Last().DefNum;
			Assert.AreNotEqual(mount.DocCategory,defNumOther);
			Mount mountNew=mount.Copy();
			mountNew.DocCategory=defNumOther;
			//Another computer changed the note meanwhile.
			DataCore.NonQ("UPDATE mount SET Note='from another computer' WHERE MountNum="+mount.MountNum);
			Assert.IsTrue(Mounts.SaveInfo(mountNew,mount));
			Assert.AreEqual("from another computer",Mounts.GetByNum(mount.MountNum).Note);
			Assert.AreEqual(defNumOther,Documents.GetByNum(document.DocNum).DocCategory);
			StringAssert.StartsWith(ImagingDb.GetLogs(EnumPermType.ImageEdit,patient.PatNum).Single().LogText,"Mount Edited: FMX with category ");
			StringAssert.StartsWith(ImagingDb.GetLogs(EnumPermType.SignedImageEdit,patient.PatNum).Single().LogText,"Signed image edited (moved to category ");
		}

		///<summary>Bug 9.</summary>
		[TestMethod]
		public void Slider_SavesOnlyTheWindow_WithThePermissionAndTheLog() {
			Patient patient=ImagingDb.CreatePatient("slider");
			Document document=ImagingDb.CreateDocument(patient,"",DateTime.Now);
			Document documentSigned=ImagingDb.CreateDocument(patient,"synthetic-signature",DateTime.Now);
			document.WindowingMin=30;
			document.WindowingMax=180;
			documentSigned.WindowingMax=180;
			DataCore.NonQ("UPDATE document SET Description='from another computer' WHERE DocNum="+document.DocNum);
			ImagingDb.LogInWith(EnumPermType.ImageCreate);
			Assert.IsFalse(ImageEnhance.SaveWindow(document,""));
			Assert.AreEqual(0,Documents.GetByNum(document.DocNum).WindowingMax);
			ImagingDb.LogInWith(EnumPermType.ImageEdit);
			Assert.IsTrue(ImageEnhance.SaveWindow(document,""));
			Assert.IsFalse(ImageEnhance.SaveWindow(documentSigned,""),"A signed image needs Signed Image Edit.");
			Document documentNow=Documents.GetByNum(document.DocNum);
			Assert.AreEqual(30,documentNow.WindowingMin);
			Assert.AreEqual(180,documentNow.WindowingMax);
			Assert.AreEqual("from another computer",documentNow.Description);
			StringAssert.Contains(ImagingDb.GetLogs(EnumPermType.ImageEdit,patient.PatNum).Single().LogText,"window 0-0 to 30-180");
		}

		///<summary>Bug 6.</summary>
		[TestMethod]
		public void TheProgramsOwnDocuments_LeaveNoEmptyRowWhenTheFileFails() {
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ);
			Patient patient=ImagingDb.CreatePatient("archive");
			string pathPdf=Path.Combine(_atoZ,"source.pdf");
			string countBefore=DataCore.GetScalar("SELECT COUNT(*) FROM document");
			Assert.Throws<IOException>(() => ImageStore.ImportArchive(pathPdf,ImagingDb.GetImageCategory(),patient,x => "TPArchive"+x));
			Assert.AreEqual(countBefore,DataCore.GetScalar("SELECT COUNT(*) FROM document"),"Not even an empty one, for no patient.");
			File.WriteAllBytes(pathPdf,new byte[] { 1,2,3 });
			Document document=ImageStore.ImportArchive(pathPdf,ImagingDb.GetImageCategory(),patient,x => "TPArchive"+x);
			document=Documents.GetByNum(document.DocNum);
			Assert.AreEqual("TPArchive"+document.DocNum,document.Description);
			Assert.AreEqual("TPArchive"+document.DocNum+".pdf",document.FileName);
			Assert.AreEqual(patient.PatNum,document.PatNum);
			string folder=ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
			Assert.IsTrue(File.Exists(Path.Combine(folder,document.FileName)));
			StringAssert.StartsWith(ImagingDb.GetLogs(EnumPermType.ImageCreate,patient.PatNum).Single().LogText,"Document Created: TPArchive");
			//A stray file of the next name.
			File.WriteAllText(Path.Combine(folder,"TPArchive"+(document.DocNum+1)+".pdf"),"stray");
			document=ImageStore.ImportArchive(pathPdf,ImagingDb.GetImageCategory(),patient,x => "TPArchive"+x);
			Assert.AreEqual(document.Description+"x.pdf",document.FileName);
		}

		///<summary>Bug 26: the second unassigned lab went to the computer's temporary folder, because the folder was there already.</summary>
		[TestMethod]
		public void UnassignedLabPdf_AlwaysInTheImageFolder() {
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ);
			string folder=Path.Combine(_atoZ,"MedLabEmbeddedFiles");
			Assert.IsFalse(Directory.Exists(folder));
			Assert.AreEqual(Path.GetFullPath(folder),Path.GetFullPath(OpenPmsDentalBusiness.HL7.MessageParserMedLab.GetEmbeddedFilesFolder()));
			Assert.IsTrue(Directory.Exists(folder));
			Assert.AreEqual(Path.GetFullPath(folder),Path.GetFullPath(OpenPmsDentalBusiness.HL7.MessageParserMedLab.GetEmbeddedFilesFolder()),"And the next time.");
		}
	}
}

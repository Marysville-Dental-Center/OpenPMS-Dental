// BUGS-IMAGES 1 and 2 (docs/specs/api-images-forms.md, section 9): Move to Patient keeps the row and everything on it, is refused for what belongs
// to the patient, and never leaves an image without its file; Paste copies everything but the signature. A scratch database and scratch A to Z
// folders. Synthetic data only.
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

namespace ImagingTests {
	[TestClass]
	public class ImageTransferDbTests {
		private string _atoZ="";
		private Patient _patientFrom=new Patient();
		private Patient _patientTo=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			_atoZ=Path.Combine(Path.GetTempPath(),"aimg_move_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ);
			_patientFrom=ImagingDb.CreatePatient("from");
			_patientTo=ImagingDb.CreatePatient("to");
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=new Userod();
			if(ImagingDb.SkipReason==null) {
				ImagingDb.SetStorage(DataStorageType.InDatabase);
			}
			Directory.Delete(_atoZ,true);
		}

		#region Records
		private static byte[] Png(int width=40,int height=30,int grey=90) {
			using Bitmap bitmap=new Bitmap(width,height);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.FromArgb(grey,grey,grey));
			}
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		private static string Folder(Patient patient) {
			return ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
		}

		private static string PathOf(Document document,Patient patient) {
			return Path.Combine(Folder(patient),document.FileName);
		}

		///<summary>An X-ray with something in every column a person can set, filters, and a drawing of its own.</summary>
		private Document MakeXray(long mountItemNum=0,int grey=90) {
			Document document=ImageStore.Import(Png(grey:grey),ImagingDb.GetImageCategory(),ImageType.Radiograph,_patientFrom,"image/png",".png");
			Document documentOld=document.Copy();
			document.DateCreated=new DateTime(2026,3,2,10,30,0);
			document.Description="Bitewing left";
			document.ToothNumbers="14,15";
			document.ProvNum=7;
			document.Note="Reviewed with the patient";
			document.Signature="synthetic-signature";
			document.PrintHeading=true;
			document.DegreesRotated=90;
			document.IsFlipped=true;
			document.CropX=3;
			document.CropY=4;
			document.CropW=20;
			document.CropH=10;
			document.WindowingMin=20;
			document.WindowingMax=200;
			document.MountItemNum=mountItemNum;
			Documents.Update(document,documentOld);
			DocumentAdjusts.Upsert(new DocumentAdjust { DocNum=document.DocNum,Gamma=1.4,Sharpen=20 });
			InsertLine(document.DocNum,0,EnumImageAnnotVendor.OpenDental,new PointF(1,2),new PointF(3,4));
			return Documents.GetByNum(document.DocNum);
		}

		private static void InsertLine(long docNum,long mountNum,EnumImageAnnotVendor enumImageAnnotVendor,params PointF[] arrayPoints) {
			ImageDraw imageDraw=new ImageDraw { DocNum=docNum,MountNum=mountNum,DrawType=ImageDrawType.Line,ColorDraw=Color.Red,DrawText="",
				ImageAnnotVendor=enumImageAnnotVendor };
			imageDraw.SetDrawingSegment(arrayPoints.ToList());
			ImageDraws.Insert(imageDraw);
		}

		private Mount MakeMount(int countSlots=2) {
			Mount mount=new Mount { PatNum=_patientFrom.PatNum,DocCategory=ImagingDb.GetImageCategory(),DateCreated=new DateTime(2026,3,2),Description="BW",Note="",
				Width=countSlots*40,Height=30,ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			for(int i=0;i<countSlots;i++) {
				MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=i+1,Xpos=i*40,Ypos=0,Width=40,Height=30,ToothNumbers=(i+2).ToString(),TextShowing="" });
			}
			ImageDraws.Insert(new ImageDraw { MountNum=mount.MountNum,DrawType=ImageDrawType.ScaleValue,DrawingSegment="10 mm 1",DrawText="" });
			return Mounts.GetByNum(mount.MountNum);
		}

		///<summary>Every column that must survive, all but the patient, the file's name and what the database stamps.</summary>
		private static string Fields(Document document) {
			return string.Join("|",document.Description,document.DateCreated.Ticks,document.DocCategory,document.ImgType,document.IsFlipped,document.DegreesRotated,
				document.ToothNumbers,document.Note,document.CropX,document.CropY,document.CropW,document.CropH,document.WindowingMin,document.WindowingMax,document.ProvNum,
				document.PrintHeading,document.IsCropOld);
		}
		#endregion Records

		#region Move
		[TestMethod]
		public void Move_ASignedXray_KeepsItsNumberAndEverythingOnIt() {
			Document document=MakeXray();
			byte[] arrayBytes=File.ReadAllBytes(PathOf(document,_patientFrom));
			ImageTransfer.MoveResult moveResult=ImageTransfer.Move(new List<Document> { document },null,_patientFrom,_patientTo);
			Assert.AreEqual("",moveResult.Error);
			Assert.AreEqual("",moveResult.Warning);
			Document documentNow=Documents.GetByNum(document.DocNum);
			Assert.AreEqual(_patientTo.PatNum,documentNow.PatNum);
			Assert.AreEqual(Fields(document),Fields(documentNow));
			Assert.AreEqual(document.Signature,documentNow.Signature,"What was signed, the file and the note, is the same.");
			Assert.AreEqual(20,DocumentAdjusts.GetForDoc(document.DocNum).Sharpen);
			Assert.AreEqual(1,ImageDraws.RefreshForDoc(document.DocNum).Count);
			Assert.IsFalse(File.Exists(PathOf(document,_patientFrom)));
			CollectionAssert.AreEqual(arrayBytes,File.ReadAllBytes(PathOf(documentNow,_patientTo)));
			Assert.AreEqual(1,Directory.GetFiles(Folder(_patientTo)).Length,"No part file is left.");
			StringAssert.StartsWith(ImagingDb.GetLogs(EnumPermType.ImageDelete,_patientFrom.PatNum).Single().LogText,"Document moved to patient #"+_patientTo.PatNum+": ");
			StringAssert.StartsWith(ImagingDb.GetLogs(EnumPermType.ImageCreate,_patientTo.PatNum).Single().LogText,"Document moved from patient #"+_patientFrom.PatNum+": ");
			StringAssert.StartsWith(ImagingDb.GetLogs(EnumPermType.SignedImageEdit,_patientFrom.PatNum).Single().LogText,"Signed image edited (moved to another patient)");
		}

		[TestMethod]
		public void Move_AMount_WithItsImagesTheirPairAndTheDrawings() {
			Mount mount=MakeMount();
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			Document document1=MakeXray(listMountItems[0].MountItemNum);
			Document document2=MakeXray(listMountItems[1].MountItemNum,grey:120);
			Document documentOriginal=MakeXray(grey:200);//the 16-bit original of the first, in no mount
			DocumentPairs.Insert(new DocumentPair { DocNumOriginal=documentOriginal.DocNum,DocNumDisplay=document1.DocNum });
			InsertLine(document1.DocNum,mount.MountNum,EnumImageAnnotVendor.Pearl,new PointF(5,5),new PointF(9,9));
			ImageTransfer.MoveResult moveResult=ImageTransfer.Move(new List<Document> { document1,document2 },mount,_patientFrom,_patientTo);
			Assert.AreEqual("",moveResult.Error);
			Assert.AreEqual(3,moveResult.ListDocNums.Count);
			Assert.AreEqual(_patientTo.PatNum,Mounts.GetByNum(mount.MountNum).PatNum);
			foreach(Document document in new[] { document1,document2,documentOriginal }) {
				Document documentNow=Documents.GetByNum(document.DocNum);
				Assert.AreEqual(_patientTo.PatNum,documentNow.PatNum);
				Assert.AreEqual(document.MountItemNum,documentNow.MountItemNum);
				Assert.AreEqual(Fields(document),Fields(documentNow));
				Assert.IsTrue(File.Exists(PathOf(documentNow,_patientTo)));
			}
			Assert.IsFalse(DocumentPairs.GetLink(Documents.GetByNum(document1.DocNum))!.IsBroken);
			Assert.AreEqual(2,ImageDraws.RefreshForMount(mount.MountNum).Count,"The scale and the AI drawing.");
			Assert.AreEqual(0,Directory.GetFiles(Folder(_patientFrom)).Length);
			Assert.IsTrue(ImagingDb.GetLogs(EnumPermType.ImageDelete,_patientFrom.PatNum).Any(x => x.LogText.StartsWith("Mount moved to patient #"+_patientTo.PatNum)),
				"In the chart it left, not in the new one.");
			Assert.IsTrue(ImagingDb.GetLogs(EnumPermType.ImageCreate,_patientTo.PatNum).Any(x => x.LogText.StartsWith("Mount moved from patient #"+_patientFrom.PatNum)));
		}

		///<summary>The 16-bit original is moved by itself: its display image leaves the mount, which stays.</summary>
		[TestMethod]
		public void Move_ThePartnerInAMountThatStays_LeavesItAsASingleImage() {
			Mount mount=MakeMount();
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			Document documentDisplay=MakeXray(listMountItems[1].MountItemNum);
			Document documentOriginal=MakeXray(grey:200);
			DocumentPairs.Insert(new DocumentPair { DocNumOriginal=documentOriginal.DocNum,DocNumDisplay=documentDisplay.DocNum });
			//At 45,5 in the mount, 15 left of and 10 above the middle of the 40 x 30 slot at 40,0. The crop, 20 wide, shows twice as large: 7.5 and 5 in the
			//image as it is turned; with the crop's middle at 3,4 that is 4.5 left of and 9 above the image's own middle. Turned back by 90 degrees: 9 left of
			//and 4.5 below it; flipped back: 9 right. The middle of the 40 x 30 image is 20,15.
			InsertLine(documentDisplay.DocNum,mount.MountNum,EnumImageAnnotVendor.Pearl,new PointF(45,5),new PointF(50,9));
			Assert.AreEqual("",ImageTransfer.Move(new List<Document> { documentOriginal },null,_patientFrom,_patientTo).Error);
			Document documentNow=Documents.GetByNum(documentDisplay.DocNum);
			Assert.AreEqual(_patientTo.PatNum,documentNow.PatNum);
			Assert.AreEqual(0,documentNow.MountItemNum);
			Assert.AreEqual(_patientFrom.PatNum,Mounts.GetByNum(mount.MountNum).PatNum);
			ImageDraw imageDraw=ImageDraws.RefreshForDoc(documentDisplay.DocNum).Single(x => x.ImageAnnotVendor==EnumImageAnnotVendor.Pearl);
			Assert.AreEqual(0,imageDraw.MountNum);
			Assert.AreEqual(new PointF(29,19.5f),imageDraw.GetPoints()[0]);
		}

		[TestMethod]
		public void Move_WhatBelongsToThePatient_IsRefused_AndNothingChanges() {
			Document documentTask=MakeXray();
			DataCore.NonQ("INSERT INTO taskattachment (TaskNum,DocNum,TextValue,Description) VALUES(1,"+documentTask.DocNum+",'','')");
			AssertRefused(documentTask,"is attached to");
			Document documentLab=MakeXray();
			DataCore.NonQ("INSERT INTO ehrlab (PatNum) VALUES("+_patientFrom.PatNum+")");
			long ehrLabNum=long.Parse(DataCore.GetScalar("SELECT MAX(EhrLabNum) FROM ehrlab"));
			DataCore.NonQ("INSERT INTO ehrlabimage (EhrLabNum,DocNum) VALUES("+ehrLabNum+","+documentLab.DocNum+")");
			AssertRefused(documentLab,"is attached to a lab order");
			Document documentSheet=MakeXray();
			InsertSheetWithImage(documentSheet.DocNum.ToString());
			AssertRefused(documentSheet,"is shown on sheets");
			Document documentStatement=MakeXray();
			DataCore.NonQ("INSERT INTO statement (PatNum,DocNum,Note,NoteBold) VALUES("+_patientFrom.PatNum+","+documentStatement.DocNum+",'','')");
			AssertRefused(documentStatement,"is a statement");
			Document documentPlan=MakeXray();
			TreatPlans.Insert(new TreatPlan { PatNum=_patientFrom.PatNum,DocNum=documentPlan.DocNum,TPStatus=TreatPlanStatus.Saved,Heading="",Note="",Signature="" });
			AssertRefused(documentPlan,"is a signed treatment plan");
			Mount mount=MakeMount();
			InsertSheetWithImage("MountNum:"+mount.MountNum);
			StringAssert.Contains(ImageTransfer.Move(new List<Document>(),mount,_patientFrom,_patientTo).Error,"The mount is shown on sheets");
			Assert.AreEqual(_patientFrom.PatNum,Mounts.GetByNum(mount.MountNum).PatNum);
			Assert.AreEqual(0,Directory.GetFiles(Folder(_patientTo)).Length);
		}

		private void InsertSheetWithImage(string fieldValue) {
			Sheet sheet=new Sheet { PatNum=_patientFrom.PatNum,DateTimeSheet=new DateTime(2026,4,1),SheetType=SheetTypeEnum.PatientForm,Description="Form",
				FontName="Arial",FontSize=9,InternalNote="" };
			long sheetNum=Sheets.Insert(sheet);
			SheetFields.Insert(new SheetField { SheetNum=sheetNum,FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue=fieldValue,FontName="" });
		}

		private void AssertRefused(Document document,string text) {
			ImageTransfer.MoveResult moveResult=ImageTransfer.Move(new List<Document> { document },null,_patientFrom,_patientTo);
			StringAssert.Contains(moveResult.Error,text);
			Assert.AreEqual(_patientFrom.PatNum,Documents.GetByNum(document.DocNum).PatNum,text);
			Assert.IsTrue(File.Exists(PathOf(document,_patientFrom)),text);
		}

		///<summary>A file somebody has open, or one that is missing: nothing moves, not even the images that could.</summary>
		[TestMethod]
		public void Move_AFileInUseOrMissing_MovesNothing() {
			Mount mount=MakeMount();
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			Document document1=MakeXray(listMountItems[0].MountItemNum);
			Document document2=MakeXray(listMountItems[1].MountItemNum);
			using(new FileStream(PathOf(document2,_patientFrom),FileMode.Open,FileAccess.Read,FileShare.Read)) {
				Assert.AreNotEqual("",ImageTransfer.Move(new List<Document> { document1,document2 },mount,_patientFrom,_patientTo).Error);
			}
			AssertNothingMoved(mount,document1,document2);
			string pathAside=PathOf(document2,_patientFrom)+".aside";
			File.Move(PathOf(document2,_patientFrom),pathAside);
			StringAssert.Contains(ImageTransfer.Move(new List<Document> { document1,document2 },mount,_patientFrom,_patientTo).Error,"missing");
			File.Move(pathAside,PathOf(document2,_patientFrom));
			AssertNothingMoved(mount,document1,document2);
		}

		private void AssertNothingMoved(Mount mount,params Document[] arrayDocuments) {
			Assert.AreEqual(_patientFrom.PatNum,Mounts.GetByNum(mount.MountNum).PatNum);
			foreach(Document document in arrayDocuments) {
				Assert.AreEqual(_patientFrom.PatNum,Documents.GetByNum(document.DocNum).PatNum);
				Assert.IsTrue(File.Exists(PathOf(document,_patientFrom)));
			}
			Assert.AreEqual(0,Directory.GetFiles(Folder(_patientTo)).Length,"The copies already made are taken back.");
		}

		[TestMethod]
		public void Move_AnImageChangedOnAnotherComputer_IsRefused() {
			Document document=MakeXray();
			Document documentSeen=document.Copy();
			documentSeen.DateTStamp=documentSeen.DateTStamp.AddMinutes(-5);
			Assert.AreEqual(MountRegroup.TextChangedElsewhere,ImageTransfer.Move(new List<Document> { documentSeen },null,_patientFrom,_patientTo).Error);
			Assert.AreNotEqual("",ImageTransfer.Move(new List<Document> { document },null,_patientFrom,_patientFrom).Error,"The same patient.");
			//The rows themselves: one that is no longer as it was read stops all of them.
			Document document2=MakeXray();
			List<DocumentMove> listDocumentMoves=new[] { document,document2 }.Select(x => new DocumentMove { DocNum=x.DocNum,FileNameOld=x.FileName,FileNameNew="new"+x.DocNum+".png",
				DocCategoryNew=x.DocCategory }).ToList();
			listDocumentMoves[1].FileNameOld="other.png";
			Assert.IsFalse(Documents.MoveToPatient(listDocumentMoves,0,_patientFrom.PatNum,_patientTo.PatNum));
			Assert.AreEqual(_patientFrom.PatNum,Documents.GetByNum(document.DocNum).PatNum);
		}

		[TestMethod]
		public void Move_ImagesInTheDatabase_KeepTheirBytes() {
			ImagingDb.SetStorage(DataStorageType.InDatabase);
			Document document=MakeXray();
			Assert.AreNotEqual("",document.RawBase64);
			Assert.AreEqual("",ImageTransfer.Move(new List<Document> { document },null,_patientFrom,_patientTo).Error);
			Document documentNow=Documents.GetByNum(document.DocNum);
			Assert.AreEqual(_patientTo.PatNum,documentNow.PatNum);
			Assert.AreEqual(document.RawBase64,documentNow.RawBase64);
		}
		#endregion Move

		#region Paste
		[TestMethod]
		public void Paste_AnImage_CopiesEverythingButTheSignature() {
			Document document=MakeXray();
			Document documentCopy=Documents.GetByNum(ImageTransfer.CopyDocument(document,_patientFrom,_patientTo,document.DocCategory,null,doCopyDrawings:true).DocNum);
			Assert.AreNotEqual(document.DocNum,documentCopy.DocNum);
			Assert.AreEqual(_patientTo.PatNum,documentCopy.PatNum);
			Assert.AreEqual(Fields(document),Fields(documentCopy));
			Assert.AreEqual("",documentCopy.Signature);
			Assert.AreEqual(20,DocumentAdjusts.GetForDoc(documentCopy.DocNum).Sharpen);
			Assert.AreEqual("1,2;3,4",ImageDraws.RefreshForDoc(documentCopy.DocNum).Single().DrawingSegment);
			Assert.AreEqual(document.Signature,Documents.GetByNum(document.DocNum).Signature,"The original stays as it was.");
			Assert.IsTrue(File.Exists(PathOf(document,_patientFrom)));
			Document documentPlain=ImageTransfer.CopyDocument(document,_patientFrom,_patientTo,document.DocCategory,null,doCopyDrawings:false);
			Assert.AreEqual(0,ImageDraws.RefreshForDoc(documentPlain.DocNum).Count,"Copy without drawings.");
		}

		[TestMethod]
		public void Paste_IntoASlot_TakesTheSlotsTeethOnlyWhenItHasNone() {
			Mount mount=MakeMount();
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			Document document=MakeXray();
			InsertLine(document.DocNum,0,EnumImageAnnotVendor.Pearl,new PointF(5,5),new PointF(9,9));
			Document documentCopy=ImageTransfer.CopyDocument(document,_patientFrom,_patientFrom,document.DocCategory,listMountItems[0],doCopyDrawings:true);
			Assert.AreEqual(listMountItems[0].MountItemNum,Documents.GetByNum(documentCopy.DocNum).MountItemNum);
			Assert.AreEqual("14,15",Documents.GetByNum(documentCopy.DocNum).ToothNumbers);
			Assert.AreEqual(mount.MountNum,ImageDraws.RefreshForDoc(documentCopy.DocNum).Single(x => x.ImageAnnotVendor==EnumImageAnnotVendor.Pearl).MountNum,
				"An AI drawing goes into the mount's coordinates, as when an image is dropped into a mount.");
			Document documentOld=document.Copy();
			document.ToothNumbers="";
			Documents.Update(document,documentOld);
			documentCopy=ImageTransfer.CopyDocument(document,_patientFrom,_patientFrom,document.DocCategory,listMountItems[1],doCopyDrawings:true);
			Assert.AreEqual("3",Documents.GetByNum(documentCopy.DocNum).ToothNumbers);
		}

		[TestMethod]
		public void Paste_AMount_WithItsImagesScaleAndDrawings_OrNothing() {
			Mount mount=MakeMount();
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			Document document1=MakeXray(listMountItems[0].MountItemNum);
			Document document2=MakeXray(listMountItems[1].MountItemNum);
			InsertLine(0,mount.MountNum,EnumImageAnnotVendor.OpenDental,new PointF(7,7),new PointF(8,8));
			InsertLine(document2.DocNum,mount.MountNum,EnumImageAnnotVendor.Pearl,new PointF(45,5),new PointF(50,9));
			MountItemGuides.Upsert(new MountItemGuide { MountItemNum=listMountItems[1].MountItemNum,GuideLabel="Upper occlusal",IsMirror=true });
			Mount mountCopy=ImageTransfer.CopyMount(mount,_patientTo,mount.DocCategory,doCopyDrawings:true);
			Document[] arrayCopies=Documents.GetDocumentsForMountItems(MountItems.GetItemsForMount(mountCopy.MountNum));
			Assert.AreEqual(Fields(document1),Fields(arrayCopies[0]));
			Assert.AreEqual(Fields(document2),Fields(arrayCopies[1]));
			Assert.AreEqual("Upper occlusal",MountItemGuides.GetForMountItem(arrayCopies[1].MountItemNum).GuideLabel);
			List<ImageDraw> listImageDraws=ImageDraws.RefreshForMount(mountCopy.MountNum);
			Assert.AreEqual(3,listImageDraws.Count,"The scale, the line on the mount and the AI drawing.");
			Assert.AreEqual(arrayCopies[1].DocNum,listImageDraws.Single(x => x.ImageAnnotVendor==EnumImageAnnotVendor.Pearl).DocNum);
			Assert.AreEqual(3,ImageDraws.RefreshForMount(mount.MountNum).Count,"The original's stay.");
			//A file is missing: no half mount.
			File.Delete(PathOf(document2,_patientFrom));
			int countMounts=Mounts.GetPatientData(_patientTo.PatNum).Count;
			int countDocuments=Documents.GetAllWithPat(_patientTo.PatNum).Length;
			Assert.Throws<FileNotFoundException>(() => ImageTransfer.CopyMount(mount,_patientTo,mount.DocCategory,doCopyDrawings:true));
			Assert.AreEqual(countMounts,Mounts.GetPatientData(_patientTo.PatNum).Count);
			Assert.AreEqual(countDocuments,Documents.GetAllWithPat(_patientTo.PatNum).Length);
		}

		///<summary>BUGS-IMAGES 33: with images in the database the paste looked for a file and failed.</summary>
		[TestMethod]
		public void Paste_ImagesInTheDatabase() {
			ImagingDb.SetStorage(DataStorageType.InDatabase);
			Document document=MakeXray();
			Document documentCopy=ImageTransfer.CopyDocument(document,_patientFrom,_patientTo,document.DocCategory,null,doCopyDrawings:true);
			Assert.AreEqual(document.RawBase64,Documents.GetByNum(documentCopy.DocNum).RawBase64);
		}
		#endregion Paste
	}
}

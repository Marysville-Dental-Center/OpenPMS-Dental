// The AI findings of an image go where the image goes (docs/port-notes/BUGS-IMAGES.md, "Findings of a moved image"): into a mount, from place to
// place and out again, turned, flipped and cropped, on a scratch database. Where they must be is told by the mount's own drawing (FindingPicture),
// not by a formula. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;

namespace ImagingTests {
	[TestClass]
	public class MountFindingsDbTests {
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			ImagingDb.SetStorage(DataStorageType.InDatabase);
			_patient=ImagingDb.CreatePatient("findings");
			ImagingDb.LogInWith(EnumPermType.ImageEdit,EnumPermType.ImageCreate,EnumPermType.SignedImageEdit);
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=new Userod();
		}

		///<summary>A mount with two slots of different sizes and shapes.</summary>
		private (Mount mount,List<MountItem> listSlots) MakeMount() {
			Mount mount=new Mount { PatNum=_patient.PatNum,DocCategory=ImagingDb.GetImageCategory(),DateCreated=DateTime.Now,Description="Two",Note="",Width=320,Height=200,
				ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=1,Xpos=10,Ypos=20,Width=160,Height=160,ToothNumbers="",TextShowing="" });
			MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=2,Xpos=200,Ypos=30,Width=100,Height=130,ToothNumbers="",TextShowing="" });
			return (Mounts.GetByNum(mount.MountNum),MountItems.GetItemsForMount(mount.MountNum));
		}

		private Document MakeImage(int degrees=0,bool isFlipped=false,bool isCropped=false) {
			Document document=ImagingDb.CreateDocument(_patient,"",DateTime.Now);
			Document documentOld=document.Copy();
			document.FileName="finding.png";
			document.RawBase64=Convert.ToBase64String(FindingPicture.CreatePng());
			document.DegreesRotated=degrees;
			document.IsFlipped=isFlipped;
			if(isCropped) {
				document.CropX=4;
				document.CropY=-2;
				document.CropW=80;
				document.CropH=80;
			}
			Documents.Update(document,documentOld);
			return Documents.GetByNum(document.DocNum);
		}

		private static void Drop(Document document,Mount mount,MountItem? mountItem,Document? documentInSlot=null) {
			Assert.AreEqual("",MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=document,MountNum=mount.MountNum,MountItemNumSlot=mountItem?.MountItemNum??0,
				DocumentInSlotSeen=documentInSlot,FuncSizeBitmap=x => FindingPicture.SizeImage }).Error);
		}

		///<summary>A small 16-bit DICOM file, explicit little endian, all grey.</summary>
		private static byte[] MakeDicom(int width,int height) {
			using MemoryStream memoryStream=new MemoryStream();
			using BinaryWriter binaryWriter=new BinaryWriter(memoryStream);
			void Write(ushort group,ushort element,string vr,byte[] arrayValue) {
				binaryWriter.Write(group);
				binaryWriter.Write(element);
				binaryWriter.Write(Encoding.ASCII.GetBytes(vr));
				if(vr=="OW") {
					binaryWriter.Write((ushort)0);
					binaryWriter.Write(arrayValue.Length);
				}
				else {
					binaryWriter.Write((ushort)arrayValue.Length);
				}
				binaryWriter.Write(arrayValue);
			}
			byte[] arraySyntax=Encoding.ASCII.GetBytes("1.2.840.10008.1.2.1\0");
			binaryWriter.Write(new byte[128]);
			binaryWriter.Write(Encoding.ASCII.GetBytes("DICM"));
			Write(0x0002,0x0000,"UL",BitConverter.GetBytes(8+arraySyntax.Length));
			Write(0x0002,0x0010,"UI",arraySyntax);
			Write(0x0028,0x0002,"US",BitConverter.GetBytes((ushort)1));
			Write(0x0028,0x0004,"CS",Encoding.ASCII.GetBytes("MONOCHROME2 "));
			Write(0x0028,0x0010,"US",BitConverter.GetBytes((ushort)height));
			Write(0x0028,0x0011,"US",BitConverter.GetBytes((ushort)width));
			Write(0x0028,0x0100,"US",BitConverter.GetBytes((ushort)16));
			Write(0x0028,0x0101,"US",BitConverter.GetBytes((ushort)16));
			Write(0x0028,0x0102,"US",BitConverter.GetBytes((ushort)15));
			Write(0x0028,0x0103,"US",BitConverter.GetBytes((ushort)0));
			Write(0x7FE0,0x0010,"OW",Enumerable.Repeat((byte)0x40,width*height*2).ToArray());
			return memoryStream.ToArray();
		}

		private static ImageDraw GetFinding(long docNum) {
			return ImageDraws.RefreshForDoc(docNum).Single(x => x.ImageAnnotVendor==EnumImageAnnotVendor.Pearl);
		}

		private static void AssertBackOnTheImage(long docNum,string message) {
			ImageDraw imageDraw=GetFinding(docNum);
			Assert.AreEqual(0,imageDraw.MountNum,message);
			FindingPicture.AssertNear(FindingPicture.PointRed,imageDraw.GetPoints()[0],0.5f,message+", back out, red mark");
			FindingPicture.AssertNear(FindingPicture.PointBlue,imageDraw.GetPoints()[1],0.5f,message+", back out, blue mark");
		}

		///<summary>Dropped on a slot, unmounted, remounted into a slot of another shape, saved as a single image: at each step the finding is on the
		///same spot of the image, and at the end it is where it started.</summary>
		[TestMethod]
		public void InAndOut_TurnedFlippedCropped_TheFindingStaysOnItsSpot() {
			List<string> listFailures=new List<string>();
			foreach(int degrees in new[] { 0,90,180,270 }) {
				foreach(bool isFlipped in new[] { false,true }) {
					foreach(bool isCropped in new[] { false,true }) {
						string message=degrees+" degrees"+(isFlipped ? ", flipped" : "")+(isCropped ? ", cropped" : "");
						(Mount mount,List<MountItem> listSlots)=MakeMount();
						Document document=MakeImage(degrees,isFlipped,isCropped);
						FindingPicture.InsertFinding(document.DocNum,0);
						Drop(document,mount,listSlots[0]);
						try {
							FindingPicture.AssertFindingOnImage(document.DocNum,message+", in slot 1");
							document=Documents.GetByNum(document.DocNum);
							Assert.IsTrue(MountRegroup.Unmount(mount,listSlots[0],document,suppressMessage:true));
							document=Documents.GetByNum(document.DocNum);
							Assert.IsTrue(MountRegroup.Remount(mount,MountItems.GetOne(document.MountItemNum),document,FindingPicture.SizeImage,listSlots[1],null,
								suppressMessage:true));
							FindingPicture.AssertFindingOnImage(document.DocNum,message+", remounted in slot 2");
							Assert.AreEqual("",MountRegroup.ApplySingle(Documents.GetByNum(document.DocNum),"slot 2",x => FindingPicture.SizeImage));
							AssertBackOnTheImage(document.DocNum,message);
						}
						catch(AssertFailedException ex) {
							listFailures.Add(ex.Message);
						}
					}
				}
			}
			Assert.AreEqual(0,listFailures.Count,string.Join("\r\n",listFailures));
		}

		[TestMethod]
		public void Group_TurnedImage_InTheGrid_AndSplitAgain() {
			Document document=MakeImage(90);
			FindingPicture.InsertFinding(document.DocNum,0);
			MountRegroup.GroupResult groupResult=MountRegroup.ApplyGroup(new MountRegroup.GroupRequest { PatNum=_patient.PatNum,GridColumns=1,DocCategory=document.DocCategory,
				DateCreated=DateTime.Now,ListDocumentsBySlot=new List<Document?> { document },FuncSizeBitmap=x => FindingPicture.SizeImage });
			Assert.AreEqual("",groupResult.Error);
			Mount mount=Mounts.GetByNum(groupResult.MountNum);
			Assert.AreEqual(new Size(80,120),new Size(mount.Width,mount.Height),"The grid's slot has the image's shape as it shows, turned.");
			FindingPicture.AssertFindingOnImage(document.DocNum,"In the grid");
			document=Documents.GetByNum(document.DocNum);
			MountRegroup.ApplySplit(mount,new List<Document> { document },x => "slot",x => FindingPicture.SizeImage);
			AssertBackOnTheImage(document.DocNum,"Split");
		}

		///<summary>A label the crop cuts off can lie left of or above the mount; it still comes back to its spot.</summary>
		[TestMethod]
		public void ALabelOutsideTheMount_ComesBack() {
			(Mount mount,List<MountItem> listSlots)=MakeMount();
			Document document=MakeImage();
			Document documentOld=document.Copy();
			document.CropX=40;
			document.CropW=20;
			document.CropH=20;
			Documents.Update(document,documentOld);
			ImageDraw imageDraw=new ImageDraw { DocNum=document.DocNum,DrawType=ImageDrawType.Text,ImageAnnotVendor=EnumImageAnnotVendor.Pearl,ColorDraw=Color.Lime };
			imageDraw.SetLocAndText(new Point(10,12),"3.27mm");
			ImageDraws.Insert(imageDraw);
			Drop(Documents.GetByNum(document.DocNum),mount,listSlots[0]);
			Assert.AreEqual("",MountRegroup.ApplySingle(Documents.GetByNum(document.DocNum),"slot 1",x => FindingPicture.SizeImage));
			FindingPicture.AssertNear(new PointF(10,12),GetFinding(document.DocNum).GetTextPoint(),1,"The label");
			Assert.AreEqual("3.27mm",GetFinding(document.DocNum).GetTextString());
		}

		///<summary>An image whose size cannot be read: it moves as before, its finding is never put on a guessed place.</summary>
		[TestMethod]
		public void SizeUnknown_TheFindingIsKeptAndNotShownOverAWrongPlace() {
			(Mount mount,List<MountItem> listSlots)=MakeMount();
			Document document=MakeImage(90);
			FindingPicture.InsertFinding(document.DocNum,0);
			string points=GetFinding(document.DocNum).DrawingSegment;
			Assert.AreEqual("",MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=document,MountNum=mount.MountNum,MountItemNumSlot=listSlots[0].MountItemNum,
				FuncSizeBitmap=x => Size.Empty }).Error);
			Assert.AreEqual(points+"|0",GetFinding(document.DocNum).DrawingSegment+"|"+GetFinding(document.DocNum).MountNum,"Not shown in the mount, right when the image comes out.");
			ImageDraws.DeleteByDocNum(document.DocNum);
			FindingPicture.InsertFinding(document.DocNum,mount.MountNum,new PointF(90,100),new PointF(95,110));
			Assert.AreEqual("",MountRegroup.ApplySingle(Documents.GetByNum(document.DocNum),"slot 1",x => Size.Empty));
			Assert.AreEqual(0,Documents.GetByNum(document.DocNum).MountItemNum,"The image is out.");
			ImageDraw imageDraw=GetFinding(document.DocNum);
			Assert.AreEqual("90,100;95,110",imageDraw.DrawingSegment,"Not moved by a guess.");
			Assert.AreNotEqual(0,imageDraw.MountNum,"Not among the image's own drawings.");
			Assert.AreNotEqual(mount.MountNum,imageDraw.MountNum,"Not left over the empty slot.");
			using Bitmap bitmap=FindingPicture.CreateBitmap();
			using Bitmap bitmapDrawn=ImageHelper.GetBitmapOfDocument(Documents.GetByNum(document.DocNum),bitmap,ImageDraws.RefreshForDoc(document.DocNum));
			Assert.IsFalse(HasLime(bitmapDrawn),"Not drawn on the single image.");
		}

		private static bool HasLime(Bitmap bitmap) {
			return Enumerable.Range(0,bitmap.Width).Any(x => Enumerable.Range(0,bitmap.Height).Any(y => bitmap.GetPixel(x,y).G>150 && bitmap.GetPixel(x,y).R<100));
		}

		///<summary>The Layout window moves and resizes slots: the findings of the image in the slot follow, those of others stay.</summary>
		[TestMethod]
		public void ASlotMovedAndResized_TheFindingGoesAlong() {
			(Mount mount,List<MountItem> listSlots)=MakeMount();
			Document document=MakeImage(270);
			FindingPicture.InsertFinding(document.DocNum,0);
			Drop(document,mount,listSlots[0]);
			Document documentOther=MakeImage();
			FindingPicture.InsertFinding(documentOther.DocNum,0);
			Drop(documentOther,mount,listSlots[1]);
			MountItem mountItem=listSlots[0].Copy();
			mountItem.Xpos-=7;
			mountItem.Ypos+=15;
			MountRegroup.UpdateMountItem(mountItem);
			FindingPicture.AssertFindingOnImage(document.DocNum,"Moved");
			mountItem.Width=90;
			mountItem.Height=120;
			MountRegroup.UpdateMountItem(mountItem);
			Assert.AreEqual(90,MountItems.GetOne(mountItem.MountItemNum).Width);
			FindingPicture.AssertFindingOnImage(document.DocNum,"Resized");
			FindingPicture.AssertFindingOnImage(documentOther.DocNum,"The other one");
		}

		///<summary>The size is the image's own, DICOM too (it was 1 x 1 for every DICOM file), and Empty, not a made-up one, when it cannot be read.</summary>
		[TestMethod]
		public void ImageSize_Dicom_AndUnreadable() {
			Document document=MakeImage(90);
			Assert.AreEqual(FindingPicture.SizeImage,ImageStore.GetImageSize(document),"Not turned.");
			Document documentOld=document.Copy();
			document.FileName="finding.dcm";
			document.RawBase64=Convert.ToBase64String(MakeDicom(6,4));
			Documents.Update(document,documentOld);
			Assert.AreEqual(new Size(6,4),ImageStore.GetImageSize(document));
			documentOld=document.Copy();
			document.RawBase64=Convert.ToBase64String(new byte[] { 1,2,3 });
			Documents.Update(document,documentOld);
			Assert.AreEqual(Size.Empty,ImageStore.GetImageSize(document));
			document.FileName="finding.png";
			Assert.AreEqual(Size.Empty,ImageStore.GetImageSize(document));
		}

		///<summary>A pair: the finding sits on the working image, which is in the slot. The 16-bit original has no slot and no finding, and nothing
		///changes on it.</summary>
		[TestMethod]
		public void APair_TheWorkingImagesFindingMoves_TheOriginalStays() {
			(Mount mount,List<MountItem> listSlots)=MakeMount();
			Document documentOriginal=MakeImage();
			ImageDraw imageDrawOriginal=new ImageDraw { DocNum=documentOriginal.DocNum,DrawType=ImageDrawType.Line,ColorDraw=Color.Blue,DrawText="",DrawingSegment="5,5;6,6" };
			ImageDraws.Insert(imageDrawOriginal);
			Document document=MakeImage(90);
			DocumentPairs.Insert(new DocumentPair { DocNumOriginal=documentOriginal.DocNum,DocNumDisplay=document.DocNum,DateTCreated=DateTime.Now });
			FindingPicture.InsertFinding(document.DocNum,0);
			Drop(document,mount,listSlots[0]);
			FindingPicture.AssertFindingOnImage(document.DocNum,"The working image");
			document=Documents.GetByNum(document.DocNum);
			Drop(MakeImage(),mount,listSlots[0],document);
			Assert.AreEqual("",MountRegroup.ApplySingle(Documents.GetByNum(document.DocNum),"unmounted",x => FindingPicture.SizeImage));
			AssertBackOnTheImage(document.DocNum,"The working image");
			Assert.AreEqual("5,5;6,6|0",string.Join(" ",ImageDraws.RefreshForDoc(documentOriginal.DocNum).Select(x => x.DrawingSegment+"|"+x.MountNum)));
			Assert.AreEqual(0,Documents.GetByNum(documentOriginal.DocNum).MountItemNum);
		}

		///<summary>Pasted into a slot, and out of one, on a copy of its own.</summary>
		[TestMethod]
		public void Pasted_TheFindingIsOnTheCopy() {
			(Mount mount,List<MountItem> listSlots)=MakeMount();
			Document document=MakeImage(90,isFlipped:true,isCropped:true);
			FindingPicture.InsertFinding(document.DocNum,0);
			Document documentInSlot=ImageTransfer.CopyDocument(document,_patient,_patient,document.DocCategory,listSlots[0],doCopyDrawings:true);
			FindingPicture.AssertFindingOnImage(documentInSlot.DocNum,"Pasted into a slot");
			Document documentSlot2=ImageTransfer.CopyDocument(Documents.GetByNum(documentInSlot.DocNum),_patient,_patient,document.DocCategory,listSlots[1],doCopyDrawings:true);
			FindingPicture.AssertFindingOnImage(documentSlot2.DocNum,"From slot to slot");
			Document documentSingle=ImageTransfer.CopyDocument(Documents.GetByNum(documentSlot2.DocNum),_patient,_patient,document.DocCategory,null,doCopyDrawings:true);
			AssertBackOnTheImage(documentSingle.DocNum,"Pasted as a single image");
		}

		///<summary>On the way out the findings are written before the image, so a stop between them leaves nothing at a wrong place.</summary>
		[TestMethod]
		public void AStopOnTheWayOut_LeavesNoFindingAtAWrongPlace() {
			(Mount mount,List<MountItem> listSlots)=MakeMount();
			Document document=MakeImage();
			FindingPicture.InsertFinding(document.DocNum,0);
			Drop(document,mount,listSlots[0]);
			document=Documents.GetByNum(document.DocNum);
			DataCore.NonQ("CREATE TRIGGER findings_stop BEFORE UPDATE ON imagedraw FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='synthetic stop'");
			try {
				bool isStopped=false;
				try {
					MountRegroup.ApplySingle(document,"slot 1",x => FindingPicture.SizeImage);
				}
				catch(Exception) {
					isStopped=true;
				}
				Assert.IsTrue(isStopped);
			}
			finally {
				DataCore.NonQ("DROP TRIGGER findings_stop");
			}
			Assert.AreEqual(listSlots[0].MountItemNum,Documents.GetByNum(document.DocNum).MountItemNum,"The image is still in its slot, its finding on it.");
			FindingPicture.AssertFindingOnImage(document.DocNum,"After the stop");
		}

		///<summary>The mount's picture, as sheets and claims take it: an unmounted image's findings are not over the image that is in the slot now, and
		///what an image's crop hides is not over its neighbour.</summary>
		[TestMethod]
		public void MountPicture_NoFindingsOfUnmountedImages_NoneOverANeighbour() {
			(Mount mount,List<MountItem> listSlots)=MakeMount();
			Document documentOld=MakeImage();
			FindingPicture.InsertFinding(documentOld.DocNum,0);
			Drop(documentOld,mount,listSlots[0]);
			using(Bitmap bitmap=Draw(mount)) {
				Assert.IsTrue(HasLime(bitmap),"In its slot it shows.");
			}
			documentOld=Documents.GetByNum(documentOld.DocNum);
			Assert.IsTrue(MountRegroup.Unmount(mount,listSlots[0],documentOld,suppressMessage:true));
			Drop(MakeImage(),mount,listSlots[0]);
			using(Bitmap bitmap=Draw(mount)) {
				Assert.IsFalse(HasLime(bitmap),"The unmounted image's finding is not drawn over the new X-ray.");
			}
			(mount,listSlots)=MakeMount();
			Document document=MakeImage();
			Drop(document,mount,listSlots[0]);
			FindingPicture.InsertFinding(document.DocNum,mount.MountNum,new PointF(210,50),new PointF(280,120));//all of it over slot 2
			using(Bitmap bitmap=Draw(mount)) {
				Assert.IsFalse(HasLime(bitmap),"Nothing over the neighbour.");
			}
		}

		private static Bitmap Draw(Mount mount) {
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			List<Document> listDocuments=Documents.GetDocumentsForMountItems(listMountItems).ToList();
			using Bitmap bitmapImage=FindingPicture.CreateBitmap();
			return MountHelper.GetBitmapOfMount(mount,new Patient(),listMountItems,listDocuments.Select(x => x==null ? null : bitmapImage).ToList(),listDocuments,
				ImageDraws.RefreshForMount(mount.MountNum));
		}
	}
}

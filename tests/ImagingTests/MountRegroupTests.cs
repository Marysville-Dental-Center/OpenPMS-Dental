// FB-2b-2, the pure plans of MountRegroup (docs/specs/fb2-blockouts-and-mounts.md, section 5): which images can be grouped, the slot labels
// and descriptions, the simple grid, the order by teeth and by date, the drawings' round trip between an image and its slot, and Save as
// Single Image's plan. No database, no window. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;

namespace ImagingTests {
	[TestClass]
	public class MountRegroupTests {
		private static Document Doc(long docNum,string fileName,ImageType imageType=ImageType.Radiograph,string teeth="",int day=1) {
			return new Document { DocNum=docNum,FileName=fileName,ImgType=imageType,ToothNumbers=teeth,Description="",Note="",
				DateCreated=new DateTime(2026,11,day,9,0,0),DocCategory=7 };
		}

		[TestMethod]
		public void GroupRefusal_ImagesAndDicomOnly_NotInAMount() {
			Assert.AreEqual("",MountRegroup.GetGroupRefusal(Doc(1,"a.jpg")));
			Assert.AreEqual("",MountRegroup.GetGroupRefusal(Doc(1,"a.TIF",ImageType.Photo)));
			Assert.AreEqual("",MountRegroup.GetGroupRefusal(Doc(1,"a.dcm")));
			Assert.AreEqual("",MountRegroup.GetGroupRefusal(Doc(1,"scan.png",ImageType.Document)));
			StringAssert.Contains(MountRegroup.GetGroupRefusal(Doc(1,"a.pdf",ImageType.Document)),"PDF");
			StringAssert.Contains(MountRegroup.GetGroupRefusal(Doc(1,"a.mp4",ImageType.Photo)),"not an image file");
			StringAssert.Contains(MountRegroup.GetGroupRefusal(Doc(1,"a.docx",ImageType.File)),"not an image");
			Document documentMounted=Doc(1,"a.jpg");
			documentMounted.MountItemNum=5;
			StringAssert.Contains(MountRegroup.GetGroupRefusal(documentMounted),"already in a mount");
		}

		[TestMethod]
		public void SlotLabel_GuideThenTeethThenNumber() {
			Assert.AreEqual("Smile",MountRegroup.GetSlotLabel(" Smile ","8-9",2));
			Assert.AreEqual("#3-5",MountRegroup.GetSlotLabel("","3-5",2));
			Assert.AreEqual("slot 2",MountRegroup.GetSlotLabel(null,"",2));
			Assert.AreEqual("unmounted",MountRegroup.GetSlotLabel(null,null,-1));
			Assert.AreEqual("FMX, #3-5",MountRegroup.GetSingleDescription("FMX","#3-5"));
			Assert.AreEqual("slot 2",MountRegroup.GetSingleDescription("","slot 2"));
		}

		[TestMethod]
		public void Grid_SmallestSquare_SlotsOfTheLargestImage_Capped() {
			CollectionAssert.AreEqual(new[] { 1,2,2,2,3,3,3,3,3,4 },Enumerable.Range(1,10).Select(MountRegroup.GetGridColumnsDefault).ToArray());
			List<Size> listSizes=new List<Size> { new Size(400,300),new Size(300,500),new Size(200,200),new Size(100,100),new Size(10,10),new Size(1,1) };
			List<MountItem> listItems=MountRegroup.PlanGridItems(listSizes,3,out Size sizeMount);
			Assert.AreEqual(6,listItems.Count);
			Assert.AreEqual(new Size(1200,1000),sizeMount,"3 x 2 slots of 400 x 500.");
			CollectionAssert.AreEqual(new[] { 1,2,3,4,5,6 },listItems.Select(x => x.ItemOrder).ToArray());
			CollectionAssert.AreEqual(new[] { 0,400,800,0,400,800 },listItems.Select(x => x.Xpos).ToArray());
			CollectionAssert.AreEqual(new[] { 0,0,0,500,500,500 },listItems.Select(x => x.Ypos).ToArray());
			listItems=MountRegroup.PlanGridItems(new List<Size> { new Size(4000,3000),new Size(1000,1000) },2,out sizeMount);
			Assert.AreEqual(2000,listItems[0].Width,"The longest side at most 2000.");
			Assert.AreEqual(1500,listItems[0].Height);
			Assert.AreEqual(new Size(4000,1500),sizeMount);
			Assert.AreEqual(new Size(300,400),MountRegroup.GetRotatedSize(new Size(400,300),90));
			Assert.AreEqual(new Size(300,400),MountRegroup.GetRotatedSize(new Size(400,300),-90));
			Assert.AreEqual(new Size(400,300),MountRegroup.GetRotatedSize(new Size(400,300),180));
		}

		[TestMethod]
		public void Teeth_ListsAndRanges() {
			CollectionAssert.AreEqual(new[] { "2","3","30","31" },MountRegroup.GetTeeth("2,3,30,31"));
			CollectionAssert.AreEqual(new[] { "3","4","5","8" },MountRegroup.GetTeeth("3-5, 8,4"));
			Assert.AreEqual(0,MountRegroup.GetTeeth(null).Count);
			CollectionAssert.AreEqual(new[] { "A","B" },MountRegroup.GetTeeth("A,B"));
		}

		[TestMethod]
		public void Order_ByTeeth_FillsAnFmx_TheRestByDate_OverflowLast() {
			List<MountItem> listSlots=new List<MountItem> {
				new MountItem { ItemOrder=1,ToothNumbers="2,3,30,31" },new MountItem { ItemOrder=2,ToothNumbers="4,5,28,29" },
				new MountItem { ItemOrder=3,ToothNumbers="14,15,18,19" },new MountItem { ItemOrder=0,TextShowing="Label" },
			};
			List<Document> listDocuments=new List<Document> {
				Doc(10,"a.jpg",teeth:"14,15",day:3),Doc(11,"b.jpg",day:5),Doc(12,"c.jpg",teeth:"2",day:4),Doc(13,"d.jpg",day:1),
			};
			int[] arrayIdx=MountRegroup.PlanOrder(listDocuments,listSlots,isByTeeth:true,out List<int> listIdxOverflow);
			CollectionAssert.AreEqual(new[] { 2,3,0 },arrayIdx,"Teeth 2 to slot 1, teeth 14 to slot 3, the earliest of the rest to slot 2.");
			CollectionAssert.AreEqual(new[] { 1 },listIdxOverflow);
			arrayIdx=MountRegroup.PlanOrder(listDocuments,listSlots,isByTeeth:false,out listIdxOverflow);
			CollectionAssert.AreEqual(new[] { 3,0,2 },arrayIdx,"By date taken.");
			CollectionAssert.AreEqual(new[] { 1 },listIdxOverflow);
		}

		[TestMethod]
		public void CategoryAndDate_OfTheNewMount() {
			List<Document> listDocuments=new List<Document> { Doc(1,"a.jpg",day:3),Doc(2,"b.jpg",day:2) };
			Assert.AreEqual(7,MountRegroup.GetGroupCategory(listDocuments,9,11),"The images' shared category.");
			listDocuments[1].DocCategory=8;
			Assert.AreEqual(9,MountRegroup.GetGroupCategory(listDocuments,9,11),"The layout's default.");
			Assert.AreEqual(11,MountRegroup.GetGroupCategory(listDocuments,0,11),"The first image category.");
			Assert.AreEqual(new DateTime(2026,11,2,9,0,0),MountRegroup.GetGroupDate(listDocuments));
		}

		private static PointF ToMount(PointF pointF,Document document,MountItem mountItem,Size size) {
			Assert.IsTrue(MountRegroup.TryGetPlaceChange(document,null,document,mountItem,() => size,out Func<PointF,PointF> funcPoint));
			return funcPoint(pointF);
		}

		[TestMethod]
		public void Drawings_RoundTrip_ImageToSlotAndBack_WithinOnePixel() {
			MountItem mountItem=new MountItem { Xpos=300,Ypos=40,Width=200,Height=300 };
			Size sizeBitmap=new Size(800,600);//wider than the slot: scaled to its width, centred vertically
			Document document=new Document();
			PointF pointFMount=ToMount(new PointF(400,300),document,mountItem,sizeBitmap);
			Assert.AreEqual(400,pointFMount.X,0.01,"The centre of the image is the centre of the slot.");
			Assert.AreEqual(190,pointFMount.Y,0.01);
			ImageDraw imageDraw=new ImageDraw { DrawType=ImageDrawType.Polygon,DocNum=5,MountNum=0,ImageAnnotVendor=EnumImageAnnotVendor.Pearl };
			imageDraw.SetDrawingSegment(new List<PointF> { new PointF(10,20),new PointF(790,580),new PointF(400,5) });
			ImageDraw imageDrawText=new ImageDraw { DrawType=ImageDrawType.Text,DocNum=5,MountNum=0,ImageAnnotVendor=EnumImageAnnotVendor.Pearl };
			imageDrawText.SetLocAndText(new Point(120,240),"#3");
			List<PointF> listBefore=imageDraw.GetPoints();
			Assert.IsTrue(MountRegroup.TryGetPlaceChange(document,null,document,mountItem,() => sizeBitmap,out Func<PointF,PointF> funcIn));
			Assert.IsTrue(MountRegroup.TryGetPlaceChange(document,mountItem,document,null,() => sizeBitmap,out Func<PointF,PointF> funcOut));
			MountRegroup.TranslateDrawing(imageDraw,funcIn);
			MountRegroup.TranslateDrawing(imageDrawText,funcIn);
			Assert.IsTrue(imageDraw.GetPoints().All(x => x.X>=300 && x.X<=500 && x.Y>=40 && x.Y<=340),"Inside the slot.");
			MountRegroup.TranslateDrawing(imageDraw,funcOut);
			MountRegroup.TranslateDrawing(imageDrawText,funcOut);
			List<PointF> listAfter=imageDraw.GetPoints();
			for(int i=0;i<listBefore.Count;i++) {
				Assert.AreEqual(listBefore[i].X,listAfter[i].X,0.5,"Within the 0.1 stored precision, scaled by 4.");
				Assert.AreEqual(listBefore[i].Y,listAfter[i].Y,0.5);
			}
			Assert.AreEqual(120,imageDrawText.GetTextPoint().X,4);
			Assert.AreEqual(240,imageDrawText.GetTextPoint().Y,4);
			Assert.AreEqual("#3",imageDrawText.GetTextString());
		}

		///<summary>api-images-forms.md, bug 85: what follows a second semicolon was lost when the text was opened and saved, or dragged.</summary>
		[TestMethod]
		public void ADrawnText_KeepsItsSemicolons_AlsoWhenItIsMoved() {
			ImageDraw imageDraw=new ImageDraw { DrawType=ImageDrawType.Text };
			imageDraw.SetLocAndText(new Point(12,24),"Watch; see note; #3");
			Assert.AreEqual("Watch; see note; #3",imageDraw.GetTextString());
			Assert.AreEqual(new Point(12,24),imageDraw.GetTextPoint());
			imageDraw.SetLoc(new Point(30,40));
			Assert.AreEqual("30,40;Watch; see note; #3",imageDraw.DrawText);
			imageDraw.DrawText="";
			Assert.AreEqual("",imageDraw.GetTextString());
		}

		///<summary>The function against the drawing itself, not against another formula: two marks of a picture that is not square, drawn by the program in a
		///mount at every quarter turn and between them, flipped, cropped (with a crop of another shape than the slot, and with the numbers of a
		///version before 21.4), and the same two points through the function, in, out, and from place to place.</summary>
		[TestMethod]
		public void PlaceChange_IsWhereTheProgramDrawsTheImage() {
			Mount mount=new Mount { Width=460,Height=320,ColorBack=Color.Black,ColorTextBack=Color.Black };
			List<MountItem> listMountItems=new List<MountItem> {
				new MountItem { MountItemNum=1,ItemOrder=1,Xpos=20,Ypos=30,Width=200,Height=260,TextShowing="" },
				new MountItem { MountItemNum=2,ItemOrder=2,Xpos=240,Ypos=50,Width=210,Height=150,TextShowing="" },
			};
			List<Document> listDocuments=new List<Document>();
			foreach(float degrees in new float[] { 0,90,180,270,30,358 }) {
				foreach(bool isFlipped in new[] { false,true }) {
					listDocuments.Add(new Document { DocNum=5,DegreesRotated=degrees,IsFlipped=isFlipped });
					listDocuments.Add(new Document { DocNum=5,DegreesRotated=degrees,IsFlipped=isFlipped,CropX=4,CropY=-2,CropW=90,CropH=88 });
				}
			}
			List<(Document document,MountItem mountItem,PointF red,PointF blue)> listPlaces=new List<(Document,MountItem,PointF,PointF)>();
			foreach(Document document in listDocuments) {
				for(int i=0;i<2;i++) {
					if(i==1 && document.CropW>0) {
						continue;//its marks are not all within that slot
					}
					(PointF red,PointF blue)=FindingPicture.FindMarks(mount,listMountItems,Enumerable.Range(0,2).Select(x => x==i ? document : null).ToList(),5);
					string message=document.DegreesRotated+" degrees, flipped "+document.IsFlipped+", crop "+document.CropW+", slot "+(i+1);
					FindingPicture.AssertNear(red,ToMount(FindingPicture.PointRed,document,listMountItems[i],FindingPicture.SizeImage),1f,message);
					FindingPicture.AssertNear(blue,ToMount(FindingPicture.PointBlue,document,listMountItems[i],FindingPicture.SizeImage),1f,message);
					Assert.IsTrue(MountRegroup.TryGetPlaceChange(document,listMountItems[i],document,null,() => FindingPicture.SizeImage,out Func<PointF,PointF> funcOut));
					FindingPicture.AssertNear(FindingPicture.PointRed,funcOut(red),1f,message+", out");
					FindingPicture.AssertNear(FindingPicture.PointBlue,funcOut(blue),1f,message+", out");
					listPlaces.Add((document,listMountItems[i],red,blue));
				}
			}
			foreach(var placeFrom in listPlaces) {
				foreach(var placeTo in listPlaces) {
					Assert.IsTrue(MountRegroup.TryGetPlaceChange(placeFrom.document,placeFrom.mountItem,placeTo.document,placeTo.mountItem,() => FindingPicture.SizeImage,
						out Func<PointF,PointF> funcPoint));
					FindingPicture.AssertNear(placeTo.red,funcPoint(placeFrom.red),2f,"From place to place");
					FindingPicture.AssertNear(placeTo.blue,funcPoint(placeFrom.blue),2f,"From place to place");
				}
			}
			//A crop of before 21.4 is turned into today's by the display when it shows the image; the function must not depend on that.
			Document documentCropOld=new Document { DocNum=5,DegreesRotated=90,IsCropOld=true,CropX=10,CropY=5,CropW=90,CropH=70 };
			Document documentConverted=documentCropOld.Copy();
			ImageHelper.ConvertCropIfNeeded(documentConverted,FindingPicture.SizeImage,doSave:false);
			Assert.IsFalse(documentConverted.IsCropOld);
			(PointF redOld,PointF blueOld)=FindingPicture.FindMarks(mount,listMountItems,new List<Document> { documentConverted,null },5);
			FindingPicture.AssertNear(redOld,ToMount(FindingPicture.PointRed,documentCropOld,listMountItems[0],FindingPicture.SizeImage),1f,"Old crop");
			FindingPicture.AssertNear(blueOld,ToMount(FindingPicture.PointBlue,documentCropOld,listMountItems[0],FindingPicture.SizeImage),1f,"Old crop");
			Assert.IsTrue(documentCropOld.IsCropOld,"The document itself is not changed.");
		}

		[TestMethod]
		public void PlaceChange_TheSizeIsAskedOnlyWhenItMatters_AndNeverGuessed() {
			Document document=new Document { DegreesRotated=90 };
			MountItem mountItem1=new MountItem { Xpos=10,Ypos=20,Width=100,Height=80 };
			MountItem mountItem2=new MountItem { Xpos=210,Ypos=5,Width=100,Height=80 };
			Assert.IsTrue(MountRegroup.TryGetPlaceChange(document,mountItem1,document.Copy(),mountItem2,() => throw new InvalidOperationException(),
				out Func<PointF,PointF> funcPoint),"Two slots of one size.");
			Assert.AreEqual(new PointF(201,-14),funcPoint(new PointF(1,1)));
			Document documentTurned=new Document { DegreesRotated=180 };
			Assert.IsFalse(MountRegroup.TryGetPlaceChange(document,mountItem1,documentTurned,mountItem1,() => Size.Empty,out funcPoint));
			Assert.AreEqual(new PointF(1,1),funcPoint(new PointF(1,1)));
			Assert.IsFalse(MountRegroup.TryGetPlaceChange(document,null,document,mountItem1,() => Size.Empty,out funcPoint));
		}

		[TestMethod]
		public void PlanSingle_SlotStays_DescriptionAndTeethFilled_AiDrawingsBackInTheImage() {
			Mount mount=new Mount { MountNum=40,Description="FMX",DocCategory=12,Note="" };
			MountItem mountItem=new MountItem { MountItemNum=401,MountNum=40,ItemOrder=4,Xpos=100,Ypos=0,Width=100,Height=100,ToothNumbers="3,4,5" };
			Document document=Doc(5,"a.jpg");
			document.MountItemNum=401;
			ImageDraw imageDrawAi=new ImageDraw { ImageDrawNum=1,DrawType=ImageDrawType.Line,DocNum=5,MountNum=40,ImageAnnotVendor=EnumImageAnnotVendor.Pearl };
			imageDrawAi.SetDrawingSegment(new List<PointF> { new PointF(150,50) });
			ImageDraw imageDrawOwn=new ImageDraw { ImageDrawNum=2,DrawType=ImageDrawType.Line,DocNum=5,MountNum=0 };
			imageDrawOwn.SetDrawingSegment(new List<PointF> { new PointF(1,1) });
			MountRegroup.SinglePlan singlePlan=MountRegroup.PlanSingle(mount,mountItem,document,"#3-5",new List<ImageDraw> { imageDrawAi,imageDrawOwn },
				new Size(200,200));
			Assert.AreEqual(0,singlePlan.Document.MountItemNum);
			Assert.AreEqual(12,singlePlan.Document.DocCategory,"The mount's category.");
			Assert.AreEqual("FMX, #3-5",singlePlan.Document.Description);
			Assert.AreEqual("3,4,5",singlePlan.Document.ToothNumbers);
			Assert.IsNull(singlePlan.MountItemToDelete,"A slot stays in the mount, empty.");
			Assert.AreEqual(1,singlePlan.ListImageDraws.Count,"Only the AI drawing in the mount's coordinates moves.");
			Assert.AreEqual(0,singlePlan.ListImageDraws[0].MountNum);
			Assert.AreEqual(new PointF(100,100),singlePlan.ListImageDraws[0].GetPoints()[0],"The slot's centre is the image's centre.");
			Assert.AreEqual("150,50",imageDrawAi.DrawingSegment,"The plan works on copies.");
			Assert.AreEqual(401,document.MountItemNum);
			StringAssert.Contains(singlePlan.AuditText,"mount #40, slot 4, saved as a single image");
			//A description it has is kept; an unmounted item goes.
			document.Description="Bitewing left";
			document.ToothNumbers="12";
			mountItem.ItemOrder=-1;
			singlePlan=MountRegroup.PlanSingle(mount,mountItem,document,"unmounted",new List<ImageDraw>(),Size.Empty);
			Assert.AreEqual("Bitewing left",singlePlan.Document.Description);
			Assert.AreEqual("12",singlePlan.Document.ToothNumbers);
			Assert.AreSame(mountItem,singlePlan.MountItemToDelete);
		}

		[TestMethod]
		public void EmptiedMount_DeletedUnlessItHasANoteOrDrawingsOfItsOwn() {
			Mount mount=new Mount { MountNum=1,Note="" };
			Assert.IsTrue(MountRegroup.IsEmptiedMountDeleted(mount,new List<ImageDraw>()));
			Assert.IsTrue(MountRegroup.IsEmptiedMountDeleted(mount,new List<ImageDraw> { new ImageDraw { MountNum=1,DrawType=ImageDrawType.ScaleValue } }));
			Assert.IsFalse(MountRegroup.IsEmptiedMountDeleted(mount,new List<ImageDraw> { new ImageDraw { MountNum=1,DrawType=ImageDrawType.Line } }));
			mount.Note="Check 19 next visit";
			Assert.IsFalse(MountRegroup.IsEmptiedMountDeleted(mount,new List<ImageDraw>()));
		}

		[TestMethod]
		public void GroupDocument_SlotAndCategory_KeepsRotation() {
			Document document=Doc(5,"a.jpg");
			document.DegreesRotated=90;
			document.IsFlipped=true;
			Document documentNew=MountRegroup.PlanGroupDocument(document,new MountItem { MountItemNum=77,ToothNumbers="8,9",RotateOnAcquire=180 },3);
			Assert.AreEqual(77,documentNew.MountItemNum);
			Assert.AreEqual(3,documentNew.DocCategory);
			Assert.AreEqual("8,9",documentNew.ToothNumbers);
			Assert.AreEqual(90,documentNew.DegreesRotated,"Rotate-on-acquire is for new X-rays.");
			Assert.IsTrue(documentNew.IsFlipped);
		}

		///<summary>IMG-VIEW2: a drop takes a single image file of the mount's own patient, not already in a mount.</summary>
		[TestMethod]
		public void DropRefusal_AnotherPatient_AMountedImage_NotAnImage() {
			Document document=new Document { PatNum=5,FileName="bw.jpg",ImgType=ImageType.Radiograph };
			Assert.AreEqual("",MountRegroup.GetDropRefusal(document,5));
			Assert.AreEqual("belongs to another patient",MountRegroup.GetDropRefusal(document,6));
			document.MountItemNum=12;
			Assert.AreEqual("is already in a mount",MountRegroup.GetDropRefusal(document,5));
			Document documentPdf=new Document { PatNum=5,FileName="referral.pdf",ImgType=ImageType.Document };
			StringAssert.StartsWith(MountRegroup.GetDropRefusal(documentPdf,5),"is not an image file");
		}

		///<summary>IMG-VIEW2: an empty slot takes the image; a filled one takes it and its image moves to a new unmounted item; the unmounted area
		///takes it in a new unmounted item. Unmounted items are the size of the first slot.</summary>
		[TestMethod]
		public void PlanDrop_EmptySlot_FilledSlot_UnmountedArea() {
			Mount mount=new Mount { MountNum=7,DocCategory=40 };
			List<MountItem> listMountItems=new List<MountItem> {
				new MountItem { MountItemNum=70,MountNum=7,ItemOrder=0,Width=50,Height=10 },//a text item
				new MountItem { MountItemNum=72,MountNum=7,ItemOrder=2,Width=300,Height=400,ToothNumbers="4,5" },
				new MountItem { MountItemNum=71,MountNum=7,ItemOrder=1,Width=200,Height=250,ToothNumbers="2,3" },
			};
			Document document=new Document { DocNum=900,PatNum=5,DocCategory=41,FileName="pa.jpg",ToothNumbers="",DegreesRotated=90 };
			MountRegroup.DropPlan dropPlan=MountRegroup.PlanDrop(mount,listMountItems,document,listMountItems[2],documentInSlot:null);
			Assert.AreEqual(71,dropPlan.Document.MountItemNum);
			Assert.AreEqual(40,dropPlan.Document.DocCategory,"The mount's category.");
			Assert.AreEqual("2,3",dropPlan.Document.ToothNumbers,"The slot's teeth when it has none.");
			Assert.AreEqual(90,dropPlan.Document.DegreesRotated,"Its own rotation kept.");
			Assert.IsNull(dropPlan.DocumentMovedOut);
			Assert.IsNull(dropPlan.MountItemUnmountedForDropped);
			Assert.AreEqual(0,document.MountItemNum,"The plan works on a copy.");
			Document documentInSlot=new Document { DocNum=800,MountItemNum=71,ToothNumbers="2,3" };
			dropPlan=MountRegroup.PlanDrop(mount,listMountItems,document,listMountItems[2],documentInSlot);
			Assert.AreEqual(800,dropPlan.DocumentMovedOut.DocNum);
			MountItem mountItemUnmounted=dropPlan.MountItemUnmountedForMoved;
			Assert.AreEqual(-1,mountItemUnmounted.ItemOrder);
			Assert.AreEqual(7,mountItemUnmounted.MountNum);
			Assert.AreEqual(200,mountItemUnmounted.Width,"The first slot's size.");
			Assert.AreEqual(250,mountItemUnmounted.Height);
			Assert.AreEqual(71,dropPlan.Document.MountItemNum,"The dropped image takes the slot.");
			dropPlan=MountRegroup.PlanDrop(mount,listMountItems,document,mountItemSlot:null,documentInSlot:null);
			Assert.IsNotNull(dropPlan.MountItemUnmountedForDropped);
			Assert.AreEqual(-1,dropPlan.MountItemUnmountedForDropped.ItemOrder);
			Assert.AreEqual("",dropPlan.Document.ToothNumbers,"An unmounted item has no teeth to give.");
			Assert.IsNull(dropPlan.DocumentMovedOut);
		}
	}
}

// FB-2b-2, MountRegroup's writes on a scratch 25.3.48 database (docs/specs/fb2-blockouts-and-mounts.md, section 5): Group into Mount then
// Split into Single Images leaves every DocNum, FileName, stored bytes, signature and adjust row as it was, for an 8-bit JPEG, a 16-bit TIFF
// and a DICOM file; an FMX layout filled by teeth with the overflow unmounted; Save as Single Image from a slot and from the unmounted area
// with an AI drawing; a stale image refuses the whole change. Images are stored in the database (no A-to-Z folder). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingTests {
	[TestClass]
	public class MountRegroupDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			ImagingDb.SetStorage(DataStorageType.InDatabase);
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=new Userod();
		}

		///<summary>A single image of the patient with synthetic bytes in RawBase64 (never decoded here).</summary>
		private static Document MakeImage(Patient patient,string fileName,string teeth,int day,string signature="") {
			Document document=ImagingDb.CreateDocument(patient,signature,new DateTime(2026,11,day,9,0,0));
			Document documentOld=document.Copy();
			document.FileName=fileName;
			document.ImgType=ImageType.Radiograph;
			document.ToothNumbers=teeth;
			document.RawBase64=Convert.ToBase64String(Enumerable.Range(0,64).Select(x => (byte)(x*7+fileName.Length)).ToArray());
			Documents.Update(document,documentOld);
			return Documents.GetByNum(document.DocNum);
		}

		private static MountDef MakeFmx4() {
			MountDef mountDef=new MountDef { Description="FMX test",ScaleValue="",Width=400,Height=100,ColorBack=Color.Black,ColorFore=Color.White,
				ColorTextBack=Color.Black };
			mountDef.MountDefNum=MountDefs.Insert(mountDef);
			string[] arrayTeeth={ "2,3,30,31","4,5,28,29","14,15,18,19","12,13,20,21" };
			for(int i=0;i<4;i++) {
				MountItemDefs.Insert(new MountItemDef { MountDefNum=mountDef.MountDefNum,Xpos=i*100,Ypos=0,ItemOrder=i+1,Width=100,Height=100,
					ToothNumbers=arrayTeeth[i],TextShowing="" });
			}
			return mountDef;
		}

		private static string Snapshot(Document document) {
			return document.DocNum+"|"+document.FileName+"|"+document.RawBase64+"|"+document.Signature+"|"+document.Note+"|"+document.DateCreated.Ticks
				+"|"+document.DegreesRotated+"|"+document.IsFlipped+"|"+document.WindowingMin+"|"+document.WindowingMax;
		}

		private static string AdjustText(long docNum) {
			DocumentAdjust documentAdjust=DocumentAdjusts.GetForDoc(docNum);
			return documentAdjust.DocumentAdjustNum+"|"+documentAdjust.Gamma+"|"+documentAdjust.Sharpen;
		}

		[TestMethod]
		public void GroupAsGrid_ThenSplit_EveryImageAsItWas_TheEmptiedMountDeleted() {
			Patient patient=ImagingDb.CreatePatient("regroup1");
			List<Document> listDocuments=new List<Document> {
				MakeImage(patient,"bw-left.jpg","",3),MakeImage(patient,"pa-16bit.tif","",2,signature:"synthetic-signature"),MakeImage(patient,"ceph.dcm","",4),
			};
			DocumentAdjusts.Upsert(new DocumentAdjust { DocNum=listDocuments[0].DocNum,Gamma=1.4,Sharpen=20 });
			string adjustBefore=AdjustText(listDocuments[0].DocNum);
			List<string> listBefore=listDocuments.Select(Snapshot).ToList();
			long defNumCategory=listDocuments[0].DocCategory;
			int[] arrayIdx=MountRegroup.PlanOrder(listDocuments,MountRegroup.PlanGridItems(listDocuments.Select(x => new Size(300,400)).ToList(),2,out _),
				isByTeeth:false,out List<int> listIdxOverflow);
			Assert.AreEqual(0,listIdxOverflow.Count);
			MountRegroup.GroupRequest groupRequest=new MountRegroup.GroupRequest {
				PatNum=patient.PatNum,GridColumns=2,DocCategory=defNumCategory,Description="",DateCreated=MountRegroup.GetGroupDate(listDocuments),
				ListDocumentsBySlot=arrayIdx.Select(x => (Document)listDocuments[x]).ToList(),FuncSizeBitmap=x => new Size(300,400),
			};
			MountRegroup.GroupResult groupResult=MountRegroup.ApplyGroup(groupRequest);
			Assert.AreEqual("",groupResult.Error);
			Mount mount=Mounts.GetByNum(groupResult.MountNum);
			Assert.AreEqual(MountRegroup.GridDescription,mount.Description);
			Assert.AreEqual(new DateTime(2026,11,2,9,0,0),mount.DateCreated,"The earliest image's date.");
			Assert.AreEqual(600,mount.Width);
			Assert.AreEqual(800,mount.Height);
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			Assert.AreEqual(3,listMountItems.Count);
			Document[] arrayInSlots=Documents.GetDocumentsForMountItems(listMountItems);
			CollectionAssert.AreEqual(new[] { "pa-16bit.tif","bw-left.jpg","ceph.dcm" },arrayInSlots.Select(x => x.FileName).ToList(),"By date taken.");
			Assert.AreEqual(3,ImagingDb.GetLogs(EnumPermType.ImageEdit,patient.PatNum).Count(x => x.LogText.StartsWith("Image placed in mount Images")));
			Assert.AreEqual(1,ImagingDb.GetLogs(EnumPermType.ImageCreate,patient.PatNum).Count(x => x.LogText.StartsWith("Mount created by Group into Mount")));
			//Split.
			MountRegroup.SplitResult splitResult=MountRegroup.ApplySplit(mount,arrayInSlots.ToList(),x => "slot "+x.ItemOrder,x => new Size(300,400));
			Assert.AreEqual("",splitResult.Error);
			Assert.IsTrue(splitResult.IsMountDeleted);
			Assert.AreEqual(0,Mounts.GetByNum(mount.MountNum).MountNum);
			Assert.AreEqual(0,MountItems.GetItemsForMount(mount.MountNum).Count);
			for(int i=0;i<listDocuments.Count;i++) {
				Document documentAfter=Documents.GetByNum(listDocuments[i].DocNum);
				Assert.AreEqual(0,documentAfter.MountItemNum);
				Assert.AreEqual(listBefore[i],Snapshot(documentAfter),"Nothing copied, nothing changed but the mount and the description.");
				Assert.AreEqual(defNumCategory,documentAfter.DocCategory);
				StringAssert.StartsWith(documentAfter.Description,"Images, slot ");
			}
			Assert.AreEqual(adjustBefore,AdjustText(listDocuments[0].DocNum));
			Assert.AreEqual(1,ImagingDb.GetLogs(EnumPermType.ImageDelete,patient.PatNum).Count(x => x.LogText.StartsWith("Mount Deleted: Images")));
		}

		[TestMethod]
		public void GroupIntoAnFmx_ByTeeth_OverflowUnmounted_AiDrawingInTheMount_SingleBackOut() {
			Patient patient=ImagingDb.CreatePatient("regroup2");
			MountDef mountDef=MakeFmx4();
			List<Document> listDocuments=new List<Document> {
				MakeImage(patient,"a.jpg","14,15",1),MakeImage(patient,"b.jpg","2,3",2),MakeImage(patient,"c.jpg","",3),
				MakeImage(patient,"d.jpg","",4),MakeImage(patient,"e.jpg","",5),
			};
			ImageDraw imageDraw=new ImageDraw { DocNum=listDocuments[1].DocNum,MountNum=0,DrawType=ImageDrawType.Line,ImageAnnotVendor=EnumImageAnnotVendor.Pearl,
				ColorDraw=Color.Red,DrawText="" };
			imageDraw.SetDrawingSegment(new List<PointF> { new PointF(100,100),new PointF(150,50) });
			imageDraw.ImageDrawNum=ImageDraws.Insert(imageDraw);
			ImageDraw imageDrawOwn=new ImageDraw { DocNum=listDocuments[1].DocNum,MountNum=0,DrawType=ImageDrawType.Line,ColorDraw=Color.Blue,DrawText="" };
			imageDrawOwn.SetDrawingSegment(new List<PointF> { new PointF(5,5),new PointF(6,6) });
			imageDrawOwn.ImageDrawNum=ImageDraws.Insert(imageDrawOwn);
			List<MountItem> listSlotsDef=MountItemDefs.GetForMountDef(mountDef.MountDefNum)
				.Select(x => new MountItem { ItemOrder=x.ItemOrder,ToothNumbers=x.ToothNumbers }).ToList();
			int[] arrayIdx=MountRegroup.PlanOrder(listDocuments,listSlotsDef,isByTeeth:true,out List<int> listIdxOverflow);
			CollectionAssert.AreEqual(new[] { 1,2,0,3 },arrayIdx);
			MountRegroup.GroupRequest groupRequest=new MountRegroup.GroupRequest {
				PatNum=patient.PatNum,MountDef=mountDef,DocCategory=listDocuments[0].DocCategory,Description="FMX test",
				DateCreated=MountRegroup.GetGroupDate(listDocuments),ListDocumentsBySlot=arrayIdx.Select(x => (Document)listDocuments[x]).ToList(),
				ListDocumentsOverflow=listIdxOverflow.Select(x => listDocuments[x]).ToList(),FuncSizeBitmap=x => new Size(200,200),
			};
			MountRegroup.GroupResult groupResult=MountRegroup.ApplyGroup(groupRequest);
			Assert.AreEqual("",groupResult.Error);
			List<MountItem> listMountItems=MountItems.GetItemsForMount(groupResult.MountNum);
			Assert.AreEqual(5,listMountItems.Count,"4 slots and an unmounted item.");
			MountItem mountItemUnmounted=listMountItems.Single(x => x.ItemOrder==-1);
			Assert.AreEqual(mountItemUnmounted.MountItemNum,Documents.GetByNum(listDocuments[4].DocNum).MountItemNum,"e.jpg is the overflow.");
			Document documentC=Documents.GetByNum(listDocuments[2].DocNum);
			Assert.AreEqual("4,5,28,29",documentC.ToothNumbers,"An image without teeth takes its slot's.");
			Assert.AreEqual("2,3",Documents.GetByNum(listDocuments[1].DocNum).ToothNumbers,"Its own teeth kept.");
			ImageDraw imageDrawInMount=ImageDraws.RefreshForDoc(listDocuments[1].DocNum).Single(x => x.ImageDrawNum==imageDraw.ImageDrawNum);
			Assert.AreEqual(groupResult.MountNum,imageDrawInMount.MountNum,"The AI drawing follows the image into the mount.");
			Assert.AreEqual("50,50;75,25",imageDrawInMount.DrawingSegment,"Slot 1 at 0,0, 100 x 100: half size.");
			Assert.AreEqual(0,ImageDraws.RefreshForDoc(listDocuments[1].DocNum).Single(x => x.ImageDrawNum==imageDrawOwn.ImageDrawNum).MountNum,
				"A person's drawing stays on the image.");
			//Save as Single Image: slot 1, then the unmounted one.
			Document documentB=Documents.GetByNum(listDocuments[1].DocNum);
			Assert.AreEqual("",MountRegroup.ApplySingle(documentB,"#2-3",x => new Size(200,200)));
			documentB=Documents.GetByNum(documentB.DocNum);
			Assert.AreEqual(0,documentB.MountItemNum);
			Assert.AreEqual("FMX test, #2-3",documentB.Description);
			Assert.AreEqual("100,100;150,50",ImageDraws.RefreshForDoc(documentB.DocNum).Single(x => x.ImageDrawNum==imageDraw.ImageDrawNum).DrawingSegment,
				"Back in the image's own coordinates.");
			Assert.AreEqual(5,MountItems.GetItemsForMount(groupResult.MountNum).Count,"Slot 1 stays, empty.");
			Document documentE=Documents.GetByNum(listDocuments[4].DocNum);
			Assert.AreEqual("",MountRegroup.ApplySingle(documentE,"unmounted",x => new Size(200,200)));
			Assert.AreEqual(4,MountItems.GetItemsForMount(groupResult.MountNum).Count,"The unmounted item goes.");
			Assert.AreEqual(1,ImagingDb.GetLogs(EnumPermType.ImageEdit,patient.PatNum).Count(x => x.FKey==documentE.DocNum
				&& x.LogText.EndsWith("its unmounted area, saved as a single image")));
		}

		[TestMethod]
		public void Stale_AnImageGoneOrMounted_RefusesTheWhole_NoMountMade() {
			Patient patient=ImagingDb.CreatePatient("regroup3");
			Document document1=MakeImage(patient,"a.jpg","",1);
			Document document2=MakeImage(patient,"b.jpg","",2);
			int countMountsBefore=Mounts.GetPatientData(patient.PatNum).Count;
			Documents.Delete(Documents.GetByNum(document2.DocNum));//"another computer"
			MountRegroup.GroupResult groupResult=MountRegroup.ApplyGroup(new MountRegroup.GroupRequest {
				PatNum=patient.PatNum,GridColumns=2,DocCategory=document1.DocCategory,DateCreated=document1.DateCreated,
				ListDocumentsBySlot=new List<Document> { document1,document2 },
			});
			Assert.AreEqual(MountRegroup.TextChangedElsewhere,groupResult.Error);
			Assert.AreEqual(countMountsBefore,Mounts.GetPatientData(patient.PatNum).Count,"Nothing written.");
			Assert.AreEqual(0,Documents.GetByNum(document1.DocNum).MountItemNum);
			//Single on an image the window saw in a mount, which another computer has since taken out.
			groupResult=MountRegroup.ApplyGroup(new MountRegroup.GroupRequest {
				PatNum=patient.PatNum,GridColumns=1,DocCategory=document1.DocCategory,DateCreated=document1.DateCreated,
				ListDocumentsBySlot=new List<Document> { document1 },
			});
			Assert.AreEqual("",groupResult.Error);
			Document documentSeen=Documents.GetByNum(document1.DocNum);
			Assert.AreEqual("",MountRegroup.ApplySingle(documentSeen,"slot 1",x => new Size(1,1)));
			Assert.AreEqual(MountRegroup.TextChangedElsewhere,MountRegroup.ApplySingle(documentSeen,"slot 1",x => new Size(1,1)));
		}

		///<summary>IMG-VIEW2: a single image dropped on an empty slot, then another on the filled slot (the first moves to a new unmounted item with
		///its AI drawing), then one on the unmounted area; every image keeps its row and file; audit entries; a stale drop is refused whole.</summary>
		[TestMethod]
		public void Drop_EmptySlot_ThenFilledSlot_OldToUnmounted_ThenUnmountedArea_StaleRefused() {
			Patient patient=ImagingDb.CreatePatient("drop1");
			MountDef mountDef=MakeFmx4();
			Mount mount=Mounts.CreateMountFromDef(mountDef,patient.PatNum,0);
			mount=Mounts.GetByNum(mount.MountNum);
			MountItem mountItemSlot2=MountItems.GetItemsForMount(mount.MountNum).Single(x => x.ItemOrder==2);
			Document document1=MakeImage(patient,"first.jpg","",1);
			Document document2=MakeImage(patient,"second.jpg","",2);
			Document document3=MakeImage(patient,"third.jpg","",3);
			string before1=Snapshot(document1);
			//An empty slot.
			MountRegroup.DropResult dropResult=MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=document1,MountNum=mount.MountNum,
				MountItemNumSlot=mountItemSlot2.MountItemNum,FuncSizeBitmap=x => new Size(200,200) });
			Assert.AreEqual("",dropResult.Error);
			Assert.AreEqual(mountItemSlot2.MountItemNum,dropResult.MountItemNum);
			document1=Documents.GetByNum(document1.DocNum);
			Assert.AreEqual(mountItemSlot2.MountItemNum,document1.MountItemNum);
			Assert.AreEqual("4,5,28,29",document1.ToothNumbers,"The slot's teeth.");
			Assert.AreEqual(mount.DocCategory,document1.DocCategory);
			Assert.AreEqual(before1,Snapshot(document1),"Its row, file and adjustments as they were.");
			//The image in the slot gets an AI drawing in the mount's coordinates, then another image is dropped on the slot.
			ImageDraw imageDraw=new ImageDraw { DocNum=document1.DocNum,MountNum=mount.MountNum,DrawType=ImageDrawType.Line,
				ImageAnnotVendor=EnumImageAnnotVendor.Pearl,ColorDraw=Color.Red,DrawText="" };
			imageDraw.SetDrawingSegment(new List<PointF> { new PointF(150,50),new PointF(175,25) });//slot 2 at 100,0, 100 x 100, a 200 x 200 image
			imageDraw.ImageDrawNum=ImageDraws.Insert(imageDraw);
			dropResult=MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=document2,MountNum=mount.MountNum,
				MountItemNumSlot=mountItemSlot2.MountItemNum,DocumentInSlotSeen=document1,FuncSizeBitmap=x => new Size(200,200) });
			Assert.AreEqual("",dropResult.Error);
			Assert.AreEqual(mountItemSlot2.MountItemNum,Documents.GetByNum(document2.DocNum).MountItemNum,"The dropped image takes the slot.");
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			MountItem mountItemUnmounted=listMountItems.Single(x => x.ItemOrder==-1);
			Assert.AreEqual(mountItemUnmounted.MountItemNum,Documents.GetByNum(document1.DocNum).MountItemNum,"The slot's image to the unmounted area.");
			Assert.AreEqual(100,mountItemUnmounted.Width);
			Assert.AreEqual("50,50;75,25",ImageDraws.RefreshForDoc(document1.DocNum).Single(x => x.ImageDrawNum==imageDraw.ImageDrawNum).DrawingSegment,
				"Its AI drawing follows it to the unmounted item at 0,0.");
			Assert.AreEqual(1,ImagingDb.GetLogs(EnumPermType.ImageEdit,patient.PatNum).Count(x => x.FKey==document1.DocNum
				&& x.LogText.Contains("to its unmounted area: another image was dropped on the slot")));
			//The unmounted area.
			dropResult=MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=document3,MountNum=mount.MountNum,MountItemNumSlot=0 });
			Assert.AreEqual("",dropResult.Error);
			Assert.AreEqual(2,MountItems.GetItemsForMount(mount.MountNum).Count(x => x.ItemOrder==-1));
			Assert.AreEqual(dropResult.MountItemNum,Documents.GetByNum(document3.DocNum).MountItemNum);
			Assert.AreEqual(1,ImagingDb.GetLogs(EnumPermType.ImageEdit,patient.PatNum).Count(x => x.FKey==document3.DocNum
				&& x.LogText.EndsWith("its unmounted area")));
			//Stale: the slot's image as the user saw it is gone from the slot; an image already in a mount; another patient's.
			Document document4=MakeImage(patient,"fourth.jpg","",4);
			dropResult=MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=document4,MountNum=mount.MountNum,
				MountItemNumSlot=mountItemSlot2.MountItemNum,DocumentInSlotSeen=null });
			Assert.AreEqual(MountRegroup.TextChangedElsewhere,dropResult.Error,"The user saw the slot empty; it is filled now.");
			Assert.AreEqual(0,Documents.GetByNum(document4.DocNum).MountItemNum,"Nothing written.");
			dropResult=MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=Documents.GetByNum(document3.DocNum),MountNum=mount.MountNum,
				MountItemNumSlot=0 });
			Assert.AreEqual("is already in a mount",dropResult.Error);
			Patient patientOther=ImagingDb.CreatePatient("drop2");
			Document documentOther=MakeImage(patientOther,"other.jpg","",5);
			dropResult=MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=documentOther,MountNum=mount.MountNum,MountItemNumSlot=0 });
			Assert.AreEqual("belongs to another patient",dropResult.Error);
			Assert.AreEqual(0,Documents.GetByNum(documentOther.DocNum).MountItemNum);
		}

		[TestMethod]
		public void Split_AMountWithANote_IsKeptEmpty() {
			Patient patient=ImagingDb.CreatePatient("regroup4");
			Document document1=MakeImage(patient,"a.jpg","",1);
			MountRegroup.GroupResult groupResult=MountRegroup.ApplyGroup(new MountRegroup.GroupRequest {
				PatNum=patient.PatNum,GridColumns=1,DocCategory=document1.DocCategory,DateCreated=document1.DateCreated,
				ListDocumentsBySlot=new List<Document> { document1 },
			});
			Mount mount=Mounts.GetByNum(groupResult.MountNum);
			mount.Note="Compare at the next visit";
			Mounts.Update(mount);
			List<Document> listSeen=Documents.GetDocumentsForMountItems(MountItems.GetItemsForMount(mount.MountNum)).Where(x => x!=null).ToList();
			MountRegroup.SplitResult splitResult=MountRegroup.ApplySplit(mount,listSeen,x => "slot "+x.ItemOrder,x => new Size(1,1));
			Assert.AreEqual("",splitResult.Error);
			Assert.IsFalse(splitResult.IsMountDeleted);
			StringAssert.Contains(splitResult.KeptReason,"note");
			Assert.AreEqual(mount.MountNum,Mounts.GetByNum(mount.MountNum).MountNum);
			Assert.AreEqual(0,Documents.GetByNum(document1.DocNum).MountItemNum);
		}
	}
}

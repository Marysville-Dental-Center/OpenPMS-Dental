// FB-2b-2 (docs/specs/fb2-blockouts-and-mounts.md, section 5): images out of a mount and into one, without copying or deleting an image.
// "Save as Single Image" takes one image out of its mount, "Split into Single Images" takes them all, and "Group into Mount..." puts single
// images into a new mount. Every image keeps its document row, DocNum and file; only MountItemNum, DocCategory and, where empty, Description
// and ToothNumbers change, and its AI drawings move between the mount's coordinates and its own. The plans are pure; Apply re-reads what the
// window saw, refuses a stale change as a whole, and writes in an order that never leaves an image in neither place.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness {
	///<summary>FB-2b-2: the plans and writes of Save as Single Image, Split into Single Images and Group into Mount.</summary>
	public static class MountRegroup {
		///<summary>The description of a mount made as a simple grid.</summary>
		public const string GridDescription="Images";
		///<summary>The longest side of a grid slot, in mount coordinates.</summary>
		public const int GridSlotMax=2000;
		///<summary>The files that can go into a mount: images and DICOM. PDFs, videos and other files cannot.</summary>
		public static readonly IReadOnlyList<string> ListImageExtensions=new[] { ".jpg",".jpeg",".png",".bmp",".gif",".tif",".tiff",".dcm" };
		public const string TextChangedElsewhere="An image was changed on another computer. The list has been refreshed; nothing was changed.";

		#region Eligibility and labels
		///<summary>Why this document cannot go into a new mount, or "" when it can: a single image (Radiograph, Photo or Document) whose file
		///is an image or DICOM.</summary>
		public static string GetGroupRefusal(Document document) {
			if(document.MountItemNum!=0) {
				return "is already in a mount";
			}
			if(document.ImgType!=ImageType.Radiograph && document.ImgType!=ImageType.Photo && document.ImgType!=ImageType.Document) {
				return "is not an image";
			}
			string extension=Path.GetExtension(document.FileName??"").ToLowerInvariant();
			if(!ListImageExtensions.Contains(extension,StringComparer.Ordinal)) {
				return "is not an image file (a PDF, video or other file cannot go into a mount)";
			}
			return "";
		}

		///<summary>The slot's name for a single image's description: its photo guide label, else its teeth as displayed, else "slot N" (an
		///unmounted item has no number: "unmounted").</summary>
		public static string GetSlotLabel(string? guideLabel,string? teethDisplay,int itemOrder) {
			if(!string.IsNullOrWhiteSpace(guideLabel)) {
				return guideLabel!.Trim();
			}
			if(!string.IsNullOrWhiteSpace(teethDisplay)) {
				return "#"+teethDisplay!.Trim();
			}
			if(itemOrder<0) {
				return "unmounted";
			}
			return "slot "+itemOrder.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>A taken-out image's description when it has none: the mount's description and the slot's label, "FMX, #3-5".</summary>
		public static string GetSingleDescription(string? mountDescription,string slotLabel) {
			if(string.IsNullOrWhiteSpace(mountDescription)) {
				return slotLabel;
			}
			return mountDescription!.Trim()+", "+slotLabel;
		}
		#endregion Eligibility and labels

		#region Drawings
		///<summary>The MountNum of an AI finding that could not go along with its image, because the image's size in pixels could not be read: it is in no
		///mount and not among the image's own drawings, so nothing shows it, rather than over a wrong place. It is kept until the image's annotations
		///are deleted; the image can then be sent again.</summary>
		public const long MountNumNotPlaced=-1;

		///<summary>The one rule for where a point of an image goes when the image does: from its old place to its new one. A place is the mount item
		///with the document's crop, rotation and flip as the image shows there, or, with a null mount item, the image itself (its own pixels, before
		///crop, flip and rotation, which is what the drawings of a single image are in). It is the way ControlImageDisplay.DrawMountOne and MountHelper
		///draw the image. funcSizeImage gives the image's own size in pixels, never turned; it is asked only when it matters. False when it is
		///not known (or a mount item has no size): the new place cannot be told.</summary>
		public static bool TryGetPlaceChange(Document documentFrom,MountItem? mountItemFrom,Document documentTo,MountItem? mountItemTo,Func<Size> funcSizeImage,
			out Func<PointF,PointF> funcPoint)
		{
			funcPoint=x => x;
			if(mountItemFrom==null && mountItemTo==null) {
				return true;
			}
			if(mountItemFrom!=null && mountItemTo!=null && mountItemFrom.Width==mountItemTo.Width && mountItemFrom.Height==mountItemTo.Height
				&& IsShownAlike(documentFrom,documentTo))
			{
				int xMove=mountItemTo.Xpos-mountItemFrom.Xpos;
				int yMove=mountItemTo.Ypos-mountItemFrom.Ypos;
				if(xMove!=0 || yMove!=0) {
					funcPoint=x => new PointF(x.X+xMove,x.Y+yMove);
				}
				return true;
			}
			Size sizeImage=funcSizeImage();
			if(sizeImage.Width<1 || sizeImage.Height<1 || (mountItemFrom!=null && (mountItemFrom.Width<1 || mountItemFrom.Height<1))
				|| (mountItemTo!=null && (mountItemTo.Width<1 || mountItemTo.Height<1)))
			{
				return false;
			}
			Document documentFromNow=WithCropConverted(documentFrom,sizeImage);
			Document documentToNow=WithCropConverted(documentTo,sizeImage);
			funcPoint=x => {
				PointF pointImage=mountItemFrom==null ? x : MountToImage(x,documentFromNow,mountItemFrom,sizeImage);
				return mountItemTo==null ? pointImage : ImageToMount(pointImage,documentToNow,mountItemTo,sizeImage);
			};
			return true;
		}

		///<summary>True when both have the same crop, rotation and flip.</summary>
		private static bool IsShownAlike(Document document1,Document document2) {
			return document1.CropX==document2.CropX && document1.CropY==document2.CropY && document1.CropW==document2.CropW && document1.CropH==document2.CropH
				&& document1.IsCropOld==document2.IsCropOld && document1.DegreesRotated==document2.DegreesRotated && document1.IsFlipped==document2.IsFlipped;
		}

		///<summary>The document, or a copy with the crop of a version before 21.4 in today's numbers, as the display converts it.</summary>
		private static Document WithCropConverted(Document document,Size sizeImage) {
			if(!document.IsCropOld) {
				return document;
			}
			Document documentConverted=document.Copy();
			ImageHelper.ConvertCropIfNeeded(documentConverted,sizeImage,doSave:false);
			return documentConverted;
		}

		///<summary>How large the image shows in the mount item: the width of its crop fills the item, or without a crop all of it, turned, fits.</summary>
		private static double GetScaleInMount(Document document,MountItem mountItem,Size sizeImage) {
			if(document.CropW>0 && document.CropH>0) {
				return (double)mountItem.Width/document.CropW;
			}
			return (double)mountItem.Width/ImageHelper.CalcSizeFit(sizeImage.Width,sizeImage.Height,document.DegreesRotated,new Size(mountItem.Width,mountItem.Height)).Width;
		}

		///<summary>A point of the image's own pixels as it shows in the mount: from the image's middle flipped, turned clockwise, moved by the crop (whose
		///Y counts up), scaled, and put in the item's middle. Can be outside the item: what a crop hides.</summary>
		private static PointF ImageToMount(PointF pointF,Document document,MountItem mountItem,Size sizeImage) {
			double scale=GetScaleInMount(document,mountItem,sizeImage);
			double radians=document.DegreesRotated*Math.PI/180;
			double x=pointF.X-sizeImage.Width/2d;
			double y=pointF.Y-sizeImage.Height/2d;
			if(document.IsFlipped) {
				x=-x;
			}
			double xTurned=x*Math.Cos(radians)-y*Math.Sin(radians)-document.CropX;
			double yTurned=x*Math.Sin(radians)+y*Math.Cos(radians)+document.CropY;
			return new PointF((float)(xTurned*scale+mountItem.Xpos+mountItem.Width/2d),(float)(yTurned*scale+mountItem.Ypos+mountItem.Height/2d));
		}

		///<summary>The inverse of ImageToMount.</summary>
		private static PointF MountToImage(PointF pointF,Document document,MountItem mountItem,Size sizeImage) {
			double scale=GetScaleInMount(document,mountItem,sizeImage);
			double radians=document.DegreesRotated*Math.PI/180;
			double xTurned=(pointF.X-mountItem.Xpos-mountItem.Width/2d)/scale+document.CropX;
			double yTurned=(pointF.Y-mountItem.Ypos-mountItem.Height/2d)/scale-document.CropY;
			double x=xTurned*Math.Cos(radians)+yTurned*Math.Sin(radians);
			double y=-xTurned*Math.Sin(radians)+yTurned*Math.Cos(radians);
			if(document.IsFlipped) {
				x=-x;
			}
			return new PointF((float)(x+sizeImage.Width/2d),(float)(y+sizeImage.Height/2d));
		}

		///<summary>Moves a drawing's points (or a text's location) through the function, in place. A place outside the picture stays one, negative too:
		///it is what a crop hides, and comes back when the image does.</summary>
		public static void TranslateDrawing(ImageDraw imageDraw,Func<PointF,PointF> funcPoint) {
			if(imageDraw.DrawType==ImageDrawType.Text) {
				imageDraw.SetLoc(Point.Round(funcPoint(imageDraw.GetTextPoint())));
				return;
			}
			if(imageDraw.DrawType==ImageDrawType.ScaleValue) {
				return;//not a place
			}
			List<PointF> listPointFs=imageDraw.GetPoints();
			if(listPointFs.Count==0) {
				return;
			}
			imageDraw.SetDrawingSegment(listPointFs.Select(funcPoint).ToList());
		}

		///<summary>The AI findings of an image as they must be stored when the image goes from one place to another (TryGetPlaceChange; a null mount item:
		///the single image). Copies, and only those that change. listImageDraws: the drawings of the document (RefreshForDoc). When the image's size is
		///needed and not known no place is guessed: a finding in the image's own pixels keeps them and MountNum 0, so it does not show in the mount and
		///is right when the image comes out; one in a mount gets MountNumNotPlaced. The log says so.</summary>
		private static List<ImageDraw> PlanAiDrawings(List<ImageDraw> listImageDraws,Document documentFrom,MountItem? mountItemFrom,Document documentTo,MountItem? mountItemTo,
			Func<Document,Size> funcSizeBitmap)
		{
			List<ImageDraw> listMoved=listImageDraws.Where(x => mountItemFrom==null ? x.DocNum==documentFrom.DocNum && x.MountNum==0 && IsAiDrawing(x)
				: IsImageDrawInMount(x,documentFrom.DocNum,mountItemFrom.MountNum)).Select(x => x.Copy()).ToList();
			if(listMoved.Count==0) {
				return listMoved;
			}
			long mountNumTo=mountItemTo?.MountNum??0;
			if(!TryGetPlaceChange(documentFrom,mountItemFrom,documentTo,mountItemTo,() => funcSizeBitmap(documentFrom),out Func<PointF,PointF> funcPoint)) {
				Logger.WriteLine("The "+listMoved.Count.ToString(CultureInfo.InvariantCulture)+" AI findings of DocNum "+documentFrom.DocNum.ToString(CultureInfo.InvariantCulture)
					+" could not go along with the image, whose size could not be read. "
					+(mountItemFrom==null ? "They stay on the image itself and do not show in the mount." : "They are kept and no longer shown."),"MountRegroup");
				if(mountItemFrom==null) {
					return new List<ImageDraw>();
				}
				listMoved.ForEach(x => x.MountNum=MountNumNotPlaced);
				return listMoved;
			}
			foreach(ImageDraw imageDraw in listMoved) {
				TranslateDrawing(imageDraw,funcPoint);
				imageDraw.MountNum=mountNumTo;
			}
			return listMoved.Where(x => listImageDraws.Any(y => y.ImageDrawNum==x.ImageDrawNum
				&& (y.MountNum!=x.MountNum || y.DrawingSegment!=x.DrawingSegment || y.DrawText!=x.DrawText))).ToList();
		}

		///<summary>The AI findings of an image follow it to another place, whatever moved it: a drag, a swap, Adjust, a turn or flip, a new crop, a slot
		///that was moved or resized, into a mount (mountItemFrom null) or out of one (mountItemTo null). documentFrom and documentTo: the document as
		///it was and as it is. funcSizeBitmap: the image's own size in pixels, never turned; Size.Empty when it cannot be read (PlanAiDrawings).
		///</summary>
		public static void MoveAiDrawings(Document documentFrom,MountItem? mountItemFrom,Document documentTo,MountItem? mountItemTo,Func<Document,Size> funcSizeBitmap) {
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: the API moved them in the image's own save
				return;
			}
			foreach(ImageDraw imageDraw in PlanAiDrawings(ImageDraws.RefreshForDoc(documentFrom.DocNum),documentFrom,mountItemFrom,documentTo,mountItemTo,funcSizeBitmap)) {
				ImageDraws.Update(imageDraw);
			}
		}

		///<summary>For a capture session's store, after it saved an image: when it was turned, flipped or cropped anew in its mount item, its AI findings
		///follow. The size is read from the file. A failure is logged and not thrown: the image itself is saved.</summary>
		public static void MoveAiDrawingsAfterTurn(Document documentOld,Document document) {
			if(document.MountItemNum==0 || document.MountItemNum!=documentOld.MountItemNum || IsShownAlike(documentOld,document) || ImagesCalls.IsOn()) {
				return;
			}
			try {
				MountItem? mountItem=MountItems.GetOne(document.MountItemNum);
				if(mountItem!=null) {
					MoveAiDrawings(documentOld,mountItem,document,mountItem,x => ImageStore.GetImageSize(x));
				}
			}
			catch(Exception ex) {
				Logger.WriteLine("The AI findings of DocNum "+document.DocNum.ToString(CultureInfo.InvariantCulture)+" were not turned with the image: "+ex.GetType().Name,"MountRegroup");
			}
		}

		///<summary>MountItems.Update for a slot that may have been moved or resized (the Layout window): the AI findings of its image follow.</summary>
		public static void UpdateMountItem(MountItem mountItem) {
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: into the layout's draft; the API moves the findings with its save
				MountItems.Update(mountItem);
				return;
			}
			MountItem? mountItemOld=MountItems.GetOne(mountItem.MountItemNum);
			MountItems.Update(mountItem);
			if(mountItemOld==null || (mountItemOld.Xpos==mountItem.Xpos && mountItemOld.Ypos==mountItem.Ypos && mountItemOld.Width==mountItem.Width
				&& mountItemOld.Height==mountItem.Height))
			{
				return;
			}
			Document? document=Documents.GetDocumentForMountItem(mountItem.MountItemNum);
			if(document!=null) {
				MoveAiDrawings(document,mountItemOld,document,mountItem,x => ImageStore.GetImageSize(x));
			}
		}

		///<summary>Whether a drawing of a mount shows, and where: the mount's own everywhere (rectangleSlot null); an image's findings only while the image is
		///in a slot, and only within the slot, as the image itself. listDocuments: the documents of listMountItems, in the same order.</summary>
		public static bool IsShownInMount(ImageDraw imageDraw,IReadOnlyList<MountItem> listMountItems,IReadOnlyList<Document?> listDocuments,out Rectangle? rectangleSlot) {
			rectangleSlot=null;
			if(imageDraw.DocNum==0) {
				return true;
			}
			for(int i=0;i<listMountItems.Count && i<listDocuments.Count;i++) {
				if(listDocuments[i]?.DocNum==imageDraw.DocNum && listMountItems[i].ItemOrder>0) {
					rectangleSlot=new Rectangle(listMountItems[i].Xpos,listMountItems[i].Ypos,listMountItems[i].Width,listMountItems[i].Height);
					return true;
				}
			}
			return false;
		}

		///<summary>True for a drawing of this image that lives in the mount's coordinates (an AI vendor's, with both DocNum and MountNum). The
		///image's own drawings (DocNum only) stay as they are; the mount's own (MountNum only) stay on the mount.</summary>
		public static bool IsImageDrawInMount(ImageDraw imageDraw,long docNum,long mountNum) {
			return imageDraw.DocNum==docNum && imageDraw.DocNum!=0 && imageDraw.MountNum==mountNum && mountNum!=0;
		}
		#endregion Drawings

		#region Plans
		///<summary>What Save as Single Image writes for one image.</summary>
		public class SinglePlan {
			///<summary>The document as it will be: MountItemNum 0, the mount's category, a description and teeth when it had none.</summary>
			public Document Document=new Document();
			///<summary>The unmounted item to delete (the image's own item when it was unmounted), or null: a slot stays, empty.</summary>
			public MountItem? MountItemToDelete;
			///<summary>The AI drawings moved to the image's own coordinates, MountNum 0 (PlanAiDrawings).</summary>
			public List<ImageDraw> ListImageDraws=new List<ImageDraw>();
			public string AuditText="";
		}

		///<summary>Save as Single Image for one image of a mount. listImageDraws: the drawings of the document (RefreshForDoc); sizeBitmap: the
		///image's own size in pixels, not turned, used only when it has AI drawings in the mount; Size.Empty when it cannot be read.</summary>
		public static SinglePlan PlanSingle(Mount mount,MountItem mountItem,Document document,string slotLabel,List<ImageDraw> listImageDraws,
			Size sizeBitmap)
		{
			SinglePlan singlePlan=new SinglePlan();
			Document documentNew=document.Copy();
			documentNew.MountItemNum=0;
			documentNew.DocCategory=mount.DocCategory;
			if(string.IsNullOrWhiteSpace(documentNew.Description)) {
				documentNew.Description=GetSingleDescription(mount.Description,slotLabel);
			}
			if(string.IsNullOrWhiteSpace(documentNew.ToothNumbers) && !string.IsNullOrWhiteSpace(mountItem.ToothNumbers)) {
				documentNew.ToothNumbers=mountItem.ToothNumbers;
			}
			singlePlan.Document=documentNew;
			if(mountItem.ItemOrder<0) {
				singlePlan.MountItemToDelete=mountItem;
			}
			singlePlan.ListImageDraws=PlanAiDrawings(listImageDraws,document,mountItem,documentNew,null,x => sizeBitmap);
			string where=mountItem.ItemOrder<0 ? "its unmounted area" : "slot "+mountItem.ItemOrder.ToString(CultureInfo.InvariantCulture);
			singlePlan.AuditText="Image taken out of "+RecordReferenceText.Of(RecordKind.Mount,mount.MountNum)+", "
				+where+", saved as a single image";
			return singlePlan;
		}

		///<summary>True when a mount emptied by Split is deleted: it has no note and no drawings of its own but a scale value. Otherwise it is
		///kept, empty.</summary>
		public static bool IsEmptiedMountDeleted(Mount mount,List<ImageDraw> listImageDrawsOfMount) {
			if(!string.IsNullOrWhiteSpace(mount.Note)) {
				return false;
			}
			return listImageDrawsOfMount.All(x => x.DocNum!=0 || x.DrawType==ImageDrawType.ScaleValue);
		}

		///<summary>The simple grid's columns for this many images: the smallest square grid, 2 images 2 x 1, 4 images 2 x 2, 6 images 3 x 2.
		///</summary>
		public static int GetGridColumnsDefault(int countImages) {
			if(countImages<=1) {
				return 1;
			}
			return (int)Math.Ceiling(Math.Sqrt(countImages));
		}

		///<summary>The slots of a simple grid: each the size of the largest image (after its rotation), its longest side at most GridSlotMax,
		///in rows of the given columns, ItemOrder 1 to N. sizeMount is the mount's size.</summary>
		public static List<MountItem> PlanGridItems(List<Size> listSizesImage,int columns,out Size sizeMount) {
			int count=Math.Max(1,listSizesImage.Count);
			columns=Math.Max(1,Math.Min(columns,count));
			int rows=(count+columns-1)/columns;
			int width=Math.Max(1,listSizesImage.Count==0 ? 1 : listSizesImage.Max(x => x.Width));
			int height=Math.Max(1,listSizesImage.Count==0 ? 1 : listSizesImage.Max(x => x.Height));
			int longest=Math.Max(width,height);
			if(longest>GridSlotMax) {
				width=Math.Max(1,(int)Math.Round((double)width*GridSlotMax/longest));
				height=Math.Max(1,(int)Math.Round((double)height*GridSlotMax/longest));
			}
			List<MountItem> listMountItems=new List<MountItem>();
			for(int i=0;i<count;i++) {
				MountItem mountItem=new MountItem();
				mountItem.ItemOrder=i+1;
				mountItem.Xpos=(i%columns)*width;
				mountItem.Ypos=(i/columns)*height;
				mountItem.Width=width;
				mountItem.Height=height;
				mountItem.ToothNumbers="";
				mountItem.TextShowing="";
				listMountItems.Add(mountItem);
			}
			sizeMount=new Size(columns*width,rows*height);
			return listMountItems;
		}

		///<summary>The size an image takes after its rotation: width and height swapped at 90 and 270 degrees.</summary>
		public static Size GetRotatedSize(Size size,float degreesRotated) {
			int degrees=((int)Math.Round(degreesRotated)%360+360)%360;
			if(degrees==90 || degrees==270) {
				return new Size(size.Height,size.Width);
			}
			return size;
		}

		///<summary>The teeth of a tooth list ("2,3,30,31", ranges "3-5" expanded), in order, without duplicates.</summary>
		public static List<string> GetTeeth(string? toothNumbers) {
			List<string> listTeeth=new List<string>();
			if(string.IsNullOrWhiteSpace(toothNumbers)) {
				return listTeeth;
			}
			foreach(string part in toothNumbers!.Split(',')) {
				string tooth=part.Trim();
				if(tooth=="") {
					continue;
				}
				string[] arrayRange=tooth.Split('-');
				if(arrayRange.Length==2 && int.TryParse(arrayRange[0],NumberStyles.None,CultureInfo.InvariantCulture,out int from)
					&& int.TryParse(arrayRange[1],NumberStyles.None,CultureInfo.InvariantCulture,out int to) && from<=to && to-from<=32)
				{
					for(int t=from;t<=to;t++) {
						string toothRange=t.ToString(CultureInfo.InvariantCulture);
						if(!listTeeth.Contains(toothRange)) {
							listTeeth.Add(toothRange);
						}
					}
					continue;
				}
				if(!listTeeth.Contains(tooth)) {
					listTeeth.Add(tooth);
				}
			}
			return listTeeth;
		}

		///<summary>The default order of the images for a layout: when slots and images have teeth, each image goes to the first empty slot whose
		///teeth include its first tooth (an FMX filled from single X-rays); the rest fill the remaining slots by the date taken, then in the
		///order selected. Returns, per slot (in ItemOrder), the index of its image in listDocuments or -1; images beyond the slots are in
		///listIdxOverflow, for the unmounted area.</summary>
		public static int[] PlanOrder(List<Document> listDocuments,List<MountItem> listSlots,bool isByTeeth,out List<int> listIdxOverflow) {
			List<MountItem> listSlotsOrdered=listSlots.Where(x => x.ItemOrder>0).OrderBy(x => x.ItemOrder).ToList();
			int[] arrayIdx=Enumerable.Repeat(-1,listSlotsOrdered.Count).ToArray();
			List<int> listIdxLeft=Enumerable.Range(0,listDocuments.Count).ToList();
			if(isByTeeth) {
				foreach(int idxDoc in listIdxLeft.ToList()) {
					List<string> listTeeth=GetTeeth(listDocuments[idxDoc].ToothNumbers);
					if(listTeeth.Count==0) {
						continue;
					}
					for(int s=0;s<listSlotsOrdered.Count;s++) {
						if(arrayIdx[s]==-1 && GetTeeth(listSlotsOrdered[s].ToothNumbers).Contains(listTeeth[0])) {
							arrayIdx[s]=idxDoc;
							listIdxLeft.Remove(idxDoc);
							break;
						}
					}
				}
			}
			listIdxLeft=listIdxLeft.OrderBy(x => listDocuments[x].DateCreated).ThenBy(x => x).ToList();
			for(int s=0;s<arrayIdx.Length && listIdxLeft.Count>0;s++) {
				if(arrayIdx[s]==-1) {
					arrayIdx[s]=listIdxLeft[0];
					listIdxLeft.RemoveAt(0);
				}
			}
			listIdxOverflow=listIdxLeft;
			return arrayIdx;
		}

		///<summary>The images per slot of a layout (null for a slot left empty), then the images beyond the slots, for the window's order list.
		///</summary>
		public static List<Document?> GetOrderBySlot(List<Document> listDocuments,List<MountItem> listSlots,bool isByTeeth) {
			int[] arrayIdx=PlanOrder(listDocuments,listSlots,isByTeeth,out List<int> listIdxOverflow);
			List<Document?> listBySlot=arrayIdx.Select(x => x==-1 ? null : listDocuments[x]).ToList();
			listBySlot.AddRange(listIdxOverflow.Select(x => (Document?)listDocuments[x]));
			return listBySlot;
		}

		///<summary>True when the order by teeth applies: the layout's slots have teeth and so does at least one image.</summary>
		public static bool IsByTeethDefault(List<Document> listDocuments,List<MountItem> listSlots) {
			return listSlots.Any(x => x.ItemOrder>0 && GetTeeth(x.ToothNumbers).Count>0) && listDocuments.Any(x => GetTeeth(x.ToothNumbers).Count>0);
		}

		///<summary>The new mount's category: the images' own when they share one, else the layout's default, else the first image category.
		///</summary>
		public static long GetGroupCategory(List<Document> listDocuments,long defNumLayoutDefault,long defNumFirst) {
			List<long> listDefNums=listDocuments.Select(x => x.DocCategory).Distinct().ToList();
			if(listDefNums.Count==1 && listDefNums[0]!=0) {
				return listDefNums[0];
			}
			if(defNumLayoutDefault!=0) {
				return defNumLayoutDefault;
			}
			return defNumFirst;
		}

		///<summary>The new mount's date: the earliest date taken of the images, so the mount sorts with them. An image without a date has none to give.</summary>
		public static DateTime GetGroupDate(List<Document> listDocuments) {
			List<DateTime> listDates=listDocuments.Select(x => x.DateCreated).Where(x => x.Year>=1880).ToList();
			return listDates.Count==0 ? DateTime.Now : listDates.Min();
		}

		///<summary>For the date that was typed: that of the images, with its time, when it is the same day or the box is empty.</summary>
		public static DateTime GetGroupDateChosen(List<Document> listDocuments,DateTime dateChosen) {
			DateTime dateImages=GetGroupDate(listDocuments);
			return dateChosen.Year<1880 || dateChosen.Date==dateImages.Date ? dateImages : dateChosen.Date;
		}

		///<summary>The image as it goes into a slot: MountItemNum, the mount's category, the slot's teeth when it has none. Its own rotation
		///and flip are kept (a definition's rotate-on-acquire is for new X-rays).</summary>
		public static Document PlanGroupDocument(Document document,MountItem mountItem,long docCategory) {
			Document documentNew=document.Copy();
			documentNew.MountItemNum=mountItem.MountItemNum;
			documentNew.DocCategory=docCategory;
			if(string.IsNullOrWhiteSpace(documentNew.ToothNumbers) && !string.IsNullOrWhiteSpace(mountItem.ToothNumbers)) {
				documentNew.ToothNumbers=mountItem.ToothNumbers;
			}
			return documentNew;
		}
		#endregion Plans

		#region Apply
		private const string TextKeptForDrawings="The empty mount was kept because it has drawings of its own.";
		private const string TextKeptForNote="The empty mount was kept because it has a note.";

		///<summary>MA-ROUTE-IMAGES: a save through the OpenPMS API: "" when it was made, else why nothing was changed.</summary>
		private static string TryRouted(Action actionSave) {
			try {
				actionSave();
				return "";
			}
			catch(Api.ApiException ex) when(ex is Api.ApiPreconditionFailedException || ex is Api.ApiDeletedElsewhereException) {
				return TextChangedElsewhere;
			}
			catch(Api.ApiException ex) {
				return ex.Message;
			}
		}

		///<summary>True when the document as read now is the one the window saw: same row stamp and same mount item.</summary>
		public static bool IsUnchanged(Document? documentNow,Document documentSeen) {
			return documentNow!=null && documentNow.MountItemNum==documentSeen.MountItemNum && documentNow.DateTStamp==documentSeen.DateTStamp;
		}

		///<summary>Save as Single Image: re-reads the document and its mount item and refuses ("" on success, else the reason) when either
		///changed. funcSizeBitmap gives the image's own pixel size, not turned, asked only when it has AI drawings in the mount.</summary>
		public static string ApplySingle(Document documentSeen,string slotLabel,Func<Document,Size> funcSizeBitmap,long mountNum=0) {
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: the API names the slot itself
				return TryRouted(() => MountSaves.TakeOut(mountNum,documentSeen,funcSizeBitmap));
			}
			Document? documentNow=Documents.GetByNum(documentSeen.DocNum,doReturnNullIfNotFound:true);
			if(!IsUnchanged(documentNow,documentSeen) || documentNow!.MountItemNum==0) {
				return TextChangedElsewhere;
			}
			MountItem? mountItem=Crud.MountItemCrud.SelectOne(documentNow.MountItemNum);
			if(mountItem==null) {
				return TextChangedElsewhere;
			}
			Mount mount=Mounts.GetByNum(mountItem.MountNum);
			if(mount.MountNum==0) {
				return TextChangedElsewhere;
			}
			List<ImageDraw> listImageDraws=ImageDraws.RefreshForDoc(documentNow.DocNum);
			Size sizeBitmap=listImageDraws.Any(x => IsImageDrawInMount(x,documentNow.DocNum,mount.MountNum)) ? funcSizeBitmap(documentNow) : Size.Empty;
			SinglePlan singlePlan=PlanSingle(mount,mountItem,documentNow,slotLabel,listImageDraws,sizeBitmap);
			WriteSingle(singlePlan,documentNow,mount.PatNum);
			return "";
		}

		///<summary>The writes of one taken-out image: its AI drawings first, then the document (it is single from then on), then its unmounted item; then
		///the audit entry. A stop after a drawing leaves it in the image's own pixels, not shown in the mount and right on the single image; the other
		///way round it would show on the single image at its place in the mount.</summary>
		private static void WriteSingle(SinglePlan singlePlan,Document documentOld,long patNum) {
			foreach(ImageDraw imageDraw in singlePlan.ListImageDraws) {
				ImageDraws.Update(imageDraw);
			}
			Documents.Update(singlePlan.Document,documentOld);
			if(singlePlan.MountItemToDelete!=null) {
				MountItems.Delete(singlePlan.MountItemToDelete);
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,patNum,singlePlan.AuditText,singlePlan.Document.DocNum,documentOld.DateTStamp);
		}

		///<summary>The result of Split into Single Images.</summary>
		public class SplitResult {
			public string Error="";
			public List<long> ListDocNums=new List<long>();
			public bool IsMountDeleted;
			///<summary>Why the emptied mount was kept, or "".</summary>
			public string KeptReason="";
		}

		///<summary>Split into Single Images: every image of the mount, unmounted ones included, in slot order, then the emptied mount deleted
		///when it holds no note and no drawings of its own (a scale value excepted). listDocumentsSeen: the mount's documents as the window saw
		///them; any difference refuses before anything is written. funcSlotLabel names a slot.</summary>
		public static SplitResult ApplySplit(Mount mountSeen,List<Document> listDocumentsSeen,Func<MountItem,string> funcSlotLabel,
			Func<Document,Size> funcSizeBitmap)
		{
			SplitResult splitResult=new SplitResult();
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				splitResult.Error=TryRouted(() => {
					splitResult.ListDocNums=MountSaves.Split(mountSeen.MountNum,listDocumentsSeen,funcSizeBitmap,out bool isMountDeleted,out string keptFor);
					splitResult.IsMountDeleted=isMountDeleted;
					splitResult.KeptReason=keptFor=="" ? "" : keptFor=="Note" ? TextKeptForNote : TextKeptForDrawings;
				});
				return splitResult;
			}
			Mount mount=Mounts.GetByNum(mountSeen.MountNum);
			if(mount.MountNum==0) {
				splitResult.Error=TextChangedElsewhere;
				return splitResult;
			}
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			Document?[] arrayDocuments=Documents.GetDocumentsForMountItems(listMountItems);
			List<Document> listDocumentsNow=arrayDocuments.Where(x => x!=null).Select(x => x!).ToList();
			if(listDocumentsNow.Count!=listDocumentsSeen.Count
				|| listDocumentsSeen.Any(x => !IsUnchanged(listDocumentsNow.Find(y => y.DocNum==x.DocNum),x)))
			{
				splitResult.Error=TextChangedElsewhere;
				return splitResult;
			}
			List<(MountItem mountItem,Document document)> listPairs=new List<(MountItem,Document)>();
			for(int i=0;i<listMountItems.Count;i++) {
				if(arrayDocuments[i]!=null) {
					listPairs.Add((listMountItems[i],arrayDocuments[i]!));
				}
			}
			listPairs=listPairs.OrderBy(x => x.mountItem.ItemOrder<0 ? int.MaxValue : x.mountItem.ItemOrder).ThenBy(x => x.mountItem.MountItemNum).ToList();
			foreach((MountItem mountItem,Document document) in listPairs) {
				List<ImageDraw> listImageDraws=ImageDraws.RefreshForDoc(document.DocNum);
				Size sizeBitmap=listImageDraws.Any(x => IsImageDrawInMount(x,document.DocNum,mount.MountNum)) ? funcSizeBitmap(document) : Size.Empty;
				SinglePlan singlePlan=PlanSingle(mount,mountItem,document,funcSlotLabel(mountItem),listImageDraws,sizeBitmap);
				WriteSingle(singlePlan,document,mount.PatNum);
				splitResult.ListDocNums.Add(document.DocNum);
			}
			List<ImageDraw> listImageDrawsMount=ImageDraws.RefreshForMount(mount.MountNum);
			if(IsEmptiedMountDeleted(mount,listImageDrawsMount)) {
				foreach(ImageDraw imageDraw in listImageDrawsMount.Where(x => x.DocNum==0)) {
					ImageDraws.Delete(imageDraw.ImageDrawNum);//its scale value
				}
				Mounts.Delete(mount);
				SecurityLogs.MakeLogEntry(EnumPermType.ImageDelete,mount.PatNum,"Mount Deleted: "+mount.Description+", emptied by Split into Single Images",
					mount.MountNum,DateTime.MinValue);
				splitResult.IsMountDeleted=true;
			}
			else {
				splitResult.KeptReason=string.IsNullOrWhiteSpace(mount.Note) ? TextKeptForDrawings : TextKeptForNote;
			}
			return splitResult;
		}

		///<summary>What Group into Mount writes: the layout (a definition or a grid), the images in slot order, the overflow.</summary>
		public class GroupRequest {
			public long PatNum;
			///<summary>The definition to copy, or null for a simple grid.</summary>
			public MountDef? MountDef;
			public int GridColumns;
			public long DocCategory;
			public string Description="";
			public DateTime DateCreated;
			///<summary>The images as the window saw them, per slot in ItemOrder (null for an empty slot).</summary>
			public List<Document?> ListDocumentsBySlot=new List<Document?>();
			///<summary>The images beyond the slots, for the unmounted area.</summary>
			public List<Document> ListDocumentsOverflow=new List<Document>();
			///<summary>Each image's own pixel size, not turned, for a grid's slots and the AI drawings; Size.Empty when it cannot be read.</summary>
			public Func<Document,Size> FuncSizeBitmap=x => new Size(1,1);
		}

		public class GroupResult {
			public string Error="";
			public long MountNum;
		}

		///<summary>Group into Mount: re-reads every image and refuses as a whole when one is gone, now in a mount, or changed; then makes the
		///mount and its items, then puts each image in its slot (and the overflow in unmounted items), its AI drawings in the mount's
		///coordinates. When an image's write fails, the mount is deleted if no image went into it.</summary>
		public static GroupResult ApplyGroup(GroupRequest groupRequest) {
			GroupResult groupResult=new GroupResult();
			List<Document> listDocumentsSeen=groupRequest.ListDocumentsBySlot.Where(x => x!=null).Select(x => x!).Concat(groupRequest.ListDocumentsOverflow).ToList();
			if(listDocumentsSeen.Count==0) {
				groupResult.Error="Select one or more single images first.";
				return groupResult;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				groupResult.Error=TryRouted(() => groupResult.MountNum=MountSaves.Group(groupRequest));
				return groupResult;
			}
			Dictionary<long,Document> dictDocumentsNow=new Dictionary<long,Document>();
			foreach(Document documentSeen in listDocumentsSeen) {
				Document? documentNow=Documents.GetByNum(documentSeen.DocNum,doReturnNullIfNotFound:true);
				if(!IsUnchanged(documentNow,documentSeen) || documentNow!.MountItemNum!=0 || documentNow.PatNum!=groupRequest.PatNum) {
					groupResult.Error=TextChangedElsewhere;
					return groupResult;
				}
				dictDocumentsNow[documentNow.DocNum]=documentNow;
			}
			Mount mount;
			List<MountItem> listSlots;
			if(groupRequest.MountDef!=null) {
				mount=Mounts.CreateMountFromDef(groupRequest.MountDef,groupRequest.PatNum,groupRequest.DocCategory);
				listSlots=MountItems.GetItemsForMount(mount.MountNum).Where(x => x.ItemOrder>0).OrderBy(x => x.ItemOrder).ToList();
				mount.DateCreated=groupRequest.DateCreated;
				mount.Description=string.IsNullOrWhiteSpace(groupRequest.Description) ? mount.Description : groupRequest.Description;
				Mounts.Update(mount);
			}
			else {
				List<Size> listSizes=groupRequest.ListDocumentsBySlot.Select(x => x==null ? new Size(1,1)
					: GetRotatedSize(groupRequest.FuncSizeBitmap(x),x.DegreesRotated)).ToList();
				listSlots=PlanGridItems(listSizes,groupRequest.GridColumns,out Size sizeMount);
				mount=new Mount();
				mount.PatNum=groupRequest.PatNum;
				mount.DocCategory=groupRequest.DocCategory;
				mount.DateCreated=groupRequest.DateCreated;
				mount.Description=string.IsNullOrWhiteSpace(groupRequest.Description) ? GridDescription : groupRequest.Description;
				mount.Note="";
				mount.Width=sizeMount.Width;
				mount.Height=sizeMount.Height;
				mount.ColorBack=Color.Black;
				mount.ColorFore=Color.White;
				mount.ColorTextBack=Color.Black;
				mount.MountNum=Mounts.Insert(mount);
				foreach(MountItem mountItem in listSlots) {
					mountItem.MountNum=mount.MountNum;
					mountItem.MountItemNum=MountItems.Insert(mountItem);
				}
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ImageCreate,groupRequest.PatNum,"Mount created by Group into Mount: "
				+RecordReferenceText.Of(RecordKind.Mount,mount.MountNum),mount.MountNum,DateTime.MinValue);
			List<(MountItem mountItem,Document document)> listPairs=new List<(MountItem,Document)>();
			List<Document> listOverflow=new List<Document>(groupRequest.ListDocumentsOverflow);
			for(int i=0;i<groupRequest.ListDocumentsBySlot.Count;i++) {
				Document? document=groupRequest.ListDocumentsBySlot[i];
				if(document==null) {
					continue;
				}
				if(i<listSlots.Count) {
					listPairs.Add((listSlots[i],dictDocumentsNow[document.DocNum]));
				}
				else {
					listOverflow.Add(document);
				}
			}
			int countPlaced=0;
			try {
				foreach(Document documentOverflow in listOverflow) {
					MountItem mountItemUnmounted=new MountItem();
					mountItemUnmounted.MountNum=mount.MountNum;
					mountItemUnmounted.ItemOrder=-1;
					Size size=groupRequest.FuncSizeBitmap(documentOverflow);
					MountItem mountItemFirst=listSlots.FirstOrDefault()??new MountItem { Width=size.Width,Height=size.Height };
					mountItemUnmounted.Width=Math.Max(1,mountItemFirst.Width);
					mountItemUnmounted.Height=Math.Max(1,mountItemFirst.Height);
					mountItemUnmounted.ToothNumbers="";
					mountItemUnmounted.TextShowing="";
					mountItemUnmounted.MountItemNum=MountItems.Insert(mountItemUnmounted);
					listPairs.Add((mountItemUnmounted,dictDocumentsNow[documentOverflow.DocNum]));
				}
				foreach((MountItem mountItem,Document documentNow) in listPairs) {
					Document documentNew=PlanGroupDocument(documentNow,mountItem,mount.DocCategory);
					Documents.Update(documentNew,documentNow);
					countPlaced++;
					//After the document: a stop in between leaves a finding that does not show in the mount and is right when the image comes out.
					MoveAiDrawings(documentNow,null,documentNew,mountItem,groupRequest.FuncSizeBitmap);
					string where=mountItem.ItemOrder<0 ? "its unmounted area" : "slot "+mountItem.ItemOrder.ToString(CultureInfo.InvariantCulture);
					SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,groupRequest.PatNum,"Image placed in "
						+RecordReferenceText.Of(RecordKind.Mount,mount.MountNum)+", "+where,documentNow.DocNum,documentNow.DateTStamp);
				}
			}
			catch(Exception) {
				if(countPlaced==0) {
					Mounts.Delete(mount);//holds nothing
				}
				throw;
			}
			groupResult.MountNum=mount.MountNum;
			return groupResult;
		}

		#region Unmount and Remount
		///<summary>Unmount: the image leaves its slot for a new unmounted item of the mount. Owner, 2026-12-22: as dragging an image between slots,
		///it needs Image Edit for the mount's date, and Signed Image Edit for a signed image. False, with the message and nothing changed, without
		///them.</summary>
		public static bool Unmount(Mount mount,MountItem mountItemSlot,Document document,bool suppressMessage=false) {
			if(!ImageSignaturePermissions.IsAuthorizedToEditMount(mount,new[] { document },suppressMessage)) {
				return false;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: throws ApiException
				MountSaves.Unmount(mount.MountNum,document,x => ImageStore.GetImageSize(x));
				return true;
			}
			MoveToUnmounted(mountItemSlot,document);
			return true;
		}

		///<summary>Remount: an unmounted image goes into a slot, and the slot's image, when there is one, becomes unmounted. The same permissions as
		///Unmount, for both images. sizeBitmap: the unmounted image's own size in pixels, for its AI drawings, which are in the mount's coordinates and
		///move with it; Size.Empty when it is not known. False, with the message and nothing changed, without the permissions.</summary>
		public static bool Remount(Mount mount,MountItem mountItemUnmounted,Document document,Size sizeBitmap,MountItem mountItemSlot,Document? documentInSlot,
			bool suppressMessage=false)
		{
			List<Document> listDocuments=new List<Document> { document };
			if(documentInSlot!=null) {
				listDocuments.Add(documentInSlot);
			}
			if(!ImageSignaturePermissions.IsAuthorizedToEditMount(mount,listDocuments,suppressMessage)) {
				return false;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: throws ApiException
				MountSaves.Remount(mount.MountNum,document,mountItemSlot,documentInSlot,x => x.DocNum==document.DocNum ? sizeBitmap : ImageStore.GetImageSize(x));
				return true;
			}
			//The image's own drawings and its scale are in its own pixels and stay as they are.
			MoveAiDrawings(document,mountItemUnmounted,document,mountItemSlot,x => sizeBitmap);
			if(documentInSlot!=null) {
				MoveToUnmounted(mountItemSlot,documentInSlot);
			}
			Document documentOld=document.Copy();
			document.MountItemNum=mountItemSlot.MountItemNum;
			Documents.Update(document,documentOld);
			MountItems.Delete(mountItemUnmounted);
			return true;
		}

		///<summary>A copy of the slot as an unmounted item, with the image in it. At the slot's own place, so its AI drawings stay right.</summary>
		private static void MoveToUnmounted(MountItem mountItemSlot,Document document) {
			MountItem mountItemUnmounted=mountItemSlot.Copy();
			mountItemUnmounted.ItemOrder=-1;
			mountItemUnmounted.MountItemNum=MountItems.Insert(mountItemUnmounted);
			Document documentOld=document.Copy();
			document.MountItemNum=mountItemUnmounted.MountItemNum;
			Documents.Update(document,documentOld);
		}
		#endregion Unmount and Remount

		#region Drop into a mount (IMG-VIEW2)
		///<summary>IMG-VIEW2 (docs/specs/imaging-viewer-enhance-and-mount-drop.md, section 2): why this image cannot be dropped into this patient's
		///mount, or "" when it can: Group into Mount's rules (a single image file, not already in a mount), and the mount's own patient.</summary>
		public static string GetDropRefusal(Document document,long patNumMount) {
			if(document.PatNum!=patNumMount) {
				return "belongs to another patient";
			}
			return GetGroupRefusal(document);
		}

		///<summary>What a drop writes, planned without the database: the image into the slot (or a new unmounted item when slot is null), and the
		///slot's image, when there is one, to a new unmounted item of the mount; both unmounted items sized as the mount's first slot.</summary>
		public class DropPlan {
			///<summary>The dropped image as it will be: in its mount item, the mount's category, the slot's teeth when it has none.</summary>
			public Document Document=new Document();
			///<summary>The unmounted item to insert for the dropped image (a drop on the unmounted area), or null.</summary>
			public MountItem? MountItemUnmountedForDropped;
			///<summary>The slot's image moved out, or null.</summary>
			public Document? DocumentMovedOut;
			///<summary>The unmounted item to insert for the slot's image, or null.</summary>
			public MountItem? MountItemUnmountedForMoved;
		}

		///<summary>A new unmounted item of the mount, the size of its first slot (as Group into Mount's overflow and the capture's extras).</summary>
		public static MountItem CreateUnmountedItem(long mountNum,List<MountItem> listMountItems) {
			MountItem? mountItemFirst=listMountItems.Where(x => x.ItemOrder>0).OrderBy(x => x.ItemOrder).FirstOrDefault();
			return new MountItem {
				MountNum=mountNum,
				ItemOrder=-1,
				Width=Math.Max(1,mountItemFirst?.Width??100),
				Height=Math.Max(1,mountItemFirst?.Height??100),
				ToothNumbers="",
				TextShowing="",
			};
		}

		///<summary>The drop's plan. mountItemSlot: the slot dropped on, or null for the mount's unmounted area; documentInSlot: the slot's image now,
		///or null. Unmounted items get their MountItemNum when inserted; the documents point at them then.</summary>
		public static DropPlan PlanDrop(Mount mount,List<MountItem> listMountItems,Document document,MountItem? mountItemSlot,Document? documentInSlot) {
			DropPlan dropPlan=new DropPlan();
			MountItem mountItemTarget;
			if(mountItemSlot==null) {
				dropPlan.MountItemUnmountedForDropped=CreateUnmountedItem(mount.MountNum,listMountItems);
				mountItemTarget=dropPlan.MountItemUnmountedForDropped;
			}
			else {
				mountItemTarget=mountItemSlot;
				if(documentInSlot!=null) {
					dropPlan.MountItemUnmountedForMoved=CreateUnmountedItem(mount.MountNum,listMountItems);
					dropPlan.DocumentMovedOut=documentInSlot.Copy();
				}
			}
			dropPlan.Document=PlanGroupDocument(document,mountItemTarget,mount.DocCategory);
			return dropPlan;
		}

		///<summary>The drop, as the user saw it: the image (single, this patient's) and the mount, the slot dropped on (0: the unmounted area) and
		///the image the slot showed (null for an empty slot or the unmounted area).</summary>
		public class DropRequest {
			public Document DocumentSeen=new Document();
			public long MountNum;
			public long MountItemNumSlot;
			public Document? DocumentInSlotSeen;
			///<summary>An image's own pixel size, not turned, asked only for an image with AI drawings (they move with it).</summary>
			public Func<Document,Size> FuncSizeBitmap=x => Size.Empty;
		}

		///<summary>The result: "" on success, else why nothing was changed; the mount item the image went into.</summary>
		public class DropResult {
			public string Error="";
			public long MountItemNum;
		}

		///<summary>Drops a single image into a mount: re-reads the image, the mount, the slot and the slot's image, and refuses as a whole when
		///any changed since the user saw them; then moves the slot's image to a new unmounted item (first, so no slot ever holds two images), then
		///puts the image in its place, each with its AI drawings, each with its audit entry. Nothing is copied or deleted.</summary>
		public static DropResult ApplyDrop(DropRequest dropRequest) {
			DropResult dropResult=new DropResult();
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				dropResult.Error=TryRouted(() => dropResult.MountItemNum=MountSaves.Drop(dropRequest.MountNum,dropRequest.DocumentSeen,dropRequest.MountItemNumSlot,
					dropRequest.DocumentInSlotSeen,dropRequest.FuncSizeBitmap));
				return dropResult;
			}
			Document? documentNow=Documents.GetByNum(dropRequest.DocumentSeen.DocNum,doReturnNullIfNotFound:true);
			Mount mount=Mounts.GetByNum(dropRequest.MountNum);
			if(!IsUnchanged(documentNow,dropRequest.DocumentSeen) || mount==null || mount.MountNum==0) {
				dropResult.Error=TextChangedElsewhere;
				return dropResult;
			}
			string refusal=GetDropRefusal(documentNow!,mount.PatNum);
			if(refusal!="") {
				dropResult.Error=refusal;
				return dropResult;
			}
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			MountItem? mountItemSlot=null;
			Document? documentInSlotNow=null;
			if(dropRequest.MountItemNumSlot!=0) {
				mountItemSlot=listMountItems.FirstOrDefault(x => x.MountItemNum==dropRequest.MountItemNumSlot && x.ItemOrder>0);
				if(mountItemSlot==null) {
					dropResult.Error=TextChangedElsewhere;
					return dropResult;
				}
				documentInSlotNow=Documents.GetDocumentForMountItem(mountItemSlot.MountItemNum);
				bool isSlotAsSeen=dropRequest.DocumentInSlotSeen==null ? documentInSlotNow==null
					: documentInSlotNow!=null && documentInSlotNow.DocNum==dropRequest.DocumentInSlotSeen.DocNum && IsUnchanged(documentInSlotNow,dropRequest.DocumentInSlotSeen);
				if(!isSlotAsSeen) {
					dropResult.Error=TextChangedElsewhere;
					return dropResult;
				}
			}
			DropPlan dropPlan=PlanDrop(mount,listMountItems,documentNow!,mountItemSlot,documentInSlotNow);
			string description=mount.Description+" (MountNum "+mount.MountNum.ToString(CultureInfo.InvariantCulture)+")";
			if(dropPlan.DocumentMovedOut!=null && dropPlan.MountItemUnmountedForMoved!=null && documentInSlotNow!=null && mountItemSlot!=null) {
				MountItem mountItemUnmounted=dropPlan.MountItemUnmountedForMoved;
				mountItemUnmounted.MountItemNum=MountItems.Insert(mountItemUnmounted);
				dropPlan.DocumentMovedOut.MountItemNum=mountItemUnmounted.MountItemNum;
				Documents.Update(dropPlan.DocumentMovedOut,documentInSlotNow);
				MoveAiDrawings(documentInSlotNow,mountItemSlot,documentInSlotNow,mountItemUnmounted,dropRequest.FuncSizeBitmap);
				SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,mount.PatNum,"Image moved from slot "+mountItemSlot.ItemOrder.ToString(CultureInfo.InvariantCulture)
					+" of mount "+description+" to its unmounted area: another image was dropped on the slot",documentInSlotNow.DocNum,documentInSlotNow.DateTStamp);
			}
			MountItem mountItemTarget=mountItemSlot??dropPlan.MountItemUnmountedForDropped!;
			if(dropPlan.MountItemUnmountedForDropped!=null) {
				mountItemTarget.MountItemNum=MountItems.Insert(mountItemTarget);
				dropPlan.Document.MountItemNum=mountItemTarget.MountItemNum;
			}
			Documents.Update(dropPlan.Document,documentNow!);
			MoveAiDrawings(documentNow!,null,dropPlan.Document,mountItemTarget,dropRequest.FuncSizeBitmap);
			string where=mountItemSlot==null ? "its unmounted area" : "slot "+mountItemSlot.ItemOrder.ToString(CultureInfo.InvariantCulture);
			SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,mount.PatNum,"Image dropped into mount "+description+", "+where,documentNow!.DocNum,documentNow.DateTStamp);
			dropResult.MountItemNum=mountItemTarget.MountItemNum;
			return dropResult;
		}
		#endregion Drop into a mount (IMG-VIEW2)

		///<summary>An AI vendor's drawing (Pearl, Better Diagnostics), which follows the image into and out of a mount; a person's own drawings
		///on a single image stay on the image.</summary>
		public static bool IsAiDrawing(ImageDraw imageDraw) {
			return imageDraw.ImageAnnotVendor!=EnumImageAnnotVendor.OpenDental;
		}
		#endregion Apply
	}
}

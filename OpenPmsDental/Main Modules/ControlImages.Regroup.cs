// This file is part of the open source dental practice management software derived from Open Dental.
// FB-2b-2 (docs/specs/fb2-blockouts-and-mounts.md, section 5): Save as Single Image, Split into Single Images and Group into Mount... in the
// Imaging module. The plans and writes are MountRegroup's; here are the permissions, the questions, the window and the refresh.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental{
	public partial class ControlImages{
		///<summary>Wires the menu items and the unmounted bar's button. Called once from the constructor.</summary>
		private void InitRegroup(){
			unmountedBar.EventSingleImage+=unmountedBar_SingleImage;
			imageSelector.FuncGroupRefusal=GetGroupRefusal;
		}

		///<summary>Wires one image display's right-click items.</summary>
		private void InitRegroupDisplay(ControlImageDisplay controlImageDisplay){
			controlImageDisplay.EventSaveAsSingleRequested+=(sender,idx) => SaveAsSingleFromSlot((ControlImageDisplay)sender,idx);
			controlImageDisplay.EventShareRequested+=(sender,e) => ShareChosen();
			controlImageDisplay.FuncMayDelete=MayEndSharing;
			controlImageDisplay.EventBeforeAfterRequested+=(sender,e) => OpenBeforeAfterOfChosen();
			controlImageDisplay.EventSplitRequested+=(sender,e) => SplitMount(((ControlImageDisplay)sender).GetMountShowing());
		}

		///<summary>The image list's two items: Split into Single Images on a mount, Group into Mount... on single images.</summary>
		private bool HandleRegroupMenu(string name){
			if(name=="SplitMount"){
				if(imageSelector.GetSelectedType()==EnumImageNodeType.Mount){
					Mount? mount=null;
					if(!ImageSaveL.TryRead(() => mount=ImageRecords.GetMount(imageSelector.GetSelectedKey(),_patient.PatNum))){
						return true;
					}
					if(mount==null){
						MsgBox.Show(this,"Mount was previously deleted.");
						FillImageSelector(keepSelection:false);
						return true;
					}
					SplitMount(mount);
				}
				return true;
			}
			if(name=="GroupIntoMount"){
				GroupIntoMount();
				return true;
			}
			return false;
		}

		private string GetGroupRefusal(List<long> listDocNums){
			foreach(long docNum in listDocNums){
				Document? document;
				try{
					document=ImageRecords.GetDocument(docNum,_patient.PatNum);
				}
				catch(ApiException ex){//READS-IMAGES
					return ControlImageDisplay.GetTextAfter(Lans.g(this,"The images cannot be regrouped now."),ex);
				}
				if(document==null){
					return Lans.g(this,"An image was deleted on another computer.");
				}
				string reason=MountRegroup.GetGroupRefusal(document);
				if(reason!=""){
					string name=string.IsNullOrWhiteSpace(document.Description) ? document.FileName : document.Description;
					return "\""+name+"\" "+Lans.g(this,reason);
				}
			}
			return "";
		}

		///<summary>The slot's label for a taken-out image's description: its photo guide label, else its teeth, else "slot N".</summary>
		private string GetSlotLabel(MountItem mountItem){
			MountItemGuide? mountItemGuide=IsReadThroughApi ? GetControlImageDisplaySelected()?.ViewShown?.GetGuide(mountItem.MountItemNum) : MountItemGuides.GetForMountItem(mountItem.MountItemNum);
			string teeth=string.IsNullOrWhiteSpace(mountItem.ToothNumbers) ? "" : Tooth.DisplayRange(mountItem.ToothNumbers);
			return MountRegroup.GetSlotLabel(mountItemGuide?.GuideLabel,teeth,mountItem.ItemOrder);
		}

		///<summary>An image's own size in pixels, not turned, read from its file, for its AI drawings and a grid's slots. Size.Empty when it cannot be read.
		///</summary>
		private Size GetImageSize(Document document){
			return ImageStore.GetImageSize(document,_patFolder);
		}

		private void SaveAsSingleFromSlot(ControlImageDisplay controlImageDisplay,int idx){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(controlImageDisplay==null || controlImageDisplay.IsDisposed || !controlImageDisplay.IsMountShowing()){
				return;
			}
			List<MountItem> listMountItems=controlImageDisplay.GetListMountItems();
			Document? document=idx>-1 && idx<listMountItems.Count ? controlImageDisplay.GetDocumentShowing(idx) : null;
			if(document==null){
				MsgBox.Show(this,"Select an image in the mount first.");
				return;
			}
			Bitmap? bitmap=controlImageDisplay.GetBitmapShowing(idx);
			Size sizeShown=bitmap==null ? Size.Empty : bitmap.Size;
			SaveAsSingle(document,listMountItems[idx],controlImageDisplay.GetMountShowing().MountNum,
				x => sizeShown.IsEmpty ? GetImageSize(x) : sizeShown);
		}

		private void unmountedBar_SingleImage(object? sender,WpfControls.UI.UnmountedObj e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(e?.Document_==null || e.MountItem_==null){
				return;
			}
			Size sizeShown=e.BitmapImage_==null ? Size.Empty : new Size(e.BitmapImage_.PixelWidth,e.BitmapImage_.PixelHeight);
			SaveAsSingle(e.Document_,e.MountItem_,e.MountItem_.MountNum,x => sizeShown.IsEmpty ? GetImageSize(x) : sizeShown);
		}

		///<summary>Save as Single Image (5.1): after the question, the image leaves its mount and is selected in the image list.</summary>
		private void SaveAsSingle(Document document,MountItem mountItem,long mountNum,Func<Document,Size> funcSize){
			if(_patient==null){
				return;
			}
			if(!ImageSignaturePermissions.IsAuthorizedToEdit(document)){
				return;
			}
			string question=mountItem.ItemOrder<0 ? "Save this image as a single image? It leaves the mount's unmounted area."
				: "Save this image as a single image? The mount keeps an empty slot.";
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,question)){
				return;
			}
			string error=MountRegroup.ApplySingle(document,GetSlotLabel(mountItem),funcSize,mountNum);
			FillImageSelector(keepSelection:false);
			if(error!=""){
				MsgBox.Show(this,error);
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mountNum));
				return;
			}
			SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mountNum));//the mount's thumbnail is made again
			WhenSelected(() => GetControlImageDisplaySelected()?.RunWhenPicturesLoaded(() => SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum))));
		}

		///<summary>Split into Single Images (5.1): every image of the mount, then the emptied mount deleted unless it has a note or drawings.
		///</summary>
		private void SplitMount(Mount mount){
			if(_patient==null || mount==null || mount.MountNum==0){
				return;
			}
			List<Document> listDocuments=new List<Document>();
			if(!ImageSaveL.TryRead(() => listDocuments=ImageRecords.GetDocumentsInMount(mount.MountNum,_patient.PatNum))){
				return;
			}
			if(listDocuments.Count==0){
				MsgBox.Show(this,"The mount holds no image.");
				return;
			}
			if(listDocuments.Any(x => !ImageSignaturePermissions.IsAuthorizedToEdit(x,suppressMessage:true))){
				ImageSignaturePermissions.IsAuthorizedToEdit(listDocuments.First(x => !ImageSignaturePermissions.IsAuthorizedToEdit(x,suppressMessage:true)));
				return;//the usual message for the first image the user may not edit
			}
			string question=Lans.g(this,"Split the mount")+" \""+mount.Description+"\" "+Lans.g(this,"into")+" "+listDocuments.Count+" "
				+Lans.g(this,"single images? An empty mount without a note or drawings of its own is then deleted.");
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,question)){
				return;
			}
			MountRegroup.SplitResult splitResult=MountRegroup.ApplySplit(mount,listDocuments,GetSlotLabel,x => GetImageSize(x));
			FillImageSelector(keepSelection:false);
			if(splitResult.Error!=""){
				MsgBox.Show(this,splitResult.Error);
				return;
			}
			if(splitResult.KeptReason!=""){
				MsgBox.Show(this,splitResult.KeptReason);
			}
			SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,splitResult.ListDocNums[0]));
		}

		///<summary>Group into Mount... (5.3): the selected single images into a new mount, laid out in FrmMountGroup.</summary>
		private void GroupIntoMount(){
			if(_patient==null){
				return;
			}
			List<long> listDocNums=imageSelector.GetSelectedMulti().Where(x => x.NodeType==EnumImageNodeType.Document).Select(x => x.PriKey).ToList();
			string refusal=listDocNums.Count==0 ? Lans.g(this,"Select one or more single images first.") : GetGroupRefusal(listDocNums);
			if(refusal!=""){
				MsgBox.Show(this,refusal);
				return;
			}
			List<Document> listDocuments=new List<Document>();
			bool hasDrawings=false;
			bool isRead=ImageSaveL.TryRead(() => {
				foreach(long docNum in listDocNums){
					Document? document=ImageRecords.GetDocument(docNum,_patient.PatNum);
					if(document!=null){
						listDocuments.Add(document);
						hasDrawings=hasDrawings || ImageRecords.GetDrawings(docNum,0,_patient.PatNum).Any(y => !MountRegroup.IsAiDrawing(y));
					}
				}
			});
			if(!isRead){
				return;
			}
			if(listDocuments.Count!=listDocNums.Count){
				MsgBox.Show(this,"An image was deleted on another computer.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)){
				return;
			}
			foreach(Document document in listDocuments){
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(document)){
					return;
				}
			}
			Dictionary<long,Size> dictSizes=new Dictionary<long,Size>();
			Func<Document,Size> funcSize=x => {
				if(!dictSizes.TryGetValue(x.DocNum,out Size size)){
					size=GetImageSize(x);
					dictSizes[x.DocNum]=size;
				}
				return size;
			};
			long patNum=_patient.PatNum;
			FrmMountGroup frmMountGroup=new FrmMountGroup(patNum,listDocuments,x => IsReadThroughApi ? ImageFiles.GetSmallPicture(x.DocNum,0,patNum,x.FileName,"","") : Documents.GetThumbnail(x,_patFolder),
				funcSize,hasDrawings);
			frmMountGroup.ShowDialog();
			if(!frmMountGroup.IsDialogOK || frmMountGroup.GroupRequestResult==null){
				return;
			}
			MountRegroup.GroupResult groupResult=MountRegroup.ApplyGroup(frmMountGroup.GroupRequestResult);
			FillImageSelector(keepSelection:false);
			if(groupResult.Error!=""){
				MsgBox.Show(this,groupResult.Error);
				return;
			}
			SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,groupResult.MountNum));//its thumbnail is made here
		}
	}
}

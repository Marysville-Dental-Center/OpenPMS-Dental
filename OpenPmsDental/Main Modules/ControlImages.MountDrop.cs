// This file is part of the open source dental practice management software derived from Open Dental.
// IMG-VIEW2 (docs/specs/imaging-viewer-enhance-and-mount-drop.md, section 2): a single image dragged from the image list onto a slot of the
// mount showing, or onto its unmounted area. The plan and the write are MountRegroup's (PlanDrop, ApplyDrop); here are the drag, the
// permissions and the refresh.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;

namespace OpenPmsDental{
	public partial class ControlImages{
		///<summary>Wires the image list's drag into the mount. Called once from the constructor.</summary>
		private void InitMountDrop(){
			imageSelector.FuncCanDragImageIntoDisplay=() => IsMountShowing();
			imageSelector.DocumentDragged+=imageSelector_DocumentDragged;
		}

		///<summary>Each move of the drag outlines the slot under the pointer; the drop puts the image there; a cancel clears the outline.</summary>
		private void imageSelector_DocumentDragged(object? sender,DocumentDragEventArgs e){
			ControlImageDisplay? controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay==null || !controlImageDisplay.IsMountShowing()){
				return;
			}
			int idxSlot=controlImageDisplay.HitTestSlotAtScreen(e.PointScreen);
			bool isOverUnmounted=idxSlot==-1 && IsOverUnmountedBar(e.PointScreen);
			if(e.IsCancelled || e.IsDropped){
				controlImageDisplay.SetDropHighlight(-1);
			}
			else{
				controlImageDisplay.SetDropHighlight(idxSlot);
				e.IsOverTarget=idxSlot>-1 || isOverUnmounted;
				return;
			}
			if(e.IsCancelled || (idxSlot==-1 && !isOverUnmounted)){
				return;//let go somewhere else: nothing happens
			}
			//After the list's mouse up has finished: the drop may ask a question.
			long docNum=e.DocNum;
			BeginInvoke(new Action(() => DropIntoMount(controlImageDisplay,docNum,idxSlot)));
		}

		///<summary>True when the point is over the mount's unmounted area under the image.</summary>
		private bool IsOverUnmountedBar(Point pointScreen){
			if(!elementHostUnmountedBar.Visible){
				return false;
			}
			return elementHostUnmountedBar.RectangleToScreen(elementHostUnmountedBar.ClientRectangle).Contains(pointScreen);
		}

		///<summary>Puts the single image docNum into the slot at idxSlot of the mount showing (-1: its unmounted area); a slot's image moves to the
		///unmounted area. Image Edit (and Signed Image Edit for a signed image) for both images, as Group into Mount asks; a stale view is refused
		///as a whole and the list refreshes. The mount stays selected, with the image in its slot.</summary>
		private void DropIntoMount(ControlImageDisplay controlImageDisplay,long docNum,int idxSlot){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(_patient==null || controlImageDisplay.IsDisposed || !controlImageDisplay.IsMountShowing()){
				return;
			}
			Mount mount=controlImageDisplay.GetMountShowing();
			Document? document=null;
			if(!ImageSaveL.TryRead(() => document=ImageRecords.GetDocument(docNum,_patient.PatNum))){
				return;
			}
			if(document==null){
				MsgBox.Show(this,"An image was deleted on another computer.");
				FillImageSelector(keepSelection:true);
				return;
			}
			string refusal=MountRegroup.GetDropRefusal(document,mount.PatNum);
			if(refusal!=""){
				string name=string.IsNullOrWhiteSpace(document.Description) ? document.FileName : document.Description;
				MsgBox.Show(this,"\""+name+"\" "+Lans.g(this,refusal));
				return;
			}
			if(!ImageSignaturePermissions.IsAuthorizedToEdit(document)){
				return;
			}
			MountItem? mountItemSlot=idxSlot>-1 ? controlImageDisplay.GetMountItemShowing(idxSlot) : null;
			Document? documentInSlot=idxSlot>-1 ? controlImageDisplay.GetDocumentShowing(idxSlot) : null;
			if(documentInSlot!=null && !ImageSignaturePermissions.IsAuthorizedToEdit(documentInSlot)){
				return;//the slot's image moves too
			}
			Dictionary<long,Size> dictSizes=new Dictionary<long,Size>();
			MountRegroup.DropRequest dropRequest=new MountRegroup.DropRequest {
				DocumentSeen=document,
				MountNum=mount.MountNum,
				MountItemNumSlot=mountItemSlot?.MountItemNum??0,
				DocumentInSlotSeen=documentInSlot,
				FuncSizeBitmap=x => {
					if(!dictSizes.TryGetValue(x.DocNum,out Size size)){
						size=GetImageSize(x);
						dictSizes[x.DocNum]=size;
					}
					return size;
				},
			};
			MountRegroup.DropResult dropResult;
			try{
				dropResult=MountRegroup.ApplyDrop(dropRequest);
			}
			catch(Exception ex){
				FriendlyException.Show(Lans.g(this,"The image could not be put into the mount."),ex);
				FillImageSelector(keepSelection:false);
				return;
			}
			FillImageSelector(keepSelection:false);
			if(dropResult.Error!=""){
				MsgBox.Show(this,dropResult.Error);
				return;
			}
			SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum));
			WhenSelected(() => {
				ControlImageDisplay? controlImageDisplayNow=GetControlImageDisplaySelected();
				int idxNow=controlImageDisplayNow?.GetIdxOfMountItem(dropResult.MountItemNum)??-1;
				if(idxNow>-1 && mountItemSlot!=null){
					controlImageDisplayNow!.SelectFromViewer(idxNow);//the image in its slot, selected as a click selects it
				}
			});
		}
	}
}

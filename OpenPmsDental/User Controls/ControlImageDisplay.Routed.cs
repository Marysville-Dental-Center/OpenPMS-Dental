// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.3 and 4.3): the saves of the images module's display. A gesture is one save through the OpenPMS API, which also moves an
// analysis service's findings and writes the security log; refused, the image goes back to how it was. Without the API the same writes as always, in their order.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class ControlImageDisplay {
		///<summary>A save of what is shown. An image or mount that somebody deleted on another computer goes from the list then.</summary>
		private bool TrySaveShown(System.Action actionSave) {
			EnumImageSaved imageSaved=ImageSaveL.Save(actionSave);
			if(imageSaved==EnumImageSaved.Gone) {
				EventFillTree?.Invoke(this,true);
			}
			return imageSaved==EnumImageSaved.Saved;
		}

		///<summary>Saves a gesture that was applied to the document shown already. documentOld: as it was before. idx: its slot, -1 for a single image; idxFrom: the slot it was
		///in before the gesture, when that is another. action: in words, for the security log. False when it was refused, and the image is as it was.</summary>
		private bool SaveGesture(Document document,Document documentOld,DocumentGesture documentGesture,int idx,string action,int idxFrom=-1) {
			bool isInMount=idx>=0;
			if(ImagesCalls.IsOn() && idxFrom>=0 && idxFrom!=idx) {//Adjust's drag into an empty slot, with its crop there
				if(TryPlaceRouted(document,documentOld,_listMountItems[idx],null,new Rectangle(document.CropX,document.CropY,document.CropW,document.CropH),idx)) {
					return true;
				}
				DocumentSaves.PutBack(document,documentOld);
				SwapShown(idxFrom,idx);
				_idxSelectedInMount=idxFrom;
				panelMain.Invalidate();
				return false;
			}
			if(ImagesCalls.IsOn()) {
				if(!TrySaveShown(() => DocumentSaves.Change(document,documentOld,documentGesture,funcGetSize:() => GetOriginalSize(document,idx)))) {
					DocumentSaves.PutBack(document,documentOld);
					ThumbnailRefresh();
					panelMain.Invalidate();
					return false;
				}
				if(documentGesture!=DocumentGesture.Adjust) {
					ImageStore.DeleteThumbnailImage(document,PatFolder);
				}
				if(isInMount) {
					_listImageDraws=ImageDraws.RefreshForMount(_mountShowing.MountNum);
				}
				return true;
			}
			Documents.Update(document,documentOld);
			if(isInMount) {
				MoveFindings(documentOld,idxFrom>=0 ? idxFrom : idx,idx);
			}
			if(documentGesture!=DocumentGesture.Adjust) {//its thumbnail stays, as always
				ImageStore.DeleteThumbnailImage(document,PatFolder);
			}
			string logText="Document Edited: "+document.FileName+(isInMount ? " within mount "+_mountShowing.Description : "")+" with category "
				+Defs.GetDef(DefCat.ImageCats,document.DocCategory).ItemName+" "+action;
			SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,PatientCur.PatNum,logText);
			ImageSignaturePermissions.LogSignedImageEdited(document,action);//24.4
			return true;
		}

		///<summary>MA-ROUTE-IMAGES: an image into another slot, whose image, if any, takes its place, in one save with the findings of both. documentOld: the image as it was
		///before; documentShown then has what is stored. idxShown: where its picture is now. False when it was refused, and nothing has changed.</summary>
		private bool TryPlaceRouted(Document documentShown,Document documentOld,MountItem mountItemTo,Document? documentInSlot,Rectangle? crop,int idxShown) {
			Document documentStored=documentOld.Copy();
			if(!TrySaveShown(() => MountSaves.MoveToSlot(_mountShowing.MountNum,documentStored,mountItemTo,documentInSlot,crop,
				x => x.DocNum==documentShown.DocNum ? GetOriginalSize(x,idxShown) : ImageStore.GetImageSize(x,PatFolder))))
			{
				return false;
			}
			DocumentSaves.PutBack(documentShown,documentStored);
			_listImageDraws=ImageDraws.RefreshForMount(_mountShowing.MountNum);
			return true;
		}

		///<summary>What two slots show, after their images changed places.</summary>
		private void SwapShown(int idx1,int idx2) {
			(_bitmapArrayShowing[idx1],_bitmapArrayShowing[idx2])=(_bitmapArrayShowing[idx2],_bitmapArrayShowing[idx1]);
			(_documentArrayShowing[idx1],_documentArrayShowing[idx2])=(_documentArrayShowing[idx2],_documentArrayShowing[idx1]);
		}

		///<summary>The mount shown, with the images in it as they are shown. False when it was refused, and all of it is still there.</summary>
		private bool TryDeleteMountRouted() {
			System.Collections.Generic.List<Document> listDocuments=new System.Collections.Generic.List<Document>();
			foreach(Document? document in _documentArrayShowing) {
				if(document!=null) {
					listDocuments.Add(document);
				}
			}
			if(!SetupListsL.TrySave(() => MountSaves.Delete(_mountShowing.MountNum,listDocuments))) {
				return false;
			}
			listDocuments.ForEach(x => ImageStore.DeleteThumbnailOfDeletedDocument(x,PatFolder));
			ImageStore.DeleteThumbnailOfDeletedMount(_mountShowing,PatFolder);
			return true;
		}

		///<summary>ImageEnhance's save. False when the user may not change the image, or, with isFailed, when it could not be saved now and the message said so.</summary>
		internal static bool TrySaveAdjust(System.Func<bool> funcSave,out bool isFailed) {
			bool isSaved=false;
			isFailed=!SetupListsL.TrySave(() => isSaved=funcSave());
			return isSaved;
		}

		///<summary>After drawings that could not be saved were given up: shows those that are stored.</summary>
		public void ReloadDrawings() {
			if(IsMountShowing()) {
				_listImageDraws=ImageDraws.RefreshForMount(_mountShowing.MountNum);
			}
			else if(GetDocumentShowing(0)!=null) {
				_listImageDraws=ImageDraws.RefreshForDoc(GetDocumentShowing(0).DocNum);
			}
			panelMain.Invalidate();
		}

		///<summary>Before crop, flip and rotation.</summary>
		private Size GetOriginalSize(Document document,int idx) {
			Bitmap? bitmap=idx>=0 ? _bitmapArrayShowing[idx] : null;
			return bitmap==null ? ImageStore.GetImageSize(document,PatFolder) : bitmap.Size;
		}

		///<summary>The teeth of an image, and of its slot when the picker's check box says so, in one save. False when it was refused.</summary>
		private bool SaveTeethRouted(Document document,MountItem? mountItem,string toothNumbersNew,bool isSlotChanged) {
			bool isSlotTeethToo=isSlotChanged && mountItem!=null && mountItem.ToothNumbers!=toothNumbersNew;
			Document documentOld=document.Copy();
			document.ToothNumbers=toothNumbersNew;
			if(!TrySaveShown(() => DocumentSaves.Change(document,documentOld,DocumentGesture.Teeth,isSlotTeethToo))) {
				DocumentSaves.PutBack(document,documentOld);
				return false;
			}
			if(isSlotTeethToo) {//EditTeeth then has nothing left to save for the slot
				mountItem!.ToothNumbers=toothNumbersNew;
			}
			return true;
		}

		///<summary>What an image that is imported into a slot gets from it.</summary>
		private static void SetSlot(Document document,MountItem mountItem) {
			document.MountItemNum=mountItem.MountItemNum;
			document.ToothNumbers=mountItem.ToothNumbers;
		}
	}
}

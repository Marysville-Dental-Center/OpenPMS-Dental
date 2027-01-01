// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.2; owner, 2026-12-22): an X-ray taken while the OpenPMS API cannot be reached. It is an unassigned capture of this computer that
// is filed by itself (WaitingCaptures); its slot shows it, and the series goes on. When it is filed, its slot has the stored image; when it is refused, the slot is empty again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using ImagingCapture.Recovery;
using ImagingCapture.Save;
using ImagingCapture.UI;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace ImagingCapture.Session {
	public sealed partial class CaptureSessionController {
		///<summary>The images of this session that wait, by their keys: a document with a negative number stands for each until it is stored.</summary>
		private readonly Dictionary<Guid,Document> _dictWaiting=new Dictionary<Guid,Document>();
		private long _docNumWaiting;

		public int CountWaiting => _dictWaiting.Count;

		///<summary>Whether the image is only on this computer yet: nothing can be done with it in the chart.</summary>
		public static bool IsStillWaiting(Document document) {
			return document!=null && document.DocNum<0;
		}

		///<summary>False when the image could not be kept as one that waits: the caller then goes on as with every failed save.</summary>
		private bool KeepWaiting(AcquiredImage image,RadiographSaveRequest request,int idxTarget,MountItem mountItemTarget,string labelExtra) {
			SetImageSidecarField(image,CaptureSidecarKeys.Waiting,"1");
			string error="";
			string path=null;
			_countQuarantineAttempts++;//the mount is not empty, as with every image that is kept
			try {
				path=_session?.QuarantineImage(image,CaptureSessionText.WaitingReason,false,out error);
			}
			catch(Exception ex) {
				error=ex.Message;
			}
			if(path==null) {
				_countQuarantineAttempts--;
				SetImageSidecarField(image,CaptureSidecarKeys.Waiting,"0");
				Log("An image that has to wait could not be kept: "+error);
				return false;
			}
			AddQuarantined(path);
			Document document=new Document { DocNum=--_docNumWaiting,PatNum=PatNum,DocCategory=request.DocCategory,DateCreated=image.ReceivedAt,ProvNum=request.ProvNum,
				Description=RadiographSavePlanner.GetDescription(labelExtra,image)??"",FileName="",ImgType=ImageType.Radiograph };
			_dictWaiting[request.CaptureKey]=document;
			bool isExtra=!IsSingleTarget && idxTarget==-1;
			if(isExtra) {
				CountExtras++;
				MountItem mountItem=MountPlacement.CreateUnmountedItem(_setup.Mount.MountNum);
				mountItem.MountItemNum=_docNumWaiting;
				MountPlacement.ApplyToDocument(document,mountItem,_setup.Mount.FlipOnAcquire);
				_mountSlots.AddUnmounted(mountItem,document);
				_listExtraDocuments.Add(document);
				LastSavedMountItem=mountItem;
			}
			else if(IsSingleTarget) {
				document.ToothNumbers=(request.Target.ToothNumbers??"").Trim();
				_listDocumentsSingle.Add(document);
				LastSavedMountItem=null;
			}
			else {
				MountPlacement.ApplyToDocument(document,mountItemTarget,_setup.Mount.FlipOnAcquire);
				LastSavedMountItem=mountItemTarget;
			}
			LastSavedImage=image;
			MakeSlotPicture(image,document);
			LastSavedDocument=document;
			if(!isExtra && !IsSingleTarget) {
				_mountSlots.SetPlaced(idxTarget,document);
				AdvanceTarget();
			}
			SetIndicator(CaptureIndicatorState.Saved,CaptureSessionText.WaitingToBeSaved+(image.IsIncomplete ? CaptureSessionText.SavedIncomplete : ""));
			NoticeText=(RadiographSavePlanner.GetIncompleteWarning(image,request.Target.GetLabel())+" "+CaptureSessionText.WaitingNotice).Trim();
			Log("Waiting to be saved ("+request.Target.GetLabel()+"): "+path);
			PlaySound(image.IsIncomplete ? CaptureSound.NotReceived : CaptureSound.Saved);
			return true;
		}

		///<summary>WaitingCaptures filed an image, or gave it to staff (document null, with why). True when it was one of this session. UI thread only.</summary>
		public bool OnWaitingSettled(Guid captureKey,CaptureFilingResult result) {
			if(!_dictWaiting.TryGetValue(captureKey,out Document document)) {
				return false;
			}
			_dictWaiting.Remove(captureKey);
			if(!result.IsDone || result.Document==null) {
				int idxEmpty=_mountSlots==null ? -1 : _mountSlots.ListDocuments.ToList().IndexOf(document);
				if(idxEmpty!=-1) {
					_mountSlots.RemoveFromSlot(idxEmpty);
				}
				NoticeText=CaptureSessionText.WaitingRefused+" "+(result.Error??"").Trim();
				Log("An image that waited was refused: "+result.Error);
				NotifyChanged();
				return true;
			}
			long docNumWaiting=document.DocNum;
			DocumentSaves.PutBack(document,result.Document);//in place: the slot, the preview and the lists show the same object
			if(_dictSlotPictures.TryGetValue(docNumWaiting,out CapturePreviewPixels pixels)) {
				_dictSlotPictures.Remove(docNumWaiting);
				_dictSlotPictures[document.DocNum]=pixels;
			}
			_listDocNums.Add(document.DocNum);
			Log("Saved after waiting: DocNum "+document.DocNum+".");
			if(_dictWaiting.Count==0 && NoticeText==CaptureSessionText.WaitingNotice) {
				NoticeText="";
			}
			NotifyChanged();
			return true;
		}

		///<summary>The slot has an image that this session did not know of: it is read, so the next image goes elsewhere.</summary>
		private void FillSlotFromStore(int idx,MountItem mountItem) {
			try {
				Document document=_services.Store.GetDocumentsForMountItems(new List<MountItem> { mountItem }).FirstOrDefault();
				if(document!=null) {
					_mountSlots.SetPlaced(idx,document);
					AdvanceTarget();
				}
			}
			catch(Exception ex) {
				Log("The slot "+MountPlacement.GetSlotLabel(mountItem)+" could not be read again: "+ex.Message);
			}
		}
	}
}

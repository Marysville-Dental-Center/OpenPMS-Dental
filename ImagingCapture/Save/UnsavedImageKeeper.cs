// BUGS-IMAGES 25 (docs/specs/api-images-forms.md, section 9): a photo of the Video window and an X-ray of the plain Mount/Acquire loop whose save
// failed are kept on this computer, as the camera session and the capture session keep theirs, instead of being dropped after a message.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using ImagingCapture.Photo;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace ImagingCapture.Save {
	///<summary>Saves one image as before, and keeps it when that fails. How an image is stored is the caller's save, unchanged; where the image was
	///going is asked only when that save failed. The caller still owns the bitmap.</summary>
	public static class UnsavedImageKeeper {
		public delegate string KeepXray(Bitmap bitmap,CaptureUnsaved captureUnsaved,out string error);

		///<summary>The saved document; or null, and message says why and where the photo is kept: Camera, Unsaved photos files it. folder: null for
		///the program's own.</summary>
		public static Document SavePhoto(Bitmap bitmap,Func<Document> funcSave,Func<PhotoUnsaved> funcPhotoUnsaved,out string message,string folder=null) {
			message="";
			try {
				return funcSave();
			}
			catch(Exception ex) {
				PhotoUnsaved photoUnsaved=funcPhotoUnsaved();
				photoUnsaved.Reason=ex.Message;
				string error;
				string path=folder==null ? PhotoQuarantine.Write(bitmap,photoUnsaved,out error) : PhotoQuarantine.WriteToFolder(folder,bitmap,photoUnsaved,out error);
				message=path==null
					? "The photo could not be saved: "+ex.Message+"\r\nIt could not be kept on this computer either: "+error
					: "The photo could not be saved: "+ex.Message+"\r\nIt is kept on this computer; Camera, Unsaved photos files it later.";
				return null;
			}
		}

		#region MA-ROUTE-IMAGES
		private const string _waitingText="\r\nIt is kept on this computer, and is saved by itself when the server is back. Please stay signed in on this computer until then.";

		///<summary>A photo of the Video window through the OpenPMS API: into the slot photoUnsaved names, or as a single image. Null when it was not saved: message says why, and
		///that it is kept on this computer. folder: null for the program's own.</summary>
		public static CaptureFiled FilePhoto(Bitmap bitmap,PhotoUnsaved photoUnsaved,out string message,string folder=null) {
			message="";
			photoUnsaved.CaptureKey=Guid.NewGuid();
			photoUnsaved.TakenByUserNum=Security.CurUser?.UserNum??0;
			CaptureToFile captureToFile=new CaptureToFile { CaptureKey=photoUnsaved.CaptureKey,PatNum=photoUnsaved.PatNum,MountNum=photoUnsaved.MountNum,
				MountItemNum=photoUnsaved.MountItemNum,DateCreated=photoUnsaved.DateTimeTaken,ImgType=ImageType.Photo,ToothNumbers=photoUnsaved.ToothNumbers??"" };
			try {
				captureToFile.ListImages.Add(new CaptureImage { File=ImageFile.Of(PhotoSaver.ToFile(bitmap,"image/jpeg")),Extension=".jpg",DocCategory=photoUnsaved.CategoryDefNum });
				CaptureFiled captureFiled=FileOrBeside(captureToFile);
				message=Recovery.CaptureRecoveryText.GetMergedText(captureToFile.PatNum,captureFiled);//saved, and not in the chart that the window shows
				return captureFiled;
			}
			catch(Exception ex) {//whatever it is, the photo has no other copy
				photoUnsaved.Reason=ex.Message;
				photoUnsaved.IsWaiting=ex is ApiException apiException && CaptureSaves.IsToWait(apiException) && photoUnsaved.TakenByUserNum!=0;
				string error;
				string path=folder==null ? PhotoQuarantine.Write(bitmap,photoUnsaved,out error) : PhotoQuarantine.WriteToFolder(folder,bitmap,photoUnsaved,out error);
				message="The photo could not be saved: "+ex.Message+(path==null ? "\r\nIt could not be kept on this computer either: "+error
					: photoUnsaved.IsWaiting ? _waitingText : "\r\nIt is kept on this computer; Camera, Unsaved photos files it later.");
				return null;
			}
		}

		///<summary>An X-ray of the plain Mount/Acquire loop through the OpenPMS API, as SaveXray and what the module did after it: into its slot, unmounted when the mount has
		///none left, or as a single image.</summary>
		public static CaptureFiled FileXray(Bitmap bitmap,CaptureUnsaved captureUnsaved,out string message,KeepXray keepXray=null) {
			message="";
			captureUnsaved.CaptureKey=Guid.NewGuid();
			captureUnsaved.TakenByUserNum=Security.CurUser?.UserNum??0;
			CaptureToFile captureToFile=new CaptureToFile { CaptureKey=captureUnsaved.CaptureKey,PatNum=captureUnsaved.PatNum,MountNum=captureUnsaved.MountNum,
				MountItemNum=captureUnsaved.MountItemNum,IsExtra=captureUnsaved.MountNum!=0 && captureUnsaved.MountItemNum==0,DateCreated=DateTime.Now,PrintHeading=true,
				ToothNumbers=captureUnsaved.ToothNumbers??"",ImagingDeviceNum=captureUnsaved.ImagingDeviceNum };
			try {
				captureToFile.ListImages.Add(new CaptureImage { File=ImageFile.Of(PhotoSaver.ToFile(bitmap,"image/tiff")),Extension=".tif",DocCategory=captureUnsaved.DocCategory });
				CaptureFiled captureFiled=FileOrBeside(captureToFile);
				message=Recovery.CaptureRecoveryText.GetMergedText(captureToFile.PatNum,captureFiled);//saved, and not in the chart that the window shows
				return captureFiled;
			}
			catch(Exception ex) {
				captureUnsaved.Reason=ex.Message;
				captureUnsaved.IsWaiting=ex is ApiException apiException && CaptureSaves.IsToWait(apiException) && captureUnsaved.TakenByUserNum!=0;
				string error;
				string path=(keepXray??CaptureQuarantine.Keep)(bitmap,captureUnsaved,out error);
				message="The X-ray could not be saved: "+ex.Message+(path==null ? "\r\nIt could not be kept in Unassigned captures either: "+error
					: captureUnsaved.IsWaiting ? _waitingText : "\r\nIt is kept on this computer. File it from Unassigned captures, in Setup, Imaging, Devices.");
				return null;
			}
		}

		///<summary>Into its slot, or when that was filled meanwhile beside its image, unmounted.</summary>
		private static CaptureFiled FileOrBeside(CaptureToFile captureToFile) {
			try {
				return CaptureSaves.File(captureToFile);
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code=="slot_taken" && !captureToFile.IsExtra) {
				captureToFile.IsExtra=true;
				return CaptureSaves.File(captureToFile);
			}
		}
		#endregion MA-ROUTE-IMAGES

		///<summary>An X-ray of the plain Mount/Acquire loop that came when the window did not show its patient any more, or somebody else or nobody was signed in (AcquireStart.IsSame): for the patient of the
		///start in any case. Who took it is still signed in: it is filed. Else it is kept on this computer with its patient, and through the OpenPMS API it is filed by itself once who took it signs in here
		///again: nothing is filed in the name of somebody else. userNumNow: 0 for nobody. funcSaveDirect: the save without the API. False: it could not be kept either. message always says what became of it.</summary>
		public static bool SaveForStart(Bitmap bitmap,AcquireStart acquireStart,long imagingDeviceNum,string source,long userNumNow,bool isRouted,Func<Document> funcSaveDirect,out string message,
			KeepXray keepXray=null)
		{
			CaptureUnsaved captureUnsaved=acquireStart.MakeUnsaved(imagingDeviceNum,source);
			bool isKept=false;
			string Keep(Bitmap bitmapToKeep,CaptureUnsaved captureToKeep,out string errorKeep) {
				string pathKept=(keepXray??CaptureQuarantine.Keep)(bitmapToKeep,captureToKeep,out errorKeep);
				isKept=pathKept!=null;
				return pathKept;
			}
			if(userNumNow!=0 && userNumNow==acquireStart.UserNum) {
				Document document=isRouted ? FileXray(bitmap,captureUnsaved,out message,Keep)?.Document : SaveXray(bitmap,funcSaveDirect,() => captureUnsaved,out message,Keep);
				if(document!=null && message=="") {
					message="The X-ray came when another patient or mount was shown. It is in the images of "+acquireStart.PatientName+", of whom it was taken.";
				}
				return document!=null || isKept;
			}
			captureUnsaved.Reason="Who took it was not signed in any more when it came.";
			if(isRouted) {
				captureUnsaved.CaptureKey=Guid.NewGuid();
				captureUnsaved.IsWaiting=acquireStart.UserNum!=0;
			}
			string path=Keep(bitmap,captureUnsaved,out string error);
			message="An X-ray came after the person who took it had signed out. "+(path==null ? "It could not be kept in Unassigned captures: "+error
				: captureUnsaved.IsWaiting ? "It is kept on this computer with its patient, and is saved by itself when that person signs in here again."
				: "It is kept on this computer with its patient. File it from Unassigned captures, in Setup, Imaging, Devices.");
			return path!=null;
		}

		///<summary>The saved document; or null, and message says why and where the X-ray is kept: Unassigned captures assigns it. keepXray: null for
		///the program's own (CaptureQuarantine.Keep).</summary>
		public static Document SaveXray(Bitmap bitmap,Func<Document> funcSave,Func<CaptureUnsaved> funcCaptureUnsaved,out string message,KeepXray keepXray=null) {
			message="";
			try {
				return funcSave();
			}
			catch(Exception ex) {
				CaptureUnsaved captureUnsaved=funcCaptureUnsaved();
				captureUnsaved.Reason=ex.Message;
				string error;
				string path=(keepXray??CaptureQuarantine.Keep)(bitmap,captureUnsaved,out error);
				message=path==null
					? "The X-ray could not be saved: "+ex.Message+"\r\nIt could not be kept in Unassigned captures either: "+error
					: "The X-ray could not be saved: "+ex.Message+"\r\nIt is kept on this computer. File it from Unassigned captures, in Setup, Imaging, Devices.";
				return null;
			}
		}
	}
}

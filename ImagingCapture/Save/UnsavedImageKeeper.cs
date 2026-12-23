// BUGS-IMAGES 25 (docs/specs/api-images-forms.md, section 9): a photo of the Video window and an X-ray of the plain Mount/Acquire loop whose save
// failed are kept on this computer, as the camera session and the capture session keep theirs, instead of being dropped after a message.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using ImagingCapture.Photo;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;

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
					: "The X-ray could not be saved: "+ex.Message+"\r\nIt is kept on this computer. File it from Unassigned captures, in Setup, Imaging Devices.";
				return null;
			}
		}
	}
}

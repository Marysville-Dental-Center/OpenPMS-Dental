// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.2): the key an image is filed by through the OpenPMS API. It is made of what every copy of the image says of it (the session's
// GUID, the enable and the image's place in it), so the image as it arrives, its unassigned capture and its journal copy have the same one, and none of them is filed beside another.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Globalization;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace ImagingCapture.Save {
	public static class CaptureKeys {
		public static Guid Of(Guid sessionGuid,AcquiredImage image) {
			return Of(sessionGuid,image.EnableId.ToString(CultureInfo.InvariantCulture),image.IndexInEnable.ToString(CultureInfo.InvariantCulture));
		}

		///<summary>Of a file on this computer. One that names neither its session nor a key, from before there were keys, has its content and its time.</summary>
		public static Guid Of(CaptureFileEntry entry) {
			if(Guid.TryParse(entry.Get(CaptureSidecarKeys.CaptureKey),out Guid captureKey)) {
				return captureKey;
			}
			if(entry.SessionGuid!=null && entry.Get("EnableId")!="") {
				return Of(entry.SessionGuid.Value,entry.Get("EnableId"),entry.Get(CaptureSidecarKeys.IndexInEnable));
			}
			return CaptureSaves.MakeKey("file",entry.Sha256=="" ? entry.FileName : entry.Sha256,entry.ReceivedAt.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture));
		}

		private static Guid Of(Guid sessionGuid,string enableId,string indexInEnable) {
			return CaptureSaves.MakeKey("session",sessionGuid.ToString("D"),enableId,indexInEnable);
		}
	}
}

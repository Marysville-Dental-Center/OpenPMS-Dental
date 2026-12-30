// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md, "An image that was taken is never lost"): an X-ray of the plain Mount/Acquire loop that comes after a log-off, or when the module shows somebody else.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Windows.Forms;
using ImagingCapture.Save;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class ControlImages {
		private AcquireStart MakeAcquireStart() {
			return new AcquireStart(_patient,Security.CurUser?.UserNum??0,IsMountShowing() ? GetMountShowing().MountNum : 0,GetCategoryForPlace());
		}

		private bool IsAcquireStartShown(AcquireStart acquireStart) {
			return acquireStart.IsSame(_patient?.PatNum??0,IsMountShowing() ? GetMountShowing().MountNum : 0,Security.CurUser?.UserNum??0);
		}

		///<summary>For the patient of the start: filed when who took it is still signed in, else kept on this computer until they are again. Disposes the bitmap.</summary>
		private void SaveForAcquireStart(Bitmap bitmap,ImagingDevice imagingDevice,AcquireStart acquireStart) {
			bool isSafe=UnsavedImageKeeper.SaveForStart(bitmap,acquireStart,imagingDevice.ImagingDeviceNum,imagingDevice.TwainName,Security.CurUser?.UserNum??0,ImagesCalls.IsOn(),
				() => ImageStore.Import(bitmap,acquireStart.DocCategory,ImageType.Radiograph,Patients.GetPat(acquireStart.PatNum),mimeType:"image/tiff",doPrintHeading:true),out string message);
			bitmap.Dispose();
			if(isSafe && _patient?.PatNum==acquireStart.PatNum) {
				FillImageSelector(true);
			}
			if(isSafe && Security.CurUser==null) {
				return;//no question over the sign-in: whoever signs in next is told of the images that wait (ImagesWaitingL)
			}
			if(acquireStart.IsNew(message)) {
				MessageBox.Show(message);
			}
		}
	}
}

// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md, "An image that was taken is never lost"): of whom and by whom an X-ray of the plain Mount/Acquire loop is taken, as it was when the loop began. The sensor's
// software can wait for minutes. An automatic log-off or a Windows lock meanwhile leaves the Imaging module without a patient, and somebody else may be signed in when the image comes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Save {
	///<summary>One run of the plain Mount/Acquire loop.</summary>
	public sealed class AcquireStart {
		private readonly HashSet<string> _hashSetMessagesShown=new HashSet<string>();
		public long PatNum { get; }
		public string PatientName { get; }
		///<summary>Who took it.</summary>
		public long UserNum { get; }
		///<summary>0 for a single image.</summary>
		public long MountNum { get; }
		public long DocCategory { get; }

		public AcquireStart(Patient patient,long userNum,long mountNum,long docCategory) {
			PatNum=patient.PatNum;
			PatientName=patient.GetNameLF();
			UserNum=userNum;
			MountNum=mountNum;
			DocCategory=docCategory;
		}

		///<summary>Whether the module still shows whom the images are of, and the same person is signed in. 0: nobody, or no mount.</summary>
		public bool IsSame(long patNumShown,long mountNumShown,long userNumNow) {
			return patNumShown==PatNum && userNumNow==UserNum && (MountNum==0 || mountNumShown==MountNum);
		}

		///<summary>For an image that comes when that is not so any more: beside the images of its mount, as nobody can say which slot was meant, or a single image.</summary>
		public CaptureUnsaved MakeUnsaved(long imagingDeviceNum,string source) {
			return new CaptureUnsaved { PatNum=PatNum,PatientName=PatientName,MountNum=MountNum,DocCategory=DocCategory,ImagingDeviceNum=imagingDeviceNum,Source=source??"",
				Slot=MountNum==0 ? "Single image" : "Unmounted",TakenByUserNum=UserNum };
		}

		///<summary>A series says the same once.</summary>
		public bool IsNew(string message) {
			return _hashSetMessagesShown.Add(message);
		}
	}
}

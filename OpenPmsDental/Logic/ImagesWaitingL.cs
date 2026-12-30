// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md): tells whoever signs out or in, and the server, of the images on this computer that are not in the patients' charts (ImageNotInChart).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using ImagingCapture.Recovery;
using ImagingDeviceManager.Capture;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SetupLists;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public static class ImagesWaitingL {
		///<summary>False when images of this user wait and the user stays for them.</summary>
		public static bool MaySignOut() {
			List<ImageNotInChart>? listImages=TryList();
			string text=listImages==null || Security.CurUser==null ? "" : new ImagesNotInChartText(listImages,Security.CurUser.UserNum).GetSignOut();
			return text=="" || MsgBox.Show(MsgBoxButtons.YesNo,text);
		}

		///<summary>Looks behind the screen, so that nobody waits for it.</summary>
		public static async void TellAtSignIn(Form owner) {
			long userNum=Security.CurUser?.UserNum??0;
			if(userNum==0 || !ImagesCalls.IsOn()) {
				return;
			}
			List<ImageNotInChart>? listImages=await Task.Run(TryList);
			string text=listImages==null ? "" : new ImagesNotInChartText(listImages,userNum).GetSignIn();
			if(text!="" && !owner.IsDisposed && Security.CurUser?.UserNum==userNum) {
				MsgBox.Show(text);
			}
		}

		///<summary>For the computer's heartbeat, also while nobody is signed in. Null: nothing is said of them.</summary>
		public static RecordComputerHeartbeatRequestImagesNotTaken? GetForHeartbeat(ImagesNotTakenCounter imagesNotTakenCounter) {
			if(ApiConnection.GetCapabilities() is SystemCapabilities systemCapabilities) {
				imagesNotTakenCounter.IsServed=ApiWorkstations.IsImagesNotTakenServed(systemCapabilities);
			}
			if(!imagesNotTakenCounter.IsServed) {
				return null;
			}
			List<ImageNotInChart>? listImages=TryList();
			return listImages==null ? null : imagesNotTakenCounter.Make(listImages);
		}

		///<summary>Null when this build doesn't save images through the server, or the folders cannot be read.</summary>
		private static List<ImageNotInChart>? TryList() {
			if(!ImagesCalls.IsOn()) {
				return null;
			}
			try {
				return ImageNotInChart.List(CaptureFileStore.CreateDefault());
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("MA-ROUTE-IMAGES: the images that wait could not be counted: "+ex.GetType().Name);
				return null;
			}
		}
	}
}

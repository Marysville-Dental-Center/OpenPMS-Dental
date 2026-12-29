// READS-FILES (docs/specs/api-practice-files.md): the practice's files in the windows: what shows while the server is asked for one, and a new file that comes from this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public static class PracticeFilesL {
		///<summary>PracticeFiles.ActionWait of the program: on a window's thread the call runs beside it, behind a progress window. Elsewhere it runs where it is.</summary>
		public static void Wait(Action action) {
			if(!Application.MessageLoop) {
				action();
				return;
			}
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			ProgressWin progressWin=new ProgressWin { ShowCancelButton=false,StartingMessage=Lan.g("PracticeFiles","Getting the practice's files..."),
				StopNotAllowedMessage=Lan.g("PracticeFiles","This takes a moment. Please wait.") };
			progressWin.ActionMain=() => {
				try {
					action();
				}
				catch(Exception ex) {//thrown below as it is: ProgressWin would throw the inner one in its place
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			};
			progressWin.ShowDialog();
			exceptionDispatchInfo?.Throw();
		}

		///<summary>Stores a file of this computer under that name. False: another file has the name. Throws ApiException, and what opening the file throws.</summary>
		public static bool TryUpload(PracticeFolder practiceFolder,string name,string pathLocal) {
			try {
				PracticeFiles.Upload(practiceFolder,name,File.ReadAllBytes(pathLocal));
				return true;
			}
			catch(ApiException ex) when(PracticeFiles.IsNameInUse(ex)) {
				return false;
			}
		}
	}
}

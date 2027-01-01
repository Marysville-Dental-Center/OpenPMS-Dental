// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md): Import Automatically, a file of the watched folder that is stored in the patient's images leaves the folder, or is not taken once more.
// It runs for the patient for whom Start was pressed, and ends with them: when another patient is chosen, the module is left, or the user logs off.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class ControlImages {
		///<summary>Files that were imported and could not be deleted, with the time of their last change: Windows can report a file twice. A file saved anew under the same name is another one.</summary>
		private readonly HashSet<string> _hashSetImportedLeft=new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		///<summary>Stores one file for the patient who is shown. A field for the tests, which have no database.</summary>
		private Func<string,Document> _funcImportAutoSave;

		private Document ImportAutoSave(string path) {
			return ImagesCalls.IsOn() ? ImportIntoMountRouted(path) : ImageStore.Import(path,GetCategoryForPlace(),_patient);
		}

		///<summary>Whether it still runs, and its patient is the one who is shown.</summary>
		private bool IsImportAutoFor(FolderImport folderImport) {
			return !IsDisposed && folderImport==_folderImport && folderImport.IsRunning && _patient?.PatNum==folderImport.PatNum;
		}

		///<summary>Stops it when it runs, and closes its panel.</summary>
		private void ImportAutoEnd(string text) {
			FolderImport? folderImport=_folderImport;
			_folderImport=null;
			folderImport?.End(text);
			if(folderImport==null && !panelImportAuto.Visible) {
				return;
			}
			panelImportAuto.Visible=false;
			_isAcquiring=false;
			SetUnmountedBarVisibility();
			LayoutControls();
		}

		///<summary>Also from a thread of Windows.</summary>
		private void ImportAutoPost(Action action) {
			try {
				if(IsHandleCreated && !IsDisposed) {
					BeginInvoke(action);
				}
			}
			catch(InvalidOperationException) {
				//The window went away in between: the file stays in the folder.
			}
		}

		private void ImportAutoLate(string text,List<string> listPaths) {
			if(IsDisposed || Security.CurUser==null) {
				return;//logged off: nobody is there to read it, and the files are still in the folder
			}
			MessageBox.Show(Lan.g(this,text)+" "+(listPaths.Count==1 ? Lan.g(this,"This file was not imported, and is still in the folder:") : Lan.g(this,"These files were not imported, and are still in the folder:"))
				+"\r\n"+FolderImport.GetTextOfPaths(listPaths));
		}

		private static string MakeKeyOfFile(string path) {
			return path+"|"+File.GetLastWriteTimeUtc(path).Ticks;
		}

		private bool IsImportedAlready(string path) {
			return _hashSetImportedLeft.Contains(MakeKeyOfFile(path));
		}

		///<summary>After the file was stored. One that cannot be deleted is said, since it would be imported again after the next start.</summary>
		private void DeleteImportedFile(string path) {
			try {
				File.Delete(path);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				_hashSetImportedLeft.Add(MakeKeyOfFile(path));
				MessageBox.Show(Lan.g(this,"This file was imported, but it could not be deleted from the folder. Please delete it, so that it is not imported again:")+"\r\n"+path+"\r\n\r\n"+ex.Message);
			}
		}
	}
}

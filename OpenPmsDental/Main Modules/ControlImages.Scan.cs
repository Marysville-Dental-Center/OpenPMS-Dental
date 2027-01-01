// A scan takes as long as the scanner and its window do, and the program's other windows stay open meanwhile: it is the patient's for whom Scan was pressed, in the category that was chosen then, whoever is
// chosen when the pages are there. A page that can't be saved is kept in a file, as the pages of Scan Multi-Page are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class ControlImages {
		///<summary>Stores the file of a scan, and a scanned page. Fields for the tests, which have no database.</summary>
		private Func<string,long,Patient,Document> _funcScanSave;
		private Func<Bitmap,long,ImageType,Patient,Document> _funcScanSavePage;

		///<summary>False while nobody is chosen yet: the next patient is on the way.</summary>
		private bool TryBeginScan(out Patient patient,out long defNumCategory) {
			patient=_patient!;
			defNumCategory=0;
			if(_patient==null || IsHoldingCommands) {
				return false;
			}
			defNumCategory=GetCurrentCategory();
			return true;
		}

		///<summary>Null when it could not be saved: the message says why, and where the page is.</summary>
		private Document? SaveScan(Bitmap bitmap,ImageType imageType,Patient patient,long defNumCategory) {
			try {
				return _funcScanSavePage(bitmap,defNumCategory,imageType,patient);
			}
			catch(Exception ex) {//whatever it is, the page has no other copy
				Cursor=Cursors.Default;
				string text=Lan.g(this,"Unable to save document")+": "+ex.Message+"\r\n\r\n"+Lan.g(this,"It was scanned for")+" "+patient.GetNameLF()+". ";
				try {
					string path=PrefC.GetRandomTempFile(".png");
					PictureFile.Save(bitmap,path,ImageFormat.Png);
					text+=Lan.g(this,"The scanned page stays on this computer until the program is closed. Import it from:")+"\r\n"+path;
				}
				catch(Exception exKeep) {
					text+=Lan.g(this,"It could not be kept in a file either")+": "+exKeep.Message+"\r\n"+Lan.g(this,"It may still be on the clipboard.");
				}
				MessageBox.Show(text);
				return null;
			}
		}

		///<summary>After its pages were saved.</summary>
		private static void DeleteScanFile(string path) {
			ImageStore.TryDeleteFile(path,actInUseException:x => MsgBox.Show(x));
		}

		///<summary>Whether the patient of a scan that was saved is still the one who is shown. If not, it says whose images it went to.</summary>
		private bool IsScanShown(Patient patient) {
			if(!IsDisposed && !IsHoldingCommands && _patient?.PatNum==patient.PatNum) {
				return true;
			}
			if(!IsDisposed && Security.CurUser!=null) {
				MessageBox.Show(Lan.g(this,"Another patient was chosen during the scan. It was saved in the images of")+" "+patient.GetNameLF()+", "+Lan.g(this,"for whom it was started."));
			}
			return false;
		}
	}
}

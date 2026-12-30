// READS-FORMS (docs/port-notes/READS-FORMS.md, section 10): the patient's exam sheets through the OpenPMS API: the list in one question, and the first page of the one that is chosen, read in the background.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormExamSheets {
		private static bool IsReadThroughApi => PatientFormsReads.IsOn;
		///<summary>Of every type, without their fields; null while they have to be asked for.</summary>
		private List<Sheet>? _listSheetsRead;
		private Bitmap? _bitmapPreview;
		private int _countPreviews;

		///<summary>What is not here yet is read under the progress window. None when there is no answer, which the user was told; the next choice asks again.</summary>
		private List<Sheet> Reads_GetSheets(long sheetDefNum) {
			if(_listSheetsRead==null) {
				ApiListWindow.TryRead(this,() => _listSheetsRead=FormReads.GetExamSheets(PatNum));
			}
			return (_listSheetsRead??new List<Sheet>()).FindAll(x => sheetDefNum==-1 || x.SheetDefNum==sheetDefNum);
		}

		///<summary>The page is drawn once: its signatures need this thread, and a picture on it is asked for.</summary>
		private async void Reads_ShowPreview() {
			int count=++_countPreviews;
			Reads_SetPreview(null);
			if(gridMain.GetSelectedIndex()==-1) {
				return;
			}
			long sheetNum=gridMain.SelectedTag<Sheet>().SheetNum;
			try {
				Sheet? sheet=await Task.Run(() => Sheets.GetSheet(sheetNum));
				if(sheet==null || count!=_countPreviews || IsDisposed) {
					return;
				}
				Bitmap bitmap=new Bitmap(Math.Max(1,sheet.WidthPage),Math.Max(1,sheet.HeightPage));
				using(Graphics g=Graphics.FromImage(bitmap)) {
					g.Clear(Color.White);
					new SheetPrintingJob().DrawSheetFirstPage(g,sheet);
				}
				Reads_SetPreview(bitmap);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the list is there, and the sheet can be opened, which says why
				ApiLog.Write("Exam Sheets: the page of sheet "+sheetNum+" could not be shown: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
			}
		}

		private void Reads_SetPreview(Bitmap? bitmap) {
			_bitmapPreview?.Dispose();
			_bitmapPreview=bitmap;
			panelSheetPreview.Invalidate();
		}

		///<summary>As large as fits, with its proportions, and a line around it.</summary>
		private void Reads_PaintPreview(Graphics g) {
			if(_bitmapPreview==null) {
				return;
			}
			float scale=Math.Min((panelSheetPreview.Width-1)/(float)_bitmapPreview.Width,(panelSheetPreview.Height-1)/(float)_bitmapPreview.Height);
			if(scale<=0) {
				return;
			}
			g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
			g.DrawImage(_bitmapPreview,0,0,_bitmapPreview.Width*scale,_bitmapPreview.Height*scale);
			g.DrawRectangle(Pens.Gray,0,0,_bitmapPreview.Width*scale,_bitmapPreview.Height*scale);
		}
	}
}

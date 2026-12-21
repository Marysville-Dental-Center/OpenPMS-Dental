// GRID-RESIZE-2 (docs/specs/grid-column-resize.md, section 6): the gallery of every list's resizable columns, the WinForms grid. A GridOD
// with the Account module's columns and made-up rows, drawn as the program draws it (never shown) at 100% and 150%: "resized", Description
// fitted by a double-click on its edge and Patient dragged 30 wider; "wider", every column fitted and Description then dragged 300 wider
// (wider than the list: the horizontal scroll bar). Opt-in: OPMS_GRIDRESIZE2_GALLERY names the folder; each state's before picture
// (before/) is the list as it opens, which no sized column changes, and its after picture (after/) the list resized. Fictional data only.
// The WPF part: tests/OpenPmsApiTests/GridResizeWpfGallery.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace UiRefreshTests {
	[TestClass]
	public class GridResizeGallery {
		public const string VARIABLE_FOLDER="OPMS_GRIDRESIZE2_GALLERY";

		[TestMethod]
		public void Gallery_GridOD_ResizedColumns_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: set "+VARIABLE_FOLDER+" to a folder.");
			}
			Directory.CreateDirectory(Path.Combine(folder!,"before"));
			Directory.CreateDirectory(Path.Combine(folder!,"after"));
			IconRendererTests.RunSta(() => {
				foreach(string state in new[] { "resized","wider" }) {
					foreach(float scale in new[] { 1f,1.5f }) {
						string name="gridresize-account-"+state+"-"+(int)Math.Round(scale*100)+".png";
						Draw(state,scale,isResized:false,Path.Combine(folder!,"before",name));
						Draw(state,scale,isResized:true,Path.Combine(folder!,"after",name));
					}
				}
			});
		}

		private static void Draw(string state,float scale,bool isResized,string path) {
			using Form form=new Form();
			GridOD gridOD=new GridOD();
			gridOD.TranslationName="";
			gridOD.Title="Account";
			form.Controls.Add(gridOD);
			DesignSheetWindows.CreateHandles(form);
			gridOD.SetScaleAndZoom(scale,1f);
			gridOD.Bounds=new Rectangle(0,0,(int)Math.Round(760*scale),(int)Math.Round(300*scale));
			Fill(gridOD);
			if(isResized) {
				int yHeader=GetHeaderY(gridOD);
				if(state=="resized") {
					gridOD.ResizeMouseDownAt(gridOD.Columns[4].State.Right,yHeader,2);
					gridOD.ResizeMouseUp();
					Drag(gridOD,1,(int)Math.Round(30*scale),yHeader);
				}
				else {
					for(int i=0;i<gridOD.Columns.Count;i++) {
						gridOD.ResizeMouseDownAt(gridOD.Columns[i].State.Right,yHeader,2);
						gridOD.ResizeMouseUp();
					}
					Drag(gridOD,4,(int)Math.Round(300*scale),yHeader);
				}
			}
			//The cells' text at the size Windows gives it at the scale (GridOD's fonts are in points of the zoom only), as UI-COLS' gallery draws it.
			DesignSheetWindows.PaintDpiScale=scale;
			DesignSheetWindows.IsGridPaintedAtDpi=true;
			try {
				using Bitmap bitmap=DesignSheetWindows.Capture(gridOD,Rectangle.Empty);
				bitmap.Save(path,ImageFormat.Png);
			}
			finally {
				DesignSheetWindows.PaintDpiScale=1f;
				DesignSheetWindows.IsGridPaintedAtDpi=false;
			}
		}

		private static void Drag(GridOD gridOD,int col,int dx,int yHeader) {
			int right=gridOD.Columns[col].State.Right;
			gridOD.ResizeMouseDownAt(right,yHeader,1);
			gridOD.ResizeMouseMoveTo(right+dx,yHeader,isLeftPressed:true);
			gridOD.ResizeMouseUp();
		}

		private static int GetHeaderY(GridOD gridOD) {
			int right=gridOD.Columns[0].State.Right;
			for(int y=0;y<200;y++) {
				if(gridOD.GetResizeEdgeCol(right,y)!=-1) {
					return y+2;
				}
			}
			throw new InvalidOperationException("The grid has no header row.");
		}

		private static void Fill(GridOD gridOD) {
			gridOD.BeginUpdate();
			gridOD.Columns.Clear();
			gridOD.Columns.Add(new GridColumn("Date",76));
			gridOD.Columns.Add(new GridColumn("Patient",100));
			gridOD.Columns.Add(new GridColumn("Code",50));
			gridOD.Columns.Add(new GridColumn("Tth",30));
			gridOD.Columns.Add(new GridColumn("Description",222));
			gridOD.Columns.Add(new GridColumn("Charges",64,HorizontalAlignment.Right));
			gridOD.Columns.Add(new GridColumn("Credits",64,HorizontalAlignment.Right));
			gridOD.Columns.Add(new GridColumn("Balance",64,HorizontalAlignment.Right));
			gridOD.ListGridRows.Clear();
			string[][] arrayRows=new string[][] {
				new string[] { "09/08/2026","Alex Sample","D0150","","Comprehensive oral evaluation, new or established patient","95.00","","95.00" },
				new string[] { "09/08/2026","Alex Sample","D0210","","Intraoral, complete series of radiographic images","150.00","","245.00" },
				new string[] { "09/08/2026","Alex Sample","D1110","","Prophylaxis, adult","98.00","","343.00" },
				new string[] { "09/08/2026","Alex Sample","","","Insurance estimate","","210.00","133.00" },
				new string[] { "09/22/2026","Alex Sample","D2392","14","Resin-based composite, two surfaces, posterior","185.00","","318.00" },
				new string[] { "09/22/2026","Alex Sample","","","Patient payment, card","","100.00","218.00" },
				new string[] { "10/14/2026","Samantha Sample-Example","D0120","","Periodic oral evaluation","45.00","","263.00" },
				new string[] { "10/14/2026","Samantha Sample-Example","D1120","","Prophylaxis, child","72.00","","335.00" },
				new string[] { "11/09/2026","Alex Sample","D3330","3","Endodontic therapy, molar tooth (excluding final restoration)","1,050.00","","1,385.00" } };
			foreach(string[] arrayCells in arrayRows) {
				gridOD.ListGridRows.Add(new GridRow(arrayCells));
			}
			gridOD.EndUpdate();
		}
	}
}

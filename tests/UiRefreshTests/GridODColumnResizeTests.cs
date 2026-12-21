// GRID-RESIZE-2 (docs/specs/grid-column-resize.md, section 6): every list's columns staff resize. The WinForms grids (GridOD, and GridOld
// of the Chart module's progress notes) on a form that is never shown: the widths with a sized column (GridColumnResize.ComputeWidthsSized),
// the edge's hit test and arrow in the header only, a drag at least 20, the double-click's fit, a column built again keeping its width,
// the horizontal scroll bar for columns wider than the list, the width kept at 96 DPI at 150%, and a sheet or a list turned off keeping
// the program's widths; the WPF grid on by default. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace UiRefreshTests {
	[TestClass]
	public class GridODColumnResizeTests {
		private const int WIDTH_GRID=500;
		private const int HEIGHT_GRID=200;
		private const string TEXT_LONG="Left a voicemail about the new patient visit and the insurance card";

		[TestMethod]
		public void ComputeWidthsSized_SizedKeepsItsWidth_TheFillTakesTheRest_AtLeastItsHeading() {
			List<GridColumn> listColumns=new List<GridColumn> { new GridColumn("Date",150),new GridColumn("Note",100) { IsWidthDynamic=true },new GridColumn("By",60) };
			listColumns[0].State.WidthUser96=220;
			int[] arrayWidths=GridColumnResize.ComputeWidthsSized(listColumns,480,x => (int)Math.Round(x),new[] { 0,50,0 },out bool isWider);
			CollectionAssert.AreEqual(new[] { 220,200,60 },arrayWidths);
			Assert.IsFalse(isWider);
			listColumns[0].State.WidthUser96=420;
			arrayWidths=GridColumnResize.ComputeWidthsSized(listColumns,480,x => (int)Math.Round(x),new[] { 0,50,0 },out isWider);
			Assert.AreEqual(50,arrayWidths[1],"never less than its heading needs");
			Assert.IsTrue(isWider,"wider than the list: the horizontal scroll bar");
			arrayWidths=GridColumnResize.ComputeWidthsSized(listColumns,720,x => (int)Math.Round(x*1.5f),new[] { 0,75,0 },out _);
			CollectionAssert.AreEqual(new[] { 630,75,90 },arrayWidths,"at 150% the 96-DPI widths are scaled");
			List<GridColumn> listNoFill=new List<GridColumn> { new GridColumn("Started",130),new GridColumn("Caller",100) };
			listNoFill[0].State.WidthUser96=200;
			CollectionAssert.AreEqual(new[] { 200,280 },GridColumnResize.ComputeWidthsSized(listNoFill,480,x => (int)Math.Round(x),new[] { 0,0 },out _),
				"without a fill column the last one, which these grids stretch, takes the room left");
		}

		[TestMethod]
		public void GridOD_DragTheEdge_InTheHeaderOnly_AtLeast20() {
			IconRendererTests.RunSta(() => {
				using Form form=NewForm(out GridOD gridOD,1f);
				int right=gridOD.Columns[0].State.Right;
				int yHeader=GetHeaderY(gridOD.GetResizeEdgeCol,right);
				Assert.AreEqual(0,gridOD.GetResizeEdgeCol(right-3,yHeader),"within 4 DIPs of the edge");
				Assert.AreEqual(-1,gridOD.GetResizeEdgeCol(right-20,yHeader),"inside the heading: a click sorts as before");
				Assert.AreEqual(-1,gridOD.GetResizeEdgeCol(right,yHeader+60),"in the rows a press selects as before");
				int countResized=0;
				gridOD.ColumnResized+=(sender,e) => countResized++;
				Assert.IsTrue(gridOD.ResizeMouseDownAt(right,yHeader,1),"a press on the edge is the resize's");
				Assert.IsTrue(gridOD.ResizeMouseMoveTo(right+30,yHeader,isLeftPressed:true));
				Assert.AreEqual(180,gridOD.Columns[0].State.Width);
				Assert.AreEqual(180,gridOD.Columns[1].State.XPos,"the columns to its right move");
				gridOD.ResizeMouseMoveTo(right-1000,yHeader,isLeftPressed:true);
				Assert.AreEqual(GridColumnResize.WidthColumnMin96,gridOD.Columns[0].State.Width);
				Assert.IsTrue(gridOD.ResizeMouseUp(),"the release is the resize's");
				Assert.IsFalse(gridOD.ResizeMouseUp(),"an ordinary release is the grid's");
				gridOD.ResizeMouseMoveTo(right+500,yHeader,isLeftPressed:false);
				Assert.AreEqual(GridColumnResize.WidthColumnMin96,gridOD.Columns[0].State.Width,"after the release the pointer changes nothing");
				Assert.IsTrue(countResized>=2);
				gridOD.ResizeMouseMoveTo(gridOD.Columns[0].State.Right,yHeader,isLeftPressed:false);
				Assert.IsTrue(gridOD.IsResizeCursorShown,"the resize arrow over an edge");
				gridOD.ResizeMouseMoveTo(gridOD.Columns[0].State.Right+40,yHeader,isLeftPressed:false);
				Assert.IsFalse(gridOD.IsResizeCursorShown);
			});
		}

		[TestMethod]
		public void GridOD_DoubleClick_FitsTheLongestText_AndARefillKeepsIt() {
			IconRendererTests.RunSta(() => {
				using Form form=NewForm(out GridOD gridOD,1f);
				gridOD.BeginUpdate();
				gridOD.ListGridRows[1].Cells[0].Text=TEXT_LONG;
				gridOD.EndUpdate();
				int widthFit=gridOD.GetWidthToFit96(0);
				Assert.IsTrue(widthFit>300,"the longest text counts: "+widthFit);
				int yHeader=GetHeaderY(gridOD.GetResizeEdgeCol,gridOD.Columns[0].State.Right);
				Assert.IsTrue(gridOD.ResizeMouseDownAt(gridOD.Columns[0].State.Right,yHeader,2));
				Assert.IsTrue(gridOD.ResizeMouseUp(),"the double-click's release is the resize's too");
				Assert.AreEqual(widthFit,gridOD.Columns[0].State.Width);
				Assert.IsTrue(GetIsHScrollShown(gridOD),"columns wider than the list scroll sideways");
				Fill(gridOD);
				Assert.AreEqual(widthFit,gridOD.Columns[0].State.Width,"columns built again keep the width staff gave");
				gridOD.SetColumnWidthUser96(0,150);
				Assert.IsFalse(GetIsHScrollShown(gridOD),"they fit again: no scroll bar");
				Assert.IsTrue(gridOD.GetWidthToFit96(2)>=GridColumnResize.WidthColumnMin96);
			});
		}

		[TestMethod]
		public void GridOD_At150_KeepsTheWidthAt96Dpi() {
			IconRendererTests.RunSta(() => {
				using Form form=NewForm(out GridOD gridOD,1.5f);
				int right=gridOD.Columns[0].State.Right;
				Assert.AreEqual(225,right,"150 at 150%");
				int yHeader=GetHeaderY(gridOD.GetResizeEdgeCol,right);
				Assert.IsTrue(gridOD.ResizeMouseDownAt(right,yHeader,1));
				gridOD.ResizeMouseMoveTo(right+45,yHeader,isLeftPressed:true);
				gridOD.ResizeMouseUp();
				Assert.AreEqual(270,gridOD.Columns[0].State.Width);
				Assert.AreEqual(180,gridOD.Columns[0].State.WidthUser96,"kept at 96 DPI");
				gridOD.WrapText=true;
				Fill(gridOD);
				int heightRow=gridOD.ListGridRows[0].State.HeightMain;
				for(int col=0;col<gridOD.Columns.Count;col++) {
					gridOD.ResizeMouseDownAt(gridOD.Columns[col].State.Right,yHeader,2);
					gridOD.ResizeMouseUp();
				}
				Assert.AreEqual(heightRow,gridOD.ListGridRows[0].State.HeightMain,"a column fitted at 150% fits its text on one line: the rows do not wrap");
			});
		}

		[TestMethod]
		public void GridOD_SheetOrTurnedOff_KeepsTheProgramsWidths() {
			IconRendererTests.RunSta(() => {
				using Form form=NewForm(out GridOD gridOD,1f);
				int right=gridOD.Columns[0].State.Right;
				int yHeader=GetHeaderY(gridOD.GetResizeEdgeCol,right);
				gridOD.SetColumnWidthUser96(0,250);
				Assert.AreEqual(250,gridOD.Columns[0].State.Width);
				gridOD.IsForSheets=true;
				Fill(gridOD);
				Assert.AreEqual(150,gridOD.Columns[0].State.Width,"a sheet is drawn at the program's widths");
				Assert.AreEqual(-1,gridOD.GetResizeEdgeCol(gridOD.Columns[0].State.Right,yHeader),"no edge to drag on a sheet");
				gridOD.IsForSheets=false;
				gridOD.ColumnsResizable=false;
				Fill(gridOD);
				Assert.AreEqual(150,gridOD.Columns[0].State.Width,"a list turned off keeps the program's widths");
				Assert.IsFalse(gridOD.ResizeMouseDownAt(gridOD.Columns[0].State.Right,yHeader,2));
			});
		}

		[TestMethod]
		public void GridOD_NoSizedColumn_TheWidthsAsAlways() {
			IconRendererTests.RunSta(() => {
				using Form form=NewForm(out GridOD gridOD,1f);
				Assert.IsTrue(gridOD.ColumnsResizable,"on by default in every list");
				int[] arrayWidths=gridOD.Columns.Select(x => x.State.Width).ToArray();
				Assert.AreEqual(150,arrayWidths[0]);
				Assert.AreEqual(60,arrayWidths[2]);
				Assert.IsTrue(arrayWidths[1]>200,"the fill column takes the room left, as before");
				Assert.IsFalse(GetIsHScrollShown(gridOD));
			});
		}

		[TestMethod]
		public void GridOD_ColumnWithoutAHeading_Resizes() {
			IconRendererTests.RunSta(() => {
				using Form form=NewForm(out GridOD gridOD,1f);
				gridOD.BeginUpdate();
				gridOD.Columns.Add(new GridColumn(null,40));//Setup's Definitions lists have one
				gridOD.EndUpdate();
				gridOD.SetColumnWidthUser96(3,70);
				Fill(gridOD);
				gridOD.BeginUpdate();
				gridOD.Columns.Add(new GridColumn(null,40));
				gridOD.EndUpdate();
				Assert.AreEqual(70,gridOD.Columns[3].State.Width,"kept by its empty heading");
			});
		}

		[TestMethod]
		public void GridOld_DragAndDoubleClick() {
			IconRendererTests.RunSta(() => {
				using Form form=new Form();
				GridOld gridOld=new GridOld();
				gridOld.TranslationName="";
				gridOld.Title="Progress Notes";
				form.Controls.Add(gridOld);
				DesignSheetWindows.CreateHandles(form);
				gridOld.Bounds=new Rectangle(0,0,WIDTH_GRID,HEIGHT_GRID);
				gridOld.BeginUpdate();
				gridOld.Columns.Clear();
				gridOld.Columns.Add(new GridColumn("Date",150));
				gridOld.Columns.Add(new GridColumn("Note",100) { IsWidthDynamic=true });
				gridOld.Columns.Add(new GridColumn("By",60));
				gridOld.ListGridRows.Clear();
				foreach(string[] arrayTexts in new[] { new[] { "01/05/2026","Exam","Ann" },new[] { "01/06/2026",TEXT_LONG,"Bo" } }) {
					GridRow gridRow=new GridRow();
					foreach(string text in arrayTexts) {
						gridRow.Cells.Add(text);
					}
					gridOld.ListGridRows.Add(gridRow);
				}
				gridOld.EndUpdate();
				Assert.IsTrue(gridOld.ColumnsResizable);
				int right=gridOld.Columns[0].State.Right;
				Assert.AreEqual(150,right);
				int yHeader=GetHeaderY(gridOld.GetResizeEdgeCol,right);
				Assert.IsTrue(gridOld.ResizeMouseDownAt(right,yHeader,1));
				gridOld.ResizeMouseMoveTo(right+40,yHeader,isLeftPressed:true);
				Assert.IsTrue(gridOld.ResizeMouseUp());
				Assert.AreEqual(190,gridOld.Columns[0].State.Width);
				int widthFit=gridOld.GetWidthToFit96(1);
				Assert.IsTrue(gridOld.ResizeMouseDownAt(gridOld.Columns[1].State.Right,yHeader,2));
				gridOld.ResizeMouseUp();
				Assert.AreEqual(widthFit,gridOld.Columns[1].State.Width,"the note column fits its longest text");
			});
		}

		[TestMethod]
		public void WpfGrid_OnByDefault() {
			IconRendererTests.RunSta(() => {
				Assert.IsTrue(new WpfControls.UI.Grid().ColumnsResizable,"every WPF list too");
			});
		}

		private static Form NewForm(out GridOD gridOD,float scale) {
			Form form=new Form();
			gridOD=new GridOD();
			gridOD.TranslationName="";
			gridOD.Title="Recalls";
			form.Controls.Add(gridOD);
			DesignSheetWindows.CreateHandles(form);
			gridOD.SetScaleAndZoom(scale,1f);
			gridOD.Bounds=new Rectangle(0,0,(int)(WIDTH_GRID*scale),(int)(HEIGHT_GRID*scale));
			Fill(gridOD);
			return form;
		}

		private static void Fill(GridOD gridOD) {
			gridOD.BeginUpdate();
			gridOD.Columns.Clear();
			gridOD.Columns.Add(new GridColumn("Date",150));
			gridOD.Columns.Add(new GridColumn("Note",100) { IsWidthDynamic=true });
			gridOD.Columns.Add(new GridColumn("By",60));
			gridOD.ListGridRows.Clear();
			foreach(string[] arrayTexts in new[] { new[] { "01/05/2026","Exam","Ann" },new[] { "01/06/2026","Cleaning","Bo" } }) {
				GridRow gridRow=new GridRow();
				foreach(string text in arrayTexts) {
					gridRow.Cells.Add(text);
				}
				gridOD.ListGridRows.Add(gridRow);
			}
			gridOD.EndUpdate();
		}

		///<summary>A y in the header: the first from the top where the column's edge answers.</summary>
		private static int GetHeaderY(Func<int,int,int> funcEdgeCol,int x) {
			for(int y=0;y<100;y++) {
				if(funcEdgeCol(x,y)!=-1) {
					return y+2;
				}
			}
			Assert.Fail("no header row answered at x "+x);
			return -1;
		}

		private static bool GetIsHScrollShown(GridOD gridOD) {
			return (bool)typeof(GridOD).GetProperty("IsHScrollShown",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(gridOD)!;
		}
	}
}

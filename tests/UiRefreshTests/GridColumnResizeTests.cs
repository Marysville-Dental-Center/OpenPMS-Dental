// GRID-RESIZE (docs/specs/grid-column-resize.md): the WPF grid's columns staff resize as in a table in Windows. The widths
// (Grid.ComputeWidths) without and with a staff-sized column, the fill column's minimum and the columns wider than the list; on a grid
// laid out off screen: the edge's hit test and arrow, a drag's width and its minimum, the double-click's fit from the full texts, a column
// built again keeping its width, the horizontal scroll bar, and CrmGridFit cutting its texts to the widths staff gave. No window, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WpfControls.UI;

namespace UiRefreshTests {
	[TestClass]
	public class GridColumnResizeTests {
		private const double WIDTH_GRID=500;
		private const double HEIGHT_GRID=200;
		private const string TEXT_LONG="Left a voicemail about the new patient visit and the insurance card";

		private static List<GridColumn> Columns(params (string heading,int width,bool isFill)[] arrayColumns) {
			return arrayColumns.Select(x => new GridColumn(x.heading,x.width) { IsWidthDynamic=x.isFill }).ToList();
		}

		[TestMethod]
		public void ComputeWidths_NoSizedColumn_AsTheGridAlwaysDid() {
			List<GridColumn> listColumns=Columns(("Contact",150,false),("How",100,true),("By",60,false));
			int[] arrayWidths=Grid.ComputeWidths(listColumns,480,new[] { 0,0,0 },out bool isWider);
			CollectionAssert.AreEqual(new[] { 150,270,60 },arrayWidths,"the fill column takes the room the others leave");
			Assert.IsFalse(isWider);
			arrayWidths=Grid.ComputeWidths(listColumns,200,new[] { 0,0,0 },out _);
			Assert.AreEqual(20,arrayWidths[1],"at least 20, as before");
			List<GridColumn> listNoFill=Columns(("Started",130,false),("Caller",100,false));
			CollectionAssert.AreEqual(new[] { 130,350 },Grid.ComputeWidths(listNoFill,480,new[] { 0,0 },out _),"without a fill column the last one stretches");
		}

		[TestMethod]
		public void ComputeWidths_SizedColumn_KeepsItsWidth_TheFillTakesTheRest() {
			List<GridColumn> listColumns=Columns(("Contact",150,false),("How",100,true),("By",60,false));
			listColumns[0].State.WidthUser=220;
			int[] arrayWidths=Grid.ComputeWidths(listColumns,480,new[] { 0,50,0 },out bool isWider);
			CollectionAssert.AreEqual(new[] { 220,200,60 },arrayWidths);
			Assert.IsFalse(isWider);
			listColumns[0].State.WidthUser=420;
			arrayWidths=Grid.ComputeWidths(listColumns,480,new[] { 0,50,0 },out isWider);
			Assert.AreEqual(50,arrayWidths[1],"never less than its heading needs");
			Assert.IsTrue(isWider,"wider than the list: the horizontal scroll bar");
			listColumns[1].State.WidthUser=90;
			listColumns[0].State.WidthUser=100;
			arrayWidths=Grid.ComputeWidths(listColumns,480,new[] { 0,50,0 },out isWider);
			CollectionAssert.AreEqual(new[] { 100,90,60 },arrayWidths,"a sized fill column keeps its width; the room after the last stays empty");
			Assert.IsFalse(isWider);
			List<GridColumn> listNoFill=Columns(("Started",130,false),("Caller",100,false));
			listNoFill[0].State.WidthUser=200;
			CollectionAssert.AreEqual(new[] { 200,280 },Grid.ComputeWidths(listNoFill,480,new[] { 0,0 },out _),"the last column still takes the room left");
		}

		[TestMethod]
		public void Drag_TheEdge_SetsTheWidth_AtLeast20() {
			IconRendererTests.RunSta(() => {
				Grid grid=NewGrid(isResizable:true);
				int right=grid.Columns[0].State.Right;
				Assert.AreEqual(0,grid.GetResizeEdgeCol(right-3),"within 4 DIPs of the edge");
				Assert.AreEqual(-1,grid.GetResizeEdgeCol(right-20),"inside the heading: a click sorts as before");
				int countResized=0;
				grid.ColumnResized+=(sender,e) => countResized++;
				Assert.IsTrue(grid.ResizeMouseDownAt(right+1,1),"a press on the edge is the resize's, not the heading's");
				grid.ResizeMouseMoveTo(right+31,isLeftPressed:true);
				Assert.AreEqual(150+30,grid.Columns[0].State.Width);
				Assert.AreEqual(180,grid.Columns[1].State.XPos,"the columns to its right move");
				grid.ResizeMouseMoveTo(right-1000,isLeftPressed:true);
				Assert.AreEqual(Grid.WidthColumnMin,grid.Columns[0].State.Width);
				Assert.IsTrue(grid.ResizeMouseUp());
				grid.ResizeMouseMoveTo(right+500,isLeftPressed:false);
				Assert.AreEqual(Grid.WidthColumnMin,grid.Columns[0].State.Width,"after the release the pointer changes nothing");
				Assert.IsTrue(countResized>=2);
			});
		}

		[TestMethod]
		public void Edge_NotResizable_DoesNothing_AndTheArrowShowsOnlyOverAnEdge() {
			IconRendererTests.RunSta(() => {
				Grid grid=NewGrid(isResizable:false);
				int right=grid.Columns[0].State.Right;
				Assert.AreEqual(-1,grid.GetResizeEdgeCol(right));
				Assert.IsFalse(grid.ResizeMouseDownAt(right,1),"the program's other lists are unchanged");
				Assert.IsFalse(grid.ResizeMouseDownAt(right,2));
				Grid gridResizable=NewGrid(isResizable:true);
				gridResizable.ResizeMouseMoveTo(right,isLeftPressed:false);
				Assert.IsTrue(gridResizable.IsResizeCursorShown);
				gridResizable.ResizeMouseMoveTo(right-30,isLeftPressed:false);
				Assert.IsFalse(gridResizable.IsResizeCursorShown);
			});
		}

		[TestMethod]
		public void DoubleClick_FitsTheFullTexts() {
			IconRendererTests.RunSta(() => {
				Grid grid=NewGrid(isResizable:true);
				int widthShort=grid.GetWidthToFit(0);
				grid.FuncCellTextFull=(row,col) => row==1 && col==0 ? TEXT_LONG : null;
				int widthLong=grid.GetWidthToFit(0);
				Assert.IsTrue(widthLong>widthShort+150,"the full text, not the cut one, counts: "+widthShort+" "+widthLong);
				Assert.IsTrue(grid.ResizeMouseDownAt(grid.Columns[0].State.Right,2));
				Assert.AreEqual(widthLong,grid.Columns[0].State.Width);
				Assert.AreEqual(widthLong,grid.Columns[0].State.WidthUser);
				Assert.IsTrue(grid.GetWidthToFit(2)>=grid.GetWidthHeadingMin(2),"a column with short texts fits its heading");
			});
		}

		[TestMethod]
		public void ColumnsBuiltAgain_KeepTheSizedWidth_AndWiderColumnsScroll() {
			IconRendererTests.RunSta(() => {
				Grid grid=NewGrid(isResizable:true);
				grid.SetColumnWidthUser(0,210);
				FillColumns(grid);
				FillRows(grid);
				Assert.AreEqual(210,grid.Columns[0].State.Width,"a refill keeps the width staff gave");
				System.Windows.Controls.Primitives.ScrollBar scrollH=GetScrollH(grid);
				Assert.AreEqual(Visibility.Collapsed,scrollH.Visibility);
				grid.SetColumnWidthUser(0,900);
				Assert.AreEqual(Visibility.Visible,scrollH.Visibility,"columns wider than the list scroll sideways");
				grid.SetColumnWidthUser(0,150);
				Assert.AreEqual(Visibility.Collapsed,scrollH.Visibility);
			});
		}

		[TestMethod]
		public void CrmGridFit_CutsItsTextsToTheWidthsStaffGave() {
			IconRendererTests.RunSta(() => {
				Grid grid=NewGrid(isResizable:false);
				Type type=typeof(Grid).Assembly.GetType("OpenPmsDental.CrmGridFit",throwOnError:true)!;
				object crmGridFit=Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[] { grid },null)!;
				Assert.IsTrue(grid.ColumnsResizable,"every CRM list fitted by CrmGridFit is resizable");
				grid.ListGridRows[1].Cells[0].Text=TEXT_LONG;
				grid.BeginUpdate();
				grid.EndUpdate();
				type.GetMethod("Capture")!.Invoke(crmGridFit,null);
				string textCut=grid.ListGridRows[1].Cells[0].Text;
				Assert.IsTrue(textCut.EndsWith("..."),"cut at the usual width: "+textCut);
				Assert.IsTrue(grid.ResizeMouseDownAt(grid.Columns[0].State.Right,2),"double-click: fit the full text");
				Assert.AreEqual(TEXT_LONG,grid.ListGridRows[1].Cells[0].Text,"shown whole once the column fits it");
			});
		}

		private static Grid NewGrid(bool isResizable) {
			Grid grid=new Grid();
			grid.Width=WIDTH_GRID;
			grid.Height=HEIGHT_GRID;
			grid.ColumnsResizable=isResizable;
			grid.Measure(new Size(WIDTH_GRID,HEIGHT_GRID));
			grid.Arrange(new Rect(0,0,WIDTH_GRID,HEIGHT_GRID));
			grid.UpdateLayout();
			FillColumns(grid);
			FillRows(grid);
			return grid;
		}

		private static void FillColumns(Grid grid) {
			grid.BeginUpdate();
			grid.Columns.Clear();
			grid.Columns.Add(new GridColumn("Contact",150));
			grid.Columns.Add(new GridColumn("How",100) { IsWidthDynamic=true });
			grid.Columns.Add(new GridColumn("By",60));
			grid.EndUpdate();
		}

		private static void FillRows(Grid grid) {
			grid.BeginUpdate();
			grid.ListGridRows.Clear();
			foreach(string[] arrayTexts in new[] { new[] { "Alex Sample","Called back","Ann" },new[] { "Jordan Example","Texted","Bo" } }) {
				GridRow gridRow=new GridRow();
				foreach(string text in arrayTexts) {
					gridRow.Cells.Add(text);
				}
				grid.ListGridRows.Add(gridRow);
			}
			grid.EndUpdate();
			grid.UpdateLayout();
		}

		private static System.Windows.Controls.Primitives.ScrollBar GetScrollH(Grid grid) {
			return (System.Windows.Controls.Primitives.ScrollBar)grid.FindName("scrollH");
		}
	}
}

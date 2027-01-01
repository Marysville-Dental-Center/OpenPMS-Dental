// The right-click menu of the WPF grid belongs to the row that was clicked. The links that it found in a row (web address, folder, patient, task) were taken out by a place counted without the menu's
// lines, so some stayed for the next row, and an entry could open the patient or the task of another row; beside the rows the menu of the right click before opened with all of them.
// Off screen, no database, nothing is opened.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WpfControls.UI;

namespace UiRefreshTests {
	[TestClass]
	public class GridMenuLinksTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string[] _arrayCopy={ "Copy Cell Text","Copy Rows" };
		private static readonly string[] _arrayLinksB={ "PatNum - 22","TaskNum - 222","Web - www.b.example.com" };

		private static Grid MakeGrid() {
			Grid grid=new Grid { RightClickLinks=true };
			grid.BeginUpdate();
			grid.Columns.Add(new GridColumn("Name",100));
			grid.Columns.Add(new GridColumn("Note",300));
			AddRow(grid,"A",@"www.a.example.com and www.a2.example.com, patnum:11, tasknum:111, \\server-a\folder\ .");
			AddRow(grid,"B","www.b.example.com, patnum:22, tasknum:222");
			AddRow(grid,"C","nothing to open");
			grid.EndUpdate();
			grid.AddMenuItemProvider((row,col) => row==2 ? new List<MenuItem>() : new List<MenuItem> { new MenuItem("Call "+(row==0 ? "555-0101" : "555-0102"),(sender,e) => { }) });
			return grid;
		}

		private static void AddRow(Grid grid,string name,string note) {
			GridRow gridRow=new GridRow();
			gridRow.Cells.Add(new GridCell(name));
			gridRow.Cells.Add(new GridCell(note));
			grid.ListGridRows.Add(gridRow);
		}

		///<summary>What a right click on the row does once it knows the row: the mouse of a test has no place on a grid that is not on the screen.</summary>
		private static List<string> RightClick(Grid grid,int row) {
			typeof(Grid).GetField("_mouseDownRow",FLAGS)!.SetValue(grid,row);
			typeof(Grid).GetField("_mouseDownCol",FLAGS)!.SetValue(grid,1);
			typeof(Grid).GetMethod("FillContextMenu",FLAGS)!.Invoke(grid,null);
			return GetTexts(grid);
		}

		///<summary>The entries, "-" for a line.</summary>
		private static List<string> GetTexts(Grid grid) {
			return grid.ContextMenu.Items.Cast<object>().Select(x => x is System.Windows.Controls.MenuItem menuItem ? menuItem.Header?.ToString()??"" : "-").ToList();
		}

		[TestMethod]
		public void ARightClick_FindsOnlyTheLinksOfItsRow() {
			IconRendererTests.RunSta(() => {
				Grid grid=MakeGrid();
				List<string> listA=RightClick(grid,0);
				foreach(string text in new[] { "Call 555-0101","Web - www.a.example.com","Web - www.a2.example.com","PatNum - 11","TaskNum - 111" }) {
					CollectionAssert.Contains(listA,text);
				}
				Assert.IsTrue(listA.Any(x => x.StartsWith("File Explorer - ",StringComparison.Ordinal)),"The folder.");
				List<string> listB=new List<string> { "Call 555-0102","-" }.Concat(_arrayCopy).Append("-").Concat(_arrayLinksB).ToList();
				CollectionAssert.AreEqual(listB,RightClick(grid,1),"Only B's.");
				CollectionAssert.AreEqual(listB,RightClick(grid,1),"The same row again: each once.");
				CollectionAssert.AreEqual(_arrayCopy,RightClick(grid,2),"A row without links.");
			});
		}

		///<summary>The window's own entries and lines stay as they are, whatever the row has.</summary>
		[TestMethod]
		public void TheWindowsOwnEntries_Stay() {
			IconRendererTests.RunSta(() => {
				Grid grid=MakeGrid();
				ContextMenu contextMenu=new ContextMenu();
				contextMenu.Add("Open",(sender,e) => { });
				contextMenu.AddSeparator();
				contextMenu.Add("Delete",(sender,e) => { });
				grid.ContextMenu=contextMenu;
				RightClick(grid,0);
				RightClick(grid,1);
				CollectionAssert.AreEqual(new[] { "Open","-","Delete","-" }.Concat(_arrayCopy).ToList(),RightClick(grid,2));
			});
		}

		///<summary>Two grids with one menu, as the rooms of the child care map: the links of the other grid's row go too.</summary>
		[TestMethod]
		public void AMenuThatGridsShare_HasNoLinksOfTheOtherGrid() {
			IconRendererTests.RunSta(() => {
				Grid grid=MakeGrid();
				Grid gridOther=MakeGrid();
				ContextMenu contextMenu=new ContextMenu();
				grid.ContextMenu=contextMenu;
				gridOther.ContextMenu=contextMenu;
				RightClick(grid,0);
				List<string> listOther=RightClick(gridOther,1);
				CollectionAssert.AreEqual(_arrayLinksB,listOther.Where(x => x.StartsWith("Web",StringComparison.Ordinal) || x.StartsWith("File",StringComparison.Ordinal) || x.Contains("Num - ")).ToList());
				gridOther.ContextMenuShowDefaults=false;
				CollectionAssert.DoesNotContain(RightClick(gridOther,1),"PatNum - 22","A grid without these entries.");
			});
		}

		///<summary>Beside the rows. The list is empty here, so that every place of it is beside the rows, wherever the mouse is.</summary>
		[TestMethod]
		public void ARightClickBesideTheRows_OffersNothingOfTheRowBefore() {
			IconRendererTests.RunSta(() => {
				Grid grid=MakeGrid();
				RightClick(grid,1);
				grid.BeginUpdate();
				grid.ListGridRows.Clear();
				grid.EndUpdate();
				UIElement canvasView=(UIElement)typeof(Grid).GetField("canvasView",FLAGS)!.GetValue(grid)!;
				canvasView.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Right) { RoutedEvent=UIElement.MouseRightButtonUpEvent });
				CollectionAssert.AreEqual(_arrayCopy,GetTexts(grid));
				Assert.IsTrue(((ContextMenu)grid.ContextMenu).GetMenuItems().All(x => !x.IsEnabled),"There is no cell to copy.");
			});
		}
	}
}

// FB-2a step 1 (docs/specs/fb2-chart-notes-and-claims.md, section 9, "The grid control"): GridOD.EditableInMultiSelect.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
// No database and nothing on the desktop: the grid is built in a hidden form on an STA thread and clicked through OnMouseDown.
#nullable enable
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace FB2Tests {
	[TestClass]
	public class GridEditInMultiSelectTests {
		///<summary>A grid whose mouse-down a test can raise.</summary>
		private class GridTest:GridOD {
			public void ClickCell(int col,int row) {
				Point point=FindPoint(col,row);
				OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0));
				OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0));
			}

			///<summary>A point inside the cell (col,row), found through the grid's own hit tests.</summary>
			private Point FindPoint(int col,int row) {
				for(int y=0;y<Height;y++) {
					if(PointToRow(y)!=row) {
						continue;
					}
					for(int x=0;x<Width;x++) {
						if(PointToCol(x)==col) {
							return new Point(x+3,y+3);
						}
					}
				}
				Assert.Fail($"No point found for cell ({col},{row}).");
				return Point.Empty;
			}

			public TextBox? EditBox => Controls.OfType<TextBox>().FirstOrDefault(x => !x.IsDisposed);

			///<summary>The grid adds its combo box when it first shows it (Visible reads false while the form is not shown).</summary>
			public bool IsComboShown => Controls.OfType<System.Windows.Forms.ComboBox>().Any();
		}

		///<summary>Builds a grid of four rows: Code (read-only), Fee (editable), Status (a combo column), in a hidden form, and runs the test.</summary>
		private static void RunWithGrid(GridSelectionMode selectionMode,bool editableInMultiSelect,System.Action<GridTest> action) {
			StaRunner.Run(() => {
				using Form form=new Form { Size=new Size(500,300),ShowInTaskbar=false };
				using GridTest grid=new GridTest { Location=new Point(0,0),Size=new Size(400,220) };
				form.Controls.Add(grid);
				grid.SelectionMode=selectionMode;
				grid.EditableInMultiSelect=editableInMultiSelect;
				grid.BeginUpdate();
				grid.Columns.Clear();
				grid.Columns.Add(new GridColumn("Code",80));
				grid.Columns.Add(new GridColumn("Fee",80,HorizontalAlignment.Right,isEditable:true));
				grid.Columns.Add(new GridColumn("Status",100) { ListDisplayStrings=new System.Collections.Generic.List<string> { "Received","Not received" } });
				grid.ListGridRows.Clear();
				for(int i=0;i<4;i++) {
					GridRow row=new GridRow("D0"+(120+i),"10.00","Not received");
					row.Cells[2].ComboSelectedIndex=1;
					grid.ListGridRows.Add(row);
				}
				grid.EndUpdate();
				_=form.Handle;
				_=grid.Handle;
				action(grid);
			});
		}

		[TestMethod]
		public void PlainClickOnEditableCell_OpensEditorAndSelectsThatRowOnly() {
			RunWithGrid(GridSelectionMode.MultiExtended,editableInMultiSelect:true,grid => {
				grid.SetSelected(0,true);
				grid.SetSelected(3,true);
				grid.ClickCell(1,2);
				CollectionAssert.AreEqual(new[] { 2 },grid.SelectedIndices,"a plain click selects the clicked row alone");
				Assert.AreEqual(new Point(1,2),grid.SelectedCell);
				Assert.IsNotNull(grid.EditBox,"the Fee cell opens its text box");
				Assert.AreEqual("10.00",grid.EditBox!.Text);
			});
		}

		[TestMethod]
		public void TypingInEditor_ChangesTheCell() {
			RunWithGrid(GridSelectionMode.MultiExtended,editableInMultiSelect:true,grid => {
				grid.ClickCell(1,1);
				grid.EditBox!.Text="25.50";
				Assert.AreEqual("25.50",grid.ListGridRows[1].Cells[1].Text);
				Assert.AreEqual("10.00",grid.ListGridRows[0].Cells[1].Text,"other rows unchanged");
			});
		}

		[TestMethod]
		public void ClickOnReadOnlyCell_SelectsRowWithoutEditor() {
			RunWithGrid(GridSelectionMode.MultiExtended,editableInMultiSelect:true,grid => {
				grid.ClickCell(0,1);
				CollectionAssert.AreEqual(new[] { 1 },grid.SelectedIndices);
				Assert.IsNull(grid.EditBox,"the Code column is read-only");
				Assert.IsFalse(grid.IsComboShown);
			});
		}

		[TestMethod]
		public void ClickOnComboCell_ShowsComboBox() {
			RunWithGrid(GridSelectionMode.MultiExtended,editableInMultiSelect:true,grid => {
				grid.ClickCell(2,3);
				CollectionAssert.AreEqual(new[] { 3 },grid.SelectedIndices);
				Assert.IsTrue(grid.IsComboShown,"the Status column shows its combo box");
			});
		}

		[TestMethod]
		public void FuncCellIsEditable_RefusesOneCell() {
			RunWithGrid(GridSelectionMode.MultiExtended,editableInMultiSelect:true,grid => {
				grid.FuncCellIsEditable=(col,row) => row!=2;
				grid.ClickCell(1,2);
				Assert.IsNull(grid.EditBox,"row 2 is read-only through FuncCellIsEditable");
				CollectionAssert.AreEqual(new[] { 2 },grid.SelectedIndices,"the row is still selected");
				grid.ClickCell(1,1);
				Assert.IsNotNull(grid.EditBox);
			});
		}

		[TestMethod]
		public void PropertyOff_MultiExtendedOpensNoEditor() {
			RunWithGrid(GridSelectionMode.MultiExtended,editableInMultiSelect:false,grid => {
				grid.ClickCell(1,2);
				CollectionAssert.AreEqual(new[] { 2 },grid.SelectedIndices);
				Assert.IsNull(grid.EditBox,"off by default: today's behaviour");
				Assert.AreEqual(new Point(-1,-1),grid.SelectedCell);
			});
		}

		[TestMethod]
		public void PropertyIgnoredInOneRowMode() {
			RunWithGrid(GridSelectionMode.OneRow,editableInMultiSelect:true,grid => {
				grid.ClickCell(1,2);
				CollectionAssert.AreEqual(new[] { 2 },grid.SelectedIndices);
				Assert.IsNull(grid.EditBox,"only MultiExtended uses the property");
			});
		}

		[TestMethod]
		public void OneCellMode_Unchanged() {
			RunWithGrid(GridSelectionMode.OneCell,editableInMultiSelect:false,grid => {
				grid.ClickCell(1,2);
				Assert.AreEqual(new Point(1,2),grid.SelectedCell);
				Assert.IsNotNull(grid.EditBox,"OneCell opens the editor as before");
			});
		}

		[TestMethod]
		public void DefaultIsOff() {
			StaRunner.Run(() => {
				using GridOD grid=new GridOD();
				Assert.IsFalse(grid.EditableInMultiSelect);
			});
		}
	}
}
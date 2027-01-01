// A grid whose window says something as a cell is left ("Please enter a quantity"): the message takes the focus from the cell's box once more, and the grid must not leave the cell again for that. A window of
// the test alone, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class GridCellMessageTests {
		[TestMethod]
		[Timeout(60000)]
		public void AMessageAsTheCellIsLeft_ComesOnce() {
			int countLeft=0;
			WindowRig.Run(() => {
				using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false,Size=new Size(500,400) };
				GridOD gridOD=new GridOD { SelectionMode=GridSelectionMode.OneCell,Size=new Size(300,200) };
				System.Windows.Forms.TextBox textBoxNext=new System.Windows.Forms.TextBox { Location=new Point(0,250) };
				form.Controls.Add(gridOD);
				form.Controls.Add(textBoxNext);
				gridOD.BeginUpdate();
				gridOD.Columns.Add(new GridColumn("Quantity",100,true));
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add("x");
				gridOD.ListGridRows.Add(gridRow);
				gridOD.EndUpdate();
				gridOD.CellLeave+=(sender,e) => {
					if(++countLeft>5) {
						return;//it would never end
					}
					using Form formMessage=new Form { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,500),ShowInTaskbar=false };
					formMessage.ShowDialog();//the rig closes it
				};
				form.Show();
				gridOD.SetSelected(new Point(0,0));
				Application.DoEvents();
				Assert.IsTrue(WindowRig.Get<TextBoxBase>(gridOD,"textEdit").Focused);
				textBoxNext.Focus();
				Application.DoEvents();
			});
			Assert.AreEqual(1,countLeft);
		}
	}
}

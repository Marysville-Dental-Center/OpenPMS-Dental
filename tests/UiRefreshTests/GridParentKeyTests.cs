// Staff report (2026-12-17; docs/port-notes/FB-4.md): the Delete typed in a Chart group note was taken by Tx Plan's hidden Procedures grid, which
// got the window's keys while the mouse was over where it sits. GridOD.IsParentFormKeyForGrid: which of the window's keys a grid without the focus
// takes. The program check FB4K (WindowChecksTests) presses the key in the program itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace UiRefreshTests {
	[TestClass]
	public class GridParentKeyTests {
		[TestMethod]
		public void HiddenOrDisabledGrid_TakesNoKey() {
			foreach(Keys keys in new[] { Keys.Delete,Keys.Down,Keys.Up,Keys.Space }) {
				Assert.IsFalse(GridOD.IsParentFormKeyForGrid(isVisible:false,isEnabled:true,keys,isTextInputFocused:false),keys+" hidden");
				Assert.IsFalse(GridOD.IsParentFormKeyForGrid(isVisible:true,isEnabled:false,keys,isTextInputFocused:false),keys+" disabled");
			}
		}

		[TestMethod]
		public void WhileTyping_OnlyTheUpAndDownArrowsReachTheGrid() {
			Assert.IsFalse(GridOD.IsParentFormKeyForGrid(true,true,Keys.Delete,isTextInputFocused:true));
			Assert.IsFalse(GridOD.IsParentFormKeyForGrid(true,true,Keys.Back,isTextInputFocused:true));
			Assert.IsFalse(GridOD.IsParentFormKeyForGrid(true,true,Keys.Space,isTextInputFocused:true));
			Assert.IsTrue(GridOD.IsParentFormKeyForGrid(true,true,Keys.Down,isTextInputFocused:true),"a list beside a search box");
			Assert.IsTrue(GridOD.IsParentFormKeyForGrid(true,true,Keys.Up,isTextInputFocused:true),"a list beside a search box");
		}

		[TestMethod]
		public void ShownGrid_NothingTyped_TakesTheKey() {
			//Tx Plan's Delete with the mouse over its Procedures grid, as before
			Assert.IsTrue(GridOD.IsParentFormKeyForGrid(true,true,Keys.Delete,isTextInputFocused:false));
			Assert.IsTrue(GridOD.IsParentFormKeyForGrid(true,true,Keys.Down,isTextInputFocused:false));
		}
	}
}

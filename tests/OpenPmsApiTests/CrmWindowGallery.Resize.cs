// GRID-RESIZE (docs/specs/grid-column-resize.md): the CRM's lists with columns staff resized, for the gallery and the layout audit:
// Recently closed with Contact dragged 60 wider and Note fitted by a double-click on its edge, and the All tab with every column fitted
// and Contact then dragged 400 wider (wider than the list: the horizontal scroll bar).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	public partial class CrmWindowGallery {
		private const string SuffixResized="-resized";

		///<summary>inbox-closed-resized, tab-all-resized: the state without the suffix, laid out at its size, then its list's columns resized
		///through the grid's own header handling.</summary>
		private static FrameworkElement CreateResized(string state) {
			string stateBase=state.Substring(0,state.Length-SuffixResized.Length);
			FrameworkElement frameworkElement=Create(stateBase);
			Size size=new Size(double.IsNaN(frameworkElement.Width) ? 1100 : frameworkElement.Width,double.IsNaN(frameworkElement.Height) ? 620 : frameworkElement.Height);
			frameworkElement.Measure(size);
			frameworkElement.Arrange(new Rect(size));
			frameworkElement.UpdateLayout();
			if(stateBase=="inbox-closed") {
				WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frameworkElement.FindName("gridClosed");
				int indexContact=grid.Columns.GetIndex("Contact");
				int right=grid.Columns[indexContact].State.Right;
				grid.ResizeMouseDownAt(right,1);
				grid.ResizeMouseMoveTo(right+60,isLeftPressed:true);
				grid.ResizeMouseUp();
				int indexNote=grid.Columns.GetIndex("Note");
				grid.ResizeMouseDownAt(grid.Columns[indexNote].State.Right,2);
			}
			else {
				WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frameworkElement.FindName("gridContacts");
				for(int i=0;i<grid.Columns.Count;i++) {
					grid.ResizeMouseDownAt(grid.Columns[i].State.Right,2);
				}
				int rightContact=grid.Columns[0].State.Right;
				grid.ResizeMouseDownAt(rightContact,1);
				grid.ResizeMouseMoveTo(rightContact+400,isLeftPressed:true);
				grid.ResizeMouseUp();
			}
			frameworkElement.UpdateLayout();
			return frameworkElement;
		}
	}
}

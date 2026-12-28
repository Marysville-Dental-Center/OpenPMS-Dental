// A right-click menu item that a module adds to a grid while it fills it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	///<summary>The program's own items in a grid's right-click menu.</summary>
	public static class GridMenuL {
		///<summary>Adds the item, hidden until openingHandler shows it for the row clicked. A module fills its grid at every refresh: the item and its
		///handlers are added the first time only. A grid without a menu of its own gets one, which the grid completes with its own items.</summary>
		public static void AddItemOnce(GridOD grid,string name,string text,EventHandler clickHandler,CancelEventHandler openingHandler) {
			if(grid.ContextMenuStrip==null || !grid.DoAddGridItemsToContextMenuStrip) {//Also the grid's own strip, made by a right click on the empty grid (lead fix at S3a-M2's merge)
				grid.ContextMenuStrip=new ContextMenuStrip();
				grid.DoAddGridItemsToContextMenuStrip=true;
			}
			ContextMenuStrip contextMenuStrip=grid.ContextMenuStrip;
			if(contextMenuStrip.Items.ContainsKey(name)) {
				return;
			}
			ToolStripMenuItem menuItem=new ToolStripMenuItem { Name=name,Text=text,Enabled=false,Visible=false };
			menuItem.Click+=clickHandler;
			contextMenuStrip.Items.Add(menuItem);
			contextMenuStrip.Opening+=openingHandler;
		}
	}
}

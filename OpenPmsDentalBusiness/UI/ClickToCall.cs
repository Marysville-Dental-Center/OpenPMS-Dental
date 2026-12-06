// Click to call (CRM-3c, docs/specs/click-to-call.md, section 7.2): the one helper every WinForms window uses, so a window adds a line, not
// logic. AddToField puts the call button inside a phone text box, AddToGrid adds a row's Call items to a list grid's right-click menu,
// AddToDetailsGrid puts the call button in a field/value grid's phone cells, AddToMenu adds Call items to a window's own menu. The dialer is
// the main window's (IClickToCallHost among the open windows) unless a caller (a test) passes one. While this workstation's softphone is
// off every window is exactly as without click to call. Here, beside GridOD, because the grid's phone columns use it too. No static mutable
// state: each attachment keeps its state in its own object, released with its control.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental.UI {
	public static class ClickToCall {
		///<summary>The name every Call menu item has (the tests and the audit find them by it).</summary>
		public const string MenuItemName="menuItemClickToCall";

		///<summary>The main window's dialer, found among the open windows (a WPF window is shown in a WinForms frame, so the same list serves it);
		///null before the main window has loaded and in the tests.</summary>
		public static IClickToCallDialer? FindDialer() {
			FormCollection formCollection=Application.OpenForms;
			for(int i=0;i<formCollection.Count;i++) {
				if(formCollection[i] is IClickToCallHost clickToCallHost && clickToCallHost.ClickToCallDialer!=null) {
					return clickToCallHost.ClickToCallDialer;
				}
			}
			return null;
		}

		///<summary>True when this workstation's softphone is on (the controls show, enabled or not). The DentalTek bridge's places dial through
		///it only while this is false (section 5).</summary>
		public static bool IsOn(IClickToCallDialer? clickToCallDialer=null) {
			IClickToCallDialer? clickToCallDialerFound=clickToCallDialer??FindDialer();
			return clickToCallDialerFound!=null && clickToCallDialerFound.State!=ClickToCallState.Absent;
		}

		///<summary>The name a log line gives the window of control (its class), never a number.</summary>
		public static string GetSourceWindow(Control? control) {
			return control?.FindForm()?.GetType().Name??control?.GetType().Name??"";
		}

		#region Menu items
		///<summary>The Call items for targets: "Call Home (555)555-0123", one per number that parses, each with the Call icon; disabled with the
		///reason while not registered; none while the softphone is off. A click dials (no confirmation, section 5).</summary>
		public static List<ToolStripItem> CreateMenuItems(IEnumerable<CallTarget>? targets,IClickToCallDialer? clickToCallDialer,string sourceWindow,float scale) {
			List<ToolStripItem> listItems=new List<ToolStripItem>();
			if(targets==null || clickToCallDialer==null) {
				return listItems;
			}
			ClickToCallState state=clickToCallDialer.State;
			if(state==ClickToCallState.Absent) {
				return listItems;
			}
			foreach(CallTarget callTarget in targets) {
				if(callTarget==null || !callTarget.IsValid) {
					continue;
				}
				bool isEnabled=state==ClickToCallState.Ready;
				System.Drawing.Bitmap bitmap=ClickToCallLook.GetMenuImage(scale,isEnabled);
				CallTarget callTargetItem=callTarget;
				ToolStripMenuItem toolStripMenuItem=new ToolStripMenuItem(callTarget.MenuText,bitmap,(sender,e) => clickToCallDialer.Dial(callTargetItem,sourceWindow)) {
					Name=MenuItemName,
					Enabled=isEnabled,
					ToolTipText=isEnabled ? "" : ClickToCallTexts.NotRegistered,
				};
				toolStripMenuItem.Disposed+=(sender,e) => bitmap.Dispose();
				listItems.Add(toolStripMenuItem);
			}
			return listItems;
		}

		///<summary>GridOD's phone columns (GridColumn.IsPhoneNumber): "Call &lt;number&gt;" for a cell's text, parsed; none when it does not parse
		///or the softphone is off.</summary>
		public static List<ToolStripItem> GetItemsForPhoneText(Control control,string? text) {
			IClickToCallDialer? clickToCallDialer=FindDialer();
			if(clickToCallDialer==null || clickToCallDialer.State==ClickToCallState.Absent) {
				return new List<ToolStripItem>();
			}
			return CreateMenuItems(CallTargets.ForNumber(CallKind.Other,text),clickToCallDialer,GetSourceWindow(control),GetScale(control));
		}

		///<summary>A patient's numbers for a list's row (CallTargets.ForPatient; the patient read when the menu opens, so only while the softphone is
		///on). None for 0 or a patient not found.</summary>
		public static List<CallTarget> GetPatientTargets(long patNum) {
			if(patNum<=0) {
				return new List<CallTarget>();
			}
			return CallTargets.ForPatient(OpenPmsDentalBusiness.Patients.GetPat(patNum));
		}

		public static float GetScale(Control? control) {
			return control==null ? 1f : Math.Max(1f,control.DeviceDpi/96f);
		}
		#endregion Menu items

		#region Attach
		///<summary>The call button inside a phone text box (ValidPhone or TextBox), at its right edge; Ctrl+Enter calls; the tool tip names the
		///number. Call after the window's InitializeLayoutManager (the constructor or Load). Null when no dialer is found (the softphone's main
		///window is not up): the box stays as it is.</summary>
		public static ClickToCallField? AddToField(TextBox textBox,CallKind kind,Func<long>? funcGetPatNum=null,IClickToCallDialer? clickToCallDialer=null) {
			clickToCallDialer??=FindDialer();
			if(textBox==null || clickToCallDialer==null) {
				return null;
			}
			return new ClickToCallField(textBox,kind,funcGetPatNum,clickToCallDialer);
		}

		///<summary>A list grid: the row's menu gets a Call item for each number funcGetTargets gives for the row (its index); the patient's numbers
		///in CallTargets.ForPatient's order. Nothing is added while the softphone is off.</summary>
		public static void AddToGrid(GridOD gridOD,Func<int,IEnumerable<CallTarget>?> funcGetTargets,IClickToCallDialer? clickToCallDialer=null) {
			if(gridOD==null || funcGetTargets==null) {
				return;
			}
			gridOD.AddMenuItemProvider((row,col) => {
				IClickToCallDialer? clickToCallDialerNow=clickToCallDialer??FindDialer();
				if(clickToCallDialerNow==null || clickToCallDialerNow.State==ClickToCallState.Absent) {
					return Enumerable.Empty<ToolStripItem>();
				}
				return CreateMenuItems(funcGetTargets(row),clickToCallDialerNow,GetSourceWindow(gridOD),GetScale(gridOD));
			});
		}

		///<summary>A grid of one record's details (field and value rows): the call button at the right end of each phone row's value cell
		///(funcGetTarget gives the row's number, null for a row without one) and the same Call item in the row's menu. The button is enabled when
		///registered, disabled with the reason when not, absent while the softphone is off.</summary>
		public static void AddToDetailsGrid(GridOD gridOD,Func<GridRow,CallTarget?> funcGetTarget,int columnValue=-1,IClickToCallDialer? clickToCallDialer=null) {
			if(gridOD==null || funcGetTarget==null) {
				return;
			}
			ClickToCallDetailsGrid clickToCallDetailsGrid=new ClickToCallDetailsGrid(gridOD,funcGetTarget,columnValue,clickToCallDialer);
			clickToCallDetailsGrid.Attach();
		}

		///<summary>A window's own menu (an appointment's, a list box's, a label's): each time it opens, its Call items (funcGetTargets) go in after
		///its own items, under a separator; none while the softphone is off.</summary>
		public static void AddToMenu(ContextMenuStrip contextMenuStrip,Func<IEnumerable<CallTarget>?> funcGetTargets,IClickToCallDialer? clickToCallDialer=null) {
			if(contextMenuStrip==null || funcGetTargets==null) {
				return;
			}
			List<ToolStripItem> listItemsAdded=new List<ToolStripItem>();
			contextMenuStrip.Opening+=(sender,e) => {
				foreach(ToolStripItem toolStripItem in listItemsAdded) {
					contextMenuStrip.Items.Remove(toolStripItem);
					toolStripItem.Dispose();
				}
				listItemsAdded.Clear();
				IClickToCallDialer? clickToCallDialerNow=clickToCallDialer??FindDialer();
				if(clickToCallDialerNow==null || clickToCallDialerNow.State==ClickToCallState.Absent) {
					return;
				}
				Control? control=contextMenuStrip.SourceControl;
				List<ToolStripItem> listItems=CreateMenuItems(funcGetTargets(),clickToCallDialerNow,GetSourceWindow(control),GetScale(control));
				if(listItems.Count==0) {
					return;
				}
				if(contextMenuStrip.Items.Cast<ToolStripItem>().Any(x => x.Available && !(x is ToolStripSeparator))) {
					listItems.Insert(0,new ToolStripSeparator());
				}
				foreach(ToolStripItem toolStripItem in listItems) {
					contextMenuStrip.Items.Add(toolStripItem);
					listItemsAdded.Add(toolStripItem);
				}
				e.Cancel=false;
			};
		}
		///<summary>The query window's grid (section 7.3): a column whose untranslated name (the SQL column's) names a phone (HmPhone, WkPhone,
		///WirelessPhone, Phone, Phone2, Telephone, ICEPhone) offers "Call &lt;number&gt;" in the right-clicked cell's menu. The grid gets a menu with no
		///item of its own when it has none, which never opens while the softphone is off.</summary>
		public static void AddToDataGridView(DataGridView dataGridView,IClickToCallDialer? clickToCallDialer=null) {
			if(dataGridView==null) {
				return;
			}
			Point pointCell=new Point(-1,-1);
			dataGridView.CellMouseDown+=(sender,e) => {
				if(e.Button==MouseButtons.Right) {
					pointCell=new Point(e.ColumnIndex,e.RowIndex);
				}
			};
			if(dataGridView.ContextMenuStrip==null) {
				ContextMenuStrip contextMenuStrip=new ContextMenuStrip();
				dataGridView.ContextMenuStrip=contextMenuStrip;
				dataGridView.Disposed+=(sender,e) => contextMenuStrip.Dispose();
			}
			AddToMenu(dataGridView.ContextMenuStrip,() => {
				if(pointCell.X<0 || pointCell.Y<0 || pointCell.X>=dataGridView.Columns.Count || pointCell.Y>=dataGridView.Rows.Count
					|| !IsPhoneColumnName(dataGridView.Columns[pointCell.X].Name))
				{
					return null;
				}
				return CallTargets.ForNumber(CallKind.Other,dataGridView.Rows[pointCell.Y].Cells[pointCell.X].FormattedValue?.ToString());
			},clickToCallDialer);
		}

		///<summary>The SQL column names of the phone fields of the tables (the query window marks those columns).</summary>
		public static bool IsPhoneColumnName(string? name) {
			string[] arrayNames={ "HmPhone","WkPhone","WirelessPhone","Phone","Phone2","Telephone","ICEPhone" };
			return name!=null && arrayNames.Any(x => string.Equals(x,name,StringComparison.OrdinalIgnoreCase));
		}
		#endregion Attach
	}

	///<summary>AddToDetailsGrid's state for one grid: the cell buttons, their clicks and the menu items; the grid is drawn again when the
	///softphone's state changes, and the listener goes with the grid.</summary>
	internal sealed class ClickToCallDetailsGrid {
		private readonly GridOD _gridOD;
		private readonly Func<GridRow,CallTarget?> _funcGetTarget;
		private readonly int _columnValue;
		private readonly IClickToCallDialer? _clickToCallDialer;
		private IClickToCallDialer? _clickToCallDialerListened;

		public ClickToCallDetailsGrid(GridOD gridOD,Func<GridRow,CallTarget?> funcGetTarget,int columnValue,IClickToCallDialer? clickToCallDialer) {
			_gridOD=gridOD;
			_funcGetTarget=funcGetTarget;
			_columnValue=columnValue;
			_clickToCallDialer=clickToCallDialer;
		}

		private IClickToCallDialer? GetDialer() {
			return _clickToCallDialer??ClickToCall.FindDialer();
		}

		private int GetColumnValue() {
			return _columnValue>=0 ? _columnValue : _gridOD.Columns.Count-1;
		}

		public void Attach() {
			_gridOD.FuncGetCellAction=GetCellAction;
			_gridOD.CellActionClick+=GridOD_CellActionClick;
			ClickToCall.AddToGrid(_gridOD,row => {
				if(row<0 || row>=_gridOD.ListGridRows.Count) {
					return null;
				}
				CallTarget? callTarget=_funcGetTarget(_gridOD.ListGridRows[row]);
				return callTarget==null ? null : new[] { callTarget };
			},_clickToCallDialer);
			_clickToCallDialerListened=GetDialer();
			if(_clickToCallDialerListened!=null) {
				_clickToCallDialerListened.StateChanged+=Dialer_StateChanged;
				_gridOD.Disposed+=GridOD_Disposed;
			}
		}

		private GridCellAction? GetCellAction(GridRow gridRow,int col) {
			if(col!=GetColumnValue()) {
				return null;
			}
			IClickToCallDialer? clickToCallDialer=GetDialer();
			if(clickToCallDialer==null || clickToCallDialer.State==ClickToCallState.Absent) {
				return null;
			}
			CallTarget? callTarget=_funcGetTarget(gridRow);
			if(callTarget==null || !callTarget.IsValid) {
				return null;
			}
			return new GridCellAction {
				IsEnabled=clickToCallDialer.State==ClickToCallState.Ready,
				ToolTipText=ClickToCallTexts.GetToolTip(clickToCallDialer.State,callTarget,hasKey:false),
				Tag=callTarget,
			};
		}

		private void GridOD_CellActionClick(object? sender,ODGridClickEventArgs e) {
			if(e.Row<0 || e.Row>=_gridOD.ListGridRows.Count) {
				return;
			}
			IClickToCallDialer? clickToCallDialer=GetDialer();
			CallTarget? callTarget=_funcGetTarget(_gridOD.ListGridRows[e.Row]);
			if(clickToCallDialer==null || callTarget==null) {
				return;
			}
			clickToCallDialer.Dial(callTarget,ClickToCall.GetSourceWindow(_gridOD));
		}

		private void Dialer_StateChanged(object? sender,EventArgs e) {
			if(!_gridOD.IsDisposed) {
				_gridOD.Invalidate();
			}
		}

		private void GridOD_Disposed(object? sender,EventArgs e) {
			if(_clickToCallDialerListened!=null) {
				_clickToCallDialerListened.StateChanged-=Dialer_StateChanged;
				_clickToCallDialerListened=null;
			}
		}
	}
}

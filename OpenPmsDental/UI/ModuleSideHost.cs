// FB-2c (docs/specs/fb2-modules-side-by-side.md, 5.11): the right side of the main window's module area. A panel docked right in the module area
// holds a second module, moved there with LayoutManagerForms.TransferTo (one instance, as for a module's own window); a splitter left of it moves
// the border; the "Beside *module*:" chooser is a thin row above the right module, so it covers none of the module's toolbar (the gallery
// audit: at a right side 960 px wide, the toolbar row has no free end). The main window decides what is shown
// (FormOpenDentalModuleRight.cs); this class only holds and lays out. The panels stay the last children of the module area, so the layout
// manager docks them before the module that fills the rest.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI {
	public class ModuleSideHost {
		///<summary>The splitter's width at 96 dpi.</summary>
		public const int WIDTH_SPLITTER=5;
		///<summary>The chooser's size at 96 dpi: the label, the list and the close mark, one toolbar row high.</summary>
		public static readonly Size SizeChooser96=new Size(300,25);
		private readonly LayoutManagerForms _layoutManager;
		private readonly Control _controlHost;
		private Panel? _panelRight;
		private Panel? _panelSplitter;
		private Panel? _panelChooser;
		private System.Windows.Forms.Label? _labelChooser;
		private ComboBox? _comboChooser;
		private Button? _buttonClose;
		private bool _isDragging;
		///<summary>The module shown on the right, null when none.</summary>
		public Control? ControlRight { get; private set; }
		///<summary>The user chose another item in the chooser (its Tag is the item's object).</summary>
		public event EventHandler<object?>? EventChosen;
		///<summary>The user clicked the chooser's close mark.</summary>
		public event EventHandler? EventClosed;
		///<summary>The user moved the splitter: the left module's new width at 96 dpi, before limits.</summary>
		public event EventHandler<int>? EventSplitterMoved;

		public ModuleSideHost(LayoutManagerForms layoutManager,Control controlHost) {
			_layoutManager=layoutManager;
			_controlHost=controlHost;
		}

		public Panel? PanelRight => _panelRight;

		private void EnsureCreated() {
			if(_panelRight!=null) {
				return;
			}
			_panelSplitter=new Panel { Name="panelModuleSplitter",Dock=DockStyle.Right,Width=0,Visible=false,Cursor=Cursors.VSplit,BackColor=UiTheme.Gridline };
			_panelSplitter.MouseDown+=(sender,e) => _isDragging=e.Button==MouseButtons.Left;
			_panelSplitter.MouseUp+=(sender,e) => _isDragging=false;
			_panelSplitter.MouseMove+=Splitter_MouseMove;
			_layoutManager.Add(_panelSplitter,_controlHost);
			_panelRight=new Panel { Name="panelModuleRight",Dock=DockStyle.Right,Width=0,Visible=false,BackColor=UiTheme.Surface };
			_layoutManager.Add(_panelRight,_controlHost);
			//The chooser row at 96 dpi: docked at the top of the right side, SizeChooser96 high; the label, the list and the close mark anchored to its
			//right end. Made SizeChooser96 wide and scaled before it is added; the layout manager keeps the anchors as the row widens.
			_panelChooser=new Panel { Name="panelModuleChooser",BackColor=UiTheme.SurfaceSubtle,Dock=DockStyle.Top,
				Bounds=new Rectangle(0,0,_layoutManager.Scale(SizeChooser96.Width),_layoutManager.Scale(SizeChooser96.Height)) };
			_labelChooser=new System.Windows.Forms.Label { Name="labelModuleChooser",TextAlign=ContentAlignment.MiddleRight,AutoSize=false,
				Anchor=AnchorStyles.Top|AnchorStyles.Right,Bounds=new Rectangle(0,0,_layoutManager.Scale(130),_layoutManager.Scale(25)) };
			_comboChooser=new ComboBox { Name="comboModuleChooser",Anchor=AnchorStyles.Top|AnchorStyles.Right,
				Bounds=new Rectangle(_layoutManager.Scale(134),_layoutManager.Scale(2),_layoutManager.Scale(140),_layoutManager.Scale(21)) };
			_comboChooser.SelectionChangeCommitted+=(sender,e) => {
				if(_comboChooser.SelectedIndex>-1) {
					EventChosen?.Invoke(this,_comboChooser.Items.GetObjectAt(_comboChooser.SelectedIndex));
				}
			};
			_buttonClose=new Button { Name="butModuleChooserClose",Text="x",Anchor=AnchorStyles.Top|AnchorStyles.Right,Bounds=new Rectangle(_layoutManager.Scale(278),_layoutManager.Scale(2),
				_layoutManager.Scale(20),_layoutManager.Scale(21)) };
			_buttonClose.Click+=(sender,e) => EventClosed?.Invoke(this,EventArgs.Empty);
			_panelChooser.Controls.Add(_labelChooser);
			_panelChooser.Controls.Add(_comboChooser);
			_panelChooser.Controls.Add(_buttonClose);
			_layoutManager.Add(_panelChooser,_panelRight);
		}

		///<summary>Keeps the splitter and the right panel the last children of the module area: docked first, so the module on the left fills the
		///rest. Called after anything is added to the module area.</summary>
		public void KeepPanelsLast() {
			if(_panelRight==null || _panelSplitter==null) {
				return;
			}
			_controlHost.Controls.SetChildIndex(_panelSplitter,_controlHost.Controls.Count-1);
			_controlHost.Controls.SetChildIndex(_panelRight,_controlHost.Controls.Count-1);
		}

		///<summary>Moves the module into the right side, widthRight96 wide, and shows it.</summary>
		public void Show(Control controlModule,int widthRight96) {
			EnsureCreated();
			_panelRight!.Visible=true;
			_panelSplitter!.Visible=true;
			SetWidths(widthRight96);
			_layoutManager.TransferTo(_layoutManager,controlModule,_panelRight);
			ControlRight=controlModule;
			controlModule.Visible=true;
			LayOut();
		}

		///<summary>Moves the module on the right back into the module area, not shown, and hides the right side.</summary>
		public Control? Release() {
			Control? control=ControlRight;
			if(control==null || _panelRight==null) {
				return null;
			}
			control.Visible=false;
			_layoutManager.TransferTo(_layoutManager,control,_controlHost);
			ControlRight=null;
			_panelRight.Visible=false;
			_panelSplitter!.Visible=false;
			SetWidths(0);
			LayOut();
			return control;
		}

		///<summary>The right side's width at 96 dpi (0 hides it), then the module area laid out again.</summary>
		public void SetWidthRight96(int widthRight96) {
			if(_panelRight==null) {
				return;
			}
			SetWidths(widthRight96);
			LayOut();
		}

		private void SetWidths(int widthRight96) {
			_layoutManager.MoveWidth(_panelRight!,_layoutManager.Scale(widthRight96));
			_layoutManager.MoveWidth(_panelSplitter!,widthRight96==0 ? 0 : _layoutManager.Scale(WIDTH_SPLITTER));
		}

		///<summary>The module area and the right side laid out. The chooser row is kept the right side's last child, so it is docked before the
		///module that fills the rest below it.</summary>
		public void LayOut() {
			KeepPanelsLast();
			if(_panelRight!=null && _panelChooser!=null) {
				_panelRight.Controls.SetChildIndex(_panelChooser,_panelRight.Controls.Count-1);
			}
			_layoutManager.LayoutControlBoundsAndFonts(_controlHost);
		}

		///<summary>The chooser's label ("Beside Family:"), its items (text and object) and the one selected.</summary>
		public void SetChooser(string label,IReadOnlyList<KeyValuePair<string,object?>> listItems,int idxSelected) {
			EnsureCreated();
			_labelChooser!.Text=label;
			_comboChooser!.Items.Clear();
			foreach(KeyValuePair<string,object?> item in listItems) {
				_comboChooser.Items.Add(item.Key,item.Value);
			}
			_comboChooser.SelectedIndex=idxSelected;
		}

		private void Splitter_MouseMove(object? sender,MouseEventArgs e) {
			if(!_isDragging || _panelSplitter==null) {
				return;
			}
			int xInHost=_controlHost.PointToClient(_panelSplitter.PointToScreen(e.Location)).X;
			EventSplitterMoved?.Invoke(this,_layoutManager.Unscale(xInHost));
		}
	}
}

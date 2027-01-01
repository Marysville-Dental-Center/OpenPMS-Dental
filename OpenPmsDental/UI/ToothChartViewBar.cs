// VIEW-DRAG (docs/specs/tooth-chart-view.md): what stands over a tooth chart that can be turned: the buttons for the tongue side and back to the normal view, the line that says how the teeth are seen, and the same in the menu.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using SparksToothChart;

namespace OpenPmsDental.UI {
	///<summary>For the Chart module's tooth chart and the big one. Makes the chart's view changeable; a chart without a bar stays in the normal view.</summary>
	public sealed class ToothChartViewBar {
		private const int WIDTH_BUTTON_96=80;
		private const int HEIGHT_BUTTON_96=24;
		///<summary>Over the roots of the usual chart's back teeth there is room for no more.</summary>
		private const int HEIGHT_BUTTON_LOW_96=17;
		private const int GAP_96=4;
		private readonly ToothChartWrapper _toothChartWrapper;
		private readonly LayoutManagerForms _layoutManager;
		private readonly ContextMenuStrip _contextMenuStrip;
		private readonly Button _butTongueSide;
		private readonly Button _butNormalView;
		private readonly ToolStripMenuItem _menuItemTongueSide;
		private readonly ToolStripMenuItem _menuItemNormalView;
		///<summary>The buttons cover nothing where they stand (ToothChartViewPlaces).</summary>
		private bool _isRoom;
		private bool _isTongueSideShown;
		private bool _isChangedShown;

		///<summary>contextMenuStrip: the chart's menu, which a click of the right button opens.</summary>
		public ToothChartViewBar(ToothChartWrapper toothChartWrapper,LayoutManagerForms layoutManager,Control parent,ContextMenuStrip contextMenuStrip) {
			_toothChartWrapper=toothChartWrapper;
			_layoutManager=layoutManager;
			_contextMenuStrip=contextMenuStrip;
			_butTongueSide=MakeButton("butToothChartTongueSide");
			_butTongueSide.Click+=(sender,e) => ToggleTongueSide();
			_butNormalView=MakeButton("butToothChartNormalView");
			_butNormalView.Text=Lan.g("ToothChartView","Normal View");
			_butNormalView.Click+=(sender,e) => _toothChartWrapper.ResetView();
			_menuItemTongueSide=new ToolStripMenuItem(Lan.g("ToothChartView","Tongue Side")) { Name="menuItemToothChartTongueSide" };
			_menuItemTongueSide.Click+=(sender,e) => ToggleTongueSide();
			_menuItemNormalView=new ToolStripMenuItem(Lan.g("ToothChartView","Normal View")) { Name="menuItemToothChartNormalView" };
			_menuItemNormalView.Click+=(sender,e) => _toothChartWrapper.ResetView();
			contextMenuStrip.Items.Add(_menuItemTongueSide);
			contextMenuStrip.Items.Add(_menuItemNormalView);
			contextMenuStrip.Opening+=(sender,e) => ShowState();
			Place();
			layoutManager.Add(_butTongueSide,parent);
			layoutManager.Add(_butNormalView,parent);
			_toothChartWrapper.SizeChanged+=(sender,e) => {
				Place();
				ShowState();
			};
			_toothChartWrapper.ViewChanged+=(sender,e) => ShowState();
			_toothChartWrapper.RightClicked+=(sender,e) => _contextMenuStrip.Show(_toothChartWrapper,e.Location);
			_toothChartWrapper.IsViewChangeable=true;
			ShowState();
		}

		private static Button MakeButton(string name) {
			return new Button { Name=name,Visible=false };
		}

		private void ToggleTongueSide() {
			if(_toothChartWrapper.CursorTool!=CursorTool.Pointer) {
				MsgBox.Show("ToothChartView","Choose the pointer on the Draw tab first. What is drawn on the chart belongs to the normal view.");
				return;
			}
			_toothChartWrapper.SetTongueSide(!_toothChartWrapper.View.IsTongueSide);
		}

		///<summary>After the chart was moved or got another size.</summary>
		public void Place() {
			Size sizeButton=new Size(_layoutManager.Scale(WIDTH_BUTTON_96),_layoutManager.Scale(HEIGHT_BUTTON_96));
			_isRoom=ToothChartViewPlaces.GetButtons(_toothChartWrapper.TcData,sizeButton,_layoutManager.Scale(HEIGHT_BUTTON_LOW_96),_layoutManager.Scale(GAP_96),
				out Rectangle rectangleTongueSide,out Rectangle rectangleNormalView);
			Move(_butTongueSide,rectangleTongueSide);
			Move(_butNormalView,rectangleNormalView);
		}

		private void Move(Button button,Rectangle rectangle) {
			rectangle.Offset(_toothChartWrapper.Location);
			if(button.Parent==null) {
				button.Bounds=rectangle;
				return;
			}
			_layoutManager.Move(button,rectangle);
		}

		private void ShowState() {
			ToothChartView view=_toothChartWrapper.View;
			bool isAvailable=_toothChartWrapper.IsViewAvailable;
			bool isChanged=isAvailable && view.IsChanged;
			_menuItemTongueSide.Available=isAvailable;
			_menuItemTongueSide.Checked=view.IsTongueSide;
			_menuItemNormalView.Available=isAvailable;
			_menuItemNormalView.Enabled=isChanged;
			bool isDrawingHidden=isChanged && view.IsAngleChanged && _toothChartWrapper.HasDrawings;
			if(isChanged && !_isChangedShown) {
				Place();//by the watches that are there now
			}
			Rectangle[] arrayTaken=new[] { _butTongueSide.Bounds,_butNormalView.Bounds };
			for(int i=0;i<arrayTaken.Length;i++) {
				arrayTaken[i].Offset(-_toothChartWrapper.Left,-_toothChartWrapper.Top);
			}
			_toothChartWrapper.SetTextsOfView(isChanged ? GetText(view) : "",isDrawingHidden ? Lan.g("ToothChartView","Drawings and text hidden") : "",arrayTaken);
			_butTongueSide.Text=view.IsTongueSide ? Lan.g("ToothChartView","Front Side") : Lan.g("ToothChartView","Tongue Side");//what a click shows
			ShowButton(_butTongueSide,isChanged || (isAvailable && _isRoom),ref _isTongueSideShown);//nothing may stand over a tooth in the normal view: there it is in the menu
			ShowButton(_butNormalView,isChanged,ref _isChangedShown);
		}

		private static void ShowButton(Button button,bool isShown,ref bool wasShown) {
			if(wasShown==isShown) {
				return;
			}
			wasShown=isShown;//Visible itself says false whenever the window is hidden
			button.Visible=isShown;
			if(isShown) {
				button.BringToFront();
			}
		}

		///<summary>How the teeth are seen, for the foot of the chart. Short: there is room for it only under the back teeth.</summary>
		public static string GetText(ToothChartView view) {
			if(view.IsTongueSide) {
				return Lan.g("ToothChartView","Seen from the tongue side");
			}
			if(view.IsAngleChanged) {
				return Lan.g("ToothChartView","Seen from another angle");
			}
			return Lan.g("ToothChartView","Zoomed in");
		}
	}
}

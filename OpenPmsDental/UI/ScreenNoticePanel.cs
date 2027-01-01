// API-READS, piece S3 (docs/specs/api-reads.md, section 5.3; docs/port-notes/READS-S3.md): what lies over a module's content while its answer is on the way, and says why when there is none. It takes every
// click, so nobody works in one patient's content while the next is being loaded. ScreenLoadNotice says when. The schedule draws the same text itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI {
	///<summary>Added to the module or window once (LayoutManager.Add), above everything else, and hidden while the content is right.</summary>
	public sealed class ScreenNoticePanel:Control {
		private const TextFormatFlags FLAGS=TextFormatFlags.HorizontalCenter|TextFormatFlags.Top|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;
		private readonly LayoutManagerForms _layoutManager;
		private readonly Func<ScreenLoadNoticeKind,Rectangle> _funcGetBounds;
		///<summary>The module has let the keyboard go (HeldCommands), and gets it back when its patient is there.</summary>
		private bool _isLetGo;
		private Control? _controlActiveBefore;

		///<summary>funcGetBounds: what it covers.</summary>
		public ScreenNoticePanel(LayoutManagerForms layoutManager,Func<ScreenLoadNoticeKind,Rectangle> funcGetBounds) {
			_layoutManager=layoutManager;
			_funcGetBounds=funcGetBounds;
			Name="screenNoticePanel";
			Visible=false;
			TabStop=false;
			//No buffer and no background: while the answer is on its way nothing is painted, so the old content stays on the screen under it.
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw,true);
			SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable,false);
		}

		public ScreenLoadNoticeKind Kind { get; private set; }

		///<summary>None hides it. text: for Loading and Failed.</summary>
		public void SetNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			Kind=screenLoadNoticeKind;
			Text=text;
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.None) {
				GiveBack();//first: hiding what has the keyboard gives it to the next control, whichever that is
				Visible=false;
				return;
			}
			Place();
			if(!Visible) {
				BringToFront();
				Visible=true;
			}
			if(!_isLetGo && Parent is ContainerControl module && module is IHoldsCommands holdsCommands && holdsCommands.IsHoldingCommands) {
				_isLetGo=true;
				_controlActiveBefore=module.ActiveControl;
				HeldCommands.LetGo(module,this);
			}
			Invalidate();
		}

		private void GiveBack() {
			if(!_isLetGo) {
				return;
			}
			_isLetGo=false;
			Control? controlActive=_controlActiveBefore;
			_controlActiveBefore=null;
			if(Parent is ContainerControl module && module.ActiveControl==this) {//else somebody has chosen another place meanwhile
				module.ActiveControl=controlActive!=null && !controlActive.IsDisposed && controlActive.CanSelect && module.Contains(controlActive) ? controlActive : null;
			}
		}

		///<summary>When what it covers has moved. Through the layout manager, which knows the place of each control.</summary>
		public void Place() {
			if(Kind==ScreenLoadNoticeKind.None) {
				return;
			}
			Rectangle bounds=_funcGetBounds(Kind);
			_layoutManager.Move(this,bounds);
			Bounds=bounds;//of a module that has no layout manager yet
		}

		///<summary>The layout manager rounds each control's place by itself: an edge of what is covered would show beside it.</summary>
		protected override void OnLocationChanged(EventArgs e) {
			base.OnLocationChanged(e);
			Place();
		}

		protected override void OnSizeChanged(EventArgs e) {
			base.OnSizeChanged(e);
			Place();
		}

		///<summary>While it has the keyboard of the module, Tab and the arrows do not carry it to a button or a box of the patient before.</summary>
		protected override bool ProcessDialogKey(Keys keyData) {
			if(_isLetGo && (keyData & (Keys.Control|Keys.Alt))==Keys.None && (keyData & Keys.KeyCode).In(Keys.Tab,Keys.Left,Keys.Right,Keys.Up,Keys.Down)) {
				return true;
			}
			return base.ProcessDialogKey(keyData);
		}

		///<summary>What is typed on meanwhile goes nowhere. Without this a plain letter presses the button that has it as its access key, as in a window without a box.</summary>
		protected override bool ProcessDialogChar(char charCode) {
			if(_isLetGo && (ModifierKeys & Keys.Alt)==Keys.None) {
				return true;
			}
			return base.ProcessDialogChar(charCode);
		}

		protected override void OnPaint(PaintEventArgs e) {
			if(Kind!=ScreenLoadNoticeKind.Waiting) {
				Draw(e.Graphics,Size,Text,_layoutManager);
			}
		}

		///<summary>The text at the top of an empty content.</summary>
		public static void Draw(Graphics g,Size size,string text,LayoutManagerForms layoutManager) {
			g.Clear(UiTheme.Surface);//a rectangle would be smoothed at its edges, and what is under it would show through there
			if(text=="") {
				return;
			}
			using Font font=MakeFont(layoutManager);
			TextRenderer.DrawText(g,text,font,GetRectangle(size,layoutManager),UiTheme.Text,FLAGS);
		}

		private static Font MakeFont(LayoutManagerForms layoutManager) {
			return new Font(UiTheme.FontBody.FontFamily,layoutManager.ScaleFontODZoom(UiTheme.FontBody.SizeInPoints));//by the zoom only: Windows scales points by the monitor itself
		}

		private static Rectangle GetRectangle(Size size,LayoutManagerForms layoutManager) {
			int pad=layoutManager.Scale(24);
			return new Rectangle(pad,pad,Math.Max(1,size.Width-2*pad),Math.Max(1,size.Height-2*pad));
		}

		///<summary>Where the text ends, for a button under it.</summary>
		public static int GetTextBottom(Size size,string text,LayoutManagerForms layoutManager) {
			using Font font=MakeFont(layoutManager);
			Rectangle rectangle=GetRectangle(size,layoutManager);
			return rectangle.Top+TextRenderer.MeasureText(text,font,rectangle.Size,FLAGS).Height;
		}
	}
}

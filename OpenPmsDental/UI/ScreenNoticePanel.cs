// API-READS, piece S3 (docs/specs/api-reads.md, section 5.3; docs/port-notes/READS-S3.md): what lies over a module's content while its answer is on the way, and says why when there is none. It takes every
// click, so nobody works in one patient's content while the next is being loaded. ScreenLoadNotice says when. The schedule draws the same text itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI {
	///<summary>Added to the module once, above everything else, and hidden while the content is right.</summary>
	public sealed class ScreenNoticePanel:Control {
		private readonly LayoutManagerForms _layoutManager;

		public ScreenNoticePanel(LayoutManagerForms layoutManager) {
			_layoutManager=layoutManager;
			Name="screenNoticePanel";
			Visible=false;
			TabStop=false;
			//No buffer and no background: while the answer is on its way nothing is painted, so the old content stays on the screen under it.
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw,true);
			SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable,false);
		}

		public ScreenLoadNoticeKind Kind { get; private set; }

		///<summary>None hides it. text: for Loading and Failed. bounds: what it covers.</summary>
		public void SetNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text,Rectangle bounds) {
			Kind=screenLoadNoticeKind;
			Text=text;
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.None) {
				Visible=false;
				return;
			}
			Bounds=bounds;
			if(!Visible) {
				BringToFront();
				Visible=true;
			}
			Invalidate();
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
			using Font font=new Font(UiTheme.FontBody.FontFamily,layoutManager.ScaleFontODZoom(UiTheme.FontBody.SizeInPoints));//by the zoom only: Windows scales points by the monitor itself
			int pad=layoutManager.Scale(24);
			Rectangle rectangle=new Rectangle(pad,pad,Math.Max(1,size.Width-2*pad),Math.Max(1,size.Height-2*pad));
			TextRenderer.DrawText(g,text,font,rectangle,UiTheme.Text,TextFormatFlags.HorizontalCenter|TextFormatFlags.Top|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
		}
	}
}

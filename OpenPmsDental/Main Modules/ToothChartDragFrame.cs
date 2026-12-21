// FB-4i (docs/specs/fb4-revisions.md, section 12; staff report, 2026-12-20: the frame that shows the tooth chart's new size lags, and many of
// its lines show at once): the frame is a window of its own above the Chart, so moving it makes nothing under it draw again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental {
	///<summary>FB-4i: the frame that shows the tooth chart's new size while its grip is dragged. A borderless pop-up window owned by the window the
	///Chart is in, shaped to the frame's four edges and a grip at its lower right corner, so the chart shows through its middle. FB-4f's frame was
	///four panels inside the module, over the tooth chart: the chart is drawn by DirectX, and each move of an edge made it draw the uncovered strip
	///again, at every step of the mouse, which lagged and left the edges' old places on it until it caught up. Windows composes a window of its
	///own over the program without the program drawing anything under it. Never takes focus or the mouse. A native window, not a Form: it is
	///a drawn mark over the module, not a window a person works in.</summary>
	internal sealed class ToothChartDragFrame:NativeWindow,IDisposable {
		private const int WS_POPUP=unchecked((int)0x80000000);
		private const int WS_EX_TRANSPARENT=0x00000020;
		private const int WS_EX_TOOLWINDOW=0x00000080;
		private const int WS_EX_NOACTIVATE=0x08000000;
		private const int WM_PAINT=0x000F;
		private const int WM_ERASEBKGND=0x0014;
		private const int WM_NCHITTEST=0x0084;
		private const int WM_MOUSEACTIVATE=0x0021;
		private const int HTTRANSPARENT=-1;
		private const int MA_NOACTIVATE=3;
		private const int SW_SHOWNOACTIVATE=4;
		private const uint SWP_NOZORDER=0x0004;
		private const uint SWP_NOACTIVATE=0x0010;

		[DllImport("user32.dll")]
		private static extern bool ShowWindow(IntPtr hWnd,int nCmdShow);
		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool SetWindowPos(IntPtr hWnd,IntPtr hWndInsertAfter,int x,int y,int cx,int cy,uint uFlags);
		[DllImport("user32.dll")]
		private static extern int SetWindowRgn(IntPtr hWnd,IntPtr hRgn,[MarshalAs(UnmanagedType.Bool)] bool bRedraw);
		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool ValidateRect(IntPtr hWnd,IntPtr lpRect);
		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool InvalidateRect(IntPtr hWnd,IntPtr lpRect,[MarshalAs(UnmanagedType.Bool)] bool bErase);

		private readonly int _thickness;
		private readonly int _sizeGrip;
		///<summary>The frame's place on the screen, in pixels.</summary>
		public Rectangle BoundsScreen { get; private set; }

		///<summary>Shows the frame at rectangleScreen (screen pixels), above hwndOwner (the Chart's window; IntPtr.Zero for none). thickness: the
		///edges' width; sizeGrip: the grip's square at the lower right corner. Both in pixels, already scaled.</summary>
		public ToothChartDragFrame(IntPtr hwndOwner,Rectangle rectangleScreen,int thickness,int sizeGrip) {
			_thickness=Math.Max(1,thickness);
			_sizeGrip=Math.Max(_thickness,sizeGrip);
			CreateParams createParams=new CreateParams {
				Caption="",
				Style=WS_POPUP,
				ExStyle=WS_EX_TRANSPARENT|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE,
				X=rectangleScreen.X,
				Y=rectangleScreen.Y,
				Width=rectangleScreen.Width,
				Height=rectangleScreen.Height,
				Parent=hwndOwner,//a pop-up's parent is its owner: it stays above the owner's window
			};
			CreateHandle(createParams);
			BoundsScreen=rectangleScreen;
			SetShape();//shaped before it shows, so it never shows as a filled block
			ShowWindow(Handle,SW_SHOWNOACTIVATE);
		}

		///<summary>The frame at the rectangle, in screen pixels; shaped again when its size changed.</summary>
		public void MoveTo(Rectangle rectangleScreen) {
			if(Handle==IntPtr.Zero || rectangleScreen==BoundsScreen) {
				return;
			}
			bool isResized=rectangleScreen.Size!=BoundsScreen.Size;
			BoundsScreen=rectangleScreen;
			SetWindowPos(Handle,IntPtr.Zero,rectangleScreen.X,rectangleScreen.Y,rectangleScreen.Width,rectangleScreen.Height,SWP_NOZORDER|SWP_NOACTIVATE);
			if(isResized) {
				SetShape();
				InvalidateRect(Handle,IntPtr.Zero,false);
			}
		}

		private void SetShape() {
			using Region region=CreateShape(BoundsScreen.Size,_thickness,_sizeGrip);
			using Graphics g=Graphics.FromHwnd(Handle);
			IntPtr hRgn=region.GetHrgn(g);
			if(SetWindowRgn(Handle,hRgn,true)==0) {
				region.ReleaseHrgn(hRgn);//not taken by the window
			}
			//Taken: the window owns the region's handle from here on
		}

		///<summary>The frame's shape for its size: the four edges and the grip's square at the lower right corner; the middle left out.</summary>
		internal static Region CreateShape(Size size,int thickness,int sizeGrip) {
			Region region=new Region(new Rectangle(Point.Empty,size));
			int widthInside=size.Width-2*thickness;
			int heightInside=size.Height-2*thickness;
			if(widthInside<=0 || heightInside<=0) {
				return region;
			}
			region.Exclude(new Rectangle(thickness,thickness,widthInside,heightInside));
			region.Union(new Rectangle(Math.Max(0,size.Width-sizeGrip),Math.Max(0,size.Height-sizeGrip),Math.Min(sizeGrip,size.Width),
				Math.Min(sizeGrip,size.Height)));
			return region;
		}

		protected override void WndProc(ref Message m) {
			switch(m.Msg) {
				case WM_NCHITTEST:
					m.Result=(IntPtr)HTTRANSPARENT;//the mouse goes to what is under the frame (the grip holds it during the drag anyway)
					return;
				case WM_MOUSEACTIVATE:
					m.Result=(IntPtr)MA_NOACTIVATE;
					return;
				case WM_ERASEBKGND:
					m.Result=(IntPtr)1;//all of it is painted in WM_PAINT
					return;
				case WM_PAINT:
					Paint();
					ValidateRect(Handle,IntPtr.Zero);
					m.Result=IntPtr.Zero;
					return;
			}
			base.WndProc(ref m);
		}

		private void Paint() {
			using Graphics g=Graphics.FromHwnd(Handle);
			Size size=BoundsScreen.Size;
			using SolidBrush solidBrushAccent=new SolidBrush(UiTheme.Accent);
			g.FillRectangle(solidBrushAccent,new Rectangle(Point.Empty,size));
			Rectangle rectangleGrip=new Rectangle(size.Width-_sizeGrip,size.Height-_sizeGrip,_sizeGrip,_sizeGrip);
			using SolidBrush solidBrushSurface=new SolidBrush(UiTheme.Surface);
			g.FillRectangle(solidBrushSurface,rectangleGrip);
			PaintGripDots(g,rectangleGrip);
		}

		///<summary>Six dots on the diagonal of the square, as a window's size grip: the tooth chart's grip and the frame's corner.</summary>
		internal static void PaintGripDots(Graphics g,Rectangle rectangle) {
			int size=rectangle.Width;
			int dot=Math.Max(2,size/6);
			int step=dot+Math.Max(1,dot/2);
			using SolidBrush solidBrush=new SolidBrush(UiTheme.StrokeStrong);
			for(int row=0;row<3;row++) {
				for(int col=0;col<3-row;col++) {
					int x=rectangle.Left+size-step*(col+1);
					int y=rectangle.Top+size-step*(row+1);
					g.FillRectangle(solidBrush,x+(step-dot)/2,y+(step-dot)/2,dot,dot);
				}
			}
		}

		public void Dispose() {
			if(Handle!=IntPtr.Zero) {
				DestroyHandle();
			}
		}
	}
}

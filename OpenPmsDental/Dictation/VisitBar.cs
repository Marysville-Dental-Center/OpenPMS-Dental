// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md, "The red bar"): one red bar: "Recording this visit: Jane
// Sample, 12:41", what there is to answer, and its buttons. A window of its own (a top-level control, no Form: the program closes, counts and disables its
// open forms, and this is none of them), owned by the window it stands above, so Windows keeps it above that window, minimises it with it and never gives
// it the keyboard. It has no Close and takes no key. A blocking window that turns every other window off does not turn it off: Stop is always one click.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	///<summary>A button of the bar.</summary>
	public enum VisitBarButton {
		Pause,
		Resume,
		Stop,
		///<summary>"Did everyone agree?" is open: opens the window that asks.</summary>
		Answer,
		KeepRecording,
	}

	[System.ComponentModel.DesignerCategory("Code")]
	public sealed class VisitBar:Control {
		private const int _padding=8;
		private const int _dot=10;
		private const int _gap=6;
		private const int _heightButton=24;
		///<summary>A name that does not fit is cut from here on.</summary>
		private const int _widthTextMost=420;
		private readonly IntPtr _handleOwner;
		private readonly bool _isTopMost;
		private readonly bool _isMovable;
		private readonly List<Pressable> _listPressables=new List<Pressable>();
		private VisitIndicator _visitIndicator=VisitIndicator.None;
		private float _scale;
		private Font _font=null!;
		private Font _fontText=null!;
		///<summary>255 but in the tests, whose windows nobody is to see.</summary>
		public static byte OpacityForTests { get; set; }=255;

		///<summary>A button was pressed.</summary>
		public event Action<VisitBarButton>? Pressed;
		///<summary>The bar itself was clicked: the recording's window is asked for.</summary>
		public event Action? Opened;

		///<summary>handleOwner: the window it belongs to; zero for the bar on the screen when no window of the program is seen, which the user can drag
		///(isMovable).</summary>
		public VisitBar(IntPtr handleOwner,bool isTopMost,bool isMovable,float scale) {
			_handleOwner=handleOwner;
			_isTopMost=isTopMost;
			_isMovable=isMovable;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
			SetStyle(ControlStyles.Selectable,false);
			SetTopLevel(true);
			Name="VisitBar";
			AccessibleRole=AccessibleRole.StatusBar;
			SetScale(scale);
		}

		///<summary>What it shows now; for the tests.</summary>
		public VisitIndicator Indicator {
			get {
				return _visitIndicator;
			}
		}

		///<summary>What stands beside the text; not "Paused: not recording.", which the text says already.</summary>
		private string Notice {
			get {
				return _visitIndicator.Notice==VisitTexts.Paused ? "" : _visitIndicator.Notice;
			}
		}

		public IReadOnlyList<VisitBarButton> Buttons {
			get {
				return _listPressables.Select(x => x.Kind).ToList();
			}
		}

		#region The window
		protected override CreateParams CreateParams {
			get {
				CreateParams createParams=base.CreateParams;
				createParams.Style=unchecked((int)NativeMethods.WS_POPUP) | NativeMethods.WS_CLIPCHILDREN;//shown by ShowAt, which does not activate it
				createParams.ExStyle=NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | (_isTopMost ? NativeMethods.WS_EX_TOPMOST : 0)
					| (OpacityForTests<255 ? NativeMethods.WS_EX_LAYERED : 0);
				createParams.Parent=_handleOwner;
				return createParams;
			}
		}

		protected override void OnHandleCreated(EventArgs e) {
			base.OnHandleCreated(e);
			if(OpacityForTests<255) {
				NativeMethods.SetLayeredWindowAttributes(Handle,0,OpacityForTests,NativeMethods.LWA_ALPHA);
			}
		}

		///<summary>Puts it there and shows it, without the keyboard. handleAfter: the window it is placed right behind, zero to leave the order as it is.
		///</summary>
		public void ShowAt(Rectangle rectangle,IntPtr handleAfter) {
			uint flags=NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOOWNERZORDER;
			if(handleAfter==IntPtr.Zero) {
				flags|=NativeMethods.SWP_NOZORDER;
			}
			if(IsHandleCreated && Bounds==rectangle && NativeMethods.IsWindowVisible(Handle) && handleAfter==IntPtr.Zero) {
				return;
			}
			if(!NativeMethods.SetWindowPos(Handle,handleAfter,rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height,flags)) {
				throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
			}
			UpdateBounds();
		}

		protected override void WndProc(ref Message m) {
			switch(m.Msg) {
				case NativeMethods.WM_CLOSE:
					return;//it goes with the recording, and with its window
				case NativeMethods.WM_MOUSEACTIVATE:
					m.Result=(IntPtr)NativeMethods.MA_NOACTIVATE;
					return;
				case NativeMethods.WM_NCHITTEST:
					base.WndProc(ref m);
					if(_isMovable && m.Result==(IntPtr)NativeMethods.HTCLIENT) {
						m.Result=(IntPtr)NativeMethods.HTCAPTION;
					}
					return;
				case NativeMethods.WM_ENABLE:
					base.WndProc(ref m);
					if(m.WParam==IntPtr.Zero) {
						KeepEnabled();
					}
					return;
			}
			base.WndProc(ref m);
		}

		///<summary>A blocking window turned it off with the program's other windows.</summary>
		public void KeepEnabled() {
			if(IsHandleCreated && !NativeMethods.IsWindowEnabled(Handle)) {
				NativeMethods.EnableWindow(Handle,true);
			}
		}

		protected override void Dispose(bool disposing) {
			if(disposing) {
				_font.Dispose();
				_fontText.Dispose();
			}
			base.Dispose(disposing);
		}
		#endregion The window

		#region What it shows
		public void SetScale(float scale) {
			if(scale==_scale) {
				return;
			}
			_scale=scale;
			Font fontBefore=_font;
			Font fontTextBefore=_fontText;
			//The body font at this screen's scale: Windows scales no font of a window that draws itself.
			_font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FONT_SIZE_BODY*96f/72f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
			_fontText=new Font(UiTheme.FontBody.FontFamily,UiTheme.FONT_SIZE_TITLE*96f/72f*scale,FontStyle.Bold,GraphicsUnit.Pixel);
			fontBefore?.Dispose();
			fontTextBefore?.Dispose();
			LayOut();
		}

		///<summary>Draws the recording as it is now, with the buttons its state has.</summary>
		public void SetIndicator(VisitIndicator visitIndicator,IReadOnlyList<VisitBarButton> listButtons) {
			bool isSame=visitIndicator.Text==_visitIndicator.Text && visitIndicator.Notice==_visitIndicator.Notice && visitIndicator.IsPaused==_visitIndicator.IsPaused;
			bool areSame=listButtons.SequenceEqual(Buttons);
			if(isSame && areSame) {
				return;
			}
			_visitIndicator=visitIndicator;
			AccessibleName=(visitIndicator.Text+" "+Notice).Trim();
			if(!areSame) {
				foreach(Pressable pressable in _listPressables) {
					Controls.Remove(pressable);
					pressable.Dispose();
				}
				_listPressables.Clear();
				foreach(VisitBarButton visitBarButton in listButtons) {
					Pressable pressable=new Pressable(visitBarButton);
					pressable.Click+=(sender,e) => Pressed?.Invoke(visitBarButton);
					_listPressables.Add(pressable);
					Controls.Add(pressable);
				}
			}
			LayOut();
			Invalidate();
		}

		private int S(int value96) {
			return VisitBarPlace.Scale(value96,_scale);
		}

		///<summary>What the text and the buttons take; the notice has what is left beside them.</summary>
		public int WidthNeeded {
			get {
				return S(_padding+_dot+_gap)+Math.Min(S(_widthTextMost),Measure(_visitIndicator.Text,_fontText))+S(_padding)+_listPressables.Sum(x => x.Width+S(_gap))
					+S(_padding);
			}
		}

		private static int Measure(string text,Font font) {
			return TextRenderer.MeasureText(text,font,Size.Empty,TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width+1;
		}

		protected override void OnLayout(LayoutEventArgs e) {
			base.OnLayout(e);
			LayOut();
		}

		///<summary>The buttons from the right, the first of them outermost.</summary>
		private void LayOut() {
			int height=Math.Min(S(_heightButton),Math.Max(1,Height-2));
			int right=Width-S(_padding);
			foreach(Pressable pressable in _listPressables) {
				pressable.Font=_font;
				int width=Measure(pressable.Text,_font)+S(28);
				pressable.Bounds=new Rectangle(right-width,(Height-height)/2,width,height);
				right-=width+S(_gap);
			}
		}

		protected override void OnPaint(PaintEventArgs e) {
			Graphics g=e.Graphics;
			g.Clear(UiTheme.Danger);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			SolidBrush brush=UiTheme.GetBrush(EnumUiColor.TextOnAccent);
			int dot=S(_dot);
			int left=S(_padding);
			if(_visitIndicator.IsPaused) {
				g.SmoothingMode=SmoothingMode.None;
				g.FillRectangle(brush,left+dot/10,(Height-dot)/2,dot*3/10,dot);
				g.FillRectangle(brush,left+dot*6/10,(Height-dot)/2,dot*3/10,dot);
			}
			else {
				g.FillEllipse(brush,left,(Height-dot)/2,dot,dot);
			}
			left+=dot+S(_gap);
			int right=(_listPressables.Count==0 ? Width : _listPressables.Min(x => x.Left))-S(_padding);
			TextFormatFlags textFormatFlags=TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter
				| TextFormatFlags.EndEllipsis;
			int width=Math.Min(Measure(_visitIndicator.Text,_fontText),Math.Max(0,right-left));
			TextRenderer.DrawText(g,_visitIndicator.Text,_fontText,new Rectangle(left,0,width,Height),UiTheme.TextOnAccent,textFormatFlags);
			left+=width+S(16);
			if(Notice!="" && right-left>S(60)) {
				TextRenderer.DrawText(g,Notice,_font,new Rectangle(left,0,right-left,Height),UiTheme.TextOnAccent,textFormatFlags);
			}
		}

		protected override void OnClick(EventArgs e) {
			base.OnClick(e);
			Opened?.Invoke();
		}
		#endregion What it shows

		///<summary>A button on the red: the program's white button, which never takes the keyboard from the window under it.</summary>
		private sealed class Pressable:Control {
			public VisitBarButton Kind { get; }
			private bool _isHot;
			private bool _isDown;

			public Pressable(VisitBarButton visitBarButton) {
				Kind=visitBarButton;
				SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
				SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick,false);
				Text=visitBarButton==VisitBarButton.KeepRecording ? "Keep Recording" : visitBarButton.ToString();
				Name="but"+visitBarButton;
				AccessibleRole=AccessibleRole.PushButton;
				AccessibleName=Text;
			}

			protected override void OnMouseEnter(EventArgs e) {
				_isHot=true;
				Invalidate();
				base.OnMouseEnter(e);
			}

			protected override void OnMouseLeave(EventArgs e) {
				_isHot=false;
				_isDown=false;
				Invalidate();
				base.OnMouseLeave(e);
			}

			protected override void OnMouseDown(MouseEventArgs e) {
				_isDown=true;
				Invalidate();
				base.OnMouseDown(e);
			}

			protected override void OnMouseUp(MouseEventArgs e) {
				_isDown=false;
				Invalidate();
				base.OnMouseUp(e);
			}

			protected override void WndProc(ref Message m) {
				if(m.Msg==NativeMethods.WM_MOUSEACTIVATE) {
					m.Result=(IntPtr)NativeMethods.MA_NOACTIVATE;
					return;
				}
				base.WndProc(ref m);
			}

			protected override void OnPaint(PaintEventArgs e) {
				Graphics g=e.Graphics;
				g.Clear(UiTheme.Danger);
				g.SmoothingMode=SmoothingMode.AntiAlias;
				using GraphicsPath graphicsPath=new GraphicsPath();
				int diameter=Math.Max(2,Height/3);
				Rectangle rectangle=new Rectangle(0,0,Width-1,Height-1);
				graphicsPath.AddArc(rectangle.Left,rectangle.Top,diameter,diameter,180,90);
				graphicsPath.AddArc(rectangle.Right-diameter,rectangle.Top,diameter,diameter,270,90);
				graphicsPath.AddArc(rectangle.Right-diameter,rectangle.Bottom-diameter,diameter,diameter,0,90);
				graphicsPath.AddArc(rectangle.Left,rectangle.Bottom-diameter,diameter,diameter,90,90);
				graphicsPath.CloseFigure();
				g.FillPath(UiTheme.GetBrush(_isDown ? EnumUiColor.ButtonPressed : _isHot ? EnumUiColor.SubtlePressed : EnumUiColor.SurfaceRaised),graphicsPath);
				TextRenderer.DrawText(g,Text,Font,ClientRectangle,UiTheme.Text,TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
					| TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			}
		}

		private static class NativeMethods {
			internal const uint WS_POPUP=0x80000000;
			internal const int WS_CLIPCHILDREN=0x02000000;
			internal const int WS_EX_TOPMOST=0x8;
			internal const int WS_EX_TOOLWINDOW=0x80;
			internal const int WS_EX_LAYERED=0x80000;
			internal const int WS_EX_NOACTIVATE=0x08000000;
			internal const int WM_ENABLE=0x000A;
			internal const int WM_CLOSE=0x0010;
			internal const int WM_MOUSEACTIVATE=0x0021;
			internal const int WM_NCHITTEST=0x0084;
			internal const int MA_NOACTIVATE=3;
			internal const int HTCLIENT=1;
			internal const int HTCAPTION=2;
			internal const uint LWA_ALPHA=2;
			internal const uint SWP_NOZORDER=0x4;
			internal const uint SWP_NOACTIVATE=0x10;
			internal const uint SWP_SHOWWINDOW=0x40;
			internal const uint SWP_NOOWNERZORDER=0x200;

			[DllImport("user32.dll",SetLastError=true)]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool SetWindowPos(IntPtr hWnd,IntPtr hWndInsertAfter,int x,int y,int cx,int cy,uint uFlags);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindowVisible(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindowEnabled(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool EnableWindow(IntPtr hWnd,[MarshalAs(UnmanagedType.Bool)] bool bEnable);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool SetLayeredWindowAttributes(IntPtr hWnd,uint crKey,byte bAlpha,uint dwFlags);
		}
	}
}

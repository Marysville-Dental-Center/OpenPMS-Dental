// SCALED-SCREEN (docs/port-notes/SCALED-SCREEN.md): a finished picture put on a window pixel for pixel. Graphics.DrawImage(image,x,y) and DrawImageUnscaled draw it as large as the resolution written in it says: new Bitmap
// takes the screen's (120 at 125%), and a window's Graphics may be of another one (96 in this program, as its first font is made before the process is dpi aware). It is then drawn at 80%, and the rest of its place is never painted.
// C# 7.3 (compiled as a linked file into RdlDesign, as UiScrollLook).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace CodeBase {
	public static class UiPixels {
		///<summary>For a picture made for the screen in its pixels. Not for paper, where the resolution counts.</summary>
		public static void Draw(Graphics g,Image image,float x,float y) {
			g.DrawImage(image,x,y,image.Width,image.Height);
		}

		///<summary>A part of the picture.</summary>
		public static void Draw(Graphics g,Image image,float x,float y,Rectangle rectangleSource) {
			g.DrawImage(image,new RectangleF(x,y,rectangleSource.Width,rectangleSource.Height),rectangleSource,GraphicsUnit.Pixel);
		}

		///<summary>By how much a font has to be larger so that g.DrawString draws it as large as Windows draws it on the screen: 1, or the screen's dpi through that of g (1.25 at 125%). For a Graphics made of a window
		///(CreateGraphics, FromHdc); a control that is painted through a buffer has the screen's.</summary>
		public static float GetFontFactor(Graphics g) {
			float dpi=g.DpiY;
			IntPtr hdc=g.GetHdc();
			try {
				int dpiScreen=GetDeviceCaps(hdc,LOGPIXELSY);
				return dpiScreen<=0 || dpi<=0 ? 1f : dpiScreen/dpi;
			}
			finally {
				g.ReleaseHdc(hdc);
			}
		}

		///<summary>GetFontFactor of a window's Graphics in this process: GDI+ keeps the dpi that it was told when it started.</summary>
		public static float FontFactorOfWindows {
			get {
				if(_fontFactorOfWindows==0) {
					using(Graphics g=Graphics.FromHwnd(IntPtr.Zero)) {
						_fontFactorOfWindows=GetFontFactor(g);
					}
				}
				return _fontFactorOfWindows;
			}
		}

		private static float _fontFactorOfWindows;

		///<summary>The dpi that Windows tells this process: TextRenderer and the stock controls turn the points of a font into pixels with it. A font in
		///pixels won't do for them: they turn its size into points first, with the dpi of GDI+.</summary>
		public static float DpiOfWindows {
			get {
				using(Graphics g=Graphics.FromHwnd(IntPtr.Zero)) {
					return GetFontFactor(g)*g.DpiY;
				}
			}
		}

		private const int LOGPIXELSY=90;

		[DllImport("gdi32.dll")]
		private static extern int GetDeviceCaps(IntPtr hdc,int index);
	}
}

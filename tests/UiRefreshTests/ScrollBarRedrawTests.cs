// This file is part of the Open PMS - Dental test tools and is licensed under the GNU Affero General Public License, version 3 or later.
// SCROLL-REDRAW (docs/port-notes/SCALED-SCREEN.md): a stock scroll bar that is given its range or position paints itself inside that message, without
// WM_PAINT. When nothing that the program's look draws had changed, as on a bar with nothing to scroll, Windows' own arrows stayed on the screen.
#nullable enable
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ScrollBarRedrawTests {
		private const int SBM_SETPOS=0x00E0;
		private const int SBM_SETRANGEREDRAW=0x00E6;
		private const int SBM_ENABLE_ARROWS=0x00E4;
		private const int SBM_SETSCROLLINFO=0x00E9;
		private const int SRCCOPY=0x00CC0020;

		[TestMethod]
		public void AScrollBar_KeepsTheProgramsLook_WhenItIsGivenItsRange() {
			StaRunner.Run(() => {
				using Form form=new Form { ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(0,0),Opacity=0.01,Size=new Size(300,300) };
				using VScrollBar scrollBar=new VScrollBar { Location=new Point(10,10),Size=new Size(17,200),Minimum=0,Maximum=100,LargeChange=200 };
				UiScrollLook.Attach(scrollBar);
				form.Controls.Add(scrollBar);
				form.Show();
				Application.DoEvents();
				foreach(bool isEnabled in new[] { true,false }) {
					scrollBar.Enabled=isEnabled;
					for(int max=100;max>=70;max-=30) {//with nothing to scroll, and twice: the second time nothing that is drawn changes
						SCROLLINFO scrollInfo=new SCROLLINFO { cbSize=Marshal.SizeOf<SCROLLINFO>(),fMask=0x1F,nMin=0,nMax=max,nPage=200,nPos=0 };
						SendMessage(scrollBar.Handle,SBM_SETSCROLLINFO,new IntPtr(1),ref scrollInfo);
						AssertLook(scrollBar,"SBM_SETSCROLLINFO, enabled "+isEnabled+", "+max);
						SendMessage(scrollBar.Handle,SBM_ENABLE_ARROWS,new IntPtr(3),IntPtr.Zero);
						AssertLook(scrollBar,"SBM_ENABLE_ARROWS, enabled "+isEnabled+", "+max);
						SendMessage(scrollBar.Handle,SBM_SETRANGEREDRAW,IntPtr.Zero,new IntPtr(max));
						AssertLook(scrollBar,"SBM_SETRANGEREDRAW, enabled "+isEnabled+", "+max);
						SendMessage(scrollBar.Handle,SBM_SETPOS,IntPtr.Zero,new IntPtr(1));
						AssertLook(scrollBar,"SBM_SETPOS, enabled "+isEnabled+", "+max);
					}
				}
			});
		}

		///<summary>The window shows what a whole repaint of the bar shows.</summary>
		private static void AssertLook(Control control,string message) {
			string now=GetPixels(control);
			control.Invalidate();
			control.Update();
			Assert.AreEqual(GetPixels(control),now,message);
		}

		///<summary>What stands in the window, not what it would paint into a picture.</summary>
		private static string GetPixels(Control control) {
			using Bitmap bitmap=new Bitmap(control.Width,control.Height);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				IntPtr hdcWindow=GetWindowDC(control.Handle);
				IntPtr hdc=g.GetHdc();
				try {
					Assert.IsTrue(BitBlt(hdc,0,0,bitmap.Width,bitmap.Height,hdcWindow,0,0,SRCCOPY));
				}
				finally {
					g.ReleaseHdc(hdc);
					ReleaseDC(control.Handle,hdcWindow);
				}
			}
			Assert.AreNotEqual(bitmap.GetPixel(0,0).ToArgb(),Color.Black.ToArgb(),"The window has no pixels to read.");
			using System.IO.MemoryStream memoryStream=new System.IO.MemoryStream();
			bitmap.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Bmp);
			return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memoryStream.ToArray()));
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct SCROLLINFO {
			public int cbSize;
			public int fMask;
			public int nMin;
			public int nMax;
			public int nPage;
			public int nPos;
			public int nTrackPos;
		}

		[DllImport("user32.dll")]
		private static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,ref SCROLLINFO lParam);
		[DllImport("user32.dll")]
		private static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern IntPtr GetWindowDC(IntPtr hWnd);
		[DllImport("user32.dll")]
		private static extern int ReleaseDC(IntPtr hWnd,IntPtr hdc);
		[DllImport("gdi32.dll")]
		private static extern bool BitBlt(IntPtr hdc,int x,int y,int cx,int cy,IntPtr hdcSrc,int x1,int y1,int rop);
	}
}

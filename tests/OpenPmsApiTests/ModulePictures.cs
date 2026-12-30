// Pictures of a module in its window for a gallery (docs/screenshots). Opt-in: OPMS_MODULES_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenPmsApi.Tests {
	internal static class ModulePictures {
		///<summary>As Windows shows the window: Control.DrawToBitmap paints what is in front first, and the rest over it, so a "Loading..." in front would not be seen. It needs a connected screen.</summary>
		public static void Save(Form form,string name) {
			string folder=Environment.GetEnvironmentVariable("OPMS_MODULES_GALLERY")??"";
			if(folder=="") {
				return;
			}
			Directory.CreateDirectory(folder);
			Application.DoEvents();
			using Bitmap bitmap=new Bitmap(form.Width,form.Height);
			using(Graphics graphics=Graphics.FromImage(bitmap)) {
				IntPtr hdc=graphics.GetHdc();
				PrintWindow(form.Handle,hdc,2);//PW_RENDERFULLCONTENT
				graphics.ReleaseHdc(hdc);
			}
			bitmap.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
		}

		[DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hwnd,IntPtr hdc,uint flags);
	}
}

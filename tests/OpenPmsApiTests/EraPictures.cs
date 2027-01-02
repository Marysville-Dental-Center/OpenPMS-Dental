// Pictures of the ERA windows with an OpenPMS API that keeps typed payments (docs/specs/era-typed-before.md), drawn by the tests of these windows as they go. Opt-in: OPMS_ERA_WINDOW_GALLERY names the folder, and
// OPMS_ERA_WINDOW_GALLERY_ZOOM the zoom in percent (100 without it). Without the folder nothing is drawn and no zoom is set. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class EraPictures {
		private static string Folder => Environment.GetEnvironmentVariable("OPMS_ERA_WINDOW_GALLERY")??"";
		private static int Zoom => int.TryParse(Environment.GetEnvironmentVariable("OPMS_ERA_WINDOW_GALLERY_ZOOM"),NumberStyles.None,CultureInfo.InvariantCulture,out int percent) ? percent : 100;

		///<summary>Before the windows of a test open; dispose it at its end. percent: 0 for that of the pictures. Null when no pictures are drawn and no percent is given.</summary>
		public static IDisposable? UseZoom(int percent=0) {
			return Folder=="" && percent==0 ? null : new ZoomUsed(percent==0 ? Zoom : percent);
		}

		public static void Save(Form form,string name) {
			if(Folder=="") {
				return;
			}
			Directory.CreateDirectory(Folder);
			Application.DoEvents();
			Control control=form is FormODBase formODBase ? (Control)formODBase.PanelClient : form;
			using Bitmap bitmap=new Bitmap(control.Width,control.Height);
			control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,control.Size));
			bitmap.Save(Path.Combine(Folder,name+"-"+ComputerPrefs.LocalComputer.Zoom.ToString(CultureInfo.InvariantCulture)+".png"),ImageFormat.Png);
		}

		private sealed class ZoomUsed:IDisposable {
			private readonly int _zoomBefore;

			public ZoomUsed(int zoom) {
				_zoomBefore=ComputerPrefs.LocalComputer.Zoom;
				ComputerPrefs.LocalComputer.Zoom=zoom;
			}

			public void Dispose() {
				ComputerPrefs.LocalComputer.Zoom=_zoomBefore;
			}
		}
	}
}

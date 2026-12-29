// The measuring ground of the reports, in hundredths of an inch, in which a report has its sizes and in which a printer draws it. A Graphics of the screen, or of a fresh Bitmap, measures in the screen's pixels instead:
// rows became too tall, and reports longer, on a computer whose screen is scaled to 125% or 150%.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Text;

namespace OpenPmsDental.ReportingComplex {
	///<summary>Not for several threads at once.</summary>
	public sealed class ReportMeasure:IDisposable {
		///<summary>That of a printer, so that the widths of letters are not rounded to the pixels of a screen.</summary>
		private const float DPI=600;
		private readonly Bitmap _bitmap=new Bitmap(1,1);
		private readonly Graphics _graphics;

		public ReportMeasure() {
			_bitmap.SetResolution(DPI,DPI);
			_graphics=Graphics.FromImage(_bitmap);
			_graphics.PageUnit=GraphicsUnit.Inch;
			_graphics.PageScale=0.01f;
			_graphics.TextRenderingHint=TextRenderingHint.AntiAlias;
		}

		///<summary>The height of the text, broken into lines at width; 0: on one line. All in hundredths of an inch.</summary>
		public float GetHeight(string text,Font font,float width=0,StringFormat? stringFormat=null) {
			SizeF sizeLayout=new SizeF(width,0);//0 is no limit
			return (stringFormat==null ? _graphics.MeasureString(text,font,sizeLayout) : _graphics.MeasureString(text,font,sizeLayout,stringFormat)).Height;
		}

		public void Dispose() {
			_graphics.Dispose();
			_bitmap.Dispose();
		}
	}
}

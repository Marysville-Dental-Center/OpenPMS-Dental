// FB-2d (docs/specs/fb2d-windows-beside-the-program.md, section 3.1): Perio Chart full screen, the chart grown to fill its window. The fit
// factors and the sizes they give, without a window, so they are tested on their own (FB2Tests, PerioChartFitTests).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDental {
	///<summary>How much larger the perio chart is drawn to fill the room it has (FB-2d, 3.1). Two factors, never below 1: the height factor grows
	///the rows, the label column and the text; the width factor grows the 48 site columns. All sizes are screen pixels at the chart's own
	///scale (the DPI and zoom already applied), so the factors are about the same at 100% and
	///150% for the same room.</summary>
	public readonly struct PerioChartFit {
		///<summary>The 16 teeth across one row of the chart.</summary>
		public const int TeethAcross=16;
		///<summary>The typed numbers are about three quarters of their row's height.</summary>
		public const float NumberHeightOfRow=0.75f;
		///<summary>A factor under this draws the chart as today: a few spare pixels are not worth larger type.</summary>
		public const float FactorMin=1.05f;

		///<summary>Grows the rows, the label column and the text. 1 when the chart has no more room than today's.</summary>
		public float HeightFactor { get; }
		///<summary>Grows the site columns (three per tooth). 1 when the chart has no more room than today's.</summary>
		public float WidthFactor { get; }

		public PerioChartFit(float heightFactor,float widthFactor) {
			HeightFactor=heightFactor;
			WidthFactor=widthFactor;
		}

		///<summary>True when the chart is drawn larger than today's in either direction.</summary>
		public bool IsGrown => HeightFactor>1f || WidthFactor>1f;

		///<summary>Today's sizes: factors 1.</summary>
		public static PerioChartFit None => new PerioChartFit(1f,1f);

		///<summary>The factors for a chart of clientWidth by clientHeight pixels. widthLeft, widthTooth and heightDrawn are the chart's sizes at
		///factor 1: the label column, one tooth (three sites) and the whole drawn height. The label column grows with the height factor; the
		///rest of the width is shared by the 16 teeth. A room smaller than today's, or less than FactorMin larger, gives factor 1 (the chart is
		///never drawn smaller).</summary>
		public static PerioChartFit Compute(int clientWidth,int clientHeight,int widthLeft,int widthTooth,int heightDrawn) {
			if(widthLeft<=0 || widthTooth<=0 || heightDrawn<=0 || clientWidth<=0 || clientHeight<=0) {
				return None;
			}
			//One pixel stays free below the last line.
			float heightFactor=Math.Max(1f,(clientHeight-1)/(float)heightDrawn);
			int widthLeftGrown=GrowLength(widthLeft,heightFactor);
			//The left border, the line after the label column, and the right border: 3 pixels that do not grow.
			float widthForTeeth=clientWidth-3-widthLeftGrown;
			float widthFactor=Math.Max(1f,widthForTeeth/(TeethAcross*(float)widthTooth));
			if(heightFactor<FactorMin) {
				heightFactor=1f;
			}
			if(widthFactor<FactorMin) {
				widthFactor=1f;
			}
			return new PerioChartFit(heightFactor,widthFactor);
		}

		///<summary>A row height or the label column's width grown by a factor, whole pixels, never below its size at factor 1.</summary>
		public static int GrowLength(int length,float factor) {
			if(factor<=1f) {
				return length;
			}
			return Math.Max(length,(int)Math.Floor(length*factor));
		}

		///<summary>One tooth's width grown by the width factor, kept a multiple of 3 so the three sites have the same width, never below its size
		///at factor 1.</summary>
		public static int GrowToothWidth(int widthTooth,float factor) {
			if(factor<=1f) {
				return widthTooth;
			}
			int site=(int)Math.Floor(widthTooth*factor/3f);
			return Math.Max(widthTooth,site*3);
		}

		///<summary>The height in pixels of the numbers typed in a row of rowHeight pixels: about three quarters of the row.</summary>
		public static float NumberPixels(int rowHeight) {
			return Math.Max(1f,rowHeight*NumberHeightOfRow);
		}
	}
}

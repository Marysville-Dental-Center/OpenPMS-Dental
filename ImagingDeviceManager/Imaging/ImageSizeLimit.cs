// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Globalization;

namespace ImagingDeviceManager.Imaging {
	///<summary>How large an image a source may announce, asked before any memory is taken for it, for every way an image comes: memory transfers of 8
	///and 16 bits and native ones, X-rays and scanned pages. A panoramic image has about 3000 x 1500 points, and a large page at 1200 dpi in color
	///about 14,000 x 20,000 and 800 MB, so only a fault of the source is refused. An image above it is refused as a whole.</summary>
	internal static class ImageSizeLimit {
		public const int MaxSide=32000;
		///<summary>Of the points alone, without padding.</summary>
		public const long MaxBytes=1024L*1024*1024;

		///<summary>Why an image of this size is refused, in a sentence for staff and the log, or null when it is accepted. A height of 0 or less is not known yet
		///(GetMaxRows then bounds it while rows come); a width of 0 or less is the caller's to refuse.</summary>
		public static string GetProblem(long width,long height,int bitsPerPixel) {
			if(width<=MaxSide && height<=MaxSide && width*Math.Max(1,height)*Math.Max(1,bitsPerPixel)/8<=MaxBytes) {
				return null;
			}
			return "The device's software announced an image of "+ToText(width)+" x "+(height<=0 ? "an unknown number of" : ToText(height))+" points with "
				+ToText(bitsPerPixel)+" bits each. No image is that large (at most "+ToText(MaxSide)+" points a side and "+ToText(MaxBytes/1024/1024)
				+" MB), so it was refused as a whole. Start the device's software again; if it happens again, its supplier must look at it.";
		}

		///<summary>For a source that does not say the height: the most rows of rowBytes that are taken.</summary>
		public static int GetMaxRows(int rowBytes) {
			return (int)Math.Min(MaxSide,MaxBytes/Math.Max(1,rowBytes));
		}

		public static string GetTooManyRowsProblem(int maxRows) {
			return "The device's software sent more than "+ToText(maxRows)+" rows for one image. No image is that large, so it was refused as a whole. Start the "
				+"device's software again; if it happens again, its supplier must look at it.";
		}

		private static string ToText(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}
	}
}

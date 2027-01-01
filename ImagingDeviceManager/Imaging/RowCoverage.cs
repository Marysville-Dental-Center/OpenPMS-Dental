// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using ImagingDeviceManager.TwainProtocol;

namespace ImagingDeviceManager.Imaging {
	///<summary>Which parts of an image a transfer brought: a source may say that an image is done before every row came, leave a tile out, or
	///announce rows in its last strip that it did not write. Such an image is kept, because the patient has been exposed, and never counts as
	///whole: the builders fill what is missing with MissingRowsPattern and give the rows as ImageMissingRows.</summary>
	internal sealed class RowCoverage {
		private readonly int _unitsPerRow;
		///<summary>Units that came, by row; _unitsPerRow for a whole row.</summary>
		private readonly List<int> _listCounts=new List<int>();
		///<summary>Which units came, only for a row that is not whole yet.</summary>
		private readonly Dictionary<int,BitArray> _dictPartial=new Dictionary<int,BitArray>();

		///<summary>unitsPerRow: samples or bytes of a row, whatever the builder counts in.</summary>
		public RowCoverage(int unitsPerRow) {
			_unitsPerRow=unitsPerRow;
		}

		public void Add(int y,int from,int count) {
			int end=Math.Min(_unitsPerRow,from+count);
			if(from<0 || end<=from) {
				return;
			}
			while(_listCounts.Count<=y) {
				_listCounts.Add(0);
			}
			if(_listCounts[y]==_unitsPerRow) {
				return;
			}
			if(from==0 && end==_unitsPerRow) {
				_listCounts[y]=_unitsPerRow;
				_dictPartial.Remove(y);
				return;
			}
			BitArray bitArray;
			if(!_dictPartial.TryGetValue(y,out bitArray)) {
				bitArray=new BitArray(_unitsPerRow);
				_dictPartial[y]=bitArray;
			}
			for(int i=from;i<end;i++) {
				if(!bitArray[i]) {
					bitArray[i]=true;
					_listCounts[y]++;
				}
			}
			if(_listCounts[y]==_unitsPerRow) {
				_dictPartial.Remove(y);
			}
		}

		public bool IsWhole(int y) {
			return y<_listCounts.Count && _listCounts[y]==_unitsPerRow;
		}

		public bool HasUnit(int y,int unit) {
			BitArray bitArray;
			return IsWhole(y) || (_dictPartial.TryGetValue(y,out bitArray) && bitArray[unit]);
		}

		///<summary>Any part of any row came.</summary>
		public bool IsAny => _listCounts.Any(x => x>0);

		///<summary>The rows of an image of height rows that did not come, or not whole; null when every one did. isRestUnknown: the source broke the
		///image off and never said how many rows it has, so height is what came, and the image is never whole.</summary>
		public ImageMissingRows GetMissing(int height,bool isRestUnknown=false) {
			List<ImageRowRange> listRanges=new List<ImageRowRange>();
			long countUnits=0;
			for(int y=0;y<height;y++) {
				if(IsWhole(y)) {
					continue;
				}
				countUnits+=_unitsPerRow-(y<_listCounts.Count ? _listCounts[y] : 0);
				if(listRanges.Count>0 && listRanges[listRanges.Count-1].Last==y-1) {
					listRanges[listRanges.Count-1].Last=y;
				}
				else {
					listRanges.Add(new ImageRowRange { First=y,Last=y });
				}
			}
			return listRanges.Count==0 && !isRestUnknown ? null
				: new ImageMissingRows(height,listRanges,(double)countUnits/((long)_unitsPerRow*height),isRestUnknown);
		}

		///<summary>Copies count bytes of a strip, from offset, into arrayDest at offsetDest and returns how many of them came. bytesWritten is the
		///strip's BytesWritten: a row past it did not come, unless the buffer, which is cleared before each strip, holds something there, for
		///a source that fills more than it says. TWON_DONTCARE32 and 0 say nothing. Never reads past bufferLength.</summary>
		public static int ReadStrip(IntPtr pBuffer,long bufferLength,uint bytesWritten,long offset,int count,byte[] arrayDest,int offsetDest) {
			int available=(int)Math.Min(count,Math.Max(0,bufferLength-offset));
			if(available<=0) {
				return 0;
			}
			Marshal.Copy(new IntPtr(pBuffer.ToInt64()+offset),arrayDest,offsetDest,available);
			if(bytesWritten==Tw.TWON_DONTCARE32 || bytesWritten==0) {
				return available;
			}
			int written=(int)Math.Min(available,Math.Max(0,(long)bytesWritten-offset));
			for(int i=written;i<available;i++) {
				if(arrayDest[offsetDest+i]!=0) {
					return available;
				}
			}
			return written;
		}
	}

	///<summary>Rows First to Last, counted from 0 at the top.</summary>
	internal sealed class ImageRowRange {
		public int First;
		public int Last;
	}

	///<summary>The rows of an image that did not arrive, in words: for the log and for staff.</summary>
	internal sealed class ImageMissingRows {
		public readonly int Height;
		public readonly IReadOnlyList<ImageRowRange> ListRanges;
		///<summary>How much of the whole image did not arrive, above 0 to 1: less than Count/Height where only a part of each row is missing.</summary>
		public readonly double Share;
		///<summary>The source broke the image off and never said how many rows it has: Height is what came, and nobody knows how much is missing.</summary>
		public readonly bool IsRestUnknown;

		public ImageMissingRows(int height,List<ImageRowRange> listRanges,double share,bool isRestUnknown=false) {
			IsRestUnknown=isRestUnknown;
			Height=height;
			ListRanges=listRanges;
			Share=share;
		}

		///<summary>-1: not known.</summary>
		public int Count => IsRestUnknown ? -1 : ListRanges.Sum(x => x.Last-x.First+1);

		///<summary>"16 of its 40 rows", or for a count of -1 "an unknown number of rows, below the 24 that came,".</summary>
		public static string GetCountText(int count,int height) {
			return count<0 ? "an unknown number of rows, below the "+ToText(height)+" that came," : ToText(count)+" of its "+ToText(height)+" rows";
		}

		///<summary>"16 of 40 rows did not arrive whole (rows 25 to 40)".</summary>
		public string GetLogText() {
			if(IsRestUnknown) {
				return "an unknown number of rows did not arrive ("+ToText(Height)+" came, and the source never said how many there are)";
			}
			return ToText(Count)+" of "+ToText(Height)+" rows did not arrive whole ("+GetRowsText()+")";
		}

		///<summary>"This image is incomplete: 40% of it is missing, at the bottom as the sensor sent it (rows 25 to 40 of 40). The missing part is
		///striped." Rows and places are those of the image before it is turned for its slot.</summary>
		public string GetStaffText() {
			if(IsRestUnknown) {
				return "This image is incomplete: the sensor software broke off while it was sending it. How much is missing is not known; "+ToText(Height)
					+" rows came.";
			}
			double percent=100*Share;
			return "This image is incomplete: "+(percent<1 ? "less than 1" : ToText((int)Math.Round(percent)))+"% of it is missing, "+GetPlaceText()
				+" as the sensor sent it ("+GetRowsText()+" of "+ToText(Height)+"). The missing part is striped.";
		}

		private string GetPlaceText() {
			if(ListRanges.Count>1) {
				return "in "+ToText(ListRanges.Count)+" places";
			}
			if(ListRanges[0].Last==Height-1) {
				return ListRanges[0].First==0 ? "in every row" : "at the bottom";
			}
			return ListRanges[0].First==0 ? "at the top" : "in the middle";
		}

		///<summary>At most three ranges, counted from 1.</summary>
		private string GetRowsText() {
			string text=string.Join(", ",ListRanges.Take(3).Select(x => x.First==x.Last ? ToText(x.First+1) : ToText(x.First+1)+" to "+ToText(x.Last+1)));
			return (Count==1 ? "row " : "rows ")+text+(ListRanges.Count>3 ? " and "+ToText(ListRanges.Count-3)+" more parts" : "");
		}

		private static string ToText(int value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}
	}

	///<summary>What stands where a part of an image did not arrive: slanted stripes, every second one of a middle value, the others 0. Nothing in
	///an X-ray looks like it, and neither value moves the window that is made from the samples (0 is left out of it).</summary>
	internal static class MissingRowsPattern {
		public static bool IsStripe(int x,int y) {
			return (x+y)/8%2==0;
		}
	}
}

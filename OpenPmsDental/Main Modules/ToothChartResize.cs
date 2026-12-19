// FB-3b (docs/specs/fb3-revisions.md, section 3): the tooth chart made larger from its lower right corner, kept apart from the Chart module so it
// is tested without a window or a database. From the rectangles the Chart's layout (the sheet) gave, the tooth chart's and its neighbours', and
// the user's ratio: the parts right of the tooth chart move right by as much as it grew; the parts under it in its column move down and, when
// they were as wide as it, grow as wide; a part fixed to the bottom keeps its bottom and gets shorter. The ratio is kept per user in a local
// file beside the module window layouts (FB-2c 5.8), one line per user. FB-4b (docs/specs/fb4-revisions.md, section 3): a part on the right with
// a least width moves right while the module has room at its right edge, then keeps its right edge and gets narrower, down to that width
// (FB-4e, section 8: room first, so Progress Notes keeps its columns), then moves right again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using CodeBase;

namespace OpenPmsDental {
	///<summary>Where a part of the Chart module is from the tooth chart: right of it, under it in its column, or elsewhere (not moved).</summary>
	public enum EnumToothChartPartPlace {
		Other,
		Right,
		Below,
	}

	///<summary>A part of the Chart module as the layout placed it.</summary>
	public class ToothChartPart {
		public Rectangle Bounds;
		///<summary>Fixed to the module's bottom (its anchor): keeps its bottom when moved down, and gets shorter.</summary>
		public bool IsAnchoredBottom;
		///<summary>Fixed to the module's top (its anchor). A part under the chart fixed to the bottom only (a strip along the module's foot, like
		///the image tabs) keeps its place: the chart's growth never reaches it.</summary>
		public bool IsAnchoredTop=true;
		///<summary>The least height a part fixed to the bottom keeps; the tooth chart stops growing there.</summary>
		public int HeightMinimum;
		///<summary>FB-4b: the least width of a part right of the chart, the width its contents need. Such a part moves right into the room at the
		///module's right edge, then gets narrower as the chart grows, down to this width; 0 (or more than its width): it keeps its width and moves
		///right.</summary>
		public int WidthMinimum;
	}

	public static class ToothChartResize {
		public const string FILE_NAME="ToothChartSize.txt";
		///<summary>Never more than three times today's size, whatever room there is.</summary>
		public const double RATIO_MAXIMUM=3;
		///<summary>The least height of a part fixed to the bottom, at 100% (section 3, Limits).</summary>
		public const int HEIGHT_BOTTOM_PART_MINIMUM_96=100;

		public static EnumToothChartPartPlace GetPlace(Rectangle rectangleChart,Rectangle rectanglePart) {
			if(rectanglePart.Left>=rectangleChart.Right) {
				return EnumToothChartPartPlace.Right;
			}
			if(rectanglePart.Top>=rectangleChart.Bottom && rectanglePart.Left<rectangleChart.Right && rectanglePart.Right>rectangleChart.Left) {
				return EnumToothChartPartPlace.Below;
			}
			return EnumToothChartPartPlace.Other;
		}

		///<summary>Where the part goes: its place by its bounds, except that a part under the chart fixed to the bottom only stays (Other).</summary>
		public static EnumToothChartPartPlace GetPlace(Rectangle rectangleChart,ToothChartPart part) {
			EnumToothChartPartPlace place=GetPlace(rectangleChart,part.Bounds);
			if(place==EnumToothChartPartPlace.Below && part.IsAnchoredBottom && !part.IsAnchoredTop) {
				return EnumToothChartPartPlace.Other;
			}
			return place;
		}

		///<summary>FB-4e (docs/specs/fb4-revisions.md, section 8): the lowest part under the chart (Patient Info in the standard layout) gives up
		///height as the chart grows, down to its least height, as one fixed to the bottom does. The sheet layout leaves it fixed to the top and a few
		///pixels short of the module's foot, so it was held at its height and the chart could grow by those few pixels only.</summary>
		public static void SetLowestBelowGivesHeight(Rectangle rectangleChart,List<ToothChartPart> listParts) {
			ToothChartPart? partLowest=null;
			foreach(ToothChartPart part in listParts) {
				if(GetPlace(rectangleChart,part)!=EnumToothChartPartPlace.Below) {
					continue;
				}
				if(partLowest==null || part.Bounds.Bottom>partLowest.Bounds.Bottom) {
					partLowest=part;
				}
			}
			if(partLowest!=null && partLowest.Bounds.Height>partLowest.HeightMinimum) {
				partLowest.IsAnchoredBottom=true;
			}
		}

		///<summary>The tooth chart's size at a ratio of the layout's size, its proportions kept.</summary>
		public static Size GetChartSize(Size sizeLayout,double ratio) {
			return new Size((int)Math.Round(sizeLayout.Width*ratio),(int)Math.Round(sizeLayout.Height*ratio));
		}

		///<summary>The largest ratio that keeps every part right of the chart inside the module's width, every part fixed to the bottom at least
		///its least height, and every other part under it inside the module's height. 1 when there is no room (the layout's size).</summary>
		public static double GetRatioMaximum(Rectangle rectangleChart,IEnumerable<ToothChartPart> listParts,Size sizeModule) {
			if(rectangleChart.Width<=0 || rectangleChart.Height<=0) {
				return 1;
			}
			double ratioMax=RATIO_MAXIMUM;
			ratioMax=Math.Min(ratioMax,1+(sizeModule.Height-rectangleChart.Bottom)/(double)rectangleChart.Height);
			foreach(ToothChartPart part in listParts) {
				switch(GetPlace(rectangleChart,part)) {
					case EnumToothChartPartPlace.Right:
						ratioMax=Math.Min(ratioMax,1+(sizeModule.Width-part.Bounds.Right+GetWidthGivable(part))/(double)rectangleChart.Width);
						break;
					case EnumToothChartPartPlace.Below:
						if(part.IsAnchoredBottom) {
							ratioMax=Math.Min(ratioMax,1+(part.Bounds.Height-part.HeightMinimum)/(double)rectangleChart.Height);
						}
						else {
							ratioMax=Math.Min(ratioMax,1+(sizeModule.Height-part.Bounds.Bottom)/(double)rectangleChart.Height);
						}
						break;
				}
			}
			return Math.Max(1,ratioMax);
		}

		///<summary>The ratio kept within 1 and the maximum; a ratio that is not a number is 1.</summary>
		public static double Clamp(double ratio,double ratioMaximum) {
			if(double.IsNaN(ratio) || double.IsInfinity(ratio)) {
				return 1;
			}
			return Math.Max(1,Math.Min(ratio,Math.Max(1,ratioMaximum)));
		}

		///<summary>Where a part goes when the chart is sizeChart instead of its layout's rectangle, in a module widthModule wide.</summary>
		public static Rectangle GetPartBounds(Rectangle rectangleChart,ToothChartPart part,Size sizeChart,int widthModule) {
			int dx=sizeChart.Width-rectangleChart.Width;
			int dy=sizeChart.Height-rectangleChart.Height;
			Rectangle rectangle=part.Bounds;
			switch(GetPlace(rectangleChart,part)) {
				case EnumToothChartPartPlace.Right:
					//FB-4e: moved right into the room at the module's right edge first; FB-4b: then narrower, down to its least width; then moved
					int widthRoom=Math.Max(0,widthModule-part.Bounds.Right);
					int widthGiven=Math.Min(Math.Max(0,dx-widthRoom),GetWidthGivable(part));
					rectangle.X+=dx;
					rectangle.Width-=widthGiven;
					return rectangle;
				case EnumToothChartPartPlace.Below:
					if(rectangle.Left==rectangleChart.Left && rectangle.Width==rectangleChart.Width) {
						rectangle.Width+=dx;//as wide as the chart
					}
					rectangle.Y+=dy;
					if(part.IsAnchoredBottom) {
						rectangle.Height=Math.Max(part.HeightMinimum,part.Bounds.Bottom-rectangle.Y);
					}
					return rectangle;
				default:
					return rectangle;
			}
		}

		///<summary>FB-4b: how much narrower a part right of the chart may get: down to its least width, never wider.</summary>
		public static int GetWidthGivable(ToothChartPart part) {
			if(part.WidthMinimum<=0) {
				return 0;
			}
			return Math.Max(0,part.Bounds.Width-part.WidthMinimum);
		}

		///<summary>The ratio for the grip dragged to pointCorner (the chart's new lower right corner wanted, in the module's coordinates): the larger
		///of the two directions, so the chart follows the pointer either way.</summary>
		public static double GetRatioForCorner(Rectangle rectangleChart,Point pointCorner) {
			if(rectangleChart.Width<=0 || rectangleChart.Height<=0) {
				return 1;
			}
			double ratioX=(pointCorner.X-rectangleChart.Left)/(double)rectangleChart.Width;
			double ratioY=(pointCorner.Y-rectangleChart.Top)/(double)rectangleChart.Height;
			return Math.Max(ratioX,ratioY);
		}

		#region The file
		///<summary>The users' ratios: one line per user, "userNum,ratio", written and read invariantly. A bad line is skipped and reported by its
		///number; a ratio outside 1 to RATIO_MAXIMUM is a bad line.</summary>
		public static Dictionary<long,double> Parse(string? text,List<string> listProblems) {
			Dictionary<long,double> dictRatios=new Dictionary<long,double>();
			if(string.IsNullOrEmpty(text)) {
				return dictRatios;
			}
			string[] arrayRows=text!.Split(new[] { "\r\n","\n" },StringSplitOptions.None);
			for(int i=0;i<arrayRows.Length;i++) {
				string row=arrayRows[i].Trim();
				if(row=="") {
					continue;
				}
				string[] arrayParts=row.Split(',');
				if(arrayParts.Length!=2 || !long.TryParse(arrayParts[0],NumberStyles.None,CultureInfo.InvariantCulture,out long userNum) || userNum<=0
					|| !double.TryParse(arrayParts[1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double ratio)
					|| ratio<1 || ratio>RATIO_MAXIMUM)
				{
					listProblems.Add("line "+(i+1).ToString(CultureInfo.InvariantCulture)+" is not a tooth chart size");
					continue;
				}
				dictRatios[userNum]=ratio;
			}
			return dictRatios;
		}

		public static string Format(IDictionary<long,double> dictRatios) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(KeyValuePair<long,double> pair in dictRatios.OrderBy(x => x.Key)) {
				stringBuilder.Append(pair.Key.ToString(CultureInfo.InvariantCulture)+","+pair.Value.ToStringNetFx("0.####",CultureInfo.InvariantCulture)+"\r\n");
			}
			return stringBuilder.ToString();
		}

		///<summary>The user's ratio: 1 (today's size) when none is kept.</summary>
		public static double Get(IDictionary<long,double> dictRatios,long userNum) {
			return dictRatios.TryGetValue(userNum,out double ratio) ? ratio : 1;
		}

		///<summary>The ratios with the user's set; a ratio of 1 removes the user's line (today's size needs none).</summary>
		public static Dictionary<long,double> Put(IDictionary<long,double> dictRatios,long userNum,double ratio) {
			Dictionary<long,double> dictResult=new Dictionary<long,double>(dictRatios);
			if(ratio<=1) {
				dictResult.Remove(userNum);
			}
			else {
				dictResult[userNum]=Math.Min(ratio,RATIO_MAXIMUM);
			}
			return dictResult;
		}
		#endregion The file
	}
}

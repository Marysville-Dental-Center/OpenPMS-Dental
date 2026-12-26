// GRID-RESIZE-2 (docs/specs/grid-column-resize.md, section 6): what GridOD and GridOld share for columns staff resize as in a table in
// Windows: the widths with a staff-sized column, the edge's hit test, and the widths staff gave, kept by heading while the window is
// open. Widths are kept at 96 DPI (GridColState.WidthUser96), so a sized column keeps its size at another scale. Each grid wires its own
// mouse handling (GridOD.ColumnResize.cs, GridOld.ColumnResize.cs); printing and sheets never use these widths.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDental.UI {
	public sealed class GridColumnResize {
		///<summary>A column is at least this wide (96 DPI) when staff size it.</summary>
		public const int WidthColumnMin96=20;
		///<summary>How near a column's right edge (96 DPI) the header shows the resize arrow.</summary>
		public const int WidthGrip96=4;
		///<summary>Room beside a heading (96 DPI): the sort arrow at its left and the same on its right.</summary>
		public const int WidthHeadingPad96=20;
		///<summary>Room beside a cell's text (96 DPI): the text starts 2 in and is drawn 1 narrower than the column; a few more so it is not cut.</summary>
		public const int WidthCellPad96=6;
		///<summary>The vertical scroll bar's width (96 DPI). The columns are laid out before the scroll bars, so they leave this at the grid's scale, not the bar's own width: after a change of scale that is still
		///the old one's.</summary>
		public const int WidthVScroll96=17;

		private readonly Dictionary<string,int> _dictWidths96=new Dictionary<string,int>(StringComparer.Ordinal);
		///<summary>The column being dragged, or -1.</summary>
		public int ColDragged=-1;
		///<summary>Where the drag started (the grid's own x) and the column's width then (current scale).</summary>
		public int XDragStart;
		public int WidthDragStart;
		///<summary>A double-click on an edge fitted a column: the button's release that follows is the resize's too.</summary>
		public bool IsUpTaken;

		///<summary>Records the width staff gave a column (96 DPI), on the column and by its heading; false when it already had it.</summary>
		public bool SetWidth96(GridColumn gridColumn,int width96) {
			int widthNew=Math.Max(WidthColumnMin96,width96);
			if(gridColumn.State.WidthUser96==widthNew) {
				return false;
			}
			gridColumn.State.WidthUser96=widthNew;
			_dictWidths96[gridColumn.Heading??""]=widthNew;//a column without a heading (some lists have one) is kept as ""
			return true;
		}

		///<summary>Gives the columns built again the widths staff gave columns of the same heading; true when any column has a sized width.</summary>
		public bool RestoreTo(IEnumerable<GridColumn> columns) {
			bool isAnySized=false;
			foreach(GridColumn gridColumn in columns) {
				if(gridColumn.State.WidthUser96==null && _dictWidths96.Count>0 && _dictWidths96.TryGetValue(gridColumn.Heading??"",out int width96)) {
					gridColumn.State.WidthUser96=width96;
				}
				isAnySized|=gridColumn.State.WidthUser96!=null;
			}
			return isAnySized;
		}

		///<summary>The widths (current scale) with a staff-sized column: a sized column has its width, the others their ColWidth, and the fill
		///columns not sized (IsWidthDynamic; where there is none, the last column, which these grids stretch) share the room left by weight,
		///each at least its arrayMinFill. isWider: the columns are wider than the list.</summary>
		public static int[] ComputeWidthsSized(IReadOnlyList<GridColumn> listColumns,int widthAvailable,Func<float,int> funcScale,IReadOnlyList<int> listMinFill,
			out bool isWider)
		{
			int[] arrayWidths=new int[listColumns.Count];
			isWider=false;
			if(listColumns.Count==0) {
				return arrayWidths;
			}
			bool hasDynamic=listColumns.Any(x => x.IsWidthDynamic);
			bool[] arrayIsFill=new bool[listColumns.Count];
			float sumFill=0;
			int widthOthers=0;
			for(int i=0;i<listColumns.Count;i++) {
				bool isFillKind=hasDynamic ? listColumns[i].IsWidthDynamic : i==listColumns.Count-1;
				arrayIsFill[i]=isFillKind && listColumns[i].State.WidthUser96==null;
				if(arrayIsFill[i]) {
					sumFill+=hasDynamic ? listColumns[i].DynamicWeight : 1f;
				}
				else {
					arrayWidths[i]=funcScale(Math.Max(WidthColumnMin96,listColumns[i].State.WidthUser96 ?? listColumns[i].ColWidth));
					widthOthers+=arrayWidths[i];
				}
			}
			int widthRoom=widthAvailable-widthOthers;
			for(int i=0;i<listColumns.Count;i++) {
				if(!arrayIsFill[i]) {
					continue;
				}
				float weight=hasDynamic ? listColumns[i].DynamicWeight : 1f;
				int widthMin=i<listMinFill.Count ? Math.Max(funcScale(WidthColumnMin96),listMinFill[i]) : funcScale(WidthColumnMin96);
				arrayWidths[i]=Math.Max(widthMin,(int)(widthRoom/sumFill*weight));
			}
			isWider=arrayWidths.Sum()>widthAvailable;
			return arrayWidths;
		}

		///<summary>The column whose right edge (the grid's x: -scroll + its Right) is within grip of x, or -1.</summary>
		public static int GetEdgeCol(IReadOnlyList<GridColumn> listColumns,int x,int scrollH,int grip) {
			int colNearest=-1;
			int distanceNearest=int.MaxValue;
			for(int i=0;i<listColumns.Count;i++) {
				int distance=Math.Abs(x-(-scrollH+listColumns[i].State.Right));
				if(distance<=grip && distance<distanceNearest) {
					colNearest=i;
					distanceNearest=distance;
				}
			}
			return colNearest;
		}
	}
}

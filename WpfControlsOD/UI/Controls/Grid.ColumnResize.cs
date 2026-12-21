// GRID-RESIZE: columns staff resize as in a table in Windows (docs/specs/grid-column-resize.md): drag a column's right edge in the
// header, double-click it to fit the column to its content; a sized column keeps its width while the list stays open, the fill column
// takes the room left (never less than its heading needs), and a horizontal scroll bar shows when the columns are wider than the list.
// On in every list (GRID-RESIZE-2, section 6); a list can turn it off with ColumnsResizable="False".
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CodeBase;

namespace WpfControls.UI {
	public partial class Grid {
		///<summary>A column is at least this wide when staff size it.</summary>
		public const int WidthColumnMin=20;
		///<summary>How near a column's right edge, in DIPs, the header shows the resize arrow.</summary>
		public const double WidthResizeGrip=4;
		///<summary>Room beside a heading: the sort arrow at its left (GRID: 2 to 10) and the same on its right.</summary>
		private const double WidthHeadingPad=20;
		///<summary>A cell's text starts 2 DIPs in and its text block is 3 narrower than the column (DrawRows); one more so it is not cut.</summary>
		private const double WidthCellPad=6;

		private bool _columnsResizable=true;
		private int _resizeCol=-1;
		private double _resizeStartX;
		private int _resizeStartWidth;
		///<summary>True when staff-sized columns are wider than the list: the horizontal scroll bar shows although HScrollVisible is off.</summary>
		private bool _isHScrollForSizedColumns;
		///<summary>The widths staff gave, by heading, so a list that builds its columns again keeps them while it is open.</summary>
		private readonly Dictionary<string,int> _dictWidthsUser=new Dictionary<string,int>(StringComparer.Ordinal);

		///<summary>Raised after staff resized a column (a drag step or a double-click), once the grid is laid out again.</summary>
		public event EventHandler? ColumnResized;

		///<summary>On by default (GRID-RESIZE-2): staff resize the columns by dragging a column's right edge in the header, or fit one with a double-click.</summary>
		[Category("OD")]
		[Description("On by default: staff resize the columns by dragging a column's right edge in the header, or fit one with a double-click.")]
		[DefaultValue(true)]
		public bool ColumnsResizable {
			get {
				return _columnsResizable;
			}
			set {
				_columnsResizable=value;
				if(!value) {
					canvasHeaders.Cursor=null;
				}
			}
		}

		///<summary>The full text of a cell (row, column) where a list shows its texts cut (CrmGridFit); null for the cell's own text. The
		///double-click's fit measures it.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Func<int,int,string?>? FuncCellTextFull { get; set; }

		///<summary>True while the horizontal scroll bar shows: HScrollVisible, or staff-sized columns wider than the list.</summary>
		private bool IsHScrollShown => _hScrollVisible || _isHScrollForSizedColumns;

		///<summary>The columns' widths for a list widthAvailable wide (without its border and vertical scroll bar). Without a staff-sized
		///column: as the grid always did, the fill columns (IsWidthDynamic) share the room the others leave by weight, at least 20 each, or
		///without one the last column takes the room left. With one: a sized column has its width, the others their ColWidth, and the fill
		///columns not sized (or the last column, where there is no fill column, if not sized) share the room left, each at least its
		///arrayMinFill. isWider: the columns are wider than the list.</summary>
		public static int[] ComputeWidths(IReadOnlyList<GridColumn> listColumns,int widthAvailable,IReadOnlyList<int> listMinFill,out bool isWider) {
			int[] arrayWidths=new int[listColumns.Count];
			isWider=false;
			if(listColumns.Count==0) {
				return arrayWidths;
			}
			bool hasDynamic=listColumns.Any(x => x.IsWidthDynamic);
			if(!listColumns.Any(x => x.State.WidthUser!=null)) {
				float sumWeights=0;
				int widthFixed=0;
				for(int i=0;i<listColumns.Count;i++) {
					if(listColumns[i].IsWidthDynamic) {
						sumWeights+=listColumns[i].DynamicWeight;
					}
					else {
						arrayWidths[i]=listColumns[i].ColWidth;
						widthFixed+=listColumns[i].ColWidth;
					}
				}
				if(hasDynamic) {
					int widthExtra=widthAvailable-widthFixed;
					for(int i=0;i<listColumns.Count;i++) {
						if(listColumns[i].IsWidthDynamic) {
							arrayWidths[i]=Math.Max((int)(widthExtra/sumWeights*listColumns[i].DynamicWeight),20);
						}
					}
				}
				else {
					int widthLast=widthAvailable-widthFixed+listColumns[listColumns.Count-1].ColWidth;
					if(widthLast>0) {
						arrayWidths[listColumns.Count-1]=widthLast;
					}
				}
				return arrayWidths;
			}
			bool[] arrayIsFill=new bool[listColumns.Count];
			for(int i=0;i<listColumns.Count;i++) {
				bool isFillKind=hasDynamic ? listColumns[i].IsWidthDynamic : i==listColumns.Count-1;
				arrayIsFill[i]=isFillKind && listColumns[i].State.WidthUser==null;
			}
			float sumFill=0;
			int widthOthers=0;
			for(int i=0;i<listColumns.Count;i++) {
				if(arrayIsFill[i]) {
					sumFill+=hasDynamic ? listColumns[i].DynamicWeight : 1f;
				}
				else {
					arrayWidths[i]=Math.Max(WidthColumnMin,listColumns[i].State.WidthUser ?? listColumns[i].ColWidth);
					widthOthers+=arrayWidths[i];
				}
			}
			int widthRoom=widthAvailable-widthOthers;
			for(int i=0;i<listColumns.Count;i++) {
				if(!arrayIsFill[i]) {
					continue;
				}
				float weight=hasDynamic ? listColumns[i].DynamicWeight : 1f;
				int widthMin=i<listMinFill.Count ? Math.Max(WidthColumnMin,listMinFill[i]) : WidthColumnMin;
				arrayWidths[i]=Math.Max(widthMin,(int)(widthRoom/sumFill*weight));
			}
			isWider=arrayWidths.Sum()>widthAvailable;
			return arrayWidths;
		}

		///<summary>The width that fits the column's content: its heading in the header's bold font with room for the sort arrow, and each
		///row's full text (FuncCellTextFull, else the cell's) in its own weight with the cell's inset; at least WidthColumnMin.</summary>
		public int GetWidthToFit(int col) {
			if(col<0 || col>=Columns.Count) {
				return WidthColumnMin;
			}
			double widthMax=MeasureText(Columns[col].Heading,FontWeights.Bold)+WidthHeadingPad;
			for(int r=0;r<ListGridRows.Count;r++) {
				GridRow gridRow=ListGridRows[r];
				if(col>=gridRow.Cells.Count) {
					continue;
				}
				string text=FuncCellTextFull?.Invoke(r,col) ?? gridRow.Cells[col].Text ?? "";
				bool isBold=gridRow.Cells[col].Bold==true || (gridRow.Cells[col].Bold==null && gridRow.Bold);
				widthMax=Math.Max(widthMax,MeasureText(text,isBold ? FontWeights.Bold : FontWeights.Normal)+WidthCellPad);
			}
			return Math.Max(WidthColumnMin,(int)Math.Ceiling(widthMax));
		}

		///<summary>The width a fill column keeps at least once staff sized another: its heading, with room for the sort arrow.</summary>
		public int GetWidthHeadingMin(int col) {
			if(col<0 || col>=Columns.Count) {
				return WidthColumnMin;
			}
			return Math.Max(WidthColumnMin,(int)Math.Ceiling(MeasureText(Columns[col].Heading,FontWeights.Bold)+WidthHeadingPad));
		}

		///<summary>Sets a column's width as staff sized it and lays the grid out again (a drag step, a double-click, or a test).</summary>
		public void SetColumnWidthUser(int col,int width) {
			if(col<0 || col>=Columns.Count) {
				return;
			}
			int widthNew=Math.Max(WidthColumnMin,width);
			if(Columns[col].State.WidthUser==widthNew) {
				return;
			}
			Columns[col].State.WidthUser=widthNew;
			_dictWidthsUser[Columns[col].Heading??""]=widthNew;//a column without a heading is kept as ""
			LayOutAfterColumnResize();
			ColumnResized?.Invoke(this,EventArgs.Empty);
		}

		///<summary>The column whose right edge is within the grip of x (in the header's own coordinates), or -1.</summary>
		public int GetResizeEdgeCol(double x) {
			if(!_columnsResizable) {
				return -1;
			}
			int colNearest=-1;
			double distanceNearest=double.MaxValue;
			for(int i=0;i<Columns.Count;i++) {
				double distance=Math.Abs(x-Columns[i].State.Right);
				if(distance<=WidthResizeGrip && distance<distanceNearest) {
					colNearest=i;
					distanceNearest=distance;
				}
			}
			return colNearest;
		}

		///<summary>True once staff sized a column of this list (it, or a column of the same heading before the list was built again).</summary>
		private bool IsAnyColumnSized() {
			if(_dictWidthsUser.Count>0) {
				return true;
			}
			for(int i=0;i<Columns.Count;i++) {
				if(Columns[i].State.WidthUser!=null) {
					return true;
				}
			}
			_isHScrollForSizedColumns=false;
			return false;
		}

		///<summary>The widths for a resizable grid with a sized column, in place of ComputeColumns' own (called from it).</summary>
		private void ComputeColumnWidthsResizable() {
			int widthAvailable=(int)ActualWidth-2;
			if(scrollV.Visibility==Visibility.Visible) {
				widthAvailable-=(int)scrollV.Width;
			}
			List<GridColumn> listColumns=Columns.ToList();
			foreach(GridColumn gridColumn in listColumns) {
				if(gridColumn.State.WidthUser==null && _dictWidthsUser.TryGetValue(gridColumn.Heading??"",out int widthUser)) {
					gridColumn.State.WidthUser=widthUser;//a column built again keeps the width staff gave it
				}
			}
			List<int> listMinFill=Enumerable.Range(0,listColumns.Count).Select(GetWidthHeadingMin).ToList();
			int[] arrayWidths=ComputeWidths(listColumns,widthAvailable,listMinFill,out bool isWider);
			for(int i=0;i<listColumns.Count;i++) {
				if(arrayWidths[i]>0 || listColumns[i].State.WidthUser!=null) {
					listColumns[i].State.Width=arrayWidths[i];
				}
			}
			_isHScrollForSizedColumns=isWider && !_hScrollVisible;
		}

		private void LayOutAfterColumnResize() {
			ClearAll();
			ComputeRows();
			ComputeColumns();
			DrawHeaders();
			DrawRows();
			DrawRowSelections();
			DrawGridlinesVert();
			LayoutScrolls();
		}

		private double MeasureText(string text,FontWeight fontWeight) {
			if(string.IsNullOrEmpty(text)) {
				return 0;
			}
			Typeface typeface=new Typeface(FontFamily,FontStyles.Normal,fontWeight,FontStretches.Normal);
			FormattedText formattedText=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,typeface,FontSize,UiTheme.GetBrushWpf(EnumUiColor.Text),1.0);
			return formattedText.WidthIncludingTrailingWhitespace;
		}

		///<summary>A press at x in the header (its own coordinates): on a column's edge it starts a resize, or with a double-click (clickCount
		///2) fits the column; true when it was on an edge, and the header's click does nothing else then.</summary>
		public bool ResizeMouseDownAt(double x,int clickCount) {
			int col=GetResizeEdgeCol(x);
			if(col==-1) {
				return false;
			}
			if(clickCount>=2) {
				EndResizeDrag();
				SetColumnWidthUser(col,GetWidthToFit(col));
				return true;
			}
			_resizeCol=col;
			_resizeStartX=x;
			_resizeStartWidth=Columns[col].State.Width;
			canvasHeaders.CaptureMouse();
			return true;
		}

		///<summary>The pointer at x in the header: during a resize the column follows it; otherwise the resize arrow shows over an edge.</summary>
		public void ResizeMouseMoveTo(double x,bool isLeftPressed) {
			if(!_columnsResizable) {
				return;
			}
			if(_resizeCol>=0) {
				if(!isLeftPressed) {
					EndResizeDrag();
					return;
				}
				SetColumnWidthUser(_resizeCol,(int)Math.Round(_resizeStartWidth+x-_resizeStartX));
				return;
			}
			Cursor? cursor=GetResizeEdgeCol(x)==-1 ? null : Cursors.SizeWE;
			if(canvasHeaders.Cursor!=cursor) {
				canvasHeaders.Cursor=cursor;
			}
		}

		///<summary>The button released: a resize ends; true when one was going on.</summary>
		public bool ResizeMouseUp() {
			if(_resizeCol<0) {
				return false;
			}
			EndResizeDrag();
			return true;
		}

		///<summary>The resize arrow over the header, as the pointer last left it (a test reads it).</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public bool IsResizeCursorShown => canvasHeaders.Cursor==Cursors.SizeWE;

		private bool HandleResizeMouseDown(MouseButtonEventArgs e) {
			if(!ResizeMouseDownAt(e.GetPosition(canvasHeaders).X,e.ClickCount)) {
				return false;
			}
			e.Handled=true;
			return true;
		}

		private void canvasHeaders_MouseMoveResize(object sender,MouseEventArgs e) {
			ResizeMouseMoveTo(e.GetPosition(canvasHeaders).X,e.LeftButton==MouseButtonState.Pressed);
		}

		private void canvasHeaders_MouseLeftButtonUpResize(object sender,MouseButtonEventArgs e) {
			if(ResizeMouseUp()) {
				e.Handled=true;
			}
		}

		private void EndResizeDrag() {
			_resizeCol=-1;
			if(canvasHeaders.IsMouseCaptured) {
				canvasHeaders.ReleaseMouseCapture();
			}
		}
	}
}

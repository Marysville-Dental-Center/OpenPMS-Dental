// GRID-RESIZE-2 (docs/specs/grid-column-resize.md, section 6): GridOld's columns (the Chart module's progress notes) staff resize as in a table in Windows: drag a column's
// right edge in the header, double-click it to fit the heading and every row's text; a sized column keeps its width while the window is
// open, the fill column (or the stretched last column) takes the room left, and a horizontal scroll bar shows when the columns are wider
// than the list. Printing and sheets keep the widths the program gives. The shared part: GridColumnResize.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	public partial class GridOld {
		private bool _columnsResizable=true;
		private readonly GridColumnResize _gridColumnResize=new GridColumnResize();
		///<summary>True when staff-sized columns are wider than the list: the horizontal scroll bar shows although HScrollVisible is off.</summary>
		private bool _isHScrollForSizedColumns;
		private bool _isResizeCursorShown;

		///<summary>Raised after staff resized a column (a drag step or a double-click), once the grid is laid out again.</summary>
		public event EventHandler? ColumnResized;

		///<summary>On by default: staff resize the columns by dragging a column's right edge in the header, or fit one with a double-click.</summary>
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
					SetResizeCursor(false);
				}
			}
		}

		///<summary>The resize arrow shows over the header (a test reads it).</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public bool IsResizeCursorShown => _isResizeCursorShown;

		///<summary>True while the horizontal scroll bar shows: HScrollVisible, or staff-sized columns wider than the list.</summary>
		private bool IsHScrollShown => _hScrollVisible || _isHScrollForSizedColumns;

		///<summary>Resizing works on screen only, in a grid with a header: never for a sheet or a printout.</summary>
		private bool IsResizeOn => _columnsResizable && !IsForSheets && !IsPrintFonts() && _heightHeader>0;

		///<summary>The column whose right edge is within the grip of (x,y) in the header, or -1.</summary>
		public int GetResizeEdgeCol(int x,int y) {
			if(!IsResizeOn || y<1+ScaleI(_heightTitle) || y>=1+OriginY()) {
				return -1;
			}
			return GridColumnResize.GetEdgeCol(Columns.ToList(),x,IsHScrollShown ? hScroll.Value : 0,ScaleI(GridColumnResize.WidthGrip96));
		}

		///<summary>Sets a column's width as staff sized it (96 DPI) and lays the grid out again.</summary>
		public void SetColumnWidthUser96(int col,int width96) {
			if(col<0 || col>=Columns.Count || !_gridColumnResize.SetWidth96(Columns[col],width96)) {
				return;
			}
			LayOutAfterColumnResize();
			ColumnResized?.Invoke(this,EventArgs.Empty);
		}

		///<summary>The width (96 DPI) that fits the column: its heading in the header font with room for the sort arrow, and each row's text
		///in its own font with the cell's inset.</summary>
		public int GetWidthToFit96(int col) {
			if(col<0 || col>=Columns.Count) {
				return GridColumnResize.WidthColumnMin96;
			}
			using Graphics g=CreateGraphics();
			float widthMax=MeasureScreen(g,Columns[col].Heading??"",_fontHeader)+ScaleI(GridColumnResize.WidthHeadingPad96);
			for(int r=0;r<ListGridRows.Count;r++) {
				GridRow gridRow=ListGridRows[r];
				if(col>=gridRow.Cells.Count || string.IsNullOrEmpty(gridRow.Cells[col].Text)) {
					continue;
				}
				bool isBold=gridRow.Cells[col].Bold==YN.Yes || (gridRow.Cells[col].Bold==YN.Unknown && gridRow.Bold);
				float widthText=MeasureScreen(g,gridRow.Cells[col].Text,isBold ? _fontCellBold : _fontCell);
				widthMax=Math.Max(widthMax,widthText+ScaleI(GridColumnResize.WidthCellPad96));
			}
			return Math.Max(GridColumnResize.WidthColumnMin96,Unscale96((int)Math.Ceiling(widthMax)));
		}

		///<summary>A press at (x,y): on a column's edge it starts a drag, or with a double-click (clicks 2) fits the column; true when it was on
		///an edge, and the press does nothing else then (no sort, no heading click, no selection).</summary>
		public bool ResizeMouseDownAt(int x,int y,int clicks) {
			int col=GetResizeEdgeCol(x,y);
			if(col==-1) {
				return false;
			}
			if(clicks>=2) {
				_gridColumnResize.ColDragged=-1;
				_gridColumnResize.IsUpTaken=true;
				SetColumnWidthUser96(col,GetWidthToFit96(col));
				return true;
			}
			_gridColumnResize.ColDragged=col;
			_gridColumnResize.XDragStart=x;
			_gridColumnResize.WidthDragStart=Columns[col].State.Width;
			_gridColumnResize.IsUpTaken=true;
			return true;
		}

		///<summary>The pointer at (x,y): during a drag the column follows it (true: the move is the drag's); otherwise the resize arrow shows
		///over an edge (false: the grid's hover goes on).</summary>
		public bool ResizeMouseMoveTo(int x,int y,bool isLeftPressed) {
			if(_gridColumnResize.ColDragged>=0) {
				if(!isLeftPressed) {
					_gridColumnResize.ColDragged=-1;
					return false;
				}
				int widthNew=_gridColumnResize.WidthDragStart+x-_gridColumnResize.XDragStart;
				SetColumnWidthUser96(_gridColumnResize.ColDragged,Unscale96(widthNew));
				return true;
			}
			SetResizeCursor(GetResizeEdgeCol(x,y)!=-1);
			return false;
		}

		///<summary>The button released: true when the press was the resize's (a drag or a fit), so the grid's own release does nothing.</summary>
		public bool ResizeMouseUp() {
			bool isTaken=_gridColumnResize.IsUpTaken;
			_gridColumnResize.IsUpTaken=false;
			_gridColumnResize.ColDragged=-1;
			return isTaken;
		}

		///<summary>The widths with a staff-sized column, in place of ComputeColumns' own (called from it); false with none sized, or where
		///resizing does not work (a sheet, a printout), so ComputeColumns does as it always did.</summary>
		private bool ComputeColumnWidthsSized() {
			_isHScrollForSizedColumns=false;
			if(!IsResizeOn || !_gridColumnResize.RestoreTo(Columns.ToList())) {
				return false;
			}
			List<GridColumn> listColumns=Columns.ToList();
			if(_hScrollVisible) {
				for(int i=0;i<listColumns.Count;i++) {
					listColumns[i].State.Width=ScaleI(Math.Max(GridColumnResize.WidthColumnMin96,listColumns[i].State.WidthUser96 ?? listColumns[i].ColWidth));
				}
				return true;
			}
			int widthAvailable=Width-2;
			if(vScroll.Visible) {
				widthAvailable-=ScaleI(GridColumnResize.WidthVScroll96);
			}
			List<int> listMinFill=new List<int>();
			using(Graphics g=CreateGraphics()) {
				foreach(GridColumn gridColumn in listColumns) {
					listMinFill.Add((int)Math.Ceiling(MeasureScreen(g,gridColumn.Heading??"",_fontHeader))+ScaleI(GridColumnResize.WidthHeadingPad96));
				}
			}
			int[] arrayWidths=GridColumnResize.ComputeWidthsSized(listColumns,widthAvailable,ScaleI,listMinFill,out bool isWider);
			for(int i=0;i<listColumns.Count;i++) {
				listColumns[i].State.Width=arrayWidths[i];
			}
			_isHScrollForSizedColumns=isWider;
			return true;
		}

		private void LayOutAfterColumnResize() {
			ComputeColumns();
			using(Graphics g=CreateGraphics()) {
				ComputeRows(g);
			}
			LayoutScrollsAndFonts();
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e) {
			base.OnMouseLeave(e);
			if(_gridColumnResize.ColDragged<0) {
				SetResizeCursor(false);
			}
		}

		private void SetResizeCursor(bool isShown) {
			if(_isResizeCursorShown==isShown) {
				return;
			}
			_isResizeCursorShown=isShown;
			Cursor=isShown ? Cursors.SizeWE : Cursors.Default;
		}

		///<summary>The text's width in pixels on screen at the grid's scale. The fonts are in points at the zoom only; the screen draws them at the
		///window's scale, which this grid's own Graphics (CreateGraphics, 96 DPI as a rule) does not have: so measured at the Graphics' DPI, then
		///at the scale. ComputeRows' wrap measure agrees (its font scaled by the scale on the same Graphics).</summary>
		private float MeasureScreen(Graphics g,string text,Font font) {
			if(string.IsNullOrEmpty(text)) {
				return 0;
			}
			return g.MeasureString(text,font).Width*96f/Math.Max(1f,g.DpiX)*_scaleMS;
		}

		///<summary>Converts a width at the current scale to 96 DPI.</summary>
		private int Unscale96(int pixels) {
			float scaleTotal=_scaleMS*_zoomLocal;
			return (int)Math.Round(pixels/Math.Max(0.01f,scaleTotal));
		}
	}
}

// CRM-1b: a CRM list whose every column shows at the module's default size, in the website's order (crm.md 12.3, 12.4; the gallery review of
// 2026-11-30): the fixed columns are as wide as their usual content, one column (IsWidthDynamic) takes the room left, the grid draws one line a
// row, a text longer than its column is cut with an ellipsis, and the full text is the cell's tool tip. The grid is the program's own (ui:Grid);
// this only sets its cells' texts and its tool tip. GRID-RESIZE (docs/specs/grid-column-resize.md): staff resize its columns (ColumnsResizable);
// the texts are cut to the widths they gave, and a double-click on an edge fits the full texts.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CodeBase;
using WpfControls.UI;

namespace OpenPmsDental {
	internal sealed class CrmGridFit {
		public const string Ellipsis="...";
		///<summary>Room the grid keeps beside its columns: its border and a vertical scroll bar.</summary>
		private const double WidthReserved=2+SystemParametersScrollBar;
		private const double SystemParametersScrollBar=17;
		///<summary>A cell's text starts 2 DIPs in and its text block is 3 narrower than the column (ui:Grid).</summary>
		private const double InsetText=6;
		private readonly WpfControls.UI.Grid _grid;
		private List<string[]> _listTexts=new List<string[]>();
		private double _widthFitted;

		public CrmGridFit(WpfControls.UI.Grid grid) {
			_grid=grid;
			_grid.WrapText=false;
			_grid.HScrollVisible=false;
			_grid.ColumnsResizable=true;
			_grid.FuncCellTextFull=(row,col) => row<_listTexts.Count && col<_listTexts[row].Length ? _listTexts[row][col] : null;
			_grid.ColumnResized+=(sender,e) => Apply();
			_grid.SizeChanged+=(sender,e) => {
				if(Math.Abs(e.NewSize.Width-_widthFitted)>0.5) {
					Apply();
				}
			};
			_grid.MouseMove+=Grid_MouseMove;
			_grid.MouseLeave+=(sender,e) => _grid.ToolTip=null;
		}

		///<summary>Other widths for the columns that stand there, by their headings. The rows, what is selected and the widths that staff gave stay.</summary>
		public void SetWidths(IReadOnlyDictionary<string,int> dictWidths) {
			for(int i=0;i<_grid.Columns.Count;i++) {//ToList has copies
				if(dictWidths.TryGetValue(_grid.Columns[i].Heading,out int width)) {
					_grid.Columns[i].ColWidth=width;
				}
			}
			int indexSelected=_grid.GetSelectedIndex();
			int scrollValue=(int)_grid.ScrollValue;
			_grid.BeginUpdate();
			_grid.EndUpdate();
			if(indexSelected>=0 && indexSelected<_grid.ListGridRows.Count) {
				_grid.SetSelected(indexSelected);
			}
			_grid.ScrollValue=scrollValue;
			Apply();
		}

		///<summary>Keeps the full texts of the rows just filled (call after EndUpdate) and fits them to the columns.</summary>
		public void Capture() {
			_listTexts=_grid.ListGridRows.Select(x => x.Cells.Select(y => y.Text).ToArray()).ToList();
			Apply();
		}

		///<summary>The fill column's width now: what the fixed columns leave.</summary>
		public double GetFillWidth(double widthGrid) {
			double widthFixed=_grid.Columns.ToList().Where(x => !x.IsWidthDynamic).Sum(x => (double)x.ColWidth);
			return Math.Max(20,widthGrid-WidthReserved-widthFixed);
		}

		///<summary>Cuts each cell's full text to its column's width, keeping the selection.</summary>
		public void Apply() {
			double widthGrid=_grid.ActualWidth>0 ? _grid.ActualWidth : (double.IsNaN(_grid.Width) ? 0 : _grid.Width);
			if(widthGrid<=0 || _listTexts.Count!=_grid.ListGridRows.Count) {
				return;
			}
			_widthFitted=widthGrid;
			List<GridColumn> listColumns=_grid.Columns.ToList();
			double widthFill=GetFillWidth(widthGrid);
			//With a column staff sized, the widths the grid shows (Grid.ComputeWidths); without, the fill column takes what the others leave.
			int[]? arrayWidthsSized=null;
			if(listColumns.Any(x => x.State.WidthUser!=null)) {
				List<int> listMinFill=Enumerable.Range(0,listColumns.Count).Select(_grid.GetWidthHeadingMin).ToList();
				arrayWidthsSized=WpfControls.UI.Grid.ComputeWidths(listColumns,(int)(widthGrid-WidthReserved),listMinFill,out bool _);
			}
			Typeface typeface=new Typeface(_grid.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
			bool isChanged=false;
			for(int i=0;i<_grid.ListGridRows.Count;i++) {
				GridRow gridRow=_grid.ListGridRows[i];
				for(int c=0;c<gridRow.Cells.Count && c<listColumns.Count && c<_listTexts[i].Length;c++) {
					double widthColumn=arrayWidthsSized!=null ? arrayWidthsSized[c] : (listColumns[c].IsWidthDynamic ? widthFill : listColumns[c].ColWidth);
					FontWeight fontWeight=gridRow.Cells[c].Bold==true || (gridRow.Cells[c].Bold==null && gridRow.Bold) ? FontWeights.Bold : FontWeights.Normal;
					string text=Fit(_listTexts[i][c],widthColumn-InsetText,new Typeface(typeface.FontFamily,FontStyles.Normal,fontWeight,FontStretches.Normal),
						_grid.FontSize);
					if(gridRow.Cells[c].Text!=text) {
						gridRow.Cells[c].Text=text;
						isChanged=true;
					}
				}
			}
			if(!isChanged) {
				return;
			}
			int indexSelected=_grid.GetSelectedIndex();
			_grid.BeginUpdate();
			_grid.EndUpdate();
			if(indexSelected>=0 && indexSelected<_grid.ListGridRows.Count) {
				_grid.SetSelected(indexSelected);
			}
		}

		///<summary>The text as it fits the width, cut with an ellipsis where it does not.</summary>
		public static string Fit(string text,double width,Typeface typeface,double fontSize) {
			if(string.IsNullOrEmpty(text) || Measure(text,typeface,fontSize)<=width) {
				return text;
			}
			int lengthLow=0;
			int lengthHigh=text.Length;
			while(lengthLow<lengthHigh) {
				int length=(lengthLow+lengthHigh+1)/2;
				if(Measure(text.Substring(0,length).TrimEnd()+Ellipsis,typeface,fontSize)<=width) {
					lengthLow=length;
				}
				else {
					lengthHigh=length-1;
				}
			}
			return lengthLow==0 ? Ellipsis : text.Substring(0,lengthLow).TrimEnd()+Ellipsis;
		}

		private static double Measure(string text,Typeface typeface,double fontSize) {
			FormattedText formattedText=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,typeface,fontSize,UiTheme.GetBrushWpf(EnumUiColor.Text),1.0);
			return formattedText.WidthIncludingTrailingWhitespace;
		}

		///<summary>The full text of a cut cell under the pointer is the grid's tool tip.</summary>
		private void Grid_MouseMove(object sender,MouseEventArgs e) {
			Point point=e.GetPosition(_grid);
			int row=_grid.PointToRow(point.Y);
			int col=_grid.PointToCol(point.X);
			string? textFull=null;
			if(row>=0 && row<_listTexts.Count && row<_grid.ListGridRows.Count && col>=0 && col<_listTexts[row].Length
				&& col<_grid.ListGridRows[row].Cells.Count && _grid.ListGridRows[row].Cells[col].Text!=_listTexts[row][col])
			{
				textFull=_listTexts[row][col];
			}
			if(!Equals(_grid.ToolTip,textFull)) {
				_grid.ToolTip=textFull;
			}
		}
	}
}

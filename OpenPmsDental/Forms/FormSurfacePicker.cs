// SCRIBE-2b (docs/port-notes/SCRIBE-2b.md): the surfaces of one tooth, picked as the Chart's Enter Treatment lays them out: facial above, mesial and distal beside, lingual
// below, occlusal or incisal in the middle. The window only returns the result (Surfaces). Its controls are made in code, as the tooth picker's are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public class FormSurfacePicker:FormODBase {
		private const int CELL_WIDTH=64;
		private const int CELL_HEIGHT=40;
		private const int CELL_GAP=4;
		///<summary>The letters picked, as the database has them for this tooth. Set on OK.</summary>
		public string Surfaces="";
		///<summary>Where to open: beside this screen point, kept on its screen. Null keeps the location set by the caller.</summary>
		public Point? PointAnchor;
		private readonly HashSet<char> _hashSetPicked=new HashSet<char>();
		private readonly List<SurfaceCell> _listCells=new List<SurfaceCell>();
		private readonly ControlDoubleBuffered chart;
		private readonly UI.Button butOK;
		private SurfaceCell? _surfaceCellHover;

		private sealed class SurfaceCell {
			public char Letter;
			public string Text="";
			///<summary>At 96 dpi.</summary>
			public Rectangle Rectangle;
		}

		///<summary>surfaces: as staff read them. toothNum: as the database has it.</summary>
		public FormSurfacePicker(string surfaces,string toothNum,ToothNumberingNomenclature toothNumberingNomenclature) {
			bool isAnterior=Tooth.IsAnterior(toothNum);
			AddCell('F',"F",1,0,isShown:isAnterior);
			AddCell('B',"B",1,0,isShown:!isAnterior);
			AddCell('M',"M",0,1);
			AddCell('I',"I",1,1,isShown:isAnterior);
			AddCell('O',"O",1,1,isShown:!isAnterior);
			AddCell('D',"D",2,1);
			AddCell('L',"L",1,2);
			foreach(char c in surfaces.ToUpperInvariant()) {
				char letter=c=='B' || c=='F' || c=='V' ? (isAnterior ? 'F' : 'B') : c;
				if(_listCells.Exists(x => x.Letter==letter)) {
					_hashSetPicked.Add(letter);
				}
			}
			SuspendLayout();
			int widthChart=3*CELL_WIDTH+2*CELL_GAP;
			int xRight=UiGrid.PAD+widthChart;
			Label labelTooth=new Label { Name="labelTooth",Text=Lan.g(this,"Tooth")+" "+Tooth.Display(toothNum,toothNumberingNomenclature),Location=new Point(UiGrid.PAD,UiGrid.PAD),
				Size=new Size(widthChart,20),TextAlign=ContentAlignment.MiddleLeft };
			Controls.Add(labelTooth);
			chart=new ControlDoubleBuffered { Name="chart",Location=new Point(UiGrid.PAD,labelTooth.Bottom+UiGrid.ROW_GAP),Size=new Size(widthChart,3*CELL_HEIGHT+2*CELL_GAP),TabStop=false };
			chart.Paint+=chart_Paint;
			chart.MouseDown+=chart_MouseDown;
			chart.MouseMove+=chart_MouseMove;
			chart.MouseLeave+=(sender,e) => {
				_surfaceCellHover=null;
				chart.Invalidate();
			};
			Controls.Add(chart);
			int yButtons=chart.Bottom+UiGrid.SECTION_GAP;
			UI.Button butCancel=new UI.Button { Name="butCancel",Text="Cancel",Location=new Point(xRight-75,yButtons),Size=new Size(75,26),TabIndex=2 };
			butCancel.Click+=(sender,e) => DialogResult=DialogResult.Cancel;
			Controls.Add(butCancel);
			butOK=new UI.Button { Name="butOK",Text="OK",Location=new Point(xRight-75-UiGrid.DIALOG_GAP-75,yButtons),Size=new Size(75,26),TabIndex=1 };
			butOK.Click+=(sender,e) => Accept();
			Controls.Add(butOK);
			ClientSize=new Size(xRight+UiGrid.PAD,yButtons+26+UiGrid.PAD);
			Name="FormSurfacePicker";
			ShowIcon=false;
			ShowInTaskbar=false;
			MinimizeBox=false;
			MaximizeBox=false;
			StartPosition=FormStartPosition.Manual;
			Text="Surfaces";
			ResumeLayout(false);
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void AddCell(char letter,string text,int column,int row,bool isShown=true) {
			if(isShown) {
				_listCells.Add(new SurfaceCell { Letter=letter,Text=text,Rectangle=new Rectangle(column*(CELL_WIDTH+CELL_GAP),row*(CELL_HEIGHT+CELL_GAP),CELL_WIDTH,CELL_HEIGHT) });
			}
		}

		protected override void OnLoad(EventArgs e) {
			base.OnLoad(e);//sizes the window for the monitor's dpi
			if(PointAnchor==null) {
				return;
			}
			Rectangle rectangleArea=System.Windows.Forms.Screen.FromPoint(PointAnchor.Value).WorkingArea;
			Location=new Point(Math.Max(rectangleArea.Left,Math.Min(PointAnchor.Value.X+16,rectangleArea.Right-Width)),
				Math.Max(rectangleArea.Top,Math.Min(PointAnchor.Value.Y-Height/2,rectangleArea.Bottom-Height)));
		}

		private void Accept() {
			Surfaces=new string("MOIDBFL".Where(x => _hashSetPicked.Contains(x)).ToArray());
			DialogResult=DialogResult.OK;
		}

		private SurfaceCell? HitTest(Point point) {
			float scale=LayoutManager.ScaleMy();
			return _listCells.Find(x => ScaleRectangle(x.Rectangle,scale).Contains(point));
		}

		private void chart_MouseDown(object? sender,MouseEventArgs e) {
			SurfaceCell? surfaceCell=e.Button==MouseButtons.Left ? HitTest(e.Location) : null;
			if(surfaceCell==null) {
				return;
			}
			if(!_hashSetPicked.Remove(surfaceCell.Letter)) {
				_hashSetPicked.Add(surfaceCell.Letter);
			}
			chart.Invalidate();
		}

		private void chart_MouseMove(object? sender,MouseEventArgs e) {
			SurfaceCell? surfaceCell=HitTest(e.Location);
			if(surfaceCell!=_surfaceCellHover) {
				_surfaceCellHover=surfaceCell;
				chart.Invalidate();
			}
		}

		private void chart_Paint(object? sender,PaintEventArgs e) {
			Graphics g=e.Graphics;
			g.Clear(UiTheme.Surface);
			float scale=LayoutManager.ScaleMy();
			using Font font=new Font(UiTheme.FontBody.FontFamily,LayoutManager.ScaleFontODZoom(UiTheme.FontBody.SizeInPoints*1.3f));
			foreach(SurfaceCell surfaceCell in _listCells) {
				Rectangle rectangle=ScaleRectangle(surfaceCell.Rectangle,scale);
				bool isPicked=_hashSetPicked.Contains(surfaceCell.Letter);
				g.FillRectangle(UiTheme.GetBrush(isPicked ? EnumUiColor.Accent : surfaceCell==_surfaceCellHover ? EnumUiColor.SubtleHover : EnumUiColor.SurfaceRaised),rectangle);
				g.DrawRectangle(UiTheme.GetPen(EnumUiColor.StrokeStrong),rectangle.X,rectangle.Y,rectangle.Width-1,rectangle.Height-1);
				TextRenderer.DrawText(g,surfaceCell.Text,font,rectangle,isPicked ? UiTheme.TextOnAccent : UiTheme.Text,
					TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
			}
		}

		///<summary>A letter picks or lets go of its surface, Enter is OK, Esc is Cancel.</summary>
		protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
			if(keyData==Keys.Escape) {
				DialogResult=DialogResult.Cancel;
				return true;
			}
			if(keyData==Keys.Enter && !(ActiveControl is System.Windows.Forms.Button && ActiveControl!=butOK)) {
				Accept();
				return true;
			}
			SurfaceCell? surfaceCell=keyData>=Keys.A && keyData<=Keys.Z ? _listCells.Find(x => x.Letter==(char)keyData) : null;
			if(surfaceCell!=null) {
				if(!_hashSetPicked.Remove(surfaceCell.Letter)) {
					_hashSetPicked.Add(surfaceCell.Letter);
				}
				chart.Invalidate();
				return true;
			}
			return base.ProcessCmdKey(ref msg,keyData);
		}

		private static Rectangle ScaleRectangle(Rectangle rectangle,float scale) {
			return new Rectangle((int)Math.Round(rectangle.X*scale),(int)Math.Round(rectangle.Y*scale),(int)Math.Round(rectangle.Width*scale),
				(int)Math.Round(rectangle.Height*scale));
		}
	}
}

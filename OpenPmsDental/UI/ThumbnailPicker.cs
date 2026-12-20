// FB-4c (docs/specs/fb4-revisions.md, section 4.1): pictures as thumbnails under their folder names, for choosing several (Attach Images). Each
// tile is the picture fitted into a square, with two lines under it (the date; the tooth numbers or the description). Click selects one, Ctrl+click
// adds or removes one, Shift+click selects the run from the last click; the arrow keys move, Shift with them extends, Ctrl+A selects all;
// double-click or Enter activates. Painted by itself with the theme's tokens, with no child controls (the layout manager lays out only the
// controls it knows), scrolled by the control's own scroll bar (AutoScroll). The layout is a pure function (GetLayout), tested without a window.
// PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 1): a folder may have a note, drawn on lines of its own under the title in a header made
// higher for it (only a folder with a note has them); a tile may be one that cannot be picked (a click, Shift, Ctrl, Ctrl+A and the arrow keys
// skip it), as a scan that cannot be sent as an EOB.
// PROC-ATTACH-UX (docs/specs/procedure-attachments-flow.md): a ticked picture (ticks: IsClickToggling) has a tick mark in its corner as well as
// its frame.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI {
	public class ThumbnailPicker:ScrollableControl {
		#region Sizes at 96 dpi
		public const int SIZE_PICTURE_96=120;
		public const int PAD_TILE_96=6;
		public const int GAP_TILE_96=8;
		public const int HEIGHT_HEADER_96=24;
		public const int PAD_AREA_96=8;
		///<summary>PROC-ATTACH-UX: the tick's disc on a ticked picture.</summary>
		public const int SIZE_TICK_96=22;
		#endregion Sizes at 96 dpi

		public class Tile {
			///<summary>The caller's object (a Document).</summary>
			public object? Tag;
			public string Line1="";
			public string Line2="";
			///<summary>The picture, already fitted into a square of the tile's picture size; null while it loads. The picker disposes it.</summary>
			public Bitmap? Bitmap;
			///<summary>Shown instead of a picture when none could be made ("" while loading).</summary>
			public string TextNoPicture="";
			///<summary>PRIMARY-EOB: false for a tile that cannot be picked (a click, Shift, Ctrl, Ctrl+A and the arrow keys skip it).</summary>
			public bool IsPickable=true;
		}

		public class Group {
			public string Title="";
			public List<Tile> ListTiles=new List<Tile>();
			///<summary>PRIMARY-EOB: the folder's note, one header line each under the title; none for most folders, whose header keeps one line.</summary>
			public List<string> ListNoteLines=new List<string>();
		}

		///<summary>Where the headers and tiles go at a width (all in pixels).</summary>
		public class Layout {
			public List<Rectangle> ListHeaders=new List<Rectangle>();
			public List<Rectangle> ListTiles=new List<Rectangle>();
			public int Columns;
			public int HeightTotal;
		}

		private List<Group> _listGroups=new List<Group>();
		///<summary>Every tile in the order shown.</summary>
		private List<Tile> _listTilesFlat=new List<Tile>();
		private readonly HashSet<Tile> _hashSetSelected=new HashSet<Tile>();
		private Tile? _tileAnchor;
		private Tile? _tileFocus;
		private Layout _layout=new Layout();
		///<summary>Scales a 96-dpi length to this window's pixels (the form's layout manager); identity until the form sets it.</summary>
		public Func<int,int> FuncScale=x => x;
		///<summary>Scales a 96-dpi length to this window's pixels without rounding (the form's layout manager, dpi and zoom), for the text: the
		///picker draws its text in pixels at its own scale, as MonthCalendarOD does (UI-CAL-2), not in points that Windows scales by its dpi;
		///identity until the form sets it.</summary>
		public Func<float,float> FuncScaleF=x => x;
		///<summary>Painted when there are no tiles.</summary>
		public string TextEmpty="";
		///<summary>CH-AUTO-3: the selection is a set of ticks (Attachments for the Claim): a click adds or removes the tile, as Ctrl+click does, and the
		///arrow keys move without changing it (Space ticks). False (Attach Images): a click selects the tile alone.</summary>
		public bool IsClickToggling;
		public event EventHandler? SelectionChanged;
		///<summary>Double-click or Enter on a tile.</summary>
		public event EventHandler? TilesActivated;

		public ThumbnailPicker() {
			SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw
				|ControlStyles.Selectable,true);
			AutoScroll=true;
			BackColor=UiTheme.Surface;
			TabStop=true;
		}

		public int SizePicture => FuncScale(SIZE_PICTURE_96);

		#region Contents
		///<summary>Shows the groups, none selected; the pictures shown before are disposed.</summary>
		public void SetGroups(List<Group> listGroups) {
			DisposeBitmaps();
			_listGroups=listGroups;
			_listTilesFlat=listGroups.SelectMany(x => x.ListTiles).ToList();
			_hashSetSelected.Clear();
			_tileAnchor=null;
			_tileFocus=_listTilesFlat.FirstOrDefault(x => x.IsPickable);
			AutoScrollPosition=Point.Empty;
			LayOut();
			SelectionChanged?.Invoke(this,EventArgs.Empty);
		}

		///<summary>The tile's picture arrived (on the UI thread); the picker owns it from here.</summary>
		public void SetBitmap(Tile tile,Bitmap? bitmap,string textNoPicture) {
			tile.Bitmap?.Dispose();
			tile.Bitmap=bitmap;
			tile.TextNoPicture=textNoPicture;
			Invalidate();
		}

		public IReadOnlyList<Tile> ListTiles => _listTilesFlat;

		///<summary>The selected tiles in the order shown.</summary>
		public List<Tile> GetSelected() {
			return _listTilesFlat.Where(x => _hashSetSelected.Contains(x)).ToList();
		}

		///<summary>The tile last clicked or moved to, if selected; else the first selected.</summary>
		public Tile? GetTileCurrent() {
			if(_tileFocus!=null && _hashSetSelected.Contains(_tileFocus)) {
				return _tileFocus;
			}
			return GetSelected().FirstOrDefault();
		}

		public void SetSelected(IEnumerable<Tile> tiles) {
			_hashSetSelected.Clear();
			foreach(Tile tile in tiles.Where(x => x.IsPickable)) {
				_hashSetSelected.Add(tile);
				_tileFocus=tile;
				_tileAnchor??=tile;
			}
			Invalidate();
			SelectionChanged?.Invoke(this,EventArgs.Empty);
		}
		#endregion Contents

		#region Layout
		///<summary>Headers full width, tiles in rows of as many as fit, PAD_AREA from the edges (lengths in pixels).</summary>
		public static Layout GetLayout(IReadOnlyList<int> listTileCounts,int widthClient,int widthTile,int heightTile,int gap,int heightHeader,int pad) {
			return GetLayout(listTileCounts,listTileCounts.Select(x => heightHeader).ToList(),widthClient,widthTile,heightTile,gap,pad);
		}

		///<summary>PRIMARY-EOB: as GetLayout, each folder's header with its own height (a header with a note is higher).</summary>
		public static Layout GetLayout(IReadOnlyList<int> listTileCounts,IReadOnlyList<int> listHeaderHeights,int widthClient,int widthTile,int heightTile,
			int gap,int pad)
		{
			Layout layout=new Layout();
			int widthUsable=Math.Max(widthTile,widthClient-2*pad);
			layout.Columns=Math.Max(1,(widthUsable+gap)/(widthTile+gap));
			int y=pad;
			for(int idxGroup=0;idxGroup<listTileCounts.Count;idxGroup++) {
				int count=listTileCounts[idxGroup];
				int heightHeader=listHeaderHeights[idxGroup];
				layout.ListHeaders.Add(new Rectangle(pad,y,widthUsable,heightHeader));
				y+=heightHeader+gap;
				for(int i=0;i<count;i++) {
					int column=i%layout.Columns;
					int row=i/layout.Columns;
					layout.ListTiles.Add(new Rectangle(pad+column*(widthTile+gap),y+row*(heightTile+gap),widthTile,heightTile));
				}
				int rows=(count+layout.Columns-1)/layout.Columns;
				y+=rows*(heightTile+gap);
			}
			layout.HeightTotal=y+pad-(listTileCounts.Count>0 ? gap : 0);
			return layout;
		}

		private int HeightLine {
			get {
				using Font font=MakeFont(false);
				return TextRenderer.MeasureText("Ag",font).Height;
			}
		}

		private Size SizeTile => new Size(SizePicture+2*FuncScale(PAD_TILE_96),SizePicture+2*FuncScale(PAD_TILE_96)+2*HeightLine+FuncScale(2));

		///<summary>PRIMARY-EOB: a folder's header: one line's room (HEIGHT_HEADER_96), and a text line more for each line of its note.</summary>
		private int GetHeightHeader(Group group,int heightLine) {
			return FuncScale(HEIGHT_HEADER_96)+group.ListNoteLines.Count*heightLine;
		}

		private void LayOut() {
			Size sizeTile=SizeTile;
			int widthClient=ClientSize.Width;
			int heightLine=HeightLine;
			_layout=GetLayout(_listGroups.Select(x => x.ListTiles.Count).ToList(),_listGroups.Select(x => GetHeightHeader(x,heightLine)).ToList(),widthClient,
				sizeTile.Width,sizeTile.Height,FuncScale(GAP_TILE_96),FuncScale(PAD_AREA_96));
			Size sizeScroll=new Size(0,_layout.HeightTotal);
			if(AutoScrollMinSize!=sizeScroll) {
				AutoScrollMinSize=sizeScroll;
			}
			//the scroll bar now: the setter only asks for a layout, which waits while a parent's layout is suspended (the window resized by its
			//layout manager), and the bar then stayed hidden over pictures taller than the picker
			AdjustFormScrollbars(AutoScroll);
			Invalidate();
		}

		protected override void OnSizeChanged(EventArgs e) {
			base.OnSizeChanged(e);
			LayOut();
		}

		private Font MakeFont(bool isBold) {
			Font fontToken=isBold ? UiTheme.FontGridBold : UiTheme.FontGrid;
			//the token's size in pixels at 96 dpi (points are 1/72 inch), scaled
			return new Font(fontToken.FontFamily,FuncScaleF(fontToken.SizeInPoints*96f/72f),fontToken.Style,GraphicsUnit.Pixel);
		}
		#endregion Layout

		#region Paint
		protected override void OnPaint(PaintEventArgs e) {
			Graphics g=e.Graphics;
			g.Clear(UiTheme.Surface);
			using Font font=MakeFont(false);
			using Font fontBold=MakeFont(true);
			if(_listTilesFlat.Count==0) {
				TextRenderer.DrawText(g,TextEmpty,font,new Rectangle(FuncScale(PAD_AREA_96),FuncScale(PAD_AREA_96),ClientSize.Width-2*FuncScale(PAD_AREA_96),
					ClientSize.Height),UiTheme.TextSecondary,TextFormatFlags.WordBreak|TextFormatFlags.Left|TextFormatFlags.Top);
				return;
			}
			Point offset=AutoScrollPosition;
			int idxTile=0;
			for(int i=0;i<_listGroups.Count;i++) {
				Rectangle rectangleHeader=_layout.ListHeaders[i];
				rectangleHeader.Offset(offset);
				using(SolidBrush solidBrush=new SolidBrush(UiTheme.SurfaceSubtle)) {
					g.FillRectangle(solidBrush,rectangleHeader);
				}
				Rectangle rectangleHeaderText=Rectangle.Inflate(rectangleHeader,-FuncScale(PAD_TILE_96),0);
				List<string> listNoteLines=_listGroups[i].ListNoteLines;
				if(listNoteLines.Count>0) {
					//PRIMARY-EOB: the title in the top line's room, the note's lines under it, the title's padding above and below the lines
					int heightLine=TextRenderer.MeasureText("Ag",font).Height;
					int heightRoom=FuncScale(HEIGHT_HEADER_96);
					rectangleHeaderText.Height=heightRoom-(heightRoom-heightLine)/2;
					for(int idxLine=0;idxLine<listNoteLines.Count;idxLine++) {
						Rectangle rectangleNote=new Rectangle(rectangleHeaderText.X,rectangleHeader.Y+heightRoom-(heightRoom-heightLine)/2+idxLine*heightLine,
							rectangleHeaderText.Width,heightLine);
						TextRenderer.DrawText(g,listNoteLines[idxLine],font,rectangleNote,UiTheme.Text,
							TextFormatFlags.Left|TextFormatFlags.Top|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
					}
					rectangleHeaderText.Y=rectangleHeader.Y+(heightRoom-heightLine)/2;
					rectangleHeaderText.Height=heightLine;
				}
				TextRenderer.DrawText(g,_listGroups[i].Title+"  ("+_listGroups[i].ListTiles.Count+")",fontBold,rectangleHeaderText,UiTheme.Text,
					TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
				foreach(Tile tile in _listGroups[i].ListTiles) {
					Rectangle rectangleTile=_layout.ListTiles[idxTile];
					idxTile++;
					rectangleTile.Offset(offset);
					if(!rectangleTile.IntersectsWith(e.ClipRectangle)) {
						continue;
					}
					DrawTile(g,tile,rectangleTile,font);
				}
			}
		}

		private void DrawTile(Graphics g,Tile tile,Rectangle rectangleTile,Font font) {
			bool isSelected=tile.IsPickable && _hashSetSelected.Contains(tile);
			int pad=FuncScale(PAD_TILE_96);
			if(isSelected) {
				using SolidBrush solidBrush=new SolidBrush(UiTheme.AccentSubtle);
				g.FillRectangle(solidBrush,rectangleTile);
				using Pen pen=new Pen(UiTheme.Accent,Math.Max(1,FuncScale(2)));
				pen.Alignment=PenAlignment.Inset;
				g.DrawRectangle(pen,rectangleTile.X,rectangleTile.Y,rectangleTile.Width-1,rectangleTile.Height-1);
			}
			Rectangle rectanglePicture=new Rectangle(rectangleTile.X+pad,rectangleTile.Y+pad,SizePicture,SizePicture);
			if(tile.Bitmap!=null) {
				g.InterpolationMode=InterpolationMode.HighQualityBicubic;
				g.DrawImage(tile.Bitmap,rectanglePicture);
			}
			else {
				using Pen pen=new Pen(UiTheme.Stroke);
				g.DrawRectangle(pen,rectanglePicture.X,rectanglePicture.Y,rectanglePicture.Width-1,rectanglePicture.Height-1);
				TextRenderer.DrawText(g,tile.TextNoPicture,font,rectanglePicture,UiTheme.TextSecondary,
					TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
			}
			if(isSelected && IsClickToggling) {
				DrawTick(g,rectanglePicture);
			}
			int heightLine=TextRenderer.MeasureText("Ag",font).Height;
			Rectangle rectangleLine1=new Rectangle(rectangleTile.X+FuncScale(2),rectanglePicture.Bottom+FuncScale(2),rectangleTile.Width-2*FuncScale(2),heightLine);
			Rectangle rectangleLine2=new Rectangle(rectangleLine1.X,rectangleLine1.Bottom,rectangleLine1.Width,heightLine);
			TextFormatFlags textFormatFlags=TextFormatFlags.HorizontalCenter|TextFormatFlags.Top|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix
				|TextFormatFlags.SingleLine;
			TextRenderer.DrawText(g,tile.Line1,font,rectangleLine1,UiTheme.Text,textFormatFlags);
			TextRenderer.DrawText(g,tile.Line2,font,rectangleLine2,UiTheme.Text,textFormatFlags);
			if(Focused && tile==_tileFocus && tile.IsPickable && ShowFocusCues) {
				ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(rectangleTile,-FuncScale(1),-FuncScale(1)));
			}
		}

		///<summary>PROC-ATTACH-UX: the tick of a ticked picture (ticks, IsClickToggling): a check mark in a disc of the accent colour in the picture's
		///top right corner, as well as the tile's frame.</summary>
		private void DrawTick(Graphics g,Rectangle rectanglePicture) {
			int sizeDisc=FuncScale(SIZE_TICK_96);
			int inset=FuncScale(PAD_TILE_96)/2;
			Rectangle rectangleDisc=new Rectangle(rectanglePicture.Right-sizeDisc-inset,rectanglePicture.Top+inset,sizeDisc,sizeDisc);
			SmoothingMode smoothingModeBefore=g.SmoothingMode;
			g.SmoothingMode=SmoothingMode.AntiAlias;
			using(SolidBrush solidBrush=new SolidBrush(UiTheme.Accent)) {
				g.FillEllipse(solidBrush,rectangleDisc);
			}
			using(Pen penRing=new Pen(UiTheme.TextOnAccent,Math.Max(1f,FuncScaleF(1f)))) {
				g.DrawEllipse(penRing,rectangleDisc);
			}
			using(Pen pen=new Pen(UiTheme.TextOnAccent,Math.Max(1.5f,FuncScaleF(2f)))) {
				pen.StartCap=LineCap.Round;
				pen.EndCap=LineCap.Round;
				pen.LineJoin=LineJoin.Round;
				float x=rectangleDisc.X;
				float y=rectangleDisc.Y;
				float s=sizeDisc;
				g.DrawLines(pen,new[] { new PointF(x+s*0.27f,y+s*0.52f),new PointF(x+s*0.44f,y+s*0.69f),new PointF(x+s*0.74f,y+s*0.34f) });
			}
			g.SmoothingMode=smoothingModeBefore;
		}

		protected override void OnGotFocus(EventArgs e) {
			base.OnGotFocus(e);
			Invalidate();
		}

		protected override void OnLostFocus(EventArgs e) {
			base.OnLostFocus(e);
			Invalidate();
		}
		#endregion Paint

		#region Mouse and keys
		///<summary>The tile at a point of the client area, or null.</summary>
		public Tile? GetTileAt(Point pointClient) {
			Point point=new Point(pointClient.X-AutoScrollPosition.X,pointClient.Y-AutoScrollPosition.Y);
			for(int i=0;i<_listTilesFlat.Count && i<_layout.ListTiles.Count;i++) {
				if(_layout.ListTiles[i].Contains(point)) {
					return _listTilesFlat[i];
				}
			}
			return null;
		}

		protected override void OnMouseDown(MouseEventArgs e) {
			base.OnMouseDown(e);
			Focus();
			if(e.Button!=MouseButtons.Left) {
				return;
			}
			Tile? tile=GetTileAt(e.Location);
			if(tile==null || !tile.IsPickable) {
				return;
			}
			Select(tile,ModifierKeys.HasFlag(Keys.Control) || IsClickToggling,ModifierKeys.HasFlag(Keys.Shift));
		}

		protected override void OnMouseDoubleClick(MouseEventArgs e) {
			base.OnMouseDoubleClick(e);
			if(e.Button==MouseButtons.Left && GetTileAt(e.Location) is Tile tile && tile.IsPickable) {
				TilesActivated?.Invoke(this,EventArgs.Empty);
			}
		}

		///<summary>As a click with Ctrl or Shift held, or neither. A tile that cannot be picked changes nothing, and a Shift run leaves such tiles out.
		///</summary>
		public void Select(Tile tile,bool isControl,bool isShift) {
			if(!tile.IsPickable) {
				return;
			}
			if(isShift && _tileAnchor!=null) {
				int idxAnchor=_listTilesFlat.IndexOf(_tileAnchor);
				int idxTile=_listTilesFlat.IndexOf(tile);
				if(!isControl) {
					_hashSetSelected.Clear();
				}
				for(int i=Math.Min(idxAnchor,idxTile);i<=Math.Max(idxAnchor,idxTile);i++) {
					if(_listTilesFlat[i].IsPickable) {
						_hashSetSelected.Add(_listTilesFlat[i]);
					}
				}
			}
			else if(isControl) {
				if(!_hashSetSelected.Remove(tile)) {
					_hashSetSelected.Add(tile);
				}
				_tileAnchor=tile;
			}
			else {
				_hashSetSelected.Clear();
				_hashSetSelected.Add(tile);
				_tileAnchor=tile;
			}
			_tileFocus=tile;
			ScrollToTile(tile);
			Invalidate();
			SelectionChanged?.Invoke(this,EventArgs.Empty);
		}

		private void ScrollToTile(Tile tile) {
			int idx=_listTilesFlat.IndexOf(tile);
			if(idx<0 || idx>=_layout.ListTiles.Count) {
				return;
			}
			Rectangle rectangle=_layout.ListTiles[idx];
			int yTop=-AutoScrollPosition.Y;
			if(rectangle.Top<yTop) {
				AutoScrollPosition=new Point(0,rectangle.Top-FuncScale(PAD_AREA_96));
			}
			else if(rectangle.Bottom>yTop+ClientSize.Height) {
				AutoScrollPosition=new Point(0,rectangle.Bottom-ClientSize.Height+FuncScale(PAD_AREA_96));
			}
		}

		protected override bool IsInputKey(Keys keyData) {
			Keys keyCode=keyData&Keys.KeyCode;
			if(keyCode==Keys.Left || keyCode==Keys.Right || keyCode==Keys.Up || keyCode==Keys.Down || keyCode==Keys.Home || keyCode==Keys.End) {
				return true;
			}
			return base.IsInputKey(keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e) {
			base.OnKeyDown(e);
			if(_listTilesFlat.Count==0) {
				return;
			}
			if(e.KeyCode==Keys.A && e.Control) {
				SetSelected(_listTilesFlat);//SetSelected leaves out the tiles that cannot be picked
				e.Handled=true;
				return;
			}
			if(e.KeyCode==Keys.Enter) {
				if(_hashSetSelected.Count>0) {
					TilesActivated?.Invoke(this,EventArgs.Empty);
				}
				e.Handled=true;
				return;
			}
			if(e.KeyCode==Keys.Space && _tileFocus!=null && _tileFocus.IsPickable) {
				Select(_tileFocus,isControl:true,isShift:false);
				e.Handled=true;
				return;
			}
			int idx=_tileFocus==null ? -1 : _listTilesFlat.IndexOf(_tileFocus);
			int idxNew=GetIndexAfterKey(idx,e.KeyCode);
			if(idxNew==idx || idxNew<0) {
				return;
			}
			if(IsClickToggling && !e.Shift) {
				_tileFocus=_listTilesFlat[idxNew];//CH-AUTO-3: moving does not change the ticks
				ScrollToTile(_tileFocus);
				Invalidate();
				e.Handled=true;
				return;
			}
			Select(_listTilesFlat[idxNew],isControl:IsClickToggling,isShift:e.Shift);
			e.Handled=true;
		}

		///<summary>The tile index an arrow, Home or End moves to: up and down by a row of the tile's own folder. PRIMARY-EOB: tiles that cannot be
		///picked are skipped (the index stays when there is no other).</summary>
		private int GetIndexAfterKey(int idx,Keys keyCode) {
			List<int> listPickable=Enumerable.Range(0,_listTilesFlat.Count).Where(i => _listTilesFlat[i].IsPickable).ToList();
			if(listPickable.Count==0) {
				return idx;
			}
			if(idx<0) {
				return listPickable[0];
			}
			switch(keyCode) {
				case Keys.Left: return listPickable.Where(i => i<idx).DefaultIfEmpty(idx).Max();
				case Keys.Right: return listPickable.Where(i => i>idx).DefaultIfEmpty(idx).Min();
				case Keys.Home: return listPickable[0];
				case Keys.End: return listPickable[listPickable.Count-1];
				case Keys.Up:
				case Keys.Down:
					//the tile in the same column of the row above or below, by position
					if(idx>=_layout.ListTiles.Count) {
						return idx;
					}
					Rectangle rectangle=_layout.ListTiles[idx];
					int x=rectangle.Left;
					IEnumerable<int> indices=listPickable.Where(i => i<_layout.ListTiles.Count);
					int? idxRow=keyCode==Keys.Up
						? indices.Where(i => _layout.ListTiles[i].Top<rectangle.Top).OrderByDescending(i => _layout.ListTiles[i].Top)
							.ThenBy(i => Math.Abs(_layout.ListTiles[i].Left-x)).Cast<int?>().FirstOrDefault()
						: indices.Where(i => _layout.ListTiles[i].Top>rectangle.Top).OrderBy(i => _layout.ListTiles[i].Top)
							.ThenBy(i => Math.Abs(_layout.ListTiles[i].Left-x)).Cast<int?>().FirstOrDefault();
					return idxRow??idx;
				default: return idx;
			}
		}
		#endregion Mouse and keys

		private void DisposeBitmaps() {
			foreach(Tile tile in _listTilesFlat) {
				tile.Bitmap?.Dispose();
				tile.Bitmap=null;
			}
		}

		protected override void Dispose(bool disposing) {
			if(disposing) {
				DisposeBitmaps();
			}
			base.Dispose(disposing);
		}
	}
}

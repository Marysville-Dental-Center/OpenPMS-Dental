// The views of a set of before and afters, small, beside the button that shares them all (docs/specs/share-images.md): who presses it has seen everything that goes out.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.ImageShares {
	///<summary>Each view as it is, half before and half after. A click, or the arrow keys, chooses the one that is shown large.</summary>
	public sealed class ControlViews:Control {
		private const int WIDTH_PICTURE=84;
		private const int HEIGHT_PICTURE=64;//with its border of 2 the picture is 4 to 3
		private readonly Func<int,int> _funcScale;
		private readonly List<Tile> _listTiles=new List<Tile>();
		private int _idxShown;

		private sealed class Tile {
			public BeforeAfterPicture Before=null!;
			public BeforeAfterPicture After=null!;
			public double AspectRatio;
			public string Text="";
			public bool IsToLookAt;
		}

		///<summary>A person chose this view.</summary>
		public event EventHandler<int>? ViewChosen;

		public ControlViews(Func<int,int> funcScale) {
			_funcScale=funcScale;
			SetStyle(ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
			TabStop=true;
			Cursor=Cursors.Hand;
			AccessibleRole=AccessibleRole.List;
		}

		///<summary>The pictures stay those of comparisonPictures: black where one is not there yet.</summary>
		public void SetViews(IReadOnlyList<Comparison> listComparisons,ComparisonPictures comparisonPictures,int idxShown) {
			_listTiles.Clear();
			for(int i=0;i<listComparisons.Count;i++) {
				Comparison comparison=listComparisons[i];
				_listTiles.Add(new Tile { AspectRatio=comparison.AspectRatio,IsToLookAt=comparison.IsToLookAt,Text=ShareTexts.GetViewName(comparison,i),
					Before=new BeforeAfterPicture { Image=comparisonPictures.Get(comparison.Before),Frame=comparison.Before.Frame },
					After=new BeforeAfterPicture { Image=comparisonPictures.Get(comparison.After),Frame=comparison.After.Frame } });
			}
			_idxShown=idxShown;
			AccessibleName=string.Join(", ",_listTiles.Select((x,i) => x.Text+(x.IsToLookAt ? " ("+ShareTexts.ToLookAt+")" : "")+(i==_idxShown ? " *" : "")));
			Invalidate();
		}

		///<summary>Before the pictures are disposed.</summary>
		public void Clear() {
			_listTiles.Clear();
			Invalidate();
		}

		private int HeightText => Font.Height+_funcScale(2);
		private int WidthTile => _funcScale(WIDTH_PICTURE)+_funcScale(UiGrid.ITEM_GAP);
		private int HeightTile => _funcScale(HEIGHT_PICTURE)+HeightText+_funcScale(UiGrid.ITEM_GAP);

		public int GetCountInRow(int width) {
			return Math.Max(1,(width+_funcScale(UiGrid.ITEM_GAP))/WidthTile);
		}

		///<summary>For all of them in one row.</summary>
		public int GetWidthNeeded(int count) {
			return count*WidthTile-_funcScale(UiGrid.ITEM_GAP);
		}

		public int GetHeightNeeded(int count,int width) {
			int perRow=GetCountInRow(width);
			return (count+perRow-1)/perRow*HeightTile;
		}

		private Rectangle GetPlace(int idx) {
			int perRow=GetCountInRow(Width);
			return new Rectangle(idx%perRow*WidthTile,idx/perRow*HeightTile,_funcScale(WIDTH_PICTURE),_funcScale(HEIGHT_PICTURE));
		}

		protected override void OnPaint(PaintEventArgs e) {
			e.Graphics.Clear(BackColor);
			for(int i=0;i<_listTiles.Count;i++) {
				Tile tile=_listTiles[i];
				Rectangle place=GetPlace(i);
				int border=Math.Max(1,_funcScale(2));
				BeforeAfterPainter.DrawSmall(e.Graphics,Rectangle.Inflate(place,-border,-border),tile.AspectRatio,tile.Before,tile.After);
				using(Pen pen=new Pen(i==_idxShown ? UiTheme.Accent : UiTheme.Stroke,border)) {
					e.Graphics.DrawRectangle(pen,place.X+border/2,place.Y+border/2,place.Width-border,place.Height-border);
				}
				if(i==_idxShown && Focused) {
					ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(place,-border-1,-border-1));
				}
				TextRenderer.DrawText(e.Graphics,tile.IsToLookAt ? ShareTexts.ToLookAt : tile.Text,Font,new Rectangle(place.X,place.Bottom+_funcScale(1),place.Width,HeightText),
					tile.IsToLookAt ? UiTheme.Text : UiTheme.TextSecondary,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.HorizontalCenter);
			}
		}

		protected override void OnMouseDown(MouseEventArgs e) {
			base.OnMouseDown(e);
			Focus();
			int idx=Enumerable.Range(0,_listTiles.Count).Where(x => GetPlace(x).Contains(e.Location)).DefaultIfEmpty(-1).First();
			if(idx>=0 && e.Button==MouseButtons.Left) {
				ViewChosen?.Invoke(this,idx);
			}
		}

		protected override bool IsInputKey(Keys keyData) {
			return keyData==Keys.Left || keyData==Keys.Right || base.IsInputKey(keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e) {
			base.OnKeyDown(e);
			int idx=_idxShown+(e.KeyCode==Keys.Right ? 1 : e.KeyCode==Keys.Left ? -1 : 0);
			if(idx!=_idxShown && idx>=0 && idx<_listTiles.Count) {
				ViewChosen?.Invoke(this,idx);
			}
		}

		protected override void OnGotFocus(EventArgs e) {
			base.OnGotFocus(e);
			Invalidate();
		}

		protected override void OnLostFocus(EventArgs e) {
			base.OnLostFocus(e);
			Invalidate();
		}
	}
}

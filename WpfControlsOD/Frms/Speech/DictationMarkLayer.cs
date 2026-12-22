// SCRIBE-3 (docs/specs/scribe-structured-entry.md, section 5): the marks over a text in the Dictation window: a tint and a line under the words to
// check, a tint over the words looked at now (a text box shows its selection only while it has the keyboard), and a line under the passage of a
// recording that is heard (SCRIBE-API). It lies over the text box, takes no
// mouse and changes nothing in the text, so typing, Undo and the spelling stay the text box's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CodeBase;

namespace OpenPmsDental {
	internal sealed class DictationMarkLayer:FrameworkElement {
		private const double _heightLine=2;
		private const double _opacityTint=0.16;
		private const double _opacityNow=0.25;
		///<summary>A marked place looked at now: the same colour, stronger.</summary>
		private const double _opacityMarkNow=0.38;
		private readonly TextBox _textBox;
		private IReadOnlyList<(int start,int length)> _listMarks=Array.Empty<(int,int)>();

		public DictationMarkLayer(TextBox textBox) {
			_textBox=textBox;
			IsHitTestVisible=false;
			ClipToBounds=true;
			_textBox.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((sender,e) => InvalidateVisual()));
			_textBox.SizeChanged+=(sender,e) => InvalidateVisual();
			_textBox.LayoutUpdated+=(sender,e) => {
				if(_isLayoutAwaited) {
					_isLayoutAwaited=false;
					InvalidateVisual();
				}
			};
		}

		///<summary>The text changed, and its lines are not laid out yet.</summary>
		private bool _isLayoutAwaited;

		///<summary>What is drawn now, for the tests.</summary>
		public IReadOnlyList<(int start,int length)> Marks {
			get {
				return _listMarks;
			}
		}

		///<summary>The words looked at now, length 0 for none.</summary>
		public (int start,int length) Now { get; private set; }

		///<summary>The passage heard now, length 0 for none.</summary>
		public (int start,int length) Heard { get; private set; }

		public void SetHeard(int start,int length) {
			Heard=(start,length);
			_isLayoutAwaited=true;//it may have moved with a text not laid out yet
			InvalidateVisual();
		}

		public void SetMarks(IReadOnlyList<(int start,int length)> listMarks) {
			_listMarks=listMarks;
			_isLayoutAwaited=true;
			InvalidateVisual();
		}

		public void SetNow(int start,int length) {
			Now=(start,length);
			InvalidateVisual();
		}

		protected override void OnRender(DrawingContext drawingContext) {
			if(!_listMarks.Contains(Now)) {
				drawingContext.PushOpacity(_opacityNow);
				foreach(Rect rect in GetRects(Now.start,Math.Min(Now.start+Now.length,_textBox.Text.Length))) {
					drawingContext.DrawRectangle(UiTheme.GetBrushWpf(EnumUiColor.Accent),null,rect);
				}
				drawingContext.Pop();
			}
			Brush brush=UiTheme.GetBrushWpf(EnumUiColor.Warning);
			foreach((int start,int length) in _listMarks) {
				foreach(Rect rect in GetRects(start,Math.Min(start+length,_textBox.Text.Length))) {
					drawingContext.PushOpacity((start,length)==Now ? _opacityMarkNow : _opacityTint);
					drawingContext.DrawRectangle(brush,null,rect);
					drawingContext.Pop();
					drawingContext.DrawRectangle(brush,null,new Rect(rect.Left,rect.Bottom-_heightLine,rect.Width,_heightLine));
				}
			}
			foreach(Rect rect in GetRects(Heard.start,Math.Min(Heard.start+Heard.length,_textBox.Text.Length))) {
				drawingContext.DrawRectangle(UiTheme.GetBrushWpf(EnumUiColor.Accent),null,new Rect(rect.Left,rect.Bottom-_heightLine,rect.Width,_heightLine));
			}
		}

		///<summary>A place on each line the words are on, as far as it can be seen.</summary>
		private IEnumerable<Rect> GetRects(int start,int end) {
			if(end<=start || !_textBox.IsMeasureValid || _textBox.LineCount<=0) {
				yield break;
			}
			int lineFirst=_textBox.GetLineIndexFromCharacterIndex(start);
			int lineLast=_textBox.GetLineIndexFromCharacterIndex(end-1);
			for(int line=Math.Max(0,lineFirst);line<=lineLast;line++) {
				int startLine=_textBox.GetCharacterIndexFromLineIndex(line);
				int from=Math.Max(start,startLine);
				int to=Math.Min(end,startLine+_textBox.GetLineLength(line));
				while(to>from && char.IsWhiteSpace(_textBox.Text[to-1])) {
					to--;
				}
				if(to<=from) {
					continue;
				}
				Rect rectFrom=_textBox.GetRectFromCharacterIndex(from);
				Rect rectTo=_textBox.GetRectFromCharacterIndex(to-1,trailingEdge:true);
				if(rectFrom.IsEmpty || rectTo.IsEmpty || rectTo.Right<=rectFrom.Left) {
					continue;
				}
				Point point=_textBox.TranslatePoint(new Point(rectFrom.Left,rectFrom.Top),this);
				Rect rect=new Rect(point,new Size(rectTo.Right-rectFrom.Left,rectFrom.Height));
				if(rect.Top>=0 && rect.Bottom<=ActualHeight) {//a line half scrolled away has its text cut by the box; the mark would stick out
					yield return rect;
				}
			}
		}
	}
}

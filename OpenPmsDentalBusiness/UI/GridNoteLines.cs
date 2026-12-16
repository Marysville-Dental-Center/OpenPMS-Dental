// FB-4a (docs/specs/fb4-revisions.md, section 2.1): a note's lines as the box that types it lays them out, so the list draws the note exactly as
// the box will show it: the same line breaks, the same places, the same height. The Chart's Progress Notes give them for group notes
// (GridOld.NoteLinesGetter); a note without them is drawn as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;

namespace OpenPmsDental.UI {
	///<summary>A note laid out by its typing box: each line's text and its place inside the note area, and the area's height.</summary>
	public class GridNoteLines {
		///<summary>The font the box types in; owned by the caller, never disposed here.</summary>
		public Font Font;
		///<summary>The note area's height: the box's height for this text.</summary>
		public int Height;
		public List<GridNoteLine> ListLines=new List<GridNoteLine>();

		public GridNoteLines(Font font,int height) {
			Font=font;
			Height=height;
		}
	}

	///<summary>One line of a note: its text without the line break, and where the box draws its first character.</summary>
	public class GridNoteLine {
		public string Text;
		public Point Location;

		public GridNoteLine(string text,Point location) {
			Text=text;
			Location=location;
		}
	}
}

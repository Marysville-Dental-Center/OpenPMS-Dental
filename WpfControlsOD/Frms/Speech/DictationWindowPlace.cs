// SCRIBE-1c (docs/specs/scribe-1-dictation.md, section 2): where the Dictation window opens: beside the window dictation was started from where the
// screen has room, below or above it next, else over a corner of it that leaves its note box free. Rules only, in screen pixels; no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Linq;

namespace OpenPmsDental {
	public static class DictationWindowPlace {
		///<summary>The window's place: size at the note box's scale; rectangleOwner the window dictation was started from, rectangleNote its note box
		///(empty for none), rectangleArea the screen's working area. Always inside the working area when it fits there.</summary>
		public static Rectangle Get(Size size,Rectangle rectangleOwner,Rectangle rectangleNote,Rectangle rectangleArea,int gap) {
			//Level with the note, so the eye does not travel; and never above or below the screen.
			int yBeside=Clamp(rectangleNote.IsEmpty ? rectangleOwner.Top : rectangleNote.Top,rectangleArea.Top,rectangleArea.Bottom-size.Height);
			int xAlong=Clamp(rectangleNote.IsEmpty ? rectangleOwner.Left : rectangleNote.Left,rectangleArea.Left,rectangleArea.Right-size.Width);
			Rectangle[] arrayOutside={
				new Rectangle(rectangleOwner.Right+gap,yBeside,size.Width,size.Height),
				new Rectangle(rectangleOwner.Left-gap-size.Width,yBeside,size.Width,size.Height),
				new Rectangle(xAlong,rectangleOwner.Bottom+gap,size.Width,size.Height),
				new Rectangle(xAlong,rectangleOwner.Top-gap-size.Height,size.Width,size.Height),
			};
			foreach(Rectangle rectangle in arrayOutside) {
				if(rectangleArea.Contains(rectangle)) {
					return rectangle;
				}
			}
			//Over the window: below its note first, where the signature and the lists are, then above and beside it; the least of the note covered at last.
			Rectangle rectangleInside=Rectangle.Intersect(rectangleOwner,rectangleArea);
			if(rectangleInside.IsEmpty) {
				rectangleInside=rectangleArea;
			}
			int left=rectangleInside.Left+gap;
			int right=rectangleInside.Right-gap-size.Width;
			int top=rectangleInside.Top+gap;
			int bottom=rectangleInside.Bottom-gap-size.Height;
			Point[] arrayPoints={ new Point(right,rectangleNote.IsEmpty ? bottom : rectangleNote.Bottom+gap),new Point(right,bottom),new Point(left,bottom),new Point(right,rectangleNote.Top-gap-size.Height),
				new Point(right,top),new Point(left,top) };
			return arrayPoints.Select(x => new Rectangle(Clamp(x.X,rectangleArea.Left,rectangleArea.Right-size.Width),
				Clamp(x.Y,rectangleArea.Top,rectangleArea.Bottom-size.Height),size.Width,size.Height))
				.OrderBy(x => GetArea(Rectangle.Intersect(x,rectangleNote))).First();//OrderBy keeps the order of those that cover as much
		}

		private static long GetArea(Rectangle rectangle) {
			return (long)rectangle.Width*rectangle.Height;
		}

		private static int Clamp(int value,int min,int max) {
			return Math.Max(min,Math.Min(value,max));//a screen smaller than the window: its top left corner shows
		}
	}
}

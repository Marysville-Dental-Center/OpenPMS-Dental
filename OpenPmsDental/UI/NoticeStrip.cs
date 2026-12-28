// A strip on the warning colour above a grid or a text box, as wide as it, that says something about what is shown there: what cannot be read in an ERA, a report that holds payments.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI {
	public static class NoticeStrip {
		///<summary>Before the window opens. The control below moves down and is shortened by the strip. Without a text nothing changes, and null comes back.</summary>
		public static System.Windows.Forms.Label? Show(LayoutManagerForms layoutManager,Control controlBelow,string name,string text) {
			if(text=="" || controlBelow.Parent==null) {
				return null;
			}
			int gap=layoutManager.Scale(4);
			Rectangle rectangle=controlBelow.Bounds;
			Font font=new Font(UiTheme.FontBody.FontFamily,layoutManager.ScaleFontODZoom(UiTheme.FontBody.SizeInPoints));//the window's own font does not follow the zoom
			System.Windows.Forms.Label label=new System.Windows.Forms.Label { Name=name,ForeColor=UiTheme.Text,BackColor=UiTheme.WarningSubtle,Font=font,
				TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,Padding=new Padding(gap,0,gap,0),Text=text,Anchor=layoutManager.GetAnchor(controlBelow) & ~AnchorStyles.Bottom };
			label.Disposed+=(sender,e) => font.Dispose();
			int height=TextRenderer.MeasureText(text,label.Font,new Size(rectangle.Width-4*gap,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+2*gap;
			layoutManager.Move(controlBelow,new Rectangle(rectangle.X,rectangle.Y+height+gap,rectangle.Width,rectangle.Height-height-gap));
			label.Bounds=new Rectangle(rectangle.X,rectangle.Y,rectangle.Width,height);
			layoutManager.Add(label,controlBelow.Parent);
			label.BringToFront();
			return label;
		}
	}
}

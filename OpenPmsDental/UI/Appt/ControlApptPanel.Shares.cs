// The appointment's bubble: the line of the before and afters that are ready and not shared yet (docs/specs/share-images.md, section 4).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Data;
using System.Drawing;
using System.Globalization;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	public partial class ControlApptPanel {
		///<summary>By patient; null while nothing is known of it, as on a server without the feature.</summary>
		public Func<long,int>? FuncGetCountReadyComparisons { get; set; }

		///<summary>"Before and after: 3 ready", or "" for none.</summary>
		public static string GetReadyText(int count) {
			return count<1 ? "" : Lan.g("ControlApptPanel","Before and after")+": "+count.ToString(CultureInfo.CurrentCulture)+" "+Lan.g("ControlApptPanel","ready");
		}

		///<summary>Returns the new y.</summary>
		private float DrawBubbleReadyComparisons(Graphics g,Font font,DataRow dataRow,float x,float y,int widthBubble) {
			string text=GetReadyText(FuncGetCountReadyComparisons?.Invoke(PIn.Long(dataRow["PatNum"].ToString(),false))??0);
			if(text=="") {
				return y;
			}
			float height=g.MeasureString(text,font,widthBubble-(int)x).Height;
			using SolidBrush brushText=new SolidBrush(UiTheme.Success);
			g.DrawString(text,font,brushText,new RectangleF(x,y,widthBubble-(int)x,height));
			return y+height;
		}
	}
}

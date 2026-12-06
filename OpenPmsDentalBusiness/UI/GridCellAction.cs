// Click to call (CRM-3c, docs/specs/click-to-call.md, sections 3 and 7.2): a button drawn at a grid cell's right end (the call button of a
// details grid's phone cell), given by GridOD.FuncGetCellAction and clicked through GridOD.CellActionClick. The rest of the cell is unchanged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using CodeBase;

namespace OpenPmsDental.UI {
	///<summary>The button of one cell: the icon, whether it can be clicked and its tool tip.</summary>
	public sealed class GridCellAction {
		///<summary>The icon's manifest row (icons/manifest.json): the enum and the member. The call button: EnumIcons Call.</summary>
		public string IconEnum { get; set; }="EnumIcons";
		public string IconName { get; set; }="Call";
		public bool IsEnabled { get; set; }=true;
		public string ToolTipText { get; set; }="";
		///<summary>What the cell's button acts on, for the caller.</summary>
		public object? Tag { get; set; }
	}

	///<summary>How the call button looks wherever it is drawn (a field, a grid cell): the icon in TextSecondary, Accent under the mouse,
	///TextDisabled when disabled; the combo box drop button's fills under the mouse (RowHover) and pressed (AccentSubtle). Theme tokens only.</summary>
	public static class ClickToCallLook {
		public static void DrawButton(Graphics g,Rectangle rectangle,string iconEnum,string iconName,bool isEnabled,bool isHover,bool isPressed) {
			if(rectangle.Width<=0 || rectangle.Height<=0) {
				return;
			}
			if(isEnabled && isPressed) {
				g.FillRectangle(UiTheme.GetBrush(EnumUiColor.AccentSubtle),rectangle);//shared, never disposed
			}
			else if(isEnabled && isHover) {
				g.FillRectangle(UiTheme.GetBrush(EnumUiColor.RowHover),rectangle);
			}
			Rectangle rectangleIcon=UiTheme.GetIconRectangle(Rectangle.Inflate(rectangle,-2,-2));
			IconDesign[] arrayDesigns=UiIcons.GetDesigns(iconEnum,iconName);
			if(arrayDesigns.Length==0 || rectangleIcon.Width<=0) {
				return;
			}
			IconDesign iconDesign=UiIcons.GetDesign(arrayDesigns,rectangleIcon.Width);
			Color color=!isEnabled ? UiTheme.TextDisabled : isHover || isPressed ? UiTheme.Accent : UiTheme.TextSecondary;
			UiIcons.Draw(g,iconDesign,rectangleIcon,color);
		}

		///<summary>The call icon for a menu item: a new bitmap of 16 px at scale (the caller's DPI over 96); the caller owns it.</summary>
		public static Bitmap GetMenuImage(float scale,bool isEnabled) {
			int size=Math.Max(16,(int)Math.Round(16*scale));
			IconDesign iconDesign=UiIcons.GetDesign(UiIcons.GetDesigns("EnumIcons","Call"),size);
			return UiIcons.GetBitmap(iconDesign,size,isEnabled ? UiTheme.Text : UiTheme.TextDisabled);
		}
	}
}

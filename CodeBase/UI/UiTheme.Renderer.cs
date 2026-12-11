// The token renderer of the stock menus and tool strips (docs/specs/ui-refresh-plan.md, section 3.6, Menus; package UI-6, docs/port-notes/UI-6.md):
// one ToolStripRenderer with a colour table from the tokens restyles every stock ContextMenuStrip, MenuStrip, ToolStrip and StatusStrip of a UI
// thread at once, and the program's own MenuOD. UiTheme.InitWinForms sets it as ToolStripManager.Renderer, which Windows Forms keeps per thread
// (a [ThreadStatic] field of ToolStripManager in .NET 10's source; UI-6's tests check it), so every exe's Main and every other UI thread call it.
// Menu bar on Surface; drop-downs SurfaceRaised with a 1 px Stroke border; item hover SubtleHover with 2 px corners; separators Gridline; the
// check mark and the sub-menu arrow are Fluent glyphs; tool strips SurfaceSubtle with buttons that show only on hover, pressed or checked.
// Windows Forms, System.Drawing and the icon renderer (UiIcons) only, C# 7.3: RdlDesign compiles this file in as a linked file (section 3.6).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CodeBase {
	///<summary>The renderer of the stock menus and tool strips in the new look (section 3.6). Set per UI thread by UiTheme.InitWinForms. It draws with
	///UiTheme's per-thread brushes, so one instance must stay on the thread that made it (InitWinForms makes one per thread).</summary>
	public class UiToolStripRenderer:ToolStripProfessionalRenderer {
		public UiToolStripRenderer():base(new UiToolStripColorTable()) {
			RoundedEdges=false;
		}

		#region Strips
		protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
			EnumUiColor uiColor=EnumUiColor.SurfaceSubtle;
			if(e.ToolStrip is ToolStripDropDown) {
				uiColor=EnumUiColor.SurfaceRaised;
			}
			else if(e.ToolStrip is MenuStrip) {
				uiColor=EnumUiColor.Surface;
			}
			e.Graphics.FillRectangle(UiTheme.GetBrush(uiColor),e.AffectedBounds);
		}

		protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
			int widthLine=UiTheme.GetLineWidth(GetScale(e.ToolStrip));
			Rectangle rectangle=new Rectangle(Point.Empty,e.ToolStrip.Size);
			if(e.ToolStrip is ToolStripDropDown) {
				//The drop-down's 1 px Stroke border, inside its bounds.
				SolidBrush solidBrushBorder=UiTheme.GetBrush(EnumUiColor.Stroke);
				e.Graphics.FillRectangle(solidBrushBorder,0,0,rectangle.Width,widthLine);
				e.Graphics.FillRectangle(solidBrushBorder,0,rectangle.Height-widthLine,rectangle.Width,widthLine);
				e.Graphics.FillRectangle(solidBrushBorder,0,0,widthLine,rectangle.Height);
				e.Graphics.FillRectangle(solidBrushBorder,rectangle.Width-widthLine,0,widthLine,rectangle.Height);
				return;
			}
			if(e.ToolStrip is MenuStrip) {
				return;//The menu bar has no border.
			}
			if(e.ToolStrip is StatusStrip) {
				e.Graphics.FillRectangle(UiTheme.GetBrush(EnumUiColor.Gridline),0,0,rectangle.Width,widthLine);
				return;
			}
			//A tool strip: the 1 px Gridline line at the bottom, as the program's toolbar.
			e.Graphics.FillRectangle(UiTheme.GetBrush(EnumUiColor.Gridline),0,rectangle.Height-widthLine,rectangle.Width,widthLine);
		}

		protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) {
			//No gradient column: the drop-down's SurfaceRaised background shows through.
		}
		#endregion Strips

		#region Items
		protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
			ToolStripItem toolStripItem=e.Item;
			if(!toolStripItem.Enabled || (!toolStripItem.Selected && !toolStripItem.Pressed)) {
				return;
			}
			float scale=GetScale(e.ToolStrip);
			Rectangle rectangle;
			EnumUiColor uiColor=EnumUiColor.SubtleHover;
			if(toolStripItem.IsOnDropDown) {
				//Inside the drop-down, a little in from its sides.
				int inset=UiTheme.ScaleI(1,scale);
				rectangle=new Rectangle(inset,0,toolStripItem.Width-2*inset,toolStripItem.Height);
			}
			else {
				rectangle=new Rectangle(0,0,toolStripItem.Width,toolStripItem.Height);
				if(toolStripItem.Pressed) {
					uiColor=EnumUiColor.SubtlePressed;//its drop-down is open
				}
			}
			FillRounded(e.Graphics,uiColor,rectangle,UiTheme.GetCornerRadius(UiTheme.CORNER_MENU_ITEM,scale));
		}

		protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) {
			ToolStripButton toolStripButton=e.Item as ToolStripButton;
			bool isChecked=toolStripButton!=null && toolStripButton.Checked;
			DrawButtonShape(e.Graphics,e.ToolStrip,e.Item,isChecked,e.Item.Pressed);
		}

		protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e) {
			DrawButtonShape(e.Graphics,e.ToolStrip,e.Item,false,e.Item.Pressed);
		}

		protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e) {
			ToolStripSplitButton toolStripSplitButton=e.Item as ToolStripSplitButton;
			if(toolStripSplitButton==null) {
				base.OnRenderSplitButtonBackground(e);
				return;
			}
			DrawButtonShape(e.Graphics,e.ToolStrip,e.Item,false,toolStripSplitButton.ButtonPressed || toolStripSplitButton.DropDownButtonPressed);
			Color colorArrow=UiTheme.GetColor(toolStripSplitButton.Enabled ? EnumUiColor.Text : EnumUiColor.TextDisabled);
			DrawArrow(new ToolStripArrowRenderEventArgs(e.Graphics,toolStripSplitButton,toolStripSplitButton.DropDownButtonBounds,colorArrow,ArrowDirection.Down));
		}

		///<summary>A tool strip's own overflow button (UI-OVF, docs/port-notes/UI-OVF.md): the tool button's shape (SubtleHover on hover,
		///SubtlePressed while its drop-down is open) and the » glyph, as the program's toolbar draws its overflow button, instead of the professional
		///renderer's gradient and arrow.</summary>
		protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e) {
			ToolStripItem toolStripItem=e.Item;
			float scale=GetScale(e.ToolStrip);
			DrawButtonShape(e.Graphics,e.ToolStrip,toolStripItem,false,toolStripItem.Pressed);
			Rectangle rectangle=new Rectangle(0,0,toolStripItem.Width,toolStripItem.Height);
			DrawOverflowGlyph(e.Graphics,rectangle,UiTheme.GetColor(toolStripItem.Enabled ? EnumUiColor.Text : EnumUiColor.TextDisabled),scale);
		}

		protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
			if(e.TextDirection!=ToolStripTextDirection.Horizontal) {
				base.OnRenderItemText(e);
				return;
			}
			Color color=e.TextColor;
			if(!e.Item.Enabled) {
				color=UiTheme.GetColor(EnumUiColor.TextDisabled);
			}
			else if(IsDefaultTextColor(color)) {
				color=UiTheme.GetColor(EnumUiColor.Text);
			}
			TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,e.TextRectangle,color,e.TextFormat);
			//FB-3f: a drop-down item with a submenu ends in ">" (docs/specs/fb3-revisions.md, section 7). Drawn with the item's text, not its shortcut.
			if(IsSubmenuItem(e.Item) && e.Text==e.Item.Text) {
				DrawSubmenuMark(e.Graphics,e.Item,e.TextFont,color,GetScale(e.Item.Owner),e.TextRectangle);
			}
		}

		///<summary>FB-3f: a menu item in a drop-down that opens a submenu.</summary>
		public static bool IsSubmenuItem(ToolStripItem toolStripItem) {
			ToolStripMenuItem toolStripMenuItem=toolStripItem as ToolStripMenuItem;
			return toolStripMenuItem!=null && toolStripMenuItem.IsOnDropDown && toolStripMenuItem.HasDropDownItems;
		}

		///<summary>The width at 96 dpi of the box at an item's right edge that holds its submenu mark (inside MenuOD's WIDTH_DROPDOWN_RIGHT_ARROW).</summary>
		public const int WIDTH_SUBMENU_MARK=20;
		///<summary>The gap at 96 dpi between the mark's box and the item's right edge.</summary>
		public const int INSET_SUBMENU_MARK=4;

		///<summary>FB-3f: the box of an item's submenu mark, at its right edge (left edge when the item is right to left), in the item's coordinates.</summary>
		public static Rectangle GetSubmenuMarkBounds(ToolStripItem toolStripItem,float scale) {
			int width=UiTheme.ScaleI(WIDTH_SUBMENU_MARK,scale);
			int inset=UiTheme.ScaleI(INSET_SUBMENU_MARK,scale);
			int x=toolStripItem.Width-inset-width;
			if(toolStripItem.RightToLeft==RightToLeft.Yes) {
				x=inset;
			}
			return new Rectangle(x,0,width,toolStripItem.Height);
		}

		///<summary>FB-3f: ">" ("<" right to left) in the item's font and text colour, in the box at its edge. The program draws it rather than Windows
		///Forms' arrow, whose rectangle comes from the drop-down's own layout and can fall outside an item whose width the program set.</summary>
		private static void DrawSubmenuMark(Graphics g,ToolStripItem toolStripItem,Font font,Color color,float scale,Rectangle rectangleText) {
			Rectangle rectangle=GetSubmenuMarkBounds(toolStripItem,scale);
			//On the item text's own line: the text is drawn in its text rectangle, which need not be centred in the item.
			if(rectangleText.Height>0) {
				rectangle.Y=rectangleText.Y;
				rectangle.Height=rectangleText.Height;
			}
			string mark=toolStripItem.RightToLeft==RightToLeft.Yes ? "<" : ">";
			TextRenderer.DrawText(g,mark,font,rectangle,color,
				TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
		}

		protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
			float scale=GetScale(e.ToolStrip);
			Rectangle rectangleImage=e.ImageRectangle;
			if(e.Item.Image!=null) {
				//An item with its own picture shows Checked as a toggled button around the picture.
				Rectangle rectangleBox=Rectangle.Inflate(rectangleImage,UiTheme.ScaleI(2,scale),UiTheme.ScaleI(2,scale));
				int radiusBox=UiTheme.GetCornerRadius(UiTheme.CORNER_MENU_ITEM,scale);
				FillRounded(e.Graphics,EnumUiColor.AccentSubtle,rectangleBox,radiusBox);
				OutlineRounded(e.Graphics,EnumUiColor.Accent,rectangleBox,radiusBox,UiTheme.GetLineWidth(scale));
				return;
			}
			int size=UiTheme.ScaleI(UiTheme.MENU_ICON_COLUMN,scale);
			Rectangle rectangleGlyph=new Rectangle(rectangleImage.X+(rectangleImage.Width-size)/2,rectangleImage.Y+(rectangleImage.Height-size)/2,size,size);
			UiIcons.Draw(e.Graphics,UiGlyph.Checkmark,rectangleGlyph,UiTheme.GetColor(e.Item.Enabled ? EnumUiColor.Text : EnumUiColor.TextDisabled));
		}

		///<summary>UI-PLAIN-2 fix round: the minimize, restore and close buttons Windows Forms merges into an MDI window's menu bar while a child is
		///maximized (the report designer's tabbed reports) as the title bar's Fluent glyphs in the Text token, instead of the classic caption
		///button pictures Windows Forms makes for them (ControlPaint.DrawCaptionButton). Every other picture as before.</summary>
		protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e) {
			UiGlyph? uiGlyph=GetMdiControlGlyph(e.Item);
			if(uiGlyph==null) {
				base.OnRenderItemImage(e);
				return;
			}
			float scale=GetScale(e.ToolStrip);
			int size=UiTheme.ScaleI(UiTheme.MENU_ICON_COLUMN,scale);
			Rectangle rectangleItem=new Rectangle(Point.Empty,e.Item.Size);
			Rectangle rectangleGlyph=new Rectangle(rectangleItem.X+(rectangleItem.Width-size)/2,rectangleItem.Y+(rectangleItem.Height-size)/2,size,size);
			UiIcons.Draw(e.Graphics,uiGlyph.Value,rectangleGlyph,UiTheme.GetColor(e.Item.Enabled ? EnumUiColor.Text : EnumUiColor.TextDisabled));
		}

		///<summary>UI-PLAIN-2 fix round: a status strip label's border (BorderSides; the report designer's selection and position panels) as a flat 1
		///px Stroke line on those sides, not Windows' 3D border (BorderStyle). The label's text as before.</summary>
		protected override void OnRenderToolStripStatusLabelBackground(ToolStripItemRenderEventArgs e) {
			ToolStripStatusLabel toolStripStatusLabel=e.Item as ToolStripStatusLabel;
			if(toolStripStatusLabel==null || toolStripStatusLabel.BorderSides==ToolStripStatusLabelBorderSides.None) {
				base.OnRenderToolStripStatusLabelBackground(e);
				return;
			}
			int widthLine=UiTheme.GetLineWidth(GetScale(e.ToolStrip));
			SolidBrush solidBrushLine=UiTheme.GetBrush(EnumUiColor.Stroke);
			Size size=toolStripStatusLabel.Size;
			ToolStripStatusLabelBorderSides sides=toolStripStatusLabel.BorderSides;
			if((sides & ToolStripStatusLabelBorderSides.Left)!=0) {
				e.Graphics.FillRectangle(solidBrushLine,0,0,widthLine,size.Height);
			}
			if((sides & ToolStripStatusLabelBorderSides.Right)!=0) {
				e.Graphics.FillRectangle(solidBrushLine,size.Width-widthLine,0,widthLine,size.Height);
			}
			if((sides & ToolStripStatusLabelBorderSides.Top)!=0) {
				e.Graphics.FillRectangle(solidBrushLine,0,0,size.Width,widthLine);
			}
			if((sides & ToolStripStatusLabelBorderSides.Bottom)!=0) {
				e.Graphics.FillRectangle(solidBrushLine,0,size.Height-widthLine,size.Width,widthLine);
			}
		}

		protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
			if(IsSubmenuItem(e.Item) && (e.Direction==ArrowDirection.Right || e.Direction==ArrowDirection.Left)) {
				return;//FB-3f: the item's ">" is drawn with its text (OnRenderItemText)
			}
			UiGlyph uiGlyph=UiGlyph.ChevronDown;
			switch(e.Direction) {
				case ArrowDirection.Right:
					uiGlyph=UiGlyph.ChevronRight;
					break;
				case ArrowDirection.Left:
					uiGlyph=UiGlyph.ChevronLeft;
					break;
				case ArrowDirection.Up:
					uiGlyph=UiGlyph.ChevronUp;
					break;
			}
			float scale=GetScale(e.Item?.Owner);
			int size=UiTheme.ScaleI(UiTheme.SIZE_CHEVRON,scale);
			Rectangle rectangleArrow=e.ArrowRectangle;
			Rectangle rectangleGlyph=new Rectangle(rectangleArrow.X+(rectangleArrow.Width-size)/2,rectangleArrow.Y+(rectangleArrow.Height-size)/2,size,size);
			bool isEnabled=e.Item==null || e.Item.Enabled;
			UiIcons.Draw(e.Graphics,uiGlyph,rectangleGlyph,UiTheme.GetColor(isEnabled ? EnumUiColor.Text : EnumUiColor.TextDisabled));
		}

		protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
			float scale=GetScale(e.ToolStrip);
			int widthLine=UiTheme.GetLineWidth(scale);
			Size size=e.Item.Size;
			if(e.Vertical) {
				//A tool strip's separator: 1 px Stroke, 4 px in from the top and the bottom.
				int inset=UiTheme.ScaleI(UiTheme.INSET_TOOLBAR_SEPARATOR,scale);
				e.Graphics.FillRectangle(UiTheme.GetBrush(EnumUiColor.Stroke),(size.Width-widthLine)/2,inset,widthLine,Math.Max(0,size.Height-2*inset));
				return;
			}
			//A menu's separator: 1 px Gridline across the drop-down, a little in from its sides.
			int insetSide=UiTheme.ScaleI(UiTheme.SPACE_4,scale);
			e.Graphics.FillRectangle(UiTheme.GetBrush(EnumUiColor.Gridline),insetSide,(size.Height-widthLine)/2,Math.Max(0,size.Width-2*insetSide),widthLine);
		}
		#endregion Items

		#region Helpers
		///<summary>The glyph of a caption button Windows Forms merges into an MDI window's menu bar (MdiControlStrip's ControlBoxMenuItem, by the
		///system command it sends: SC_MINIMIZE, SC_RESTORE, SC_CLOSE), as the title bar draws it. Null for any other item.</summary>
		public static UiGlyph? GetMdiControlGlyph(ToolStripItem toolStripItem) {
			if(toolStripItem==null || toolStripItem.GetType().FullName!="System.Windows.Forms.MdiControlStrip+ControlBoxMenuItem") {
				return null;
			}
			switch(GetNativeMenuCommandId(toolStripItem)) {
				case 0xF020://SC_MINIMIZE
					return UiGlyph.Subtract;
				case 0xF120://SC_RESTORE
					return UiGlyph.SquareMultiple;
				case 0xF030://SC_MAXIMIZE
					return UiGlyph.Maximize;
				case 0xF060://SC_CLOSE
					return UiGlyph.Dismiss;
				default:
					return null;
			}
		}

		///<summary>The system command a menu item made from a native menu sends (ToolStripMenuItem's private native command id), -1 if unknown.</summary>
		private static int GetNativeMenuCommandId(ToolStripItem toolStripItem) {
			foreach(System.Reflection.FieldInfo fieldInfo in typeof(ToolStripMenuItem).GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)) {
				if(fieldInfo.FieldType==typeof(int) && fieldInfo.Name.IndexOf("nativeMenuCommandID",StringComparison.OrdinalIgnoreCase)>=0) {
					return (int)fieldInfo.GetValue(toolStripItem);
				}
			}
			return -1;
		}

		///<summary>The width of a toolbar's overflow button at 96 DPI (UI-OVF): the 22 px icon slot of a tool button plus a little room.</summary>
		public const int WIDTH_OVERFLOW_BUTTON96=24;
		///<summary>How far the second chevron of the » glyph sits to the right of the first, at 96 DPI.</summary>
		private const int OFFSET_OVERFLOW_CHEVRON96=4;

		///<summary>The overflow button's glyph (UI-OVF): », two 12 px Fluent chevrons right (UI-7a's ChevronRight), the second 4 px to the right of
		///the first, centred in the rectangle, in the colour. The program's toolbar (ToolBarOD), the tool strips (this renderer) and the WPF toolbar
		///(its two chevron paths) draw the same.</summary>
		public static void DrawOverflowGlyph(Graphics g,Rectangle rectangle,Color color,float scale) {
			int size=UiTheme.ScaleI(UiTheme.SIZE_CHEVRON,scale);
			int offset=UiTheme.ScaleI(OFFSET_OVERFLOW_CHEVRON96,scale);
			int x=rectangle.X+(rectangle.Width-size-offset)/2;
			int y=rectangle.Y+(rectangle.Height-size)/2;
			UiIcons.Draw(g,UiGlyph.ChevronRight,new Rectangle(x,y,size,size),color);
			UiIcons.Draw(g,UiGlyph.ChevronRight,new Rectangle(x+offset,y,size,size),color);
		}

		///<summary>The strip's scale against 96 DPI (its monitor's DPI).</summary>
		private static float GetScale(ToolStrip toolStrip) {
			if(toolStrip==null) {
				return 1f;
			}
			return toolStrip.DeviceDpi/96f;
		}

		///<summary>True for the colours a stock item draws its text in when the program set none (HighlightText for a selected item, which the
		///professional look puts on a dark selection): then the item takes the Text token, as the hover shape is light.</summary>
		private static bool IsDefaultTextColor(Color color) {
			int argb=color.ToArgb();
			return argb==SystemColors.ControlText.ToArgb() || argb==SystemColors.MenuText.ToArgb() || argb==SystemColors.WindowText.ToArgb()
				|| argb==SystemColors.HighlightText.ToArgb() || argb==Color.Black.ToArgb();
		}

		///<summary>A tool strip button's shape (section 3.6, Toolbars): nothing at rest, SubtleHover on hover, SubtlePressed pressed, AccentSubtle with
		///a 1 px Accent border checked; 4 px corners, 1 px in from the item's edges.</summary>
		private static void DrawButtonShape(Graphics g,ToolStrip toolStrip,ToolStripItem toolStripItem,bool isChecked,bool isPressed) {
			if(!toolStripItem.Enabled && !isChecked) {
				return;
			}
			float scale=GetScale(toolStrip);
			int radius=UiTheme.GetCornerRadius(UiTheme.CORNER_CONTROL,scale);
			Rectangle rectangle=new Rectangle(0,0,toolStripItem.Width,toolStripItem.Height);
			rectangle.Inflate(-UiTheme.ScaleI(1,scale),-UiTheme.ScaleI(1,scale));
			if(isChecked) {
				FillRounded(g,EnumUiColor.AccentSubtle,rectangle,radius);
				OutlineRounded(g,EnumUiColor.Accent,rectangle,radius,UiTheme.GetLineWidth(scale));
				return;
			}
			if(isPressed) {
				FillRounded(g,EnumUiColor.SubtlePressed,rectangle,radius);
				return;
			}
			if(toolStripItem.Selected) {
				FillRounded(g,EnumUiColor.SubtleHover,rectangle,radius);
			}
		}

		///<summary>Fills the rectangle with the token's brush, with rounded corners of the radius in device pixels (0: square), antialiased on whole
		///pixels (section 3.3).</summary>
		public static void FillRounded(Graphics g,EnumUiColor uiColor,Rectangle rectangle,int radius) {
			if(rectangle.Width<=0 || rectangle.Height<=0) {
				return;
			}
			if(radius<=0) {
				g.FillRectangle(UiTheme.GetBrush(uiColor),rectangle);
				return;
			}
			GraphicsState graphicsState=g.Save();
			g.SmoothingMode=SmoothingMode.AntiAlias;
			g.PixelOffsetMode=PixelOffsetMode.Half;
			using(GraphicsPath graphicsPath=UiTheme.GetRoundedRectanglePath(rectangle,radius)) {
				g.FillPath(UiTheme.GetBrush(uiColor),graphicsPath);
			}
			g.Restore(graphicsState);
		}

		///<summary>Outlines the rectangle inside its bounds with a line of the width, rounded corners of the radius (section 3.3).</summary>
		public static void OutlineRounded(Graphics g,EnumUiColor uiColor,Rectangle rectangle,int radius,int widthLine) {
			if(rectangle.Width<=0 || rectangle.Height<=0) {
				return;
			}
			GraphicsState graphicsState=g.Save();
			g.SmoothingMode=radius>0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
			g.PixelOffsetMode=PixelOffsetMode.Half;
			using(GraphicsPath graphicsPath=UiTheme.GetRoundedRectanglePath(UiTheme.GetStrokeRectangle(rectangle,widthLine),Math.Max(0,radius-widthLine/2f))) {
				g.DrawPath(UiTheme.GetPen(uiColor,widthLine),graphicsPath);
			}
			g.Restore(graphicsState);
		}
		#endregion Helpers
	}

	///<summary>The token colours for what ToolStripProfessionalRenderer still draws itself (grips, overflow buttons, panels): flat, no gradients.</summary>
	public class UiToolStripColorTable:ProfessionalColorTable {
		public UiToolStripColorTable() {
			UseSystemColors=false;
		}

		private static Color C(EnumUiColor uiColor) {
			return UiTheme.GetColor(uiColor);
		}

		public override Color ButtonCheckedGradientBegin { get { return C(EnumUiColor.AccentSubtle); } }
		public override Color ButtonCheckedGradientMiddle { get { return C(EnumUiColor.AccentSubtle); } }
		public override Color ButtonCheckedGradientEnd { get { return C(EnumUiColor.AccentSubtle); } }
		public override Color ButtonCheckedHighlight { get { return C(EnumUiColor.AccentSubtle); } }
		public override Color ButtonCheckedHighlightBorder { get { return C(EnumUiColor.Accent); } }
		public override Color ButtonPressedBorder { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color ButtonPressedGradientBegin { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color ButtonPressedGradientMiddle { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color ButtonPressedGradientEnd { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color ButtonPressedHighlight { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color ButtonPressedHighlightBorder { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color ButtonSelectedBorder { get { return C(EnumUiColor.SubtleHover); } }
		public override Color ButtonSelectedGradientBegin { get { return C(EnumUiColor.SubtleHover); } }
		public override Color ButtonSelectedGradientMiddle { get { return C(EnumUiColor.SubtleHover); } }
		public override Color ButtonSelectedGradientEnd { get { return C(EnumUiColor.SubtleHover); } }
		public override Color ButtonSelectedHighlight { get { return C(EnumUiColor.SubtleHover); } }
		public override Color ButtonSelectedHighlightBorder { get { return C(EnumUiColor.SubtleHover); } }
		public override Color CheckBackground { get { return C(EnumUiColor.AccentSubtle); } }
		public override Color CheckPressedBackground { get { return C(EnumUiColor.AccentSubtle); } }
		public override Color CheckSelectedBackground { get { return C(EnumUiColor.AccentSubtle); } }
		public override Color GripDark { get { return C(EnumUiColor.Stroke); } }
		public override Color GripLight { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color ImageMarginGradientBegin { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color ImageMarginGradientMiddle { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color ImageMarginGradientEnd { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color ImageMarginRevealedGradientBegin { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color ImageMarginRevealedGradientMiddle { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color ImageMarginRevealedGradientEnd { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color MenuBorder { get { return C(EnumUiColor.Stroke); } }
		public override Color MenuItemBorder { get { return C(EnumUiColor.SubtleHover); } }
		public override Color MenuItemPressedGradientBegin { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color MenuItemPressedGradientMiddle { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color MenuItemPressedGradientEnd { get { return C(EnumUiColor.SubtlePressed); } }
		public override Color MenuItemSelected { get { return C(EnumUiColor.SubtleHover); } }
		public override Color MenuItemSelectedGradientBegin { get { return C(EnumUiColor.SubtleHover); } }
		public override Color MenuItemSelectedGradientEnd { get { return C(EnumUiColor.SubtleHover); } }
		public override Color MenuStripGradientBegin { get { return C(EnumUiColor.Surface); } }
		public override Color MenuStripGradientEnd { get { return C(EnumUiColor.Surface); } }
		public override Color OverflowButtonGradientBegin { get { return C(EnumUiColor.SurfaceSubtle); } }
		public override Color OverflowButtonGradientMiddle { get { return C(EnumUiColor.SurfaceSubtle); } }
		public override Color OverflowButtonGradientEnd { get { return C(EnumUiColor.SurfaceSubtle); } }
		public override Color RaftingContainerGradientBegin { get { return C(EnumUiColor.Surface); } }
		public override Color RaftingContainerGradientEnd { get { return C(EnumUiColor.Surface); } }
		public override Color SeparatorDark { get { return C(EnumUiColor.Gridline); } }
		public override Color SeparatorLight { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color StatusStripGradientBegin { get { return C(EnumUiColor.SurfaceSubtle); } }
		public override Color StatusStripGradientEnd { get { return C(EnumUiColor.SurfaceSubtle); } }
		public override Color ToolStripBorder { get { return C(EnumUiColor.Gridline); } }
		public override Color ToolStripContentPanelGradientBegin { get { return C(EnumUiColor.Surface); } }
		public override Color ToolStripContentPanelGradientEnd { get { return C(EnumUiColor.Surface); } }
		public override Color ToolStripDropDownBackground { get { return C(EnumUiColor.SurfaceRaised); } }
		public override Color ToolStripGradientBegin { get { return C(EnumUiColor.SurfaceSubtle); } }
		public override Color ToolStripGradientMiddle { get { return C(EnumUiColor.SurfaceSubtle); } }
		public override Color ToolStripGradientEnd { get { return C(EnumUiColor.SurfaceSubtle); } }
		public override Color ToolStripPanelGradientBegin { get { return C(EnumUiColor.Surface); } }
		public override Color ToolStripPanelGradientEnd { get { return C(EnumUiColor.Surface); } }
	}
}

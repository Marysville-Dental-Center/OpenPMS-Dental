using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI{
/*
Jordan is the only one allowed to edit this file.
Typically dock it to the top of a form in the designer.  
Unlike the MS menu, we don't add menu items in the designer.
Boilerplate for adding menu items:

		private void LayoutMenu(){//typically called in Load()
			menuMain.BeginUpdate();//only for huge menu
			//File-----------------------------------------------------------------------------------------------------------
			menuMain.Add(new MenuItemOD("File",menuItemFile_Click));
			//Reports--------------------------------------------------------------------------------------------------------
			MenuItemOD menuItemReports=new MenuItemOD("Reports");//Use a local variable if there are children
			menuMain.Add(menuItemReports);
			menuItemReports.Add("Daily",menuItemDaily_Click);//Normal simple pattern when there are no children
			MenuItemOD menuItemWeekly=new MenuItemOD("Weekly",menuItemWeekly_Click);//Also use a local variable if you want to set more properties.
			menuItemWeekly.Checked=true;
			menuItemReports.Add(menuItemWeekly);
			menuItemReports.AddSeparator();
			_menuItemMonthly=new MenuItemOD("Monthly",menuItemMonthly_Click);//Use class field when you need access later, for example to set Available=false
			menuItemReports.Add(_menuItemMonthly);
			//Help-----------------------------------------------------------------------------------------------------------
			menuMain.Add("Help",menuItemHelp_Click);
			menuMain.EndUpdate();//only if used BeginUpdate
		}

Boilerplate for the new WpfControls.UI.Menu is over in Menu.xaml.cs

*/

	///<summary>Used in OD instead of MainMenu or MenuStrip.  Those will fail on high dpi monitors.  Never set item Visibility.  Use Available instead.</summary>
	public class MenuOD:Control{
		#region Fields
		///<summary></summary>
		private MenuStripOD _menuStripOD;
		///<summary>Just holds the scaling factor.</summary>
		private LayoutManagerForms _layoutManager=new LayoutManagerForms();
		#endregion Fields

		#region Constructor
		public MenuOD(){
			_menuStripOD=new MenuStripOD();
			if(LicenseManager.UsageMode==LicenseUsageMode.Designtime){
				return;
			}
			//_menuStripOD.Location=new Point(0,-1);//menu is too tall.  Hide the top edge. Maybe make this relative to font.
			_menuStripOD.Anchor=AnchorStyles.Top | AnchorStyles.Left;//it still insists on drawing centered vertically.
			//_menuStripOD.Padding=new Padding(0);//didn't change anything
			//_menuStripOD.Height=12;//gets ignored. Set in MenuItem instead.
			//_menuStripOD.Width gets set during LayoutItems, when it sets the bounds of each menuItem.
			_menuStripOD.Name="menuStripOD1";
			_menuStripOD.BackColor=UiTheme.Surface;//the renderer draws the bar on Surface (UI-6)
			_menuStripOD.Renderer=new MenuRenderer();
			Controls.Add(_menuStripOD);
		}
		#endregion Constructor

		#region Properties
		protected override Size DefaultSize => new Size(200,24);//shouldn't change this unless we change all existing menus heights

		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public LayoutManagerForms LayoutManager{
			get => _layoutManager; 
			set{
				_layoutManager = value;
				_menuStripOD.LayoutManager=_layoutManager;
			}
		}
		#endregion Properties

		#region Methods - Public
		public void Add(ToolStripItem toolStripItem){
			_menuStripOD.Items.Add(toolStripItem);
			_menuStripOD.LayoutItems();
			Invalidate();
		}

		public void Add(string text,EventHandler click){
			_menuStripOD.Items.Add(new MenuItemOD(text,click));
			_menuStripOD.LayoutItems();
			Invalidate();
		}

		///<summary>Optional. When adding a large number of menu items, this can be used to slightly increase efficiency.  Use EndUpdate after adding all the menu items.</summary>
		public void BeginUpdate(){
			_menuStripOD.IsUpdating=true;
		}

		public void EndUpdate(){
			_menuStripOD.IsUpdating=false;
			_menuStripOD.LayoutItems();
			Invalidate();
		}

		public ToolStripItemCollection GetMenuItems(){
			return _menuStripOD.Items;
		}

		///<summary>Lays out the drop-down of the item now, as its opening does (PERF-FIX): for a picture of a drop-down that is not opened.</summary>
		public void LayoutDropDown(ToolStripDropDownItem toolStripDropDownItem){
			_menuStripOD.LayoutDropDownNow(toolStripDropDownItem);
		}

		///<summary>Returns null if not found.</summary>
		public MenuItemOD GetMenuItemByName(string name){
			for(int i=0;i<_menuStripOD.Items.Count;i++){
				MenuItemOD menuItemOD=GetMenuItemRecursive((MenuItemOD)_menuStripOD.Items[i],name);
				if(menuItemOD is null){
					continue;
				}
				return menuItemOD;
			}
			return null;
		}

		///<summary>Recursive. Checks self and children.</summary>
		private MenuItemOD GetMenuItemRecursive(MenuItemOD menuItemOD,string name){
			if(menuItemOD.Name==name){
				return menuItemOD;
			}
			for(int i=0;i<menuItemOD.DropDown.Items.Count;i++){
				MenuItemOD menuItemFromChildren=GetMenuItemRecursive(menuItemOD,name);
				if(menuItemFromChildren is null){
					continue;
				}
				return menuItemFromChildren;
			}
			return null;
		}

		public void TranslateMenuItems(string classType) {
			for(int i=0;i<_menuStripOD.Items.Count;i++) {
				Lan.TranslateToolStripMenuItems(classType,(MenuItemOD)_menuStripOD.Items[i]);
			}
		}
		#endregion Methods - Public

		#region Methods - Event Handlers
		protected override void OnPaint(PaintEventArgs e){
			base.OnPaint(e);
			if(DesignMode){
				using Brush brush= new SolidBrush(BackColor);
				e.Graphics.FillRectangle(brush,ClientRectangle);
				e.Graphics.DrawString(Name,Font,Brushes.Black,10,5);
				e.Graphics.DrawRectangle(Pens.SlateGray,0,0,Width-1,Height-1);
			}
			else{
				//The menu bar on Surface, flat and without a line under it (UI-6, section 3.6), also right of the strip and under it.
				e.Graphics.FillRectangle(UiTheme.GetBrush(EnumUiColor.Surface),ClientRectangle);
			}
		}

		protected override void OnSizeChanged(EventArgs e){
			base.OnSizeChanged(e);
			_menuStripOD.Height=this.Height-1;
		}

		protected override void OnFontChanged(EventArgs e){
			base.OnFontChanged(e);
			_menuStripOD.Font=Font;
		}

		///<summary>The strip takes this control's font once it is on its form, also when that font equals the font it had before. On .NET Framework
		///the move onto the form always raised OnFontChanged above (Control.DefaultFont, the system's font, never equalled a form's new
		///Font("Microsoft Sans Serif",8.25f): another character set), which handed the font to the strip. On .NET 10, Application.SetDefaultFont
		///makes them equal, no OnFontChanged comes, and the strip kept ToolStrip's own default, Segoe UI 9: every main menu drew wider in another
		///font (the window checks' pairs, WINCHK-5).</summary>
		protected override void OnParentChanged(EventArgs e){
			base.OnParentChanged(e);
			if(!_menuStripOD.Font.Equals(Font)){
				_menuStripOD.Font=Font;
			}
		}
		#endregion Methods - Event Handlers
	}

	///<summary>This is only used from inside MenuOD.</summary>
	public class MenuStripOD:MenuStrip{
		#region Fields
		public bool IsUpdating;
		///<summary>Just holds the scaling factor.</summary>
		public LayoutManagerForms LayoutManager=new LayoutManagerForms();

		///<summary>Lays out a drop-down when it opens (PERF-FIX, docs/specs/performance-fixes.md, 3.4). One instance, so it is attached once.</summary>
		private readonly EventHandler _eventHandlerDropDownOpening;
		#endregion Fields

		#region Constructor
		public MenuStripOD(){
			_eventHandlerDropDownOpening=DropDownItem_DropDownOpening;
		}
		#endregion Constructor

		#region Methods - Public Static
		///<summary>Recursive. Will return null if not attached to a menu yet.</summary>
		public static MenuStripOD GetMenuStripOD(ToolStripItem toolStripItem){
			if(toolStripItem.Owner==null){//not attached to any menu yet.
				return null;
			}
			if(toolStripItem.OwnerItem==null){	
				return toolStripItem.Owner as MenuStripOD;//null in a context menu, which lays itself out
			}
			return GetMenuStripOD(toolStripItem.OwnerItem);
		}
		#endregion Methods - Public Static

		#region Methods - Public
		///<summary>Lays out the menu bar. PERF-FIX (docs/specs/performance-fixes.md, 3.4): a drop-down is laid out when it opens (its DropDownOpening,
		///before Windows shows it: mouse, keyboard and PerformClick alike), with the same formula; a drop-down that is open now is laid out again here
		///at once. It laid out every drop-down and submenu each time an item was added, shown, hidden or renamed.</summary>
		public void LayoutItems(){
			if(IsUpdating){
				return;
			}
			if(LayoutManager==null){
				LayoutManager=new LayoutManagerForms();
			}
			//Font=new Font("Segoe UI",LayoutManager.ScaleF(9));
				//"Microsoft Sans Serif",Dpi.ScaleF(this,8.25f));//
			int xpos=0;
			Graphics g=this.CreateGraphics();
			float fontFactor=UiPixels.GetFontFactor(g);//SCALED-SCREEN: g may be of 96 dpi on a scaled screen; the items' texts were cut then
			//The MS control is incapable of figuring out where its buttons belong after a resize, so we do it for them.
			for(int i=0;i<Items.Count;i++){
				if(!Items[i].Available){
					((MenuItemOD)Items[i]).SetRectBounds(new Rectangle(xpos,0,0,0));
					continue;
				}
				//With the factor the measured width is in screen pixels: not scaled again (it was multiplied by the Windows scale a second time, spreading
				//the bar at 150%).
				int width=(int)(g.MeasureString(Items[i].Text,Font).Width*fontFactor)+LayoutManager.Scale(10);
				int height=LayoutManager.Scale(19);//this number does not affect dropdowns, which is handled below.
				//also, the space this gives us on the screen for text is smaller, so this seems to include padding and border.
				((MenuItemOD)Items[i]).SetRectBounds(new Rectangle(xpos,0,width,height));
				xpos+=Items[i].Width;
				AttachDropDownLayout((ToolStripDropDownItem)Items[i]);
				if(IsDropDownOpen((ToolStripDropDownItem)Items[i])){
					LayoutDropdown((ToolStripDropDownItem)Items[i],g);
				}
			}
			g.Dispose();
		}

		///<summary>Lays out the item's drop-down now, as its opening does.</summary>
		public void LayoutDropDownNow(ToolStripDropDownItem toolStripDropDownItem){
			if(LayoutManager==null){
				LayoutManager=new LayoutManagerForms();
			}
			using Graphics g=CreateGraphics();
			LayoutDropdown(toolStripDropDownItem,g);
		}
		#endregion Methods - Public

		#region Methods - Event Handlers
		private void DropDownItem_DropDownOpening(object sender,EventArgs e){
			if(sender is ToolStripDropDownItem toolStripDropDownItem){
				LayoutDropDownNow(toolStripDropDownItem);
			}
		}

		protected override void OnFontChanged(EventArgs e){
			base.OnFontChanged(e);
			LayoutItems();
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e){
			base.OnPaint(e);
			//No line under the menu (UI-6): the menu bar is flat on Surface, as the token renderer draws it.
		}

		protected override void OnResize(EventArgs e){
			base.OnResize(e);
			LayoutItems();
			Invalidate();
		}
		#endregion Methods - Event Handlers
		
		#region Methods - Private
		///<summary>The item's drop-down lays itself out when it opens. Attached once (removed first).</summary>
		private void AttachDropDownLayout(ToolStripDropDownItem toolStripDropDownItem){
			toolStripDropDownItem.DropDownOpening-=_eventHandlerDropDownOpening;
			toolStripDropDownItem.DropDownOpening+=_eventHandlerDropDownOpening;
		}

		///<summary>Whether the item's drop-down is on screen now. Makes no drop-down for an item without one.</summary>
		private static bool IsDropDownOpen(ToolStripDropDownItem toolStripDropDownItem){
			return toolStripDropDownItem.HasDropDownItems && toolStripDropDownItem.DropDown.Visible;
		}

		///<summary>Lays out the drop-down's items and size; its submenus lay themselves out when they open, and one that is open now is laid out again.</summary>
		private void LayoutDropdown(ToolStripDropDownItem toolStripDropDownItem,Graphics g){
			if(toolStripDropDownItem.DropDownItems.Count==0){
				return;
			}
			int widthDrop=GetDropdownWidth(toolStripDropDownItem,g);//all the items get the same width
			int heightDrop=0;
			int heightText=LayoutManager.Scale(20);//system is 22
			Size sizeProposed=new Size(widthDrop,0);
			for(int d=0;d<toolStripDropDownItem.DropDownItems.Count;d++){
				if(!toolStripDropDownItem.DropDownItems[d].Available){
					continue;
				}
				if(toolStripDropDownItem.DropDownItems[d].GetType()==typeof(ToolStripSeparator)){
					toolStripDropDownItem.DropDownItems[d].Height=LayoutManager.Scale(6);//system is 6
					heightDrop+=LayoutManager.Scale(6);
					continue;
				}
				//heightText=(int)(g.MeasureString(menuItemOD.DropDownItems[d].Text,Font,widthDrop).Height);
				//if(heightText<heightMin){
				//	heightText=heightMin;
				//}
				toolStripDropDownItem.DropDownItems[d].Height=heightText;
				heightDrop+=heightText;
				toolStripDropDownItem.DropDownItems[d].Width=widthDrop;
			}
			toolStripDropDownItem.DropDown.AutoSize=false;
			toolStripDropDownItem.DropDown.Size=new Size(widthDrop+2,heightDrop+5);
			for(int d=0;d<toolStripDropDownItem.DropDownItems.Count;d++){
				if(toolStripDropDownItem.DropDownItems[d].GetType()==typeof(ToolStripSeparator)){
					continue;
				}
				ToolStripDropDownItem toolStripDropDownItemChild=(ToolStripDropDownItem)toolStripDropDownItem.DropDownItems[d];
				AttachDropDownLayout(toolStripDropDownItemChild);
				if(IsDropDownOpen(toolStripDropDownItemChild)){
					LayoutDropdown(toolStripDropDownItemChild,g);//recursive, for a submenu that is open
				}
			}
		}
		///<summary>The width of a drop-down's items: the icon and check column at the left, the widest item (its text, and its shortcut keys after it
		///when it has them, as Windows draws them), and room for the submenu arrow when one has a submenu. Hidden items do not count. Text is measured as the menu draws it, at the
		///screen's dpi (g is this strip's graphics), so it is not scaled again; the fixed spaces are. It was the longest text of any item, hidden
		///ones too, plus a flat 85 for the column, the arrow and shortcut keys, which left most drop-downs wider than their text (owner, 2026-12-05).</summary>
		private int GetDropdownWidth(ToolStripDropDownItem toolStripDropDownItem,Graphics g){
			int widthItem=0;
			bool hasSubmenu=false;
			for(int d=0;d<toolStripDropDownItem.DropDownItems.Count;d++){
				ToolStripItem toolStripItem=toolStripDropDownItem.DropDownItems[d];
				if(!toolStripItem.Available || toolStripItem is ToolStripSeparator){
					continue;
				}
				int width=Math.Min(TextRenderer.MeasureText(g,toolStripItem.Text,Font).Width,LayoutManager.Scale(300));
				if(toolStripItem is ToolStripMenuItem toolStripMenuItem){
					string shortcut=GetShortcutText(toolStripMenuItem);
					if(shortcut!=""){
						width+=LayoutManager.Scale(WIDTH_DROPDOWN_SHORTCUT_GAP)+TextRenderer.MeasureText(g,shortcut,Font).Width;
					}
					if(toolStripMenuItem.DropDownItems.Count>0){
						hasSubmenu=true;
					}
				}
				widthItem=Math.Max(widthItem,width);
			}
			return LayoutManager.Scale(WIDTH_DROPDOWN_LEFT)+widthItem+LayoutManager.Scale(hasSubmenu ? WIDTH_DROPDOWN_RIGHT_ARROW : WIDTH_DROPDOWN_RIGHT);
		}

		///<summary>The shortcut keys as the item shows them, or "".</summary>
		private static string GetShortcutText(ToolStripMenuItem toolStripMenuItem){
			if(!toolStripMenuItem.ShowShortcutKeys){
				return "";
			}
			if(!string.IsNullOrEmpty(toolStripMenuItem.ShortcutKeyDisplayString)){
				return toolStripMenuItem.ShortcutKeyDisplayString;
			}
			if(toolStripMenuItem.ShortcutKeys==Keys.None){
				return "";
			}
			return new KeysConverter().ConvertToString(toolStripMenuItem.ShortcutKeys)??"";
		}
		#endregion Methods - Private

		#region Constants
		///<summary>At 96 dpi: the icon and check column at the left of a drop-down (Windows' image margin) and the space before the text.</summary>
		private const int WIDTH_DROPDOWN_LEFT=40;
		///<summary>At 96 dpi: the space between an item's text and its shortcut keys.</summary>
		private const int WIDTH_DROPDOWN_SHORTCUT_GAP=16;
		///<summary>At 96 dpi: the space after the widest item; with a submenu, its arrow and the space after it.</summary>
		private const int WIDTH_DROPDOWN_RIGHT=16;
		private const int WIDTH_DROPDOWN_RIGHT_ARROW=30;
		#endregion Constants
	}

	public class MenuItemOD:ToolStripMenuItem{
		#region Constructors
		public MenuItemOD(){
			AutoSize=false;
			//Margin=new Padding(0);//this didn't change anything
			//Padding=new Padding(0);//this didn't change anything
			//MouseHover += (obj, arg) => ((ToolStripDropDownItem)obj).ShowDropDown();
		}

		public MenuItemOD(string text){
			Text=text;
			AutoSize=false;
			//MouseHover += (obj, arg) => ((ToolStripDropDownItem)obj).ShowDropDown();
		}

		public MenuItemOD(string text,EventHandler click){
			Text=text;
			Click+=click;
			AutoSize=false;
			//MouseHover += (obj, arg) => ((ToolStripDropDownItem)obj).ShowDropDown();
			//Name is useless
			//Size gets calculated, so it's ignored
		}
		#endregion Constructors

		#region Methods - Public
		///<summary>Add either a MenuItemOD or a MenuDropItemOD.</summary>
		public void Add(ToolStripItem toolStripItem){
			DropDownItems.Add(toolStripItem);
			MenuStripOD menuStripOD=MenuStripOD.GetMenuStripOD(this);
			if(menuStripOD!=null){
				menuStripOD.LayoutItems();
			}
		}

		///<summary>Add a MenuItemOD.</summary>
		public void Add(string text,EventHandler click){
			DropDownItems.Add(new MenuItemOD(text,click));
			MenuStripOD menuStripOD=MenuStripOD.GetMenuStripOD(this);
			if(menuStripOD!=null){
				menuStripOD.LayoutItems();
			}
		}

		public void AddSeparator(){
			DropDownItems.Add(new ToolStripSeparator());
			MenuStripOD menuStripOD=MenuStripOD.GetMenuStripOD(this);
			if(menuStripOD!=null){
				menuStripOD.LayoutItems();
			}
		}

		public void SetRectBounds(Rectangle rect){
			SetBounds(rect);
		}
		#endregion Methods - Public

		#region Methods - Event Handlers
		protected override void OnAvailableChanged(EventArgs e){
			base.OnAvailableChanged(e);
			MenuStripOD menuStripOD=MenuStripOD.GetMenuStripOD(this);
			if(menuStripOD!=null){
				menuStripOD.LayoutItems();
			}
		}

		///<summary>A changed text is measured again, as a shown or hidden item is: the main menu's Phone item changes between "Phone" and "Phone (not
		///registered)", and kept the longer text's width.</summary>
		protected override void OnTextChanged(EventArgs e){
			base.OnTextChanged(e);
			MenuStripOD menuStripOD=MenuStripOD.GetMenuStripOD(this);
			if(menuStripOD!=null){
				menuStripOD.LayoutItems();
			}
		}

		/*
		protected override void OnPaint(PaintEventArgs e){
			//base.OnPaint(e);
			//if(Owner==null){//not attached to a ToolStrip yet.
			//	return;
			//}
			ToolStripItemRenderEventArgs ea=new ToolStripItemRenderEventArgs(e.Graphics,this);
			Owner.Renderer.DrawMenuItemBackground(ea);
			//no image
			//this is what would be needed for text wrap, button outlines, etc., but it would take a lot of time to flesh it out.  Would need to calc rect, etc.
			ToolStripItemTextRenderEventArgs rea=new ToolStripItemTextRenderEventArgs(e.Graphics,this,Text,ContentRectangle,ForeColor,Font,TextFormatFlags.Left);
			Owner.Renderer.DrawItemText(rea);

			Owner.Renderer.DrawDropDownButtonBackground
		}*/
		#endregion Methods - Event Handlers

		#region Methods - Private
		protected override void SetBounds(Rectangle rect){//No way to set bounds from outside without an override.
			base.SetBounds(rect);
		}
		#endregion Methods - Private
	}

	/// <summary>The menu's renderer: the token renderer of the stock menus (CodeBase.UiToolStripRenderer, UI-6), so MenuOD and every context menu look
	/// the same. MenuOD sets it on its own strip, so it holds on a thread that did not call UiTheme.InitWinForms too.</summary>
	internal class MenuRenderer:UiToolStripRenderer{
		protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
			//ToolStripItemTextRenderEventArgs eNew=new ToolStripItemTextRenderEventArgs(
			//	e.Graphics,e.Item,e.Text,e.TextRectangle,Color.Red,e.TextFont,e.TextFormat);
			base.OnRenderItemText(e);
			//or, we could draw the whole thing ourselves here
			/*
			MenuItemOD menuItemOD=e.Item as MenuItemOD;
			if(menuItemOD==null){
				return;
			}
			Graphics g=e.Graphics;//no dispose ref
			g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
			SolidBrush brushText=new SolidBrush(e.TextColor);
			StringFormat stringFormat=new StringFormat();
			//stringFormat.FormatFlags=StringFormatFlags.NoWrap;
			stringFormat.LineAlignment=StringAlignment.Center;
			g.DrawString(e.Text,e.TextFont,brushText,e.TextRectangle,stringFormat);
			brushText?.Dispose();
			stringFormat?.Dispose();*/
		}

		//protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
			//ToolStripItemRenderEventArgs eNew=new ToolStripItemRenderEventArgs(
			//base.OnRenderMenuItemBackground(e);
			//e.Graphics.FillRectangle(Brushes.Green,e.Item.ContentRectangle);//content rectangle is very small
		//}

		//protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
			//ToolStripRenderEventArgs eNew=new ToolStripRenderEventArgs(
			//base.OnRenderToolStripBorder(e);
			//This worked identical to the way we do it now, in OnPaint
			//e.Graphics.DrawLine(Pens.Black,0,e.ToolStrip.Height-1,e.ToolStrip.Width,e.ToolStrip.Height-1);
		//}


	}

}

#region Notes, Ignore
//MS used a LOT of classes to build menustrips, etc.  Hard to keep track of all the inheritance and objects.
//MenuItemOD is a ToolStripMenuItem/ToolStripDropDownItem/ToolStripItem
//MenuStripOD is a MenuStrip/ToolStrip
//MenuItemOD are attached to a ToolStripDropDownItem.DropDown, which is a ToolStripDropDownMenu/ToolStripDropDown/ToolStrip
//ToolStripItem.Owner is a ToolStrip
//ToolStripItem.Parent is a ToolStrip (which could be in the overflow area)
//ToolStripItem.OwnerItem is a ToolStripItem (this jumps up the tree faster, skipping the dropdown)
//ToolStripItem class has a good OnPaint example for custom rendering

//https://docs.microsoft.com/en-us/dotnet/framework/winforms/controls/how-to-add-enhancements-to-toolstripmenuitems

#endregion Notes, Ignore



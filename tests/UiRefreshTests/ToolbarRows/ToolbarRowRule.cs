// TOOLBAR-ROWS (docs/specs/toolbar-rows.md): no toolbar row holds one button alone (owner, 2026-12-20: "Redo tool bars to avoid having a single
// button taking a whole row"). The rule on the shown children of one layout container, the same for Windows Forms and WPF: a button is a lone
// toolbar button when no other shown child of its container shares its horizontal band (overlaps it vertically), something that is not a button is
// below it (so the row stands above content; the dialog buttons at the bottom have nothing below them), and it is not one of a column of buttons
// (a button of the same left or right edge directly above or below it: Add / Edit / Delete stacked). The Windows Forms side is in FinalSweep (the
// windows the harness builds); the WPF side, ToolbarRowWpf below, walks a laid-out WPF window or module. tests\OpenPmsApiTests compiles this file
// in as a linked file, so the WPF galleries' layout audits (the CRM's, Workflow's, the front desk windows') check their run-time states too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace UiRefreshTests.ToolbarRows {
	///<summary>One shown child of a layout container: its name (the finding's key), its bounds in the window (the root's coordinates) and whether it is
	///a button.</summary>
	public sealed class RowItem {
		public string Name="";
		public double Left;
		public double Top;
		public double Width;
		public double Height;
		public bool IsButton;
		///<summary>A label (a link label too): text about the content, not the content a toolbar acts on.</summary>
		public bool IsLabel;

		public double Right => Left+Width;
		public double Bottom => Top+Height;
	}

	///<summary>A layout container: its bounds in the window and its shown children. IsBordered: a group box or a tab page, whose own rows end at its
	///border (a borderless panel is only a part of the window's layout).</summary>
	public sealed class RowContainer {
		public RowItem Bounds=new RowItem();
		public bool IsBordered;
		public List<RowItem> ListItems=new List<RowItem>();
	}

	public static class ToolbarRowRule {
		public const string RULE="lone-toolbar-button";
		///<summary>Edges within this many pixels (at 100%) are the same edge; bands that overlap by no more than this do not share a row.</summary>
		public const double TOLERANCE=1.5;

		///<summary>The lone toolbar buttons of the window's containers: their names. Content below a button is a shown child that is neither a button
		///nor a label (a list, a field, a check box, a part of the window), below it in its container, or, for a borderless container, below the
		///container (and across from it) in another container of the window: a header part whose last row is a lone button stands above the content
		///of the part under it. A button that ends a group box's or tab page's rows, after its fields (a field's action, a form's step), has none.</summary>
		public static List<string> FindLone(IList<RowContainer> listContainers) {
			List<string> listLone=new List<string>();
			foreach(RowContainer rowContainer in listContainers) {
				List<RowItem> listItems=rowContainer.ListItems.Where(x => x.Width>0 && x.Height>0).ToList();
				foreach(RowItem item in listItems.Where(x => x.IsButton)) {
					if(listItems.Any(x => x!=item && x.Top<item.Bottom-TOLERANCE && x.Bottom>item.Top+TOLERANCE)) {
						continue;//something else in its row
					}
					bool isContentBelow=listItems.Any(x => !x.IsButton && !x.IsLabel && x.Top>=item.Bottom-TOLERANCE);
					if(!isContentBelow && !rowContainer.IsBordered) {
						RowItem bounds=rowContainer.Bounds;
						isContentBelow=listContainers.Where(x => x!=rowContainer).SelectMany(x => x.ListItems)
							.Any(x => !x.IsButton && !x.IsLabel && x.Width>0 && x.Height>0 && x.Top>=bounds.Bottom-TOLERANCE && x.Left<bounds.Right && x.Right>bounds.Left);
					}
					if(!isContentBelow) {
						continue;//nothing but buttons below it: the dialog buttons, or a column's end
					}
					if(IsInButtonColumn(item,listItems)) {
						continue;
					}
					listLone.Add(item.Name);
				}
			}
			return listLone;
		}

		///<summary>The lone toolbar buttons of one container with nothing around it (the rule's own test).</summary>
		public static List<string> FindLone(IList<RowItem> listItems) {
			return FindLone(new[] { new RowContainer { ListItems=listItems.ToList() } });
		}

		///<summary>True when a button of the same left or right edge is directly above or below the button (a gap of at most the button's height).</summary>
		private static bool IsInButtonColumn(RowItem item,IList<RowItem> listItems) {
			foreach(RowItem other in listItems.Where(x => x!=item && x.IsButton)) {
				bool isSameEdge=Math.Abs(other.Left-item.Left)<=TOLERANCE || Math.Abs(other.Right-item.Right)<=TOLERANCE;
				if(!isSameEdge) {
					continue;
				}
				double gap=other.Top>=item.Top ? other.Top-item.Bottom : item.Top-other.Bottom;
				if(gap>=-TOLERANCE && gap<=item.Height) {
					return true;
				}
			}
			return false;
		}
	}

	///<summary>The rule on a laid-out WPF window or module: every Panel of its visual tree, outside the program's own controls' insides (a ui:Button's,
	///a ui:Grid's), is a layout container; its children shown (visible, with a size, every ancestor visible) are its row items, but a label with no
	///text, which shows nothing; a ui:Button is a button, and so is a ui:ToolBar that shows one button.</summary>
	public static class ToolbarRowWpf {
		///<summary>"rule\tkey" per finding: the key is the button's name, or its type and index in its panel when it has none.</summary>
		public static List<string> Check(System.Windows.FrameworkElement root) {
			List<RowContainer> listContainers=new List<RowContainer>();
			foreach(System.Windows.Controls.Panel panel in GetPanels(root)) {
				if(!IsShown(root,panel)) {
					continue;
				}
				RowContainer rowContainer=new RowContainer { Bounds=GetBounds(panel,root,""),IsBordered=IsBordered(panel) };
				int index=0;
				foreach(System.Windows.UIElement uiElement in panel.Children) {
					index++;
					if(!(uiElement is System.Windows.FrameworkElement element) || element.Visibility!=System.Windows.Visibility.Visible
						|| element.ActualWidth<=0 || element.ActualHeight<=0)
					{
						continue;
					}
					if(element is WpfControls.UI.Label label && string.IsNullOrEmpty(label.Text)) {
						continue;
					}
					RowItem rowItem=GetBounds(element,root,element.Name!="" ? element.Name : element.GetType().Name+"["+(index-1)+"]");
					rowItem.IsButton=element is WpfControls.UI.Button || IsToolBarOfOneButton(element);
					rowItem.IsLabel=element is WpfControls.UI.Label || element is WpfControls.UI.LinkLabel;
					rowContainer.ListItems.Add(rowItem);
				}
				listContainers.Add(rowContainer);
			}
			return ToolbarRowRule.FindLone(listContainers).Select(x => ToolbarRowRule.RULE+"\t"+x).Distinct().ToList();
		}

		///<summary>A group box's items panel, or a tab page's content (shown by the tab control's content presenter).</summary>
		private static bool IsBordered(System.Windows.Controls.Panel panel) {
			if(panel.IsItemsHost && System.Windows.Controls.ItemsControl.GetItemsOwner(panel) is WpfControls.UI.GroupBox) {
				return true;
			}
			System.Windows.DependencyObject? parent=System.Windows.Media.VisualTreeHelper.GetParent(panel);
			return parent is System.Windows.Controls.ContentPresenter contentPresenter && contentPresenter.TemplatedParent is System.Windows.Controls.TabControl;
		}

		private static RowItem GetBounds(System.Windows.FrameworkElement element,System.Windows.FrameworkElement root,string name) {
			System.Windows.Point point=element.TranslatePoint(new System.Windows.Point(0,0),root);
			return new RowItem { Name=name,Left=point.X,Top=point.Y,Width=element.ActualWidth,Height=element.ActualHeight };
		}

		///<summary>A toolbar that shows one button is that button on its row (a toolbar's own row, however wide the strip).</summary>
		private static bool IsToolBarOfOneButton(System.Windows.FrameworkElement element) {
			if(!(element is WpfControls.UI.ToolBar toolBar)) {
				return false;
			}
			int count=Descendants(toolBar).OfType<WpfControls.UI.ToolBarButton>().Count(x => x!=toolBar.ToolBarButtonOverflow
				&& x.Visibility==System.Windows.Visibility.Visible && x.ActualWidth>0 && IsShown(toolBar,x));
			return count==1;
		}

		private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject parent) {
			int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
			for(int i=0;i<count;i++) {
				System.Windows.DependencyObject child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
				yield return child;
				foreach(System.Windows.DependencyObject descendant in Descendants(child)) {
					yield return descendant;
				}
			}
		}

		///<summary>The panels of the window's visual tree, not inside one of the program's controls (WpfControls.UI) but its containers (the tab control,
		///the group box, the panel, the tab page), whose children are the window's own controls.</summary>
		private static IEnumerable<System.Windows.Controls.Panel> GetPanels(System.Windows.DependencyObject parent) {
			int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
			for(int i=0;i<count;i++) {
				System.Windows.DependencyObject child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
				if(child is System.Windows.Controls.Panel panel && !IsTemplatePart(panel)) {
					yield return panel;
				}
				if(IsLeafControl(child)) {
					continue;
				}
				foreach(System.Windows.Controls.Panel descendant in GetPanels(child)) {
					yield return descendant;
				}
			}
		}

		///<summary>A panel made by a control's template (the tab strip's TabPanel, a border's grid), not the window's own layout. The items panel of
		///the program's containers (ui:Panel, ui:GroupBox and ui:PanelAutoScroll are ItemsControls) holds the window's controls: it is a container.</summary>
		private static bool IsTemplatePart(System.Windows.Controls.Panel panel) {
			if(panel is System.Windows.Controls.Primitives.TabPanel) {
				return true;
			}
			return panel.TemplatedParent!=null && !panel.IsItemsHost;
		}

		///<summary>One of the program's controls whose inside is its own (a button, a grid, a combo box): not walked into. Its containers are.</summary>
		private static bool IsLeafControl(System.Windows.DependencyObject dependencyObject) {
			if(dependencyObject.GetType().Namespace!="WpfControls.UI") {
				return false;
			}
			return !(dependencyObject is WpfControls.UI.TabControl || dependencyObject is WpfControls.UI.TabPage || dependencyObject is WpfControls.UI.GroupBox
				|| dependencyObject is WpfControls.UI.Panel || dependencyObject is WpfControls.UI.PanelAutoScroll || dependencyObject is WpfControls.UI.SplitContainer);
		}

		private static bool IsShown(System.Windows.FrameworkElement root,System.Windows.FrameworkElement element) {
			System.Windows.DependencyObject? dependencyObject=element;
			while(dependencyObject!=null) {
				if(dependencyObject is System.Windows.UIElement uiElement && uiElement.Visibility!=System.Windows.Visibility.Visible) {
					return false;
				}
				if(dependencyObject==root) {
					return element.ActualWidth>0 && element.ActualHeight>0;
				}
				dependencyObject=System.Windows.Media.VisualTreeHelper.GetParent(dependencyObject);
			}
			return false;
		}
	}
}

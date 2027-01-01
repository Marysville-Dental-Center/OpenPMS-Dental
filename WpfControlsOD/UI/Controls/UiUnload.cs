// The clean-up of a WPF control that is gone. WPF raises Unloaded not only when a window closes: also when Windows announces a changed theme
// (WM_THEMECHANGED: the content of every UserControl is unloaded and loaded again at once) and when another tab
// page is chosen. The controls emptied themselves then, in windows that stayed open: a signature, a group box with its fields, a menu were gone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows;
using System.Windows.Media;

namespace WpfControls.UI {
	public static class UiUnload {
		///<summary>Cleans up when the element is unloaded for good: its window closed, or it was taken out of it. An element that still belongs to an open window keeps everything; WPF raises its Unloaded
		///again when that window closes, also on a tab page that is not shown then.</summary>
		public static void CleanUpWhenGone(FrameworkElement frameworkElement,Action actionCleanUp) {
			frameworkElement.Unloaded+=(sender,e) => {
				if(!IsInOpenWindow(frameworkElement)) {
					actionCleanUp();
				}
			};
		}

		///<summary>By its logical parents: what is on a tab page that is not shown, or in a collapsed control, has no visual parent, but it is still in the window.</summary>
		private static bool IsInOpenWindow(DependencyObject? dependencyObject) {
			while(dependencyObject!=null) {
				if(PresentationSource.FromDependencyObject(dependencyObject)!=null) {
					return true;
				}
				dependencyObject=LogicalTreeHelper.GetParent(dependencyObject)
					??(dependencyObject is Visual ? VisualTreeHelper.GetParent(dependencyObject) : null)
					??(dependencyObject as FrameworkElement)?.TemplatedParent;
			}
			return false;
		}
	}
}

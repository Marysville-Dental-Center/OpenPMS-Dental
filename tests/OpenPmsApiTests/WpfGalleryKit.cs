// API-1: what the front desk windows' gallery and layout audit share (as API-0's ApiSetupWindowGallery, generalised): an STA thread, the Frm's Load
// raised, the window laid out without drawing it, a layout audit over every control of the window that is shown (inside the window and inside every
// element it is drawn in, no two siblings overlap, no label's, button's or check box's text cut), and drawing off screen (a hidden HwndSource, RenderTargetBitmap) at a scale.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsApi.Tests {
	public static class WpfGalleryKit {
		public static void RunSta(Action action) {
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if(exception is AssertInconclusiveException || exception is AssertFailedException) {
				throw exception;
			}
			if(exception!=null) {
				throw new AssertFailedException("The window could not be laid out: "+exception,exception);
			}
		}

		///<summary>Raises the Frm's Load as FrmODBase's frame raises it when the window opens.</summary>
		public static void RaiseLoad(System.Windows.FrameworkElement frm) {
			for(Type? type=frm.GetType();type!=null;type=type.BaseType) {
				FieldInfo? fieldInfo=type.GetField("Load",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
				if(fieldInfo!=null) {
					((EventHandler?)fieldInfo.GetValue(frm))?.Invoke(frm,EventArgs.Empty);
					return;
				}
			}
			throw new AssertFailedException("No Load event on the Frm.");
		}

		public static void LayOut(System.Windows.FrameworkElement frm) {
			for(int i=0;i<3;i++) {
				frm.Measure(new System.Windows.Size(frm.Width,frm.Height));
				frm.Arrange(new System.Windows.Rect(0,0,frm.Width,frm.Height));
				frm.UpdateLayout();
			}
		}

		///<summary>The window's own controls (its x:Name fields) that are shown: in the visual tree under the window, visible with every ancestor.</summary>
		private static List<System.Windows.FrameworkElement> GetShownControls(System.Windows.FrameworkElement frm) {
			List<System.Windows.FrameworkElement> listElements=new List<System.Windows.FrameworkElement>();
			foreach(FieldInfo fieldInfo in frm.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly)) {
				//A tab page is its header in the tab strip, where headers overlap by design; its content is checked control by control.
				if(!(fieldInfo.GetValue(frm) is System.Windows.FrameworkElement element) || element.Name=="" || element is System.Windows.Controls.TabItem) {
					continue;
				}
				if(IsShown(frm,element)) {
					listElements.Add(element);
				}
			}
			return listElements;
		}

		private static bool IsShown(System.Windows.FrameworkElement frm,System.Windows.FrameworkElement element) {
			System.Windows.DependencyObject? dependencyObject=element;
			while(dependencyObject!=null) {
				if(dependencyObject is System.Windows.UIElement uiElement && uiElement.Visibility!=System.Windows.Visibility.Visible) {
					return false;
				}
				if(dependencyObject==frm) {
					return element.ActualWidth>0 && element.ActualHeight>0;
				}
				dependencyObject=System.Windows.Media.VisualTreeHelper.GetParent(dependencyObject);
			}
			return false;
		}

		///<summary>The layout problems of the window as it is now.</summary>
		public static List<string> Audit(System.Windows.FrameworkElement frm) {
			LayOut(frm);
			List<string> listProblems=new List<string>();
			List<System.Windows.FrameworkElement> listElements=GetShownControls(frm);
			if(listElements.Count==0) {
				listProblems.Add("No control is shown.");
				return listProblems;
			}
			Dictionary<System.Windows.FrameworkElement,System.Windows.Rect> dictRects=new Dictionary<System.Windows.FrameworkElement,System.Windows.Rect>();
			foreach(System.Windows.FrameworkElement element in listElements) {
				System.Windows.Point point=element.TranslatePoint(new System.Windows.Point(0,0),frm);
				System.Windows.Rect rect=new System.Windows.Rect(point,new System.Windows.Size(element.ActualWidth,element.ActualHeight));
				dictRects[element]=rect;
				if(rect.Left<-0.5 || rect.Top<-0.5 || rect.Right>frm.Width+0.5 || rect.Bottom>frm.Height+0.5) {
					listProblems.Add(element.Name+" is outside the window ("+rect+").");
					continue;
				}
				string ancestorClipping=GetAncestorClipping(frm,element,rect);
				if(ancestorClipping!="") {
					listProblems.Add(element.Name+" is cut by "+ancestorClipping+".");
				}
			}
			foreach(IGrouping<System.Windows.DependencyObject?,System.Windows.FrameworkElement> grouping in listElements.GroupBy(x => System.Windows.Media.VisualTreeHelper.GetParent(x))) {
				List<System.Windows.FrameworkElement> listSiblings=grouping.ToList();
				for(int i=0;i<listSiblings.Count;i++) {
					for(int j=i+1;j<listSiblings.Count;j++) {
						System.Windows.Rect rectIntersect=System.Windows.Rect.Intersect(dictRects[listSiblings[i]],dictRects[listSiblings[j]]);
						if(!rectIntersect.IsEmpty && rectIntersect.Width>0.5 && rectIntersect.Height>0.5) {
							listProblems.Add(listSiblings[i].Name+" overlaps "+listSiblings[j].Name+".");
						}
					}
				}
			}
			foreach(System.Windows.FrameworkElement element in listElements.Where(x => x is WpfControls.UI.Label || x is WpfControls.UI.Button
				|| x is WpfControls.UI.CheckBox))
			{
				foreach(System.Windows.Controls.TextBlock textBlock in Descendants(element).OfType<System.Windows.Controls.TextBlock>()) {
					if(string.IsNullOrEmpty(textBlock.Text) || textBlock.Visibility!=System.Windows.Visibility.Visible) {
						continue;
					}
					double widthAvailable=Math.Max(1,element.ActualWidth-textBlock.Margin.Left-textBlock.Margin.Right-textBlock.Padding.Left
						-textBlock.Padding.Right);
					System.Windows.Controls.TextBlock textBlockMeasured=new System.Windows.Controls.TextBlock {
						Text=textBlock.Text,
						FontFamily=textBlock.FontFamily,
						FontSize=textBlock.FontSize,
						FontWeight=textBlock.FontWeight,
						TextWrapping=textBlock.TextWrapping,
					};
					textBlockMeasured.Measure(new System.Windows.Size(textBlock.TextWrapping==System.Windows.TextWrapping.NoWrap ? double.PositiveInfinity
						: widthAvailable,double.PositiveInfinity));
					System.Windows.Size sizeNeeded=textBlockMeasured.DesiredSize;
					if(sizeNeeded.Height>element.ActualHeight+0.5 || (textBlock.TextWrapping==System.Windows.TextWrapping.NoWrap
						&& sizeNeeded.Width>widthAvailable+0.5))
					{
						listProblems.Add(element.Name+" cuts its text ("+Math.Ceiling(sizeNeeded.Width)+" x "+Math.Ceiling(sizeNeeded.Height)+" needed, "
							+element.ActualWidth+" x "+element.ActualHeight+" there): "+textBlock.Text);
					}
				}
			}
			listProblems.AddRange(LoneToolbarButtons(frm));
			return listProblems;
		}

		///<summary>TOOLBAR-ROWS (docs/specs/toolbar-rows.md): every button shown alone on a row above content, as a problem.</summary>
		public static IEnumerable<string> LoneToolbarButtons(System.Windows.FrameworkElement frameworkElement) {
			return UiRefreshTests.ToolbarRows.ToolbarRowWpf.Check(frameworkElement).Select(x => x.Split('\t')[1]+" is a button alone on a toolbar row.");
		}

		///<summary>"" when the control lies inside every element it is drawn in, up to the window; else the first one it runs past, named (or its type)
		///with its rectangle, the control's own. A ui:Panel's or a group box's content is the area inside its border, so a control as wide as the panel
		///loses its right border. The content of a scroll viewer may run past it (that is what scrolling is for): the walk stops there.</summary>
		private static string GetAncestorClipping(System.Windows.FrameworkElement frm,System.Windows.FrameworkElement element,System.Windows.Rect rect) {
			System.Windows.DependencyObject? dependencyObject=System.Windows.Media.VisualTreeHelper.GetParent(element);
			while(dependencyObject!=null && dependencyObject!=frm) {
				if(dependencyObject is System.Windows.Controls.ScrollViewer || dependencyObject is System.Windows.Controls.ScrollContentPresenter) {
					return "";
				}
				if(dependencyObject is System.Windows.FrameworkElement ancestor && ancestor.ActualWidth>0 && ancestor.ActualHeight>0) {
					System.Windows.Point point=ancestor.TranslatePoint(new System.Windows.Point(0,0),frm);
					System.Windows.Rect rectAncestor=new System.Windows.Rect(point,new System.Windows.Size(ancestor.ActualWidth,ancestor.ActualHeight));
					if(rect.Left<rectAncestor.Left-0.5 || rect.Top<rectAncestor.Top-0.5 || rect.Right>rectAncestor.Right+0.5 || rect.Bottom>rectAncestor.Bottom+0.5) {
						string name=ancestor.Name!="" ? ancestor.Name : ancestor.GetType().Name;
						return name+" ("+rectAncestor+"; the control "+rect+")";
					}
				}
				dependencyObject=System.Windows.Media.VisualTreeHelper.GetParent(dependencyObject);
			}
			return "";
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

		///<summary>Whether WPF draws in this session. On a disconnected desktop it has no display device and draws nothing unless its own switch says to
		///draw all the same (SCRIBE-1d); the switch is read once, before the process draws first, so run a gallery alone.</summary>
		public static bool RendersWpf() {
			AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable",true);
			System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
			using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
				drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black,null,new System.Windows.Rect(2,2,12,12));
			}
			System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(16,16,96,96,
				System.Windows.Media.PixelFormats.Pbgra32);
			renderTargetBitmap.Render(drawingVisual);
			byte[] arrayPixels=new byte[16*16*4];
			renderTargetBitmap.CopyPixels(arrayPixels,16*4,0);
			return arrayPixels[(8*16+8)*4+3]>=128;
		}

		///<summary>Runs the current dispatcher, its timers included, for the time given.</summary>
		private static void RunDispatcherFor(TimeSpan timeSpan) {
			System.Windows.Threading.DispatcherFrame dispatcherFrame=new System.Windows.Threading.DispatcherFrame();
			System.Windows.Threading.DispatcherTimer dispatcherTimer=new System.Windows.Threading.DispatcherTimer(timeSpan,
				System.Windows.Threading.DispatcherPriority.Background,(sender,e) => {
					((System.Windows.Threading.DispatcherTimer)sender!).Stop();
					dispatcherFrame.Continue=false;
				},System.Windows.Threading.Dispatcher.CurrentDispatcher);
			dispatcherTimer.Start();
			System.Windows.Threading.Dispatcher.PushFrame(dispatcherFrame);
		}

		///<summary>Draws the window off screen into a PNG at scale (1 = 100%, 1.5 = 150%).</summary>
		public static void Render(System.Windows.FrameworkElement frm,string path,float scale) {
			double width=frm.Width;
			double height=frm.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("GalleryFrm",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frm;
				LayOut(frm);
				//ui:Grid fits its dynamic-width columns 150 ms after a size change (its sizing timer), as in the open window: let it run.
				RunDispatcherFor(TimeSpan.FromMilliseconds(400));
				LayOut(frm);
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(width*scale),
					(int)Math.Ceiling(height*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.White,null,new System.Windows.Rect(0,0,width,height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frm);
				System.Windows.Media.Imaging.PngBitmapEncoder pngBitmapEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
				pngBitmapEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(renderTargetBitmap));
				using(FileStream fileStream=File.Create(path)) {
					pngBitmapEncoder.Save(fileStream);
				}
			}
			finally {
				hwndSource.RootVisual=null;
				hwndSource.Dispose();
			}
		}
	}
}

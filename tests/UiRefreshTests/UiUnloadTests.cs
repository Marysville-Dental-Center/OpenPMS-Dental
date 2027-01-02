// UiUnload: the WPF controls clean up when they are gone, and only then. WPF also raises Unloaded in a window that stays open: when Windows announces a
// changed theme (WM_THEMECHANGED), when another tab page is chosen, in a control that is not shown. The notice itself is one for the whole
// process; the tests give the window's UserControl another template, which raises the same events. For each control: twice such a notice, and
// everything stands and every click works; then its window closes, and what the clean-up is for is let go.
// Off screen (a hidden HwndSource), no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WpfControls.UI;
using WpfGrid=System.Windows.Controls.Grid;

namespace UiRefreshTests {
	[TestClass]
	public class UiUnloadTests {
		#region What somebody has entered
		///<summary>The clean-up ends the box, and a signature that is not saved yet with it. SignatureChanged is raised once, however often Loaded came.</summary>
		[TestMethod]
		public void SignatureBox_KeepsTheSignature_UntilItsWindowCloses() {
			int countChanged=0;
			IconRendererTests.RunSta(() => {
				WpfControls.UI.SignatureBoxWrapper signatureBoxWrapper=new WpfControls.UI.SignatureBoxWrapper { Width=364,Height=81 };
				signatureBoxWrapper.SignatureChanged+=(sender,e) => countChanged++;
				OpenPmsDental.UI.SignatureBoxWrapper box=signatureBoxWrapper.signatureBoxWrapper;
				Check(signatureBoxWrapper,
					() => Sign(box),
					() => {
						Assert.IsFalse(box.IsDisposed,"the box, and the signature in it");
						Assert.IsNotNull(signatureBoxWrapper.Content);
						Assert.IsTrue(signatureBoxWrapper.GetSigChanged());
						int countBefore=countChanged;
						Sign(box);
						Assert.AreEqual(countBefore+1,countChanged,"SignatureChanged");
					},
					() => {
						Assert.IsTrue(box.IsDisposed,"the box, its tablet and its window handles");
						Assert.IsNull(signatureBoxWrapper.Content);
					});
			});
		}

		private static void Sign(OpenPmsDental.UI.SignatureBoxWrapper box) {
			ImagingApptControls.Invoke(box,"OnSignatureChanged");
		}

		[TestMethod]
		public void TextBox_KeepsTextAndScrollBar() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.TextBox textBox=new WpfControls.UI.TextBox { Width=100,Height=60,Text="Typed" };
				System.Windows.Controls.TextBox textBoxInner=ListStateControls.GetPrivate<System.Windows.Controls.TextBox>(textBox,"textBox");
				Check(textBox,() => { },
					() => {
						Assert.AreEqual("Typed",textBox.Text);
						Assert.IsNotNull(GetScrollBar(textBoxInner).Template);
					},
					() => Assert.IsNull(GetScrollBar(textBoxInner).Template));
			});
		}

		[TestMethod]
		public void TextRich_KeepsTextScrollBarAndMenu() {
			IconRendererTests.RunSta(() => {
				//The box looks for abbreviations as its text is set; a test before this one may have emptied what is kept of them.
				OpenPmsDentalBusiness.QuickPasteCats.FillCacheFromTable(OpenPmsDentalBusiness.Crud.QuickPasteCatCrud.ListToTable(new System.Collections.Generic.List<OpenPmsDentalBusiness.QuickPasteCat>()));
				OpenPmsDentalBusiness.QuickPasteNotes.FillCacheFromTable(OpenPmsDentalBusiness.Crud.QuickPasteNoteCrud.ListToTable(new System.Collections.Generic.List<OpenPmsDentalBusiness.QuickPasteNote>()));
				TextRich textRich=new TextRich { Width=200,Height=60,SpellCheckIsEnabled=false,Text="Typed" };//the practice's setting is in no cache here
				RichTextBox richTextBox=ListStateControls.GetPrivate<RichTextBox>(textRich,"richTextBox");
				WpfControls.UI.ContextMenu contextMenu=ListStateControls.GetPrivate<WpfControls.UI.ContextMenu>(textRich,"contextMenu");
				int countItems=contextMenu.Items.Count;
				Assert.IsTrue(countItems>10);
				Check(textRich,() => { },
					() => {
						Assert.AreEqual("Typed",textRich.Text.Trim());
						Assert.IsNotNull(GetScrollBar(richTextBox).Template);
						Assert.AreEqual(countItems,contextMenu.Items.Count);
						Assert.AreEqual(0,contextMenu.GetMenuItems().Count(x => !HasClick(x)),"entries that do nothing");
					},
					() => {
						Assert.IsNull(GetScrollBar(richTextBox).Template);
						Assert.AreEqual(0,contextMenu.Items.Count);
					});
			});
		}

		///<summary>In setup mode the eForm listens to the mouse and the keys: once, however often Loaded came.</summary>
		[TestMethod]
		public void EForm_KeepsItsScrollBar_AndListensOnce() {
			IconRendererTests.RunSta(() => {
				OpenPmsDental.CtrlEFormFill ctrlEFormFill=new OpenPmsDental.CtrlEFormFill { Width=300,Height=200,IsSetupMode=true };
				ScrollViewer scrollViewer=ListStateControls.GetPrivate<ScrollViewer>(ctrlEFormFill,"scrollViewer");
				StackPanel stackPanel=ListStateControls.GetPrivate<StackPanel>(ctrlEFormFill,"stackPanel");
				Check(ctrlEFormFill,() => { },
					() => {
						Assert.IsNotNull(GetScrollBar(scrollViewer).Template);
						Assert.AreEqual(1,CountHandlers(stackPanel,UIElement.KeyDownEvent));
						Assert.AreEqual(1,CountHandlers(stackPanel,UIElement.MouseMoveEvent));
					},
					() => Assert.IsNull(GetScrollBar(scrollViewer).Template));
			});
		}

		///<summary>Loaded fills the clinics and chooses the default one: not over the one that somebody chose.</summary>
		[TestMethod]
		public void ComboClinic_KeepsTheChosenClinic() {
			IconRendererTests.RunSta(() => {
				ComboClinic comboClinic=new ComboClinic { Width=200,Height=21,IsTestModeNoDb=true,IncludeUnassigned=true };
				WpfControls.UI.ComboBox comboBox=ListStateControls.GetPrivate<WpfControls.UI.ComboBox>(comboClinic,"comboBox");
				Check(comboClinic,() => comboBox.SelectedIndex=3,() => Assert.AreEqual(3,comboBox.SelectedIndex),() => { });
			});
		}
		#endregion What somebody has entered

		#region What holds other controls
		[TestMethod]
		public void GroupBox_KeepsItsControls() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.GroupBox groupBox=new WpfControls.UI.GroupBox { Width=200,Height=60 };
				WpfControls.UI.TextBox textBox=new WpfControls.UI.TextBox { Text="Typed" };
				groupBox.Items.Add(textBox);
				Check(groupBox,() => { },
					() => {
						Assert.AreSame(textBox,groupBox.Items[0]);
						Assert.IsNotNull(groupBox.Parent);
						Assert.IsTrue(textBox.IsLoaded);
					},
					() => {
						Assert.AreEqual(0,groupBox.Items.Count);
						Assert.IsNull(groupBox.Parent);
					});
			});
		}

		[TestMethod]
		public void Panel_KeepsItsControlsAndItsClick() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.Panel panel=new WpfControls.UI.Panel { Width=200,Height=60 };
				panel.Items.Add(new WpfControls.UI.TextBox());
				int countClicks=0;
				panel.Click+=(sender,e) => countClicks++;
				Check(panel,() => { },
					() => {
						Assert.AreEqual(1,panel.Items.Count);
						Assert.IsNotNull(panel.Parent);
						int countBefore=countClicks;
						ClickOn(panel);
						Assert.AreEqual(countBefore+1,countClicks);
					},
					() => {
						Assert.IsNull(panel.Parent);
						int countBefore=countClicks;
						ClickOn(panel);
						Assert.AreEqual(countBefore,countClicks,"nobody is held by its Click");
					});
			});
		}

		private static void ClickOn(WpfControls.UI.Panel panel) {
			panel.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left) { RoutedEvent=Mouse.PreviewMouseDownEvent });
		}

		///<summary>On a tab page that is not shown the controls are unloaded, and the page can be chosen again.</summary>
		[TestMethod]
		public void OtherTabPage_AndBack_KeepsItsControls_AndLetsGoWhenTheWindowCloses() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.GroupBox groupBox=new WpfControls.UI.GroupBox { Width=200,Height=60 };
				groupBox.Items.Add(new WpfControls.UI.TextBox());
				WpfGrid gridPage=new WpfGrid();
				gridPage.Children.Add(groupBox);
				WpfControls.UI.TabControl tabControl=new WpfControls.UI.TabControl { Width=300,Height=150 };
				tabControl.Items.Add(new TabPage { Text="One",Content=gridPage });
				tabControl.Items.Add(new TabPage { Text="Two",Content=new WpfGrid() });
				tabControl.SelectedIndex=0;
				Check(tabControl,
					() => {
						tabControl.SelectedIndex=1;
						Pump();
						Assert.AreEqual(1,groupBox.Items.Count,"on the page that is not shown");
						tabControl.SelectedIndex=0;
						Pump();
					},
					() => {
						Assert.AreEqual(1,groupBox.Items.Count);
						Assert.AreSame(gridPage,groupBox.Parent);
						tabControl.SelectedIndex=1;//the window closes with the other page shown
						Pump();
					},
					() => Assert.AreEqual(0,groupBox.Items.Count));
			});
		}

		[TestMethod]
		public void NotShownDuringTheNotice_KeepsItsControls() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.GroupBox groupBox=new WpfControls.UI.GroupBox { Width=200,Height=60 };
				groupBox.Items.Add(new WpfControls.UI.TextBox());
				WpfGrid grid=new WpfGrid();
				grid.Children.Add(groupBox);
				UserControl userControl=new UserControl { Content=grid,Visibility=Visibility.Collapsed };
				Check(userControl,() => { },
					() => {
						Assert.AreEqual(1,groupBox.Items.Count);
						Assert.AreSame(grid,groupBox.Parent);
					},
					() => Assert.AreEqual(0,groupBox.Items.Count));
			});
		}

		[TestMethod]
		public void TakenOutOfAnOpenWindow_LetsGo() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.GroupBox groupBox=new WpfControls.UI.GroupBox { Width=200,Height=60 };
				groupBox.Items.Add(new WpfControls.UI.TextBox());
				WpfGrid grid=new WpfGrid();
				grid.Children.Add(groupBox);
				UserControl window=new UserControl { Width=400,Height=300,Content=grid };
				using HwndSource hwndSource=NewHwndSource();
				hwndSource.RootVisual=window;
				Pump();
				grid.Children.Remove(groupBox);
				Pump();
				Assert.AreEqual(0,groupBox.Items.Count);
			});
		}
		#endregion What holds other controls

		#region Lists and menus
		///<summary>The grid looks for a window of a type of its own.</summary>
		private class FrmWithGrid:OpenPmsDental.FrmODBase {
		}

		[TestMethod]
		public void ListBox_KeepsItsScrollBar() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.ListBox listBox=new WpfControls.UI.ListBox { Width=100,Height=60 };
				ScrollViewer scrollViewer=ListStateControls.GetPrivate<ScrollViewer>(listBox,"scrollViewer");
				Check(listBox,() => { },() => Assert.IsNotNull(GetScrollBar(scrollViewer).Template),() => Assert.IsNull(GetScrollBar(scrollViewer).Template));
			});
		}

		///<summary>Also: the arrow keys that the window hands to the grid move by one row, however often Loaded came.</summary>
		[TestMethod]
		public void Grid_KeepsItsScrollBarsAndItsMenu() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.Grid grid=new WpfControls.UI.Grid { Width=200,Height=100 };
				ScrollBar scrollV=ListStateControls.GetPrivate<ScrollBar>(grid,"scrollV");
				ScrollBar scrollH=ListStateControls.GetPrivate<ScrollBar>(grid,"scrollH");
				WpfControls.UI.ContextMenu contextMenu=new WpfControls.UI.ContextMenu();
				WpfControls.UI.MenuItem menuItem=new WpfControls.UI.MenuItem("Entry",(sender,e) => { });
				contextMenu.Add(menuItem);
				grid.ContextMenu=contextMenu;
				FrmWithGrid frmODBase=new FrmWithGrid { Width=400,Height=300 };
				int countHandlers=0;
				Check(grid,() => countHandlers=CountHandlers(frmODBase,UIElement.PreviewKeyDownEvent),
					() => {
						Assert.IsNotNull(scrollV.Template);
						Assert.IsNotNull(scrollH.Template);
						Assert.IsTrue(HasClick(menuItem));
						Assert.AreEqual(countHandlers,CountHandlers(frmODBase,UIElement.PreviewKeyDownEvent));
					},
					() => {
						Assert.IsNull(scrollV.Template);
						Assert.IsNull(scrollH.Template);
						Assert.IsFalse(HasClick(menuItem));
					},frmODBase);
			});
		}

		[TestMethod]
		public void ListView_TreeView_Button_KeepTheirPictures() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.ListView listView=new WpfControls.UI.ListView { Width=200,Height=150 };
				listView.AddItem(new WpfControls.UI.ListViewItem { Text="Picture",BitmapImage_=NewPicture() });
				Border border=(Border)ListStateControls.GetPrivate<WrapPanel>(listView,"wrapPanel").Children[0];
				Image image=((WpfGrid)border.Child).Children.OfType<Image>().Single();
				Check(listView,() => { },() => Assert.IsNotNull(image.Source),() => Assert.IsNull(image.Source));
				WpfControls.UI.Button button=new WpfControls.UI.Button { Width=75,Height=24 };
				Image imageButton=new Image { Source=NewPicture() };
				ListStateControls.GetPrivate<WpfGrid>(button,"gridImage").Children.Add(imageButton);
				Check(button,() => { },() => Assert.IsNotNull(imageButton.Source),() => Assert.IsNull(imageButton.Source));
				WpfControls.UI.TreeView treeView=new WpfControls.UI.TreeView { Width=200,Height=150 };
				WpfControls.UI.TreeViewItem treeViewItem=new WpfControls.UI.TreeViewItem { Text="Item" };
				Image imageItem=new Image { Source=NewPicture() };
				ListStateControls.GetPrivate<WpfGrid>(treeViewItem,"gridImage").Children.Add(imageItem);
				treeView.Items.Add(treeViewItem);
				Check(treeView,() => { },
					() => {
						Assert.IsNotNull(treeView.Content);
						Assert.AreEqual(1,treeView.Items.Count);
						Assert.IsNotNull(imageItem.Source);
					},
					() => Assert.IsNull(treeView.Content));
			});
		}

		[TestMethod]
		public void Menus_KeepTheirEntriesAndTheirClicks() {
			IconRendererTests.RunSta(() => {
				int countClicks=0;
				WpfControls.UI.Menu menu=new WpfControls.UI.Menu { Width=200 };
				WpfControls.UI.MenuItem menuItem=new WpfControls.UI.MenuItem("Setup",(sender,e) => countClicks++);
				menu.Add(menuItem);
				WpfControls.UI.MenuItem menuItemContext=new WpfControls.UI.MenuItem("Print",(sender,e) => countClicks++);
				WpfControls.UI.ContextMenu contextMenu=new WpfControls.UI.ContextMenu(menu);
				contextMenu.Add(menuItemContext);
				void click() {
					countClicks=0;
					menuItem.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
					menuItemContext.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
				}
				Check(menu,() => { },
					() => {
						Assert.IsNotNull(menu.Content);
						click();
						Assert.AreEqual(2,countClicks);
					},
					() => {
						Assert.IsNull(menu.Content);
						click();
						Assert.AreEqual(0,countClicks,"nobody is held by an entry's Click");
					});
			});
		}

		///<summary>The list lies inside a border of 1 px: a click on the last pixel of the last row chose nothing and emptied the combo box.</summary>
		[TestMethod]
		public void ComboBoxList_LastPixelOfTheLastRow_IsThatRow() {
			IconRendererTests.RunSta(() => {
				WindowComboPicker windowComboPicker=new WindowComboPicker();
				windowComboPicker.ListStrings=new System.Collections.Generic.List<string> { "One","Two","Three" };
				windowComboPicker.ListAbbrevs=windowComboPicker.ListStrings;
				ImagingApptControls.Invoke(windowComboPicker,"AddItems");
				StackPanel stackPanel=ListStateControls.GetPrivate<StackPanel>(windowComboPicker,"stackPanel");
				FrameworkElement content=(FrameworkElement)windowComboPicker.Content;
				content.Measure(new Size(120,200));
				content.Arrange(new Rect(0,0,120,200));
				content.UpdateLayout();
				double height=((FrameworkElement)stackPanel.Children[0]).ActualHeight;
				Assert.IsTrue(height>5);
				for(int i=0;i<3;i++) {
					foreach(double y in new[] { 1+i*height+0.5,1+(i+1)*height-0.5 }) {
						Assert.AreEqual(i,ImagingApptControls.Invoke(windowComboPicker,"IndexFromPoint",new Point(20,y)),"row "+i+" at "+y);
					}
				}
				windowComboPicker.Close();
			});
		}
		#endregion Lists and menus

		#region Helpers
		///<summary>The control in a window (a UserControl in a hidden HwndSource): loaded, what somebody does with it, two notices, still standing; then the window closes.</summary>
		private static void Check(FrameworkElement control,Action actionUse,Action actionAssertStands,Action actionAssertLetGo,UserControl? window=null) {
			WpfGrid grid=new WpfGrid();
			grid.Children.Add(control);
			window??=new UserControl { Width=400,Height=300 };
			window.Content=grid;
			int countUnloaded=0;
			control.Unloaded+=(sender,e) => countUnloaded++;
			HwndSource hwndSource=NewHwndSource();
			try {
				hwndSource.RootVisual=window;
				Pump();
				actionUse();
				for(int i=0;i<2;i++) {
					int countBefore=countUnloaded;
					window.Template=NewTemplate();
					Pump();
					Assert.IsTrue(countUnloaded>countBefore,"The test raises no Unloaded.");
					Assert.IsTrue(control.IsLoaded);
					actionAssertStands();
				}
			}
			finally {
				hwndSource.Dispose();//as the ElementHost of a window that closes
			}
			Pump();
			actionAssertLetGo();
		}

		private static ControlTemplate NewTemplate() {
			return new ControlTemplate(typeof(UserControl)) { VisualTree=new FrameworkElementFactory(typeof(ContentPresenter)) };
		}

		private static HwndSource NewHwndSource() {
			HwndSourceParameters hwndSourceParameters=new HwndSourceParameters("UiUnload",400,300);
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			return new HwndSource(hwndSourceParameters);
		}

		private static void Pump() {
			Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),DispatcherPriority.ApplicationIdle);
		}

		private static ScrollBar GetScrollBar(Control control) {
			ScrollViewer scrollViewer=control as ScrollViewer??(ScrollViewer)control.Template.FindName("PART_ContentHost",control);
			return (ScrollBar)scrollViewer.Template.FindName("PART_VerticalScrollBar",scrollViewer);
		}

		private static bool HasClick(WpfControls.UI.MenuItem menuItem) {
			return ListStateControls.GetPrivate<RoutedEventHandler>(menuItem,"_click")!=null;
		}

		///<summary>WPF does not tell who listens to an event of an element.</summary>
		private static int CountHandlers(UIElement uIElement,RoutedEvent routedEvent) {
			object? store=typeof(UIElement).GetProperty("EventHandlersStore",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(uIElement);
			if(store==null) {
				return 0;
			}
			MethodInfo methodInfo=store.GetType().GetMethod("GetRoutedEventHandlers",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!;
			return ((RoutedEventHandlerInfo[]?)methodInfo.Invoke(store,new object[] { routedEvent }))?.Length??0;
		}

		private static BitmapImage NewPicture() {
			BitmapEncoder bitmapEncoder=new PngBitmapEncoder();
			bitmapEncoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(1,1,96,96,System.Windows.Media.PixelFormats.Bgr32,null,new byte[4],4)));
			MemoryStream memoryStream=new MemoryStream();
			bitmapEncoder.Save(memoryStream);
			memoryStream.Position=0;
			BitmapImage bitmapImage=new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.CacheOption=BitmapCacheOption.OnLoad;
			bitmapImage.StreamSource=memoryStream;
			bitmapImage.EndInit();
			return bitmapImage;
		}
		#endregion Helpers
	}
}

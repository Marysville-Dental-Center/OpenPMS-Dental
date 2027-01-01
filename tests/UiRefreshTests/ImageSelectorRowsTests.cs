// The rows of the Imaging module's list and what the mouse finds there. Windows announces a changed theme (WM_THEMECHANGED), and WPF then unloads the content of every UserControl and loads it again at once: the list's rows lost their content and stayed at
// their height, and the next move of the mouse over one failed in the tooltip. The notice itself is one for the whole process and can't be sent to
// one test: the tests take the control's content out and put it back, which raises the same events. Also: a row without content, a row of an older
// list, an image that is gone when its drag ends, and the WPF grid that has fewer rows than when the mouse went down.
// Off screen (a hidden HwndSource), no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using WpfControls.UI;
using EnumImageNodeType=OpenPmsDental.UI.EnumImageNodeType;

namespace UiRefreshTests {
	[TestClass]
	public class ImageSelectorRowsTests {
		private const string DESCRIPTION_LONG="Panoramic image taken before the treatment, with the letter of the referring dentist";

		#region The list
		[TestMethod]
		public void ThemeNotice_TheRowsKeepTheirContent_AndTheMouseFindsThem() {
			RunHosted((imageSelector,hwndSource) => {
				int countRows=GetRows(imageSelector).Count;
				Assert.AreEqual(6,countRows,"three categories, two images and a thumbnail");
				object content=imageSelector.Content;
				imageSelector.Content=null;
				Pump();
				imageSelector.Content=content;
				Pump();
				Assert.IsTrue(imageSelector.IsLoaded);
				List<Border> listRows=GetRows(imageSelector);
				Assert.AreEqual(countRows,listRows.Count);
				Assert.AreEqual(0,listRows.Count(x => x.Child==null),"rows that lost their content");
				listRows.ForEach(x => HoverOver(imageSelector,x));
				Assert.IsTrue(listRows.Any(x => GetToolTipText(imageSelector,x).EndsWith(DESCRIPTION_LONG,StringComparison.Ordinal)),"the text that is too long to fit is still shown");
			});
		}

		[TestMethod]
		public void OutOfItsWindow_AndBack_TheRowsAndTheScrollBarAreThere() {
			RunHosted((imageSelector,hwndSource) => {
				int countRows=GetRows(imageSelector).Count;
				hwndSource.RootVisual=null;
				Pump();
				Assert.AreEqual(countRows,GetRows(imageSelector).Count(x => x.Child==null),"out of its window the rows hold nothing");
				hwndSource.RootVisual=imageSelector;
				Pump();
				List<Border> listRows=GetRows(imageSelector);
				Assert.AreEqual(countRows,listRows.Count);
				Assert.AreEqual(0,listRows.Count(x => x.Child==null),"rows without content");
				listRows.ForEach(x => HoverOver(imageSelector,x));
				ScrollViewer scrollViewer=ListStateControls.GetPrivate<ScrollViewer>(imageSelector,"scrollViewer");
				Assert.IsNotNull(((ScrollBar)scrollViewer.Template.FindName("PART_VerticalScrollBar",scrollViewer)).Template,"the scroll bar");
			});
		}

		[TestMethod]
		public void RowsTakenOffTheList_LetGoOfTheirContent() {
			RunHosted((imageSelector,hwndSource) => {
				List<Border> listRowsOld=GetRows(imageSelector);
				imageSelector.SetData(null,NewTable(),false,"");
				Pump();
				Assert.AreEqual(0,listRowsOld.Count(x => x.Child!=null),"the content of the rows before, thumbnails too");
				Assert.AreEqual(0,GetRows(imageSelector).Count(x => x.Child==null));
			});
		}

		[TestMethod]
		public void RowWithoutContent_NoToolTip() {
			RunHosted((imageSelector,hwndSource) => {
				foreach(Border border in GetRows(imageSelector)) {
					border.Child=null;
					HoverOver(imageSelector,border);
					Assert.AreEqual("",GetToolTipText(imageSelector,border));
				}
			});
		}

		///<summary>SetData has the new, shorter list before it makes the rows again.</summary>
		[TestMethod]
		public void RowOfAnOlderList_NoToolTip_AndARightClickDoesNothing() {
			RunHosted((imageSelector,hwndSource) => {
				List<Border> listRows=GetRows(imageSelector);
				ListStateControls.GetPrivate<IList>(imageSelector,"_listNodeObjTags").Clear();
				foreach(Border border in listRows) {
					HoverOver(imageSelector,border);
					Assert.AreEqual("",GetToolTipText(imageSelector,border));
					border.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Right) { RoutedEvent=UIElement.MouseRightButtonDownEvent });
				}
			});
		}

		///<summary>The module says that somebody else deleted the image and fills the list anew, without it.</summary>
		[TestMethod]
		public void DraggedToACategory_TheImageIsGone_NothingIsSelected() {
			RunHosted((imageSelector,hwndSource) => {
				imageSelector.SetSelected(EnumImageNodeType.Document,12);
				long docNum=0;
				imageSelector.DraggedToCategory+=(sender,e) => {
					docNum=e.DocNum;
					imageSelector.SetData(null,NewTable(),true,"");
				};
				ImagingApptControls.Invoke(imageSelector,"RaiseDraggedToCategory",2L);
				Assert.AreEqual(12,docNum);
				Assert.AreEqual(0,imageSelector.GetSelectedMulti().Count);
			});
		}
		#endregion The list

		#region The grid
		[TestMethod]
		public void Grid_FewerRowsThanWhenTheMouseWentDown_ADragSelectsNothing() {
			IconRendererTests.RunSta(() => {
				WpfControls.UI.Grid grid=NewGrid(WpfControls.UI.GridSelectionMode.MultiExtended);
				ListStateControls.SetPrivate(grid,"_mouseDownRow",4);
				ListStateControls.SetPrivate(grid,"_mouseDownCol",0);
				ImagingApptControls.Invoke(grid,"SelectDragged",2);
				CollectionAssert.AreEqual(new[] { 2,3,4 },grid.SelectedIndices);
				FillRows(grid,2);
				ImagingApptControls.Invoke(grid,"SelectDragged",0);
				Assert.AreEqual(0,grid.SelectedIndices.Length);
			});
		}

		///<summary>What CellClick does can fill the grid anew, before the clicked row is selected.</summary>
		[TestMethod]
		public void Grid_CellClickLeavesFewerRows_NothingIsSelected() {
			IconRendererTests.RunSta(() => {
				foreach(WpfControls.UI.GridSelectionMode gridSelectionMode in new[] { WpfControls.UI.GridSelectionMode.OneRow,WpfControls.UI.GridSelectionMode.OneCell,
					WpfControls.UI.GridSelectionMode.MultiExtended })
				{
					WpfControls.UI.Grid grid=NewGrid(gridSelectionMode);
					ListStateControls.SetPrivate(grid,"_mouseDownRow",4);
					ListStateControls.SetPrivate(grid,"_mouseDownCol",0);
					FillRows(grid,2);
					ImagingApptControls.Invoke(grid,"SelectMouseDownCell");
					Assert.AreEqual(0,grid.SelectedIndices.Length,gridSelectionMode.ToString());
				}
			});
		}

		private static WpfControls.UI.Grid NewGrid(WpfControls.UI.GridSelectionMode gridSelectionMode) {
			WpfControls.UI.Grid grid=new WpfControls.UI.Grid { Width=300,Height=200,SelectionMode=gridSelectionMode };
			grid.Measure(new Size(300,200));
			grid.Arrange(new Rect(0,0,300,200));
			grid.UpdateLayout();
			grid.BeginUpdate();
			grid.Columns.Add(new GridColumn("Item",100));
			grid.EndUpdate();
			FillRows(grid,5);
			return grid;
		}

		private static void FillRows(WpfControls.UI.Grid grid,int count) {
			grid.BeginUpdate();
			grid.ListGridRows.Clear();
			for(int i=0;i<count;i++) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add("Row "+i);
				grid.ListGridRows.Add(gridRow);
			}
			grid.EndUpdate();
		}
		#endregion The grid

		#region Helpers
		///<summary>Two images in Radiographs, one of them with a long name, and a mount as a thumbnail in Photos; its keys are 0, so that no picture is read for it.</summary>
		private static DataTable NewTable(params string[] arrayDescriptions) {
			DataTable table=new DataTable();
			foreach(string column in new[] { "DocNum","MountNum","DocCategory","DateCreated","Description","ImgType" }) {
				table.Columns.Add(column);
			}
			for(int i=0;i<arrayDescriptions.Length;i++) {
				table.Rows.Add((11+i).ToString(),"0","1","2026-11-02",arrayDescriptions[i],"2");
			}
			if(arrayDescriptions.Length>0) {
				table.Rows.Add("0","0","2","2026-11-03","Smile","0");
			}
			return table;
		}

		private static void RunHosted(Action<ImageSelector,HwndSource> action) {
			IconRendererTests.RunSta(() => {
				ImageSelector imageSelector=new ImageSelector { Width=227,Height=330 };
				imageSelector.SetCategories(new List<Def> {
					new Def { DefNum=1,ItemName="Radiographs",ItemValue="" },
					new Def { DefNum=2,ItemName="Photos",ItemValue="M" },
					new Def { DefNum=3,ItemName="Empty",ItemValue="" },
				});
				imageSelector.SetData(null,NewTable(DESCRIPTION_LONG,"Bitewing"),false,"");
				HwndSourceParameters hwndSourceParameters=new HwndSourceParameters("ImageSelectorRows",227,330);
				hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
				using HwndSource hwndSource=new HwndSource(hwndSourceParameters);
				hwndSource.RootVisual=imageSelector;
				Pump();
				Assert.IsTrue(imageSelector.IsLoaded);
				action(imageSelector,hwndSource);
			});
		}

		private static void Pump() {
			Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),DispatcherPriority.ApplicationIdle);
		}

		private static List<Border> GetRows(ImageSelector imageSelector) {
			StackPanel stackPanel=ListStateControls.GetPrivate<StackPanel>(imageSelector,"stackPanel");
			return stackPanel.Children.Cast<UIElement>().SelectMany(x => x is System.Windows.Controls.WrapPanel wrapPanel ? wrapPanel.Children.OfType<Border>() : new[] { (Border)x }).ToList();
		}

		///<summary>What the mouse's move over the middle of the row does. A text that is too long to fit is not shown: that would open the tooltip's window.</summary>
		private static void HoverOver(ImageSelector imageSelector,Border border) {
			Point point=border.TranslatePoint(new Point(border.ActualWidth/2,border.ActualHeight/2),imageSelector);
			Assert.AreSame(border,ImagingApptControls.Invoke(imageSelector,"BorderFromPoint",point),"the row under the mouse");
			if(GetToolTipText(imageSelector,border)=="") {
				ImagingApptControls.Invoke(imageSelector,"ToolTipSetString",imageSelector,point);
			}
		}

		private static string GetToolTipText(ImageSelector imageSelector,Border border) {
			return (string)ImagingApptControls.Invoke(imageSelector,"GetToolTipText",border);
		}
		#endregion Helpers
	}
}

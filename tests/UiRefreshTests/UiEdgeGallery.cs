// UI-EDGE (docs/specs/ui-edge-rule.md): the gallery of the edge rule's fixes (docs/port-notes/UI-EDGE.md). Each window is built as the
// other galleries build windows (WindowBuilder: the designer's controls, no database), laid out at 100% and 150%, settled as a shown window is,
// and the area of the finding drawn with a margin. FormPayment's Load sizes its Outstanding and Treat Plan grids in code: the picture applies
// what its Load does (main's formula when the window has no LayOutChargeGrids, the fix's method when it has).
// Opt-in: OPMS_UI_EDGE_GALLERY names the folder; the pictures are <name>-<100|150>.png (the same name from main and from the fix, for
// tools/New-UiGallery.ps1), and bounds.tsv lists each checked control's bounds and its container's client size after the layout.
// Synthetic data only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;

namespace UiRefreshTests {
	[TestClass]
	public class UiEdgeGallery {
		public const string VARIABLE_FOLDER="OPMS_UI_EDGE_GALLERY";

		///<summary>A picture: its name, the window, the control whose area is drawn (empty: the whole root), and the container/control pairs whose
		///bounds bounds.tsv records.</summary>
		private class Item {
			public string Name="";
			public string Window="";
			public string Area="";
			public string[] ArrayPairs=new string[0];
		}

		private static readonly Item[] _arrayItems={
			new Item { Name="payment-charges",Window="OpenPmsDental.FormPayment",Area="tabControlCharges",
				ArrayPairs=new[] { "tabPageOutstanding gridCharges","tabPageTreatPlan gridTreatPlan" } },
			new Item { Name="payment-splits",Window="OpenPmsDental.FormPayment",Area="tabControlSplits",ArrayPairs=new[] { "tabPageSplits gridSplits" } },
			new Item { Name="dashboardcell-bar",Window="OpenPmsDentalGraph.FormDashboardEditCell",Area="",ArrayPairs=new[] { " butPrintPreview"," butOk" } },
			//The eCW web view is a WebView2 window, which the off-screen harness does not draw: its bounds are in bounds.tsv.
			new Item { Name="chart-ecw",Window="OpenPmsDental.ControlChart",Area="panelEcw",ArrayPairs=new[] { "panelEcw webViewEcw" } },
		};

		[TestMethod]
		public void Gallery_UiEdge() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the UI-EDGE gallery.");
			}
			Directory.CreateDirectory(folder);
			List<string> listBounds=new List<string> { "picture\tcontainer\tcontrol\tbounds\tclient" };
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				bool isBuildingBefore=WindowBuilder.IsBuildingByConstructor;
				WindowBuilder.IsBuildingByConstructor=true;
				try {
					foreach(Item item in _arrayItems) {
						ScanType scanType=listScanTypes.First(x => x.WindowKey==item.Window);
						foreach(float scale in new[] { 1f,1.5f }) {
							FitGallery.SetGalleryFont("program");
							try {
								Draw(scanType,item,scale,folder,listBounds);
								countPictures++;
							}
							finally {
								UiTheme.SetFontForTest(null);
								DefaultFontOverride.Set(TextFitFontOption.Today,1f);
							}
						}
					}
				}
				finally {
					WindowBuilder.IsBuildingByConstructor=isBuildingBefore;
				}
			},TimeSpan.FromMinutes(10));
			File.WriteAllLines(Path.Combine(folder,"bounds.tsv"),listBounds);
			Assert.AreEqual(_arrayItems.Length*2,countPictures);
		}

		private static void Draw(ScanType scanType,Item item,float scale,string folder,List<string> listBounds) {
			string suffix="-"+(int)Math.Round(scale*100);
			using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
				Control root=builtWindow.Root;
				if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
					root=formODBase.PanelClient;
				}
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FitGallery.SettleAfterHandles(builtWindow);
				if(item.Window=="OpenPmsDental.FormPayment") {
					LayOutChargeGridsAsLoad(builtWindow,root);
				}
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				FitGallery.HideDatePickerCalendars(root);
				foreach(string pair in item.ArrayPairs) {
					string[] arrayNames=pair.Split(' ');
					Control? control=ClickToCallGallery.FindByName(root,arrayNames[1]);
					if(control==null || control.Parent==null) {
						listBounds.Add(item.Name+suffix+"\t"+arrayNames[0]+"\t"+arrayNames[1]+"\tnot found\t");
						continue;
					}
					listBounds.Add(item.Name+suffix+"\t"+control.Parent.Name+"\t"+control.Name+"\t"+Describe(control.Bounds)+"\t"+control.Parent.ClientSize.Width+"x"+control.Parent.ClientSize.Height);
				}
				Rectangle rectangle=new Rectangle(Point.Empty,root.Size);
				if(item.Area!="") {
					Control area=ClickToCallGallery.FindByName(root,item.Area) ?? throw new InvalidOperationException(item.Window+" has no "+item.Area);
					Point point=Point.Empty;//the area's place in root, from the offsets of its parents (the window is never shown, so not through the screen)
					for(Control? control=area;control!=null && control!=root;control=control.Parent) {
						point.Offset(control.Location);
					}
					rectangle=new Rectangle(point,area.Size);
					rectangle.Inflate((int)Math.Round(8*scale),(int)Math.Round(8*scale));
					rectangle.Intersect(new Rectangle(Point.Empty,root.Size));
				}
				using(Bitmap bitmap=DesignSheetWindows.Capture(root,rectangle)) {
					bitmap.Save(Path.Combine(folder,item.Name+suffix+".png"),ImageFormat.Png);
				}
			}
		}

		private static string Describe(Rectangle rectangle) {
			return rectangle.X+","+rectangle.Y+" "+rectangle.Width+"x"+rectangle.Height+" (right "+rectangle.Right+", bottom "+rectangle.Bottom+")";
		}

		///<summary>What FormPayment's Load does to the Outstanding and Treat Plan grids: its LayOutChargeGrids (the fix), or, on main, the two
		///moves Load made from the tab control's client size.</summary>
		private static void LayOutChargeGridsAsLoad(BuiltWindow builtWindow,Control root) {
			Form form=root.FindForm() ?? throw new InvalidOperationException("FormPayment has no form.");
			MethodInfo? methodInfo=form.GetType().GetMethod("LayOutChargeGrids",BindingFlags.Instance|BindingFlags.NonPublic);
			if(methodInfo!=null) {
				methodInfo.Invoke(form,null);
				return;
			}
			LayoutManagerForms layoutManager=builtWindow.LayoutManager ?? throw new InvalidOperationException("FormPayment has no LayoutManager.");
			Control tabControlCharges=ClickToCallGallery.FindByName(root,"tabControlCharges");
			foreach(string name in new[] { "gridCharges","gridTreatPlan" }) {
				layoutManager.Move(ClickToCallGallery.FindByName(root,name),new Rectangle(x: 1,y: layoutManager.Scale(22),
					width: tabControlCharges.ClientSize.Width-2,height: tabControlCharges.ClientSize.Height-layoutManager.Scale(23)));
			}
		}
	}
}

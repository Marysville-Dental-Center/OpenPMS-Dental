// Click to call (CRM-3c, docs/specs/click-to-call.md, section 12): the galleries the owner reviews. One window of each class is built as the
// other galleries build windows (WindowBuilder: the designer's controls, no database), filled with synthetic numbers (555-01xx) and drawn at
// 100% and 150%; the list grids also with a row's menu open. The before pictures are drawn by a build of main (this file alone: nothing is
// attached), the after pictures by the package's build in three states: off (must equal before), ready and not registered. The after
// build attaches the call controls in ClickToCallGallery.After.cs, as each window does.
// Opt-in: OPMS_CLICKTOCALL_GALLERY names the folder; OPMS_CLICKTOCALL_GALLERY_STATE the states (comma separated: before, off, ready,
// notregistered; default the three after states). Files c2c-<window>[-menu]-<state>-<100|150>.png. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public partial class ClickToCallGallery {
		public const string VARIABLE_FOLDER="OPMS_CLICKTOCALL_GALLERY";
		public const string VARIABLE_STATE="OPMS_CLICKTOCALL_GALLERY_STATE";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>The WinForms windows: the window type, and the menu's grid when its menu is drawn too.</summary>
		private static readonly string[] _arrayWindows={
			"OpenPmsDental.FormPatientEdit","OpenPmsDental.FormInsPlan","OpenPmsDental.FormInsVerificationList","OpenPmsDental.FormEmployeeEdit",
			"OpenPmsDental.ControlFamily","OpenPmsDental.FormApptEdit","OpenPmsDental.FormRecallList","OpenPmsDental.FormCarriers","OpenPmsDental.FormQuery",
		};

		///<summary>The after build attaches the window's call controls for the state (ClickToCallGallery.After.cs); the before build has nothing.</summary>
		partial void Attach(string window,Control root,string state);

		///<summary>The after build: the same for the WPF windows.</summary>
		partial void AttachWpf(string window,System.Windows.FrameworkElement frameworkElement,string state);

		///<summary>The after build: closes the window that held the dialer for the pictures.</summary>
		partial void CleanUp();

		[TestMethod]
		public void Gallery_ClickToCall_BeforeAndAfter() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the click to call gallery.");
			}
			string textStates=Environment.GetEnvironmentVariable(VARIABLE_STATE);
			string[] arrayStates=string.IsNullOrWhiteSpace(textStates) ? new[] { "off","ready","notregistered" }
				: textStates.Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				foreach(string state in arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						foreach(string window in _arrayWindows) {
							try {
								countPictures+=DrawWinForms(listScanTypes,window,state,scale,folder);
							}
							catch(Exception ex) {
								listFailed.Add(window+" "+state+" "+scale+": "+ex.GetType().Name+": "+ex.Message);
								File.AppendAllText(Path.Combine(folder,"gallery-failed-detail.txt"),window+" "+state+" "+scale+Environment.NewLine+ex+Environment.NewLine);
							}
						}
						foreach(string window in new[] { "FrmReferralEdit","FrmPatientSelect" }) {
							try {
								countPictures+=DrawWpf(window,state,scale,folder,listFailed);
							}
							catch(Exception ex) {
								listFailed.Add(window+" "+state+" "+scale+": "+ex.GetType().Name+": "+ex.Message);
								File.AppendAllText(Path.Combine(folder,"gallery-failed-detail.txt"),window+" "+state+" "+scale+Environment.NewLine+ex+Environment.NewLine);
							}
						}
					}
				}
				CleanUp();
			},TimeSpan.FromMinutes(20));
			File.WriteAllLines(Path.Combine(folder,"gallery-failed.txt"),listFailed);
			Assert.IsTrue(countPictures>0,"No picture made: "+string.Join("; ",listFailed));
		}

		#region WinForms
		private int DrawWinForms(List<ScanType> listScanTypes,string window,string state,float scale,string folder) {
			ScanType scanType=listScanTypes.FirstOrDefault(x => x.WindowKey==window);
			if(scanType==null) {
				throw new InvalidOperationException("not a scanned type");
			}
			string name=window.Substring(window.LastIndexOf('.')+1);
			string suffix="-"+state+"-"+(int)Math.Round(scale*100);
			int count=0;
			using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
				Control root=builtWindow.Root;
				if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
					root=formODBase.PanelClient;
				}
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				Fill(window,root);
				Attach(window,root,state);
				using(Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty)) {
					bitmap.Save(Path.Combine(folder,"c2c-"+name+suffix+".png"),ImageFormat.Png);
					count++;
					string gridMenu=GetMenuGrid(window);
					if(gridMenu!="") {
						GridOD gridOD=(GridOD)FindByName(root,gridMenu);
						using(Bitmap bitmapMenu=DrawWithMenu(bitmap,root,gridOD,window=="OpenPmsDental.ControlFamily" ? 2 : 0,GetMenuColumn(window))) {
							if(bitmapMenu!=null) {
								bitmapMenu.Save(Path.Combine(folder,"c2c-"+name+"-menu"+suffix+".png"),ImageFormat.Png);
								count++;
							}
						}
					}
				}
			}
			return count;
		}

		///<summary>The grid whose row menu is drawn, "" for none.</summary>
		private static string GetMenuGrid(string window) {
			switch(window) {
				case "OpenPmsDental.FormRecallList": return "gridRecalls";
				case "OpenPmsDental.FormCarriers": return "gridMain";
				case "OpenPmsDental.ControlFamily": return "gridPat";
				default: return "";
			}
		}

		private static int GetMenuColumn(string window) {
			switch(window) {
				case "OpenPmsDental.FormCarriers": return 1;
				case "OpenPmsDental.ControlFamily": return 1;
				default: return 0;
			}
		}

		///<summary>The synthetic content: numbers in the phone fields, rows in the grids.</summary>
		private static void Fill(string window,Control root) {
			switch(window) {
				case "OpenPmsDental.FormPatientEdit":
					SetText(root,"textHmPhone","(555)555-0123");
					SetText(root,"textWkPhone","(555)555-0147 x12");
					SetText(root,"textWirelessPhone","(555)555-0188");
					SetText(root,"textIcePhone","(555)555-0199");
					break;
				case "OpenPmsDental.FormInsPlan":
					SetText(root,"textPhone","(555)555-0110");
					break;
				case "OpenPmsDental.FormInsVerificationList":
					SetText(root,"textCarrierPhoneNumber","(555)555-0110 x1234");
					break;
				case "OpenPmsDental.FormEmployeeEdit":
					SetText(root,"textWirelessPhone","(555)555-0166");
					SetText(root,"textPhoneExt","204");
					break;
				case "OpenPmsDental.ControlFamily":
					FillGrid((GridOD)FindByName(root,"gridPat"),new[] { "Field","Value" },new[] { 100,150 },new[] {
						new[] { "Last","Example" },new[] { "First","Jane" },new[] { "Hm Phone","(555)555-0123" },new[] { "Wk Phone","(555)555-0147" },
						new[] { "Wireless Ph","(555)555-0188" },new[] { "E-mail","jane@example.com" },new[] { "ICE Name","John Example" },
						new[] { "ICE Phone","(555)555-0199" } });
					break;
				case "OpenPmsDental.FormApptEdit":
					FillGrid((GridOD)FindByName(root,"gridPatient"),new[] { "","" },new[] { 120,120 },new[] {
						new[] { "Name","Jane Example" },new[] { "Home Phone","(555)555-0123" },new[] { "Work Phone","(555)555-0147" },
						new[] { "Wireless Phone","(555)555-0188" },new[] { "Billing Type","Standard" } });
					break;
				case "OpenPmsDental.FormRecallList":
					FillGrid((GridOD)FindByName(root,"gridRecalls"),new[] { "Due Date","Patient","Age","Type","Status","Contact" },new[] { 75,120,40,60,90,150 },new[] {
						new[] { "2026-12-01","Example, Jane","34","Prophy","","Hm:(555)555-0123" },
						new[] { "2026-12-03","Sample, Sam","51","Perio","Left message","Cell:(555)555-0176" } });
					break;
				case "OpenPmsDental.FormCarriers":
					FillGrid((GridOD)FindByName(root,"gridMain"),new[] { "Carrier Name","Phone","Address","City","ST" },new[] { 160,100,140,90,40 },new[] {
						new[] { "Example Dental Insurance","(555)555-0110","100 Example Way","Exampleton","WA" },
						new[] { "Sample Benefits","(555)555-0131","2 Sample St","Sampleville","WA" } });
					break;
				case "OpenPmsDental.FormQuery":
					DataGridView dataGridView=(DataGridView)FindByName(root,"grid2");
					DataTable table=new DataTable();
					table.Columns.Add("PatNum");
					table.Columns.Add("LName");
					table.Columns.Add("FName");
					table.Columns.Add("HmPhone");
					table.Rows.Add("1","Example","Jane","(555)555-0123");
					table.Rows.Add("2","Sample","Sam","(555)555-0176");
					dataGridView.DataSource=table;
					break;
			}
		}

		private static void FillGrid(GridOD gridOD,string[] arrayHeadings,int[] arrayWidths,string[][] arrayRows) {
			gridOD.BeginUpdate();
			gridOD.Columns.Clear();
			for(int i=0;i<arrayHeadings.Length;i++) {
				gridOD.Columns.Add(new GridColumn(arrayHeadings[i],arrayWidths[i]));
			}
			gridOD.ListGridRows.Clear();
			foreach(string[] arrayCells in arrayRows) {
				gridOD.ListGridRows.Add(new GridRow(arrayCells));
			}
			gridOD.EndUpdate();
		}

		///<summary>The window's picture with the grid's menu opened on row (a right click at column col, the menu's real path) drawn at the click.
		///Null when the grid shows no menu.</summary>
		private static Bitmap DrawWithMenu(Bitmap bitmapWindow,Control root,GridOD gridOD,int row,int col) {
			if(gridOD==null || gridOD.ListGridRows.Count<=row) {
				return null;
			}
			int originY=(int)typeof(GridOD).GetMethod("OriginY",FLAGS).Invoke(gridOD,null);
			int x=gridOD.Columns[col].State.XPos+6;
			int y=originY+gridOD.ListGridRows[row].State.YPos+4;
			MouseEventArgs mouseEventArgs=new MouseEventArgs(MouseButtons.Right,1,x,y,0);
			typeof(Control).GetMethod("OnMouseDown",FLAGS).Invoke(gridOD,new object[] { mouseEventArgs });
			typeof(Control).GetMethod("OnMouseUp",FLAGS).Invoke(gridOD,new object[] { mouseEventArgs });
			ContextMenuStrip contextMenuStrip=gridOD.ContextMenuStrip;
			if(contextMenuStrip==null) {
				return null;
			}
			if(!contextMenuStrip.Visible) {
				contextMenuStrip.Show(gridOD,new Point(x,y));
			}
			Application.DoEvents();
			try {
				using(Bitmap bitmapMenu=new Bitmap(contextMenuStrip.Width,contextMenuStrip.Height,PixelFormat.Format24bppRgb)) {
					contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(0,0,bitmapMenu.Width,bitmapMenu.Height));
					Point pointGrid=GetLocationIn(gridOD,root);
					Point pointMenu=new Point(pointGrid.X+x,pointGrid.Y+y);
					Bitmap bitmap=new Bitmap(Math.Max(bitmapWindow.Width,pointMenu.X+bitmapMenu.Width+4),Math.Max(bitmapWindow.Height,pointMenu.Y+bitmapMenu.Height+4),
						PixelFormat.Format24bppRgb);
					using(Graphics g=Graphics.FromImage(bitmap)) {
						g.Clear(Color.White);
						g.DrawImage(bitmapWindow,0,0,bitmapWindow.Width,bitmapWindow.Height);
						g.DrawImage(bitmapMenu,pointMenu.X,pointMenu.Y,bitmapMenu.Width,bitmapMenu.Height);
					}
					return bitmap;
				}
			}
			finally {
				contextMenuStrip.Close();
			}
		}
		#endregion WinForms

		#region WPF
		private int DrawWpf(string window,string state,float scale,string folder,List<string> listFailed) {
			//The clinic pickers read EasyNoClinics while the XAML is loaded: clinics off reads no clinic cache (SampleData.PrefScope).
			using SampleData.PrefScope prefScope=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.EasyNoClinics.ToString(),"1");
			using SampleData.PrefScope prefScopeSearch=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.PatientSelectSearchMinChars.ToString(),"1");
			using SampleData.PrefScope prefScopePause=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.PatientSelectSearchPauseMs.ToString(),"1");
			using SampleData.PrefScope prefScopeRefresh=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.EnterpriseAllowRefreshWhileTyping.ToString(),"0");
			using SampleData.PrefScope prefScopeInactive=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.PatientSelectShowInactive.ToString(),"0");
			System.Windows.FrameworkElement frameworkElement;
			if(window=="FrmReferralEdit") {
				FrmReferralEdit frmReferralEdit=new FrmReferralEdit(new OpenPmsDentalBusiness.Referral { LName="Example",FName="Pat" });
				SetTextWpf(frmReferralEdit,"textPhone","(555)555-0155");
				SetTextWpf(frmReferralEdit,"textOtherPhone","(555)555-0156");
				frameworkElement=frmReferralEdit;
			}
			else {
				FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
				WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frmPatientSelect.FindName("gridMain");
				grid.BeginUpdate();
				grid.Columns.Clear();
				foreach((string heading,int width) in new[] { ("Last Name",100),("First Name",90),("Hm Phone",100),("Wk Phone",100),("Wireless Ph",100),("Birthdate",80) }) {
					grid.Columns.Add(new WpfControls.UI.GridColumn(heading,width));
				}
				grid.ListGridRows.Clear();
				foreach(string[] arrayCells in new[] { new[] { "Example","Jane","(555)555-0123","(555)555-0147","(555)555-0188","1992-03-04" },
					new[] { "Sample","Sam","(555)555-0176","","","1975-11-20" } })
				{
					WpfControls.UI.GridRow gridRow=new WpfControls.UI.GridRow();
					foreach(string text in arrayCells) {
						gridRow.Cells.Add(new WpfControls.UI.GridCell(text));
					}
					grid.ListGridRows.Add(gridRow);
				}
				grid.EndUpdate();
				frameworkElement=frmPatientSelect;
			}
			AttachWpf(window,frameworkElement,state);
			string suffix="-"+state+"-"+(int)Math.Round(scale*100);
			if(!RenderWpf(frameworkElement,scale,Path.Combine(folder,"c2c-"+window+suffix+".png"))) {
				listFailed.Add(window+": WPF drew nothing in this session (disconnected or locked).");
				return 0;
			}
			int count=1;
			if(window=="FrmPatientSelect") {
				WpfControls.UI.Grid grid=(WpfControls.UI.Grid)((FrmPatientSelect)frameworkElement).FindName("gridMain");
				MethodInfo methodFill=typeof(WpfControls.UI.Grid).GetMethod("FillContextMenu",FLAGS);
				if(methodFill!=null) {
					typeof(WpfControls.UI.Grid).GetField("_mouseDownRow",FLAGS).SetValue(grid,0);
					typeof(WpfControls.UI.Grid).GetField("_mouseDownCol",FLAGS).SetValue(grid,2);
					methodFill.Invoke(grid,null);
					if(grid.ContextMenu!=null && RenderWpf(grid.ContextMenu,scale,Path.Combine(folder,"c2c-"+window+"-menu"+suffix+".png"))) {
						count++;
					}
				}
			}
			return count;
		}

		///<summary>Draws a WPF element without showing it (a hidden HwndSource, Measure, Arrange, RenderTargetBitmap) at scale.</summary>
		private static bool RenderWpf(System.Windows.FrameworkElement frameworkElement,float scale,string path) {
			System.Windows.Size size;
			if(!double.IsNaN(frameworkElement.Width) && !double.IsNaN(frameworkElement.Height)) {
				size=new System.Windows.Size(frameworkElement.Width,frameworkElement.Height);
			}
			else {
				frameworkElement.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
				size=frameworkElement.DesiredSize;
			}
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("C2cGallery",
				(int)Math.Ceiling(size.Width),(int)Math.Ceiling(size.Height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frameworkElement;
				frameworkElement.Measure(size);
				frameworkElement.Arrange(new System.Windows.Rect(0,0,size.Width,size.Height));
				frameworkElement.UpdateLayout();
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				frameworkElement.UpdateLayout();
				double dpi=96*scale;
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(
					(int)Math.Ceiling(size.Width*scale),(int)Math.Ceiling(size.Height*scale),dpi,dpi,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.White,null,new System.Windows.Rect(0,0,size.Width,size.Height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frameworkElement);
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
			using(Bitmap bitmap=new Bitmap(path)) {
				int countDark=0;
				for(int x=0;x<bitmap.Width;x+=2) {
					for(int y=0;y<bitmap.Height;y+=2) {
						Color color=bitmap.GetPixel(x,y);
						if(color.A>200 && color.GetBrightness()<0.5f) {
							countDark++;
						}
					}
				}
				if(countDark>=20) {
					return true;
				}
			}
			File.Delete(path);
			return false;
		}

		private static void SetTextWpf(System.Windows.FrameworkElement frameworkElement,string name,string text) {
			object element=frameworkElement.FindName(name);
			element.GetType().GetProperty("Text").SetValue(element,text);
		}
		#endregion WPF

		#region Helpers
		private static void SetText(Control root,string name,string text) {
			Control control=FindByName(root,name);
			if(control==null) {
				throw new InvalidOperationException(name+" not found");
			}
			control.Text=text;
		}

		internal static Control FindByName(Control root,string name) {
			if(root.Name==name) {
				return root;
			}
			foreach(Control child in root.Controls) {
				Control found=FindByName(child,name);
				if(found!=null) {
					return found;
				}
			}
			return null;
		}

		private static Point GetLocationIn(Control control,Control root) {
			Point point=Point.Empty;
			Control current=control;
			while(current!=null && current!=root) {
				point.Offset(current.Location);
				current=current.Parent;
			}
			return point;
		}
		#endregion Helpers
	}
}

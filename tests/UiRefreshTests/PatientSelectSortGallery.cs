// Select Patient sorted by a column header (docs/specs/patient-select-sort.md; package PATSELECT-SORT): gallery G-PATSELECT-SORT. FrmPatientSelect
// built without a database (as ClickToCallGallery builds it), its grid filled with the default Select Patient columns and synthetic patients, drawn
// at 100% and 150%: in the usual order, sorted by Age ascending and by PatNum descending. The arrow is shown through Grid.SetSortArrow when the
// build has it (reflection), so the same file draws the before pictures on a build without it (no arrow).
// Opt-in: OPMS_PATSELECT_SORT_GALLERY names the folder. Files patselect-sort-<usual|age-asc|patnum-desc>-<100|150>.png. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PatientSelectSortGallery {
		public const string VARIABLE_FOLDER="OPMS_PATSELECT_SORT_GALLERY";

		///<summary>The default Select Patient columns (DisplayFields' defaults, headed by their internal names) and widths.</summary>
		private static readonly (string Heading,int Width)[] _arrayColumns={
			("LastName",75),("First Name",75),("Pref Name",66),("Age",30),("Hm Phone",90),("Wk Phone",90),("PatNum",80),("Status",65),
		};

		///<summary>Synthetic patients: last, first, preferred, age, home phone, work phone, PatNum, status.</summary>
		private static readonly string[][] _arrayPatients={
			new[] { "Example","Jane","","34","(555)555-0123","(555)555-0147","1042","Patient" },
			new[] { "Sample","Sam","Sammy","51","(555)555-0176","","87","Patient" },
			new[] { "Example","Junior","","8","(555)555-0123","","1206","Patient" },
			new[] { "Testcase","Terry","","67","","(555)555-0102","315","Inactive" },
			new[] { "Sample","Ava","","2","(555)555-0176","","1311","NonPatient" },
			new[] { "Fictional","Fran","Fran","","(555)555-0190","","950","Prospective" },
		};

		[TestMethod]
		public void Gallery_PatientSelectSort_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the Select Patient sort gallery.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				foreach(float scale in new[] { 1f,1.5f }) {
					foreach(string state in new[] { "usual","age-asc","patnum-desc" }) {
						try {
							if(Draw(state,scale,folder)) {
								countPictures++;
							}
							else {
								listFailed.Add(state+" "+scale+": WPF drew nothing in this session (disconnected or locked).");
							}
						}
						catch(Exception ex) {
							listFailed.Add(state+" "+scale+": "+ex.GetType().Name+": "+ex.Message);
							File.AppendAllText(Path.Combine(folder,"patselect-sort-failed-detail.txt"),state+" "+scale+Environment.NewLine+ex+Environment.NewLine);
						}
					}
				}
			},TimeSpan.FromMinutes(10));
			File.WriteAllLines(Path.Combine(folder,"patselect-sort-failed.txt"),listFailed);
			Assert.AreEqual(6,countPictures,"Pictures not made: "+string.Join("; ",listFailed));
		}

		private static bool Draw(string state,float scale,string folder) {
			using SampleData.PrefScope prefScope=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.EasyNoClinics.ToString(),"1");
			using SampleData.PrefScope prefScopeSearch=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.PatientSelectSearchMinChars.ToString(),"1");
			using SampleData.PrefScope prefScopePause=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.PatientSelectSearchPauseMs.ToString(),"1");
			using SampleData.PrefScope prefScopeRefresh=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.EnterpriseAllowRefreshWhileTyping.ToString(),"0");
			using SampleData.PrefScope prefScopeInactive=new SampleData.PrefScope(OpenPmsDentalBusiness.PrefName.PatientSelectShowInactive.ToString(),"0");
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frmPatientSelect.FindName("gridMain");
			int columnSorted=-1;
			bool isAscending=true;
			IEnumerable<string[]> rows=_arrayPatients.OrderBy(x => x[0],StringComparer.Ordinal).ThenBy(x => x[1],StringComparer.Ordinal);
			if(state=="age-asc") {
				columnSorted=3;
				rows=_arrayPatients.OrderBy(x => x[3]=="" ? 1 : 0).ThenBy(x => x[3]=="" ? 0 : int.Parse(x[3],System.Globalization.CultureInfo.InvariantCulture));
			}
			else if(state=="patnum-desc") {
				columnSorted=6;
				isAscending=false;
				rows=_arrayPatients.OrderByDescending(x => long.Parse(x[6],System.Globalization.CultureInfo.InvariantCulture));
			}
			grid.BeginUpdate();
			grid.Columns.Clear();
			foreach((string heading,int width) in _arrayColumns) {
				grid.Columns.Add(new WpfControls.UI.GridColumn(heading,width));
			}
			grid.ListGridRows.Clear();
			foreach(string[] arrayCells in rows) {
				WpfControls.UI.GridRow gridRow=new WpfControls.UI.GridRow();
				foreach(string text in arrayCells) {
					gridRow.Cells.Add(new WpfControls.UI.GridCell(text));
				}
				grid.ListGridRows.Add(gridRow);
			}
			grid.EndUpdate();
			MethodInfo? methodArrow=typeof(WpfControls.UI.Grid).GetMethod("SetSortArrow",BindingFlags.Instance|BindingFlags.Public);
			if(methodArrow!=null && columnSorted!=-1) {
				methodArrow.Invoke(grid,new object[] { columnSorted,isAscending });
			}
			string path=Path.Combine(folder,"patselect-sort-"+state+"-"+(int)Math.Round(scale*100)+".png");
			return RenderWpf(frmPatientSelect,scale,path);
		}

		///<summary>Draws a WPF element without showing it (a hidden HwndSource, Measure, Arrange, RenderTargetBitmap) at scale. False when it drew
		///nothing (a disconnected or locked session).</summary>
		private static bool RenderWpf(System.Windows.FrameworkElement frameworkElement,float scale,string path) {
			System.Windows.Size size;
			if(!double.IsNaN(frameworkElement.Width) && !double.IsNaN(frameworkElement.Height)) {
				size=new System.Windows.Size(frameworkElement.Width,frameworkElement.Height);
			}
			else {
				frameworkElement.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
				size=frameworkElement.DesiredSize;
			}
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("PatSelectSortGallery",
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
	}
}

// TOOLBAR-ROWS (docs/specs/toolbar-rows.md): the WPF half of the toolbar-row sweep. Every WPF window (each FrmODBase of WpfControlsOD and
// ImagingCapture) and every WPF module or composite control of WpfControlsOD (a UserControl named Ctrl*: the CRM module, its text box, the eForm
// fill) is built off screen, by its own parameterless constructor where it has one, else bare (FrmODBase's or UserControl's constructor and its
// InitializeComponent), laid out at its own size without drawing, and checked with ToolbarRowWpf: no button alone on a row above content. Its
// visibility is as built (no Load, no data): the run-time states are the galleries' (the CRM's, Workflow's and the front desk windows' layout audits
// in OpenPmsApiTests check the same rule in every state they draw). A finding that stays is a row of Data\sweep-known.tsv with "wpf:" before the
// type's full name; a new one fails, and so does a row no longer found. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;
using UiRefreshTests.ToolbarRows;

namespace UiRefreshTests {
	[TestClass]
	public class ToolbarRowsWpfSweepTests {
		///<summary>The window key of a WPF type in sweep-known.tsv: "wpf:" and its full name.</summary>
		public const string WPF_PREFIX="wpf:";
		///<summary>The size a control without one of its own is laid out at (the CRM module's design size, a module's place in the main window).</summary>
		private const double WIDTH_DEFAULT=1100;
		private const double HEIGHT_DEFAULT=640;

		///<summary>The types the sweep cannot build off screen without their data: InitializeComponent or the constructor reads the database, the
		///clinics (a clinic combo box) or a mount. The CRM's contact and picture windows are drawn in their states by the CRM gallery, whose audit
		///checks the same rule; the others are not checked (docs/specs/toolbar-rows.md, section 7). Where an earlier test of the run has filled the
		///caches they read (the whole suite), some of them build and are checked like the rest.</summary>
		private static readonly string[] _arrayUnbuildable=new[] { "OpenPmsDental.FrmCrmContact","OpenPmsDental.FrmCrmTextPicture",
			"OpenPmsDental.FrmFeeSchedNotes","OpenPmsDental.FrmMountLayoutEdit","OpenPmsDental.FrmPatientSelect","OpenPmsDental.FrmReferralEdit",
			"OpenPmsDental.FrmReferralSelect","OpenPmsDental.FrmTestAllControls" };

		///<summary>The WPF types the sweep builds, by full name.</summary>
		public static List<Type> GetWpfTypes() {
			List<Type> listTypes=new List<Type>();
			foreach(Assembly assembly in new[] { typeof(WpfControls.UI.Button).Assembly,typeof(OpenPmsDental.FrmODBase).Assembly,
				Assembly.Load("ImagingCapture") }.Distinct())
			{
				Type[] arrayTypes;
				try {
					arrayTypes=assembly.GetTypes();
				}
				catch(ReflectionTypeLoadException reflectionTypeLoadException) {
					arrayTypes=reflectionTypeLoadException.Types.Where(x => x!=null).ToArray();
				}
				foreach(Type type in arrayTypes) {
					if(type.IsAbstract || type.ContainsGenericParameters || type==typeof(OpenPmsDental.FrmODBase)) {
						continue;
					}
					bool isFrm=typeof(OpenPmsDental.FrmODBase).IsAssignableFrom(type);
					bool isModule=!isFrm && typeof(System.Windows.Controls.UserControl).IsAssignableFrom(type) && type.Name.StartsWith("Ctrl",StringComparison.Ordinal);
					if(isFrm || isModule) {
						listTypes.Add(type);
					}
				}
			}
			return listTypes.OrderBy(x => x.FullName,StringComparer.Ordinal).ToList();
		}

		///<summary>The type built as the program builds it (its parameterless constructor) where it can be, else bare: the base constructor and each
		///class's own InitializeComponent.</summary>
		public static System.Windows.FrameworkElement Build(Type type) {
			ConstructorInfo constructorInfo=type.GetConstructor(Type.EmptyTypes);
			if(constructorInfo!=null) {
				try {
					return (System.Windows.FrameworkElement)constructorInfo.Invoke(null);
				}
				catch(TargetInvocationException) {
					//Its constructor needs what the sweep does not make (a database, a session): built bare below.
				}
			}
			Type typeBase=typeof(OpenPmsDental.FrmODBase).IsAssignableFrom(type) ? typeof(OpenPmsDental.FrmODBase) : typeof(System.Windows.Controls.UserControl);
			object obj=RuntimeHelpers.GetUninitializedObject(type);
			typeBase.GetConstructor(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null).Invoke(obj,null);
			List<Type> listChain=new List<Type>();
			for(Type t=type;t!=null && t!=typeBase;t=t.BaseType) {
				listChain.Add(t);
			}
			listChain.Reverse();
			foreach(Type t in listChain) {
				MethodInfo methodInfo=t.GetMethod("InitializeComponent",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly,
					null,Type.EmptyTypes,null);
				if(methodInfo!=null && t!=type && !WindowBuilder.ConstructorCalls(t,methodInfo)) {
					continue;
				}
				methodInfo?.Invoke(obj,null);
			}
			return (System.Windows.FrameworkElement)obj;
		}

		public static void LayOut(System.Windows.FrameworkElement frameworkElement) {
			double width=double.IsNaN(frameworkElement.Width) ? WIDTH_DEFAULT : frameworkElement.Width;
			double height=double.IsNaN(frameworkElement.Height) ? HEIGHT_DEFAULT : frameworkElement.Height;
			for(int i=0;i<3;i++) {
				frameworkElement.Measure(new System.Windows.Size(width,height));
				frameworkElement.Arrange(new System.Windows.Rect(0,0,width,height));
				frameworkElement.UpdateLayout();
			}
		}

		///<summary>No WPF window or module has a button alone on a row above its content, but the rows sweep-known.tsv lists with their reasons.</summary>
		[TestMethod]
		public void Sweep_EveryWpfWindow_NoLoneToolbarButton() {
			HashSet<string> hashSetKnown=new HashSet<string>(FinalSweep.ReadKnown().Where(x => x.StartsWith(WPF_PREFIX,StringComparison.Ordinal)),StringComparer.Ordinal);
			List<string> listFindings=new List<string>();
			List<string> listFailed=new List<string>();
			int countBuilt=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				foreach(Type type in GetWpfTypes()) {
					System.Windows.FrameworkElement frameworkElement;
					try {
						frameworkElement=Build(type);
						LayOut(frameworkElement);
					}
					catch(Exception exception) {
						Exception exceptionInner=exception is TargetInvocationException && exception.InnerException!=null ? exception.InnerException : exception;
						listFailed.Add(type.FullName+": "+exceptionInner.GetType().Name+" "+exceptionInner.Message);
						continue;
					}
					listFindings.AddRange(ToolbarRowWpf.Check(frameworkElement).Select(x => WPF_PREFIX+type.FullName+"\t"+x));
					countBuilt++;
				}
			});
			string pathOut=Environment.GetEnvironmentVariable("OPMS_UI_SWEEP_OUT");
			if(!string.IsNullOrEmpty(pathOut)) {
				System.IO.File.WriteAllLines(pathOut+".wpf.tsv",new[] { "window\trule\tkey" }.Concat(listFindings).Concat(listFailed.Select(x => "# failed: "+x)));
			}
			Assert.IsTrue(countBuilt>=170,"The sweep built "+countBuilt+" WPF windows. Failed: "+string.Join("; ",listFailed.Take(20)));
			List<string> listFailedOther=listFailed.Where(x => !_arrayUnbuildable.Contains(x.Split(':')[0])).ToList();
			Assert.AreEqual(0,listFailedOther.Count,"WPF windows the sweep could not build (not in _arrayUnbuildable): "+string.Join("; ",listFailedOther));
			List<string> listNew=listFindings.Where(x => !hashSetKnown.Contains(x)).ToList();
			HashSet<string> hashSetFound=new HashSet<string>(listFindings,StringComparer.Ordinal);
			//A known row of a window that could not be built this time is not gone: it was not looked at.
			HashSet<string> hashSetFailed=new HashSet<string>(listFailed.Select(x => WPF_PREFIX+x.Split(':')[0]),StringComparer.Ordinal);
			List<string> listGone=hashSetKnown.Where(x => !hashSetFound.Contains(x) && !hashSetFailed.Contains(x.Split('\t')[0])).ToList();
			Assert.AreEqual(0,listNew.Count+listGone.Count,"A button alone on a toolbar row (not in sweep-known.tsv):"+Environment.NewLine
				+string.Join(Environment.NewLine,listNew)+Environment.NewLine+"Rows of sweep-known.tsv no longer found:"+Environment.NewLine+string.Join(Environment.NewLine,listGone));
		}

		///<summary>The gallery of the WPF windows TOOLBAR-ROWS changed that no other gallery draws (G-TOOLBAR-ROWS): each type of
		///OPMS_TOOLBAR_ROWS_WINDOWS (full names, comma separated), built and laid out as the sweep builds it, drawn off screen at 100% and 150% into
		///the folder OPMS_TOOLBAR_ROWS_GALLERY names (<type>-<100|150>.png). Opt-in; inconclusive where WPF draws nothing (a locked desktop).</summary>
		[TestMethod]
		public void Gallery_WpfWindows_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_TOOLBAR_ROWS_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_TOOLBAR_ROWS_GALLERY names the folder, OPMS_TOOLBAR_ROWS_WINDOWS the WPF windows.");
			}
			System.IO.Directory.CreateDirectory(folder);
			string[] arrayWindows=(Environment.GetEnvironmentVariable("OPMS_TOOLBAR_ROWS_WINDOWS")??"").Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries);
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				List<Type> listTypes=GetWpfTypes();
				foreach(string window in arrayWindows) {
					Type type=listTypes.Single(x => x.FullName==window.Trim());
					foreach(float scale in new[] { 1f,1.5f }) {
						Render(Build(type),System.IO.Path.Combine(folder,type.Name+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>Draws the element off screen (a hidden HwndSource, RenderTargetBitmap) at the scale, on white.</summary>
		private static void Render(System.Windows.FrameworkElement frameworkElement,string path,float scale) {
			double width=double.IsNaN(frameworkElement.Width) ? WIDTH_DEFAULT : frameworkElement.Width;
			double height=double.IsNaN(frameworkElement.Height) ? HEIGHT_DEFAULT : frameworkElement.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("ToolbarRowsGallery",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			using System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frameworkElement;
				LayOut(frameworkElement);
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(width*scale),
					(int)Math.Ceiling(height*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.White,null,new System.Windows.Rect(0,0,width,height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frameworkElement);
				System.Windows.Media.Imaging.PngBitmapEncoder pngBitmapEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
				pngBitmapEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(renderTargetBitmap));
				using(System.IO.FileStream fileStream=System.IO.File.Create(path)) {
					pngBitmapEncoder.Save(fileStream);
				}
			}
			finally {
				hwndSource.RootVisual=null;
			}
		}

		///<summary>The rule itself, on rows made by hand: a lone button above a list is found; one beside a label, a column of buttons beside nothing, the
		///dialog buttons at the bottom and a button in a row of other buttons are not.</summary>
		[TestMethod]
		public void Rule_FindsTheLoneButton_NotTheRowsColumnsOrDialogButtons() {
			List<RowItem> listLone=new List<RowItem> {
				new RowItem { Name="butRefresh",Left=8,Top=8,Width=75,Height=24,IsButton=true },
				new RowItem { Name="grid",Left=8,Top=40,Width=600,Height=300 },
				new RowItem { Name="butClose",Left=533,Top=348,Width=75,Height=24,IsButton=true },
			};
			CollectionAssert.AreEqual(new[] { "butRefresh" },ToolbarRowRule.FindLone(listLone),"the lone Refresh above the list; Close has nothing below it");
			List<RowItem> listWithLabel=new List<RowItem>(listLone) { new RowItem { Name="labelBanner",Left=91,Top=8,Width=300,Height=24 } };
			Assert.AreEqual(0,ToolbarRowRule.FindLone(listWithLabel).Count,"a label beside it shares its row");
			List<RowItem> listRow=new List<RowItem>(listLone) { new RowItem { Name="butAdd",Left=91,Top=8,Width=75,Height=24,IsButton=true } };
			Assert.AreEqual(0,ToolbarRowRule.FindLone(listRow).Count,"two buttons in the row");
			List<RowItem> listColumn=new List<RowItem>(listLone) { new RowItem { Name="butEdit",Left=8,Top=36,Width=75,Height=24,IsButton=true } };
			listColumn[1]=new RowItem { Name="grid",Left=8,Top=68,Width=600,Height=300 };
			Assert.AreEqual(0,ToolbarRowRule.FindLone(listColumn).Count,"a column of buttons");
			//A header part whose last row is a lone button, over a part with a list: the list is below it, in the window.
			RowContainer rowContainerHeader=new RowContainer { Bounds=new RowItem { Left=0,Top=0,Width=600,Height=210 } };
			rowContainerHeader.ListItems.Add(new RowItem { Name="labelName",Left=8,Top=8,Width=300,Height=27 });
			rowContainerHeader.ListItems.Add(new RowItem { Name="butAddToOpms",Left=8,Top=177,Width=130,Height=24,IsButton=true });
			RowContainer rowContainerHistory=new RowContainer { Bounds=new RowItem { Left=0,Top=210,Width=600,Height=380 } };
			rowContainerHistory.ListItems.Add(new RowItem { Name="gridEntries",Left=8,Top=359,Width=580,Height=150 });
			CollectionAssert.AreEqual(new[] { "butAddToOpms" },ToolbarRowRule.FindLone(new[] { rowContainerHeader,rowContainerHistory }));
			Assert.AreEqual(0,ToolbarRowRule.FindLone(new[] { rowContainerHeader }).Count,"alone, the header's last row has nothing below it");
		}
	}
}

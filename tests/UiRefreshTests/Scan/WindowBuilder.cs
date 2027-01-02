// The tier 1 builder (docs/specs/ui-refresh-plan.md section 5.4, docs/port-notes/UI-0b.md). For a Form or UserControl type it creates an empty
// object, runs only the base constructor (FormODBase, Form or UserControl), then calls InitializeComponent (each class's own, base classes
// first) and, for a FormODBase whose own constructor calls it (SourceIndex), InitializeLayoutManager. The type's own constructor never runs,
// so constructor arguments and the database calls in it do not matter. A FormODBase window is then laid out the way FormODBase.OnLoad does it,
// without a handle or a Show: SetPanelClient, SetScaleMS, the window's bounds, LayoutFormBoundsAndFonts. A UserControl is hosted the way the
// program adds it: in a bare test FormODBase through LayoutManager.AddUnscaled (the preference pages, the setup wizard's pages, ControlImages)
// or LayoutManager.Add (every other UserControl a program window uses), or in a plain test Form when no program window hosts it (the plain
// exes', the graph's). Nothing is shown and no handle is asked for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using ProjectFileTests;
using UiRefreshTests.TextFit;

namespace UiRefreshTests.Scan {
	///<summary>How a type is built (section 5.4).</summary>
	public enum BuildKind {
		///<summary>A FormODBase window whose constructor calls InitializeLayoutManager.</summary>
		LayoutManagerWindow,
		///<summary>A FormODBase window whose constructor never calls it (the five allocator windows of section 5.1): built like a plain form.</summary>
		WindowWithoutLayoutManager,
		///<summary>A Form that is not a FormODBase (the plain exes', the graph's, a few of the program's).</summary>
		PlainWindow,
		///<summary>A UserControl a program window adds with LayoutManager.Add (or creates in its designer).</summary>
		UserControlAdd,
		///<summary>A UserControl a program window adds with LayoutManager.AddUnscaled.</summary>
		UserControlAddUnscaled,
		///<summary>A UserControl no program window hosts: hosted in a plain test Form.</summary>
		UserControlPlain,
	}

	///<summary>One type the scan builds, with how and why.</summary>
	public class ScanType {
		public Type Type;
		public BuildKind Kind;
		///<summary>The assembly's short name.</summary>
		public string Assembly="";
		///<summary>Why the kind was chosen, for the types list.</summary>
		public string Note="";
		///<summary>The window's key in the reports and the bounds record: the type's full name, with "@assembly" when two assemblies have a
		///type of that name (CodeBase and the program each have a MsgBoxCopyPaste).</summary>
		public string WindowKey="";

		public bool IsUnderLayoutManager {
			get { return Kind==BuildKind.LayoutManagerWindow || Kind==BuildKind.UserControlAdd || Kind==BuildKind.UserControlAddUnscaled; }
		}

		public override string ToString() {
			return Type.FullName;
		}
	}

	///<summary>A built window: the form, the control that was built (the form itself, or the hosted UserControl) and its LayoutManagerForms.</summary>
	public class BuiltWindow : IDisposable {
		public ScanType ScanType;
		public Form Form;
		///<summary>The built control: the form, or the hosted UserControl.</summary>
		public Control Root;
		public LayoutManagerForms LayoutManager;
		///<summary>The scale the window is laid out at now.</summary>
		public float Scale=1f;

		///<summary>Lays a LayoutManager window out at a simulated Windows scale, as FormODBase.OnLoad does after a DPI change. Other windows
		///are not scaled by LayoutManager: a plain window (a plain exe's or the graph's Form, or a plain library's UserControl in its test form)
		///has its bounds scaled as Windows' DPI autoscale does on a 150% screen (see ScalePlainBounds); other windows stay as built.</summary>
		public void LayOutAt(float scale) {
			float scaleBefore=Scale;
			Scale=scale;
			if(LayoutManager==null) {
				ScalePlainBounds(scale/scaleBefore);
				return;
			}
			LayoutManager.SetScaleMS(scale);
			FormODBase formODBase=(FormODBase)Form;
			int widthBorder=(int)Math.Round(8+(5*(LayoutManager.GetScaleMS()-1)),MidpointRounding.AwayFromZero);
			int width=LayoutManager.Scale(LayoutManager.SizeClientOriginal.Width)+widthBorder*2;
			int height=LayoutManager.Scale(LayoutManager.SizeClientOriginal.Height)+widthBorder+LayoutManager.GetHeightTitleBar();
			formODBase.Bounds=new Rectangle(formODBase.Left,formODBase.Top,width,height);
			LayoutManager.LayoutFormBoundsAndFonts(formODBase);
			//UI-12 slice 1: Windows keeps a window within its largest track size (the screen and the frame: 1170 px high on the capture machine),
			//so a window taller or wider than that at 150% was laid out and drawn cut. The pictures draw the client panel, not the window: the
			//panel gets its whole scaled size and LayoutManager lays its children out in it, as on a screen large enough for the window.
			Size sizeClient=new Size(LayoutManager.Scale(LayoutManager.SizeClientOriginal.Width),LayoutManager.Scale(LayoutManager.SizeClientOriginal.Height));
			Control panelClient=formODBase.PanelClient;
			if(panelClient!=null && (panelClient.Width<sizeClient.Width || panelClient.Height<sizeClient.Height)) {
				panelClient.Size=new Size(Math.Max(panelClient.Width,sizeClient.Width),Math.Max(panelClient.Height,sizeClient.Height));
				LayoutManager.LayoutControlBoundsAndFonts(panelClient);
			}
		}

		///<summary>UI-12 slice 12 fix round: a plain window has no LayoutManager. On a 150% screen Windows' DPI autoscale (the form's
		///AutoScaleMode) scales its bounds and its fonts; off screen that does not run, so the gallery drew a plain window's fonts at 150%
		///(GridStyleGallery.ScaleFontsAsWindowsDoes) in its 100% bounds, and the plain windows were left out of the 150% galleries. Here the
		///bounds are scaled by the factor (Control.Scale: the form's client size, or the hosted UserControl's size, and every child's location
		///and size, docking and anchoring kept); the fonts stay to the gallery's font pass, as for the program's windows.</summary>
		private void ScalePlainBounds(float factor) {
			if(factor==1f || Root==null || ScanType==null) {
				return;
			}
			if(ScanType.Kind!=BuildKind.PlainWindow && ScanType.Kind!=BuildKind.UserControlPlain) {
				return;
			}
			//UI-12F: the report designer's property pages are shown only in its PropertyDialog, which scales them by the screen's dpi since
			//UI-12F (PropertyDialog.ScaleToDpi). A build without it (main before UI-12F) left them at their 96 dpi bounds, only their fonts
			//growing with the screen (AutoScaleMode None, per-monitor aware): drawn so, as that build shows them.
			if(IsPropertyDialogPage(ScanType.Type) && !PropertyDialogScalesPages(ScanType.Type.Assembly)) {
				return;
			}
			if(Root is Form form) {
				//Windows keeps a window within its largest track size (the screen and the frame); the picture draws the client area at its
				//whole scaled size, as on a screen large enough for the window (as LayOutAt does for the program's client panel).
				form.MaximumSize=Size.Empty;
				Size sizeClient=new Size((int)Math.Round(form.ClientSize.Width*factor),(int)Math.Round(form.ClientSize.Height*factor));
				form.Scale(new SizeF(factor,factor));
				if(form.ClientSize!=sizeClient) {
					form.ClientSize=sizeClient;
				}
				return;
			}
			Size sizeRoot=new Size((int)Math.Round(Root.Width*factor),(int)Math.Round(Root.Height*factor));
			//The UserControl's own Resize handler may need the run-time state the harness does not make (GraphQuantityOverTime's chart area:
			//a NullReferenceException in SetXAxisLabelDensity stopped the scale half way): it is off while the bounds change.
			FieldInfo fieldResize=typeof(Control).GetField("s_resizeEvent",BindingFlags.Static|BindingFlags.NonPublic)
				??typeof(Control).GetField("EventResize",BindingFlags.Static|BindingFlags.NonPublic);
			PropertyInfo propertyEvents=typeof(Component).GetProperty("Events",BindingFlags.Instance|BindingFlags.NonPublic);
			EventHandlerList eventHandlerList=propertyEvents?.GetValue(Root) as EventHandlerList;
			object keyResize=fieldResize?.GetValue(null);
			Delegate delegateResize=(eventHandlerList!=null && keyResize!=null) ? eventHandlerList[keyResize] : null;
			if(delegateResize!=null) {
				eventHandlerList.RemoveHandler(keyResize,delegateResize);
			}
			try {
				Root.Scale(new SizeF(factor,factor));
				Root.Size=sizeRoot;
			}
			finally {
				if(delegateResize!=null) {
					eventHandlerList.AddHandler(keyResize,delegateResize);
				}
			}
			if(Form!=null && Form!=Root && (Form.ClientSize.Width<Root.Right || Form.ClientSize.Height<Root.Bottom)) {
				Form.ClientSize=new Size(Math.Max(Form.ClientSize.Width,Root.Right),Math.Max(Form.ClientSize.Height,Root.Bottom));
			}
		}

		private static HashSet<string> _hashSetPropertyDialogPages;

		///<summary>UI-12F: a UserControl of the report designer that its PropertyDialog hosts as a property page (the classes PropertyDialog.cs
		///creates with "new ...Ctl(": ReportCtl, StyleTextCtl, ChartAxisCtl and the others).</summary>
		public static bool IsPropertyDialogPage(Type type) {
			if(type==null || type.Namespace!="fyiReporting.RdlDesign" || !typeof(UserControl).IsAssignableFrom(type)) {
				return false;
			}
			if(_hashSetPropertyDialogPages==null) {
				string path=Path.Combine(RepoPaths.Root(),"RdlDesign","PropertyDialog.cs");
				string text=File.Exists(path) ? File.ReadAllText(path) : "";
				_hashSetPropertyDialogPages=new HashSet<string>(Regex.Matches(text,@"\bnew\s+(\w+Ctl)\s*\(").Cast<Match>().Select(x => x.Groups[1].Value));
			}
			return _hashSetPropertyDialogPages.Contains(type.Name);
		}

		///<summary>UI-12F: whether the build's PropertyDialog scales its pages by the screen's dpi (it has ScaleToDpi).</summary>
		public static bool PropertyDialogScalesPages(Assembly assembly) {
			Type typeDialog=assembly?.GetType("fyiReporting.RdlDesign.PropertyDialog");
			return typeDialog?.GetMethod("ScaleToDpi",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)!=null;
		}

		public void Dispose() {
			try {
				Form?.Dispose();
			}
			catch(Exception) {
				//A window built without its own constructor may fail in its own Dispose; the scan goes on.
			}
			if(Root!=null && Root!=Form) {
				try {
					Root.Dispose();
				}
				catch(Exception) {
				}
			}
		}
	}

	public static class WindowBuilder {
		///<summary>UI-12 slice 8 fix round: when set, runs on a LayoutManager window after its InitializeComponent and before
		///InitializeLayoutManager, where a constructor makes controls in code (FormInsHistSetup's AddCategoryRows), for a gallery state
		///(FitGallery.FillSampleCache sets it, ClearSampleCache clears it). Null for every other build.</summary>
		public static Action<FormODBase> ActionBeforeLayoutManager;
		///<summary>The program's libraries whose windows and UserControls the scan builds, loaded by name from this test's folder (the program
		///references them), else from their own build folder.</summary>
		public static readonly string[] ArrayProgramAssemblies=new string[] { "OpenPmsDental","OpenPmsDentalBusiness","CodeBase","SparksToothChart",
			"OpenPmsDentalGraph","RdlViewer","ODR","WpfControlsOD" };
		///<summary>The plain exes, read from their own build folders: project folder and assembly name. Their UserControls are never under
		///LayoutManager.</summary>
		public static readonly string[][] ArrayPlainExes=new string[][] {
			new string[] { "DatabaseIntegrityCheck","DatabaseIntegrityCheck" },
			new string[] { "DocumentationBuilder","DocumentationBuilder" },
			new string[] { "MySQLManager","MySQLManager" },
			new string[] { "OpenPmsDentalDbSettings","OpenPmsDentalDbSettings" },
			new string[] { "OpenPmsDentalHL7","OpenPmsDentalHL7" },
			new string[] { "RdlDesign","RdlDesigner" },
			new string[] { "ServiceManager","ServiceManager" },
			new string[] { "UpdateFileCopier","UpdateFileCopier" },
			new string[] { "xCrudGenerator","CrudGenerator" },
		};
		///<summary>Libraries whose UserControls are hosted by plain forms only (section 5.1: the 12 graph UserControls).</summary>
		public static readonly string[] ArrayPlainLibraries=new string[] { "OpenPmsDentalGraph" };
		///<summary>Not built: the 32-bit helper (OpenPmsDentalHelper32) cannot load in this 64-bit process.</summary>
		public const string NOTE_HELPER32="OpenPmsDentalHelper32 is a 32-bit process (decision 23); its forms cannot load in the 64-bit test process.";

		#region The types
		///<summary>Every Form and UserControl type of the program's libraries and the plain exes, with how it is built. A plain exe that is not
		///built follows BuildOutput's rule.</summary>
		public static List<ScanType> GetScanTypes() {
			SourceIndex sourceIndex=SourceIndex.Get();
			HashSet<Type> setAddUnscaled=GetAddUnscaledTypes();
			List<ScanType> listScanTypes=new List<ScanType>();
			foreach(string name in ArrayProgramAssemblies) {
				Assembly assembly=LoadProgramAssembly(name);
				bool isPlainLibrary=ArrayPlainLibraries.Contains(name);
				listScanTypes.AddRange(GetScanTypes(assembly,sourceIndex,setAddUnscaled,isProgram:name=="OpenPmsDental",isPlain:isPlainLibrary));
			}
			foreach(string[] arrayExe in ArrayPlainExes) {
				Assembly assembly=LoadPlainExe(arrayExe[0],arrayExe[1]);
				listScanTypes.AddRange(GetScanTypes(assembly,sourceIndex,setAddUnscaled,isProgram:false,isPlain:true));
			}
			foreach(IGrouping<string,ScanType> group in listScanTypes.GroupBy(x => x.Type.FullName)) {
				foreach(ScanType scanType in group) {
					scanType.WindowKey=group.Count()==1 ? scanType.Type.FullName : scanType.Type.FullName+"@"+scanType.Assembly;
				}
			}
			return listScanTypes.OrderBy(x => x.Assembly,StringComparer.Ordinal).ThenBy(x => x.Type.FullName,StringComparer.Ordinal).ToList();
		}

		private static IEnumerable<Type> GetLoadableTypes(Assembly assembly) {
			try {
				return assembly.GetTypes();
			}
			catch(ReflectionTypeLoadException reflectionTypeLoadException) {
				return reflectionTypeLoadException.Types.Where(x => x!=null);
			}
		}

		private static List<ScanType> GetScanTypes(Assembly assembly,SourceIndex sourceIndex,HashSet<Type> setAddUnscaled,bool isProgram,bool isPlain) {
			List<ScanType> listScanTypes=new List<ScanType>();
			string nameAssembly=assembly.GetName().Name;
			foreach(Type type in GetLoadableTypes(assembly)) {
				if(type.IsAbstract || type.ContainsGenericParameters || type.IsNested && type.Name.Contains("<")) {
					continue;
				}
				if(type==typeof(FormODBase)) {
					continue;
				}
				bool isForm=typeof(Form).IsAssignableFrom(type);
				bool isUserControl=typeof(UserControl).IsAssignableFrom(type);
				if(!isForm && !isUserControl) {
					continue;
				}
				ScanType scanType=new ScanType { Type=type,Assembly=nameAssembly };
				if(typeof(FormODBase).IsAssignableFrom(type)) {
					bool? calls=CallsInitializeLayoutManager(type,sourceIndex);
					if(calls==false) {
						scanType.Kind=BuildKind.WindowWithoutLayoutManager;
						scanType.Note="its constructor does not call InitializeLayoutManager";
					}
					else {
						scanType.Kind=BuildKind.LayoutManagerWindow;
						scanType.Note=calls==true ? "" : "no constructor in the source; built with InitializeLayoutManager";
					}
				}
				else if(isForm) {
					scanType.Kind=BuildKind.PlainWindow;
				}
				else if(setAddUnscaled.Contains(type)) {
					scanType.Kind=BuildKind.UserControlAddUnscaled;
				}
				else if(isPlain) {
					scanType.Kind=BuildKind.UserControlPlain;
					scanType.Note="not hosted by a program window";
				}
				else if(isProgram || sourceIndex.SetNewInProgram.Contains(type.Name)) {
					scanType.Kind=BuildKind.UserControlAdd;
				}
				else {
					scanType.Kind=BuildKind.UserControlPlain;
					scanType.Note="no program window creates it";
				}
				listScanTypes.Add(scanType);
			}
			return listScanTypes;
		}

		///<summary>True, false or null (no constructor in the source) for the type, else for its nearest base class with a constructor in the
		///source, up to FormODBase: an implicit constructor runs its base class's.</summary>
		public static bool? CallsInitializeLayoutManager(Type type,SourceIndex sourceIndex) {
			for(Type t=type;t!=null && t!=typeof(FormODBase);t=t.BaseType) {
				bool? calls=sourceIndex.CallsInitializeLayoutManager(t.FullName);
				if(calls.HasValue) {
					return calls;
				}
			}
			return null;
		}

		///<summary>The UserControls the program adds with LayoutManager.AddUnscaled (a grep of AddUnscaled on main): the preference pages
		///(FormPreferences' UserControl fields), the setup wizard's pages (SetupWizControl and its subclasses) and ControlImages.</summary>
		public static HashSet<Type> GetAddUnscaledTypes() {
			HashSet<Type> setTypes=new HashSet<Type>();
			Assembly assembly=typeof(FormODBase).Assembly;
			foreach(FieldInfo fieldInfo in typeof(FormPreferences).GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly)) {
				if(typeof(UserControl).IsAssignableFrom(fieldInfo.FieldType)) {
					setTypes.Add(fieldInfo.FieldType);
				}
			}
			Type typeSetupWiz=typeof(OpenPmsDental.User_Controls.SetupWizard.SetupWizControl);
			foreach(Type type in GetLoadableTypes(assembly)) {
				if(typeSetupWiz.IsAssignableFrom(type)) {
					setTypes.Add(type);
				}
			}
			setTypes.Add(typeof(ControlImages));
			return setTypes;
		}

		///<summary>A program library by name (this test's folder), else from its project's build folder.</summary>
		public static Assembly LoadProgramAssembly(string name) {
			try {
				return Assembly.Load(new AssemblyName(name));
			}
			catch(FileNotFoundException) {
			}
			string folderProject=name=="ODR" ? "ODR" : name;
			return LoadFromBuildFolder(folderProject,name);
		}

		public static Assembly LoadPlainExe(string folderProject,string nameAssembly) {
			List<string> listNotBuilt=ArrayPlainExes.Where(x => !File.Exists(GetBuiltPath(x[0],x[1]))).Select(x => x[0]).ToList();
			if(listNotBuilt.Count>0) {//never skipped: the checks of every window would be left out without a word
				Assert.Fail("The windows can't all be checked. Build these first: "+string.Join(", ",listNotBuilt)+" (Debug, x64), or the whole solution filter.");
			}
			return LoadFromBuildFolder(folderProject,nameAssembly);
		}

		///<summary>assembly.dll in folderProject\bin\{this configuration}, else in any configuration; where it would be when it is not built.</summary>
		private static string GetBuiltPath(string folderProject,string nameAssembly) {
			string folderBin=Path.Combine(RepoPaths.Root(),folderProject,"bin");
			string configuration=new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).Name;
			string path=Path.Combine(folderBin,configuration,nameAssembly+".dll");
			if(!File.Exists(path) && Directory.Exists(folderBin)) {
				path=Directory.EnumerateFiles(folderBin,nameAssembly+".dll",SearchOption.AllDirectories).FirstOrDefault()??path;
			}
			return path;
		}

		///<summary>The assembly at GetBuiltPath; BuildOutput's rule when it is not built.</summary>
		public static Assembly LoadFromBuildFolder(string folderProject,string nameAssembly) {
			string path=GetBuiltPath(folderProject,nameAssembly);
			if(!File.Exists(path)) {
				BuildOutput.NotBuilt(nameAssembly+".dll is not built ("+path+"). Build the whole solution filter (x64) first.");
			}
			return Assembly.LoadFrom(path);
		}
		#endregion The types

		#region Build
		///<summary>Builds the type as section 5.4 says and lays it out at 100%. Throws what building throws (TargetInvocationException unwrapped).</summary>
		public static BuiltWindow Build(ScanType scanType) {
			BuiltWindow builtWindow=new BuiltWindow();
			builtWindow.ScanType=scanType;
			try {
				switch(scanType.Kind) {
					case BuildKind.LayoutManagerWindow:
						FormODBase formODBase;
						if(IsBuiltByItsFactory(scanType.Type)) {
							//UI-12 slice 14: its controls are made in its constructor, which calls InitializeLayoutManager itself.
							formODBase=_dictBuiltByFactory[scanType.Type.FullName]();
							builtWindow.Form=formODBase;
							builtWindow.Root=formODBase;
							builtWindow.LayoutManager=GetLayoutManager(formODBase);
							SetPanelClientAsOnLoad(formODBase,builtWindow.LayoutManager);
							builtWindow.LayOutAt(1f);
							break;
						}
						//UI-12 slice 13: the preferences an InitializeComponent reads, and the sample objects seven windows' handlers read (Scan\SampleData).
						using(SampleData.PrefsForInitializeComponent(scanType.Type)) {
							formODBase=(FormODBase)CreateBare(scanType.Type,typeof(FormODBase));
							builtWindow.Form=formODBase;
							builtWindow.Root=formODBase;
							MarkContentAsTheConstructorDoes(formODBase);
							SampleData.BeforeLayoutManager(formODBase);
						}
						ActionBeforeLayoutManager?.Invoke(formODBase);
						InvokeNonPublic(formODBase,typeof(FormODBase),"InitializeLayoutManager",new object[] { false,false });
						builtWindow.LayoutManager=GetLayoutManager(formODBase);
						SetPanelClientAsOnLoad(formODBase,builtWindow.LayoutManager);
						builtWindow.LayOutAt(1f);
						break;
					case BuildKind.WindowWithoutLayoutManager:
						builtWindow.Form=(Form)CreateBare(scanType.Type,typeof(FormODBase));
						builtWindow.Root=builtWindow.Form;
						break;
					case BuildKind.PlainWindow:
						if(IsBuiltByItsConstructor(scanType.Type)) {
							//UI-PLAIN fix round: its controls are made in its constructor, which calls Attach itself.
							builtWindow.Form=CreateByItsConstructor(scanType.Type);
							builtWindow.Root=builtWindow.Form;
							break;
						}
						builtWindow.Form=(Form)CreateBare(scanType.Type,typeof(Form));
						builtWindow.Root=builtWindow.Form;
						AttachPlainLookAsTheConstructorDoes(builtWindow.Form);
						break;
					case BuildKind.UserControlAdd:
					case BuildKind.UserControlAddUnscaled:
						UserControl userControl=(UserControl)CreateBare(scanType.Type,typeof(UserControl));
						builtWindow.Root=userControl;
						HostInFormODBase(builtWindow,userControl,isUnscaled:scanType.Kind==BuildKind.UserControlAddUnscaled);
						break;
					case BuildKind.UserControlPlain:
						UserControl userControlPlain=(UserControl)CreateBare(scanType.Type,typeof(UserControl));
						builtWindow.Root=userControlPlain;
						Form formPlain=new Form();
						formPlain.ClientSize=userControlPlain.Size;
						builtWindow.Form=formPlain;
						SampleData.BeforePlainHost(userControlPlain);//UI-12 slice 15: DataSetRowsCtl's VisibleChanged
						formPlain.Controls.Add(userControlPlain);
						//UI-PLAIN: the plain windows that host these controls (the graph's dashboard dialogs) and the program's windows give them the
						//look; the test form does what a plain host's constructor does. UI-PLAIN-2: with the control's own library's copy of the look
						//when it compiles CodeBase's UI files in (RdlDesign: its PropertyDialog hosts the property pages and attaches its copy).
						AttachPlainLookOfAssembly(formPlain,userControlPlain.GetType().Assembly);
						break;
				}
			}
			catch(Exception) {
				builtWindow.Dispose();
				throw;
			}
			return builtWindow;
		}

		///<summary>UI-PLAIN fix round: the plain windows that have no InitializeComponent and make their controls in their constructor
		///(OpenPmsDentalDbSettings' two windows), with the synthetic arguments the builder passes: their constructors only keep them and build the
		///controls (no file, database or network; FormDbSettings reads its file in Load, which the builder does not raise).</summary>
		private static readonly Dictionary<string,object[]> _dictBuiltByConstructor=new Dictionary<string,object[]> {
			{ "OpenPmsDentalDbSettings.FormDbSettings",new object[] { "",null,null } },
			{ "OpenPmsDentalDbSettings.FormSecretPrompt",new object[] { "Password of the client certificate file:" } },
			//UI-PLAIN-2 fix round: the report designer's main window with what its constructor builds after InitializeComponent (the menus, the
			//toolbar panel with its buttons and tab strip, the status strip, the MDI area); not mono. It reads designerstate.xml next to the test
			//host if there is one and opens no file.
			{ "fyiReporting.RdlDesign.RdlDesigner",new object[] { false } },
			//UI-11-final: the report viewer library's two dialogs, whose constructors take the look from the host (RdlViewer.ActionAttachLook).
			{ "fyiReporting.RdlViewer.DialogMessages",new object[] { new System.Collections.ArrayList { "A synthetic message of the report." } } },
			{ "fyiReporting.RdlViewer.DataSourcePassword",new object[0] },
			//UI-11-final fix round: the program's message box, whose own InitializeComponent is empty; its base constructor
			//(CodeBase.MsgBoxCopyPaste) makes the text box and buttons and attaches the look. No database or files.
			{ "OpenPmsDental.MsgBoxCopyPaste",new object[] { "A synthetic message." } },
		};

		///<summary>True while the gallery (FitGallery) and PlainLookTests build: the windows of _dictBuiltByConstructor are made by their
		///constructor. Off, the scans build them as before (InitializeComponent, which they do not have: an empty window), so the recorded
		///scans do not change.</summary>
		public static bool IsBuildingByConstructor;

		///<summary>True for a plain window the builder makes with its own constructor (_dictBuiltByConstructor, IsBuildingByConstructor).</summary>
		public static bool IsBuiltByItsConstructor(Type type) {
			return IsBuildingByConstructor && _dictBuiltByConstructor.ContainsKey(type.FullName);
		}

		///<summary>UI-12 slice 14: the program's windows that make their controls in code (no InitializeComponent; the imaging upgrades), made by
		///their constructor with synthetic arguments while IsBuildingByConstructor is set (the gallery, the sweep and GridRulesTests): a made-up
		///camera with no device, the Universal tooth numbers with no tooth picked, the adjustments window with no image. Their constructors build
		///the controls and call InitializeLayoutManager; nothing reads the database or a device before Load, which the builder does not raise.</summary>
		private static readonly Dictionary<string,Func<FormODBase>> _dictBuiltByFactory=new Dictionary<string,Func<FormODBase>> {
			{ "OpenPmsDental.FormCameraSettings",() => new FormCameraSettings(new List<ImagingCapture.Uvc.UvcDeviceInfo>(),null,null,false,
				new ImagingCapture.Camera.CameraConfig(),new ImagingCapture.Photo.PhotoSessionConfig { IsFreezeFirst=true,VideoLimitSeconds=90 },
				new List<string> { "Camera button: still pin (learned).","Foot pedal: F8 takes a photo." },0,(Func<ImagingCapture.UI.CaptureLearnMode,List<string>>)null) },
			{ "OpenPmsDental.FormToothPicker",() => new FormToothPicker("",null,OpenPmsDentalBusiness.ToothNumberingNomenclature.Universal) },
			//SCRIBE-2b: a dictated line's surfaces, and the question before a patient with dictated lines is left.
			{ "OpenPmsDental.FormSurfacePicker",() => new FormSurfacePicker("MO","3",OpenPmsDentalBusiness.ToothNumberingNomenclature.Universal) },
			{ "OpenPmsDental.FormDictationLeave",() => new FormDictationLeave(OpenPmsDentalBusiness.Api.Speech.ObservationTexts.GetLeaveQuestion("Alex Example",7,5,
				isAnythingLost:true),"Stay with This Patient",canAdd:true) },
			{ "OpenPmsDental.FormImageEnhance",() => new FormImageEnhance() },
			//CRM-3a: the softphone's windows, on a service with no settings file and no library (off; nothing is loaded or started).
			{ "OpenPmsDental.FormSoftphoneSettings",() => new FormSoftphoneSettings(CreateSoftphoneServiceOff()) },
			{ "OpenPmsDental.FormSoftphone",() => new FormSoftphone(CreateSoftphoneServiceOff()) },
			{ "OpenPmsDental.FormSoftphoneIncoming",() => new FormSoftphoneIncoming(CreateSoftphoneServiceOff(),new OpenPmsDentalBusiness.Softphone.SoftphoneCall(0,
				OpenPmsDentalBusiness.Softphone.SoftphoneCallDirection.Incoming,OpenPmsDentalBusiness.Softphone.SoftphoneCallStatus.RingingHere,"5550142","Jane Example",false,180,"",0,
				new DateTime(2026,11,29,9,0,0,DateTimeKind.Utc),DateTime.MinValue,DateTime.MinValue)) },
		};

		///<summary>CRM-3a: a softphone service that is off: settings and audio files that do not exist, no library (loading it throws).</summary>
		private static OpenPmsDentalBusiness.Softphone.SoftphoneService CreateSoftphoneServiceOff() {
			string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"softphone-window-builder-not-there");
			return new OpenPmsDentalBusiness.Softphone.SoftphoneService(System.IO.Path.Combine(folder,"softphone.xml"),System.IO.Path.Combine(folder,"softphone-audio.xml"),
				() => System.IO.Path.Combine(folder,"opms_sip.dll"),x => throw new System.IO.FileNotFoundException("No softphone library in the window builder."),null);
		}

		///<summary>UI-12 slice 14: true for a program window the builder makes with its own constructor (_dictBuiltByFactory).</summary>
		public static bool IsBuiltByItsFactory(Type type) {
			return IsBuildingByConstructor && _dictBuiltByFactory.ContainsKey(type.FullName);
		}

		///<summary>The window made by its public constructor with the synthetic arguments of _dictBuiltByConstructor.</summary>
		public static Form CreateByItsConstructor(Type type) {
			object[] arrayArgs=_dictBuiltByConstructor[type.FullName];
			if(type.Assembly.GetName().Name=="RdlViewer") {
				//UI-11-final: the hook the program sets once its looks have their scale (any FormODBase or LayoutManagerForms does).
				LayoutManagerForms.SetLooksScale();
			}
			ConstructorInfo constructorInfo=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public).First(x => x.GetParameters().Length==arrayArgs.Length);
			try {
				return (Form)constructorInfo.Invoke(arrayArgs);
			}
			catch(TargetInvocationException targetInvocationException) {
				throw Unwrap(targetInvocationException);
			}
		}

		///<summary>UI-PLAIN: the builder runs a plain window's InitializeComponent, not its constructor; when the window's own constructor calls
		///CodeBase.UiPlainWindow.Attach (its IL), the builder calls it too, as it calls InitializeLayoutManager for a program window. A plain
		///window whose constructor does not call it is built without the look (and fails PlainLookTests). UpdateFileCopier references no CodeBase
		///and compiles the looks in as linked files: its window calls its own copy, which the builder calls then (off with the gallery's
		///UiLooks.IsOffForGallery too).</summary>
		public static bool AttachPlainLookAsTheConstructorDoes(Form form) {
			Type typePlainWindow=form.GetType().Assembly.GetType(typeof(CodeBase.UiPlainWindow).FullName)??typeof(CodeBase.UiPlainWindow);
			MethodInfo methodInfoAttach=typePlainWindow.GetMethod(nameof(CodeBase.UiPlainWindow.Attach),new Type[] { typeof(Form) });
			if(methodInfoAttach==null || !ConstructorCalls(form.GetType(),methodInfoAttach)) {
				return false;
			}
			if(CodeBase.UiLooks.IsOffForGallery) {
				return true;
			}
			methodInfoAttach.Invoke(null,new object[] { form });
			return true;
		}

		///<summary>UI-PLAIN-2: UiPlainWindow.Attach on the form from the assembly's own copy of CodeBase's UI files (RdlDesign, UpdateFileCopier),
		///else CodeBase's. Nothing while the gallery draws without the looks (UiLooks.IsOffForGallery: the copy has its own switch).</summary>
		public static void AttachPlainLookOfAssembly(Form form,Assembly assembly) {
			if(CodeBase.UiLooks.IsOffForGallery) {
				return;
			}
			Type typePlainWindow=assembly.GetType(typeof(CodeBase.UiPlainWindow).FullName)??typeof(CodeBase.UiPlainWindow);
			typePlainWindow.GetMethod(nameof(CodeBase.UiPlainWindow.Attach),new Type[] { typeof(Form) }).Invoke(null,new object[] { form });
		}

		///<summary>Hosts a UserControl in a bare test FormODBase the way the program adds it, and lays it out at 100%.</summary>
		public static void HostInFormODBase(BuiltWindow builtWindow,UserControl userControl,bool isUnscaled) {
			HostFormOD hostFormOD=new HostFormOD(userControl.Size);
			builtWindow.Form=hostFormOD;
			LayoutManagerForms layoutManager=hostFormOD.GetLayoutManager();
			builtWindow.LayoutManager=layoutManager;
			SetPanelClientAsOnLoad(hostFormOD,layoutManager);
			userControl.Location=new Point(0,0);
			IDisposable disposableSample=SampleData.BeforeHosting(userControl);//UI-12 slice 14: the controls' sample data
			if(isUnscaled) {
				//FormPreferences.FillUserControls and FormSetupWizardProgress dock each page to fill before AddUnscaled.
				userControl.Dock=DockStyle.Fill;
				layoutManager.AddUnscaled(userControl,hostFormOD.PanelClient);
			}
			else {
				layoutManager.Add(userControl,hostFormOD.PanelClient);
			}
			disposableSample?.Dispose();
			layoutManager.LayoutControlBoundsAndFonts(hostFormOD.PanelClient);
			builtWindow.LayOutAt(1f);
			SampleData.AfterHosting(userControl);//UI-12 slice 14
		}

		///<summary>A FormODBase window made by its own constructor (a test window), laid out at 100% the way FormODBase.OnLoad does it, without
		///a Show.</summary>
		public static BuiltWindow LoadWithoutShow(FormODBase formODBase,LayoutManagerForms layoutManager) {
			BuiltWindow builtWindow=new BuiltWindow();
			builtWindow.ScanType=new ScanType { Type=formODBase.GetType(),Kind=BuildKind.LayoutManagerWindow,Assembly=formODBase.GetType().Assembly.GetName().Name,
				WindowKey=formODBase.GetType().FullName };
			builtWindow.Form=formODBase;
			builtWindow.Root=formODBase;
			builtWindow.LayoutManager=layoutManager;
			SetPanelClientAsOnLoad(formODBase,layoutManager);
			builtWindow.LayOutAt(1f);
			return builtWindow;
		}

		///<summary>The marks the three document windows set in their own constructor (UI-2a-1), which the builder skips: their content panel
		///(TextFitFontSwap.ArrayContentPanels) is marked before InitializeLayoutManager, so the token override's mapping leaves it alone as in the
		///program.</summary>
		private static void MarkContentAsTheConstructorDoes(FormODBase formODBase) {
			foreach(string[] arrayPanel in TextFitFontSwap.ArrayContentPanels) {
				if(formODBase.GetType().Name!=arrayPanel[0]) {
					continue;
				}
				FieldInfo fieldInfo=formODBase.GetType().GetField(arrayPanel[1],BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
				if(fieldInfo?.GetValue(formODBase) is Control control) {
					LayoutManagerForms.MarkContent(control);
				}
			}
		}

		///<summary>FormODBase.OnLoad's SetPanelClient for a window that is not maximized (a maximized one got it in InitializeLayoutManager).</summary>
		private static void SetPanelClientAsOnLoad(FormODBase formODBase,LayoutManagerForms layoutManager) {
			if(formODBase.PanelClient==null || formODBase.PanelBorders==null) {
				layoutManager.SetPanelClient(formODBase);
			}
		}

		public static LayoutManagerForms GetLayoutManager(FormODBase formODBase) {
			FieldInfo fieldInfo=typeof(FormODBase).GetField("LayoutManager",BindingFlags.Instance|BindingFlags.NonPublic);
			return (LayoutManagerForms)fieldInfo.GetValue(formODBase);
		}

		///<summary>An empty object of type, with only typeBase's constructor run (and the ones it chains to), then each class's own
		///InitializeComponent from typeBase down to type: type's always (its constructor, which calls it, does not run), a base class's only when
		///that class's own constructor calls it, as in the program (UI-12 slice 2 continuation: SetupWizControl has a designer but no constructor,
		///so its title and description labels never exist in the setup wizard's pages).</summary>
		public static object CreateBare(Type type,Type typeBase) {
			object obj=RuntimeHelpers.GetUninitializedObject(type);
			ConstructorInfo constructorInfo=typeBase.GetConstructor(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null);
			try {
				constructorInfo.Invoke(obj,null);
				//UI-12 slice 16: the field initializers three shared controls' InitializeComponent handlers read (Scan\SampleData).
				SampleData.BeforeInitializeComponent(obj);
				List<Type> listChain=new List<Type>();
				for(Type t=type;t!=null && t!=typeBase;t=t.BaseType) {
					listChain.Add(t);
				}
				listChain.Reverse();
				foreach(Type t in listChain) {
					MethodInfo methodInfo=t.GetMethod("InitializeComponent",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly,
						null,Type.EmptyTypes,null);
					if(methodInfo!=null && t!=type && !ConstructorCalls(t,methodInfo)) {
						continue;
					}
					methodInfo?.Invoke(obj,null);
				}
				SampleData.AfterInitializeComponent(obj);//UI-12 slice 16 fix round: a handler InitializeComponent attaches that reads what the builder skips
			}
			catch(TargetInvocationException targetInvocationException) {
				(obj as IDisposable)?.Dispose();
				throw Unwrap(targetInvocationException);
			}
			catch(Exception) {
				(obj as IDisposable)?.Dispose();
				throw;
			}
			return obj;
		}

		///<summary>True when one of type's own instance constructors calls methodInfo directly (a call or callvirt in its IL whose token resolves
		///to it).</summary>
		public static bool ConstructorCalls(Type type,MethodInfo methodInfo) {
			foreach(ConstructorInfo constructorInfo in type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)) {
				byte[] arrayIL=constructorInfo.GetMethodBody()?.GetILAsByteArray();
				if(arrayIL==null) {
					continue;
				}
				for(int i=0;i+4<arrayIL.Length;i++) {
					if(arrayIL[i]!=0x28 && arrayIL[i]!=0x6F) {//call, callvirt
						continue;
					}
					int token=BitConverter.ToInt32(arrayIL,i+1);
					try {
						if(type.Module.ResolveMethod(token)==methodInfo) {
							return true;
						}
					}
					catch(ArgumentException) {
					}
				}
			}
			return false;
		}

		private static void InvokeNonPublic(object obj,Type type,string name,object[] arrayArgs) {
			MethodInfo methodInfo=type.GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
			try {
				methodInfo.Invoke(obj,arrayArgs);
			}
			catch(TargetInvocationException targetInvocationException) {
				throw Unwrap(targetInvocationException);
			}
		}

		private static Exception Unwrap(TargetInvocationException targetInvocationException) {
			Exception exception=targetInvocationException;
			while(exception is TargetInvocationException && exception.InnerException!=null) {
				exception=exception.InnerException;
			}
			return exception;
		}

		///<summary>True when the type has an InitializeComponent of its own or in a base class below typeBase (designer code to scan).</summary>
		public static bool HasDesignerCode(Type type) {
			for(Type t=type;t!=null && t!=typeof(FormODBase) && t!=typeof(Form) && t!=typeof(UserControl);t=t.BaseType) {
				if(t.GetMethod("InitializeComponent",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly,null,Type.EmptyTypes,null)!=null) {
					return true;
				}
			}
			return false;
		}
		#endregion Build
	}

	///<summary>The bare test FormODBase that hosts a UserControl (section 5.4): its client size is the control's, and it calls
	///InitializeLayoutManager in its constructor like every program window.</summary>
	public class HostFormOD : FormODBase {
		public HostFormOD(Size sizeClient) {
			Name="HostFormOD";
			ClientSize=sizeClient;
			InitializeLayoutManager();
		}

		public LayoutManagerForms GetLayoutManager() {
			return LayoutManager;
		}
	}
}

// DASH-THEME (docs/specs/dash-theme.md): every window the shipped program shows has the program's look. A window is a FormODBase, or its
// constructor (or the method that makes it, for a window made inline with new Form()) attaches the plain windows' look
// (UiPlainWindow.Attach; ImagingDeviceManager's CaptureWindowLook.Attach, which the program points at it). A window that has none is listed
// below with the reason; a new window that has none fails here. PlainLookTests checks the plain exes and the graph library the same way,
// and draws them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalGraph;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ThemeCoverageTests {
		///<summary>The program's assemblies that show windows, loaded with the program (tools/Build-Release.ps1 ships them). The plain exes, the
		///report designer and the 32-bit helper are separate processes: PlainLookTests checks the exes and ODR (the reports' code module, loaded
		///by file); the helper's one window (the Topaz signing window) is checked from its source below.</summary>
		private static readonly string[] _arrayAssemblies=new string[] { "OpenPmsDental","CodeBase","WpfControlsOD","OpenPmsDentalGraph","RdlViewer",
			"ImagingDeviceManager" };

		///<summary>Form types that are not windows in the program's look, each with the reason. Keep it short: a window staff see is themed.</summary>
		private static readonly Dictionary<string,string> _dictExceptions=new Dictionary<string,string> {
			{ "CodeBase.FormProgressBase","the progress windows' base class: its two windows (FormProgress, FormProgressExtended) call Attach" },
			{ "OpenPmsDental.FormSplash","the start-up picture: a borderless image of the program's name, no controls" },
			{ "OpenPmsDental.FormSnap","never shown (FormODBase returns before showing it: the snap preview is hidden)" },
			{ "OpenPmsDental.ModuleSwitchBlurOverlay","a borderless overlay over a module while it switches: a picture, no window of its own" },
			{ "OpenPmsDental.FormFrame","the WPF windows' frame: drawn by FramePainter, the painter FormODBase uses" },
			{ "OpenPmsDental.UI.ToolTipOD","the program's tooltip: drawn by itself in the UiTheme tokens" },
			{ "OpenPmsDental.UI.FormComboPicker","the combo box's drop-down list: drawn by itself in the UiTheme tokens" },
		};

		///<summary>Methods that make a Form inline (new Form()) that is not a window staff see, with the reason.</summary>
		private static readonly Dictionary<string,string> _dictInlineExceptions=new Dictionary<string,string> {
			{ "OpenPmsDental.ControlImages.ToolBarMountAcquire_Click","a hidden owner for a TWAIN source's dialog, minimized off the taskbar" },
			{ "OpenPmsDental.ControlImages.AcquireMulti","a hidden owner for a TWAIN source's dialog, minimized off the taskbar" },
			{ "OpenPmsDental.FormPerio.InitializeComponent","the designer's print preview dialog, which no code opens" },
			{ "OpenPmsDental.FormQuery.InitializeComponent","the designer's print preview dialog, which no code opens" },
			{ "OpenPmsDental.FormUserQuery.InitializeComponent","the designer's print preview dialog, which no code opens" },
			{ "OpenPmsDental.SheetPrinting.GetToothChartHelper","a never-shown host that renders the tooth chart into a picture" },
		};

		[TestMethod]
		public void ShownWindows_HaveTheProgramsLook() {
			Type typeFormODBase=typeof(FormODBase);
			List<MethodInfo> listAttach=new List<MethodInfo> {
				typeof(UiPlainWindow).GetMethod(nameof(UiPlainWindow.Attach),new Type[] { typeof(Form) })!,
				Assembly.Load("ImagingDeviceManager").GetType("ImagingDeviceManager.UI.CaptureWindowLook",true)!.GetMethod("Attach",BindingFlags.Static|BindingFlags.NonPublic,null,new Type[] { typeof(Form) },null)!,
			};
			Assert.IsTrue(listAttach.All(x => x!=null),"The attach methods");
			//The report viewer's dialogs call the look the program set in RdlViewer.ActionAttachLook (a field: read, then invoked).
			FieldInfo fieldInfoRdlLook=Assembly.Load("RdlViewer").GetType("fyiReporting.RdlViewer.RdlViewer",true)!.GetField("ActionAttachLook")!;
			Assert.IsNotNull(fieldInfoRdlLook,"RdlViewer.ActionAttachLook");
			List<string> listProblems=new List<string>();
			List<string> listSeen=new List<string>();
			int countWindows=0;
			foreach(string nameAssembly in _arrayAssemblies) {
				Assembly assembly=Assembly.Load(nameAssembly);
				foreach(Type type in GetTypes(assembly)) {
					if(type.IsAbstract || !typeof(Form).IsAssignableFrom(type)) {
						continue;
					}
					countWindows++;
					if(typeFormODBase.IsAssignableFrom(type)) {
						continue;
					}
					if(_dictExceptions.ContainsKey(type.FullName!)) {
						listSeen.Add(type.FullName!);
						continue;
					}
					//Its constructor, or a base class's (a plain window's subclass: the look also takes the controls added after it).
					bool isAttached=false;
					for(Type? typeBase=type;typeBase!=null && typeBase!=typeof(Form);typeBase=typeBase.BaseType) {
						isAttached|=typeBase.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)
							.Any(x => Calls(x,y => listAttach.Contains(y)) || ReadsField(x,fieldInfoRdlLook));
					}
					if(!isAttached) {
						listProblems.Add(type.FullName+": a Form that is not a FormODBase, and its constructor does not call UiPlainWindow.Attach");
					}
				}
				//Windows made inline: a method that makes a Form or a print preview dialog (new Form()) attaches the look in the same method.
				foreach(Type type in GetTypes(assembly)) {
					foreach(MethodBase methodBase in GetMethods(type)) {
						if(!Calls(methodBase,y => y is ConstructorInfo && (y.DeclaringType==typeof(Form) || y.DeclaringType==typeof(PrintPreviewDialog)),isNewOnly:true)) {
							continue;
						}
						string key=type.FullName+"."+methodBase.Name;
						if(_dictInlineExceptions.ContainsKey(key)) {
							listSeen.Add(key);
							continue;
						}
						if(!Calls(methodBase,y => listAttach.Contains(y))) {
							listProblems.Add(key+": makes a window (new Form()) without calling UiPlainWindow.Attach");
						}
					}
				}
			}
			Assert.IsTrue(countWindows>=500,"The program's windows: "+countWindows);
			foreach(string key in _dictExceptions.Keys.Concat(_dictInlineExceptions.Keys).Where(x => !listSeen.Contains(x))) {
				listProblems.Add(key+": listed as an exception, but no longer found (take it off the list)");
			}
			Assert.AreEqual(0,listProblems.Count,string.Join(Environment.NewLine,listProblems));
		}

		[TestMethod]
		public void Helper32TopazWindow_AttachesTheLook() {
			//The 32-bit helper is an x86 program this x64 test cannot load: its one window is checked in its source.
			string text=System.IO.File.ReadAllText(System.IO.Path.Combine(RepoRoot(),"OpenPmsDentalHelper32","Topaz","TopazSigningWindow.cs"));
			StringAssert.Contains(text,"CodeBase.UiPlainWindow.Attach(this);");
			string textProject=System.IO.File.ReadAllText(System.IO.Path.Combine(RepoRoot(),"OpenPmsDentalHelper32","OpenPmsDentalHelper32.csproj"));
			StringAssert.Contains(textProject,@"..\CodeBase\UI\UiPlainWindow.cs");
		}

		[TestMethod]
		public void ChartLook_ScreenInTokens_PrintCopyAsBefore() {
			StaRunner.Run(() => {
				using Chart chart=new Chart();
				chart.ChartAreas.Add(new ChartArea("Area"));
				chart.Titles.Add(new Title("Title") { Name="ChartTitle" });
				chart.BackColor=Color.White;
				chart.BorderlineColor=Color.Silver;
				chart.BorderlineDashStyle=ChartDashStyle.Solid;
				chart.BorderlineWidth=2;
				using Font fontTitle=new Font("Microsoft Sans Serif",10f);
				chart.Titles["ChartTitle"].Font=fontTitle;
				chart.ChartAreas[0].AxisX.LabelStyle.Font=fontTitle;
				Assert.IsTrue(chart.ChartAreas[0].AxisX2.IsLabelAutoFit);
				ChartLook.Apply(chart);
				Assert.IsTrue(ChartLook.IsApplied(chart));
				//Setting a label font turns the labels' auto fit off; the look keeps it as it was (else the printed copies move by a pixel).
				Assert.IsTrue(chart.ChartAreas[0].AxisX2.IsLabelAutoFit,"The labels' auto fit kept");
				Assert.AreEqual(UiTheme.FontTitle,chart.Titles["ChartTitle"].Font,"The title in the title token");
				Assert.AreEqual(UiTheme.FontBody,chart.ChartAreas[0].AxisX.LabelStyle.Font,"The axis labels in the body token");
				Assert.AreEqual(ChartDashStyle.NotSet,chart.BorderlineDashStyle,"No borderline on screen");
				Assert.AreEqual(UiTheme.Gridline.ToArgb(),chart.ChartAreas[0].AxisX.MajorGrid.LineColor.ToArgb(),"The grid lines' token");
				//A font set after (the dashboard's title font) goes to the printouts, the screen keeps the token.
				using Font fontPrint=new Font("Microsoft Sans Serif",12f);
				ChartLook.SetTitleFont(chart,"ChartTitle",fontPrint);
				Assert.AreEqual(UiTheme.FontTitle,chart.Titles["ChartTitle"].Font);
				Assert.AreEqual(fontPrint,ChartLook.GetTitleFont(chart,"ChartTitle"));
				//The printed copy: the chart as it was before the look.
				using Chart chartCopy=new Chart();
				using(System.IO.MemoryStream memoryStream=new System.IO.MemoryStream()) {
					chart.Serializer.Save(memoryStream);
					chartCopy.Serializer.Load(memoryStream);
				}
				ChartLook.ApplyPrintLook(chart,chartCopy);
				Assert.AreEqual(Color.Silver.ToArgb(),chartCopy.BorderlineColor.ToArgb());
				Assert.AreEqual(ChartDashStyle.Solid,chartCopy.BorderlineDashStyle);
				Assert.AreEqual(2,chartCopy.BorderlineWidth);
				Assert.AreEqual(fontPrint,chartCopy.Titles["ChartTitle"].Font);
				Assert.AreEqual(fontTitle,chartCopy.ChartAreas[0].AxisX.LabelStyle.Font);
				Assert.IsTrue(chartCopy.ChartAreas[0].AxisX2.IsLabelAutoFit,"The copy's labels' auto fit as before");
			},TimeSpan.FromMinutes(1));
		}

		private static string RepoRoot() {
			string? folder=AppContext.BaseDirectory;
			while(folder!=null && !System.IO.File.Exists(System.IO.Path.Combine(folder,"OpenDental.Local.slnf"))) {
				folder=System.IO.Path.GetDirectoryName(folder);
			}
			Assert.IsNotNull(folder,"The repository root");
			return folder!;
		}

		private static IEnumerable<Type> GetTypes(Assembly assembly) {
			try {
				return assembly.GetTypes();
			}
			catch(ReflectionTypeLoadException reflectionTypeLoadException) {
				return reflectionTypeLoadException.Types.Where(x => x!=null)!;
			}
		}

		private static IEnumerable<MethodBase> GetMethods(Type type) {
			BindingFlags bindingFlags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
			return type.GetMethods(bindingFlags).Cast<MethodBase>().Concat(type.GetConstructors(bindingFlags));
		}

		///<summary>True when the method's IL reads the static field (ldsfld), the same plain scan as Calls.</summary>
		private static bool ReadsField(MethodBase methodBase,FieldInfo fieldInfo) {
			byte[]? arrayIL=methodBase.GetMethodBody()?.GetILAsByteArray();
			if(arrayIL==null) {
				return false;
			}
			for(int i=0;i+4<arrayIL.Length;i++) {
				if(arrayIL[i]!=0x7E) {//ldsfld
					continue;
				}
				int token=BitConverter.ToInt32(arrayIL,i+1);
				if((token>>24)!=0x04 && (token>>24)!=0x0A) {//FieldDef, MemberRef
					continue;
				}
				try {
					if(methodBase.Module.ResolveField(token)==fieldInfo) {
						return true;
					}
				}
				catch(ArgumentException) {
					continue;
				}
			}
			return false;
		}

		///<summary>True when the method's IL calls (call, callvirt, newobj) a method the predicate accepts. A plain scan of the bytes for the
		///three opcodes, as WindowBuilder.ConstructorCalls scans: a token that resolves to nothing is skipped.</summary>
		private static bool Calls(MethodBase methodBase,Func<MethodBase,bool> funcMatch,bool isNewOnly=false) {
			byte[]? arrayIL;
			try {
				arrayIL=methodBase.GetMethodBody()?.GetILAsByteArray();
			}
			catch(InvalidOperationException) {
				return false;
			}
			if(arrayIL==null) {
				return false;
			}
			Type[]? arrayTypeArgs=methodBase.DeclaringType?.IsGenericType==true ? methodBase.DeclaringType.GetGenericArguments() : null;
			Type[]? arrayMethodArgs=methodBase.IsGenericMethod ? methodBase.GetGenericArguments() : null;
			for(int i=0;i+4<arrayIL.Length;i++) {
				if(isNewOnly ? arrayIL[i]!=0x73 : arrayIL[i]!=0x28 && arrayIL[i]!=0x6F && arrayIL[i]!=0x73) {//newobj; call, callvirt
					continue;
				}
				int token=BitConverter.ToInt32(arrayIL,i+1);
				if((token>>24)!=0x06 && (token>>24)!=0x0A && (token>>24)!=0x2B) {//MethodDef, MemberRef, MethodSpec
					continue;
				}
				MethodBase? methodCalled;
				try {
					methodCalled=methodBase.Module.ResolveMethod(token,arrayTypeArgs,arrayMethodArgs);
				}
				catch(ArgumentException) {
					continue;
				}
				catch(BadImageFormatException) {
					continue;
				}
				if(methodCalled!=null && funcMatch(methodCalled)) {
					return true;
				}
			}
			return false;
		}
	}
}

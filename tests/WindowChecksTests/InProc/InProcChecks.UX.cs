// Group U's frame checks UX1 to UX5 (package UI-3 of docs/specs/ui-refresh-plan.md, section 3.6 "Window frame" and section 6 "Misc Colors";
// docs/port-notes/UI-3.md), the parts of gallery G-UI2 that need a shown window: UX1 a customised office (Misc Colors 11 to 13 changed) on the
// main window, a FormODBase dialog and a WPF window in FormFrame; UX2 the Imaging module with two floating image windows, one selected and one
// not; UX3 Windows 11's rounded corners (the default; FramePainter.ENV_DWM_CORNERS chooses small or off) on a dialog;
// UX4 the Imaging module's toolbar and zoom slider at the program's zoom of 100%, UX5 in a program that starts at 150%. The frame's look without a shown window is
// tested in tests/UiRefreshTests/FrameTests.cs. They run in the in-process session of the window checks on the scratch copy, opt-in, in the
// owner's connected session (UTests.UX1toUX3). The office's colours are synthetic and are put back as they were.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace WindowChecksTests.InProc {
	public static partial class InProcChecks {
		///<summary>UX1's office: a green title bar, a dark red outline and yellow text, all three changed from Open Dental's stock values.</summary>
		private static readonly Color _colorUX1Border=Color.FromArgb(32,96,64);
		private static readonly Color _colorUX1Outline=Color.FromArgb(120,0,0);
		private static readonly Color _colorUX1Text=Color.FromArgb(255,230,120);

		///<summary>UX1: a customised office. The three Misc Colors are changed in the copy and in the main window's frame (as FormOpenDental sets them
		///at start-up), then the main window, Help > About and Lists > Zip Codes (a Frm, whose FormFrame reads the colours on Load) are pictured.</summary>
		public static void CheckUX1(Ui ui,CheckResult checkResult) {
			List<Def> listDefsBefore=ui.Invoke(() => Defs.GetDefsForCategory(DefCat.MiscColors).Select(x => x.Copy()).ToList());
			bool hasItems=listDefsBefore.Count>(int)DefCatMiscColors.MainBorderText;
			if(!checkResult.Expect(hasItems,"The copy has the Misc Colors up to Main Border Text",listDefsBefore.Count.ToString())) {
				return;
			}
			try {
				SetOfficeTitleColors(ui,_colorUX1Border,_colorUX1Outline,_colorUX1Text);
				IntPtr hwndMain=ui.Invoke(() => FormMain.Handle);
				checkResult.AddShot(ui.Shot(hwndMain,"UX1-office-main.png"),"The main window of an office with its own title bar colours");
				Ui.Opened opened=OpenMenu(ui,"Help","About");
				if(opened.IsOpen) {
					checkResult.AddShot(ui.Shot(opened.Hwnd,"UX1-office-about.png"),"Help > About (FormODBase) in the office's colours");
					checkResult.Expect(ui.Close(opened.Hwnd),"About closes");
				}
				opened=OpenMenu(ui,"Lists","Zip Codes");
				if(opened.IsOpen) {
					checkResult.AddShot(ui.Shot(opened.Hwnd,"UX1-office-frm.png"),"Lists > Zip Codes (a Frm in FormFrame) in the office's colours");
					checkResult.Expect(ui.Close(opened.Hwnd),"Zip Codes closes");
				}
			}
			finally {
				SetOfficeTitleColors(ui,listDefsBefore[(int)DefCatMiscColors.MainBorder].ItemColor,listDefsBefore[(int)DefCatMiscColors.MainBorderOutline].ItemColor,
					listDefsBefore[(int)DefCatMiscColors.MainBorderText].ItemColor);
			}
			Color colorAfter=ui.Invoke(() => Defs.GetDefsForCategory(DefCat.MiscColors)[(int)DefCatMiscColors.MainBorder].ItemColor);
			checkResult.Expect(colorAfter.ToArgb()==listDefsBefore[(int)DefCatMiscColors.MainBorder].ItemColor.ToArgb(),"The office's colours are put back");
		}

		///<summary>Writes the three title bar Misc Colors to the copy, refreshes the definitions cache (FormFrame reads it on Load) and sets them on the
		///main window's frame as FormOpenDental does at start-up (FormODBase keeps them for every window).</summary>
		private static void SetOfficeTitleColors(Ui ui,Color colorBorder,Color colorOutline,Color colorText) {
			ui.Invoke(() => {
				List<Def> listDefs=Defs.GetDefsForCategory(DefCat.MiscColors);
				Color[] arrayColors=new[] { colorBorder,colorOutline,colorText };
				DefCatMiscColors[] arrayItems=new[] { DefCatMiscColors.MainBorder,DefCatMiscColors.MainBorderOutline,DefCatMiscColors.MainBorderText };
				for(int i=0;i<arrayItems.Length;i++) {
					Def def=listDefs[(int)arrayItems[i]].Copy();
					def.ItemColor=arrayColors[i];
					Defs.Update(def);
				}
				Cache.Refresh(InvalidType.Defs);
				MethodInfo methodInfo=typeof(FormODBase).GetMethod("SetBorderColor",BindingFlags.Instance|BindingFlags.NonPublic);
				for(int i=0;i<arrayItems.Length;i++) {
					methodInfo.Invoke(FormMain,new object[] { arrayItems[i],arrayColors[i] });
				}
			});
		}

		///<summary>UX2: the Imaging module with two floating image windows, the first selected and the second not (IsImageFloatSelected, which the
		///module sets when a floater is activated). The synthetic dump has no image files, so the floaters are empty: the check is about their
		///frames. Both are pictured, then closed.</summary>
		public static void CheckUX2(Ui ui,CheckResult checkResult) {
			GoToModule(ui,EnumModuleType.Imaging);
			if(!checkResult.Expect(GetModule(ui)==EnumModuleType.Imaging,"The Imaging module opens")) {
				return;
			}
			List<FormImageFloat> listFloats=new List<FormImageFloat>();
			try {
				ui.Invoke(() => {
					Rectangle rectangleMain=FormMain.Bounds;
					for(int i=0;i<2;i++) {
						//As ControlImages.LaunchFloater builds one: the floater needs its image control (FormImageFloat_Load reads its size)
						//and the two callbacks; the image control is empty (the synthetic dump has no image files).
						FormImageFloat formImageFloat=new FormImageFloat();
						formImageFloat.FuncListFloaters=() => listFloats;
						formImageFloat.FuncDockedTitle=() => "";
						formImageFloat.SetControlImageDisplay(new ControlImageDisplay());
						formImageFloat.Text=i==0 ? "Image 1 (selected)" : "Image 2";
						formImageFloat.Show(FormMain);
						formImageFloat.Bounds=new Rectangle(rectangleMain.X+300+i*460,rectangleMain.Y+220,440,320);
						listFloats.Add(formImageFloat);
					}
					listFloats[0].IsImageFloatSelected=true;
					listFloats[1].IsImageFloatSelected=false;
					foreach(FormImageFloat formImageFloat in listFloats) {
						formImageFloat.Refresh();
					}
				});
				IntPtr hwndSelected=ui.Invoke(() => listFloats[0].Handle);
				IntPtr hwndUnselected=ui.Invoke(() => listFloats[1].Handle);
				checkResult.Expect(ui.Invoke(() => listFloats[0].IsImageFloatSelected && !listFloats[1].IsImageFloatSelected),"One floater is selected, one is not");
				checkResult.AddShot(ui.Shot(hwndSelected,"UX2-imagefloat-selected.png"),"The selected floating image window");
				checkResult.AddShot(ui.Shot(hwndUnselected,"UX2-imagefloat-unselected.png"),"A floating image window that is not selected");
				IntPtr hwndMain=ui.Invoke(() => FormMain.Handle);
				checkResult.AddShot(ui.Shot(hwndMain,"UX2-imaging-main.png"),"The Imaging module behind the floaters");
			}
			finally {
				ui.Invoke(() => {
					foreach(FormImageFloat formImageFloat in listFloats) {
						if(!formImageFloat.IsDisposed) {
							formImageFloat.Close();
						}
					}
				});
			}
		}

		///<summary>UX4: the Imaging module's toolbar and zoom slider in the main window at the program's zoom of 100%. It stores 150% for this computer on the scratch copy, for UX5 in the next session.</summary>
		public static void CheckUX4(Ui ui,CheckResult checkResult) {
			ui.Invoke(() => SaveZoom(100));
			CheckToolBarOfImaging(ui,checkResult,"UX4",100);
			ui.Invoke(() => SaveZoom(150));
		}

		///<summary>UX5: the same in a program that started at 150%, as after somebody chose it: the words are as large as the zoom says, not twice enlarged. Puts 100% back.</summary>
		public static void CheckUX5(Ui ui,CheckResult checkResult) {
			try {
				if(!checkResult.Expect(ui.Invoke(() => ComputerPrefs.LocalComputer.Zoom)==150,"The program started at the zoom of 150%")) {
					return;
				}
				CheckToolBarOfImaging(ui,checkResult,"UX5",150);
			}
			finally {
				ui.Invoke(() => SaveZoom(100));
			}
		}

		private static void SaveZoom(int zoom) {
			ComputerPrefs.LocalComputer.Zoom=zoom;
			ComputerPrefs.Update(ComputerPrefs.LocalComputer);
		}

		private static void CheckToolBarOfImaging(Ui ui,CheckResult checkResult,string id,int zoom) {
			GoToModule(ui,EnumModuleType.Imaging);
			if(!checkResult.Expect(GetModule(ui)==EnumModuleType.Imaging,"The Imaging module opens")) {
				return;
			}
			Control controlImages=ModuleControl("controlImages");
			IntPtr hwndMain=ui.Invoke(() => FormMain.Handle);
			checkResult.AddShot(ui.Shot(hwndMain,id+"-imaging-"+zoom+".png"),"The Imaging module at the program's zoom of "+zoom+"%");
			ui.Invoke(() => {
				System.Windows.FrameworkElement toolBar=(System.Windows.FrameworkElement)Ui.GetField(controlImages,"toolBarMain");
				double size=System.Windows.Documents.TextElement.GetFontSize(toolBar)*((System.Windows.Media.ScaleTransform)toolBar.LayoutTransform).ScaleY;
				double sizeExpected=UiTheme.FontBody.SizeInPoints*96/72*zoom/100;
				foreach(string field in new[] { "toolBarMain","zoomSlider" }) {
					System.Windows.FrameworkElement frameworkElement=(System.Windows.FrameworkElement)Ui.GetField(controlImages,field);
					Control host=(Control)Ui.GetField(controlImages,"elementHost"+char.ToUpperInvariant(field[0])+field.Substring(1));
					checkResult.Note(field+": "+frameworkElement.ActualWidth.ToString("0.#")+" x "+frameworkElement.ActualHeight.ToString("0.#")+" in "+host.Bounds+", the host's font "+host.Font.SizeInPoints.ToString("0.##")+" pt");
				}
				checkResult.Expect(Math.Abs(size-sizeExpected)<0.2,"The toolbar's words are as large as the zoom says","they are "+size.ToString("0.##")+", not "+sizeExpected.ToString("0.##"));
			});
		}

		///<summary>UX3: the rounded corners, the default since the owner kept them (2026-11-18), and FramePainter.ENV_DWM_CORNERS's "small" and "off".
		///With the variable set to "round", "small" and "off" in turn in this session, Help > About asks Windows for rounded corners and a border
		///in the outline colour (or nothing, off) when its handle is made; each is pictured, then the variable is put back as it was
		///(docs/port-notes/UI-3.md).</summary>
		public static void CheckUX3(Ui ui,CheckResult checkResult) {
			string valueBefore=Environment.GetEnvironmentVariable(FramePainter.ENV_DWM_CORNERS);
			try {
				Environment.SetEnvironmentVariable(FramePainter.ENV_DWM_CORNERS,"round");
				Ui.Opened opened=OpenMenu(ui,"Help","About");
				if(opened.IsOpen) {
					checkResult.AddShot(ui.Shot(opened.Hwnd,"UX3-dwm-round-about.png"),"Help > About with rounded corners (the default)");
					checkResult.Expect(ui.Close(opened.Hwnd),"About closes");
				}
				Environment.SetEnvironmentVariable(FramePainter.ENV_DWM_CORNERS,"small");
				opened=OpenMenu(ui,"Help","About");
				if(opened.IsOpen) {
					checkResult.AddShot(ui.Shot(opened.Hwnd,"UX3-dwm-small-about.png"),"Help > About with small rounded corners");
					checkResult.Expect(ui.Close(opened.Hwnd),"About closes");
				}
				Environment.SetEnvironmentVariable(FramePainter.ENV_DWM_CORNERS,"off");
				opened=OpenMenu(ui,"Help","About");
				if(opened.IsOpen) {
					checkResult.AddShot(ui.Shot(opened.Hwnd,"UX3-dwm-off-about.png"),"Help > About with the corners turned off (as before UI-3)");
					checkResult.Expect(ui.Close(opened.Hwnd),"About closes");
				}
			}
			finally {
				Environment.SetEnvironmentVariable(FramePainter.ENV_DWM_CORNERS,valueBefore);
			}
			checkResult.Note("Look at UX3's pictures and at the window on screen: the corners must be clean (no square title bar corner over a rounded "
				+"window, no gap at the top). PrintWindow pictures the window's own pixels; the corner rounding is Windows' and shows best on screen.");
		}
	}
}

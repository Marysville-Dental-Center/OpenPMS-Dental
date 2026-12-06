// The left bar with the CRM button (owner, 2026-12-02: "the left side bar has an issue: CRM is sometimes covered by Op1, Op2 etc"): the module bar
// and the signal lights (Op1 to Op4, fictional) placed as FormOpenDental places them, then the CRM button appearing after that first layout, as
// when the CRM becomes available after sign-in. "before": nothing lays the lights out again (main's behaviour), so they cover the new button;
// "after": the bar's SlotsChanged lays them out again under the buttons. At 100% and 150%: modulebar-<before|after>-<100|150>.png.
// Opt-in: OPMS_MODULEBAR_GALLERY names the folder. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ModuleBarGallery {
		public const string VARIABLE_FOLDER="OPMS_MODULEBAR_GALLERY";

		[TestMethod]
		public void Gallery_ModuleBar_CrmButtonAndSignalLights() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the module bar's pictures.");
			}
			Directory.CreateDirectory(folder);
			StaRunnerHelpers.RunSta(() => {
				NoDatabaseGuard.Install();
				foreach(bool isAfter in new[] { false,true }) {
					foreach(float scale in new[] { 1f,1.5f }) {
						using Bitmap bitmap=Draw(isAfter,scale);
						bitmap.Save(Path.Combine(folder,"modulebar-"+(isAfter ? "after" : "before")+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
					}
				}
			});
		}

		private static Bitmap Draw(bool isAfter,float scale) {
			Size sizeClient=new Size((int)Math.Round(120*scale),(int)Math.Round(660*scale));
			using HostFormOD hostFormOD=new HostFormOD(sizeClient);
			LayoutManagerForms layoutManager=hostFormOD.GetLayoutManager();
			layoutManager.SetScaleMS(scale);
			if(hostFormOD.PanelClient==null) {
				layoutManager.SetPanelClient(hostFormOD);
			}
			LightSignalGrid lightSignalGrid=new LightSignalGrid();
			lightSignalGrid.Name="lightSignalGrid1";
			lightSignalGrid.Bounds=new Rectangle(0,442,50,101);
			layoutManager.Add(lightSignalGrid,hostFormOD.PanelClient);
			ModuleBar moduleBar=new ModuleBar();
			moduleBar.Bounds=new Rectangle(0,0,51,660);
			moduleBar.Dock=System.Windows.Forms.DockStyle.Left;//as FormOpenDental docks it: the bar is the client area's height
			layoutManager.Add(moduleBar,hostFormOD.PanelClient);
			layoutManager.LayoutControlBoundsAndFonts(hostFormOD.PanelClient);
			DesignSheetWindows.CreateHandles(hostFormOD);
			moduleBar.SelectedModule=EnumModuleType.Appointments;
			SigButDef[] arraySigButDefs=new SigButDef[4];
			for(int i=0;i<arraySigButDefs.Length;i++) {
				arraySigButDefs[i]=new SigButDef { ButtonIndex=i,ButtonText="Op"+(i+1).ToString(System.Globalization.CultureInfo.InvariantCulture) };
			}
			lightSignalGrid.SetButtons(arraySigButDefs);
			Action actionLayOut=() => {
				layoutManager.MoveLocation(lightSignalGrid,new Point(0,moduleBar.GetTopUnderButtons(layoutManager.Scale(489),layoutManager.Scale(UiGrid.SECTION_GAP))));
				layoutManager.MoveWidth(lightSignalGrid,moduleBar.Width-1);
				layoutManager.MoveHeight(lightSignalGrid,arraySigButDefs.Length*layoutManager.Scale(25)+1);
			};
			actionLayOut();//the first layout, the CRM not there yet
			if(isAfter) {
				moduleBar.SlotsChanged+=(sender,e) => actionLayOut();//FormOpenDental.moduleBar_SlotsChanged
			}
			moduleBar.SetVisible(EnumModuleType.Crm,true);//the CRM becomes available after sign-in
			DocScreenshots.Settle();
			Bitmap bitmap=DesignSheetWindows.Capture(hostFormOD.PanelClient,Rectangle.Empty);
			DocScreenshots.DrawSignalGridShown(bitmap,lightSignalGrid);
			return bitmap;
		}
	}
}

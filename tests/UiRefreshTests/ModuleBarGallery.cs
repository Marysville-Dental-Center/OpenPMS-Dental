// The left bar with the CRM button and the signal lights (Op1 to Op4, fictional) placed as FormOpenDental places them: "all" as every practice has it from the first drawing (docs/specs/no-api-question.md, section 2),
// "basic" with Show Features > Basic Modules Only. At 100% and 150%: modulebar-<all|basic>-<100|150>.png.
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
				foreach(bool isBasic in new[] { false,true }) {
					foreach(float scale in new[] { 1f,1.5f }) {
						using Bitmap bitmap=Draw(isBasic,scale);
						bitmap.Save(Path.Combine(folder,"modulebar-"+(isBasic ? "basic" : "all")+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
					}
				}
			});
		}

		private static Bitmap Draw(bool isBasic,float scale) {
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
			layoutManager.MoveLocation(lightSignalGrid,new Point(0,moduleBar.GetTopUnderButtons(layoutManager.Scale(489),layoutManager.Scale(UiGrid.SECTION_GAP))));
			layoutManager.MoveWidth(lightSignalGrid,moduleBar.Width-1);
			layoutManager.MoveHeight(lightSignalGrid,arraySigButDefs.Length*layoutManager.Scale(25)+1);
			if(isBasic) {
				foreach(EnumModuleType enumModuleType in new[] { EnumModuleType.TreatPlan,EnumModuleType.Imaging,EnumModuleType.Manage,EnumModuleType.Crm }) {
					moduleBar.SetVisible(enumModuleType,false);
				}
			}
			DocScreenshots.Settle();
			Bitmap bitmap=DesignSheetWindows.Capture(hostFormOD.PanelClient,Rectangle.Empty);
			DocScreenshots.DrawSignalGridShown(bitmap,lightSignalGrid);
			return bitmap;
		}
	}
}

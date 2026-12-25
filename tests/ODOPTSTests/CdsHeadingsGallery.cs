// Bug 76 (docs/specs/api-chart-clinical.md, section 9; docs/port-notes/MA-ROUTE-CHART.md): the pictures the owner reviews, G-CDS-HEADINGS: Decision Support Setup as the program shows
// it, with the same stored rights before and after the change, at 100% and at 150%, by the program's own zoom. The before pictures are made by this same file with the window's code
// before the change. Opt-in: OPMS_CDS_HEADINGS_GALLERY names the folder of the pictures, one for before and one for after, for tools\New-UiGallery.ps1. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class CdsHeadingsGallery {
		public const string VARIABLE_FOLDER="OPMS_CDS_HEADINGS_GALLERY";

		[TestMethod]
		public void DecisionSupportSetup() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			ScratchDb.Begin();
			//Only these four show: the scratch database's other users are hidden, until this test ends.
			string where="WHERE IsHidden=0";
			DataCore.NonQ("UPDATE userod SET IsHidden=2 "+where);
			try {
				AddUser("Avery (triggers only)","Office Managers",x => x.SetupCDS=true);
				AddUser("Blake (info only)","Assistants",x => x.ShowInfobutton=true);
				AddUser("Casey (both)","Providers",x => x.ShowCDS=x.SetupCDS=x.ShowInfobutton=x.EditBibliography=true);
				AddUser("Dana (neither)","Front Desk",x => x.ShowCDS=true);
				Userods.RefreshCache();
				UserGroups.RefreshCache();
				UserGroupAttaches.RefreshCache();
				foreach(int percent in new[] { 100,150 }) {
					Draw(folder,percent);
				}
			}
			finally {
				DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE IsHidden=0");
				DataCore.NonQ("UPDATE userod SET IsHidden=0 WHERE IsHidden=2");
				Userods.RefreshCache();
			}
		}

		private static void AddUser(string userName,string group,Action<CDSPermission> actionFill) {
			long userGroupNum=AccessRig.NewGroup(EnumPermType.ChartModule);
			DataCore.NonQ("UPDATE usergroup SET Description='"+POut.String(group)+"' WHERE UserGroupNum="+POut.Long(userGroupNum));
			Userod userod=AccessRig.NewUser("Synthetic-6",null,userGroupNum);
			DataCore.NonQ("UPDATE userod SET UserName='"+POut.String(userName)+"' WHERE UserNum="+POut.Long(userod.UserNum));
			CDSPermission cDSPermission=new CDSPermission { UserNum=userod.UserNum };
			actionFill(cDSPermission);
			CDSPermissions.Insert(cDSPermission);
		}

		private static void Draw(string folder,int percent) {
			string problem="The window was not shown.";
			AccessRig.Run(() => {
				using FormCDSSetup formCDSSetup=new FormCDSSetup { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				formCDSSetup.GetLayoutManager().ZoomTest=percent;
				formCDSSetup.ShowDialog();
			},actionWindow:form => {
				if(!(form is FormCDSSetup)) {
					return;
				}
				Application.DoEvents();
				//The test zoom reaches the window's own controls only, so the grid is given the same zoom here. What is inside the frame is drawn, since the frame
				//has the screen's own scale.
				AccessRig.Get<GridOD>(form,"gridMain").SetScaleAndZoom(1f,percent/100f);
				AccessRig.Call(form,"FillGrid");
				Application.DoEvents();
				Control panelClient=((FormODBase)form).PanelClient;
				using Bitmap bitmap=new Bitmap(panelClient.Width,panelClient.Height);
				panelClient.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panelClient.Size));
				bitmap.Save(Path.Combine(folder,"decision-support-setup-"+percent+".png"),ImageFormat.Png);
				problem="";
			});
			Assert.AreEqual("",problem);
		}
	}
}

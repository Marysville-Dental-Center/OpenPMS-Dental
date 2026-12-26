// The pictures the owner reviews of Preferences, Enterprise - General without a global lock, G-ENTERPRISE-LOCK: Lock Date and Lock Days are empty; before, they were 1/1/0001 and 0. The page as the program
// shows it, on this run's scratch database, at 100% and at 150%, by the program's own zoom. The before pictures are the same page with those two texts put back.
// Opt-in: OPMS_ENTERPRISE_LOCK_GALLERY names the folder; its folders before and after are for tools\New-UiGallery.ps1. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class EnterpriseLockGallery {
		public const string VARIABLE_FOLDER="OPMS_ENTERPRISE_LOCK_GALLERY";

		[TestMethod]
		public void Page() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ScratchDb.Begin();
			Userod userodWas=Security.CurUser;
			using PrefsFor prefsFor=new PrefsFor((PrefName.SecurityLockDate,"0001-01-01"),(PrefName.SecurityLockDays,"0"),(PrefName.ShowFeatureEnterprise,"1"));
			Security.CurUser=AccessRig.NewUser("Synthetic-6",null,AccessRig.NewGroup(EnumPermType.Setup,EnumPermType.SecurityAdmin));
			try {
				foreach(int percent in new[] { 100,150 }) {
					Draw(folder,percent);
				}
			}
			finally {
				Security.CurUser=userodWas;
			}
		}

		private static void Draw(string folder,int percent) {
			string problem="The window was not shown.";
			AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				formPreferences.Shown+=(sender,e) => problem="";
				formPreferences.GetLayoutManager().ZoomTest=percent;
				formPreferences.ShowDialog();
			},actionWindow:form => {
				if(!(form is FormPreferences formPreferences)) {
					return;
				}
				TreeView treeView=AccessRig.Get<TreeView>(formPreferences,"treeMain");
				Control page=AccessRig.Get<Control>(formPreferences,"userControlEnterpriseGeneral");
				treeView.SelectedNode=GetNodes(treeView.Nodes).Single(x => x.Tag==page);
				Application.DoEvents();
				Save(page,folder,"after",percent);
				AccessRig.Get<Control>(page,"textSecurityLockDate").Text=DateTime.MinValue.ToShortDateString();
				AccessRig.Get<Control>(page,"textSecurityLockDays").Text="0";
				Application.DoEvents();
				Save(page,folder,"before",percent);
			});
			Assert.AreEqual("",problem);
		}

		private static void Save(Control page,string folder,string state,int percent) {
			string path=Path.Combine(folder,state);
			Directory.CreateDirectory(path);
			using Bitmap bitmap=new Bitmap(page.Width,page.Height);
			page.DrawToBitmap(bitmap,new Rectangle(Point.Empty,page.Size));
			bitmap.Save(Path.Combine(path,"1-enterprise-general-"+percent+".png"),ImageFormat.Png);
		}

		private static IEnumerable<TreeNode> GetNodes(TreeNodeCollection treeNodeCollection) {
			return treeNodeCollection.Cast<TreeNode>().SelectMany(x => new[] { x }.Concat(GetNodes(x.Nodes)));
		}
	}
}

// The pictures the owner reviews of SETTINGS-PLACES, G-SETTINGS (docs/port-notes/SETTINGS-PLACES.md): each Preferences page a setting leaves and each window it goes to, as the program shows them on this run's
// scratch database, at 100% and at 150%, by the program's own zoom. The program as it was built makes one half: OPMS_SETTINGS_PLACES_STAGE says "before" or "after".
// Opt-in: OPMS_SETTINGS_PLACES_GALLERY names the folder; each page or window has its own folder there. Synthetic data only.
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
	public class SettingsPlacesGallery {
		public const string VARIABLE_FOLDER="OPMS_SETTINGS_PLACES_GALLERY";
		public const string VARIABLE_STAGE="OPMS_SETTINGS_PLACES_STAGE";
		private string _folder="";
		private string _stage="";
		private Userod? _userodWas;

		[TestInitialize]
		public void TestInitialize() {
			_folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			_stage=Environment.GetEnvironmentVariable(VARIABLE_STAGE)??"";
			if(_folder=="" || _stage=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures, "+VARIABLE_STAGE+" the half.");
			}
			ScratchDb.Begin();
			_userodWas=Security.CurUser;
			Security.CurUser=AccessRig.NewUser("Synthetic-7",null,AccessRig.NewGroup(EnumPermType.Setup,EnumPermType.SecurityAdmin,EnumPermType.ShowFeatures,EnumPermType.ReplicationSetup,
				EnumPermType.Billing));
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_stage!="" && _folder!="") {
				Security.CurUser=_userodWas;
			}
		}

		///<summary>Every page of Preferences that loses a setting or gets a link. Clinics on, so that the rows shown only with clinics are in the pictures.</summary>
		[TestMethod]
		public void PreferencesPages() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.ShowFeatureEnterprise,"1"),(PrefName.ShowFeatureSuperfamilies,"1"),(PrefName.EasyNoClinics,"0"),(PrefName.PayPlansVersion,"2"));
			string[] arrayFields=new[] {
				"userControlEnterpriseGeneral","userControlEnterpriseAccount","userControlEnterpriseAppts","userControlEnterpriseFamily","userControlEnterpriseManage","userControlEnterpriseReports",
				"userControlOrtho","userControlManageGeneral","userControlAccountPayments","userControlAccountClaimReceive","userControlAccountClaimSend","userControlApptGeneral",
				"userControlFamilyGeneral","userControlImagingGeneral","userControlServerConnections"
			};
			foreach(int percent in new[] { 100,150 }) {
				int count=0;
				AccessRig.Run(() => {
					using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
					formPreferences.GetLayoutManager().ZoomTest=percent;
					formPreferences.ShowDialog();
				},actionWindow:form => {
					if(!(form is FormPreferences formPreferences)) {
						return;
					}
					TreeView treeView=AccessRig.Get<TreeView>(formPreferences,"treeMain");
					foreach(string field in arrayFields) {
						Control page=AccessRig.Get<Control>(formPreferences,field);
						TreeNode? treeNode=GetNodes(treeView.Nodes).SingleOrDefault(x => x.Tag==page);
						if(treeNode==null) {
							continue;//a page the change took away
						}
						treeView.SelectedNode=treeNode;
						Application.DoEvents();
						Save(page,"preferences-"+field.Substring("userControl".Length),percent);
						count++;
					}
				});
				Assert.IsTrue(count>arrayFields.Length-2,count+" pages drawn");
			}
		}

		///<summary>The windows the settings are in afterwards.</summary>
		[TestMethod]
		public void Windows() {
			Draw(() => new FormGlobalSecurity());
			Draw(() => new FormAllocationsSetup());
			Draw(() => new FormShowFeatures());
			Draw(() => new FormReportSetup(0,false));
			Draw(() => new FormTimeCardSetup());
			Draw(() => new FormTaskPreferences());
			Draw(() => new FormRecallSetup());
			Draw(() => new FormReplicationSetup());
			Draw(() => new FormPath());
			Draw(() => new FormAccountingSetup());
		}

		private void Draw(Func<FormODBase> funcCreate) {
			foreach(int percent in new[] { 100,150 }) {
				string name="";
				AccessRig.Run(() => {
					using FormODBase formODBase=funcCreate();
					formODBase.StartPosition=FormStartPosition.Manual;
					formODBase.Location=new Point(-6000,0);
					formODBase.ShowInTaskbar=false;
					formODBase.GetLayoutManager().ZoomTest=percent;
					name=formODBase.GetType().Name;
					formODBase.ShowDialog();
				},actionWindow:form => {
					if(form.GetType().Name!=name) {
						return;
					}
					Application.DoEvents();
					Save(((FormODBase)form).PanelClient,name,percent);
				});
				Assert.IsTrue(File.Exists(GetPath(name,percent)),name+" was not drawn at "+percent+"%.");
			}
		}

		private string GetPath(string name,int percent) {
			return Path.Combine(_folder,name,_stage+"-"+percent+".png");
		}

		private void Save(Control control,string name,int percent) {
			Directory.CreateDirectory(Path.Combine(_folder,name));
			using Bitmap bitmap=new Bitmap(control.Width,control.Height);
			control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,control.Size));
			bitmap.Save(GetPath(name,percent),ImageFormat.Png);
		}

		private static IEnumerable<TreeNode> GetNodes(TreeNodeCollection treeNodeCollection) {
			return treeNodeCollection.Cast<TreeNode>().SelectMany(x => new[] { x }.Concat(GetNodes(x.Nodes)));
		}
	}
}

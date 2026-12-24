// THREE-SETTINGS (docs/specs/settings-made-to-work.md; docs/port-notes/THREE-SETTINGS.md): the pictures the owner reviews, G-THREE-SETTINGS, of the program as it runs: Setup >
// Preferences opened on this run's scratch database (ScratchDb) and filled as the window fills it, and the main window's title bar as the program paints it (it paints its own).
// At 100% and at 150%, by the program's own zoom. The before pictures are made by this same file with the code before the change; nothing here names what the change added, but
// for OptOutTextL, which is looked up by its name.
// Opt-in: OPMS_THREE_SETTINGS_GALLERY names the folder of the pictures, one for before and one for after, for tools\New-UiGallery.ps1. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ODOPTSTests {
	[TestClass]
	public class ThreeSettingsGallery {
		public const string VARIABLE_FOLDER="OPMS_THREE_SETTINGS_GALLERY";
		private const BindingFlags STATICS=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			_folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(_folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the THREE-SETTINGS pictures.");
			}
			Directory.CreateDirectory(_folder);
			ScratchDb.Begin();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=x => false;//as the assembly sets it
		}

		private static void Save(Bitmap bitmap,string folder,string name,int percent) {
			bitmap.Save(Path.Combine(folder,name+"-"+percent+".png"),ImageFormat.Png);
		}

		#region Preferences
		[TestMethod]
		public void Pages() {
			Userod userodWas=Security.CurUser;
			//2: Age Credits and Debits, the only charge logic a practice can have now unless it kept an old one.
			using PrefsFor prefsFor=new PrefsFor((PrefName.PayPlansVersion,"2"),(PrefName.PayPlansUseSheets,"1"),(PrefName.EasyNoClinics,"1"));
			Security.CurUser=AccessRig.NewUser("Synthetic-5",null,AccessRig.NewGroup(EnumPermType.Setup,EnumPermType.SecurityAdmin));
			try {
				foreach(int percent in new[] { 100,150 }) {
					DrawPages(percent,("userControlFamilyGeneral","1-family-general"),("userControlAccountPayments","3-account-payments"));
				}
				ScratchDb.SetPrefRaw("PayPlansVersion","1");
				foreach(int percent in new[] { 100,150 }) {
					DrawPages(percent,("userControlAccountPayments","4-account-payments-old-charge-logic"));
				}
				Type? typeOptOutTextL=typeof(PrefsL).Assembly.GetType("OpenPmsDental.OptOutTextL");
				if(typeOptOutTextL==null) {
					return;//the code before the change
				}
				PropertyInfo propertyInfo=typeOptOutTextL.GetProperty("FuncGetCapabilitiesOverride",STATICS)!;
				propertyInfo.SetValue(null,new Func<SystemCapabilities?>(() => new SystemCapabilities { Parts=new List<SystemPart> { new SystemPart { Name="comm",
					Resources=new List<SystemPartResourcesItem> { new SystemPartResourcesItem { Path="/comm/optouts",Since="1.0",Features=new List<string> { "OptOutText" } } } } } }));
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;
				try {
					foreach(int percent in new[] { 100,150 }) {
						DrawPages(percent,("userControlFamilyGeneral","2-family-general-once-the-api-sends-it"));
					}
				}
				finally {
					propertyInfo.SetValue(null,null);
				}
			}
			finally {
				Security.CurUser=userodWas;
			}
		}

		private void DrawPages(int percent,params (string field,string name)[] arrayPages) {
			string problem="The window was not shown.";
			AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				LayoutManagerForms layoutManagerForms=formPreferences.GetLayoutManager();
				formPreferences.Shown+=(sender,e) => problem="";
				layoutManagerForms.ZoomTest=percent;
				formPreferences.ShowDialog();
			},actionWindow:form => {
				if(!(form is FormPreferences formPreferences)) {
					return;
				}
				TreeView treeView=AccessRig.Get<TreeView>(formPreferences,"treeMain");
				foreach((string field,string name) in arrayPages) {
					Control page=AccessRig.Get<Control>(formPreferences,field);
					treeView.SelectedNode=GetNodes(treeView.Nodes).Single(x => x.Tag==page);
					Application.DoEvents();
					using Bitmap bitmap=new Bitmap(page.Width,page.Height);
					page.DrawToBitmap(bitmap,new Rectangle(Point.Empty,page.Size));
					Save(bitmap,_folder,name,percent);
				}
			});
			Assert.AreEqual("",problem);
		}

		private static IEnumerable<TreeNode> GetNodes(TreeNodeCollection treeNodeCollection) {
			return treeNodeCollection.Cast<TreeNode>().SelectMany(x => new[] { x }.Concat(GetNodes(x.Nodes)));
		}
		#endregion Preferences

		#region The main window's title bar
		[TestMethod]
		public void TitleBar() {
			Userod userodWas=Security.CurUser;
			using PrefsFor prefsFor=new PrefsFor((PrefName.TitleBarShowSite,"0"),(PrefName.EasyHidePublicHealth,"0"),(PrefName.ShowIDinTitleBar,"1"));
			long siteNum=Sites.Insert(new Site { Description="Example School",Note="" });
			Sites.RefreshCache();
			Security.CurUser=new Userod { UserName="Synthetic" };
			try {
				Patient patient=new Patient { PatNum=1201,LName="Example",FName="Jane",MiddleI="",Preferred="",SiteNum=siteNum,Specialty="" };
				WithMainWindow(formOpenDental => {
					foreach((string box,string name) in new[] { ("0","5-title-bar-box-off"),("1","6-title-bar-box-on") }) {
						ScratchDb.SetPrefRaw("TitleBarShowSite",box);
						formOpenDental.Text=PatientL.GetMainTitle(patient,0);
						foreach(int percent in new[] { 100,150 }) {
							formOpenDental.GetLayoutManager().ZoomTest=100;
							formOpenDental.GetLayoutManager().SetScaleMS(percent/100f);
							formOpenDental.WindowState=FormWindowState.Normal;
							formOpenDental.Size=new Size(900*percent/100,300);
							int height=formOpenDental.GetFramePaintArgs().HeightTitleBar;
							using Bitmap bitmap=new Bitmap(formOpenDental.Width,formOpenDental.Height);
							bitmap.SetResolution(96*percent/100f,96*percent/100f);//a screen of that scale: the fonts are in points
							using(Graphics graphics=Graphics.FromImage(bitmap)) {
								formOpenDental.PaintFrame(graphics);
							}
							using Bitmap bitmapBar=bitmap.Clone(new Rectangle(0,0,bitmap.Width,height+1),PixelFormat.Format24bppRgb);
							Save(bitmapBar,_folder,name,percent);
						}
					}
				});
			}
			finally {
				PatientL.GetMainTitle(null,0);
				Security.CurUser=userodWas;
				DataCore.NonQ("DELETE FROM site WHERE SiteNum="+POut.Long(siteNum));
				Sites.RefreshCache();
			}
		}

		///<summary>The main window, made but not started, as AccessAnswersTests makes it.</summary>
		private static void WithMainWindow(Action<FormOpenDental> action) {
			AccessRig.Run(() => {
				List<FieldInfo> listFieldInfos=new[] { typeof(DataValid),typeof(GlobalFormOpenDental),typeof(FormLauncher) }.SelectMany(x => x.GetFields(STATICS))
					.Where(x => typeof(Delegate).IsAssignableFrom(x.FieldType)).ToList();
				listFieldInfos.Add(typeof(FormOpenDental).GetField("_formOpenDentalSingleton",STATICS)!);
				List<object?> listValues=listFieldInfos.Select(x => x.GetValue(null)).ToList();
				using FormOpenDental formOpenDental=new FormOpenDental(new[] { "PatNum=0" });//an argument: no splash window
				try {
					action(formOpenDental);
				}
				finally {
					for(int i=0;i<listFieldInfos.Count;i++) {
						listFieldInfos[i].SetValue(null,listValues[i]);
					}
					SystemEvents.SessionSwitch-=(SessionSwitchEventHandler)Delegate.CreateDelegate(typeof(SessionSwitchEventHandler),formOpenDental,"SystemEvents_SessionSwitch");
					SystemEvents.PowerModeChanged-=(PowerModeChangedEventHandler)Delegate.CreateDelegate(typeof(PowerModeChangedEventHandler),formOpenDental,"Visits_PowerModeChanged");
					Userods.SetIsCacheAllowed(true);
				}
			});
		}
		#endregion The main window's title bar
	}
}

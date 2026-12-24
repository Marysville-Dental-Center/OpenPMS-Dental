// THREE-SETTINGS (docs/specs/settings-made-to-work.md; docs/port-notes/THREE-SETTINGS.md): the site in the main window's title, the box of the text that confirms an opt-out, and
// the hidden box of signed payment plans. On this run's scratch database (ScratchDb) with made-up patients.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ODOPTSTests {
	[TestClass]
	public class ThreeSettingsTests {
		private Userod? _userodWas;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_userodWas=Security.CurUser;
			Security.CurUser=AccessRig.NewUser("Synthetic-4",null,AccessRig.NewGroup(EnumPermType.Setup));
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodWas;
			OptOutTextL.FuncGetCapabilitiesOverride=null;
			ApiRouting.FuncIsRoutedOverride=x => false;//as the assembly sets it
		}

		#region Show Site
		[TestMethod]
		public void TheSite_ShowsWithTheBox_PublicHealth_AndADescription() {
			Assert.AreEqual(" - Example School",PatientL.GetTitleSite(isBoxOn:true,isPublicHealthOn:true,"Example School"));
			Assert.AreEqual("",PatientL.GetTitleSite(isBoxOn:false,isPublicHealthOn:true,"Example School"),"The box is off.");
			Assert.AreEqual("",PatientL.GetTitleSite(isBoxOn:true,isPublicHealthOn:false,"Example School"),"Public Health is off.");
			Assert.AreEqual("",PatientL.GetTitleSite(isBoxOn:false,isPublicHealthOn:false,"Example School"));
			foreach(string? description in new[] { "",null," " }) {
				Assert.AreEqual("",PatientL.GetTitleSite(isBoxOn:true,isPublicHealthOn:true,description),"No lone hyphen.");
			}
		}

		[TestMethod]
		public void BothTitles_SayTheSame_AndFollowTheSettings_WithoutChoosingThePatientAgain() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.TitleBarShowSite,"1"),(PrefName.EasyHidePublicHealth,"0"),(PrefName.ShowIDinTitleBar,"0"));
			long siteNum=Sites.Insert(new Site { Description="Example School",Note="" });
			Sites.RefreshCache();
			try {
				Patient patient=new Patient { PatNum=910001,LName="Example",FName="Jane",MiddleI="",Preferred="",SiteNum=siteNum,Specialty="" };
				string title=PatientL.GetMainTitle(patient,0);
				StringAssert.EndsWith(title," - Example, Jane - Example School");
				Assert.AreEqual(title,PatientL.GetMainTitleSamePat(),"The countdown's title.");
				ScratchDb.SetPrefRaw("TitleBarShowSite","0");
				StringAssert.EndsWith(PatientL.GetMainTitleAnew()," - Example, Jane");
				Assert.AreEqual(PatientL.GetMainTitleAnew(),PatientL.GetMainTitleSamePat());
				ScratchDb.SetPrefRaw("TitleBarShowSite","1");
				Assert.AreEqual(title,PatientL.GetMainTitleAnew());
				ScratchDb.SetPrefRaw("EasyHidePublicHealth","1");
				StringAssert.EndsWith(PatientL.GetMainTitleSamePat()," - Example, Jane");
				ScratchDb.SetPrefRaw("EasyHidePublicHealth","0");
				patient.SiteNum=siteNum+1000;//gone
				StringAssert.EndsWith(PatientL.GetMainTitle(patient,0)," - Example, Jane");
				string titleNobody=PatientL.GetMainTitle(null,0);
				Assert.IsFalse(titleNobody.Contains("Example"));
				Assert.AreEqual(titleNobody,PatientL.GetMainTitleAnew());
			}
			finally {
				PatientL.GetMainTitle(null,0);
				DataCore.NonQ("DELETE FROM site WHERE SiteNum="+POut.Long(siteNum));
				Sites.RefreshCache();
			}
		}

		[TestMethod]
		public void TheMainWindow_SetsTheTitleAnew_WhenThePreferencesAreReadAgain() {
			string source=File.ReadAllText(Path.Combine(FindRepoRoot(),"OpenPmsDental","Main Modules","FormOpenDental.cs")).Replace("\r\n","\n");
			StringAssert.Contains(source,"if(arrayITypes.Contains(InvalidType.Prefs) || isAll) {\n\t\t\t\tSetTitleAnew();","After a save on this computer.");
			StringAssert.Contains(source,"PrefC.InvalidateVerboseLogging();\n\t\t\t\tSetTitleAnew();","After another computer's signal.");
			StringAssert.Contains(source,"Text=PatientL.GetMainTitleAnew();");
			string patientL=File.ReadAllText(Path.Combine(FindRepoRoot(),"OpenPmsDental","Logic","PatientL.cs"));
			Assert.AreEqual(1,patientL.Split("Sites.GetDescription(").Length-1,"One function decides about the site.");
		}
		#endregion Show Site

		#region The text that confirms an opt-out
		private static SystemCapabilities MakeCapabilities(params string[] arrayFeatures) {
			SystemPart systemPart=new SystemPart { Name="comm" };
			systemPart.Resources=new List<SystemPartResourcesItem> { new SystemPartResourcesItem { Path="/comm/optouts",Since="1.0",Features=arrayFeatures.ToList() } };
			return new SystemCapabilities { Parts=new List<SystemPart> { systemPart } };
		}

		private static void WithFamilyPage(Action<UserControlFamilyGeneral> action) {
			AccessRig.Run(() => {
				using UserControlFamilyGeneral userControlFamilyGeneral=new UserControlFamilyGeneral { ListPrefValSyncs=GetSyncs() };
				userControlFamilyGeneral.FillFamilyGeneral();
				action(userControlFamilyGeneral);
			});
		}

		private static List<PrefValSync> GetSyncs() {
			return Enum.GetValues<PrefName>().Select(x => new PrefValSync { PrefName_=x,PrefVal=PrefC.GetRawOrDefault(x.ToString(),"") }).ToList();
		}

		[TestMethod]
		public void TheBox_IsGreyed_UnlessTheApiSavesPatientsAndSendsTheText() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.TextOptOutSendNotification,"1"));
			void AssertBox(bool isEnabled,string message) {
				WithFamilyPage(x => {
					OpenPmsDental.UI.CheckBox checkBox=AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkDoSendOptOutText");
					Assert.AreEqual(isEnabled,checkBox.Enabled,message);
					Assert.IsTrue(checkBox.Checked,"Its stored value shows, and stays.");
					Assert.AreEqual("Text the patient once to confirm it when staff change 'Text OK' from 'Yes' to 'No'",checkBox.Text);
					Assert.AreEqual("Not in the quiet hours, and not when the patient texted STOP, which is confirmed already.",
						AccessRig.Get<ToolTip>(x,"_toolTipOptOutText").GetToolTip(checkBox));
					//The group shows the tip of a greyed box.
					AccessRig.Call(x,"groupBoxPatientEdit_MouseMove",x,new MouseEventArgs(MouseButtons.None,0,checkBox.Left+2,checkBox.Top+2,0));
					Assert.AreEqual(!isEnabled,AccessRig.Get<bool>(x,"_isOptOutTextTipShown"));
					AccessRig.Call(x,"groupBoxPatientEdit_MouseMove",x,new MouseEventArgs(MouseButtons.None,0,checkBox.Left+2,checkBox.Bottom+3,0));
					Assert.IsFalse(AccessRig.Get<bool>(x,"_isOptOutTextTipShown"));
				});
			}
			OptOutTextL.FuncGetCapabilitiesOverride=() => MakeCapabilities("OptOutText");
			AssertBox(false,"The program saves patients itself.");
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;
			AssertBox(true,"");
			OptOutTextL.FuncGetCapabilitiesOverride=() => MakeCapabilities("SomethingElse");
			AssertBox(false,"This API does not send it.");
			OptOutTextL.FuncGetCapabilitiesOverride=() => null;
			AssertBox(false,"No answer of the API.");
			Assert.AreEqual("Needs the OpenPMS API.",UserControlFamilyGeneral.TIP_NEEDS_API);
		}
		#endregion The text that confirms an opt-out

		#region Signed payment plans as PDF
		[TestMethod]
		public void ThePaymentPlanBox_IsNotShown_AndItsValueStays() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.PayPlanSaveSignedToPdf,"1"),(PrefName.AllowEmailCCReceipt,"0"));
			AccessRig.Run(() => {
				using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-4000,0),ShowInTaskbar=false };
				UserControlAccountPayments userControlAccountPayments=new UserControlAccountPayments { ListPrefValSyncs=GetSyncs() };
				form.Controls.Add(userControlAccountPayments);
				userControlAccountPayments.FillAccountPayments();
				form.Show();
				Assert.IsTrue(AccessRig.Get<Control>(userControlAccountPayments,"checkPayPlansUseSheets").Visible);
				Assert.IsFalse(AccessRig.Get<Control>(userControlAccountPayments,"checkPayPlanSaveSignedPdf").Visible);
				AccessRig.Get<OpenPmsDental.UI.CheckBox>(userControlAccountPayments,"checkAllowEmailCCReceipt").Checked=true;
				Assert.IsTrue(userControlAccountPayments.SaveAccountPayments());
				form.Close();
			});
			Assert.AreEqual("1",ScratchDb.GetPrefRaw("AllowEmailCCReceipt"));
			Assert.AreEqual("1",ScratchDb.GetPrefRaw("PayPlanSaveSignedToPdf"));
		}

		///<summary>The line of an old charge logic and "Hide Due Now" have one row: one of them shows, so there is neither a gap nor one over the other.</summary>
		[TestMethod]
		public void ThePaymentPlanGroup_HasNoEmptyRow() {
			foreach((string version,string shown,string hidden) in new[] { ("2","checkHideDueNow","label27"),("1","label27","checkHideDueNow"),("4","label27","checkHideDueNow") }) {
				using PrefsFor prefsFor=new PrefsFor((PrefName.PayPlansVersion,version));
				AccessRig.Run(() => {
					using Form form=new Form { StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-4000,0),ShowInTaskbar=false };
					UserControlAccountPayments userControlAccountPayments=new UserControlAccountPayments { ListPrefValSyncs=GetSyncs() };
					form.Controls.Add(userControlAccountPayments);
					userControlAccountPayments.FillAccountPayments();
					userControlAccountPayments.FillSynced();
					form.Show();
					Assert.IsTrue(AccessRig.Get<Control>(userControlAccountPayments,shown).Visible,version);
					Assert.IsFalse(AccessRig.Get<Control>(userControlAccountPayments,hidden).Visible,version);
					List<int> listTops=AccessRig.Get<Control>(userControlAccountPayments,"groupBoxPayPlans").Controls.Cast<Control>().Where(x => x.Visible).Select(x => x.Top).Distinct()
						.OrderBy(x => x).ToList();
					for(int i=1;i<listTops.Count;i++) {
						Assert.IsTrue(listTops[i]-listTops[i-1]<=27,"An empty row above "+listTops[i]+", charge logic "+version);
					}
					form.Close();
				});
			}
		}
		#endregion Signed payment plans as PDF

		private static string FindRepoRoot() {
			DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !Directory.Exists(Path.Combine(directoryInfo.FullName,"db","migrations"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository root was not found.");
		}
	}
}

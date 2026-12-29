// MA-ROUTE-PREFS (docs/port-notes/MA-ROUTE-PREFS.md): the windows that save preferences with the area switched on: one request for a Save, nothing written to the database, no
// line and no signal of the program's own, and the window open after a refusal. On this run's scratch database (ScratchDb); the OpenPMS API's answer is made here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace ODOPTSTests {
	[TestClass]
	public class PreferencesRoutedWindowTests {
		private Dictionary<string,string> _dictPrefsBefore=null!;
		private long _securityLogNum;
		private readonly List<JsonObject> _listBodies=new List<JsonObject>();
		private readonly List<string> _listShown=new List<string>();
		private ApiException? _refusal;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_dictPrefsBefore=GetPrefs();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup,EnumPermType.ShowFeatures,EnumPermType.Billing));
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Preferences;
			PreferenceSave.FuncAnswerOverride=Answer;
			//The API's writes would be in the database: here they are not, so nothing is read again.
			PreferenceSave.ActionReadAgainOverride=() => { };
			PrefsL.ActionShowOverride=_listShown.Add;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=x => false;//as ScratchDb sets it for every class of this project
			PreferenceSave.FuncAnswerOverride=null;
			PreferenceSave.ActionReadAgainOverride=null;
			PrefsL.ActionShowOverride=null;
			if(_dictPrefsBefore==null) {
				return;
			}
			foreach(KeyValuePair<string,string> pair in GetPrefs()) {
				if(!_dictPrefsBefore.TryGetValue(pair.Key,out string? value)) {
					DataCore.NonQ("DELETE FROM preference WHERE PrefName='"+POut.String(pair.Key)+"'");
				}
				else if(value!=pair.Value) {
					ScratchDb.SetPrefRaw(pair.Key,value);
				}
			}
			Prefs.RefreshCache();
			ForkSettings.ClearCache();
		}

		private static Dictionary<string,string> GetPrefs() {
			return DataCore.GetTable("SELECT PrefName,ValueString FROM preference").Select().ToDictionary(x => x["PrefName"].ToString()!,x => x["ValueString"].ToString()!);
		}

		private PreferencesSaved Answer(JsonObject body) {
			_listBodies.Add(body);
			if(_refusal!=null) {
				ApiException refusal=_refusal;
				_refusal=null;
				throw refusal;
			}
			return new PreferencesSaved();
		}

		///<summary>"PrefName=ValueString (ValueOld)" of each item of the only request, and "Key=Value" of each setting of the program's own.</summary>
		private List<string> GetSent() {
			JsonObject body=_listBodies.Single();
			List<string> listSent=(body["Items"] as JsonArray??new JsonArray()).Select(x => x!["PrefName"]+"="+x["ValueString"]+" ("+x["ValueOld"]+")").ToList();
			listSent.AddRange((body["ProgramSettings"] as JsonArray??new JsonArray()).Select(x => x!["SettingKey"]+"="+x["SettingValue"]));
			return listSent;
		}

		private void AssertDatabaseIsAsItWas(Dictionary<string,string> dictPrefs) {
			CollectionAssert.AreEqual(new string[0],GetPrefs().Where(x => !dictPrefs.TryGetValue(x.Key,out string? value) || value!=x.Value).Select(x => x.Key+"="+x.Value).ToList());
			CollectionAssert.AreEqual(new string[0],DataCore.GetTable("SELECT LogText FROM securitylog WHERE SecurityLogNum>"+POut.Long(_securityLogNum)).Select()
				.Select(x => x["LogText"].ToString()).ToList());
		}

		private static T Page<T>(FormPreferences formPreferences) {
			return AccessRig.Get<T>(formPreferences,"u"+typeof(T).Name.Substring(1));
		}

		///<summary>Opens Setup, Preferences, lets the test change it and presses Save, as often as actionsChange has entries.</summary>
		private static DialogResult SavePreferences(params Action<FormPreferences>[] actionsChange) {
			DialogResult dialogResult=DialogResult.None;
			AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				dialogResult=formPreferences.ShowDialog();
			},new[] { DialogResult.OK,DialogResult.Yes },form => {
				if(form is FormPreferences formPreferences) {
					foreach(Action<FormPreferences> action in actionsChange) {
						action(formPreferences);
						AccessRig.Call(formPreferences,"butSave_Click");
					}
				}
			});
			return dialogResult;
		}

		private static void SetChecked(object window,string field,bool isChecked) {
			AccessRig.Get<OpenPmsDental.UI.CheckBox>(window,field).Checked=isChecked;
		}

		#region The Preferences window
		private static void ChangeFourPages(FormPreferences formPreferences) {
			AccessRig.Get<Control>(Page<UserControlMainWindow>(formPreferences),"textMainWindowTitle").Text="Synthetic Dental";
			SetChecked(Page<UserControlApptGeneral>(formPreferences),"checkBrokenApptCommLog",true);
			SetChecked(Page<UserControlEnterpriseGeneral>(formPreferences),"checkEnterpriseCommlogOmitDefaults",true);
			SetChecked(Page<UserControlChartGeneral>(formPreferences),"checkToothChartShowCompletedExtractions",!ToothChartExtractionGraphic.IsOn());
			UserControlAccountPayments userControlAccountPayments=Page<UserControlAccountPayments>(formPreferences);
			SetChecked(userControlAccountPayments,"checkOnlinePaymentsMarkAsProcessed",true);
			SetChecked(userControlAccountPayments,"checkPaymentsPromptForPayType",true);
			AccessRig.Call(userControlAccountPayments,"checkPaymentsPromptForPayType_Click");
		}

		private void SetPrefsOfFourPages() {
			ScratchDb.SetPrefRaw("MainWindowTitle","Before");
			ScratchDb.SetPrefRaw("BrokenApptCommLog","0");
			ScratchDb.SetPrefRaw("EnterpriseCommlogOmitDefaults","0");
			ScratchDb.SetPrefRaw("OnlinePaymentsMarkAsProcessed","0");
			ScratchDb.SetPrefRaw("PaymentsPromptForPayType","0");
		}

		[TestMethod]
		public void Preferences_IsOneRequest_OfEveryPage() {
			SetPrefsOfFourPages();
			Dictionary<string,string> dictPrefs=GetPrefs();
			bool isExtractionsOn=ToothChartExtractionGraphic.IsOn();
			int count=AccessRig.CountPrefSignals(() => Assert.AreEqual(DialogResult.OK,SavePreferences(ChangeFourPages)));
			CollectionAssert.AreEquivalent(new[] { "MainWindowTitle=Synthetic Dental (Before)","BrokenApptCommLog=1 (0)","EnterpriseCommlogOmitDefaults=1 (0)",
				"OnlinePaymentsMarkAsProcessed=1 (0)","PaymentsPromptForPayType=1 (0)",ToothChartExtractionGraphic.KEY_NAME+"="+POut.Bool(!isExtractionsOn) },GetSent());
			AssertDatabaseIsAsItWas(dictPrefs);
			Assert.AreEqual(1,count,"This computer reads them again,");
			Assert.IsTrue(OpenPmsDentalBusiness.Api.SetupLists.SetupListSignals.IsSentByApi(InvalidType.Prefs),"and the API told the others.");
			Assert.AreEqual("Synthetic Dental",PrefC.GetString(PrefName.MainWindowTitle));
			Assert.AreEqual(0,_listShown.Count);
		}

		[TestMethod]
		public void Preferences_APageThatRefuses_NothingIsSent_AndTheNextSaveSendsAll() {
			SetPrefsOfFourPages();
			Dictionary<string,string> dictPrefs=GetPrefs();
			Assert.AreEqual(DialogResult.OK,SavePreferences(x => {
				ChangeFourPages(x);
				AccessRig.Get<Control>(Page<UserControlOrtho>(x),"textOrthoMonthsTreat").Text="999";//a later page
			},x => {
				Assert.AreEqual(0,_listBodies.Count);
				AccessRig.Get<Control>(Page<UserControlOrtho>(x),"textOrthoMonthsTreat").Text=PrefC.GetString(PrefName.OrthoDefaultMonthsTreat);
			}));
			Assert.AreEqual(6,GetSent().Count);
			AssertDatabaseIsAsItWas(dictPrefs);
		}

		[TestMethod]
		public void Preferences_Refused_TheWindowStaysOpen_AndSaveSendsTheSameAgain() {
			SetPrefsOfFourPages();
			_refusal=new ApiException("savePreferences",403,"not_granted","req-1","You may not change this.");
			Assert.AreEqual(DialogResult.OK,SavePreferences(ChangeFourPages,x => {
				Assert.AreEqual(DialogResult.None,x.DialogResult);
				Assert.AreEqual(1,_listShown.Count);
				Assert.AreEqual("Before",PrefC.GetString(PrefName.MainWindowTitle));
			}));
			Assert.AreEqual(2,_listBodies.Count);
			Assert.AreEqual(_listBodies[0].ToJsonString(),_listBodies[1].ToJsonString());
		}

		[TestMethod]
		public void Preferences_TheReadOnlyServer_StaysWithTheProgram_AfterTheRequest() {
			foreach(string prefName in new[] { "ReadOnlyServerDbName","ReadOnlyServerMySqlUser","ReadOnlyServerMySqlPassHash","ReadOnlyServerURI" }) {
				ScratchDb.SetPrefRaw(prefName,"");
			}
			ScratchDb.SetPrefRaw("ReadOnlyServerCompName","127.0.0.1");
			SetPrefsOfFourPages();
			void Change(FormPreferences formPreferences) {
				SetChecked(Page<UserControlApptGeneral>(formPreferences),"checkBrokenApptCommLog",true);
				SetChecked(Page<UserControlServerConnections>(formPreferences),"checkUseReadOnlyServer",false);
			}
			_refusal=new ApiException("savePreferences",403,"not_granted","req-1","You may not change this.");
			int count=AccessRig.CountPrefSignals(() => Assert.AreEqual(DialogResult.OK,SavePreferences(Change,
				x => Assert.AreEqual("127.0.0.1",ScratchDb.GetPrefRaw("ReadOnlyServerCompName"),"Not before the rest is saved."))));
			Assert.AreEqual("",ScratchDb.GetPrefRaw("ReadOnlyServerCompName"));
			Assert.AreEqual("0",ScratchDb.GetPrefRaw("BrokenApptCommLog"),"The API's.");
			Assert.AreEqual(1,count,"The program tells of what it wrote itself.");
		}

		///<summary>READS-SETUP: a program that reads through the OpenPMS API doesn't offer the servers, which are set up at the host, and its Save leaves them.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Preferences_TheServers_AreOfferedOnlyWithoutTheApi(bool isRead) {
			ScratchDb.SetPrefRaw("ShowFeatureEnterprise","1");
			ScratchDb.SetPrefRaw("ReadOnlyServerCompName","127.0.0.1");
			ScratchDb.SetPrefRaw("ReadOnlyServerURI","");
			SetPrefsOfFourPages();
			Dictionary<string,string> dictPrefs=GetPrefs();
			List<string> listTitles=new List<string>();
			ApiRouting.FuncIsReadRoutedOverride=x => isRead && x==ApiArea.Security;
			try {
				Assert.AreEqual(DialogResult.OK,SavePreferences(x => {
					foreach(TreeNode treeNode in AccessRig.Get<TreeView>(x,"treeMain").Nodes) {
						listTitles.Add(treeNode.Text);
						listTitles.AddRange(treeNode.Nodes.Cast<TreeNode>().Select(y => treeNode.Text+", "+y.Text));
					}
					SetChecked(Page<UserControlApptGeneral>(x),"checkBrokenApptCommLog",true);
				}));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			Assert.AreEqual(!isRead,listTitles.Contains("Server Connections - General"));
			Assert.AreEqual(!isRead,listTitles.Contains("Enterprise - General, Reports"));
			Assert.IsTrue(listTitles.Contains("Enterprise - General, Manage"));
			CollectionAssert.AreEqual(new[] { "BrokenApptCommLog=1 (0)" },GetSent());
			AssertDatabaseIsAsItWas(dictPrefs);
		}
		#endregion The Preferences window

		///<summary>What the API changes with a setting is not all in its answer: this computer reads the preferences again after every save.</summary>
		[TestMethod]
		public void AfterASave_ThisComputerHasWhatTheApiChangedWithIt() {
			ScratchDb.SetPrefRaw("AppointmentTimeArrivedTrigger","0");
			ScratchDb.SetPrefRaw("ApptConfirmExcludeERemind","5");
			ScratchDb.SetPrefRaw("ApptConfirmByodEnabled","5");
			PreferenceSave.ActionReadAgainOverride=null;
			PreferenceSave.FuncAnswerOverride=body => {//the API writes the database
				DataCore.NonQ("UPDATE preference SET ValueString='22' WHERE PrefName='AppointmentTimeArrivedTrigger'");
				DataCore.NonQ("UPDATE preference SET ValueString='5,22' WHERE PrefName IN ('ApptConfirmExcludeERemind','ApptConfirmByodEnabled')");
				return Answer(body);
			};
			Assert.IsTrue(PrefsL.TrySave(new PrefsShown(),() => {
				if(Prefs.UpdateLong(PrefName.AppointmentTimeArrivedTrigger,22)) {
					ApptStatusTriggers.AddToLists(PrefName.AppointmentTimeArrivedTrigger,22);
				}
			}));
			CollectionAssert.AreEqual(new[] { "AppointmentTimeArrivedTrigger=22 (0)" },GetSent());
			Assert.AreEqual("5,22",PrefC.GetString(PrefName.ApptConfirmExcludeERemind));
			Assert.AreEqual("5,22",PrefC.GetString(PrefName.ApptConfirmByodEnabled));
		}

		#region Other windows
		///<summary>A window filled and saved without being shown.</summary>
		private static DialogResult SaveWindow<T>(Action<T> actionChange,string load) where T:Form,new() {
			DialogResult dialogResult=DialogResult.None;
			AccessRig.Run(() => {
				using T form=new T();
				AccessRig.Call(form,load);
				actionChange(form);
				AccessRig.Call(form,"butSave_Click");
				dialogResult=form.DialogResult;
			});
			return dialogResult;
		}

		[TestMethod]
		public void ShowFeatures_WithClinics_IsOneRequest() {
			ScratchDb.SetPrefRaw("EasyNoClinics","1");
			ScratchDb.SetPrefRaw("EasyHideCapitation","1");
			ScratchDb.SetPrefRaw("ShowFeatureLateCharges","0");
			Dictionary<string,string> dictPrefs=GetPrefs();
			Assert.AreEqual(DialogResult.OK,SaveWindow<FormShowFeatures>(x => {
				SetChecked(x,"checkEnableClinics",true);
				SetChecked(x,"checkCapitation",true);
			},"FormShowFeatures_Load"));
			CollectionAssert.AreEquivalent(new[] { "EasyNoClinics=0 (1)","EasyHideCapitation=0 (1)" },GetSent());
			AssertDatabaseIsAsItWas(dictPrefs);
		}

		///<summary>SETTINGS-PLACES: the settings that came from Preferences go the same way, and the API writes the line.</summary>
		[TestMethod]
		public void Allocations_IsOneRequest_WithoutALineOfTheProgram() {
			ScratchDb.SetPrefRaw("IncomeTransfersLimitToPatPayments","0");
			ScratchDb.SetPrefRaw("AllowPrepayProvider","0");
			long securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			Dictionary<string,string> dictPrefs=GetPrefs();
			Assert.AreEqual(DialogResult.OK,SaveWindow<FormAllocationsSetup>(x => {
				SetChecked(x,"checkIncomeTransfersLimitToPatPayments",true);
				SetChecked(x,"checkAllowPrepayProvider",true);
			},"FormAllocationsSetup_Load"));
			CollectionAssert.AreEquivalent(new[] { "IncomeTransfersLimitToPatPayments=1 (0)","AllowPrepayProvider=1 (0)" },GetSent());
			AssertDatabaseIsAsItWas(dictPrefs);
			Assert.AreEqual(0,AccessRig.LogTexts(securityLogNum,EnumPermType.Setup).Count);
		}

		[TestMethod]
		public void GlobalLock_IsOneRequest_WithoutALineOfTheProgram() {
			ScratchDb.SetPrefRaw("SecurityLockDays","0");
			ScratchDb.SetPrefRaw("SecurityLockDate","0001-01-01");
			Dictionary<string,string> dictPrefs=GetPrefs();
			Assert.AreEqual(DialogResult.OK,SaveWindow<FormSecurityLock>(x => AccessRig.Get<Control>(x,"textDays").Text="30","FormSecurityLock_Load"));
			CollectionAssert.AreEqual(new[] { "SecurityLockDays=30 (0)" },GetSent());
			AssertDatabaseIsAsItWas(dictPrefs);
		}

		[TestMethod]
		public void GlobalSecurity_StrongPasswordsOff_LeavesTheUsersMarksToTheApi() {
			ScratchDb.SetPrefRaw("PasswordsMustBeStrong","1");
			ScratchDb.SetPrefRaw("SecurityBadgesRequirePassword","0");
			Userod userod=AccessRig.NewUser(actionFill:x => x.PasswordIsStrong=true);
			Dictionary<string,string> dictPrefs=GetPrefs();
			Assert.AreEqual(DialogResult.OK,SaveWindow<FormGlobalSecurity>(x => {
				SetChecked(x,"checkPasswordsMustBeStrong",false);
				SetChecked(x,"checkBadgeLogIn",true);
			},"FormGlobalSecurity_Load"));
			List<string> listSent=GetSent();
			CollectionAssert.IsSubsetOf(new[] { "PasswordsMustBeStrong=0 (1)","SecurityBadgesRequirePassword=1 (0)" },listSent);
			Assert.AreEqual(2,listSent.Count(x => !x.StartsWith("DefaultUserGroup",StringComparison.Ordinal)),string.Join(", ",listSent));
			Assert.AreEqual("1",AccessRig.UserValue("PasswordIsStrong",userod.UserNum));
			AssertDatabaseIsAsItWas(dictPrefs);
		}

		///<summary>SETTINGS-PLACES: Report Setup alone has it.</summary>
		[TestMethod]
		public void ReportSetup_TheReportingServer_StaysWithTheProgram_AfterTheRequest() {
			foreach(string prefName in new[] { "ReportingServerDbName","ReportingServerMySqlUser","ReportingServerMySqlPassHash","ReportingServerURI" }) {
				ScratchDb.SetPrefRaw(prefName,"");
			}
			ScratchDb.SetPrefRaw("ReportingServerCompName","127.0.0.1");
			ScratchDb.SetPrefRaw("ReportsShowPatNum","0");
			void Save() {
				AccessRig.Run(() => {
					using FormReportSetup formReportSetup=new FormReportSetup(0,false);
					AccessRig.Call(formReportSetup,"FormReportSetup_Load");
					SetChecked(formReportSetup,"checkReportsShowPatNum",true);
					SetChecked(formReportSetup,"checkUseReportServer",false);
					AccessRig.Call(formReportSetup,"butSave_Click");
				});
			}
			_refusal=new ApiException("savePreferences",403,"not_granted","req-1","You may not change this.");
			Save();
			Assert.AreEqual("127.0.0.1",ScratchDb.GetPrefRaw("ReportingServerCompName"),"Not before the rest is saved.");
			_listBodies.Clear();
			Save();
			Assert.AreEqual("",ScratchDb.GetPrefRaw("ReportingServerCompName"));
			CollectionAssert.Contains(GetSent(),"ReportsShowPatNum=1 (0)");
			Assert.AreEqual("0",ScratchDb.GetPrefRaw("ReportsShowPatNum"),"The API's.");
		}

		///<summary>READS-SETUP: as Preferences_TheServers_AreOfferedOnlyWithoutTheApi.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ReportSetup_TheReportServer_IsOfferedOnlyWithoutTheApi(bool isRead) {
			ScratchDb.SetPrefRaw("ReportingServerCompName","127.0.0.1");
			ScratchDb.SetPrefRaw("ReportingServerURI","");
			ScratchDb.SetPrefRaw("ReportsShowPatNum","0");
			Dictionary<string,string> dictPrefs=GetPrefs();
			ApiRouting.FuncIsReadRoutedOverride=x => isRead && x==ApiArea.Security;
			try {
				AccessRig.Run(() => {
					using FormReportSetup formReportSetup=new FormReportSetup(0,false) { IsReportServerShown=true };
					AccessRig.Call(formReportSetup,"FormReportSetup_Load");
					OpenPmsDental.UI.TabControl tabControl=AccessRig.Get<OpenPmsDental.UI.TabControl>(formReportSetup,"tabControl1");
					Assert.AreEqual(!isRead,tabControl.TabPages.Contains(AccessRig.Get<OpenPmsDental.UI.TabPage>(formReportSetup,"tabReportServer")));
					Assert.AreEqual(isRead ? 3 : 4,tabControl.TabPages.Count);
					Assert.AreEqual(isRead ? 0 : 2,tabControl.SelectedIndex);
					SetChecked(formReportSetup,"checkReportsShowPatNum",true);
					AccessRig.Call(formReportSetup,"butSave_Click");
				});
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			CollectionAssert.AreEqual(new[] { "ReportsShowPatNum=1 (0)" },GetSent());
			AssertDatabaseIsAsItWas(dictPrefs);
		}

		[TestMethod]
		public void Refused_AWindowStaysOpen() {
			ScratchDb.SetPrefRaw("UnschedDaysPast","365");
			ScratchDb.SetPrefRaw("UnschedDaysFuture","-1");
			_refusal=new ApiException("savePreferences",403,"not_granted","req-1","You may not change this.");
			Assert.AreEqual(DialogResult.None,SaveWindow<FormUnschedListSetup>(x => AccessRig.Get<Control>(x,"textDaysPast").Text="90","FormUnschedListSetup_Load"));
			CollectionAssert.AreEqual(new[] { "UnschedDaysPast=90 (365)" },GetSent());
			Assert.AreEqual(1,_listShown.Count);
			Assert.AreEqual(365,PrefC.GetInt(PrefName.UnschedDaysPast));
		}
		#endregion Other windows
	}
}

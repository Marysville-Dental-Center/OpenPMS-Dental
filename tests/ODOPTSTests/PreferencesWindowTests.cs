// BUGS-PREFERENCES (docs/specs/api-preferences.md, section 6; docs/port-notes/BUGS-PREFERENCES.md): Setup > Preferences opened, changed and saved on this
// run's scratch database (ScratchDb), and the other windows that save preferences. Made-up values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class PreferencesWindowTests {
		private static readonly DialogResult[] _arrayYes=new[] { DialogResult.OK,DialogResult.Yes };
		private static readonly DialogResult[] _arrayNo=new[] { DialogResult.Cancel,DialogResult.No,DialogResult.OK };
		private Dictionary<string,string> _dictPrefsBefore=null!;
		private long _securityLogNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_dictPrefsBefore=GetPrefs();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
			Mark();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_dictPrefsBefore==null) {
				return;
			}
			Dictionary<string,string> dictPrefs=GetPrefs();
			foreach(string prefName in dictPrefs.Keys) {
				if(!_dictPrefsBefore.TryGetValue(prefName,out string? value)) {
					DataCore.NonQ("DELETE FROM preference WHERE PrefName='"+POut.String(prefName)+"'");
				}
				else if(value!=dictPrefs[prefName]) {
					ScratchDb.SetPrefRaw(prefName,value);
				}
			}
			Prefs.RefreshCache();
		}

		private void Mark() {
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
		}

		private static Dictionary<string,string> GetPrefs() {
			return DataCore.GetTable("SELECT PrefName,ValueString FROM preference").Select().ToDictionary(x => x["PrefName"].ToString()!,x => x["ValueString"].ToString()!);
		}

		private static string? Pref(PrefName prefName) {
			return ScratchDb.GetPrefRaw(prefName.ToString());
		}

		private List<string> LogTexts() {
			return DataCore.GetTable("SELECT LogText FROM securitylog WHERE SecurityLogNum>"+POut.Long(_securityLogNum)+" ORDER BY SecurityLogNum")
				.Select().Select(x => x["LogText"].ToString()!).ToList();
		}

		///<summary>Opens the window, lets the test change it, and presses Save. Returns the texts of the message boxes. The window closes also when a page refuses.</summary>
		private static List<string> Save(Action<FormPreferences>? actionChange=null,DialogResult[]? arrayAnswers=null,bool isSaved=true) {
			DialogResult dialogResult=DialogResult.None;
			List<string> listMessages=AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				dialogResult=formPreferences.ShowDialog();
			},arrayAnswers??_arrayYes,form => {
				if(form is FormPreferences formPreferences) {
					actionChange?.Invoke(formPreferences);
					AccessRig.Call(formPreferences,"butSave_Click");
				}
			});
			Assert.AreEqual(isSaved,dialogResult==DialogResult.OK,string.Join("\r\n",listMessages));
			return listMessages;
		}

		private static T Page<T>(FormPreferences formPreferences) {
			return AccessRig.Get<T>(formPreferences,"u"+typeof(T).Name.Substring(1));
		}

		private static void SetText<T>(FormPreferences formPreferences,string field,string text) {
			AccessRig.Get<Control>(Page<T>(formPreferences)!,field).Text=text;
		}

		private static void SetChecked<T>(FormPreferences formPreferences,string field,bool isChecked) {
			AccessRig.Get<OpenPmsDental.UI.CheckBox>(Page<T>(formPreferences)!,field).Checked=isChecked;
		}

		///<summary>As a click: the box changes, then its handler runs.</summary>
		private static void Click<T>(FormPreferences formPreferences,string field,bool isChecked,string? handler=null) {
			SetChecked<T>(formPreferences,field,isChecked);
			AccessRig.Call(Page<T>(formPreferences)!,handler??field+"_Click");
		}

		#region What a save writes (1, 2, 6)
		[TestMethod]
		public void NothingChanged_WritesNothing_AndTellsNobody() {
			//As the values were saved on another day (6).
			ScratchDb.SetPrefRaw("DynamicPayPlanRunTime","2019-01-01 09:00:00");
			ScratchDb.SetPrefRaw("RecurringChargesAutomatedTime","2018-01-01 09:00:00");
			ScratchDb.SetPrefRaw("RepeatingChargesAutomatedTime","2018-01-01 08:00:00");
			ScratchDb.SetPrefRaw("ShowIDinTitleBar","2");//a value the window shows as another one
			ScratchDb.SetPrefRaw("PatientSelectSearchMinChars","0");
			ScratchDb.SetPrefRaw("PayPlansVersion","1");
			ScratchDb.SetPrefRaw("PayPlanHideDueNow","1");
			ScratchDb.SetPrefRaw("ApptConfirmByodEnabled","");//taken out on purpose (13)
			Dictionary<string,string> dictPrefs=GetPrefs();
			int count=AccessRig.CountPrefSignals(() => Save());
			CollectionAssert.AreEqual(new string[0],GetPrefs().Where(x => !dictPrefs.TryGetValue(x.Key,out string? value) || value!=x.Value)
				.Select(x => x.Key+": "+(dictPrefs.TryGetValue(x.Key,out string? valueOld) ? valueOld : "(no row)")+" to "+x.Value).ToList());
			Assert.AreEqual(0,count,"signals");
			CollectionAssert.AreEqual(new string[0],LogTexts());
		}

		[TestMethod]
		public void AnotherComputersChange_OfASettingNotTouchedHere_Stays() {
			ScratchDb.SetPrefRaw("MainWindowTitle","Before");
			ScratchDb.SetPrefRaw("BrokenApptCommLog","0");
			Save(x => {
				ScratchDb.SetPrefRaw("MainWindowTitle","Theirs");//and this computer hears of it: the cache is read again
				SetChecked<UserControlApptGeneral>(x,"checkBrokenApptCommLog",true);
			});
			Assert.AreEqual("Theirs",Pref(PrefName.MainWindowTitle));
			Assert.AreEqual("1",Pref(PrefName.BrokenApptCommLog));
		}

		[TestMethod]
		public void BothChangedIt_TheWindowSaysWhich_AndNoKeepsTheirs() {
			ScratchDb.SetPrefRaw("MainWindowTitle","Before");
			List<string> listMessages=Save(x => {
				ScratchDb.SetPrefRaw("MainWindowTitle","Theirs");
				SetText<UserControlMainWindow>(x,"textMainWindowTitle","Mine");
			},_arrayNo);
			Assert.AreEqual("Theirs",Pref(PrefName.MainWindowTitle));
			Assert.AreEqual(1,listMessages.Count,string.Join("\r\n",listMessages));
			StringAssert.Contains(listMessages[0],"Main Window - General: Title Text");
		}

		[TestMethod]
		public void BothChangedIt_YesSavesMine() {
			ScratchDb.SetPrefRaw("MainWindowTitle","Before");
			ScratchDb.SetPrefRaw("PaymentsPromptForPayType","0");
			List<string> listMessages=Save(x => {
				ScratchDb.SetPrefRaw("MainWindowTitle","Theirs");
				ScratchDb.SetPrefRaw("PaymentsPromptForPayType","1");
				SetText<UserControlMainWindow>(x,"textMainWindowTitle","Mine");
				Click<UserControlAccountPayments>(x,"checkPaymentsPromptForPayType",true);//the same as theirs: no question
			});
			Assert.AreEqual("Mine",Pref(PrefName.MainWindowTitle));
			Assert.AreEqual("1",Pref(PrefName.PaymentsPromptForPayType));
			Assert.AreEqual(1,listMessages.Count,string.Join("\r\n",listMessages));
			Assert.IsFalse(listMessages[0].Contains("Payment"),listMessages[0]);
		}

		[TestMethod]
		public void ASettingOfTwoPages_ReachesTheOtherComputers() {
			//So that no time of another day hides it (6).
			foreach(string prefName in new[] { "DynamicPayPlanRunTime","RecurringChargesAutomatedTime","RepeatingChargesAutomatedTime" }) {
				ScratchDb.SetPrefRaw(prefName,DateTime.Today.ToString("yyyy-MM-dd")+" 09:00:00");
			}
			ScratchDb.SetPrefRaw("PaymentsPromptForPayType","0");
			Save();
			int count=AccessRig.CountPrefSignals(() => Save(x => Click<UserControlAccountPayments>(x,"checkPaymentsPromptForPayType",true)));
			Assert.AreEqual("1",Pref(PrefName.PaymentsPromptForPayType));
			Assert.AreEqual(1,count);
		}

		[TestMethod]
		public void LeavingATimeBoxUnchanged_IsNoChange() {
			ScratchDb.SetPrefRaw("AgingServiceTimeDue","2026-01-01 02:00:00");
			Save(x => AccessRig.Call(Page<UserControlAccountGeneral>(x),"TextAgingServiceTimeDue_Validating"));
			Assert.AreEqual("2026-01-01 02:00:00",Pref(PrefName.AgingServiceTimeDue));
		}

		[TestMethod]
		public void ATimeThatIsChanged_IsSaved() {
			ScratchDb.SetPrefRaw("DynamicPayPlanRunTime","2019-01-01 09:00:00");
			Save(x => SetText<UserControlAccountPayments>(x,"textDynamicPayPlan","10:30 AM"));
			Assert.AreEqual(new TimeSpan(10,30,0),PIn.DateT(Pref(PrefName.DynamicPayPlanRunTime)).TimeOfDay);
		}

		[TestMethod]
		public void AgingByProcedure_IsOnWhileNobodyHasSetIt_AndIsStoredOnlyWhenItIsChanged() {
			bool isChecked=false;
			Action<FormPreferences> actionRead=x => isChecked=AccessRig.Get<OpenPmsDental.UI.CheckBox>(Page<UserControlAccountGeneral>(x),"checkAgingProcLifo").Checked;
			ScratchDb.SetPrefRaw("AgingProcLifo","0");
			Save(actionRead);
			Assert.IsTrue(isChecked,"not set counts as on");
			Assert.AreEqual("0",Pref(PrefName.AgingProcLifo));
			Save(x => SetChecked<UserControlAccountGeneral>(x,"checkAgingProcLifo",false));
			Assert.AreEqual("2",Pref(PrefName.AgingProcLifo));
			Save(actionRead);
			Assert.IsFalse(isChecked);
			Assert.AreEqual("2",Pref(PrefName.AgingProcLifo));
			Save(x => SetChecked<UserControlAccountGeneral>(x,"checkAgingProcLifo",true));
			Assert.AreEqual("1",Pref(PrefName.AgingProcLifo));
		}

		///<summary>SETUP-MENU (docs/specs/setup-menu.md): no setting is offered as an experiment.</summary>
		[TestMethod]
		public void ThePages_NameNoExperiment() {
			List<string> listNodes=new List<string>();
			Save(x => {
				foreach(TreeNode treeNode in AccessRig.Get<TreeView>(x,"treeMain").Nodes) {
					listNodes.Add(treeNode.Text);
				}
			});
			Assert.IsTrue(listNodes.Count>5);
			CollectionAssert.DoesNotContain(listNodes,"Experimental");
		}
		#endregion What a save writes (1, 2, 6)

		#region The reporting server (3, 4)
		private static readonly string[] _arrayServerPrefs=new[] { "ReportingServerCompName","ReportingServerDbName","ReportingServerMySqlUser","ReportingServerMySqlPassHash",
			"ReportingServerURI","ReportingServerSslCa" };

		private static void SetReportingServer(string compName,string dbName,string user,string password,string uri) {
			Secrets.Encrypt(password,out string passHash);
			string[] arrayValues=new[] { compName,dbName,user,passHash,uri,"" };
			for(int i=0;i<_arrayServerPrefs.Length;i++) {
				ScratchDb.SetPrefRaw(_arrayServerPrefs[i],arrayValues[i]);
			}
		}

		///<summary>Report Setup, on its Report Server tab as the line in Preferences opens it (SETTINGS-PLACES: the only window with the reporting server).</summary>
		private static void SaveReportSetup(Action<FormReportSetup>? actionChange=null) {
			DialogResult dialogResult=DialogResult.None;
			List<string> listMessages=AccessRig.Run(() => {
				using FormReportSetup formReportSetup=new FormReportSetup(0,false) { IsReportServerShown=true,StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				dialogResult=formReportSetup.ShowDialog();
			},_arrayYes,form => {
				if(form is FormReportSetup formReportSetup) {
					Assert.AreEqual("Report Server",AccessRig.Get<OpenPmsDental.UI.TabControl>(formReportSetup,"tabControl1").SelectedTab.Text);
					actionChange?.Invoke(formReportSetup);
					AccessRig.Call(formReportSetup,"butSave_Click");
				}
			});
			Assert.AreEqual(DialogResult.OK,dialogResult,string.Join("\r\n",listMessages));
		}

		[TestMethod]
		public void ReportingServer_TurnedOff_IsOff() {
			SetReportingServer("127.0.0.1","synthetic_reports","synthetic","Synthetic-1","");
			SaveReportSetup(x => AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkUseReportServer").Checked=false);
			foreach(string prefName in _arrayServerPrefs) {
				Assert.AreEqual("",ScratchDb.GetPrefRaw(prefName),prefName);
			}
			StringAssert.Contains(LogTexts()[0],"Server Name changed from 127.0.0.1 to ");
		}

		[TestMethod]
		public void ReportingServer_AMiddleTierAddress_IsShown_AndNotTouchedByASaveOfAnythingElse() {
			SetReportingServer("","","","","https://reports.example.com/");
			bool isMiddleTierShown=false;
			bool isClearSent=false;
			void Invalid(object? sender,ValidEventArgs e) {
				isClearSent|=e.ITypes.Contains(InvalidType.ConnectionStoreClear);
			}
			DataValid.EventInvalid+=Invalid;
			try {
				SaveReportSetup(x => isMiddleTierShown=AccessRig.Get<RadioButton>(x,"radioReportServerMiddleTier").Checked);
				Save();
			}
			finally {
				DataValid.EventInvalid-=Invalid;
			}
			Assert.IsTrue(isMiddleTierShown);
			Assert.IsFalse(isClearSent,"Every computer would make its connections anew.");
			Assert.AreEqual("https://reports.example.com/",ScratchDb.GetPrefRaw("ReportingServerURI"));
			CollectionAssert.AreEqual(new string[0],LogTexts());
		}

		[TestMethod]
		public void ReportingServer_AnotherPassword_IsLoggedWithoutIt_AndWithoutAnEmptyLine() {
			SetReportingServer("127.0.0.1","synthetic_reports","synthetic","Synthetic-1","");
			SaveReportSetup(x => AccessRig.Get<Control>(x,"textMysqlPass").Text="Synthetic-2");
			List<string> listTexts=LogTexts();
			Assert.IsFalse(listTexts.Any(x => x.Trim()=="" || x.Contains("Synthetic-2") || x.Contains("osd1")),string.Join("|",listTexts));
			CollectionAssert.Contains(listTexts,"Report settings have been changed.");
		}
		#endregion The reporting server (3, 4)

		#region Pages (5, 7, 8, 10, 12, 13)
		[TestMethod]
		public void PhoneNumberTable_CancelLeavesItOff() {
			ScratchDb.SetPrefRaw("PatientPhoneUsePhonenumberTable","0");
			Save(x => Click<UserControlFamilyGeneral>(x,"checkPatientPhoneUsePhonenumberTable",true,"checkPatientPhoneUsePhoneNumberTable_Click"),_arrayNo);
			Assert.AreEqual("0",Pref(PrefName.PatientPhoneUsePhonenumberTable));
		}

		[TestMethod]
		public void BrokenAppointmentProcedure_WhoseCodeIsGone_Stays() {
			if(DataCore.GetScalar("SELECT COUNT(*) FROM procedurecode WHERE ProcCode='D9986'")=="0") {
				ProcedureCodes.Insert(new ProcedureCode { ProcCode="D9986",Descript="synthetic missed",ProcTime="/",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			}
			DataCore.NonQ("UPDATE procedurecode SET ProcCode='X9987' WHERE ProcCode='D9987'");
			ProcedureCodes.RefreshCache();
			try {
				ScratchDb.SetPrefRaw("BrokenApptProcedure",((int)BrokenApptProcedure.Both).ToString());
				ScratchDb.SetPrefRaw("BrokenApptCommLog","0");
				Save(x => SetChecked<UserControlApptGeneral>(x,"checkBrokenApptCommLog",true));
				Assert.AreEqual(((int)BrokenApptProcedure.Both).ToString(),Pref(PrefName.BrokenApptProcedure));
				Assert.AreEqual("1",Pref(PrefName.BrokenApptCommLog));
			}
			finally {
				DataCore.NonQ("UPDATE procedurecode SET ProcCode='D9987' WHERE ProcCode='X9987'");
				ProcedureCodes.RefreshCache();
			}
		}

		[TestMethod]
		public void Percents_AreFrom0To100() {
			ScratchDb.SetPrefRaw("SalesTaxPercentage","7.25");
			ScratchDb.SetPrefRaw("TreatPlanDiscountPercent","5");
			foreach(string text in new[] { "250","-1","NaN" }) {
				Assert.AreEqual(1,Save(x => SetText<UserControlAccountAdjustments>(x,"textTaxPercent",text),isSaved:false).Count,"Sales tax "+text);
				Assert.AreEqual(1,Save(x => SetText<UserControlTreatPlanGeneral>(x,"textDiscountPercentage",text),isSaved:false).Count,"Discount "+text);
			}
			Assert.AreEqual("7.25",Pref(PrefName.SalesTaxPercentage));
			Assert.AreEqual("5",Pref(PrefName.TreatPlanDiscountPercent));
		}

		[TestMethod]
		public void Percents_InRange_AreSaved() {
			Save(x => {
				SetText<UserControlAccountAdjustments>(x,"textTaxPercent","4.7125");//Hawaii's is not rounded
				SetText<UserControlTreatPlanGeneral>(x,"textDiscountPercentage","100");
			});
			Assert.AreEqual("4.7125",Pref(PrefName.SalesTaxPercentage));
			Assert.AreEqual(100,PIn.Double(Pref(PrefName.TreatPlanDiscountPercent)));
		}

		[TestMethod]
		public void APercentStoredOutOfRange_DoesNotStopTheOtherSettings() {
			ScratchDb.SetPrefRaw("TreatPlanDiscountPercent","-5");
			ScratchDb.SetPrefRaw("BrokenApptCommLog","0");
			Save(x => SetChecked<UserControlApptGeneral>(x,"checkBrokenApptCommLog",true));
			Assert.AreEqual("-5",Pref(PrefName.TreatPlanDiscountPercent));
			Assert.AreEqual("1",Pref(PrefName.BrokenApptCommLog));
		}

		[TestMethod]
		public void UnknownProcedureCodes_NoSavesNothingOfThePage_YesTheRest() {
			ScratchDb.SetPrefRaw("InsChecksFrequency","1");
			ScratchDb.SetPrefRaw("DiscountPlanExamCodes","");
			void Change(FormPreferences formPreferences) {
				SetChecked<UserControlTreatPlanFreqLimit>(formPreferences,"checkFrequency",false);
				SetText<UserControlTreatPlanFreqLimit>(formPreferences,"textDiscountExamCodes","X0000");
			}
			List<string> listMessages=Save(Change,_arrayNo,isSaved:false);
			StringAssert.Contains(listMessages[0],"Exam Codes: 'X0000'");
			Assert.AreEqual("1",Pref(PrefName.InsChecksFrequency));
			Save(Change);
			Assert.AreEqual("0",Pref(PrefName.InsChecksFrequency));
			Assert.AreEqual("",Pref(PrefName.DiscountPlanExamCodes),"The list stays as it was.");
		}

		[TestMethod]
		public void HideDueNow_StaysTickedWhenASettingOfTwoPagesChanges() {
			ScratchDb.SetPrefRaw("PayPlansVersion","2");
			ScratchDb.SetPrefRaw("PayPlanHideDueNow","0");
			ScratchDb.SetPrefRaw("ApptsRequireProc","0");
			Save(x => {
				SetChecked<UserControlAccountPayments>(x,"checkHideDueNow",true);
				Click<UserControlApptGeneral>(x,"checkApptsRequireProc",true);
			});
			Assert.AreEqual("1",Pref(PrefName.PayPlanHideDueNow));
		}

		[TestMethod]
		public void AnotherArrivedStatus_IsAddedToItsLists() {
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true);
			long defNumOld=listDefs[0].DefNum;
			long defNumNew=listDefs[1].DefNum;
			ScratchDb.SetPrefRaw("AppointmentTimeArrivedTrigger",defNumOld.ToString());
			ScratchDb.SetPrefRaw("AppointmentTimeSeatedTrigger",listDefs[3].DefNum.ToString());
			ScratchDb.SetPrefRaw("AppointmentTimeDismissedTrigger",listDefs[2].DefNum.ToString());
			ScratchDb.SetPrefRaw("ApptConfirmExcludeERemind",defNumOld.ToString());
			ScratchDb.SetPrefRaw("ApptConfirmExcludeEConfirm",defNumOld.ToString());
			ScratchDb.SetPrefRaw("ApptConfirmByodEnabled","");
			Save(x => {
				AccessRig.Get<OpenPmsDental.UI.ComboBox>(Page<UserControlApptAppearance>(x),"comboTimeArrived").SetSelectedDefNum(defNumNew);
				AccessRig.Get<OpenPmsDental.UI.ComboBox>(Page<UserControlApptAppearance>(x),"comboTimeSeated").SelectedIndex=0;//none
				AccessRig.Get<OpenPmsDental.UI.ComboBox>(Page<UserControlApptAppearance>(x),"comboTimeDismissed").SelectedIndex=0;
			});
			Assert.AreEqual(defNumNew.ToString(),Pref(PrefName.AppointmentTimeArrivedTrigger));
			Assert.AreEqual("0",Pref(PrefName.AppointmentTimeSeatedTrigger));
			Assert.AreEqual(defNumOld+","+defNumNew,Pref(PrefName.ApptConfirmExcludeERemind),"The old status stays.");
			Assert.AreEqual(defNumOld+","+defNumNew,Pref(PrefName.ApptConfirmExcludeEConfirm),"None adds no 0.");
			Assert.AreEqual(defNumNew.ToString(),Pref(PrefName.ApptConfirmByodEnabled));
		}
		#endregion Pages (5, 7, 8, 10, 12, 13)

		#region Other windows (11, 15, 16, 18, 19, 20, 21)
		private static string Source(params string[] arrayParts) {
			return ScratchDb.ReadRepoFile(arrayParts).Replace("\r\n","\n");
		}

		///<summary>The method whose first line has the text, to its closing brace.</summary>
		private static string Method(string source,string start) {
			int indexStart=source.IndexOf(start,StringComparison.Ordinal);
			Assert.IsTrue(indexStart>=0,"Not found: "+start);
			int indexEnd=source.IndexOf("\n\t\t}\n",indexStart,StringComparison.Ordinal);
			return source.Substring(indexStart,indexEnd-indexStart);
		}

		[TestMethod]
		public void MainWindow_LogsOnlyASave_AndTasksSetupStartsTheTaskListAnew() {
			string source=Source("OpenPmsDental","Main Modules","FormOpenDental.cs");
			string method=Method(source,"private void LaunchPrerencesWithMenuItem(");
			Assert.IsTrue(Regex.IsMatch(Method(source,"private void menuItemTask_Click("),@"ShowDialog\(\)!=DialogResult\.OK\) \{\s*return;\s*\}\s*if\(userControlTasks1\.Visible\) \{\s*userControlTasks1\.InitializeOnStartup\(\);"),
				"11: the manual refresh, which is in Tasks' setup now (SETTINGS-PLACES), works as soon as the window closes");
			Assert.IsTrue(Regex.IsMatch(method,@"if\(formPreferences\.IsTasksSaved && userControlTasks1\.Visible\) \{\s*userControlTasks1\.InitializeOnStartup\(\);"),"The same when it was opened from Preferences.");
			Assert.IsTrue(Regex.IsMatch(method,@"if\(formPreferences\.IsDataPathsShown\) \{\s*CheckCustomReports\(\);"),"Data Paths, as after the menu's.");
			StringAssert.Contains(Method(source,"private void menuItemPreferences_Click("),"LaunchPrerencesWithMenuItem(","11: the menu does the same as an alert");
			Assert.IsTrue(Regex.IsMatch(method,@"if\(isSaved && !PrefsL\.IsOn\(\)\) \{[^\r\n]*\s*SecurityLogs\.MakeLogEntry\(EnumPermType\.Setup,0,""Preferences""\);\s*\}"),"16: no line after Cancel");
		}

		[TestMethod]
		public void TimeLineColor_OpensOnItsOwnColor() {
			string method=Method(Source("OpenPmsDental","User Controls","Preferences","UserControlApptAppearance.cs"),"private void butApptLineColor_Click(");
			StringAssert.Contains(method,"_colorDialog.Color=butApptLineColor.BackColor;");
		}

		///<summary>Each method that saves preferences by itself also tells the other computers.</summary>
		[TestMethod]
		[DataRow("OpenPmsDental/Forms/FormApptPrintSetup.cs","private void SaveChanges(")]
		[DataRow("OpenPmsDental/Forms/FormBackup.cs","private void butArchive_Click(")]
		[DataRow("OpenPmsDental/Forms/FormConfirmationsSetup.cs","private void gridMain_CellDoubleClick(")]
		[DataRow("OpenPmsDental/Forms/FormEhrSettings.cs","private void butSave_Click(")]
		[DataRow("OpenPmsDental/Forms/FormEncounterTool.cs","private void butRun_Click(")]
		[DataRow("OpenPmsDental/Forms/FormEtrans834Import.cs","private void butSave_Click(")]
		[DataRow("OpenPmsDental/Forms/FormEtrans834Preview.cs","private bool TryImport834(")]
		[DataRow("OpenPmsDental/Forms/FormLanguageAndRegion.cs","private void butSave_Click(")]
		[DataRow("OpenPmsDental/Forms/FormPayPeriodManager.cs","private void butSave_Click(")]
		[DataRow("OpenPmsDental/Forms/FormPerioGraphicalSetup.cs","private void butSave_Click(")]
		[DataRow("OpenPmsDental/Forms/FormProcCodes2.cs","private void butShowHiddenDefault_Click(")]
		[DataRow("OpenPmsDental/Forms/FormReplicationSetup.cs","private void butResetReplicationFailureAtServer_id_Click(")]
		[DataRow("OpenPmsDental/Forms Reports/FormRpProcNotBilledIns.cs","private void FormRpProcNotBilledIns_FormClosing(")]
		[DataRow("OpenPmsDental/Main Modules/ControlAccount.cs","private void checkShowCompletePayPlans_Click(")]
		[DataRow("WpfControlsOD/Frms/FrmAtoZFoldersCreate.xaml.cs","private void butSave_Click(")]
		public void ASavedPreference_ReachesTheOtherComputers(string path,string start) {
			string method=Method(Source(path.Split('/')),start);
			StringAssert.Contains(method,"Prefs.Update");
			StringAssert.Contains(method,"DataValid.SetInvalid(InvalidType.Prefs);");
		}

		[TestMethod]
		public void AppointmentPrinting_TheSameTimesOnAnotherDay_AreNoChange() {
			ScratchDb.SetPrefRaw("ApptPrintTimeStart","2011-01-01 08:00:00");
			ScratchDb.SetPrefRaw("ApptPrintTimeStop","2011-01-01 17:00:00");
			int count=0;
			void SaveSettings(string stop) {
				count=AccessRig.CountPrefSignals(() => AccessRig.Run(() => {
					using FormApptPrintSetup formApptPrintSetup=new FormApptPrintSetup(new List<long>(),DateTime.Today,false);
					AccessRig.Call(formApptPrintSetup,"FormApptPrintSetup_Load");
					OpenPmsDental.UI.ComboBox comboStop=AccessRig.Get<OpenPmsDental.UI.ComboBox>(formApptPrintSetup,"comboStop");
					comboStop.SelectedIndex=Enumerable.Range(0,comboStop.Items.Count).First(x => PIn.DateT(comboStop.Items.GetTextShowingAt(x)).TimeOfDay==TimeSpan.Parse(stop));
					AccessRig.Call(formApptPrintSetup,"SaveChanges",true);
				}));
			}
			SaveSettings("17:00");
			Assert.AreEqual(0,count);
			Assert.AreEqual("2011-01-01 08:00:00",Pref(PrefName.ApptPrintTimeStart));
			SaveSettings("18:00");
			Assert.AreEqual(1,count);
			Assert.AreEqual(new TimeSpan(18,0,0),PIn.DateT(Pref(PrefName.ApptPrintTimeStop)).TimeOfDay);
		}

		[TestMethod]
		public void TimeCardSetup_ARefusedAdpCode_IsNotSaved() {
			ScratchDb.SetPrefRaw("ADPCompanyCode","AB1");
			FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
			AccessRig.Run(() => {
				using FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup();
				AccessRig.Call(formTimeCardSetup,"FormPayPeriods_Load",formTimeCardSetup,EventArgs.Empty);//one that was never filled checks and saves nothing
				AccessRig.Get<Control>(formTimeCardSetup,"textADPCompanyCode").Text="too long";
				AccessRig.Call(formTimeCardSetup,"FormPayPeriods_FormClosing",formTimeCardSetup,formClosingEventArgs);
			});
			Assert.IsTrue(formClosingEventArgs.Cancel);
			Assert.AreEqual("AB1",Pref(PrefName.ADPCompanyCode));
		}

		[TestMethod]
		public void AllocationsSetup_LogsItsOwnName() {
			string method=Method(Source("OpenPmsDental","Forms","FormAllocationsSetup.cs"),"private void butSave_Click(");
			StringAssert.Contains(method,"SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,\"Allocations Setup\");");
			Assert.IsFalse(method.Contains("\"Auto Codes\""));
		}

		[TestMethod]
		public void BillingCharges_LeaveTheStatementsDefaults() {
			string method=Method(Source("OpenPmsDental","Forms","FormFinanceCharges.cs"),"private void butRun_Click(");
			Assert.IsFalse(Regex.IsMatch(method,@"Prefs\.Update\w+\(PrefName\.Billing(DaysExclude|Exclude)InsPending"));
		}
		#endregion Other windows (11, 15, 16, 18, 19, 20, 21)
	}
}

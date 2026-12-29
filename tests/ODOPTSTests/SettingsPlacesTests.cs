// SETTINGS-PLACES (docs/specs/settings-places.md, docs/port-notes/SETTINGS-PLACES.md): each setting has one place. It loads and saves from there on this run's scratch database (ScratchDb), and the place it
// had before does not have it any more. Made-up values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class SettingsPlacesTests {
		private static readonly DialogResult[] _arrayYes=new[] { DialogResult.OK,DialogResult.Yes };
		private Dictionary<string,string> _dictPrefsBefore=null!;
		private long _securityLogNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_dictPrefsBefore=GetPrefs();
			Security.CurUser=AccessRig.NewUser("Synthetic-8",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
		}

		[TestCleanup]
		public void TestCleanup() {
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
		}

		private static Dictionary<string,string> GetPrefs() {
			return DataCore.GetTable("SELECT PrefName,ValueString FROM preference").Select().ToDictionary(x => x["PrefName"].ToString()!,x => x["ValueString"].ToString()!);
		}

		///<summary>Opens Preferences, lets the test look and change, and presses Save.</summary>
		private static void InPreferences(Action<FormPreferences> action) {
			DialogResult dialogResult=DialogResult.None;
			List<string> listMessages=AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				dialogResult=formPreferences.ShowDialog();
			},_arrayYes,form => {
				if(form is FormPreferences formPreferences) {
					action(formPreferences);
					AccessRig.Call(formPreferences,"butSave_Click");
				}
			});
			Assert.AreEqual(DialogResult.OK,dialogResult,string.Join("\r\n",listMessages));
		}

		private static string GetShown(Control control) {
			if(control is OpenPmsDental.UI.CheckBox checkBox) {
				return checkBox.Checked ? "1" : "0";
			}
			if(control is OpenPmsDental.UI.ComboBox comboBox) {
				return comboBox.SelectedIndex.ToString();
			}
			return control.Text.Replace('\u202F',' ');//a time's space
		}

		///<summary>As a person does it: the box changes, then the event the page listens to.</summary>
		private static void SetShown(Control page,string field,string value,string handler) {
			Control control=AccessRig.Get<Control>(page,field);
			if(control is OpenPmsDental.UI.CheckBox checkBox) {
				checkBox.Checked=value=="1";
			}
			else if(control is OpenPmsDental.UI.ComboBox comboBox) {
				comboBox.SelectedIndex=int.Parse(value);
			}
			else {
				control.Text=value;
			}
			if(handler!="") {
				AccessRig.Call(page,handler);
			}
		}

		#region Shown on two pages: only the module's page has it (17)
		///<summary>Preference, its page, the box, what it shows of the stored value, what is entered, what is stored then, the box's event.</summary>
		[TestMethod]
		[DataRow("ProcessSigsIntervalInSecs","10","userControlMainWindowMisc","textProcessSigsIntervalInSecs","10","25","25","textProcessSigsIntervalInSecs_Validating")]
		[DataRow("SignalInactiveMinutes","0","userControlMainWindowMisc","textSignalInactiveMinutes","","45","45","textSignalInactiveMinutes_Validating")]
		[DataRow("PatientSelectFilterRestrictedClinics","0","userControlMainWindow","checkPatientSelectFilterRestrictedClinics","0","1","1","checkPatientSelectFilterRestrictedClinics_Click")]
		[DataRow("EnterpriseAllowRefreshWhileTyping","1","userControlMainWindow","checkEnterpriseAllowRefreshWhileTyping","1","0","0","checkEnterpriseAllowRefreshWhileTyping_Click")]
		[DataRow("PatientPhoneUsePhonenumberTable","1","userControlFamilyGeneral","checkPatientPhoneUsePhonenumberTable","1","0","0","checkPatientPhoneUsePhoneNumberTable_Click")]
		[DataRow("ClaimSnapshotEnabled","0","userControlFamilyGeneral","checkClaimSnapshotEnabled","0","1","1","checkClaimSnapshotEnabled_Click")]
		[DataRow("ClaimSnapshotTriggerType","ClaimCreate","userControlFamilyGeneral","comboClaimSnapshotTriggerType","0","2","InsPayment","comboClaimSnapshotTriggerType_ChangeCommitted")]
		[DataRow("ClaimSnapshotRunTime","1881-01-01 23:30:00","userControlFamilyGeneral","textClaimSnapshotRunTime","11:30 PM","9:15 PM","1881-01-01 21:15:00","textClaimSnapShotRunTime_Validating")]
		[DataRow("CloneCreateSuperFamily","0","userControlFamilyGeneral","checkCloneCreateSuperFamily","0","1","1","checkCloneCreateSuperFamily_Click")]
		[DataRow("AgingServiceTimeDue","","userControlAccountGeneral","textAgingServiceTimeDue","","2:30 AM","02:30:00","TextAgingServiceTimeDue_Validating")]
		[DataRow("PaymentClinicSetting","0","userControlAccountPayments","comboPaymentClinicSetting","0","2","2","comboPaymentClinicSetting_ChangeCommitted")]
		[DataRow("PaymentsPromptForPayType","0","userControlAccountPayments","checkPaymentsPromptForPayType","0","1","1","checkPaymentsPromptForPayType_Click")]
		[DataRow("ClaimIdPrefix","","userControlAccountClaimSend","textClaimIdPrefix","","S-[PatNum]","S-[PatNum]","textClaimIdPrefix_Validating")]
		[DataRow("BillingElectBatchMax","0","userControlManageBillingStatements","textBillingElectBatchMax","0","150","150","textBillingElectBatchMax_Validating")]
		[DataRow("ApptsRequireProc","0","userControlApptGeneral","checkApptsRequireProc","0","1","1","checkApptsRequireProc_Click")]
		[DataRow("ApptSecondaryProviderConsiderOpOnly","0","userControlApptAppearance","checkApptSecondaryProviderConsiderOpOnly","0","1","1","checkApptSecondaryProviderConsiderOpOnly_Click")]
		public void OfTwoPages_IsLoadedAndSavedOnTheModulesPage(string prefName,string stored,string page,string field,string shown,string entered,string storedThen,string handler) {
			ScratchDb.SetPrefRaw("EasyNoClinics","0");
			ScratchDb.SetPrefRaw("ShowFeatureSuperfamilies","1");
			ScratchDb.SetPrefRaw("ShowFeatureEnterprise","1");
			ScratchDb.SetPrefRaw(prefName,stored);
			InPreferences(x => {
				Control control=AccessRig.Get<Control>(x,page);
				Assert.AreEqual(shown,GetShown(AccessRig.Get<Control>(control,field)));
				SetShown(control,field,entered,handler);
			});
			string storedNow=ScratchDb.GetPrefRaw(prefName)??"";
			if(prefName=="AgingServiceTimeDue") {//the day of the entry is stored with it
				storedNow=storedNow.Substring(storedNow.IndexOf(' ')+1);
			}
			Assert.AreEqual(storedThen,storedNow);
		}

		///<summary>The charge logic is not a choice any more: an old one is a line on Account - Payments, and a save leaves it.</summary>
		[TestMethod]
		public void OfTwoPages_TheOldChargeLogic_IsTheLineOfAccountPayments() {
			ScratchDb.SetPrefRaw("PayPlansVersion","1");
			InPreferences(x => {
				UserControlAccountPayments userControlAccountPayments=AccessRig.Get<UserControlAccountPayments>(x,"userControlAccountPayments");
				Assert.AreEqual(PayPlanChargeLogic.GetReadOnlyText(1),AccessRig.Get<Label>(userControlAccountPayments,"label27").Text);
			});
			Assert.AreEqual("1",ScratchDb.GetPrefRaw("PayPlansVersion"));
		}

		[TestMethod]
		public void OfTwoPages_NoEnterprisePageHasIt() {
			string[] arrayPrefs=new[] { "ProcessSigsIntervalInSecs","SignalInactiveMinutes","PatientSelectFilterRestrictedClinics","EnterpriseAllowRefreshWhileTyping","PatientPhoneUsePhonenumberTable",
				"ClaimSnapshotEnabled","ClaimSnapshotTriggerType","ClaimSnapshotRunTime","CloneCreateSuperFamily","AgingServiceTimeDue","PaymentClinicSetting","PaymentsPromptForPayType","PayPlansVersion",
				"ClaimIdPrefix","BillingElectBatchMax","ApptsRequireProc","ApptSecondaryProviderConsiderOpOnly" };
			Assert.AreEqual(17,arrayPrefs.Length);
			AssertEnterprisePagesWithout(arrayPrefs);
		}

		private static void AssertEnterprisePagesWithout(string[] arrayPrefs) {
			foreach(string page in new[] { "General","Account","Appts","Family","Manage","Reports" }) {
				string source=ScratchDb.ReadRepoFile("OpenPmsDental","User Controls","Preferences","UserControlEnterprise"+page+".cs");
				CollectionAssert.AreEqual(new string[0],arrayPrefs.Where(x => Regex.IsMatch(source,@"PrefName\."+x+@"\b")).ToList(),"Enterprise, "+page);
			}
		}
		#endregion Shown on two pages: only the module's page has it (17)

		#region In Preferences and in their own window: Preferences has a line that opens the window (20)
		[TestMethod]
		public void OfTheirOwnWindow_NoPageHasThem() {
			string[] arrayPrefs=new[] { "PasswordsMustBeStrong","PasswordsStrongIncludeSpecial","PasswordsWeakChangeToStrong","SecurityLogOffAfterMinutes","UserNameManualEntry","SecurityLockIncludesAdmin",
				"RigorousAccounting","RigorousAdjustments","PaymentWindowDefaultHideSplits","ClaimReportReceivedByService","ClaimReportReceiveTime","ClaimReportReceiveInterval","BillingShowTransSinceBalZero",
				"ReportingServerCompName","ReportingServerDbName","ReportingServerMySqlUser","ReportingServerMySqlPassHash","ReportingServerURI","ShowFeatureSuperfamilies","ShowFeaturePatientClone" };
			Assert.AreEqual(20,arrayPrefs.Length);
			AssertEnterprisePagesWithout(arrayPrefs);
			AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				formPreferences.ShowDialog();
			},null,form => {
				System.Collections.IDictionary dictShown=AccessRig.Get<System.Collections.IDictionary>(AccessRig.Get<PrefEdits>(form,"_prefEdits"),"_dictShown");
				CollectionAssert.AreEqual(new string[0],arrayPrefs.Where(x => dictShown.Contains(x)).ToList(),"Preferences would save it.");
				CollectionAssert.AreEqual(new string[0],AccessRig.Get<List<PrefValSync>>(form,"_listPrefValSyncs").Select(x => x.PrefName_.ToString()).Intersect(arrayPrefs).ToList());
			});
		}

		private static void OpenPreferences(Action<FormPreferences> actionPreferences,Action<Form> actionWindow,out List<string> listMessages) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			listMessages=AccessRig.Run(() => {
				using FormPreferences formPreferences=new FormPreferences { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
				formPreferences.ShowDialog();
			},_arrayYes,form => {
				if(form is FormPreferences formPreferences) {
					formPreferences.BeginInvoke(() => {//later, so that the window it opens is answered too
						try {
							actionPreferences(formPreferences);
						}
						catch(Exception ex) {
							exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
						}
						finally {
							formPreferences.DialogResult=DialogResult.Cancel;
						}
					});
				}
				else {
					actionWindow(form);
					form.Close();
				}
			});
			exceptionDispatchInfo?.Throw();
		}

		///<summary>Page, button, the window, the permission it asks and the line it leaves in the Audit Trail, as its entry in the menu.</summary>
		[TestMethod]
		[DataRow("userControlEnterpriseGeneral","butGlobalSecurity","FormGlobalSecurity",EnumPermType.SecurityAdmin,"")]
		[DataRow("userControlEnterpriseAccount","butBillingDefaults","FormBillingDefaults",EnumPermType.Billing,"")]
		[DataRow("userControlEnterpriseAccount","butAllocations","FormAllocationsSetup",EnumPermType.Setup,"")]
		[DataRow("userControlEnterpriseAccount","butClearinghouses","FormClearinghouses",EnumPermType.Setup,"Clearinghouses")]
		[DataRow("userControlEnterpriseFamily","butShowFeatures","FormShowFeatures",EnumPermType.ShowFeatures,"Show Features")]
		[DataRow("userControlOrtho","butShowFeatures","FormShowFeatures",EnumPermType.ShowFeatures,"Show Features")]
		[DataRow("userControlEnterpriseReports","butReports","FormReportSetup",EnumPermType.Setup,"")]
		[DataRow("userControlManageGeneral","butTimeCards","FormTimeCardSetup",EnumPermType.Setup,"Time Card Setup")]
		[DataRow("userControlManageGeneral","butAccountingSetup","FormAccountingSetup",EnumPermType.AccountingEdit,"")]
		[DataRow("userControlEnterpriseManage","butTasks","FormTaskPreferences",EnumPermType.Setup,"")]
		[DataRow("userControlAccountPayments","butAllocations","FormAllocationsSetup",EnumPermType.Setup,"")]
		[DataRow("userControlAccountClaimReceive","butAllocations","FormAllocationsSetup",EnumPermType.Setup,"")]
		[DataRow("userControlApptGeneral","butRecall","FormRecallSetup",EnumPermType.Setup,"Recall")]
		[DataRow("userControlFamilyGeneral","butShowFeatures","FormShowFeatures",EnumPermType.ShowFeatures,"Show Features")]
		[DataRow("userControlAccountClaimSend","butDataPaths","FormPath",EnumPermType.Setup,"")]
		[DataRow("userControlImagingGeneral","butDataPaths","FormPath",EnumPermType.Setup,"")]
		public void ALine_OpensTheWindow_WithItsPermission(string page,string button,string window,EnumPermType permType,string logText) {
			foreach(bool isAllowed in new[] { true,false }) {
				Security.CurUser=isAllowed ? AccessRig.NewUser("Synthetic-8",null,AccessRig.NewGroup(permType)) : AccessRig.NewUser("Synthetic-8");
				_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
				List<string> listWindows=new List<string>();
				OpenPreferences(x => {
					Control control=AccessRig.Get<Control>(x,page);
					Assert.IsTrue(AccessRig.Get<Control>(control,button).Enabled);
					AccessRig.Call(control,button+"_Click");
				},x => listWindows.Add(x.GetType().Name),out List<string> listMessages);
				bool isShown=isAllowed || window=="FormAllocationsSetup" || window=="FormPath";//they say so themselves, and show their settings without Save
				CollectionAssert.AreEqual(isShown ? new[] { window } : new string[0],listWindows,string.Join("\r\n",listMessages));
				Assert.AreEqual(isAllowed ? 0 : 1,listMessages.Count,string.Join("\r\n",listMessages));
				List<string> listTexts=DataCore.GetTable("SELECT LogText FROM securitylog WHERE SecurityLogNum>"+POut.Long(_securityLogNum)).Select().Select(x => x["LogText"].ToString()!).ToList();
				CollectionAssert.AreEqual(isAllowed && logText!="" ? new[] { logText } : new string[0],listTexts);
			}
		}

		///<summary>What another page shows by a feature or by the reporting server follows the window opened from Preferences at once.</summary>
		[TestMethod]
		public void ALine_WhatOtherPagesShow_FollowsTheWindow() {
			Security.CurUser=AccessRig.NewUser("Synthetic-8",null,AccessRig.NewGroup(EnumPermType.Setup,EnumPermType.ShowFeatures));
			ScratchDb.SetPrefRaw("ShowFeatureSuperfamilies","0");
			ScratchDb.SetPrefRaw("ReportingServerCompName","");
			ScratchDb.SetPrefRaw("ReportingServerURI","");
			List<bool> listShown=new List<bool>();
			OpenPreferences(x => {
				AccessRig.Get<TreeView>(x,"treeMain").SelectedNode=AccessRig.Get<TreeView>(x,"treeMain").Nodes.Cast<TreeNode>().Single(y => y.Text=="Family - General");
				Control pageFamily=AccessRig.Get<Control>(x,"userControlFamilyGeneral");
				listShown.Add(AccessRig.Get<Control>(pageFamily,"groupBoxSuperFamily").Visible);
				AccessRig.Call(AccessRig.Get<Control>(x,"userControlOrtho"),"butShowFeatures_Click");
				listShown.Add(AccessRig.Get<Control>(pageFamily,"groupBoxSuperFamily").Visible);
				Control pageMisc=AccessRig.Get<Control>(x,"userControlMainWindowMisc");
				listShown.Add(AccessRig.Get<Control>(pageMisc,"checkAuditTrailUseReportingServer").Visible);
				AccessRig.Call(AccessRig.Get<Control>(x,"userControlEnterpriseReports"),"butReports_Click");
				listShown.Add(AccessRig.Get<Control>(pageMisc,"checkAuditTrailUseReportingServer").Visible);
			},x => {
				if(x is FormShowFeatures) {
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkSuperFam").Checked=true;
				}
				else {
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkUseReportServer").Checked=true;
					AccessRig.Get<RadioButton>(x,"radioReportServerMiddleTier").Checked=true;
					AccessRig.Get<Control>(x,"textMiddleTierURI").Text="https://reports.example.com/";
				}
				AccessRig.Call(x,"butSave_Click");
			},out List<string> listMessages);
			CollectionAssert.AreEqual(new[] { false,true,false,true },listShown,string.Join("\r\n",listMessages));
		}

		///<summary>The words the setting had, on whichever page, still find it (all 58; the replication delay is where it was): the search marks the page's node, and the setting or the line on the page.</summary>
		[TestMethod]
		[DataRow("PasswordsMustBeStrong","Passwords must be strong","userControlEnterpriseGeneral")]
		[DataRow("PasswordsStrongIncludeSpecial","Strong passwords require special character","userControlEnterpriseGeneral")]
		[DataRow("PasswordsWeakChangeToStrong","Force password change if not strong","userControlEnterpriseGeneral")]
		[DataRow("SecurityLogOffAfterMinutes","Automatic logoff time in minutes (0 to disable)","userControlEnterpriseGeneral")]
		[DataRow("UserNameManualEntry","Manually enter log on credentials","userControlEnterpriseGeneral")]
		[DataRow("SecurityLockIncludesAdmin","Lock includes administrators","userControlEnterpriseGeneral")]
		[DataRow("RigorousAccounting","Paysplits Allocation","userControlEnterpriseAccount")]
		[DataRow("RigorousAdjustments","Adjustments Allocation","userControlEnterpriseAccount")]
		[DataRow("PaymentWindowDefaultHideSplits","Hide paysplits from payment window by default","userControlEnterpriseAccount")]
		[DataRow("ClaimReportReceivedByService","Receive Reports by Service","userControlEnterpriseAccount")]
		[DataRow("ClaimReportReceiveInterval","Receive at an interval","userControlEnterpriseAccount")]
		[DataRow("ClaimReportReceiveTime","Receive at a set time","userControlEnterpriseAccount")]
		[DataRow("BillingShowTransSinceBalZero","Show all transactions since zero balance","userControlEnterpriseAccount")]
		[DataRow("ReportingServerCompName","Server Name","userControlEnterpriseReports")]
		[DataRow("ReportingServerDbName","Database","userControlEnterpriseReports")]
		[DataRow("ReportingServerMySqlUser","MySQL User","userControlEnterpriseReports")]
		[DataRow("ReportingServerMySqlPassHash","MySQL Password","userControlEnterpriseReports")]
		[DataRow("ReportingServerURI","URI","userControlEnterpriseReports")]
		[DataRow("ShowFeatureSuperfamilies","Super Families","userControlEnterpriseFamily")]
		[DataRow("ShowFeaturePatientClone","Patient Clone","userControlEnterpriseFamily")]
		[DataRow("ProcessSigsIntervalInSecs","Process signal interval in seconds.  Leave blank to disable autorefresh","userControlMainWindowMisc")]
		[DataRow("SignalInactiveMinutes","Disable signal interval after this many minutes of user inactivity","userControlMainWindowMisc")]
		[DataRow("PatientSelectFilterRestrictedClinics","Hide patients from restricted clinics when viewing \"All\" clinics","userControlMainWindow")]
		[DataRow("EnterpriseAllowRefreshWhileTyping","Allow Refresh While Typing in Select Patient Window","userControlMainWindow")]
		[DataRow("PatientPhoneUsePhonenumberTable","Store patient phone numbers in a separate table for patient search","userControlFamilyGeneral")]
		[DataRow("ClaimSnapshotEnabled","Claim Snapshot Enabled","userControlFamilyGeneral")]
		[DataRow("ClaimSnapshotTriggerType","Snapshot Trigger","userControlFamilyGeneral")]
		[DataRow("ClaimSnapshotRunTime","Service Run Time","userControlFamilyGeneral")]
		[DataRow("CloneCreateSuperFamily","New patient clones use super family instead of regular family","userControlFamilyGeneral")]
		[DataRow("AgingServiceTimeDue","Aging Service Time Due","userControlAccountGeneral")]
		[DataRow("PaymentClinicSetting","Patient Payments Use","userControlAccountPayments")]
		[DataRow("PaymentsPromptForPayType","Payments prompt for Payment Type","userControlAccountPayments")]
		[DataRow("PayPlansVersion","Pay Plan charge logic","userControlAccountPayments")]
		[DataRow("ClaimIdPrefix","Claim Identification Prefix","userControlAccountClaimSend")]
		[DataRow("BillingElectBatchMax","Max number of statements per batch (0 for no limit)","userControlManageBillingStatements")]
		[DataRow("ApptsRequireProc","Appointments require procedures","userControlApptGeneral")]
		[DataRow("ApptSecondaryProviderConsiderOpOnly","Force op's hygiene provider as secondary provider","userControlApptAppearance")]
		[DataRow("TimeCardOvertimeFirstDayOfWeek","Time Card first day of week for overtime","userControlManageGeneral")]
		[DataRow("TimeCardADPExportIncludesName","ADP export includes employee name","userControlManageGeneral")]
		[DataRow("ClockEventAllowBreak","Allow paid 30 minute breaks","userControlManageGeneral")]
		[DataRow("LocalTimeOverridesServerTime","Time Cards use local time","userControlManageGeneral")]
		[DataRow("AccountingSoftware","Deposit Software","userControlManageGeneral")]
		[DataRow("AccountingInvoiceAttachmentsSaveInDatabase","Save accounting invoice attachments in database","userControlManageGeneral")]
		[DataRow("EnterpriseManualRefreshMainTaskLists","Tasks, 'Main' and 'Reminders' tabs require manual refresh","userControlEnterpriseManage")]
		[DataRow("PrepaymentUnearnedType","Default unearned type for unallocated paysplits","userControlAccountPayments")]
		[DataRow("AllowPrepayProvider","Allow assigning unearned income to providers","userControlAccountPayments")]
		[DataRow("ShowAllocateUnearnedPaymentPrompt","Prompt user to allocate unearned income after creating a claim","userControlAccountPayments")]
		[DataRow("IncomeTransfersTreatNegativeProductionAsIncome","Income transfers treat negative production as income","userControlAccountPayments")]
		[DataRow("IncomeTransfersLimitToPatPayments","Limit manual income transfers to the amount of patient payments","userControlAccountPayments")]
		[DataRow("ProviderIncomeTransferShows","Show provider income transfer window after entering insurance payment","userControlAccountClaimReceive")]
		[DataRow("AppointmentMakeRecallSearchesOpenings","Make Recall automatically searches for openings","userControlApptGeneral")]
		[DataRow("UnscheduledListNoRecalls","Do not allow recall appointments on the Unscheduled List","userControlApptGeneral")]
		[DataRow("ShowFeeSchedGroups","Show Fee Schedule Groups","userControlEnterpriseFamily")]
		[DataRow("ShowFeatureGoogleMaps","Show Google Maps in Patient Edit window","userControlFamilyGeneral")]
		[DataRow("ClaimAttachExportPath","Claim attachment export path","userControlAccountClaimSend")]
		[DataRow("DefaultImageImportFolder","Default import folder","userControlImagingGeneral")]
		[DataRow("AutoImportFolder","Default folder for automatic import","userControlImagingGeneral")]
		[DataRow("ReplicationWriteReadDelay","Read delay after write (ms)","userControlServerConnections")]
		[DataRow("ShowFeaturePatientClone","Patient Clone","userControlOrtho")]
		public void TheSearch_FindsItByItsOldWords(string prefName,string words,string page) {
			ScratchDb.SetPrefRaw("ShowFeatureEnterprise","1");
			ScratchDb.SetPrefRaw("ShowFeatureSuperfamilies","1");
			ScratchDb.SetPrefRaw("EasyNoClinics","0");//the box of the restricted clinics shows with clinics only
			DataCore.NonQ("INSERT INTO clinic (ClinicNum,Description,Abbr) VALUES (999901,'Search Sample','Search')");//another class may have left none
			Clinics.RefreshCache();
			try {
				FindInPreferences(prefName,words,page);
			}
			finally {
				DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum=999901");
				Clinics.RefreshCache();
			}
		}

		private static void FindInPreferences(string prefName,string words,string page) {
			InPreferences(x => {
				Control control=AccessRig.Get<Control>(x,page);
				TreeNode treeNode=GetNodes(AccessRig.Get<TreeView>(x,"treeMain").Nodes).Single(y => y.Tag==control);
				Color color=treeNode.BackColor;
				AccessRig.Get<Control>(x,"textSearch").Text=words;
				Assert.AreNotEqual(color,treeNode.BackColor,prefName+": "+words);
				Color colorFound=Color.FromArgb(255,255,192);
				Assert.IsTrue(GetControls(control).Any(y => (y is OpenPmsDental.UI.GroupBox groupBox ? groupBox.ColorBackLabel : y.BackColor).ToArgb()==colorFound.ToArgb()),prefName+": "+words);
			});
		}

		private static IEnumerable<TreeNode> GetNodes(TreeNodeCollection treeNodes) {
			return treeNodes.Cast<TreeNode>().SelectMany(x => new[] { x }.Concat(GetNodes(x.Nodes)));
		}

		private static IEnumerable<Control> GetControls(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(GetControls(x)));
		}

		///<summary>Clearinghouses alone has it now. Another day, with nothing changed, it wrote the time again; and turning the service off reached no other computer.</summary>
		[TestMethod]
		public void Clearinghouses_WhenReportsAreReceived_WritesOnlyAChange_AndTellsTheOthers() {
			ScratchDb.SetPrefRaw("ClaimReportReceiveInterval","0");
			ScratchDb.SetPrefRaw("ClaimReportReceiveTime","2019-03-04 09:00:00");
			ScratchDb.SetPrefRaw("ClaimReportReceivedByService","1");
			void Save(Action<FormClearinghouses> actionChange) {
				AccessRig.Run(() => {
					using FormClearinghouses formClearinghouses=new FormClearinghouses { StartPosition=FormStartPosition.Manual,Location=new Point(-4000,0),ShowInTaskbar=false };
					formClearinghouses.ShowDialog();
				},_arrayYes,form => {
					if(form is FormClearinghouses formClearinghouses) {
						actionChange(formClearinghouses);
						AccessRig.Call(formClearinghouses,"butSave_Click");
					}
				});
			}
			Assert.AreEqual(0,AccessRig.CountPrefSignals(() => Save(x => { })),"Nothing changed.");
			Assert.AreEqual("2019-03-04 09:00:00",ScratchDb.GetPrefRaw("ClaimReportReceiveTime"));
			Assert.AreEqual(1,AccessRig.CountPrefSignals(() => Save(x => AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkReceiveReportsService").Checked=false)),"The service turned off.");
			Assert.AreEqual("0",ScratchDb.GetPrefRaw("ClaimReportReceivedByService"));
			Save(x => AccessRig.Get<Control>(x,"textReportCheckTime").Text="10:30 AM");
			StringAssert.EndsWith(ScratchDb.GetPrefRaw("ClaimReportReceiveTime"),"10:30:00");
			Save(x => {
				AccessRig.Get<RadioButton>(x,"radioInterval").Checked=true;
				AccessRig.Get<Control>(x,"textReportCheckInterval").Text="15";
			});
			Assert.AreEqual("15",ScratchDb.GetPrefRaw("ClaimReportReceiveInterval"));
		}
		#endregion In Preferences and in their own window: Preferences has a line that opens the window (20)

		#region Only in Preferences before: moved into the subject's own window (20 of 21; the replication delay stays on Server Connections)
		private static readonly Dictionary<string,Func<FormODBase>> _dictWindows=new Dictionary<string,Func<FormODBase>> {
			{ "FormTimeCardSetup",() => new FormTimeCardSetup() },
			{ "FormTaskPreferences",() => new FormTaskPreferences() },
			{ "FormAccountingSetup",() => new FormAccountingSetup() },
			{ "FormAllocationsSetup",() => new FormAllocationsSetup() },
			{ "FormRecallSetup",() => new FormRecallSetup() },
			{ "FormShowFeatures",() => new FormShowFeatures() },
			{ "FormPath",() => new FormPath() },
		};

		///<summary>Opens the window as staff do, lets the test look and change, and saves. FormTimeCardSetup has no Save: it saves at the click.</summary>
		private static void InWindow(string window,Action<Form> action) {
			DialogResult dialogResult=DialogResult.None;
			List<string> listMessages=AccessRig.Run(() => {
				using FormODBase formODBase=_dictWindows[window]();
				formODBase.StartPosition=FormStartPosition.Manual;
				formODBase.Location=new Point(-6000,0);
				formODBase.ShowInTaskbar=false;
				dialogResult=formODBase.ShowDialog();
			},_arrayYes,form => {
				if(form.GetType().Name!=window) {
					return;
				}
				action(form);
				if(window=="FormTimeCardSetup") {
					form.Close();
				}
				else {
					AccessRig.Call(form,"butSave_Click");
				}
			});
			Assert.AreEqual(window=="FormTimeCardSetup" ? DialogResult.Cancel : DialogResult.OK,dialogResult,string.Join("\r\n",listMessages));
		}

		///<summary>What the windows need before they save: statuses for Recall, an A to Z folder for Data Paths. The folder is taken away again.</summary>
		private static void WithWindowsReady(Action action) {
			string folder=Path.Combine(Path.GetTempPath(),"opms-settings-places-"+Guid.NewGuid().ToString("N"));
			Def def=Defs.GetDefsForCategory(DefCat.RecallUnschedStatus,true).First();
			foreach(string prefName in new[] { "RecallStatusMailed","RecallStatusEmailed","RecallStatusTexted","RecallStatusEmailedTexted" }) {
				ScratchDb.SetPrefRaw(prefName,def.DefNum.ToString());
			}
			ScratchDb.SetPrefRaw("AtoZfolderUsed","1");
			ScratchDb.SetPrefRaw("DocPath",folder);
			string localPathOld=OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath;
			for(char c='A';c<='Z';c++) {
				Directory.CreateDirectory(Path.Combine(folder,c.ToString()));
			}
			try {
				OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath="";
				action();
			}
			finally {
				OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath=localPathOld;
				Directory.Delete(folder,true);
			}
		}

		///<summary>Preference, the window it is in now, its box, stored and shown, entered and stored, the box's event.</summary>
		[TestMethod]
		[DataRow("TimeCardOvertimeFirstDayOfWeek","FormTimeCardSetup","comboOvertimeFirstDayOfWeek","0","3","comboOvertimeFirstDayOfWeek_SelectionChangeCommitted")]
		[DataRow("TimeCardADPExportIncludesName","FormTimeCardSetup","checkTimeCardADP","0","1","checkTimeCardADP_Click")]
		[DataRow("ClockEventAllowBreak","FormTimeCardSetup","checkClockEventAllowBreak","1","0","checkClockEventAllowBreak_Click")]
		[DataRow("LocalTimeOverridesServerTime","FormTimeCardSetup","checkTimeCardUseLocal","0","1","checkTimeCardUseLocal_Click")]
		[DataRow("EnterpriseManualRefreshMainTaskLists","FormTaskPreferences","checkManualRefreshMainTaskLists","0","1","")]
		[DataRow("AccountingSoftware","FormAccountingSetup","comboDepositSoftware","0","1","")]
		[DataRow("AccountingInvoiceAttachmentsSaveInDatabase","FormAccountingSetup","checkInvoiceAttachmentsSaveInDatabase","0","1","")]
		[DataRow("IncomeTransfersTreatNegativeProductionAsIncome","FormAllocationsSetup","checkIncTxfrTreatNegProdAsIncome","1","0","")]
		[DataRow("IncomeTransfersLimitToPatPayments","FormAllocationsSetup","checkIncomeTransfersLimitToPatPayments","0","1","")]
		[DataRow("AllowPrepayProvider","FormAllocationsSetup","checkAllowPrepayProvider","0","1","")]
		[DataRow("ShowAllocateUnearnedPaymentPrompt","FormAllocationsSetup","checkShowAllocateUnearnedPaymentPrompt","1","0","")]
		[DataRow("ProviderIncomeTransferShows","FormAllocationsSetup","checkProviderIncomeTransferShows","0","1","")]
		[DataRow("AppointmentMakeRecallSearchesOpenings","FormRecallSetup","checkMakeRecallSearchesOpenings","1","0","")]
		[DataRow("UnscheduledListNoRecalls","FormRecallSetup","checkUnscheduledListNoRecalls","0","1","")]
		[DataRow("ShowFeeSchedGroups","FormShowFeatures","checkFeeSchedGroups","0","1","")]
		[DataRow("ShowFeatureGoogleMaps","FormShowFeatures","checkGoogleMaps","1","0","")]
		[DataRow("ClaimAttachExportPath","FormPath","textClaimAttachPath","C:\\Synthetic\\Claims\\","C:\\Synthetic\\Claims2\\","")]
		[DataRow("DefaultImageImportFolder","FormPath","textDefaultImageImportFolder","C:\\Synthetic\\Import\\","C:\\Synthetic\\Import2\\","")]
		[DataRow("AutoImportFolder","FormPath","textAutoImportFolder","","C:\\Synthetic\\Auto\\","")]
		public void Moved_IsLoadedAndSavedInItsWindow(string prefName,string window,string field,string stored,string entered,string handler) {
			Security.CurUser=AccessRig.NewUser("Synthetic-8",null,AccessRig.NewGroup(EnumPermType.Setup,EnumPermType.ShowFeatures,EnumPermType.AccountingEdit));
			WithWindowsReady(() => {
				ScratchDb.SetPrefRaw(prefName,stored);
				int count=AccessRig.CountPrefSignals(() => InWindow(window,x => {
					Assert.AreEqual(stored,GetShown(AccessRig.Get<Control>(x,field)));
					SetShown(x,field,entered,handler);
				}));
				Assert.AreEqual(entered,ScratchDb.GetPrefRaw(prefName));
				Assert.AreEqual(1,count,"The other computers read it anew.");
				InWindow(window,x => { });
				Assert.AreEqual(entered,ScratchDb.GetPrefRaw(prefName),"A save of nothing leaves it.");
			});
		}

		///<summary>The main window starts the task list anew after Preferences only when Tasks' setup was saved from it.</summary>
		[TestMethod]
		public void ALine_OfTasks_SaysWhenItWasSaved() {
			foreach(bool isSaved in new[] { false,true }) {
				bool isTasksSaved=!isSaved;
				_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
				OpenPreferences(x => {
					AccessRig.Call(AccessRig.Get<Control>(x,"userControlEnterpriseManage"),"butTasks_Click");
					isTasksSaved=x.IsTasksSaved;
					Assert.IsFalse(x.IsDataPathsShown);
				},x => {
					if(isSaved) {
						AccessRig.Call(x,"butSave_Click");
					}
				},out List<string> listMessages);
				Assert.AreEqual(isSaved,isTasksSaved,string.Join("\r\n",listMessages));
				CollectionAssert.AreEqual(isSaved ? new[] { "Task" } : new string[0],AccessRig.LogTexts(_securityLogNum,EnumPermType.Setup));
			}
		}

		[TestMethod]
		public void Moved_TheUnearnedType_IsInAllocations() {
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true);
			if(listDefs.Count<2) {
				Defs.Insert(new Def { Category=DefCat.PaySplitUnearnedType,ItemName="Synthetic unearned",ItemValue="",ItemOrder=listDefs.Count });
				Defs.RefreshCache();
				listDefs=Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true);
			}
			ScratchDb.SetPrefRaw("PrepaymentUnearnedType",listDefs[0].DefNum.ToString());
			InWindow("FormAllocationsSetup",x => {
				OpenPmsDental.UI.ComboBox comboBox=AccessRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboPrepaymentUnearnedType");
				Assert.AreEqual(listDefs[0].DefNum,comboBox.GetSelectedDefNum());
				comboBox.SetSelectedDefNum(listDefs[1].DefNum);
			});
			Assert.AreEqual(listDefs[1].DefNum.ToString(),ScratchDb.GetPrefRaw("PrepaymentUnearnedType"));
		}

		///<summary>The line it had when Preferences saved it.</summary>
		[TestMethod]
		public void Moved_TheLimitOfIncomeTransfers_KeepsItsLine() {
			ScratchDb.SetPrefRaw("IncomeTransfersLimitToPatPayments","0");
			InWindow("FormAllocationsSetup",x => AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkIncomeTransfersLimitToPatPayments").Checked=true);
			CollectionAssert.Contains(AccessRig.LogTexts(_securityLogNum,EnumPermType.Setup),"'Limit manual income transfers to the amount of patient payments' changed to on.");
		}

		///<summary>The three buttons set the window's own choices as before, not what came from Preferences.</summary>
		[TestMethod]
		[DataRow("butLineItem_Click")]
		[DataRow("butDefault_Click")]
		[DataRow("butSimple_Click")]
		public void Moved_TheButtonsOfAllocations_LeaveIt(string button) {
			string[] arrayPrefs=new[] { "IncomeTransfersTreatNegativeProductionAsIncome","IncomeTransfersLimitToPatPayments","AllowPrepayProvider","ShowAllocateUnearnedPaymentPrompt","ProviderIncomeTransferShows" };
			foreach(string value in new[] { "0","1" }) {
				foreach(string prefName in arrayPrefs) {
					ScratchDb.SetPrefRaw(prefName,value);
				}
				InWindow("FormAllocationsSetup",x => AccessRig.Call(x,button));
				CollectionAssert.AreEqual(Enumerable.Repeat(value,arrayPrefs.Length).ToList(),arrayPrefs.Select(x => ScratchDb.GetPrefRaw(x)).ToList());
			}
		}

		[TestMethod]
		public void Moved_QuickBooksOnline_IsRefusedWhileItsLinkIsOff() {
			Security.CurUser=AccessRig.NewUser("Synthetic-8",null,AccessRig.NewGroup(EnumPermType.AccountingEdit));
			ScratchDb.SetPrefRaw("AccountingSoftware","0");
			Assert.IsFalse(Programs.IsEnabled(ProgramName.QuickBooksOnline));
			InWindow("FormAccountingSetup",x => {
				OpenPmsDental.UI.ComboBox comboBox=AccessRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboDepositSoftware");
				comboBox.SetSelectedEnum(AccountingSoftware.QuickBooksOnline);
				AccessRig.Call(x,"comboDepositSoftware_SelectionChangeCommitted");
				Assert.AreEqual((AccountingSoftware)0,comboBox.GetSelected<AccountingSoftware>());
			});
			Assert.AreEqual("0",ScratchDb.GetPrefRaw("AccountingSoftware"));
		}

		[TestMethod]
		public void Moved_NoPageOfPreferencesHasIt() {
			string[] arrayPrefs=new[] { "TimeCardOvertimeFirstDayOfWeek","TimeCardADPExportIncludesName","ClockEventAllowBreak","LocalTimeOverridesServerTime","EnterpriseManualRefreshMainTaskLists",
				"IncomeTransfersTreatNegativeProductionAsIncome","IncomeTransfersLimitToPatPayments","PrepaymentUnearnedType","AllowPrepayProvider","ShowAllocateUnearnedPaymentPrompt","ProviderIncomeTransferShows",
				"AppointmentMakeRecallSearchesOpenings","UnscheduledListNoRecalls","ShowFeeSchedGroups","ShowFeatureGoogleMaps","ClaimAttachExportPath","DefaultImageImportFolder","AutoImportFolder",
				"AccountingSoftware","AccountingInvoiceAttachmentsSaveInDatabase" };
			Assert.AreEqual(20,arrayPrefs.Length);
			InPreferences(x => {
				System.Collections.IDictionary dictShown=AccessRig.Get<System.Collections.IDictionary>(AccessRig.Get<PrefEdits>(x,"_prefEdits"),"_dictShown");
				CollectionAssert.AreEqual(new string[0],arrayPrefs.Where(y => dictShown.Contains(y)).ToList());
				Assert.IsTrue(dictShown.Contains(ReplicationDelay.PREF_READ_DELAY_MS),"The replication delay stays beside the read-only server.");
			});
		}

		///<summary>Only this computer's folder can be set by somebody without Setup when the program finds no A to Z folder at its start.</summary>
		[TestMethod]
		public void Moved_TheFolders_AreClosedLikeTheOthersAtAStartWithoutSetup() {
			string method=Regex.Match(ScratchDb.ReadRepoFile("OpenPmsDental","Forms","FormPath.cs"),@"private void DisableMostControls\(\) \{.*?\n\t\t\}",RegexOptions.Singleline).Value;
			foreach(string name in new[] { "ClaimAttachPath","DefaultImageImportFolder","AutoImportFolder" }) {
				StringAssert.Contains(method,"text"+name+".ReadOnly=true;");
				StringAssert.Contains(method,"butBrowse"+name+".Enabled=false;");
			}
		}
		#endregion Only in Preferences before: moved into the subject's own window (20 of 21; the replication delay stays on Server Connections)
	}
}
